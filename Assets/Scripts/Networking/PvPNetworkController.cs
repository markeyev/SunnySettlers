using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;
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
    /// Server-authoritative Netcode for GameObjects replicator for 1v1 PvP.
    /// Supports both Client-Hosted Listen Server (Host = Blue, Client = Red) and headless Dedicated Server
    /// (0 local players, BlueClientId + RedClientId remote clients, ranked rules, per-client privacy).
    /// </summary>
    public class PvPNetworkController : NetworkBehaviour
    {
        public static PvPNetworkController Instance { get; private set; }

        [Serializable]
        private struct CoordinatorResultRequest
        {
            public string winnerFaction;
            public int winnerTeamId;
            public string reason;
            public float durationSeconds;
        }

        [Serializable]
        private struct CoordinatorResultResponse
        {
            public bool ok;
            public bool isRanked;
            public int blueBefore;
            public int blueAfter;
            public int blueDelta;
            public int redBefore;
            public int redAfter;
            public int redDelta;
            public string reason;
        }

        public readonly NetworkVariable<int> WorldSeed = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> WinnerFaction = new NetworkVariable<byte>(
            (byte)Faction.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> MatchPhase = new NetworkVariable<byte>(
            (byte)PvPMatchPhase.WaitingForOpponent, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> BlueClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> RedClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> GoldClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<ulong> PurpleClientId = new NetworkVariable<ulong>(
            ulong.MaxValue, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> MatchFormatByte = new NetworkVariable<byte>(
            (byte)MatchFormat.Duel1v1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<byte> PlayerCountByte = new NetworkVariable<byte>(
            2, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> IsDedicatedServerMatch = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<bool> IsRankedMatch = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        public readonly NetworkVariable<PvPEconomySnapshot> EconomyState = new NetworkVariable<PvPEconomySnapshot>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private float _unitSyncTimer;
        private float _buildingSyncTimer;
        private float _resourceSyncTimer;
        private float _fenceSyncTimer;
        private float _dedicatedWaitTimer;
        private bool _buildingsDirty;
        private bool _fencesDirty;
        private bool _hostMatchStarted;
        private bool _hostMatchEnded;
        private bool _resultReported;
        private bool _clientWorldInitialized;
        private bool _clientInitialFogApplied;
        private bool _clientAuthSent;
        private int _appliedClientSeed;
        private Faction _appliedClientFaction = Faction.None;
        private DedicatedServerLaunchConfig _dedicatedConfig;
        private MatchConfig _hostMatchConfig = MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, Faction.Blue, allHumanSeats: true);

        private string _matchBlueName = "Blue";
        private string _matchRedName = "Red";
        private string _matchGoldName = "Gold";
        private string _matchPurpleName = "Purple";
        private int _matchBlueElo = MatchmakingRatingUtility.StartingElo;
        private int _matchRedElo = MatchmakingRatingUtility.StartingElo;
        private int _matchGoldElo = MatchmakingRatingUtility.StartingElo;
        private int _matchPurpleElo = MatchmakingRatingUtility.StartingElo;
        private string _serverVersion = "";

        public bool IsDedicatedServerRuntime => IsServer && !IsClient;

        public void ConfigureMatchFormat(MatchConfig config)
        {
            _hostMatchConfig = config != null
                ? config.Clone()
                : MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, Faction.Blue, allHumanSeats: true);
            if (IsSpawned && IsServer)
            {
                MatchFormatByte.Value = (byte)_hostMatchConfig.Format;
                PlayerCountByte.Value = (byte)_hostMatchConfig.PlayerCount;
            }
        }

        public void ConfigureDedicatedServer(DedicatedServerLaunchConfig config)
        {
            _dedicatedConfig = config;
            if (_dedicatedConfig != null)
            {
                _hostMatchConfig = MatchQueueUtility.CreateMatchConfigForFormat(_dedicatedConfig.Format, Faction.None, allHumanSeats: true);
                _matchBlueName = _dedicatedConfig.BlueName;
                _matchRedName = _dedicatedConfig.RedName;
                _matchGoldName = _dedicatedConfig.GoldName;
                _matchPurpleName = _dedicatedConfig.PurpleName;
                _matchBlueElo = _dedicatedConfig.BlueElo;
                _matchRedElo = _dedicatedConfig.RedElo;
                _matchGoldElo = _dedicatedConfig.GoldElo;
                _matchPurpleElo = _dedicatedConfig.PurpleElo;
                _serverVersion = !string.IsNullOrEmpty(_dedicatedConfig.ServerVersion)
                    ? _dedicatedConfig.ServerVersion
                    : Application.version;
            }
        }

        private readonly Dictionary<int, BuildingInstance> _replicaBuildingsById = new Dictionary<int, BuildingInstance>();
        private readonly Dictionary<int, SettlerUnit> _replicaUnitsById = new Dictionary<int, SettlerUnit>();
        private readonly HashSet<int> _unitChunkSeenIds = new HashSet<int>();
        private readonly HashSet<int> _buildingChunkSeenIds = new HashSet<int>();
        private readonly List<PvPBuildingSnapshot> _buildingSnapBuffer = new List<PvPBuildingSnapshot>(32);
        private readonly List<PvPUnitSnapshot> _unitSnapBuffer = new List<PvPUnitSnapshot>(96);
        private readonly List<PvPZoneFenceSnapshot> _fenceSnapBuffer = new List<PvPZoneFenceSnapshot>(GameConfig.MaxTotalZones);
        private PvPBuildingSnapshot[] _buildingSnapArray = Array.Empty<PvPBuildingSnapshot>();
        private PvPBuildingSnapshot[] _buildingChunkArray = Array.Empty<PvPBuildingSnapshot>();
        private PvPUnitSnapshot[] _unitChunkArray = Array.Empty<PvPUnitSnapshot>();
        private PvPZoneFenceSnapshot[] _fenceSnapArray = Array.Empty<PvPZoneFenceSnapshot>();
        private byte[] _resourceAmountBuffer = Array.Empty<byte>();
        private PvPWildlifeSnapshot[] _wildlifeSnapBuffer = Array.Empty<PvPWildlifeSnapshot>();

        private uint _unitSnapSeq;
        private uint _buildingSnapSeq;
        private uint _resourceSnapSeq;
        private uint _fenceSnapSeq;
        private uint _lastUnitSnapSeq;
        private uint _unitChunkMask;
        private uint _lastBuildingSnapSeq;
        private uint _buildingChunkMask;
        private uint _lastResourceSnapSeq;
        private uint _lastFenceSnapSeq;
        private float _lastServerPacketRealtime = -1f;

        public float SecondsSinceLastServerSnapshot =>
            (!IsServer && IsSpawned && _clientWorldInitialized && _lastServerPacketRealtime > 0f)
                ? Mathf.Max(0f, Time.realtimeSinceStartup - _lastServerPacketRealtime)
                : 0f;

        public override void OnNetworkSpawn()
        {
            Instance = this;
            _unitSyncTimer = 0f;
            _buildingSyncTimer = 0f;
            _resourceSyncTimer = 0f;
            _fenceSyncTimer = 0f;
            _dedicatedWaitTimer = 0f;
            _buildingsDirty = false;
            _fencesDirty = false;
            _hostMatchStarted = false;
            _hostMatchEnded = false;
            _resultReported = false;
            _clientWorldInitialized = false;
            _clientInitialFogApplied = false;
            _clientAuthSent = false;
            _appliedClientSeed = 0;
            _appliedClientFaction = Faction.None;
            _unitSnapSeq = 0;
            _buildingSnapSeq = 0;
            _resourceSnapSeq = 0;
            _fenceSnapSeq = 0;
            _lastUnitSnapSeq = 0;
            _unitChunkMask = 0;
            _lastBuildingSnapSeq = 0;
            _buildingChunkMask = 0;
            _lastResourceSnapSeq = 0;
            _lastFenceSnapSeq = 0;
            _lastServerPacketRealtime = -1f;

            if (IsServer)
            {
                bool dedicated = !IsClient;
                _hostMatchConfig ??= MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, dedicated ? Faction.None : Faction.Blue, allHumanSeats: true);
                MatchFormatByte.Value = (byte)_hostMatchConfig.Format;
                PlayerCountByte.Value = (byte)Mathf.Clamp(_hostMatchConfig.PlayerCount, 2, FactionUtility.MaxPlayableFactions);
                IsDedicatedServerMatch.Value = dedicated;
                IsRankedMatch.Value = dedicated && _dedicatedConfig != null && _dedicatedConfig.Queue == MatchQueueType.Ranked;
                BlueClientId.Value = dedicated ? ulong.MaxValue : NetworkManager.ServerClientId;
                RedClientId.Value = ulong.MaxValue;
                GoldClientId.Value = ulong.MaxValue;
                PurpleClientId.Value = ulong.MaxValue;
                MatchPhase.Value = (byte)PvPMatchPhase.WaitingForOpponent;
                WinnerFaction.Value = (byte)Faction.None;
                WorldSeed.Value = 0;

                if (NetworkManager != null)
                {
                    NetworkManager.OnClientConnectedCallback += HandleServerClientConnected;
                    NetworkManager.OnClientDisconnectCallback += HandleServerClientDisconnected;

                    // Check if remote clients already connected before this NetworkObject spawned
                    IReadOnlyList<ulong> ids = NetworkManager.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (!IsClient || ids[i] != NetworkManager.ServerClientId)
                        {
                            HandleServerClientConnected(ids[i]);
                        }
                    }
                }
            }
            else
            {
                IsDedicatedServerMatch.OnValueChanged += HandleClientDedicatedModeChanged;
                BlueClientId.OnValueChanged += HandleClientSlotChanged;
                RedClientId.OnValueChanged += HandleClientSlotChanged;
                GoldClientId.OnValueChanged += HandleClientSlotChanged;
                PurpleClientId.OnValueChanged += HandleClientSlotChanged;
                MatchFormatByte.OnValueChanged += HandleClientMatchSettingByteChanged;
                PlayerCountByte.OnValueChanged += HandleClientMatchSettingByteChanged;
                WorldSeed.OnValueChanged += HandleClientSeedChanged;
                WinnerFaction.OnValueChanged += HandleClientWinnerChanged;
                MatchPhase.OnValueChanged += HandleClientPhaseChanged;
                EconomyState.OnValueChanged += HandleClientEconomyChanged;

                SendDedicatedAuthIfNeeded();
                TryInitializeClientMatch();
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
                IsDedicatedServerMatch.OnValueChanged -= HandleClientDedicatedModeChanged;
                BlueClientId.OnValueChanged -= HandleClientSlotChanged;
                RedClientId.OnValueChanged -= HandleClientSlotChanged;
                GoldClientId.OnValueChanged -= HandleClientSlotChanged;
                PurpleClientId.OnValueChanged -= HandleClientSlotChanged;
                MatchFormatByte.OnValueChanged -= HandleClientMatchSettingByteChanged;
                PlayerCountByte.OnValueChanged -= HandleClientMatchSettingByteChanged;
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
                director.OnMatchWinnerResolved -= HandleAuthoritativeMatchWinner;
                director.OnCombatNotice -= HandleHostCombatNotice;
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

        private MatchFormat GetEffectiveFormat() => IsServer
            ? (_hostMatchConfig != null ? _hostMatchConfig.Format : MatchFormat.Duel1v1)
            : (MatchFormat)MatchFormatByte.Value;

        private int GetEffectivePlayerCount() => IsServer
            ? (_hostMatchConfig != null ? _hostMatchConfig.PlayerCount : 2)
            : Mathf.Clamp(PlayerCountByte.Value, 2, FactionUtility.MaxPlayableFactions);

        private void FillActiveSeatFactions(List<Faction> dest)
        {
            dest.Clear();
            MatchConfig cfg = IsServer && _hostMatchConfig != null
                ? _hostMatchConfig
                : MatchQueueUtility.CreateMatchConfigForFormat(GetEffectiveFormat(), Faction.None, allHumanSeats: true);
            cfg.GetActiveFactions(dest);
        }

        private ulong GetClientIdForFaction(Faction faction)
        {
            switch (faction)
            {
                case Faction.Blue: return BlueClientId.Value;
                case Faction.Red: return RedClientId.Value;
                case Faction.Gold: return GoldClientId.Value;
                case Faction.Purple: return PurpleClientId.Value;
                default: return ulong.MaxValue;
            }
        }

        private void SetClientIdForFaction(Faction faction, ulong clientId)
        {
            switch (faction)
            {
                case Faction.Blue: BlueClientId.Value = clientId; break;
                case Faction.Red: RedClientId.Value = clientId; break;
                case Faction.Gold: GoldClientId.Value = clientId; break;
                case Faction.Purple: PurpleClientId.Value = clientId; break;
            }
        }

        private bool AreAllRequiredSeatsClaimed()
        {
            var active = new List<Faction>(4);
            FillActiveSeatFactions(active);
            for (int i = 0; i < active.Count; i++)
            {
                Faction f = active[i];
                if (_hostMatchConfig != null && _hostMatchConfig.IsAIControlled(f)) continue;
                if (GetClientIdForFaction(f) == ulong.MaxValue) return false;
            }
            return true;
        }

        private int CountClaimedHumanSeats()
        {
            var active = new List<Faction>(4);
            FillActiveSeatFactions(active);
            int count = 0;
            for (int i = 0; i < active.Count; i++)
            {
                if (GetClientIdForFaction(active[i]) != ulong.MaxValue) count++;
            }
            return count;
        }

        public bool StartPrivateMatchWithAIFill()
        {
            if (!IsServer || IsDedicatedServerRuntime || _hostMatchStarted) return false;
            var active = new List<Faction>(4);
            FillActiveSeatFactions(active);
            for (int i = 0; i < active.Count; i++)
            {
                Faction f = active[i];
                if (GetClientIdForFaction(f) == ulong.MaxValue && _hostMatchConfig != null)
                {
                    _hostMatchConfig.SetSeatController(f, SeatControllerKind.AI);
                }
            }
            StartAuthoritativePvPMatch();
            return true;
        }

        private bool RequiresTokenAuth =>
            _dedicatedConfig != null && _dedicatedConfig.HasAnyToken;

        private void HandleServerClientConnected(ulong clientId)
        {
            if (!IsServer) return;
            if (IsClient && clientId == NetworkManager.ServerClientId) return;

            var active = new List<Faction>(4);
            FillActiveSeatFactions(active);
            int maxPlayers = active.Count;

            if (IsDedicatedServerRuntime && RequiresTokenAuth)
            {
                if (AreAllRequiredSeatsClaimed() && ResolveSenderFaction(clientId) == Faction.None)
                {
                    NetworkManager.DisconnectClient(clientId, $"Match already has {maxPlayers} players.");
                }
                return;
            }

            if (ResolveSenderFaction(clientId) == Faction.None)
            {
                Faction openSeat = Faction.None;
                for (int i = 0; i < active.Count; i++)
                {
                    Faction cand = active[i];
                    if (_hostMatchConfig != null && _hostMatchConfig.IsAIControlled(cand)) continue;
                    if (GetClientIdForFaction(cand) == ulong.MaxValue)
                    {
                        openSeat = cand;
                        break;
                    }
                }

                if (openSeat == Faction.None)
                {
                    NetworkManager.DisconnectClient(clientId, $"Match already has {maxPlayers} players.");
                    return;
                }
                SetClientIdForFaction(openSeat, clientId);
            }

            if (IsDedicatedServerRuntime)
            {
                TryStartDedicatedMatchIfReady();
                return;
            }

            if (!_hostMatchStarted)
            {
                int claimed = CountClaimedHumanSeats();
                GameShellUI.Instance?.ShowToast($"Player joined ({claimed}/{maxPlayers}).", false);
                if (AreAllRequiredSeatsClaimed())
                {
                    StartAuthoritativePvPMatch();
                }
            }
            else
            {
                _buildingsDirty = true;
                _fencesDirty = true;
                PushEconomyAndFogState();
                PushBuildingsSnapshot(reliable: true);
                PushUnitsSnapshot();
                PushResourcesAndWildlifeSnapshot();
                PushZoneFencesSnapshot();
            }
        }

        [Rpc(SendTo.Server)]
        private void AuthenticateSlotRpc(string joinToken, RpcParams rpcParams = default)
        {
            if (!IsServer || !IsDedicatedServerRuntime) return;
            ulong senderId = rpcParams.Receive.SenderClientId;

            if (!RequiresTokenAuth)
            {
                HandleServerClientConnected(senderId);
                return;
            }

            string clean = joinToken ?? "";
            var active = new List<Faction>(4);
            FillActiveSeatFactions(active);
            Faction matchedFaction = Faction.None;
            for (int i = 0; i < active.Count; i++)
            {
                Faction f = active[i];
                string expectedTok = _dedicatedConfig.GetToken(f);
                if (!string.IsNullOrEmpty(expectedTok) && string.Equals(clean, expectedTok, StringComparison.Ordinal))
                {
                    matchedFaction = f;
                    break;
                }
            }

            if (matchedFaction == Faction.None)
            {
                NetworkManager.DisconnectClient(senderId, "Invalid match join token.");
                return;
            }

            ulong existing = GetClientIdForFaction(matchedFaction);
            if (existing != ulong.MaxValue && existing != senderId && NetworkManager.ConnectedClients.ContainsKey(existing))
            {
                NetworkManager.DisconnectClient(senderId, $"{FactionUtility.GetDisplayName(matchedFaction)} slot already claimed.");
                return;
            }

            SetClientIdForFaction(matchedFaction, senderId);
            TryStartDedicatedMatchIfReady();
        }

        private void TryStartDedicatedMatchIfReady()
        {
            if (!_hostMatchStarted && AreAllRequiredSeatsClaimed())
            {
                int? seedOverride = _dedicatedConfig != null && _dedicatedConfig.Seed > 0 ? _dedicatedConfig.Seed : (int?)null;
                StartAuthoritativePvPMatch(seedOverride);
            }
            else if (_hostMatchStarted)
            {
                _buildingsDirty = true;
                _fencesDirty = true;
                PushEconomyAndFogState();
                PushBuildingsSnapshot(reliable: true);
                PushUnitsSnapshot();
                PushResourcesAndWildlifeSnapshot();
                PushZoneFencesSnapshot();
            }
        }

        private void HandleServerClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;

            Faction disconnected = ResolveSenderFaction(clientId);
            if (disconnected == Faction.None) return;

            if (!_hostMatchStarted)
            {
                SetClientIdForFaction(disconnected, ulong.MaxValue);
                return;
            }

            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Ended)
            {
                int pc = GetEffectivePlayerCount();
                if (pc <= 2)
                {
                    Faction winner = FactionUtility.GetEnemy(disconnected);
                    CompleteAuthoritativeMatch(winner, "forfeit");
                    BroadcastToastRpc($"{FactionUtility.GetDisplayName(disconnected)} opponent disconnected — {FactionUtility.GetDisplayName(winner)} wins by forfeit!", false);

                    if (!IsDedicatedServerRuntime)
                    {
                        SettlementDirector.Instance?.EndMatchWithWinner(winner);
                    }
                    return;
                }

                SettlementDirector director = SettlementDirector.Instance;
                if (director != null)
                {
                    director.EliminateFaction(disconnected);
                    BroadcastToastRpc($"{FactionUtility.GetDisplayName(disconnected)} kingdom disconnected and fell!", true);
                    if (director.GetAliveTeamCount(out int winTeam) <= 1)
                    {
                        Faction winner = Faction.Blue;
                        var active = new List<Faction>(4);
                        FillActiveSeatFactions(active);
                        for (int i = 0; i < active.Count; i++)
                        {
                            if (!director.IsFactionEliminated(active[i]) && _hostMatchConfig.GetTeamId(active[i]) == winTeam)
                            {
                                winner = active[i];
                                break;
                            }
                        }
                        CompleteAuthoritativeMatch(winner, "forfeit");
                        if (!IsDedicatedServerRuntime)
                        {
                            director.EndMatchWithWinningTeam(winTeam);
                        }
                    }
                }
            }
        }

        public void StartAuthoritativePvPMatch(int? overrideSeed = null)
        {
            if (!IsServer) return;
            _hostMatchStarted = true;
            _hostMatchEnded = false;

            int seed = overrideSeed.HasValue
                ? Mathf.Max(1, Mathf.Abs(overrideSeed.Value))
                : (Mathf.Abs(Guid.NewGuid().GetHashCode()) | 1);

            bool dedicated = IsDedicatedServerRuntime;
            MatchMode serverMode = dedicated ? MatchMode.DedicatedServer : MatchMode.OnlinePvPHost;
            Faction serverFaction = dedicated ? Faction.None : Faction.Blue;

            MatchConfig matchCfg = _hostMatchConfig != null
                ? _hostMatchConfig.Clone()
                : MatchQueueUtility.CreateMatchConfigForFormat(MatchFormat.Duel1v1, serverFaction, allHumanSeats: true);
            matchCfg.LocalFaction = serverFaction;
            MatchFormatByte.Value = (byte)matchCfg.Format;
            PlayerCountByte.Value = (byte)matchCfg.PlayerCount;

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.ConfigureMatch(serverMode, matchCfg, IsRankedMatch.Value);
                gm.OnNetworkPauseToggleRequested = RequestPauseToggleFromUI;
                gm.OnMatchEndedCallback = HandleHostMatchEnded;
                gm.OnMatchExitCleanup = HandleMatchExitCleanup;
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director != null)
            {
                director.ResetForSeed(seed, Faction.Blue, authoritativeSim: true, matchConfig: matchCfg);
                director.OnArrowFiredVisual -= HandleHostArrowFiredVisual;
                director.OnArrowFiredVisual += HandleHostArrowFiredVisual;
                director.OnMatchWinnerResolved -= HandleAuthoritativeMatchWinner;
                director.OnMatchWinnerResolved += HandleAuthoritativeMatchWinner;
                director.OnCombatNotice -= HandleHostCombatNotice;
                director.OnCombatNotice += HandleHostCombatNotice;
            }

            if (!dedicated)
            {
                var camCtrl = FindAnyObjectByType<DioramaCameraController>();
                camCtrl?.FocusOnFactionHome(Faction.Blue);
                BindPlacementHooks();
            }
            else
            {
                string srvVer = !string.IsNullOrEmpty(_serverVersion) ? _serverVersion : Application.version;
                SyncMatchMetadataRpc(_matchBlueName, _matchBlueElo, _matchRedName, _matchRedElo, srvVer);
                Debug.Log($"[DedicatedServer] Match started | format={matchCfg.Format} | players={matchCfg.PlayerCount} | seed={seed} | queue={(IsRankedMatch.Value ? "ranked" : "casual")} | serverVersion={srvVer}");
            }

            WinnerFaction.Value = (byte)Faction.None;
            WorldSeed.Value = seed;
            MatchPhase.Value = (byte)PvPMatchPhase.Playing;

            gm?.StartNewGame();
            if (!dedicated)
            {
                string modeLabel = MatchQueueUtility.FormatToDisplayName(matchCfg.Format);
                GameShellUI.Instance?.ShowToast($"{modeLabel} Started! You command Blue Kingdom.", false);
            }

            PushEconomyAndFogState();
            PushBuildingsSnapshot(reliable: true);
            PushUnitsSnapshot();
            PushResourcesAndWildlifeSnapshot();
            PushZoneFencesSnapshot();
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
            placement.OnCustomSiegeMilitiaRequest = z =>
            {
                RequestSiegeMilitiaRpc((byte)z.x, (byte)z.y);
                return true;
            };
            placement.OnCustomSetRallyTowerRequest = tower =>
            {
                if (tower == null || tower.IsDestroyed || tower.NetworkId <= 0) return false;
                RequestSetRallyTowerRpc(tower.NetworkId);
                return true;
            };
        }

        private void HandleHostMatchEnded(bool hostBlueWon)
        {
            if (!IsServer) return;
            Faction winner = hostBlueWon ? Faction.Blue : Faction.Red;
            CompleteAuthoritativeMatch(winner, "conquest");
        }

        private void HandleAuthoritativeMatchWinner(Faction winner)
        {
            if (!IsServer || winner == Faction.None) return;
            CompleteAuthoritativeMatch(winner, "conquest");
        }

        private void CompleteAuthoritativeMatch(Faction winner, string reason)
        {
            if (!IsServer || _hostMatchEnded || (PvPMatchPhase)MatchPhase.Value == PvPMatchPhase.Ended) return;
            _hostMatchEnded = true;

            WinnerFaction.Value = (byte)winner;
            MatchPhase.Value = (byte)PvPMatchPhase.Ended;
            PushEconomyAndFogState();
            PushBuildingsSnapshot(reliable: true);
            NotifyMatchEndedRpc((byte)winner);

            if (IsDedicatedServerRuntime)
            {
                Debug.Log($"[DedicatedServer] Match ended | winner={winner} | reason={reason}");
                if (!_resultReported)
                {
                    _resultReported = true;
                    StartCoroutine(ReportMatchResultAndShutdownCoroutine(winner, reason));
                }
            }
        }

        private IEnumerator ReportMatchResultAndShutdownCoroutine(Faction winner, string reason)
        {
            float durationSec = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f;
            RankedResultSummary summary = new RankedResultSummary
            {
                IsRanked = IsRankedMatch.Value,
                WinnerFaction = (byte)winner,
                BlueBefore = _matchBlueElo,
                BlueAfter = _matchBlueElo,
                BlueDelta = 0,
                RedBefore = _matchRedElo,
                RedAfter = _matchRedElo,
                RedDelta = 0,
                Reason = reason
            };

            if (_dedicatedConfig != null &&
                !string.IsNullOrEmpty(_dedicatedConfig.CoordinatorUrl) &&
                !string.IsNullOrEmpty(_dedicatedConfig.MatchId))
            {
                string endpoint = $"{_dedicatedConfig.CoordinatorUrl}/internal/matches/{_dedicatedConfig.MatchId}/result";
                int winnerTeamId = _hostMatchConfig != null ? _hostMatchConfig.GetTeamId(winner) : (winner == Faction.Blue ? 0 : 1);
                string payload = JsonUtility.ToJson(new CoordinatorResultRequest
                {
                    winnerFaction = winner.ToString(),
                    winnerTeamId = winnerTeamId,
                    reason = reason,
                    durationSeconds = durationSec
                });

                byte[] bodyBytes = Encoding.UTF8.GetBytes(payload);
                using var req = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST);
                req.uploadHandler = new UploadHandlerRaw(bodyBytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(_dedicatedConfig.ServerSecret))
                {
                    req.SetRequestHeader("X-Server-Secret", _dedicatedConfig.ServerSecret);
                }
                req.timeout = 10;
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var resp = JsonUtility.FromJson<CoordinatorResultResponse>(req.downloadHandler.text);
                        if (resp.ok)
                        {
                            summary.IsRanked = resp.isRanked;
                            summary.BlueBefore = resp.blueBefore;
                            summary.BlueAfter = resp.blueAfter;
                            summary.BlueDelta = resp.blueDelta;
                            summary.RedBefore = resp.redBefore;
                            summary.RedAfter = resp.redAfter;
                            summary.RedDelta = resp.redDelta;
                            if (!string.IsNullOrEmpty(resp.reason)) summary.Reason = resp.reason;
                        }
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning($"[DedicatedServer] Could not parse coordinator result response: {ex.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[DedicatedServer] Failed to report match result: {req.error}");
                }
            }

            if (IsSpawned && NetworkManager != null && NetworkManager.IsListening)
            {
                NotifyRankedResultRpc(
                    summary.IsRanked,
                    summary.WinnerFaction,
                    summary.BlueBefore,
                    summary.BlueAfter,
                    summary.BlueDelta,
                    summary.RedBefore,
                    summary.RedAfter,
                    summary.RedDelta,
                    summary.Reason ?? "conquest");
            }

            yield return new WaitForSecondsRealtime(4.0f);
