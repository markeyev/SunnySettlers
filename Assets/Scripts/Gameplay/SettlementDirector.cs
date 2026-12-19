using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Audio;
using SunnySettlers.Core;
using SunnySettlers.Visuals;
using SunnySettlers.World;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Central simulation coordinator for both Blue (Player) and Red (AI) kingdoms:
    /// manages economies, autonomous job matching, Defense Tower assaults, territory flips, and win/loss.
    /// </summary>
    public class SettlementDirector : MonoBehaviour
    {
        public static SettlementDirector Instance { get; private set; }

        public DioramaWorldBuilder World { get; private set; }
        public TerritorySystem Territory { get; private set; }
        public FogOfWarSystem Fog { get; private set; }
        public ZoneFenceSystem Fences { get; private set; }

        public MatchConfig MatchConfig { get; private set; } = MatchConfig.Create1v1();
        public FactionEconomy BlueEconomy => _economies[0];
        public FactionEconomy RedEconomy => _economies[1];
        public FactionEconomy GoldEconomy => _economies[2];
        public FactionEconomy PurpleEconomy => _economies[3];
        public Faction LocalFaction { get; private set; } = Faction.Blue;
        public Faction EnemyFaction => FactionUtility.GetEnemy(LocalFaction);
        public FactionEconomy LocalEconomy => GetEconomy(LocalFaction);
        public bool IsAuthoritativeSimulation { get; set; } = true;

        public readonly List<BuildingInstance> Buildings = new List<BuildingInstance>();
        public readonly List<SettlerUnit> Units = new List<SettlerUnit>();
        public readonly List<AssaultOperation> ActiveAssaults = new List<AssaultOperation>();
        public readonly List<MilitiaSiegeOperation> ActiveMilitiaSieges = new List<MilitiaSiegeOperation>();

        public int PlayerBuildingsBuilt { get; private set; }
        public int PlayerBattlesWon { get; private set; }
        public int PlayerAssaultsLost { get; private set; }
        public bool IsCombatActive { get; private set; }
        public Vector3 CombatCenter { get; private set; }
        public int ActiveFighterCount { get; private set; }

        public event Action<string, bool> OnStatusToast;
        public event Action<CombatNotice> OnCombatNotice;
        public event Action<Vector3, Vector3> OnArrowFiredVisual;
        public event Action<Faction> OnMatchWinnerResolved;

        private Transform _buildingsRoot;
        private Transform _unitsRoot;
        private int _nextBuildingNetId = 1;
        private int _nextUnitNetId = 1;
        private int _nextMilitiaSiegeId = 1;
        private float _replenishTimer;
        private float _alertCheckTimer;
        private float _fogVisTimer;
        private float _upkeepTimer;
        private readonly UnitSpatialGrid _unitGrid = new UnitSpatialGrid(4f, 128);
        private readonly List<SettlerUnit> _spatialQueryScratch = new List<SettlerUnit>(64);
        private readonly List<SettlerUnit> _soldierScratch = new List<SettlerUnit>(32);
        private readonly List<SettlerUnit> _defenderScratch = new List<SettlerUnit>(32);
        private readonly List<BuildingInstance> _peacefulGuardScratch = new List<BuildingInstance>(16);
        private readonly List<BuildingInstance> _anyGuardScratch = new List<BuildingInstance>(16);
        private readonly List<BuildingObstacle> _buildingObstaclesScratch = new List<BuildingObstacle>(64);
        private int _buildingObstaclesFrame = -1;
        private int _buildingObstaclesCount = -1;
        private bool _buildingObstaclesDirty = true;
        private Func<Vector3, Vector2Int> _worldToZoneFunc;
        private static readonly string NeedTrainCostStr = $"Need {GameConfig.SoldierTrainFoodCost}F + {GameConfig.SoldierTrainWoodCost}W";
        private static string[] _trainingPctStrings;
        private int _unitGridFrame = -1;
        private int _unitGridCount = -1;
        private readonly FactionEconomy[] _economies = new FactionEconomy[FactionUtility.MaxPlayableFactions];
        private readonly bool[] _armyFed = { true, true, true, true };
        private readonly bool[] _eliminated = new bool[FactionUtility.MaxPlayableFactions];
        private readonly BuildingInstance[] _rallyWatchtowers = new BuildingInstance[FactionUtility.MaxPlayableFactions];
        private readonly int[] _networkRallyWatchtowerIds = new int[FactionUtility.MaxPlayableFactions];
        private readonly List<Faction> _activeFactionsScratch = new List<Faction>(FactionUtility.MaxPlayableFactions);
        private readonly int[] _soldiersByFaction = new int[FactionUtility.MaxPlayableFactions];
        private readonly int[] _trainingByFaction = new int[FactionUtility.MaxPlayableFactions];
        private readonly int[] _maxSoldiersByFaction = new int[FactionUtility.MaxPlayableFactions];
        private float _lastCombatTime = -99f;
        private Vector3 _lastCombatPos;
        private bool _matchEnded;

        public bool IsFactionArmyFed(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 && idx < _armyFed.Length ? _armyFed[idx] : true;
        }

        public bool AreAllies(Faction a, Faction b) => MatchConfig != null ? MatchConfig.AreAllies(a, b) : (a != Faction.None && a == b);
        public bool AreEnemies(Faction a, Faction b) => MatchConfig != null ? MatchConfig.AreEnemies(a, b) : (a != Faction.None && b != Faction.None && a != b);
        public bool IsFactionActive(Faction faction) => MatchConfig != null ? MatchConfig.IsFactionActive(faction) : (faction == Faction.Blue || faction == Faction.Red);
        public bool IsFactionEliminated(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx < 0 || !IsFactionActive(faction) || _eliminated[idx];
        }

        public Vector3 GetFactionTownHallDefaultPos(Faction faction)
        {
            if (World != null)
            {
                Vector3 pos = World.GetTownHallPos(faction);
                if (pos != Vector3.zero) return pos;
            }
            return GameConfig.GetDefaultTownHallPos(faction);
        }

        private void Awake()
        {
            Instance = this;
        }

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory, FogOfWarSystem fog = null, Faction localFaction = Faction.Blue, MatchConfig matchConfig = null)
        {
            World = world;
            Territory = territory;
            Fog = fog;
            MatchConfig = ResolveMatchConfig(matchConfig, localFaction);
            LocalFaction = MatchConfig.LocalFaction == Faction.None ? Faction.Blue : MatchConfig.LocalFaction;

            if (Fog != null)
            {
                Fog.OnZoneRevealed -= HandleZoneRevealed;
                Fog.SetMatchConfig(MatchConfig);
                Fog.OnZoneRevealed += HandleZoneRevealed;
                Fog.SetViewerFaction(LocalFaction);
            }
            Territory?.SetMatchConfig(MatchConfig);
            Territory?.SetViewerFaction(LocalFaction);

            Fences = gameObject.GetComponent<ZoneFenceSystem>() ?? gameObject.AddComponent<ZoneFenceSystem>();
            Fences.Initialize(World, Territory, Fog);
            Territory?.SetFenceSystem(Fences);
            Fences.SetViewerFaction(LocalFaction);

            _buildingsRoot = new GameObject("Buildings").transform;
            _buildingsRoot.SetParent(transform, false);
            _unitsRoot = new GameObject("SettlerUnits").transform;
            _unitsRoot.SetParent(transform, false);

            InitializeEconomiesAndStarterKingdoms(spawnStarterUnitsAndHalls: true);

            Territory.Recalculate(Buildings, ActiveAssaults);
            RefreshFogVisibility();
        }

        private MatchConfig ResolveMatchConfig(MatchConfig matchConfig, Faction localFaction)
        {
            MatchConfig resolved = matchConfig != null
                ? matchConfig.Clone()
                : (GameManager.Instance != null && GameManager.Instance.CurrentMatchConfig != null
                    ? GameManager.Instance.CurrentMatchConfig.Clone()
                    : MatchConfig.Create1v1(localFaction));
            if (localFaction != Faction.None)
                resolved.LocalFaction = localFaction;
            return resolved;
        }

        private void InitializeEconomiesAndStarterKingdoms(bool spawnStarterUnitsAndHalls)
        {
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                int w = f == Faction.Blue ? GameConfig.StartingBlueWood : GameConfig.StartingRedWood;
                int s = f == Faction.Blue ? GameConfig.StartingBlueStone : GameConfig.StartingRedStone;
                int fd = f == Faction.Blue ? GameConfig.StartingBlueFood : GameConfig.StartingRedFood;
                _economies[i] = new FactionEconomy(f, w, s, fd);
                _armyFed[i] = true;
                _eliminated[i] = !MatchConfig.IsFactionActive(f);
                _rallyWatchtowers[i] = null;
                _networkRallyWatchtowerIds[i] = 0;
            }

            if (!spawnStarterUnitsAndHalls)
                return;

            MatchConfig.GetActiveFactions(_activeFactionsScratch);
            for (int i = 0; i < _activeFactionsScratch.Count; i++)
            {
                Faction f = _activeFactionsScratch[i];
                SetupStarterKingdom(f, GetFactionTownHallDefaultPos(f));
            }
        }

        private void OnDestroy()
        {
            if (Fog != null)
            {
                Fog.OnZoneRevealed -= HandleZoneRevealed;
            }
        }

        public void SetLocalFaction(Faction localFaction)
        {
            LocalFaction = localFaction == Faction.None ? Faction.Blue : localFaction;
            Fog?.SetViewerFaction(LocalFaction);
            Territory?.SetViewerFaction(LocalFaction);
            Fences?.SetViewerFaction(LocalFaction);
            Territory?.Recalculate(Buildings, ActiveAssaults);
            RefreshFogVisibility();
        }

        public void NotifyArrowVisual(Vector3 start, Vector3 end)
        {
            OnArrowFiredVisual?.Invoke(start, end);
        }

        public BuildingInstance FindBuildingByNetworkId(int netId)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                if (Buildings[i] != null && !Buildings[i].IsDestroyed && Buildings[i].NetworkId == netId)
                {
                    return Buildings[i];
                }
            }
            return null;
        }

        public void SetArmyFedFromNetwork(bool blueFed, bool redFed)
        {
            _armyFed[0] = blueFed;
            _armyFed[1] = redFed;
        }

        public void SetArmyFedFromNetwork(Faction faction, bool fed)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx >= 0 && idx < _armyFed.Length)
                _armyFed[idx] = fed;
        }

        public bool AreBridgesOpen => World != null && World.AreBridgesOpen;
        public float BridgesOpenRemainingSeconds => AreBridgesOpen
            ? 0f
            : Mathf.Max(0f, GameConfig.BridgesOpenMatchSeconds - (GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f));

        public void SetBridgesOpenForTest(bool open)
        {
            if (World == null) return;
            World.SetBridgesOpen(open, false);
            Territory?.Recalculate(Buildings, ActiveAssaults);
        }

        public void SyncBridgesOpenFromMatchTime(bool spawnEffects = true)
        {
            if (World == null || World.AreBridgesOpen) return;
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.MatchElapsedSeconds < GameConfig.BridgesOpenMatchSeconds) return;

            World.SetBridgesOpen(true, spawnEffects: spawnEffects);
            Territory?.Recalculate(Buildings, ActiveAssaults);
            if (!GameManager.Instance.IsDedicatedServer)
            {
                ToyAudioManager.Instance?.PlayWarHorn(Vector3.zero);
                OnStatusToast?.Invoke("River Bridges Opened! You can now cross to the enemy shore!", false);
            }
        }

        public void ResetForSeed(int worldSeed, Faction localFaction, bool authoritativeSim, MatchConfig matchConfig = null)
        {
            for (int i = Buildings.Count - 1; i >= 0; i--)
            {
                if (Buildings[i] != null) Destroy(Buildings[i].gameObject);
            }
            Buildings.Clear();

            for (int i = Units.Count - 1; i >= 0; i--)
            {
                if (Units[i] != null) Destroy(Units[i].gameObject);
            }
            Units.Clear();
            ActiveAssaults.Clear();
            ActiveMilitiaSieges.Clear();
            System.Array.Clear(_rallyWatchtowers, 0, _rallyWatchtowers.Length);
            System.Array.Clear(_networkRallyWatchtowerIds, 0, _networkRallyWatchtowerIds.Length);

            _nextBuildingNetId = 1;
            _nextUnitNetId = 1;
            _nextMilitiaSiegeId = 1;
            _buildingObstaclesFrame = -1;
            _buildingObstaclesCount = -1;
            _buildingObstaclesDirty = true;
            _buildingObstaclesScratch.Clear();
            _matchEnded = false;
            PlayerBuildingsBuilt = 0;
            PlayerBattlesWon = 0;
            PlayerAssaultsLost = 0;
            IsCombatActive = false;
            ActiveFighterCount = 0;
            _replenishTimer = 0f;
            _alertCheckTimer = 0f;
            _fogVisTimer = 0f;
            _upkeepTimer = 0f;

            MatchConfig = ResolveMatchConfig(matchConfig, localFaction);
            LocalFaction = MatchConfig.LocalFaction == Faction.None ? Faction.Blue : MatchConfig.LocalFaction;
            IsAuthoritativeSimulation = authoritativeSim;

            if (World != null)
            {
                World.BuildWorld(worldSeed, MatchConfig != null ? MatchConfig.PlayerCount : 2);
                if (!authoritativeSim)
                {
                    for (int i = 0; i < World.ResourceNodes.Count; i++)
                    {
                        if (World.ResourceNodes[i] != null) World.ResourceNodes[i].IsNetworkReplica = true;
                    }
                    for (int i = 0; i < World.Wildlife.Count; i++)
                    {
                        if (World.Wildlife[i] != null) World.Wildlife[i].IsNetworkReplica = true;
                    }
                }
            }

            if (Territory != null)
            {
                Territory.Initialize(World);
                Territory.SetMatchConfig(MatchConfig);
                Territory.SetFogOfWar(Fog);
                Territory.SetViewerFaction(LocalFaction);
            }

            World?.SetBridgesOpen(false, false);

            if (Fog != null)
            {
                Fog.OnZoneRevealed -= HandleZoneRevealed;
                Fog.Initialize(World, Territory, LocalFaction, MatchConfig);
                Fog.OnZoneRevealed += HandleZoneRevealed;
            }

            Fences = gameObject.GetComponent<ZoneFenceSystem>() ?? gameObject.AddComponent<ZoneFenceSystem>();
            Fences.Initialize(World, Territory, Fog);
            Territory?.SetFenceSystem(Fences);
            Fences.SetViewerFaction(LocalFaction);

            InitializeEconomiesAndStarterKingdoms(authoritativeSim);

            Territory?.Recalculate(Buildings, ActiveAssaults);
            RefreshFogVisibility();
        }

        public BuildingInstance SpawnNetworkReplicaBuilding(int netId, BuildingType type, Faction owner, BuildingState state, Vector3 pos, float yaw)
        {
            var go = new GameObject($"BldgNet_{owner}_{type}_{netId}");
            go.transform.SetParent(_buildingsRoot, false);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var inst = go.AddComponent<BuildingInstance>();
            inst.Initialize(type, owner, state, pos);
            inst.NetworkId = netId;
            inst.IsNetworkReplica = true;
            inst.ZoneCoord = Territory != null ? Territory.WorldToZone(pos) : Vector2Int.zero;
            if (Fog != null)
            {
                inst.SetFogVisible(AreAllies(owner, LocalFaction) || Fog.IsZoneExplored(LocalFaction, inst.ZoneCoord));
            }
            Buildings.Add(inst);
            return inst;
        }

        public SettlerUnit SpawnNetworkReplicaUnit(int netId, UnitType type, Faction owner, GathererRole gatherRole, Vector3 pos, float yaw)
        {
            var go = new GameObject($"UnitNet_{owner}_{type}_{netId}");
            go.transform.SetParent(_unitsRoot, false);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var unit = go.AddComponent<SettlerUnit>();
            unit.Initialize(type, owner, pos, null, this, gatherRole);
            unit.NetworkId = netId;
            unit.IsNetworkReplica = true;
            if (Fog != null)
            {
                unit.SetFogVisible(owner == LocalFaction || Fog.IsPositionExplored(LocalFaction, pos));
            }
            Units.Add(unit);
            return unit;
        }

        private void HandleZoneRevealed(Faction faction, Vector2Int zone)
        {
            if (AreAllies(faction, LocalFaction))
            {
                Territory?.Recalculate(Buildings, ActiveAssaults);
                RefreshFogVisibility();
            }
        }

        public void RefreshFogVisibility(bool forceAll = true)
        {
            if (Fog == null) return;
            if (forceAll)
            {
                for (int i = 0; i < Buildings.Count; i++)
                {
                    BuildingInstance b = Buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    bool visible = AreAllies(b.Owner, LocalFaction) || Fog.IsZoneExplored(LocalFaction, b.ZoneCoord);
                    b.SetFogVisible(visible);
                }
            }

            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u == null || !u.IsAlive) continue;

                if (!forceAll && u.HasCachedFogState)
                {
                    if (AreAllies(u.Owner, LocalFaction)) continue;
                    Vector2Int curZone = Territory != null ? Territory.WorldToZone(u.transform.position) : Vector2Int.zero;
                    if (curZone == u.LastFogZone) continue;

                    u.LastFogZone = curZone;
                    bool visibleMoved = Fog.IsPositionExplored(LocalFaction, u.transform.position);
                    u.SetFogVisible(visibleMoved);
                    continue;
                }

                Vector2Int zone = Territory != null ? Territory.WorldToZone(u.transform.position) : Vector2Int.zero;
                u.LastFogZone = zone;
                u.HasCachedFogState = true;
                bool visible = AreAllies(u.Owner, LocalFaction) || Fog.IsPositionExplored(LocalFaction, u.transform.position);
                u.SetFogVisible(visible);
            }
        }

        public int GetBuildingCap(Faction faction, BuildingType type)
        {
            int ownedZones = Territory != null ? Mathf.Max(1, Territory.GetOwnedZoneCount(faction)) : 1;
            return GameConfig.GetMaxBuildingsAllowed(type, ownedZones);
        }

        public int GetStorageCap(Faction faction)
        {
            int ownedZones = Territory != null ? Mathf.Max(1, Territory.GetOwnedZoneCount(faction)) : 1;
            return GameConfig.GetStorageCap(ownedZones);
        }

        public FactionEconomy GetEconomy(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return (idx >= 0 && idx < _economies.Length) ? _economies[idx] : BlueEconomy;
        }

        private void SetupStarterKingdom(Faction faction, Vector3 hallPos)
        {
            BuildingInstance hall = SpawnBuildingInternal(BuildingType.TownHall, faction, BuildingState.Complete, hallPos);
            Vector3 front = hall.GetFrontEntryPoint();

            for (int i = 0; i < GameConfig.StartingCarriers; i++)
                SpawnUnit(UnitType.Carrier, faction, front + new Vector3((i - 0.5f) * 1.4f, 0f, -0.5f), hall);

            for (int i = 0; i < GameConfig.StartingBuilders; i++)
                SpawnUnit(UnitType.Builder, faction, front + new Vector3(-2.0f + i * 1.3f, 0f, -1.6f), hall);

            int startingSoldiers = GameConfig.GetStartingSoldiers(faction);
            for (int i = 0; i < startingSoldiers; i++)
                SpawnUnit(UnitType.Soldier, faction, front + new Vector3(1.5f + i * 1.2f, 0f, -1.5f), hall);
        }

        public bool TryPlaceBuilding(Faction faction, BuildingType type, Vector3 pos, out string feedback)
        {
            FactionEconomy econ = GetEconomy(faction);
            BuildingSpec spec = GameConfig.GetSpec(type);
            pos.y = World != null ? World.SampleBuildingBaseHeight(pos.x, pos.z, spec.FootprintRadius) : 0f;

            if (!Territory.IsValidBuildSpot(type, faction, pos, Buildings, ActiveAssaults, out bool isEnemyLandAssault, out string reason))
            {
                feedback = reason;
                return false;
            }

            if (!econ.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost))
            {
                feedback = $"Need {GameConfig.FormatBuildCost(spec.WoodCost, spec.StoneCost)}!";
                return false;
            }

            Vector2Int zone = Territory.WorldToZone(pos);

            if (isEnemyLandAssault)
            {
                GetAvailableSoldiers(faction, _soldierScratch);
                if (_soldierScratch.Count == 0)
                {
                    feedback = "Need at least 1 idle Soldier to attack an enemy zone!";
                    return false;
                }

                BuildingInstance enemyTower = Territory.FindAnyEnemyTowerOrHallInZone(zone, faction, Buildings);
                Faction defender = enemyTower != null ? enemyTower.Owner : Territory.GetZoneOwner(zone);
                if (!AreEnemies(faction, defender))
                {
                    feedback = "That zone is not held by a hostile kingdom!";
                    return false;
                }

                econ.TryReserve(spec.WoodCost, spec.StoneCost, spec.FoodCost);
                BuildingInstance contestedSite = SpawnBuildingInternal(BuildingType.DefenseTower, faction, BuildingState.AssaultContested, pos);
                contestedSite.ZoneCoord = zone;

                var assault = new AssaultOperation(zone, contestedSite, enemyTower, faction, defender, spec.WoodCost, spec.StoneCost);
                contestedSite.ActiveAssault = assault;

                bool capAiSquad = MatchConfig.IsAIControlled(faction) && (GameManager.Instance == null || !GameManager.Instance.IsOnlinePvP);
                int sendCount = capAiSquad
                    ? Mathf.Min(_soldierScratch.Count, GameConfig.RedMaxAssaultSquadSize)
                    : _soldierScratch.Count;

                for (int i = 0; i < sendCount; i++)
                {
                    _soldierScratch[i].AssignToAssault(assault, true);
                    assault.Attackers.Add(_soldierScratch[i]);
                }

                // Lock defending army roster to soldiers existing at attack launch (no mid-siege refills)
                GetAvailableSoldiers(defender, _defenderScratch);
                for (int i = 0; i < _defenderScratch.Count; i++)
                {
                    _defenderScratch[i].AssignToAssault(assault, false);
                    assault.Defenders.Add(_defenderScratch[i]);
                }

                ActiveAssaults.Add(assault);
                Territory.Recalculate(Buildings, ActiveAssaults);
                ToyAudioManager.Instance?.PlayWarHorn(pos);

                feedback = $"Army marching to attack {FactionUtility.GetDisplayName(defender)}! ({sendCount} Soldiers)";
                EmitCombatNotice(new CombatNotice
                {
                    Kind = CombatNoticeKind.BorderAttackStarted,
                    Attacker = faction,
                    Defender = defender,
                    Zone = zone,
                    Count = sendCount
                });
                return true;
            }

            // Normal friendly-land or adjacent-neutral tower blueprint placement
            econ.TryReserve(spec.WoodCost, spec.StoneCost, spec.FoodCost);
            BuildingInstance created = SpawnBuildingInternal(type, faction, BuildingState.Blueprint, pos);
            created.ZoneCoord = zone;
            ToyAudioManager.Instance?.PlayPlaceBlueprint(pos);
            feedback = $"{spec.DisplayName} blueprint placed!";
            if (faction == LocalFaction) OnStatusToast?.Invoke(feedback, false);
            return true;
        }

        public void InvalidateBuildingObstaclesCache() => _buildingObstaclesDirty = true;

        public IReadOnlyList<BuildingObstacle> GetBuildingObstacles()
        {
            if (_buildingObstaclesDirty || _buildingObstaclesFrame != Time.frameCount || _buildingObstaclesCount != Buildings.Count)
            {
                _buildingObstaclesScratch.Clear();
                for (int i = 0; i < Buildings.Count; i++)
                {
                    BuildingInstance b = Buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    if (b.State != BuildingState.Complete && b.State != BuildingState.UnderConstruction) continue;
                    float r = GameConfig.GetBuildingCollisionRadius(b.Type);
                    if (r <= 0.05f) continue;
                    _buildingObstaclesScratch.Add(new BuildingObstacle
                    {
                        CenterXZ = new Vector2(b.transform.position.x, b.transform.position.z),
                        Radius = r
                    });
                }
                _buildingObstaclesFrame = Time.frameCount;
                _buildingObstaclesCount = Buildings.Count;
                _buildingObstaclesDirty = false;
            }
            return _buildingObstaclesScratch;
        }

        public bool HasActiveMilitiaSiegeInZone(Vector2Int zone)
        {
            for (int i = 0; i < ActiveMilitiaSieges.Count; i++)
            {
                MilitiaSiegeOperation s = ActiveMilitiaSieges[i];
                if (s != null && !s.IsFinished && s.TargetZone == zone) return true;
            }
            return false;
        }

        public bool TryStartMilitiaSiege(Faction faction, Vector2Int zone, out string feedback)
        {
            if (Territory == null || !Territory.IsValidCoordPublic(zone))
            {
                feedback = "Invalid target zone!";
                return false;
            }

            BuildingInstance garrison = Territory.FindAnyEnemyMilitiaGarrisonInZone(zone, faction, Buildings);
            if (garrison == null || garrison.IsDestroyed || garrison.CurrentHp <= 0f)
            {
                feedback = "No active rival Militia Bellhouse in this zone!";
                return false;
            }
            Faction defender = garrison.Owner;

            if (World != null && !World.AreBridgesOpen && !World.IsOnFactionHomeSide(faction, garrison.transform.position))
            {
                feedback = $"River bridges open in {GameConfig.FormatCountdownMMSS(BridgesOpenRemainingSeconds)}!";
                return false;
            }

            if (!Territory.IsZoneAdjacentToFaction(zone, faction))
            {
                feedback = "Target zone must border your territory to attack!";
                return false;
            }

            GetAvailableSoldiers(faction, _soldierScratch);
            if (_soldierScratch.Count == 0)
            {
                feedback = "Need at least 1 idle Soldier to defeat the Militia!";
                return false;
            }

            MilitiaSiegeOperation existing = null;
            for (int i = 0; i < ActiveMilitiaSieges.Count; i++)
            {
                MilitiaSiegeOperation s = ActiveMilitiaSieges[i];
                if (s != null && !s.IsFinished && s.Attacker == faction && s.TargetZone == zone)
                {
                    existing = s;
                    break;
                }
            }

            bool capAiSquad = MatchConfig.IsAIControlled(faction) && (GameManager.Instance == null || !GameManager.Instance.IsOnlinePvP);
            int sendCount = capAiSquad
                ? Mathf.Min(_soldierScratch.Count, GameConfig.RedMaxAssaultSquadSize)
                : _soldierScratch.Count;

            if (existing != null)
            {
                for (int i = 0; i < sendCount; i++)
                {
                    _soldierScratch[i].AssignToMilitiaSiege(existing);
                    existing.Attackers.Add(_soldierScratch[i]);
                }
                feedback = $"Sent +{sendCount} Soldiers against {FactionUtility.GetDisplayName(defender)}'s Militia Bellhouse!";
                if (faction == LocalFaction) OnStatusToast?.Invoke(feedback, false);
                return true;
            }

            var siege = new MilitiaSiegeOperation(_nextMilitiaSiegeId++, faction, defender, zone, garrison);
            for (int i = 0; i < sendCount; i++)
            {
                _soldierScratch[i].AssignToMilitiaSiege(siege);
                siege.Attackers.Add(_soldierScratch[i]);
            }

            ActiveMilitiaSieges.Add(siege);
            garrison.IsUnderMilitiaSiege = true;
            garrison.MilitiaSiegeThreatPos = _soldierScratch[0].transform.position;
            Fences?.SetZoneUnderSiege(zone, true);
            Fences?.StartCooldown(zone);
            ToyAudioManager.Instance?.PlayWarHorn(garrison.transform.position);

            feedback = $"Soldiers marching to defeat {FactionUtility.GetDisplayName(defender)}'s Militia! ({sendCount} Soldiers)";
            EmitCombatNotice(new CombatNotice
            {
                Kind = CombatNoticeKind.MilitiaSiegeStarted,
                Attacker = faction,
                Defender = defender,
                Zone = zone,
                Count = sendCount
            });
            return true;
        }

        private BuildingInstance SpawnBuildingInternal(BuildingType type, Faction owner, BuildingState state, Vector3 pos)
        {
            if (World != null)
            {
                pos.y = World.SampleBuildingBaseHeight(pos.x, pos.z, GameConfig.GetSpec(type).FootprintRadius);
            }
            Vector2Int zone = Territory.WorldToZone(pos);
            var go = new GameObject($"Bldg_{owner}_{type}_{Buildings.Count}");
            go.transform.SetParent(_buildingsRoot, false);
            go.transform.rotation = Territory != null
                ? Territory.GetBuildingRotationFacingZoneCenter(pos, zone)
                : Quaternion.identity;
            var inst = go.AddComponent<BuildingInstance>();
            inst.NetworkId = _nextBuildingNetId++;
            inst.Initialize(type, owner, state, pos);
            inst.ZoneCoord = zone;
            if (Fog != null)
            {
                inst.SetFogVisible(AreAllies(owner, LocalFaction) || Fog.IsZoneExplored(LocalFaction, inst.ZoneCoord));
            }
            Buildings.Add(inst);
            return inst;
        }

        public SettlerUnit SpawnUnit(UnitType type, Faction owner, Vector3 pos, BuildingInstance home, GathererRole gatherRole = GathererRole.Woodcutter)
        {
            if (World != null) pos.y = World.SampleWalkHeight(pos.x, pos.z);
            var go = new GameObject($"Unit_{owner}_{type}_{Units.Count}");
            go.transform.SetParent(_unitsRoot, false);
            var unit = go.AddComponent<SettlerUnit>();
            unit.NetworkId = _nextUnitNetId++;
            unit.Initialize(type, owner, pos, home, this, gatherRole);
            if (Fog != null)
            {
                unit.SetFogVisible(owner == LocalFaction || Fog.IsPositionExplored(LocalFaction, pos));
            }
            Units.Add(unit);
            return unit;
        }

        public void OnBuildingCompleted(BuildingInstance b)
        {
            if (b == null) return;
            GetEconomy(b.Owner).ConsumeReserved(b.RequiredWood, b.RequiredStone);
            if (b.Owner == LocalFaction) PlayerBuildingsBuilt++;

            // Spawn specialist worker for production houses
            if (!b.HasAssignedProducer)
            {
                if (b.Type == BuildingType.Woodcutter)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Gatherer, b.Owner, b.GetFrontEntryPoint(), b, GathererRole.Woodcutter);
                }
                else if (b.Type == BuildingType.StoneQuarry)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Gatherer, b.Owner, b.GetFrontEntryPoint(), b, GathererRole.Stonemason);
                }
                else if (b.Type == BuildingType.HunterLodge)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Hunter, b.Owner, b.GetFrontEntryPoint(), b);
                }
                else if (b.Type == BuildingType.Farm)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Farmer, b.Owner, b.GetFrontEntryPoint(), b);
                }
                else if (b.Type == BuildingType.FishermanHut)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Fisherman, b.Owner, b.GetFrontEntryPoint(), b);
                }
                else if (b.Type == BuildingType.PathfinderLodge)
                {
                    b.HasAssignedProducer = true;
                    SpawnUnit(UnitType.Pathfinder, b.Owner, b.GetFrontEntryPoint(), b);
                }
            }

            if (b.Type == BuildingType.DefenseTower)
            {
                Fog?.RevealZone(b.Owner, b.ZoneCoord);
                Territory.Recalculate(Buildings, ActiveAssaults);
                CheckTerritoryCaptureAfterTower(b);
            }
            InvalidateBuildingObstaclesCache();
        }

        public static void ComputeDemolishRefund(BuildingInstance b, out int woodBack, out int stoneBack)
        {
            woodBack = 0;
            stoneBack = 0;
            if (b == null || b.Type == BuildingType.TownHall) return;

            if (b.State == BuildingState.Complete)
            {
                woodBack = b.Spec.WoodCost / 2;
                stoneBack = b.Spec.StoneCost;
            }
            else
            {
                int delivW = Mathf.Min(b.RequiredWood, b.DeliveredWood);
                int undelivW = Mathf.Max(0, b.RequiredWood - delivW);
                woodBack = undelivW + (delivW / 2);
                stoneBack = b.RequiredStone;
            }
        }

        public bool TryDemolishBuilding(Faction faction, BuildingInstance building, out string feedback)
        {
            if (building == null || building.IsDestroyed)
            {
                feedback = "No building selected.";
                return false;
            }
            if (building.Owner != faction)
            {
                feedback = "Cannot remove enemy buildings!";
                return false;
            }
            if (building.Type == BuildingType.TownHall)
            {
                feedback = "Cannot remove your Town Hall!";
                return false;
            }

            Vector3 pos = building.transform.position;
            FactionEconomy econ = GetEconomy(faction);
            ComputeDemolishRefund(building, out int woodBack, out int stoneBack);

            if (building.State == BuildingState.Complete)
            {
                econ.AddResource(ResourceType.Wood, woodBack);
                econ.AddResource(ResourceType.Stone, stoneBack);
            }
            else
            {
                int delivW = Mathf.Min(building.RequiredWood, building.DeliveredWood);
                int delivS = Mathf.Min(building.RequiredStone, building.DeliveredStone);
                int consW = Mathf.Min(delivW, econ.ReservedWood);
                int consS = Mathf.Min(delivS, econ.ReservedStone);
                if (consW > 0 || consS > 0) econ.ConsumeReserved(consW, consS);

                int undelivW = Mathf.Min(Mathf.Max(0, building.RequiredWood - delivW), econ.ReservedWood);
                int undelivS = Mathf.Min(Mathf.Max(0, building.RequiredStone - delivS), econ.ReservedStone);
                if (undelivW > 0 || undelivS > 0) econ.RefundReserved(undelivW, undelivS);

                econ.AddResource(ResourceType.Wood, delivW / 2);
                econ.AddResource(ResourceType.Stone, delivS);
            }

            if (building.ActiveAssault != null && building.ActiveAssault.Attacker == faction && building.ActiveAssault.TargetTower == building)
            {
                building.ActiveAssault.CancelByOwner();
            }

            ReleaseSpecialistUnitsForBuilding(building);

            bool wasTower = building.Type == BuildingType.DefenseTower;
            string name = building.Spec.DisplayName;
            building.DestroyBuilding(true);
            Buildings.Remove(building);
            NotifyBuildingDemolished(building);

            ToyAudioManager.Instance?.PlayRefundChime(pos);
            string refundStr = $"+{woodBack}W" + (stoneBack > 0 ? $" +{stoneBack}S" : "");
            FloatingFeedback.SpawnText(pos + Vector3.up * 2.1f, $"Demolished! {refundStr}", Palette.AccentGold, 1.0f);
            feedback = wasTower
                ? $"{name} demolished ({refundStr}) — zone is now Neutral!"
                : $"{name} demolished! Refunded {refundStr}.";
            if (faction == LocalFaction) OnStatusToast?.Invoke(feedback, false);
            return true;
        }

        public BuildingInstance GetRallyWatchtower(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0 || idx >= _rallyWatchtowers.Length) return null;

            BuildingInstance cached = _rallyWatchtowers[idx];
            if (IsValidRallyWatchtowerForFaction(cached, faction))
            {
                return cached;
            }

            if (cached != null)
            {
                _rallyWatchtowers[idx] = null;
                if (IsAuthoritativeSimulation) _networkRallyWatchtowerIds[idx] = 0;
            }

            int netId = _networkRallyWatchtowerIds[idx];
            if (netId > 0)
            {
                BuildingInstance resolved = FindBuildingByNetworkId(netId);
                if (IsValidRallyWatchtowerForFaction(resolved, faction))
                {
                    _rallyWatchtowers[idx] = resolved;
                    return resolved;
                }
                if (resolved != null && (resolved.IsDestroyed || resolved.Owner != faction))
                {
                    _networkRallyWatchtowerIds[idx] = 0;
                }
            }
            return null;
        }

        public int GetRallyWatchtowerNetId(Faction faction)
        {
            BuildingInstance tower = GetRallyWatchtower(faction);
            return tower != null ? tower.NetworkId : 0;
        }

        public bool IsRallyWatchtower(BuildingInstance building) =>
            building != null && GetRallyWatchtower(building.Owner) == building;

        public void SetRallyWatchtowerIdFromNetwork(Faction faction, int netId)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0 || idx >= _networkRallyWatchtowerIds.Length) return;
            _networkRallyWatchtowerIds[idx] = netId;
            if (netId <= 0)
            {
                _rallyWatchtowers[idx] = null;
                return;
            }
            BuildingInstance resolved = FindBuildingByNetworkId(netId);
            _rallyWatchtowers[idx] = IsValidRallyWatchtowerForFaction(resolved, faction) ? resolved : null;
        }

        public bool TrySetRallyWatchtower(Faction faction, BuildingInstance tower, out string feedback)
        {
            if (!IsValidRallyWatchtowerForFaction(tower, faction))
            {
                feedback = "Only your completed Watchtowers can be set as a Rally Point.";
                return false;
            }

            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0 || idx >= _rallyWatchtowers.Length)
            {
                feedback = "Invalid kingdom.";
                return false;
            }

            bool alreadyActive = GetRallyWatchtower(faction) == tower;
            _rallyWatchtowers[idx] = tower;
            _networkRallyWatchtowerIds[idx] = tower.NetworkId;

            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.IsAlive && u.Owner == faction && u.Type == UnitType.Soldier)
                {
                    u.ClearPreferredGuardTower();
                }
            }

            int idleCount = CountAvailableSoldiers(faction);
            string soldierWord = idleCount == 1 ? "Soldier" : "Soldiers";
            if (alreadyActive)
            {
                feedback = idleCount > 0
                    ? $"Rallying {idleCount} idle {soldierWord} to this Watchtower!"
                    : "Rally Point active — newly trained Soldiers will gather at this Watchtower.";
            }
            else
            {
                feedback = idleCount > 0
                    ? $"Watchtower set as Rally Point! {idleCount} {soldierWord} marching to gather here."
                    : "Watchtower set as Rally Point! Newly trained Soldiers will gather here.";
            }

            if (faction == LocalFaction)
            {
                ToyAudioManager.Instance?.PlayZoneDiscovered(tower.transform.position);
                OnStatusToast?.Invoke(feedback, false);
            }
            FloatingFeedback.SpawnBurst(tower.transform.position + Vector3.up * 2.1f, Palette.AccentGold, 14, 3.6f, 0.16f);
            FloatingFeedback.SpawnText(
                tower.transform.position + Vector3.up * 2.5f,
                alreadyActive ? "Rallying Soldiers!" : "Rally Point!",
                Palette.AccentGold,
                1.05f);
            return true;
        }

        private static bool IsValidRallyWatchtowerForFaction(BuildingInstance tower, Faction faction) =>
            tower != null
            && !tower.IsDestroyed
            && tower.Owner == faction
            && tower.Type == BuildingType.DefenseTower
            && tower.State == BuildingState.Complete;

        private void ClearRallyWatchtowerIfMatches(BuildingInstance building)
        {
            if (building == null) return;
            for (int i = 0; i < _rallyWatchtowers.Length; i++)
            {
                if (_rallyWatchtowers[i] == building || (building.NetworkId > 0 && _networkRallyWatchtowerIds[i] == building.NetworkId))
                {
                    _rallyWatchtowers[i] = null;
                    _networkRallyWatchtowerIds[i] = 0;
                }
            }
        }

        public void NotifyBuildingDemolished(BuildingInstance destroyedBuilding)
        {
            if (destroyedBuilding == null) return;
            ClearRallyWatchtowerIfMatches(destroyedBuilding);
            if (destroyedBuilding.Type == BuildingType.TownHall)
            {
                EliminateFaction(destroyedBuilding.Owner);
                return;
            }
            Territory.Recalculate(Buildings, ActiveAssaults);
        }

        private void ReleaseSpecialistUnitsForBuilding(BuildingInstance building)
        {
            if (building == null) return;
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.HomeBuilding == building &&
                    (u.Type == UnitType.Gatherer || u.Type == UnitType.Hunter || u.Type == UnitType.Farmer || u.Type == UnitType.Fisherman || u.Type == UnitType.Pathfinder))
                {
                    FloatingFeedback.SpawnBurst(u.transform.position + Vector3.up * 0.5f, Palette.SmokeSoft, 6, 2.2f, 0.14f);
                    Destroy(u.gameObject);
                    Units.RemoveAt(i);
                }
            }
        }

        private int TrySalvageEnemyTowerStone(Faction victor, BuildingInstance enemyTower)
        {
            if (enemyTower == null || enemyTower.Type != BuildingType.DefenseTower || enemyTower.Owner == victor || enemyTower.StoneSalvaged)
                return 0;

            int salvaged = enemyTower.State == BuildingState.Complete
                ? Mathf.Max(enemyTower.Spec.StoneCost, enemyTower.DeliveredStone)
                : enemyTower.DeliveredStone;
            if (salvaged <= 0) return 0;

            enemyTower.StoneSalvaged = true;
            for (int i = 0; i < ActiveAssaults.Count; i++)
            {
                if (ActiveAssaults[i].EnemyControllingTower == enemyTower)
                {
                    ActiveAssaults[i].EnemyTowerStoneSalvaged = true;
                }
            }
            AwardSalvagedStone(victor, salvaged, enemyTower.transform.position);
            return salvaged;
        }

        private int TrySalvageAssaultEnemyTowerStone(AssaultOperation op)
        {
            if (op == null || op.EnemyTowerStoneSalvaged) return 0;
            if (op.EnemyControllingTower != null)
            {
                int liveSalvaged = TrySalvageEnemyTowerStone(op.Attacker, op.EnemyControllingTower);
                op.EnemyTowerStoneSalvaged = true;
                return liveSalvaged;
            }

            // If Unity already destroyed EnemyControllingTower GameObject at end of the killing frame, use cached stone amount
            int cachedSalvaged = op.EnemyTowerSalvageStone;
            if (cachedSalvaged <= 0) return 0;
            op.EnemyTowerStoneSalvaged = true;
            AwardSalvagedStone(op.Attacker, cachedSalvaged, op.EnemyTowerLastPosition);
            return cachedSalvaged;
        }

        private void AwardSalvagedStone(Faction victor, int salvaged, Vector3 pos)
        {
            GetEconomy(victor).AddResource(ResourceType.Stone, salvaged);
            FloatingFeedback.SpawnText(pos + Vector3.up * 2.9f, $"+{salvaged} Stone Salvaged!", Palette.AccentGold, 1.05f);
            if (victor == LocalFaction) ToyAudioManager.Instance?.PlayRefundChime(pos);
        }

        private void RefundUnconsumedBuildingResources(BuildingInstance building)
        {
            if (building == null || building.State == BuildingState.Complete) return;
            FactionEconomy econ = GetEconomy(building.Owner);
            if (econ == null) return;

            int delivW = Mathf.Min(building.RequiredWood, building.DeliveredWood);
            int delivS = Mathf.Min(building.RequiredStone, building.DeliveredStone);
            int consW = Mathf.Min(delivW, econ.ReservedWood);
            int consS = Mathf.Min(delivS, econ.ReservedStone);
            if (consW > 0 || consS > 0) econ.ConsumeReserved(consW, consS);

            int undelivW = Mathf.Min(Mathf.Max(0, building.RequiredWood - delivW), econ.ReservedWood);
            int undelivS = Mathf.Min(Mathf.Max(0, building.RequiredStone - delivS), econ.ReservedStone);
            if (undelivW > 0 || undelivS > 0) econ.RefundReserved(undelivW, undelivS);

            if (delivW > 0) econ.AddResource(ResourceType.Wood, delivW / 2);
            if (delivS > 0) econ.AddResource(ResourceType.Stone, delivS);
        }

        private void CheckTerritoryCaptureAfterTower(BuildingInstance newTower)
        {
            if (_matchEnded || newTower == null) return;
            Vector2Int claimedZone = Territory.WorldToZone(newTower.transform.position);

            bool needsRecalc = false;
            Faction fallenHallOwner = Faction.None;
            for (int i = Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance other = Buildings[i];
                if (other == null || other.IsDestroyed || other == newTower) continue;
                if (Territory.WorldToZone(other.transform.position) != claimedZone && other.ZoneCoord != claimedZone) continue;

                // Keep an already-marching/fighting enemy AssaultOperation targeting this tower intact.
                if (other.Type == BuildingType.DefenseTower
                    && other.State == BuildingState.AssaultContested
                    && other.ActiveAssault != null
                    && other.ActiveAssault.EnemyControllingTower == newTower
                    && AreEnemies(newTower.Owner, other.Owner))
                {
                    continue;
                }

                // Never allow a second non-assault Watchtower (even from an ally) to remain in the same zone.
                if (!AreEnemies(newTower.Owner, other.Owner))
                {
                    if (other.Type != BuildingType.DefenseTower) continue;
                    RefundUnconsumedBuildingResources(other);
                    if (other.ActiveAssault != null && other.ActiveAssault.TargetTower == other)
                    {
                        other.ActiveAssault.CancelByOwner();
                    }
                    ReleaseSpecialistUnitsForBuilding(other);
                    other.DestroyBuilding(true);
                    Buildings.RemoveAt(i);
                    needsRecalc = true;
                    continue;
                }

                if (other.Type == BuildingType.TownHall)
                {
                    fallenHallOwner = other.Owner;
                    ReleaseSpecialistUnitsForBuilding(other);
                    other.DestroyBuilding(true);
                    Buildings.RemoveAt(i);
                    needsRecalc = true;
                }
                else
                {
                    if (other.Type == BuildingType.DefenseTower)
                    {
                        TrySalvageEnemyTowerStone(newTower.Owner, other);
                    }
                    if (other.State != BuildingState.Complete)
                    {
                        RefundUnconsumedBuildingResources(other);
                    }
                    if (other.ActiveAssault != null && other.ActiveAssault.TargetTower == other)
                    {
                        other.ActiveAssault.CancelByOwner();
                    }
                    FloatingFeedback.SpawnText(other.transform.position + Vector3.up * 2f, "Captured!", Palette.GetFactionColor(newTower.Owner, true), 1f);
                    ReleaseSpecialistUnitsForBuilding(other);
                    other.DestroyBuilding(true);
                    Buildings.RemoveAt(i);
                    needsRecalc = true;
                }
            }

            if (fallenHallOwner != Faction.None)
            {
                EliminateFaction(fallenHallOwner);
                return;
            }

            if (needsRecalc)
            {
                Territory.Recalculate(Buildings, ActiveAssaults);
            }
        }

        public int GetAliveTeamCount(out int firstAliveTeamId)
        {
            firstAliveTeamId = -1;
            if (MatchConfig == null) return 0;

            int seenMask = 0;
            int aliveCount = 0;
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                if (!IsFactionActive(f) || _eliminated[i]) continue;
                int teamId = MatchConfig.GetTeamId(f);
                if (teamId < 0) continue;
                int bit = 1 << teamId;
                if ((seenMask & bit) == 0)
                {
                    seenMask |= bit;
                    aliveCount++;
                    if (firstAliveTeamId < 0) firstAliveTeamId = teamId;
                }
            }
            return aliveCount;
        }

        public void EliminateFaction(Faction victim)
        {
            if (_matchEnded) return;
            int idx = FactionUtility.ToIndex(victim);
            if (idx < 0 || !IsFactionActive(victim) || _eliminated[idx]) return;

            _eliminated[idx] = true;
            _rallyWatchtowers[idx] = null;
            _networkRallyWatchtowerIds[idx] = 0;

            for (int i = ActiveAssaults.Count - 1; i >= 0; i--)
            {
                AssaultOperation op = ActiveAssaults[i];
                if (op == null)
                {
                    ActiveAssaults.RemoveAt(i);
                    continue;
                }
                if (op.Attacker == victim)
                {
                    op.CancelByOwner();
                    ActiveAssaults.RemoveAt(i);
                }
                else if (op.Defender == victim)
                {
                    if (!IsFactionEliminated(op.Attacker) && op.TargetTower != null && !op.TargetTower.IsDestroyed)
                    {
                        bool wasLocked = op.TargetTower.State == BuildingState.AssaultContested
                            || op.TargetTower.State == BuildingState.UnderDemolition;
                        op.CompleteOnDefenderEliminated();
                        if (wasLocked && op.Attacker == LocalFaction)
                        {
                            PlayerBattlesWon++;
                        }
                    }
                    else
                    {
                        op.CancelByOwner();
                    }
                    ActiveAssaults.RemoveAt(i);
                }
            }

            for (int i = ActiveMilitiaSieges.Count - 1; i >= 0; i--)
            {
                MilitiaSiegeOperation siege = ActiveMilitiaSieges[i];
                if (siege == null || siege.Attacker == victim || siege.Defender == victim)
                {
                    if (siege != null)
                    {
                        siege.IsFinished = true;
                        for (int a = 0; a < siege.Attackers.Count; a++)
                        {
                            if (siege.Attackers[a] != null) siege.Attackers[a].ClearMilitiaSiege();
                        }
                    }
                    ActiveMilitiaSieges.RemoveAt(i);
                }
            }

            for (int i = Units.Count - 1; i >= 0; i--)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.Owner == victim)
                {
                    FloatingFeedback.SpawnBurst(u.transform.position + Vector3.up * 0.5f, Palette.SmokeSoft, 4, 2.0f, 0.12f);
                    Destroy(u.gameObject);
                    Units.RemoveAt(i);
                }
            }

            for (int i = Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance b = Buildings[i];
                if (b != null && b.Owner == victim)
                {
                    b.DestroyBuilding(true);
                    Buildings.RemoveAt(i);
                }
            }

            Territory?.Recalculate(Buildings, ActiveAssaults);
            RefreshFogVisibility(true);

            int aliveTeams = GetAliveTeamCount(out int survivingTeamId);
            if (aliveTeams <= 1 && survivingTeamId >= 0)
            {
                EndMatchWithWinningTeam(survivingTeamId);
                return;
            }

            EmitCombatNotice(new CombatNotice
            {
                Kind = CombatNoticeKind.KingdomEliminated,
                Attacker = Faction.None,
                Defender = victim,
                Zone = (World != null && World.Topology != null) ? World.Topology.GetHomeZoneCoord(victim) : Vector2Int.zero
            });
            if (victim == LocalFaction)
            {
                GameManager.Instance?.SetLocalEliminatedSpectating(true);
                int localTeam = MatchConfig.GetTeamId(LocalFaction);
                bool hasAliveAlly = false;
                for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
                {
                    Faction f = FactionUtility.FromIndex(i);
                    if (IsFactionActive(f) && !_eliminated[i] && MatchConfig.GetTeamId(f) == localTeam)
                    {
                        hasAliveAlly = true;
                        break;
                    }
                }
                if (!hasAliveAlly)
                {
                    Fog?.RevealAllZones(LocalFaction);
                    RefreshFogVisibility(true);
                }
            }
        }

        public void EndMatchWithWinningTeam(int winningTeamId)
        {
            if (_matchEnded || winningTeamId < 0) return;

            Faction rep = Faction.None;
            Faction local = LocalFaction;
            if (MatchConfig != null && MatchConfig.GetTeamId(local) == winningTeamId)
            {
                rep = local;
            }
            else
            {
                for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
                {
                    Faction f = FactionUtility.FromIndex(i);
                    if (IsFactionActive(f) && MatchConfig.GetTeamId(f) == winningTeamId)
                    {
                        rep = f;
                        if (!_eliminated[i]) break;
                    }
                }
            }
            if (rep == Faction.None) return;

            _matchEnded = true;
            IsCombatActive = false;
            ActiveFighterCount = 0;
            OnMatchWinnerResolved?.Invoke(rep);
            if (GameManager.Instance != null && GameManager.Instance.IsDedicatedServer)
            {
                return;
            }
            if (GameManager.Instance != null)
            {
                GameManager.Instance.NotifyMatchWinningTeam(winningTeamId);
            }
        }

        public void EndMatchWithWinner(Faction winner)
        {
            if (_matchEnded || winner == Faction.None) return;
            int teamId = MatchConfig != null ? MatchConfig.GetTeamId(winner) : -1;
            if (teamId >= 0)
            {
                EndMatchWithWinningTeam(teamId);
                return;
            }
            _matchEnded = true;
            IsCombatActive = false;
            ActiveFighterCount = 0;
            OnMatchWinnerResolved?.Invoke(winner);
            if (GameManager.Instance != null && GameManager.Instance.IsDedicatedServer)
            {
                return;
            }
            GameManager.Instance?.TriggerMatchEnd(winner == LocalFaction);
        }

        public void EndMatch(bool playerWon)
        {
            if (playerWon)
            {
                EndMatchWithWinner(LocalFaction);
                return;
            }
            Faction rival = Faction.None;
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                if (IsFactionActive(f) && AreEnemies(LocalFaction, f))
                {
                    rival = f;
                    break;
                }
            }
            EndMatchWithWinner(rival != Faction.None ? rival : EnemyFaction);
        }

        public void NotifyCombatEvent(Vector3 worldPos)
        {
            _lastCombatTime = Time.time;
            _lastCombatPos = worldPos;
        }

        public int DepositToKingdom(Faction faction, ResourceType res, int amount)
        {
            if (amount <= 0) return 0;
            FactionEconomy econ = GetEconomy(faction);
            int cap = GetStorageCap(faction);
            int current = res == ResourceType.Wood ? econ.Wood : (res == ResourceType.Stone ? econ.Stone : econ.Food);
            int added = Mathf.Min(amount, Mathf.Max(0, cap - current));
            if (added > 0)
            {
                econ.AddResource(res, added);
                if (res == ResourceType.Food)
                {
                    int idx = FactionUtility.ToIndex(faction);
                    if (idx >= 0 && idx < _armyFed.Length) _armyFed[idx] = true;
                }
            }
            return added;
        }

        private void TickArmyFoodUpkeep(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0 || !IsFactionActive(faction) || _eliminated[idx]) return;

            int soldiers = CountUnits(faction, UnitType.Soldier);
            int upkeep = GameConfig.GetArmyFoodUpkeep(soldiers);
            if (upkeep <= 0)
            {
                _armyFed[idx] = true;
                return;
            }

            FactionEconomy econ = GetEconomy(faction);
            bool fed;
            if (econ.Food >= upkeep)
            {
                econ.TryConsumeImmediate(0, 0, upkeep);
                fed = true;
                if (faction == LocalFaction)
                {
                    BuildingInstance hall = GetTownHall(LocalFaction);
                    if (hall != null)
                    {
                        FloatingFeedback.SpawnText(hall.transform.position + Vector3.up * 2.3f, $"-{upkeep}F Rations", Palette.UiParchment, 0.85f);
                    }
                }
            }
            else
            {
                if (econ.Food > 0) econ.TryConsumeImmediate(0, 0, econ.Food);
                fed = false;
                if (faction == LocalFaction)
                {
                    OnStatusToast?.Invoke("Army short on Food rations! Build more Farms, Hunter's Lodges, or Fisherman's Huts.", true);
                }
            }

            _armyFed[idx] = fed;
        }

        private void Update()
        {
            if (_matchEnded) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            if (World != null && World.PathWear != null)
            {
                float matchTime = GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : Time.time;
                World.PathWear.Tick(matchTime, dt);
            }

            SyncBridgesOpenFromMatchTime(spawnEffects: true);

            if (!IsAuthoritativeSimulation) return;

            // Prune destroyed references
            for (int i = Units.Count - 1; i >= 0; i--)
                if (Units[i] == null) Units.RemoveAt(i);
            for (int i = Buildings.Count - 1; i >= 0; i--)
                if (Buildings[i] == null || Buildings[i].IsDestroyed) Buildings.RemoveAt(i);

            _buildingObstaclesDirty = true;
            GetBuildingObstacles();

            RebuildUnitSpatialGrid();
            Fences?.TickCooldownsAndState(dt);

            // Evaluate active Citizen Militia Reserve sieges
            for (int i = ActiveMilitiaSieges.Count - 1; i >= 0; i--)
            {
                MilitiaSiegeOperation siege = ActiveMilitiaSieges[i];
                if (siege == null || siege.IsFinished)
                {
                    ActiveMilitiaSieges.RemoveAt(i);
                    continue;
                }

                siege.ElapsedSeconds += dt;
                siege.MarkDeadAttackers();

                BuildingInstance garrison = siege.TargetGarrison;
                bool garrisonAlive = garrison != null && !garrison.IsDestroyed && garrison.CurrentHp > 0f && garrison.Owner == siege.Defender;

                if (!garrisonAlive)
                {
                    siege.IsFinished = true;
                    for (int a = 0; a < siege.Attackers.Count; a++)
                    {
                        if (siege.Attackers[a] != null) siege.Attackers[a].ClearMilitiaSiege();
                    }
                    ActiveMilitiaSieges.RemoveAt(i);
                    Fences?.StartCooldown(siege.TargetZone);
                    Fences?.SetZoneUnderSiege(siege.TargetZone, HasActiveMilitiaSiegeInZone(siege.TargetZone));
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.MilitiaDefeated,
                        Attacker = siege.Attacker,
                        Defender = siege.Defender,
                        Zone = siege.TargetZone
                    });
                }
                else if (!siege.HasLivingAttackers())
                {
                    siege.IsFinished = true;
                    garrison.IsUnderMilitiaSiege = false;
                    ActiveMilitiaSieges.RemoveAt(i);
                    Fences?.SetZoneUnderSiege(siege.TargetZone, HasActiveMilitiaSiegeInZone(siege.TargetZone));
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.MilitiaRepelled,
                        Attacker = siege.Attacker,
                        Defender = siege.Defender,
                        Zone = siege.TargetZone
                    });
                }
                else
                {
                    garrison.IsUnderMilitiaSiege = true;
                    siege.MilitiaCounterTimer += dt;
                    if (siege.MilitiaCounterTimer >= GameConfig.MilitiaCounterInterval)
                    {
                        siege.MilitiaCounterTimer = 0f;
                        SettlerUnit closestAttacker = null;
                        float closestDist = garrison.Spec.FootprintRadius + 2.8f;
                        for (int a = 0; a < siege.Attackers.Count; a++)
                        {
                            SettlerUnit atk = siege.Attackers[a];
                            if (atk == null || !atk.IsAlive) continue;
                            float d = PlanarDist(atk.transform.position, garrison.transform.position);
                            if (d <= closestDist)
                            {
                                closestDist = d;
                                closestAttacker = atk;
                            }
                        }

                        if (closestAttacker != null)
                        {
                            garrison.MilitiaSiegeThreatPos = closestAttacker.transform.position;
                            float aliveFraction = Mathf.Clamp(garrison.CurrentHp / Mathf.Max(1f, garrison.MaxHp), 0.25f, 1f);
                            float counterDmg = GameConfig.MilitiaCounterDamage * aliveFraction;
                            closestAttacker.TakeDamage(counterDmg, garrison.transform.position);
                            FloatingFeedback.SpawnBurst(
                                Vector3.Lerp(garrison.transform.position, closestAttacker.transform.position, 0.55f) + Vector3.up * 0.85f,
                                Palette.AccentGold, 4, 2.2f, 0.09f);
                        }
                    }
                }
            }

            // Evaluate active Defense Tower assaults
            if (_worldToZoneFunc == null && Territory != null)
            {
                _worldToZoneFunc = pos => Territory.WorldToZone(pos);
            }
            bool needBorderRefresh = false;
            for (int i = ActiveAssaults.Count - 1; i >= 0; i--)
            {
                AssaultOperation op = ActiveAssaults[i];
                op.Evaluate(
                    GetEconomy(op.Attacker),
                    _worldToZoneFunc,
                    out bool enemyTowerFell,
                    out bool lostAndRefunded,
                    out bool enteredDemolition,
                    out bool enemyDemolishedOurs);

                if (enemyTowerFell)
                {
                    needBorderRefresh = true;
                    int salvagedStone = TrySalvageAssaultEnemyTowerStone(op);
                    if (op.Attacker == LocalFaction)
                    {
                        PlayerBattlesWon++;
                    }
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.EnemyTowerDestroyed,
                        Attacker = op.Attacker,
                        Defender = op.Defender,
                        Zone = op.TargetZone,
                        Stone = salvagedStone
                    });
                }

                if (enteredDemolition)
                {
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.AssaultSoldiersFellDemolishing,
                        Attacker = op.Attacker,
                        Defender = op.Defender,
                        Zone = op.TargetZone
                    });
                }

                if (lostAndRefunded)
                {
                    needBorderRefresh = true;
                    if (op.Attacker == LocalFaction)
                    {
                        PlayerAssaultsLost++;
                        ToyAudioManager.Instance?.PlayRefundChime(op.RallyPoint);
                    }
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.AttackRepelledRefunded,
                        Attacker = op.Attacker,
                        Defender = op.Defender,
                        Zone = op.TargetZone,
                        Wood = op.ReservedWood,
                        Stone = op.ReservedStone
                    });
                }

                if (enemyDemolishedOurs)
                {
                    needBorderRefresh = true;
                    if (op.Attacker == LocalFaction)
                    {
                        PlayerAssaultsLost++;
                        ToyAudioManager.Instance?.PlayRefundChime(op.RallyPoint);
                    }
                    EmitCombatNotice(new CombatNotice
                    {
                        Kind = CombatNoticeKind.UnfinishedTowerDestroyed,
                        Attacker = op.Attacker,
                        Defender = op.Defender,
                        Zone = op.TargetZone
                    });

                    // Counter-capture: if defender has resources (2W + 3S), place their own Watchtower in that zone!
                    FactionEconomy defEcon = GetEconomy(op.Defender);
                    BuildingSpec towerSpec = GameConfig.GetSpec(BuildingType.DefenseTower);
                    if (defEcon.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost))
                    {
                        Vector3 zoneCenter = Territory.GetZoneCenter(op.TargetZone);
                        if (TryPlaceBuilding(op.Defender, BuildingType.DefenseTower, zoneCenter, out _))
                        {
                            EmitCombatNotice(new CombatNotice
                            {
                                Kind = CombatNoticeKind.DefenderRebuildingTower,
                                Attacker = op.Attacker,
                                Defender = op.Defender,
                                Zone = op.TargetZone
                            });
                        }
                    }
                }

                if (op.State == AssaultState.Completed || op.State == AssaultState.FailedCanceled)
                {
                    ActiveAssaults.RemoveAt(i);
                    needBorderRefresh = true;
                }
            }

            if (needBorderRefresh)
            {
                Territory.Recalculate(Buildings, ActiveAssaults);
            }

            // Independent per-Barracks Soldier Training & Defense Tower / Town Hall arrow defense
            for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
            {
                Faction fac = FactionUtility.FromIndex(f);
                if (IsFactionActive(fac) && !_eliminated[f])
                {
                    _soldiersByFaction[f] = CountUnits(fac, UnitType.Soldier);
                    _maxSoldiersByFaction[f] = GetMaxSoldiers(fac);
                }
                else
                {
                    _soldiersByFaction[f] = 0;
                    _maxSoldiersByFaction[f] = 0;
                }
                _trainingByFaction[f] = 0;
            }

            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b != null && !b.IsDestroyed && b.State == BuildingState.Complete && b.Type == BuildingType.Barracks && b.IsTrainingSoldier)
                {
                    int fIdx = FactionUtility.ToIndex(b.Owner);
                    if (fIdx >= 0) _trainingByFaction[fIdx]++;
                }
            }

            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.State != BuildingState.Complete) continue;

                if (b.Type == BuildingType.DefenseTower || b.Type == BuildingType.TownHall)
                {
                    b.TickTowerDefense(dt, this);
                    continue;
                }

                if (b.Type != BuildingType.Barracks) continue;
                int fIdx = FactionUtility.ToIndex(b.Owner);
                if (fIdx < 0 || !IsFactionActive(b.Owner) || _eliminated[fIdx]) continue;

                int count = _soldiersByFaction[fIdx];
                int maxCap = _maxSoldiersByFaction[fIdx];
                bool wasTraining = b.IsTrainingSoldier;
                int otherActive = _trainingByFaction[fIdx] - (wasTraining ? 1 : 0);
                if (b.TickBarracksTraining(dt, GetEconomy(b.Owner), count, otherActive, maxCap))
                {
                    SpawnUnit(UnitType.Soldier, b.Owner, b.GetFrontEntryPoint(), b);
                    FloatingFeedback.SpawnText(b.transform.position + Vector3.up * 2.1f, "+1 Soldier!", Palette.GetFactionColor(b.Owner, true), 0.9f);
                    _soldiersByFaction[fIdx]++;
                    _maxSoldiersByFaction[fIdx] = GetMaxSoldiers(b.Owner);
                    _trainingByFaction[fIdx] = Mathf.Max(0, _trainingByFaction[fIdx] - 1);
                    if (b.Owner == LocalFaction)
                    {
                        ToyAudioManager.Instance?.PlayBuildComplete(b.transform.position);
                    }
                }
                else if (!wasTraining && b.IsTrainingSoldier)
                {
                    _trainingByFaction[fIdx]++;
                }
            }

            // Gentle Carrier/Builder replenishment without starving Barracks Food
            _replenishTimer += dt;
            if (_replenishTimer >= 6.5f)
            {
                _replenishTimer = 0f;
                for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
                {
                    Faction fac = FactionUtility.FromIndex(f);
                    if (IsFactionActive(fac) && !_eliminated[f])
                        TryReplenishCivilianWorkers(fac);
                }
            }

            _alertCheckTimer += dt;
            if (_alertCheckTimer >= 0.5f)
            {
                _alertCheckTimer = 0f;
                RefreshBuildingResourceAlerts();
            }

            _fogVisTimer += dt;
            if (_fogVisTimer >= 0.2f)
            {
                _fogVisTimer = 0f;
                RefreshFogVisibility(false);
            }

            _upkeepTimer += dt;
            if (_upkeepTimer >= GameConfig.ArmyUpkeepIntervalSeconds)
            {
                _upkeepTimer = 0f;
                for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
                {
                    Faction fac = FactionUtility.FromIndex(f);
                    if (IsFactionActive(fac) && !_eliminated[f])
                        TickArmyFoodUpkeep(fac);
                }
            }

            UpdateCombatState();
        }

        private void UpdateCombatState()
        {
            int fighters = 0;
            int sampleCount = 0;
            Vector3 accum = Vector3.zero;
            bool assaultCombat = false;

            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.IsInCombat)
                {
                    fighters++;
                    accum += u.transform.position;
                    sampleCount++;
                }
            }

            for (int i = 0; i < ActiveAssaults.Count; i++)
            {
                AssaultOperation op = ActiveAssaults[i];
                if (op == null) continue;
                if (op.State == AssaultState.Fighting || op.State == AssaultState.DestroyingEnemyTower || op.State == AssaultState.EnemyDemolishingOurs)
                {
                    assaultCombat = true;
                    accum += op.RallyPoint;
                    sampleCount++;
                    fighters += Mathf.Max(1, op.AliveAttackerCount + op.AliveDefenderCount);
                }
            }

            ActiveFighterCount = fighters;
            bool recentStrike = (Time.time - _lastCombatTime) < 4.0f;
            IsCombatActive = assaultCombat || fighters > 0 || recentStrike;

            if (sampleCount > 0)
            {
                CombatCenter = accum / sampleCount;
            }
            else if (recentStrike)
            {
                CombatCenter = _lastCombatPos;
            }
        }

        public void RefreshBuildingResourceAlerts()
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed) continue;

                if (b.State != BuildingState.Complete)
                {
                    b.SetResourceAlert(BuildingAlertKind.None);
                    continue;
                }

                Faction zoneOwner = Territory != null ? Territory.GetZoneOwner(b.ZoneCoord) : b.Owner;
                bool ownsZone = zoneOwner == b.Owner;

                switch (b.Type)
                {
                    case BuildingType.StoneQuarry:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Stone Quarry cannot gather without zone control.");
                        else if (GetRemainingStoneInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Stone deposits depleted in this zone! Consider [X] Demolish.");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    case BuildingType.Woodcutter:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Woodcutter's Hut cannot chop without zone control.");
                        else if (GetTotalTreeCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "No woodland trees exist in this zone!");
                        else if (GetStandingTreeCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.WaitingRespawn, "Waiting for chopped trees to regrow in this zone...");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    case BuildingType.HunterLodge:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Hunter's Lodge cannot hunt here.");
                        else if (GetTotalDeerCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "No Deer habitat in this zone!");
                        else if (GetAliveDeerCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.WaitingRespawn, "Waiting for deer to respawn in this zone...");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    case BuildingType.Farm:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Farm cannot tend fields here.");
                        else if (GetFertileFieldCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "No Fertile Field in this zone!");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    case BuildingType.FishermanHut:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Fisherman's Hut cannot fish without zone control.");
                        else if (GetFishShoalCountInZone(b.ZoneCoord) <= 0)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "No Fish Shoal in this zone!");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    case BuildingType.PathfinderLodge:
                        if (!ownsZone)
                            b.SetResourceAlert(BuildingAlertKind.Exhausted, "Zone lost! Pathfinder's Lodge needs zone control.");
                        else
                            b.SetResourceAlert(BuildingAlertKind.None);
                        break;

                    default:
                        b.SetResourceAlert(BuildingAlertKind.None);
                        break;
                }
            }
        }

        private void TryReplenishCivilianWorkers(Faction faction)
        {
            BuildingInstance hall = GetTownHall(faction);
            if (hall == null) return;
            FactionEconomy econ = GetEconomy(faction);

            int carriers = CountUnits(faction, UnitType.Carrier);
            int targetCarriers = Mathf.Min(GameConfig.MaxCarriersPerFaction, 2 + CountBuildings(faction, BuildingType.Woodcutter));
            if (carriers < 2)
            {
                SpawnUnit(UnitType.Carrier, faction, hall.GetFrontEntryPoint(), hall);
                return;
            }
            if (carriers < targetCarriers && econ.Food >= 6 && econ.TryConsumeImmediate(0, 0, 1))
            {
                SpawnUnit(UnitType.Carrier, faction, hall.GetFrontEntryPoint(), hall);
                return;
            }

            int builders = CountUnits(faction, UnitType.Builder);
            int targetBuilders = Mathf.Min(GameConfig.MaxBuildersPerFaction, 1 + CountBuildings(faction, BuildingType.Barracks));
            if (builders < 1)
            {
                SpawnUnit(UnitType.Builder, faction, hall.GetFrontEntryPoint(), hall);
                return;
            }
            if (builders < targetBuilders && econ.Food >= 6 && econ.TryConsumeImmediate(0, 0, 1))
            {
                SpawnUnit(UnitType.Builder, faction, hall.GetFrontEntryPoint(), hall);
            }
        }

        public BuildingInstance GetTownHall(Faction faction)
        {
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b != null && !b.IsDestroyed && b.Owner == faction && b.Type == BuildingType.TownHall)
                    return b;
            }
            return null;
        }

        public BuildingInstance FindSiteNeedingDelivery(Faction faction, out ResourceType neededRes)
        {
            neededRes = ResourceType.Wood;
            BuildingInstance fallback = null;
            ResourceType fallbackRes = ResourceType.Wood;
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction) continue;
                if (b.NeedsWoodDelivery)
                {
                    if (b.Type == BuildingType.DefenseTower) { neededRes = ResourceType.Wood; return b; }
                    if (fallback == null) { fallback = b; fallbackRes = ResourceType.Wood; }
                }
                else if (b.NeedsStoneDelivery)
                {
                    if (b.Type == BuildingType.DefenseTower) { neededRes = ResourceType.Stone; return b; }
                    if (fallback == null) { fallback = b; fallbackRes = ResourceType.Stone; }
                }
            }
            neededRes = fallbackRes;
            return fallback;
        }

        public BuildingInstance FindHutWithPickup(Faction faction)
        {
            BuildingInstance best = null;
            int bestAmount = 0;
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction || !b.HasPickupReady) continue;
                int avail = b.OutputAvailable - b.OutputReservedForPickup;
                if (avail > bestAmount)
                {
                    bestAmount = avail;
                    best = b;
                }
            }
            return best;
        }

        public BuildingInstance FindSiteNeedingBuilder(Faction faction, Vector3? fromPos = null)
        {
            BuildingInstance best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction || !b.CanBeWorkedByBuilder) continue;

                // Prefer sites that already have every material (real hammering work), then towers, then the nearest site
                float score = i * 0.01f;
                if (!b.HasAllMaterialsDelivered) score += 1000f;
                if (b.Type != BuildingType.DefenseTower) score += 100f;
                if (fromPos.HasValue)
                {
                    Vector3 d = b.transform.position - fromPos.Value;
                    d.y = 0f;
                    score += d.magnitude;
                }
                if (score < bestScore)
                {
                    bestScore = score;
                    best = b;
                }
            }
            return best;
        }

        public int GetRemainingStoneInZone(Vector2Int zone) => Territory != null ? Territory.CountRemainingStoneInZone(zone) : 0;
        public int GetTreeCountInZone(Vector2Int zone) => Territory != null ? Territory.CountAvailableTreesInZone(zone) : 0;
        public int GetStandingTreeCountInZone(Vector2Int zone) => Territory != null ? Territory.CountStandingTreesInZone(zone) : 0;
        public int GetTotalTreeCountInZone(Vector2Int zone) => Territory != null ? Territory.CountTotalTreesInZone(zone) : 0;
        public int GetDeerCountInZone(Vector2Int zone) => Territory != null ? Territory.CountWildlifeInZone(zone) : 0;
        public int GetAliveDeerCountInZone(Vector2Int zone) => Territory != null ? Territory.CountAliveWildlifeInZone(zone) : 0;
        public int GetTotalDeerCountInZone(Vector2Int zone) => Territory != null ? Territory.CountWildlifeInZone(zone) : 0;
        public int GetFishShoalCountInZone(Vector2Int zone) => Territory != null ? Territory.CountFishShoalsInZone(zone) : 0;
        public int GetFertileFieldCountInZone(Vector2Int zone) => Territory != null ? Territory.CountFertileFieldsInZone(zone) : 0;
        public bool HasBridgeInZone(Vector2Int zone) => Territory != null && Territory.HasBridgeInZone(zone);
        public float GetZoneForestSpeedMultiplier(Vector2Int zone) => GameConfig.GetForestDensityMultiplier(GetTotalTreeCountInZone(zone));
        public float GetZoneFarmSpeedMultiplier(Vector2Int zone) => GameConfig.GetFarmTreeMultiplier(GetTotalTreeCountInZone(zone));
        public float GetZoneFishingSpeedMultiplier(Vector2Int zone) => GameConfig.GetFishingBridgeMultiplier(HasBridgeInZone(zone));

        public FishShoalNode FindFishShoalInHomeZone(Faction fisherFaction, Vector2Int homeZone)
        {
            if (Territory == null || Territory.GetZoneOwner(homeZone) != fisherFaction || World == null) return null;
            return World.GetFishShoalInZone(homeZone);
        }

        public FertileFieldNode FindFertileFieldInHomeZone(Faction farmerFaction, Vector2Int homeZone)
        {
            if (Territory == null || Territory.GetZoneOwner(homeZone) != farmerFaction || World == null) return null;
            return World.GetFertileFieldInZone(homeZone);
        }

        public ResourceNode FindNearestResource(Faction gathererFaction, Vector2Int homeZone, ResourceType resType, Vector3 fromPos)
        {
            if (Territory == null || Territory.GetZoneOwner(homeZone) != gathererFaction) return null;

            ResourceNode best = null;
            float bestDist = float.MaxValue;
            var nodes = World.ResourceNodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node == null || node.Type != resType || !node.IsAvailable) continue;
                if (Territory.WorldToZone(node.transform.position) != homeZone) continue;

                float d = PlanarDist(fromPos, node.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = node;
                }
            }
            return best;
        }

        public bool CanHuntAt(Faction hunterFaction, Vector2Int homeZone, Vector3 pos)
        {
            if (Territory == null || !Territory.IsInsidePlayableZones(pos)) return false;
            if (Territory.GetZoneOwner(homeZone) != hunterFaction) return false;
            return Territory.WorldToZone(pos) == homeZone;
        }

        public WildlifeAgent FindNearestWildlife(Faction hunterFaction, Vector2Int homeZone, Vector3 fromPos)
        {
            WildlifeAgent best = null;
            float bestDist = float.MaxValue;
            var deerList = World.Wildlife;
            for (int i = 0; i < deerList.Count; i++)
            {
                WildlifeAgent deer = deerList[i];
                if (deer == null || (!deer.IsAlive && !deer.HasMeatPickup)) continue;
                if (!CanHuntAt(hunterFaction, homeZone, deer.transform.position)) continue;
                float d = PlanarDist(fromPos, deer.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = deer;
                }
            }
            return best;
        }

        public string GetArmyGrowthStatusText(Faction faction)
        {
            int soldiers = CountUnits(faction, UnitType.Soldier);
            if (!IsFactionArmyFed(faction) && soldiers > 0) return "Low Food! (No Regen)";

            BuildingInstance activeBarracks = null;
            bool hasAnyBarracks = false;
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction || b.Type != BuildingType.Barracks || b.State != BuildingState.Complete) continue;
                hasAnyBarracks = true;
                if (b.IsTrainingSoldier)
                {
                    activeBarracks = b;
                    break;
                }
            }

            if (activeBarracks != null)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt((activeBarracks.TrainTimer / GameConfig.GetSoldierTrainDuration(faction)) * 100f), 0, 100);
                if (_trainingPctStrings == null)
                {
                    _trainingPctStrings = new string[101];
                    for (int p = 0; p <= 100; p++)
                    {
                        _trainingPctStrings[p] = $"Training {p}% ({GameConfig.SoldierTrainFoodCost}F+{GameConfig.SoldierTrainWoodCost}W)";
                    }
                }
                return _trainingPctStrings[pct];
            }
            if (soldiers >= GetMaxSoldiers(faction)) return "Army Full";
            if (!hasAnyBarracks) return "Build [6] Barracks";
            return NeedTrainCostStr;
        }

        public void RebuildUnitSpatialGrid()
        {
            _unitGrid.Rebuild(Units);
            _unitGridFrame = Time.frameCount;
            _unitGridCount = Units.Count;
        }

        private void EnsureUnitGridFresh()
        {
            if (_unitGridFrame != Time.frameCount || _unitGridCount != Units.Count)
            {
                RebuildUnitSpatialGrid();
            }
        }

        public SettlerUnit FindNearestEnemySoldier(Faction myFaction, Vector3 pos, float maxRadius, bool ignoreAssaultParticipants = false)
        {
            EnsureUnitGridFresh();
            _unitGrid.QueryRadius(pos, maxRadius, _spatialQueryScratch);

            SettlerUnit best = null;
            float bestDist = maxRadius;
            for (int i = 0; i < _spatialQueryScratch.Count; i++)
            {
                SettlerUnit u = _spatialQueryScratch[i];
                if (u == null || !u.IsAlive || !AreEnemies(myFaction, u.Owner) || u.Type != UnitType.Soldier) continue;
                if (ignoreAssaultParticipants && u.AssignedAssault != null) continue;
                float d = PlanarDist(pos, u.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        public SettlerUnit FindNearestAssaultOpponent(SettlerUnit self, float maxRadius)
        {
            if (self == null || self.AssignedAssault == null) return null;
            AssaultOperation op = self.AssignedAssault;

            EnsureUnitGridFresh();
            Vector3 myPos = self.transform.position;
            _unitGrid.QueryRadius(myPos, maxRadius, _spatialQueryScratch);

            SettlerUnit best = null;
            float bestDist = maxRadius;
            bool wantAttacker = !self.IsAssaultAttacker;
            for (int i = 0; i < _spatialQueryScratch.Count; i++)
            {
                SettlerUnit u = _spatialQueryScratch[i];
                if (u == null || !u.IsAlive || u.AssignedAssault != op || u.IsAssaultAttacker != wantAttacker || !AreEnemies(self.Owner, u.Owner)) continue;
                float d = PlanarDist(myPos, u.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        private static float PlanarDist(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public SettlerUnit FindNearestEnemySoldierInZoneOrRange(Faction myFaction, Vector3 towerPos, Vector2Int towerZone, float maxRange)
        {
            EnsureUnitGridFresh();
            _unitGrid.QueryRadius(towerPos, maxRange, _spatialQueryScratch);

            SettlerUnit best = null;
            float bestDist = maxRange;
            for (int i = 0; i < _spatialQueryScratch.Count; i++)
            {
                SettlerUnit u = _spatialQueryScratch[i];
                if (u == null || !u.IsAlive || !AreEnemies(myFaction, u.Owner) || u.Type != UnitType.Soldier) continue;
                bool inZone = Territory.WorldToZone(u.transform.position) == towerZone;
                bool besiegingOurMilitia = u.AssignedMilitiaSiege != null && !u.AssignedMilitiaSiege.IsFinished && u.AssignedMilitiaSiege.TargetZone == towerZone;
                if (!inZone && !besiegingOurMilitia) continue;
                float d = PlanarDist(towerPos, u.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = u;
                }
            }
            return best;
        }

        private bool HasActiveAssaultInZone(Vector2Int zone)
        {
            for (int i = 0; i < ActiveAssaults.Count; i++)
            {
                AssaultOperation op = ActiveAssaults[i];
                if (op != null && op.State != AssaultState.Completed && op.State != AssaultState.FailedCanceled && op.TargetZone == zone)
                    return true;
            }
            return false;
        }

        public BuildingInstance FindGuardPostForSoldier(Faction faction, int seed)
        {
            BuildingInstance rallyTower = GetRallyWatchtower(faction);
            if (rallyTower != null) return rallyTower;

            Vector3 myHallPos = GetFactionTownHallDefaultPos(faction);
            Vector3 enemyHallPos = GetFactionTownHallDefaultPos(FactionUtility.GetEnemy(faction));
            float nearestEnemyDist = float.MaxValue;
            for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
            {
                Faction other = FactionUtility.FromIndex(f);
                if (!AreEnemies(faction, other) || _eliminated[f]) continue;
                Vector3 candidatePos = GetFactionTownHallDefaultPos(other);
                float d = PlanarDist(myHallPos, candidatePos);
                if (d < nearestEnemyDist)
                {
                    nearestEnemyDist = d;
                    enemyHallPos = candidatePos;
                }
            }
            BuildingInstance frontierTower = null;
            float bestDist = float.MaxValue;
            _peacefulGuardScratch.Clear();
            _anyGuardScratch.Clear();

            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction || b.State != BuildingState.Complete) continue;

                bool besiegedZone = HasActiveAssaultInZone(b.ZoneCoord);
                if (b.Type == BuildingType.DefenseTower)
                {
                    if (!besiegedZone)
                    {
                        float d = PlanarDist(b.transform.position, enemyHallPos);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            frontierTower = b;
                        }
                        _peacefulGuardScratch.Add(b);
                    }
                    _anyGuardScratch.Add(b);
                }
                else if (b.Type == BuildingType.TownHall || b.Type == BuildingType.Barracks)
                {
                    if (!besiegedZone) _peacefulGuardScratch.Add(b);
                    _anyGuardScratch.Add(b);
                }
            }

            if (frontierTower != null) return frontierTower;
            if (_peacefulGuardScratch.Count > 0) return _peacefulGuardScratch[Mathf.Abs(seed) % _peacefulGuardScratch.Count];
            if (_anyGuardScratch.Count == 0) return null;
            return _anyGuardScratch[Mathf.Abs(seed) % _anyGuardScratch.Count];
        }

        public int CountAvailableSoldiers(Faction faction)
        {
            int count = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.IsAlive && u.Owner == faction && u.Type == UnitType.Soldier && u.AssignedAssault == null && u.AssignedMilitiaSiege == null)
                {
                    count++;
                }
            }
            return count;
        }

        public void GetAvailableSoldiers(Faction faction, List<SettlerUnit> results)
        {
            results.Clear();
            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.IsAlive && u.Owner == faction && u.Type == UnitType.Soldier && u.AssignedAssault == null && u.AssignedMilitiaSiege == null)
                {
                    results.Add(u);
                }
            }
        }

        public List<SettlerUnit> GetAvailableSoldiers(Faction faction)
        {
            var list = new List<SettlerUnit>();
            GetAvailableSoldiers(faction, list);
            return list;
        }

        public int GetMaxSoldiers(Faction faction) =>
            GameConfig.GetMaxSoldiersForPopulation(CountUnits(faction));

        public int CountUnits(Faction faction, UnitType? filterType = null)
        {
            int count = 0;
            for (int i = 0; i < Units.Count; i++)
            {
                SettlerUnit u = Units[i];
                if (u != null && u.IsAlive && u.Owner == faction && (!filterType.HasValue || u.Type == filterType.Value))
                    count++;
            }
            return count;
        }

        public int CountBuildings(Faction faction, BuildingType type)
        {
            int count = 0;
            for (int i = 0; i < Buildings.Count; i++)
            {
                BuildingInstance b = Buildings[i];
                if (b != null && !b.IsDestroyed && b.Owner == faction && b.Type == type)
                    count++;
            }
            return count;
        }

        private void EmitCombatNotice(CombatNotice notice)
        {
            OnCombatNotice?.Invoke(notice);
            ShowCombatNoticeForLocal(notice);
        }

        public void ShowCombatNoticeForLocal(CombatNotice notice)
        {
            if (LocalFaction == Faction.None) return;
            bool explored = Fog == null || Fog.IsZoneExplored(LocalFaction, notice.Zone);
            bool allyAtk = notice.Attacker != Faction.None && AreAllies(LocalFaction, notice.Attacker);
            bool allyDef = notice.Defender != Faction.None && AreAllies(LocalFaction, notice.Defender);
            if (CombatMessageFormatter.TryFormat(notice, LocalFaction, allyAtk, allyDef, explored, out string message, out bool isAlert))
            {
                OnStatusToast?.Invoke(message, isAlert);
            }
        }

        public Vector3 ComputeSeparationVector(SettlerUnit self)
        {
            if (self == null) return Vector3.zero;
            EnsureUnitGridFresh();

            Vector3 myPos = self.transform.position;
            _unitGrid.QueryRadius(myPos, 0.95f, _spatialQueryScratch);

            Vector3 push = Vector3.zero;
            for (int i = 0; i < _spatialQueryScratch.Count; i++)
            {
                SettlerUnit other = _spatialQueryScratch[i];
                if (other == null || other == self || !other.IsAlive) continue;
                Vector3 diff = myPos - other.transform.position;
                diff.y = 0f;
                float sqr = diff.sqrMagnitude;
                if (sqr > 0.0001f && sqr < 0.85f)
                {
                    push += diff.normalized * (0.95f - Mathf.Sqrt(sqr));
                }
            }
            return push;
        }
    }
}
