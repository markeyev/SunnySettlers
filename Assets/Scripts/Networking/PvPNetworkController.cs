using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using SunnySettlers.Audio;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.UI;
using SunnySettlers.Visuals;
using SunnySettlers.World;

namespace SunnySettlers.Networking
{
    /// <summary>
    /// Host-authoritative Netcode for GameObjects replicator for 1v1 PvP (Host = Blue, Client = Red).
    /// Syncs deterministic WorldSeed, economies, 25-zone Fog bitmasks, batched building/unit/resource snapshots,
    /// arrow visuals, mutual pause state, and validated client build/demolish command RPCs.
    /// </summary>
    public class PvPNetworkController : NetworkBehaviour
    {
        public static PvPNetworkController Instance { get; private set; }

        public readonly NetworkVariable<int> WorldSeed = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> WinnerFaction = new NetworkVariable<byte>(
            (byte)Faction.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> MatchPhase = new NetworkVariable<byte>(
            (byte)PvPMatchPhase.WaitingForOpponent, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> RedClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<PvPEconomySnapshot> EconomyState = new NetworkVariable<PvPEconomySnapshot>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float _unitSyncTimer;
        private float _buildingSyncTimer;
        private float _resourceSyncTimer;
        private bool _buildingsDirty;
        private bool _hostMatchStarted;
        private bool _clientWorldInitialized;
        private bool _clientInitialFogApplied;
        private int _appliedClientSeed;

        private readonly Dictionary<int, BuildingInstance> _replicaBuildingsById = new Dictionary<int, BuildingInstance>();
        private readonly Dictionary<int, SettlerUnit> _replicaUnitsById = new Dictionary<int, SettlerUnit>();
        private readonly HashSet<int> _seenIdSet = new HashSet<int>();
        private readonly List<PvPBuildingSnapshot> _buildingSnapBuffer = new List<PvPBuildingSnapshot>(32);
        private readonly List<PvPUnitSnapshot> _unitSnapBuffer = new List<PvPUnitSnapshot>(96);
        private PvPBuildingSnapshot[] _buildingSnapArray = Array.Empty<PvPBuildingSnapshot>();
        private PvPUnitSnapshot[] _unitSnapArray = Array.Empty<PvPUnitSnapshot>();
        private byte[] _resourceAmountBuffer = Array.Empty<byte>();
        private PvPWildlifeSnapshot[] _wildlifeSnapBuffer = Array.Empty<PvPWildlifeSnapshot>();

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _unitSyncTimer = 0f;
            _buildingSyncTimer = 0f;
            _resourceSyncTimer = 0f;
            _buildingsDirty = false;
            _hostMatchStarted = false;
            _clientWorldInitialized = false;
            _clientInitialFogApplied = false;
            _appliedClientSeed = 0;

            if (IsServer)
            {
                RedClientId.Value = ulong.MaxValue;
                MatchPhase.Value = (byte)PvPMatchPhase.WaitingForOpponent;
                WinnerFaction.Value = (byte)Faction.None;
                WorldSeed.Value = 0;

                if (NetworkManager != null)
                {
                    NetworkManager.OnClientConnectedCallback += HandleServerClientConnected;
                    NetworkManager.OnClientDisconnectCallback += HandleServerClientDisconnected;

                    // Check if a remote client already connected before this NetworkObject spawned
                    IReadOnlyList<ulong> ids = NetworkManager.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (ids[i] != NetworkManager.ServerClientId)
                        {
                            HandleServerClientConnected(ids[i]);
                            break;
                        }
                    }
                }
            }
            else
            {
                WorldSeed.OnValueChanged += HandleClientSeedChanged;
                WinnerFaction.OnValueChanged += HandleClientWinnerChanged;
                MatchPhase.OnValueChanged += HandleClientPhaseChanged;
                EconomyState.OnValueChanged += HandleClientEconomyChanged;

                if (WorldSeed.Value != 0)
                {
                    InitializeClientMatch(WorldSeed.Value);
                }
            }
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this) Instance = null;
            CleanupBindings();

            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleServerClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleServerClientDisconnected;
            }
            else
            {
                WorldSeed.OnValueChanged -= HandleClientSeedChanged;
                WinnerFaction.OnValueChanged -= HandleClientWinnerChanged;
                MatchPhase.OnValueChanged -= HandleClientPhaseChanged;
                EconomyState.OnValueChanged -= HandleClientEconomyChanged;
            }
        }

        public override void OnDestroy()
        {
            base.OnDestroy();
            if (Instance == this) Instance = null;
            CleanupBindings();
        }

        private void CleanupBindings()
        {
            var director = SettlementDirector.Instance;
            if (director != null)
            {
                director.OnArrowFiredVisual -= HandleHostArrowFiredVisual;
            }

            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.OnNetworkPauseToggleRequested == RequestPauseToggleFromUI)
                    gm.OnNetworkPauseToggleRequested = null;
                if (gm.OnMatchEndedCallback == HandleHostMatchEnded)
                    gm.OnMatchEndedCallback = null;
                if (gm.OnMatchExitCleanup == HandleMatchExitCleanup)
                    gm.OnMatchExitCleanup = null;
            }

            var placement = FindAnyObjectByType<BuildPlacementController>();
            if (placement != null)
            {
                placement.OnCustomPlaceRequest = null;
                placement.OnCustomDemolishRequest = null;
            }
        }

        private void HandleServerClientConnected(ulong clientId)
        {
            if (!IsServer || clientId == NetworkManager.ServerClientId) return;

            if (RedClientId.Value != ulong.MaxValue && RedClientId.Value != clientId)
            {
                NetworkManager.DisconnectClient(clientId, "Match already has 2 players.");
                return;
            }

            RedClientId.Value = clientId;

            if (!_hostMatchStarted)
            {
                StartAuthoritativePvPMatch();
            }
            else
            {
                _buildingsDirty = true;
                PushEconomyAndFogState();
                PushBuildingsSnapshot();
                PushUnitsSnapshot();
                PushResourcesAndWildlifeSnapshot();
            }
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            if (clientId != RedClientId.Value) return;

            if (_hostMatchStarted && (PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Ended)
            {
                WinnerFaction.Value = (byte)Faction.Blue;
                MatchPhase.Value = (byte)PvPMatchPhase.Ended;
                NotifyMatchEndedRpc((byte)Faction.Blue);
                GameShellUI.Instance?.ShowToast("Red opponent disconnected — Blue wins by forfeit!", false);
                SettlementDirector.Instance?.EndMatch(true);
            }
        }

        public void StartAuthoritativePvPMatch(int? overrideSeed = null)
        {
            if (!IsServer) return;
            _hostMatchStarted = true;

            int seed = overrideSeed.HasValue
                ? Mathf.Max(1, Mathf.Abs(overrideSeed.Value))
                : (Mathf.Abs(Guid.NewGuid().GetHashCode()) | 1);

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.ConfigureMatch(MatchMode.OnlinePvPHost, Faction.Blue);
                gm.OnNetworkPauseToggleRequested = RequestPauseToggleFromUI;
                gm.OnMatchEndedCallback = HandleHostMatchEnded;
                gm.OnMatchExitCleanup = HandleMatchExitCleanup;
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director != null)
            {
                director.ResetForSeed(seed, Faction.Blue, authoritativeSim: true);
                director.OnArrowFiredVisual -= HandleHostArrowFiredVisual;
                director.OnArrowFiredVisual += HandleHostArrowFiredVisual;
            }

            var camCtrl = FindAnyObjectByType<DioramaCameraController>();
            camCtrl?.FocusOnFactionHome(Faction.Blue);

            BindPlacementHooks();

            WinnerFaction.Value = (byte)Faction.None;
            WorldSeed.Value = seed;
            MatchPhase.Value = (byte)PvPMatchPhase.Playing;

            gm?.StartNewGame();
            GameShellUI.Instance?.ShowToast("1v1 PvP Started! You command Blue Kingdom.", false);

            PushEconomyAndFogState();
            PushBuildingsSnapshot();
            PushUnitsSnapshot();
            PushResourcesAndWildlifeSnapshot();
        }

        private void BindPlacementHooks()
        {
            var placement = FindAnyObjectByType<BuildPlacementController>();
            if (placement == null) return;

            placement.OnCustomPlaceRequest = (type, pos) =>
            {
                RequestPlaceBuildingRpc((byte)type, pos);
                return true;
            };
            placement.OnCustomDemolishRequest = b =>
            {
                if (b == null || b.IsDestroyed) return false;
                RequestDemolishBuildingRpc(b.NetworkId);
                return true;
            };
        }

        private void HandleHostMatchEnded(bool hostBlueWon)
        {
            if (!IsServer) return;
            Faction winner = hostBlueWon ? Faction.Blue : Faction.Red;
            WinnerFaction.Value = (byte)winner;
            MatchPhase.Value = (byte)PvPMatchPhase.Ended;
            PushEconomyAndFogState();
            PushBuildingsSnapshot();
            NotifyMatchEndedRpc((byte)winner);
        }

        private void HandleMatchExitCleanup()
        {
            PvPSessionManager.Instance?.ShutdownImmediate();
        }

        private void HandleHostArrowFiredVisual(Vector3 start, Vector3 end)
        {
            if (!IsServer) return;
            if ((PvPMatchPhase)MatchPhase.Value == PvPMatchPhase.Playing)
            {
                SpawnArrowVisualRpc(start, end);
            }
        }

        public void RequestPauseToggleFromUI()
        {
            RequestTogglePauseRpc();
        }

        private Faction ResolveSenderFaction(ulong senderClientId)
        {
            if (senderClientId == NetworkManager.ServerClientId) return Faction.Blue;
            if (senderClientId == RedClientId.Value) return Faction.Red;
            return Faction.None;
        }

        [Rpc(SendTo.Server)]
        public void RequestPlaceBuildingRpc(byte buildingTypeByte, Vector3 worldPos, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            Faction senderFaction = ResolveSenderFaction(rpcParams.Receive.SenderClientId);
            if (senderFaction == Faction.None) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            BuildingType bType = (BuildingType)buildingTypeByte;
            bool ok = director.TryPlaceBuilding(senderFaction, bType, worldPos, out string feedback);
            if (ok)
            {
                _buildingsDirty = true;
                PushEconomyAndFogState();
            }

            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestDemolishBuildingRpc(int buildingNetworkId, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            Faction senderFaction = ResolveSenderFaction(rpcParams.Receive.SenderClientId);
            if (senderFaction == Faction.None) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            BuildingInstance target = director.FindBuildingByNetworkId(buildingNetworkId);
            if (target == null)
            {
                if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
                {
                    CommandFeedbackRpc("Building no longer exists.", true, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
                }
                return;
            }

            bool ok = director.TryDemolishBuilding(senderFaction, target, out string feedback);
            if (ok)
            {
                _buildingsDirty = true;
                PushEconomyAndFogState();
            }

            if (rpcParams.Receive.SenderClientId != NetworkManager.ServerClientId)
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(rpcParams.Receive.SenderClientId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestTogglePauseRpc(RpcParams rpcParams = default)
        {
            Faction senderFaction = ResolveSenderFaction(rpcParams.Receive.SenderClientId);
            if (senderFaction == Faction.None) return;

            PvPMatchPhase phase = (PvPMatchPhase)MatchPhase.Value;
            if (phase == PvPMatchPhase.Playing)
            {
                MatchPhase.Value = (byte)PvPMatchPhase.Paused;
                GameManager.Instance?.ApplyNetworkPause(true);
                BroadcastToastRpc($"{FactionUtility.GetDisplayName(senderFaction)} paused the match.", false);
            }
            else if (phase == PvPMatchPhase.Paused)
            {
                MatchPhase.Value = (byte)PvPMatchPhase.Playing;
                GameManager.Instance?.ApplyNetworkPause(false);
                BroadcastToastRpc($"{FactionUtility.GetDisplayName(senderFaction)} resumed the match.", false);
            }
        }

        [Rpc(SendTo.Everyone)]
        private void BroadcastToastRpc(string message, bool isAlert)
        {
            GameShellUI.Instance?.ShowToast(message, isAlert);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CommandFeedbackRpc(string message, bool isAlert, RpcParams rpcParams = default)
        {
            if (string.IsNullOrEmpty(message)) return;
            GameShellUI.Instance?.ShowToast(message, isAlert);
            if (isAlert)
            {
                ToyAudioManager.Instance?.PlayUiClick();
            }
        }

        [Rpc(SendTo.NotServer)]
        private void SpawnArrowVisualRpc(Vector3 start, Vector3 end)
        {
            var director = SettlementDirector.Instance;
            if (director != null && director.Fog != null && !director.Fog.IsPositionExplored(director.LocalFaction, end))
            {
                return;
            }
            ToyAudioManager.Instance?.PlayBowTwang(start);
            ArrowProjectile.Spawn(start, end, 22f, null);
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer || !_hostMatchStarted) return;

            PvPMatchPhase phase = (PvPMatchPhase)MatchPhase.Value;
            if (phase != PvPMatchPhase.Playing) return;

            bool hasRemoteClient = NetworkManager != null && NetworkManager.ConnectedClientsIds.Count > 1;
            if (!hasRemoteClient) return;

            float dt = Time.unscaledDeltaTime;

            PushEconomyAndFogState();

            _buildingSyncTimer += dt;
            if (_buildingsDirty || _buildingSyncTimer >= 1f / PvPConfig.BuildingSnapshotRateHz)
            {
                _buildingSyncTimer = 0f;
                _buildingsDirty = false;
                PushBuildingsSnapshot();
            }

            _unitSyncTimer += dt;
            if (_unitSyncTimer >= 1f / PvPConfig.UnitSnapshotRateHz)
            {
                _unitSyncTimer = 0f;
                PushUnitsSnapshot();
            }

            _resourceSyncTimer += dt;
            if (_resourceSyncTimer >= 1f / PvPConfig.ResourceSnapshotRateHz)
            {
                _resourceSyncTimer = 0f;
                PushResourcesAndWildlifeSnapshot();
            }
        }

        private void PushEconomyAndFogState()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.BlueEconomy == null || director.RedEconomy == null) return;

            var snap = new PvPEconomySnapshot
            {
                BlueWood = (short)director.BlueEconomy.Wood,
                BlueStone = (short)director.BlueEconomy.Stone,
                BlueFood = (short)director.BlueEconomy.Food,
                BlueReservedWood = (short)director.BlueEconomy.ReservedWood,
                BlueReservedStone = (short)director.BlueEconomy.ReservedStone,
                RedWood = (short)director.RedEconomy.Wood,
                RedStone = (short)director.RedEconomy.Stone,
                RedFood = (short)director.RedEconomy.Food,
                RedReservedWood = (short)director.RedEconomy.ReservedWood,
                RedReservedStone = (short)director.RedEconomy.ReservedStone,
                FedFlags = (byte)((director.IsFactionArmyFed(Faction.Blue) ? 1 : 0) | (director.IsFactionArmyFed(Faction.Red) ? 2 : 0)),
                BlueFogMask = director.Fog != null ? director.Fog.PackExploredBitmask(Faction.Blue) : uint.MaxValue,
                RedFogMask = director.Fog != null ? director.Fog.PackExploredBitmask(Faction.Red) : uint.MaxValue,
                MatchElapsedSeconds = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f
            };

            if (!EconomyState.Value.Equals(snap))
            {
                EconomyState.Value = snap;
            }
        }

        private void PushBuildingsSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            _buildingSnapBuffer.Clear();
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                if (b == null || b.IsDestroyed) continue;

                // Privacy: only send Barracks soldier training progress for the client's own faction (Red)
                byte trainProgressByte = 255;
                if (b.Type == BuildingType.Barracks && b.Owner == Faction.Red && b.State == BuildingState.Complete && b.IsTrainingSoldier)
                {
                    float duration = Mathf.Max(0.01f, GameConfig.GetSoldierTrainDuration(b.Owner));
                    trainProgressByte = PvPBuildingSnapshot.EncodeTrainProgress(true, b.TrainTimer / duration);
                }

                _buildingSnapBuffer.Add(new PvPBuildingSnapshot
                {
                    NetId = b.NetworkId,
                    Type = (byte)b.Type,
                    Owner = (byte)b.Owner,
                    State = (byte)b.State,
                    AlertKind = (byte)b.AlertKind,
                    Pos = b.transform.position,
                    Yaw = b.transform.eulerAngles.y,
                    BuildProgress = b.BuildProgress,
                    CurrentHp = b.CurrentHp,
                    MaxHp = b.MaxHp,
                    DeliveredWood = (byte)Mathf.Clamp(b.DeliveredWood, 0, 255),
                    DeliveredStone = (byte)Mathf.Clamp(b.DeliveredStone, 0, 255),
                    TrainProgressByte = trainProgressByte
                });
            }

            if (_buildingSnapArray.Length != _buildingSnapBuffer.Count)
            {
                _buildingSnapArray = _buildingSnapBuffer.Count == 0
                    ? Array.Empty<PvPBuildingSnapshot>()
                    : new PvPBuildingSnapshot[_buildingSnapBuffer.Count];
            }
            if (_buildingSnapBuffer.Count > 0)
            {
                _buildingSnapBuffer.CopyTo(_buildingSnapArray);
            }

            SyncBuildingsRpc(_buildingSnapArray);
        }

        private void PushUnitsSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            _unitSnapBuffer.Clear();
            for (int i = 0; i < director.Units.Count; i++)
            {
                SettlerUnit u = director.Units[i];
                if (u == null) continue;
                ResourceType? carried = u.CarriedResource;
                _unitSnapBuffer.Add(new PvPUnitSnapshot
                {
                    NetId = u.NetworkId,
                    Type = (byte)u.Type,
                    Owner = (byte)u.Owner,
                    GatherRole = (byte)u.GatherRole,
                    Anim = (byte)u.CurrentActionAnim,
                    CarriedRes = carried.HasValue ? (byte)((int)carried.Value + 1) : (byte)0,
                    Pos = u.transform.position,
                    Yaw = u.transform.eulerAngles.y,
                    HpRatio = u.MaxHealth > 0f ? Mathf.Clamp01(u.Health / u.MaxHealth) : 1f
                });
            }

            if (_unitSnapArray.Length != _unitSnapBuffer.Count)
            {
                _unitSnapArray = _unitSnapBuffer.Count == 0
                    ? Array.Empty<PvPUnitSnapshot>()
                    : new PvPUnitSnapshot[_unitSnapBuffer.Count];
            }
            if (_unitSnapBuffer.Count > 0)
            {
                _unitSnapBuffer.CopyTo(_unitSnapArray);
            }

            SyncUnitsRpc(_unitSnapArray);
        }

        private void PushResourcesAndWildlifeSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.World == null) return;

            List<ResourceNode> nodes = director.World.ResourceNodes;
            if (_resourceAmountBuffer.Length != nodes.Count)
            {
                _resourceAmountBuffer = nodes.Count == 0 ? Array.Empty<byte>() : new byte[nodes.Count];
            }
            for (int i = 0; i < nodes.Count; i++)
            {
                _resourceAmountBuffer[i] = nodes[i] != null ? (byte)Mathf.Clamp(nodes[i].RemainingAmount, 0, 255) : (byte)0;
            }

            List<WildlifeAgent> deer = director.World.Wildlife;
            if (_wildlifeSnapBuffer.Length != deer.Count)
            {
                _wildlifeSnapBuffer = deer.Count == 0 ? Array.Empty<PvPWildlifeSnapshot>() : new PvPWildlifeSnapshot[deer.Count];
            }
            for (int i = 0; i < deer.Count; i++)
            {
                WildlifeAgent w = deer[i];
                if (w == null)
                {
                    _wildlifeSnapBuffer[i] = default;
                    continue;
                }
                _wildlifeSnapBuffer[i] = new PvPWildlifeSnapshot
                {
                    Pos = w.transform.position,
                    Yaw = w.transform.eulerAngles.y,
                    Flags = (byte)((w.IsAlive ? 1 : 0) | (w.HasMeatPickup ? 2 : 0))
                };
            }

            SyncResourcesAndWildlifeRpc(_resourceAmountBuffer, _wildlifeSnapBuffer);
        }

        private void HandleClientSeedChanged(int previous, int current)
        {
            if (IsServer || current == 0) return;
            InitializeClientMatch(current);
        }

        private void InitializeClientMatch(int seed)
        {
            if (_clientWorldInitialized && _appliedClientSeed == seed) return;
            _clientWorldInitialized = true;
            _appliedClientSeed = seed;
            _replicaBuildingsById.Clear();
            _replicaUnitsById.Clear();

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.ConfigureMatch(MatchMode.OnlinePvPClient, Faction.Red);
                gm.OnNetworkPauseToggleRequested = RequestPauseToggleFromUI;
                gm.OnMatchExitCleanup = HandleMatchExitCleanup;
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director != null)
            {
                director.ResetForSeed(seed, Faction.Red, authoritativeSim: false);
            }

            var camCtrl = FindAnyObjectByType<DioramaCameraController>();
            camCtrl?.FocusOnFactionHome(Faction.Red);

            BindPlacementHooks();

            if (gm != null && gm.State != GameState.Playing)
            {
                gm.StartNewGame();
            }
            GameShellUI.Instance?.ShowToast("1v1 PvP Started! You command Red Kingdom.", false);

            ApplyEconomySnapshotToClient(EconomyState.Value);
            ApplyPhaseToClient((PvPMatchPhase)MatchPhase.Value);
        }

        private void HandleClientEconomyChanged(PvPEconomySnapshot previous, PvPEconomySnapshot current)
        {
            if (IsServer || !_clientWorldInitialized) return;
            ApplyEconomySnapshotToClient(current);
        }

        private void ApplyEconomySnapshotToClient(PvPEconomySnapshot snap)
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            director.BlueEconomy?.ApplyNetworkState(snap.BlueWood, snap.BlueStone, snap.BlueFood, snap.BlueReservedWood, snap.BlueReservedStone);
            director.RedEconomy?.ApplyNetworkState(snap.RedWood, snap.RedStone, snap.RedFood, snap.RedReservedWood, snap.RedReservedStone);
            director.SetArmyFedFromNetwork(snap.BlueFed, snap.RedFed);

            if (director.Fog != null)
            {
                uint prevLocalMask = _clientInitialFogApplied ? director.Fog.PackExploredBitmask(director.LocalFaction) : 0u;
                director.Fog.ApplyExploredBitmask(Faction.Blue, snap.BlueFogMask);
                director.Fog.ApplyExploredBitmask(Faction.Red, snap.RedFogMask);

                if (_clientInitialFogApplied)
                {
                    uint newlyRevealed = director.Fog.PackExploredBitmask(director.LocalFaction) & ~prevLocalMask;
                    if (newlyRevealed != 0u)
                    {
                        for (int bit = 0; bit < GameConfig.TotalZones; bit++)
                        {
                            if ((newlyRevealed & (1u << bit)) != 0u)
                            {
                                var zone = new Vector2Int(bit / GameConfig.ZoneGridCount, bit % GameConfig.ZoneGridCount);
                                Vector3 zonePos = director.Territory != null ? director.Territory.GetZoneCenter(zone) : Vector3.zero;
                                ToyAudioManager.Instance?.PlayZoneDiscovered(zonePos);
                                GameShellUI.Instance?.ShowToast($"Pathfinder revealed Zone ({zone.x},{zone.y})!", false);
                                break;
                            }
                        }
                    }
                }
                _clientInitialFogApplied = true;
            }

            GameManager.Instance?.SetMatchElapsedFromNetwork(snap.MatchElapsedSeconds);
        }

        public static bool TryResolveClientVictory(Faction winner, Faction localFaction, out bool clientWon)
            => PvPConfig.TryResolveClientVictory(winner, localFaction, out clientWon);

        private void TryApplyClientMatchEnd(Faction winner)
        {
            if (IsServer) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == GameState.Victory || gm.State == GameState.Defeat) return;
            if (!TryResolveClientVictory(winner, gm.LocalFaction, out bool clientWon)) return;
            gm.TriggerMatchEnd(clientWon);
        }

        private void HandleClientWinnerChanged(byte previous, byte current)
        {
            if (IsServer || !_clientWorldInitialized) return;
            if ((PvPMatchPhase)MatchPhase.Value == PvPMatchPhase.Ended)
            {
                TryApplyClientMatchEnd((Faction)current);
            }
        }

        private void HandleClientPhaseChanged(byte previous, byte current)
        {
            if (IsServer || !_clientWorldInitialized) return;
            ApplyPhaseToClient((PvPMatchPhase)current);
        }

        private void ApplyPhaseToClient(PvPMatchPhase phase)
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            if (phase == PvPMatchPhase.Paused && gm.State == GameState.Playing)
            {
                gm.ApplyNetworkPause(true);
            }
            else if (phase == PvPMatchPhase.Playing && gm.State == GameState.Paused)
            {
                gm.ApplyNetworkPause(false);
            }
            else if (phase == PvPMatchPhase.Ended)
            {
                TryApplyClientMatchEnd((Faction)WinnerFaction.Value);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void NotifyMatchEndedRpc(byte winnerFactionByte)
        {
            TryApplyClientMatchEnd((Faction)winnerFactionByte);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncBuildingsRpc(PvPBuildingSnapshot[] snapshots)
        {
            if (!_clientWorldInitialized || snapshots == null) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            _seenIdSet.Clear();
            bool topologyChanged = false;

            for (int i = 0; i < snapshots.Length; i++)
            {
                PvPBuildingSnapshot s = snapshots[i];
                _seenIdSet.Add(s.NetId);

                BuildingInstance inst;
                if (!_replicaBuildingsById.TryGetValue(s.NetId, out inst) || inst == null || inst.IsDestroyed)
                {
                    inst = director.SpawnNetworkReplicaBuilding(
                        s.NetId,
                        (BuildingType)s.Type,
                        (Faction)s.Owner,
                        (BuildingState)s.State,
                        s.Pos,
                        s.Yaw);
                    _replicaBuildingsById[s.NetId] = inst;
                    topologyChanged = true;
                }

                BuildingState prevState = inst.State;
                PvPBuildingSnapshot.DecodeTrainProgress(s.TrainProgressByte, out bool isTraining, out float trainProgress);
                inst.ApplyNetworkState(
                    (BuildingState)s.State,
                    s.BuildProgress,
                    s.CurrentHp,
                    s.MaxHp,
                    s.DeliveredWood,
                    s.DeliveredStone,
                    (BuildingAlertKind)s.AlertKind,
                    isTraining,
                    trainProgress);

                if (prevState != inst.State)
                {
                    topologyChanged = true;
                }
            }

            for (int i = director.Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance b = director.Buildings[i];
                if (b == null)
                {
                    director.Buildings.RemoveAt(i);
                    continue;
                }
                if (!_seenIdSet.Contains(b.NetworkId))
                {
                    _replicaBuildingsById.Remove(b.NetworkId);
                    director.Buildings.RemoveAt(i);
                    b.DestroyBuilding(true);
                    topologyChanged = true;
                }
            }

            if (topologyChanged)
            {
                director.Territory?.Recalculate(director.Buildings, director.ActiveAssaults);
                director.RefreshFogVisibility();
            }
        }

        [Rpc(SendTo.NotServer)]
        private void SyncUnitsRpc(PvPUnitSnapshot[] snapshots)
        {
            if (!_clientWorldInitialized || snapshots == null) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            _seenIdSet.Clear();
            for (int i = 0; i < snapshots.Length; i++)
            {
                PvPUnitSnapshot s = snapshots[i];
                _seenIdSet.Add(s.NetId);

                SettlerUnit unit;
                if (!_replicaUnitsById.TryGetValue(s.NetId, out unit) || unit == null)
                {
                    unit = director.SpawnNetworkReplicaUnit(
                        s.NetId,
                        (UnitType)s.Type,
                        (Faction)s.Owner,
                        (GathererRole)s.GatherRole,
                        s.Pos,
                        s.Yaw);
                    _replicaUnitsById[s.NetId] = unit;
                }

                ResourceType? carried = s.CarriedRes > 0 ? (ResourceType?)(s.CarriedRes - 1) : null;
                unit.ApplyNetworkState(s.Pos, s.Yaw, (UnitActionAnim)s.Anim, carried, s.HpRatio);

                if (director.Fog != null)
                {
                    bool vis = unit.Owner == director.LocalFaction || director.Fog.IsPositionExplored(director.LocalFaction, s.Pos);
                    unit.SetFogVisible(vis);
                }
            }

            for (int i = director.Units.Count - 1; i >= 0; i--)
            {
                SettlerUnit u = director.Units[i];
                if (u == null)
                {
                    director.Units.RemoveAt(i);
                    continue;
                }
                if (!_seenIdSet.Contains(u.NetworkId))
                {
                    _replicaUnitsById.Remove(u.NetworkId);
                    director.Units.RemoveAt(i);
                    Destroy(u.gameObject);
                }
            }
        }

        [Rpc(SendTo.NotServer)]
        private void SyncResourcesAndWildlifeRpc(byte[] nodeAmounts, PvPWildlifeSnapshot[] deerSnaps)
        {
            if (!_clientWorldInitialized) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.World == null) return;

            if (nodeAmounts != null)
            {
                List<ResourceNode> nodes = director.World.ResourceNodes;
                int count = Mathf.Min(nodeAmounts.Length, nodes.Count);
                for (int i = 0; i < count; i++)
                {
                    if (nodes[i] != null)
                    {
                        nodes[i].ApplyNetworkAmount(nodeAmounts[i]);
                    }
                }
            }

            if (deerSnaps != null)
            {
                List<WildlifeAgent> deer = director.World.Wildlife;
                int count = Mathf.Min(deerSnaps.Length, deer.Count);
                for (int i = 0; i < count; i++)
                {
                    if (deer[i] != null)
                    {
                        PvPWildlifeSnapshot ws = deerSnaps[i];
                        bool alive = (ws.Flags & 1) != 0;
                        bool hasMeat = (ws.Flags & 2) != 0;
                        deer[i].ApplyNetworkState(ws.Pos, ws.Yaw, alive, hasMeat);
                    }
                }
            }
        }
    }
}