#if !UNITY_EDITOR
            Application.Quit(0);
#endif
        }

        private IEnumerator ReportMatchAbortedAndShutdownCoroutine()
        {
            Debug.Log("[DedicatedServer] Timed out waiting for both players; aborting match cleanly.");
            if (_dedicatedConfig != null &&
                !string.IsNullOrEmpty(_dedicatedConfig.CoordinatorUrl) &&
                !string.IsNullOrEmpty(_dedicatedConfig.MatchId))
            {
                string endpoint = $"{_dedicatedConfig.CoordinatorUrl}/internal/matches/{_dedicatedConfig.MatchId}/aborted";
                byte[] bodyBytes = Encoding.UTF8.GetBytes("{\"reason\":\"noshow\"}");
                using var req = new UnityWebRequest(endpoint, UnityWebRequest.kHttpVerbPOST);
                req.uploadHandler = new UploadHandlerRaw(bodyBytes);
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(_dedicatedConfig.ServerSecret))
                {
                    req.SetRequestHeader("X-Server-Secret", _dedicatedConfig.ServerSecret);
                }
                req.timeout = 8;
                yield return req.SendWebRequest();
            }

#if !UNITY_EDITOR
            Application.Quit(0);
#endif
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
            if (senderClientId == BlueClientId.Value) return Faction.Blue;
            if (!IsDedicatedServerRuntime && senderClientId == NetworkManager.ServerClientId) return Faction.Blue;
            if (senderClientId == RedClientId.Value) return Faction.Red;
            if (senderClientId == GoldClientId.Value) return Faction.Gold;
            if (senderClientId == PurpleClientId.Value) return Faction.Purple;
            return Faction.None;
        }

        private bool ShouldSendFeedbackToSender(ulong senderClientId)
        {
            return IsDedicatedServerRuntime || senderClientId != NetworkManager.ServerClientId;
        }

        [Rpc(SendTo.Server)]
        public void RequestPlaceBuildingRpc(byte buildingTypeByte, Vector3 worldPos, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            Faction senderFaction = ResolveSenderFaction(senderId);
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

            if (ShouldSendFeedbackToSender(senderId))
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(senderId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestSiegeMilitiaRpc(byte zoneX, byte zoneY, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            Faction senderFaction = ResolveSenderFaction(senderId);
            if (senderFaction == Faction.None) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            var zone = new Vector2Int(zoneX, zoneY);
            bool ok = director.TryStartMilitiaSiege(senderFaction, zone, out string feedback);
            if (ok)
            {
                _fencesDirty = true;
                PushEconomyAndFogState();
                PushZoneFencesSnapshot();
            }

            if (ShouldSendFeedbackToSender(senderId))
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(senderId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestSetRallyTowerRpc(int buildingNetworkId, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            Faction senderFaction = ResolveSenderFaction(senderId);
            if (senderFaction == Faction.None) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            BuildingInstance target = director.FindBuildingByNetworkId(buildingNetworkId);
            if (target == null)
            {
                if (ShouldSendFeedbackToSender(senderId))
                {
                    CommandFeedbackRpc("Watchtower no longer exists.", true, RpcTarget.Single(senderId, RpcTargetUse.Temp));
                }
                return;
            }

            bool ok = director.TrySetRallyWatchtower(senderFaction, target, out string feedback);
            if (ok)
            {
                PushEconomyAndFogState();
            }

            if (ShouldSendFeedbackToSender(senderId))
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(senderId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestDemolishBuildingRpc(int buildingNetworkId, RpcParams rpcParams = default)
        {
            if ((PvPMatchPhase)MatchPhase.Value != PvPMatchPhase.Playing) return;

            ulong senderId = rpcParams.Receive.SenderClientId;
            Faction senderFaction = ResolveSenderFaction(senderId);
            if (senderFaction == Faction.None) return;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            BuildingInstance target = director.FindBuildingByNetworkId(buildingNetworkId);
            if (target == null)
            {
                if (ShouldSendFeedbackToSender(senderId))
                {
                    CommandFeedbackRpc("Building no longer exists.", true, RpcTarget.Single(senderId, RpcTargetUse.Temp));
                }
                return;
            }

            bool ok = director.TryDemolishBuilding(senderFaction, target, out string feedback);
            if (ok)
            {
                _buildingsDirty = true;
                PushEconomyAndFogState();
            }

            if (ShouldSendFeedbackToSender(senderId))
            {
                CommandFeedbackRpc(feedback, !ok, RpcTarget.Single(senderId, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.Server)]
        public void RequestTogglePauseRpc(RpcParams rpcParams = default)
        {
            ulong senderId = rpcParams.Receive.SenderClientId;
            Faction senderFaction = ResolveSenderFaction(senderId);
            if (senderFaction == Faction.None) return;

            if (IsRankedMatch.Value)
            {
                if (ShouldSendFeedbackToSender(senderId))
                {
                    CommandFeedbackRpc("Pause is disabled in Ranked matches.", true, RpcTarget.Single(senderId, RpcTargetUse.Temp));
                }
                return;
            }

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

        private void HandleHostCombatNotice(CombatNotice notice)
        {
            if (!IsServer || !IsSpawned) return;
            CombatNoticeRpc(
                (byte)notice.Kind,
                (byte)notice.Attacker,
                (byte)notice.Defender,
                (byte)Mathf.Clamp(notice.Zone.x, 0, 255),
                (byte)Mathf.Clamp(notice.Zone.y, 0, 255),
                notice.Count,
                notice.Wood,
                notice.Stone);
        }

        [Rpc(SendTo.NotServer)]
        private void CombatNoticeRpc(
            byte kindByte,
            byte attackerByte,
            byte defenderByte,
            byte zoneX,
            byte zoneY,
            int count,
            int wood,
            int stone)
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            var notice = new CombatNotice
            {
                Kind = (CombatNoticeKind)kindByte,
                Attacker = (Faction)attackerByte,
                Defender = (Faction)defenderByte,
                Zone = new Vector2Int(zoneX, zoneY),
                Count = count,
                Wood = wood,
                Stone = stone
            };

            if (notice.Attacker == director.LocalFaction
                && (notice.Kind == CombatNoticeKind.BorderAttackStarted || notice.Kind == CombatNoticeKind.MilitiaSiegeStarted))
            {
                return;
            }

            director.ShowCombatNoticeForLocal(notice);
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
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
            if (!IsSpawned || !IsServer) return;

            float dt = Time.unscaledDeltaTime;
            if (!_hostMatchStarted)
            {
                if (IsDedicatedServerRuntime && !_resultReported && _dedicatedConfig != null && _dedicatedConfig.NoShowTimeoutSeconds > 0f)
                {
                    _dedicatedWaitTimer += dt;
                    if (_dedicatedWaitTimer >= _dedicatedConfig.NoShowTimeoutSeconds)
                    {
                        _resultReported = true;
                        StartCoroutine(ReportMatchAbortedAndShutdownCoroutine());
                    }
                }
                return;
            }

            PvPMatchPhase phase = (PvPMatchPhase)MatchPhase.Value;
            if (phase != PvPMatchPhase.Playing) return;

            int minClients = IsDedicatedServerRuntime ? 1 : 2;
            bool hasRemoteClient = NetworkManager != null && NetworkManager.ConnectedClientsIds.Count >= minClients;
            if (!hasRemoteClient) return;

            PushEconomyAndFogState();

            _buildingSyncTimer += dt;
            if (_buildingsDirty || _buildingSyncTimer >= 1f / PvPConfig.BuildingSnapshotRateHz)
            {
                bool dirty = _buildingsDirty;
                _buildingSyncTimer = 0f;
                _buildingsDirty = false;
                PushBuildingsSnapshot(reliable: dirty);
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

            _fenceSyncTimer += dt;
            if (_fencesDirty || _fenceSyncTimer >= 0.5f)
            {
                _fenceSyncTimer = 0f;
                _fencesDirty = false;
                PushZoneFencesSnapshot();
            }
        }

        private void PushZoneFencesSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.Fences == null) return;

            uint seq = ++_fenceSnapSeq;
            _fenceSnapBuffer.Clear();
            IReadOnlyList<ZoneFenceData> all = director.Fences.AllZones;
            for (int i = 0; i < all.Count; i++)
            {
                ZoneFenceData f = all[i];
                if (f == null) continue;
                if (!f.UnderSiege && f.CooldownRemaining <= 0.05f) continue;
                byte flags = (byte)(f.UnderSiege ? 1 : 0);
                _fenceSnapBuffer.Add(new PvPZoneFenceSnapshot
                {
                    ZoneX = (byte)f.Zone.x,
                    ZoneY = (byte)f.Zone.y,
                    Flags = flags,
                    CooldownRemaining = f.CooldownRemaining
                });
            }

            if (_fenceSnapArray.Length != _fenceSnapBuffer.Count)
            {
                _fenceSnapArray = _fenceSnapBuffer.Count == 0
                    ? Array.Empty<PvPZoneFenceSnapshot>()
                    : new PvPZoneFenceSnapshot[_fenceSnapBuffer.Count];
            }
            if (_fenceSnapBuffer.Count > 0)
            {
                _fenceSnapBuffer.CopyTo(_fenceSnapArray);
            }

            SyncZoneFencesRpc(seq, _fenceSnapArray);
        }

        private void PushEconomyAndFogState()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.BlueEconomy == null || director.RedEconomy == null) return;

            FactionEconomy b = director.BlueEconomy;
            FactionEconomy r = director.RedEconomy;
            FactionEconomy g = director.GoldEconomy;
            FactionEconomy p = director.PurpleEconomy;

            byte fedFlags = 0;
            byte elimFlags = 0;
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                if (director.IsFactionArmyFed(f)) fedFlags |= (byte)(1 << i);
                if (director.IsFactionEliminated(f)) elimFlags |= (byte)(1 << i);
            }

            var snap = new PvPEconomySnapshot
            {
                BlueWood = (short)b.Wood,
                BlueStone = (short)b.Stone,
                BlueFood = (short)b.Food,
                BlueReservedWood = (short)b.ReservedWood,
                BlueReservedStone = (short)b.ReservedStone,
                RedWood = (short)r.Wood,
                RedStone = (short)r.Stone,
                RedFood = (short)r.Food,
                RedReservedWood = (short)r.ReservedWood,
                RedReservedStone = (short)r.ReservedStone,
                GoldWood = g != null ? (short)g.Wood : (short)0,
                GoldStone = g != null ? (short)g.Stone : (short)0,
                GoldFood = g != null ? (short)g.Food : (short)0,
                GoldReservedWood = g != null ? (short)g.ReservedWood : (short)0,
                GoldReservedStone = g != null ? (short)g.ReservedStone : (short)0,
                PurpleWood = p != null ? (short)p.Wood : (short)0,
                PurpleStone = p != null ? (short)p.Stone : (short)0,
                PurpleFood = p != null ? (short)p.Food : (short)0,
                PurpleReservedWood = p != null ? (short)p.ReservedWood : (short)0,
                PurpleReservedStone = p != null ? (short)p.ReservedStone : (short)0,
                FedFlags = fedFlags,
                EliminatedFlags = elimFlags,
                BlueFogMask = director.Fog != null ? director.Fog.PackExploredBitmask64(Faction.Blue) : ulong.MaxValue,
                RedFogMask = director.Fog != null ? director.Fog.PackExploredBitmask64(Faction.Red) : ulong.MaxValue,
                GoldFogMask = director.Fog != null ? director.Fog.PackExploredBitmask64(Faction.Gold) : ulong.MaxValue,
                PurpleFogMask = director.Fog != null ? director.Fog.PackExploredBitmask64(Faction.Purple) : ulong.MaxValue,
                MatchElapsedSeconds = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f,
                BlueRallyTowerNetId = director.GetRallyWatchtowerNetId(Faction.Blue),
                RedRallyTowerNetId = director.GetRallyWatchtowerNetId(Faction.Red),
                GoldRallyTowerNetId = director.GetRallyWatchtowerNetId(Faction.Gold),
                PurpleRallyTowerNetId = director.GetRallyWatchtowerNetId(Faction.Purple)
            };

            if (!EconomyState.Value.Equals(snap))
            {
                EconomyState.Value = snap;
            }
        }

        private void PushBuildingsSnapshot(bool reliable = false)
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            uint seq = ++_buildingSnapSeq;
            if (IsDedicatedServerRuntime)
            {
                PushBuildingsSnapshotToClient(director, BlueClientId.Value, Faction.Blue, seq, reliable);
            }
            PushBuildingsSnapshotToClient(director, RedClientId.Value, Faction.Red, seq, reliable);
            PushBuildingsSnapshotToClient(director, GoldClientId.Value, Faction.Gold, seq, reliable);
            PushBuildingsSnapshotToClient(director, PurpleClientId.Value, Faction.Purple, seq, reliable);
        }

        private void PushBuildingsSnapshotToClient(SettlementDirector director, ulong targetClientId, Faction viewerFaction, uint seq, bool reliable)
        {
            if (targetClientId == ulong.MaxValue || NetworkManager == null || !NetworkManager.ConnectedClients.ContainsKey(targetClientId))
            {
                return;
            }

            _buildingSnapBuffer.Clear();
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                if (b == null || b.IsDestroyed) continue;

                // Privacy: only send Barracks soldier training progress for the receiving player's own/allied faction
                byte trainProgressByte = 255;
                if (b.Type == BuildingType.Barracks &&
                    (MatchmakingRatingUtility.ShouldExposeBarracksTrainProgress(b.Owner, viewerFaction) || director.AreAllies(b.Owner, viewerFaction)) &&
                    b.State == BuildingState.Complete &&
                    b.IsTrainingSoldier)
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

            var target = RpcTarget.Single(targetClientId, RpcTargetUse.Temp);
            if (reliable)
            {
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

                SyncBuildingsReliableRpc(seq, _buildingSnapArray, target);
                return;
            }

            int total = _buildingSnapBuffer.Count;
            byte totalChunks = (byte)PvPConfig.ComputeChunkCount(total, PvPConfig.MaxBuildingsPerUnreliableChunk);
            if (total == 0)
            {
                SyncBuildingsChunkRpc(seq, 0, 1, Array.Empty<PvPBuildingSnapshot>(), target);
                return;
            }

            for (byte c = 0; c < totalChunks; c++)
            {
                int start = c * PvPConfig.MaxBuildingsPerUnreliableChunk;
                int len = Mathf.Min(PvPConfig.MaxBuildingsPerUnreliableChunk, total - start);
                if (_buildingChunkArray.Length != len)
                {
                    _buildingChunkArray = new PvPBuildingSnapshot[len];
                }
                _buildingSnapBuffer.CopyTo(start, _buildingChunkArray, 0, len);
                SyncBuildingsChunkRpc(seq, c, totalChunks, _buildingChunkArray, target);
            }
        }

        private void PushUnitsSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            uint seq = ++_unitSnapSeq;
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

            int total = _unitSnapBuffer.Count;
            byte totalChunks = (byte)PvPConfig.ComputeChunkCount(total, PvPConfig.MaxUnitsPerUnreliableChunk);
            if (total == 0)
            {
                SyncUnitsChunkRpc(seq, 0, 1, Array.Empty<PvPUnitSnapshot>());
                return;
            }

            for (byte c = 0; c < totalChunks; c++)
            {
                int start = c * PvPConfig.MaxUnitsPerUnreliableChunk;
                int len = Mathf.Min(PvPConfig.MaxUnitsPerUnreliableChunk, total - start);
                if (_unitChunkArray.Length != len)
                {
                    _unitChunkArray = new PvPUnitSnapshot[len];
                }
                _unitSnapBuffer.CopyTo(start, _unitChunkArray, 0, len);
                SyncUnitsChunkRpc(seq, c, totalChunks, _unitChunkArray);
            }
        }

        private void PushResourcesAndWildlifeSnapshot()
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.World == null) return;

            uint seq = ++_resourceSnapSeq;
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

            SyncResourcesAndWildlifeRpc(seq, _resourceAmountBuffer, _wildlifeSnapBuffer);
        }

        private void HandleClientDedicatedModeChanged(bool previous, bool current)
        {
            if (IsServer) return;
            SendDedicatedAuthIfNeeded();
            TryInitializeClientMatch();
        }

        private void HandleClientSlotChanged(ulong previous, ulong current)
        {
            if (IsServer) return;
            TryInitializeClientMatch();
        }

        private void HandleClientSeedChanged(int previous, int current)
        {
            if (IsServer || current == 0) return;
            TryInitializeClientMatch();
        }

        private void HandleClientMatchSettingByteChanged(byte previous, byte current)
        {
            if (IsServer) return;
            TryInitializeClientMatch();
        }

        private void SendDedicatedAuthIfNeeded()
        {
            if (IsServer || !IsDedicatedServerMatch.Value || _clientAuthSent) return;
            _clientAuthSent = true;
            string token = PvPSessionManager.Instance != null ? PvPSessionManager.Instance.PendingJoinToken : "";
            AuthenticateSlotRpc(token ?? "");
        }

        private Faction ResolveLocalClientFaction()
        {
            if (NetworkManager == null) return Faction.None;
            ulong localId = NetworkManager.LocalClientId;
            if (localId == BlueClientId.Value) return Faction.Blue;
            if (localId == RedClientId.Value) return Faction.Red;
            if (localId == GoldClientId.Value) return Faction.Gold;
            if (localId == PurpleClientId.Value) return Faction.Purple;
            if (!IsDedicatedServerMatch.Value && GetEffectivePlayerCount() <= 2) return Faction.Red;
            return Faction.None;
        }

        private void TryInitializeClientMatch()
        {
            int seed = WorldSeed.Value;
            if (seed == 0) return;

            Faction localFaction = ResolveLocalClientFaction();
            if (localFaction == Faction.None) return;

            if (_clientWorldInitialized && _appliedClientSeed == seed && _appliedClientFaction == localFaction) return;
            _clientWorldInitialized = true;
            _appliedClientSeed = seed;
            _appliedClientFaction = localFaction;
            _replicaBuildingsById.Clear();
            _replicaUnitsById.Clear();

            bool isRanked = IsRankedMatch.Value;
            if (PvPSessionManager.Instance != null)
            {
                PvPSessionManager.Instance.ActiveMatchIsRanked = isRanked;
            }

            MatchConfig matchCfg = MatchQueueUtility.CreateMatchConfigForFormat(GetEffectiveFormat(), localFaction, allHumanSeats: true);
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.ConfigureMatch(MatchMode.OnlinePvPClient, matchCfg, isRanked);
                gm.OnNetworkPauseToggleRequested = RequestPauseToggleFromUI;
                gm.OnMatchExitCleanup = HandleMatchExitCleanup;
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director != null)
            {
                director.ResetForSeed(seed, localFaction, authoritativeSim: false, matchConfig: matchCfg);
            }

            var camCtrl = FindAnyObjectByType<DioramaCameraController>();
            camCtrl?.FocusOnFactionHome(localFaction);

            BindPlacementHooks();

            if (gm != null && gm.State != GameState.Playing)
            {
                gm.StartNewGame();
            }

            string factionName = FactionUtility.GetDisplayName(localFaction);
            string formatLabel = MatchQueueUtility.FormatToDisplayName(matchCfg.Format);
            string toast = matchCfg.PlayerCount >= 3
                ? $"{formatLabel} — You command {factionName} Kingdom!"
                : (isRanked
                    ? $"Ranked 1v1 ({_matchBlueName} [{_matchBlueElo}] vs {_matchRedName} [{_matchRedElo}]) — You command {factionName}!"
                    : $"1v1 Duel Started! You command {factionName} Kingdom.");
            GameShellUI.Instance?.ShowToast(toast, false);

            ApplyEconomySnapshotToClient(EconomyState.Value);
            ApplyPhaseToClient((PvPMatchPhase)MatchPhase.Value);
        }

        [Rpc(SendTo.NotServer)]
        private void SyncMatchMetadataRpc(string blueName, int blueElo, string redName, int redElo, string serverVersion)
        {
            _matchBlueName = string.IsNullOrEmpty(blueName) ? "Blue" : blueName;
            _matchRedName = string.IsNullOrEmpty(redName) ? "Red" : redName;
            _matchBlueElo = blueElo;
            _matchRedElo = redElo;
            if (!string.IsNullOrEmpty(serverVersion))
            {
                MatchmakingClient.Instance?.SetRemoteServerVersion(serverVersion);
            }
        }

        [Rpc(SendTo.NotServer)]
        private void NotifyRankedResultRpc(
            bool isRanked,
            byte winnerFaction,
            int blueBefore,
            int blueAfter,
            int blueDelta,
            int redBefore,
            int redAfter,
            int redDelta,
            string reason)
        {
            var summary = new RankedResultSummary
            {
                IsRanked = isRanked,
                WinnerFaction = winnerFaction,
                BlueBefore = blueBefore,
                BlueAfter = blueAfter,
                BlueDelta = blueDelta,
                RedBefore = redBefore,
                RedAfter = redAfter,
                RedDelta = redDelta,
                Reason = reason ?? "conquest"
            };
            if (PvPSessionManager.Instance != null)
            {
                PvPSessionManager.Instance.LastRankedResult = summary;
            }
            GameShellUI.Instance?.RefreshEndPanelWithRankedResult(summary);
        }

        private void HandleClientEconomyChanged(PvPEconomySnapshot previous, PvPEconomySnapshot current)
        {
            if (IsServer || !_clientWorldInitialized) return;
            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            ApplyEconomySnapshotToClient(current);
        }

        private void ApplyEconomySnapshotToClient(PvPEconomySnapshot snap)
        {
            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            director.BlueEconomy?.ApplyNetworkState(snap.BlueWood, snap.BlueStone, snap.BlueFood, snap.BlueReservedWood, snap.BlueReservedStone);
            director.RedEconomy?.ApplyNetworkState(snap.RedWood, snap.RedStone, snap.RedFood, snap.RedReservedWood, snap.RedReservedStone);
            director.GoldEconomy?.ApplyNetworkState(snap.GoldWood, snap.GoldStone, snap.GoldFood, snap.GoldReservedWood, snap.GoldReservedStone);
            director.PurpleEconomy?.ApplyNetworkState(snap.PurpleWood, snap.PurpleStone, snap.PurpleFood, snap.PurpleReservedWood, snap.PurpleReservedStone);

            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                director.SetArmyFedFromNetwork(f, snap.IsFed(f));
                director.SetRallyWatchtowerIdFromNetwork(f, snap.GetRallyTowerNetId(f));
                if (snap.IsEliminated(f) && !director.IsFactionEliminated(f))
                {
                    director.EliminateFaction(f);
                }
            }

            if (director.Fog != null)
            {
                ulong prevLocalMask = _clientInitialFogApplied ? director.Fog.PackExploredBitmask64(director.LocalFaction) : 0UL;
                director.Fog.ApplyExploredBitmask(Faction.Blue, snap.BlueFogMask);
                director.Fog.ApplyExploredBitmask(Faction.Red, snap.RedFogMask);
                if (snap.GoldFogMask != 0UL) director.Fog.ApplyExploredBitmask(Faction.Gold, snap.GoldFogMask);
                if (snap.PurpleFogMask != 0UL) director.Fog.ApplyExploredBitmask(Faction.Purple, snap.PurpleFogMask);

                if (_clientInitialFogApplied)
                {
                    ulong newlyRevealed = director.Fog.PackExploredBitmask64(director.LocalFaction) & ~prevLocalMask;
                    if (newlyRevealed != 0UL)
                    {
                        IReadOnlyList<Vector2Int> coords = director.World != null && director.World.Topology != null
                            ? director.World.Topology.AllZoneCoords
                            : null;
                        int count = coords != null ? Mathf.Min(coords.Count, 64) : GameConfig.TotalZones;
                        for (int bit = 0; bit < count; bit++)
                        {
                            if ((newlyRevealed & (1UL << bit)) != 0UL)
                            {
                                Vector2Int zone = coords != null
                                    ? coords[bit]
                                    : new Vector2Int(bit / GameConfig.ZoneGridCount, bit % GameConfig.ZoneGridCount);
                                Vector3 zonePos = director.Territory != null ? director.Territory.GetZoneCenter(zone) : Vector3.zero;
                                ToyAudioManager.Instance?.PlayZoneDiscovered(zonePos);
                                GameShellUI.Instance?.ShowToast("Pathfinder explored new territory!", false);
                                break;
                            }
                        }
                    }
                }
                _clientInitialFogApplied = true;
            }

            GameManager.Instance?.SetMatchElapsedFromNetwork(snap.MatchElapsedSeconds);
            director.SyncBridgesOpenFromMatchTime(spawnEffects: true);
        }

        public static bool TryResolveClientVictory(Faction winner, Faction localFaction, out bool clientWon)
            => PvPConfig.TryResolveClientVictory(winner, localFaction, out clientWon);

        private void TryApplyClientMatchEnd(Faction winner)
        {
            if (IsServer) return;
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.State == GameState.Victory || gm.State == GameState.Defeat) return;
            if (!PvPConfig.TryResolveClientVictory(winner, gm.LocalFaction, gm.CurrentMatchConfig, out bool clientWon)) return;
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

        [Rpc(SendTo.SpecifiedInParams)]
        private void SyncBuildingsReliableRpc(uint seq, PvPBuildingSnapshot[] snapshots, RpcParams rpcParams = default)
        {
            if (!_clientWorldInitialized || snapshots == null) return;
            if (seq < _lastBuildingSnapSeq) return;

            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            _lastBuildingSnapSeq = seq;
            _buildingChunkMask = uint.MaxValue;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            _buildingChunkSeenIds.Clear();
            bool topologyChanged = false;
            for (int i = 0; i < snapshots.Length; i++)
            {
                topologyChanged |= ApplyBuildingSnapshotEntry(director, snapshots[i], _buildingChunkSeenIds);
            }
            topologyChanged |= PruneMissingReplicaBuildings(director, _buildingChunkSeenIds);

            if (topologyChanged)
            {
                director.Territory?.Recalculate(director.Buildings, director.ActiveAssaults);
                director.RefreshFogVisibility();
            }
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void SyncBuildingsChunkRpc(uint seq, byte chunkIndex, byte totalChunks, PvPBuildingSnapshot[] chunk, RpcParams rpcParams = default)
        {
            if (!_clientWorldInitialized || chunk == null || totalChunks == 0 || chunkIndex >= 32) return;
            if (seq < _lastBuildingSnapSeq) return;

            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            if (seq > _lastBuildingSnapSeq)
            {
                _lastBuildingSnapSeq = seq;
                _buildingChunkMask = 0u;
                _buildingChunkSeenIds.Clear();
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            bool topologyChanged = false;
            for (int i = 0; i < chunk.Length; i++)
            {
                topologyChanged |= ApplyBuildingSnapshotEntry(director, chunk[i], _buildingChunkSeenIds);
            }

            _buildingChunkMask |= 1u << chunkIndex;
            if ((_buildingChunkMask & PvPConfig.FullChunkMask(totalChunks)) == PvPConfig.FullChunkMask(totalChunks))
            {
                topologyChanged |= PruneMissingReplicaBuildings(director, _buildingChunkSeenIds);
            }

            if (topologyChanged)
            {
                director.Territory?.Recalculate(director.Buildings, director.ActiveAssaults);
                director.RefreshFogVisibility();
            }
        }

        private bool ApplyBuildingSnapshotEntry(SettlementDirector director, PvPBuildingSnapshot s, HashSet<int> seenIds)
        {
            seenIds.Add(s.NetId);
            bool topologyChanged = false;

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

            return topologyChanged || prevState != inst.State;
        }

        private bool PruneMissingReplicaBuildings(SettlementDirector director, HashSet<int> seenIds)
        {
            bool topologyChanged = false;
            for (int i = director.Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance b = director.Buildings[i];
                if (b == null)
                {
                    director.Buildings.RemoveAt(i);
                    continue;
                }
                if (!seenIds.Contains(b.NetworkId))
                {
                    _replicaBuildingsById.Remove(b.NetworkId);
                    director.Buildings.RemoveAt(i);
                    b.DestroyBuilding(true);
                    topologyChanged = true;
                }
            }
            return topologyChanged;
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void SyncUnitsChunkRpc(uint seq, byte chunkIndex, byte totalChunks, PvPUnitSnapshot[] chunk)
        {
            if (!_clientWorldInitialized || chunk == null || totalChunks == 0 || chunkIndex >= 32) return;
            if (seq < _lastUnitSnapSeq) return;

            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            if (seq > _lastUnitSnapSeq)
            {
                _lastUnitSnapSeq = seq;
                _unitChunkMask = 0u;
                _unitChunkSeenIds.Clear();
            }

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null) return;

            for (int i = 0; i < chunk.Length; i++)
            {
                PvPUnitSnapshot s = chunk[i];
                _unitChunkSeenIds.Add(s.NetId);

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

            _unitChunkMask |= 1u << chunkIndex;
            if ((_unitChunkMask & PvPConfig.FullChunkMask(totalChunks)) == PvPConfig.FullChunkMask(totalChunks))
            {
                for (int i = director.Units.Count - 1; i >= 0; i--)
                {
                    SettlerUnit u = director.Units[i];
                    if (u == null)
                    {
                        director.Units.RemoveAt(i);
                        continue;
                    }
                    if (!_unitChunkSeenIds.Contains(u.NetworkId))
                    {
                        _replicaUnitsById.Remove(u.NetworkId);
                        director.Units.RemoveAt(i);
                        Destroy(u.gameObject);
                    }
                }
            }
        }

        [Rpc(SendTo.NotServer, Delivery = RpcDelivery.Unreliable)]
        private void SyncResourcesAndWildlifeRpc(uint seq, byte[] nodeAmounts, PvPWildlifeSnapshot[] deerSnaps)
        {
            if (!_clientWorldInitialized) return;
            if (seq <= _lastResourceSnapSeq) return;

            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            _lastResourceSnapSeq = seq;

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

        [Rpc(SendTo.NotServer)]
        private void SyncZoneFencesRpc(uint seq, PvPZoneFenceSnapshot[] snapshots)
        {
            if (!_clientWorldInitialized) return;
            if (seq < _lastFenceSnapSeq) return;

            _lastServerPacketRealtime = Time.realtimeSinceStartup;
            _lastFenceSnapSeq = seq;

            SettlementDirector director = SettlementDirector.Instance;
            if (director == null || director.Fences == null) return;

            var seen = new HashSet<Vector2Int>();
            if (snapshots != null)
            {
                for (int i = 0; i < snapshots.Length; i++)
                {
                    PvPZoneFenceSnapshot s = snapshots[i];
                    var z = new Vector2Int(s.ZoneX, s.ZoneY);
                    seen.Add(z);
                    director.Fences.ApplyNetworkSnapshot(z, s.UnderSiege, s.CooldownRemaining);
                }
            }

            IReadOnlyList<ZoneFenceData> all = director.Fences.AllZones;
            for (int i = 0; i < all.Count; i++)
            {
                ZoneFenceData f = all[i];
                if (f != null && !seen.Contains(f.Zone) && (f.UnderSiege || f.CooldownRemaining > 0f))
                {
                    director.Fences.ApplyNetworkSnapshot(f.Zone, false, 0f);
                }
            }
            for (int i = 0; i < director.Buildings.Count; i++)
            {
                BuildingInstance b = director.Buildings[i];
                if (b != null && !b.IsDestroyed && b.Type == BuildingType.MilitiaGarrison && b.State == BuildingState.Complete)
                {
                    ZoneFenceData zd = director.Fences.GetZoneData(b.ZoneCoord);
                    b.IsUnderMilitiaSiege = zd != null && zd.UnderSiege;
                }
            }
            director.Fences.RefreshFogVisibility();
        }
    }
}
