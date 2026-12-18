using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.World;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Competitive, zero-cheat strategic AI Rival for the Red Kingdom on the 25-zone map:
    /// follows exact Fog of War and per-building-type cap parity with Blue, uses home-zone resources
    /// first, varies openings across personalities/seeds, defends home-zone borders, prioritizes
    /// Wood -> finite Stone -> Food/Soldiers, and adapts pace to match slow or fast human opponents.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        public Faction ControlledFaction { get; private set; } = Faction.Red;
        public Faction OpponentFaction => FactionUtility.GetEnemy(ControlledFaction);
        public AIPersonality CurrentPersonality { get; private set; } = AIPersonality.Balanced;
        public AIPacingProfile LastPacing { get; private set; }

        private SettlementDirector _director;
        private float _thinkTimer = 2.4f;
        private float _matchElapsed;
        private float _expandCooldown = 8f;
        private float _assaultCooldown = 30f;
        private int _syncedSeed = int.MinValue;
        private System.Random _rng = new System.Random(1337);

        private readonly List<(Vector2Int zone, float score)> _candidateZoneScratch = new List<(Vector2Int zone, float score)>(GameConfig.MaxTotalZones);
        private readonly List<Vector3> _opponentCenterScratch = new List<Vector3>(GameConfig.MaxTotalZones);
        private readonly List<(AIActionKind action, float score)> _actionScratch = new List<(AIActionKind action, float score)>(8);
        private readonly List<Vector2Int> _homeNeighborsScratch = new List<Vector2Int>(8);
        private readonly List<Vector2Int> _neighborScratch = new List<Vector2Int>(8);
        private static readonly Vector2Int[] FallbackCoords5x5 = BuildFallbackCoords5x5();

        private static Vector2Int[] BuildFallbackCoords5x5()
        {
            var arr = new Vector2Int[GameConfig.TotalZones];
            int idx = 0;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    arr[idx++] = new Vector2Int(x, z);
                }
            }
            return arr;
        }

        private IReadOnlyList<Vector2Int> GetAllZoneCoords() =>
            (_director != null && _director.World != null && _director.World.Topology != null)
                ? _director.World.Topology.AllZoneCoords
                : FallbackCoords5x5;

        public void Initialize(SettlementDirector director, Faction controlledFaction = Faction.Red)
        {
            _director = director;
            ControlledFaction = controlledFaction == Faction.None ? Faction.Red : controlledFaction;
            SyncPersonalityWithSeed();
        }

        private void SyncPersonalityWithSeed()
        {
            int seed = (_director != null && _director.World != null && _director.World.CurrentSeed != 0)
                ? _director.World.CurrentSeed
                : 1337;
            int factionSalt = FactionUtility.ToIndex(ControlledFaction);
            int mixed = seed ^ ((factionSalt + 1) * 0x51A7);
            if (mixed == _syncedSeed) return;

            _syncedSeed = mixed;
            CurrentPersonality = (AIPersonality)(Mathf.Abs(mixed) & 3);
            _rng = new System.Random(seed ^ ((factionSalt + 1) * 0x2F6E2B1));
        }

        private float NextJitter(float amplitude)
        {
            return (float)(_rng.NextDouble() * 2.0 - 1.0) * amplitude;
        }

        private Vector2Int GetFactionHomeCoord(Faction f)
        {
            if (_director != null && _director.Territory != null)
            {
                return _director.Territory.WorldToZone(_director.GetFactionTownHallDefaultPos(f));
            }
            return f == Faction.Red
                ? new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1)
                : Vector2Int.zero;
        }

        private Vector2Int HomeCoord => GetFactionHomeCoord(ControlledFaction);

        private bool IsHostileOwner(Faction other)
        {
            if (other == Faction.None || other == ControlledFaction) return false;
            return _director != null ? _director.AreEnemies(ControlledFaction, other) : true;
        }

        private bool IsZoneAdjacentToAnyEnemy(Vector2Int zone)
        {
            if (_director == null || _director.Territory == null) return false;
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                if (IsHostileOwner(f) && _director.Territory.IsZoneAdjacentToFaction(zone, f))
                {
                    return true;
                }
            }
            return false;
        }

        private bool IsExploredByAI(Vector2Int zone)
        {
            return _director.Fog == null || _director.Fog.IsZoneExplored(ControlledFaction, zone);
        }

        private bool CanBuildMoreOf(BuildingType type)
        {
            return _director.CountBuildings(ControlledFaction, type) < _director.GetBuildingCap(ControlledFaction, type);
        }

        public void TriggerThinkNowForTest(float simulatedElapsedDelta = 0f)
        {
            if (_director == null) return;
            _matchElapsed += simulatedElapsedDelta;
            _expandCooldown = Mathf.Max(0f, _expandCooldown - simulatedElapsedDelta);
            _assaultCooldown = Mathf.Max(0f, _assaultCooldown - simulatedElapsedDelta);
            EvaluateThinkStep();
        }

        private void Update()
        {
            if (_director == null) return;
            if (GameManager.Instance != null && (GameManager.Instance.State != GameState.Playing || GameManager.Instance.IsOnlinePvP)) return;
            if (!_director.MatchConfig.IsAIControlled(ControlledFaction) || _director.IsFactionEliminated(ControlledFaction)) return;

            float dt = Time.deltaTime;
            _matchElapsed += dt;
            _expandCooldown = Mathf.Max(0f, _expandCooldown - dt);
            _assaultCooldown = Mathf.Max(0f, _assaultCooldown - dt);

            _thinkTimer -= dt;
            if (_thinkTimer > 0f) return;

            EvaluateThinkStep();
        }

        private void EvaluateThinkStep()
        {
            if (_director.IsFactionEliminated(ControlledFaction)) return;
            SyncPersonalityWithSeed();

            FactionEconomy econ = _director.GetEconomy(ControlledFaction);
            if (econ == null) return;

            CleanupDepletedQuarries();

            int aiZones = _director.Territory != null ? _director.Territory.GetOwnedZoneCount(ControlledFaction) : 1;
            int aiBuildings = CountCompletedOrPendingBuildings(ControlledFaction);
            int aiSoldiers = _director.CountUnits(ControlledFaction, UnitType.Soldier);
            int idleSoldiers = _director.CountAvailableSoldiers(ControlledFaction);

            int enemyCount = 0;
            int enemyZonesSum = 0;
            int enemyBuildingsSum = 0;
            int enemySoldiersMax = 0;
            for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
            {
                Faction other = FactionUtility.FromIndex(f);
                if (!IsHostileOwner(other) || _director.IsFactionEliminated(other)) continue;
                enemyCount++;
                enemyZonesSum += _director.Territory != null ? _director.Territory.GetOwnedZoneCount(other) : 1;
                enemyBuildingsSum += CountCompletedOrPendingBuildings(other);
                enemySoldiersMax = Mathf.Max(enemySoldiersMax, _director.CountUnits(other, UnitType.Soldier));
            }
            int playerZones = enemyCount > 0 ? Mathf.Max(1, Mathf.RoundToInt(enemyZonesSum / (float)enemyCount)) : 1;
            int playerBuildings = enemyCount > 0 ? Mathf.RoundToInt(enemyBuildingsSum / (float)enemyCount) : 0;
            int playerSoldiers = enemySoldiersMax;

            InspectHomeSecurity(out bool hasUrgentHomeSecurityNeutral, out bool hasSafeHomeBuffer, out bool opponentThreatensHome);

            LastPacing = EnemyAIStrategy.ComputeAdaptivePacing(
                aiZones,
                playerZones,
                aiBuildings,
                playerBuildings,
                aiSoldiers,
                playerSoldiers,
                _matchElapsed,
                opponentThreatensHome);
            _thinkTimer = LastPacing.ThinkIntervalSeconds;

            BuildingSpec towerSpec = GameConfig.GetSpec(BuildingType.DefenseTower);
            bool adjacentToEnemy = IsAdjacentToOpponent();

            // 1. Tactical Assault / Urgent Home-Border Counter-Assault
            if (LastPacing.AllowAssault && _assaultCooldown <= 0f && adjacentToEnemy && !HasActiveAssault()
                && CanBuildMoreOf(BuildingType.DefenseTower) && econ.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost))
            {
                bool strongSquad = (idleSoldiers >= 6 && idleSoldiers >= playerSoldiers)
                    || idleSoldiers >= Mathf.Max(4, _director.GetMaxSoldiers(ControlledFaction))
                    || (idleSoldiers >= 5 && playerSoldiers <= 3)
                    || (opponentThreatensHome && idleSoldiers >= 3);
                if (strongSquad && TryLaunchAdjacentAssault())
                {
                    _assaultCooldown = LastPacing.AssaultCooldownSeconds;
                    return;
                }
            }

            // Avoid stalling builders/carriers with too many simultaneous blueprints
            int pendingSites = CountPendingBuildings();
            if (pendingSites >= 2) return;

            Vector2Int home = HomeCoord;
            int homeTrees = _director.GetTreeCountInZone(home);
            int homeStone = _director.GetRemainingStoneInZone(home);
            int homeFoodSpots = CountFoodSourcesInZone(home);

            bool hasHomeWoodcutter = HasCompleteOrPendingInZone(home, BuildingType.Woodcutter);
            bool hasHomeQuarry = HasCompleteOrPendingInZone(home, BuildingType.StoneQuarry);
            bool hasHomeFood = HasAnyFoodHouseInZone(home);

            int woodcutters = _director.CountBuildings(ControlledFaction, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(ControlledFaction, BuildingType.StoneQuarry);
            int pathfinders = _director.CountBuildings(ControlledFaction, BuildingType.PathfinderLodge);
            int barracks = _director.CountBuildings(ControlledFaction, BuildingType.Barracks);
            int totalFoodHouses = _director.CountBuildings(ControlledFaction, BuildingType.HunterLodge)
                + _director.CountBuildings(ControlledFaction, BuildingType.Farm)
                + _director.CountBuildings(ControlledFaction, BuildingType.FishermanHut);

            int totalZones = _director.Territory != null ? _director.Territory.TotalZoneCount : GameConfig.TotalZones;
            bool canExpand = _expandCooldown <= 0f
                && aiZones < totalZones
                && CanBuildMoreOf(BuildingType.DefenseTower)
                && econ.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost);

            // While 1 blueprint is already underway, only place urgent home defense or critical missing starter core
            bool allowOnlyCritical = pendingSites >= 1;

            bool canProtectThreatenedZone = CanBuildAnyMilitiaReserve(econ, opponentThreatensHome, out bool hasUnprotectedHomeUnderThreat);

            var decisionInput = new DomesticDecisionInput
            {
                OwnedZones = aiZones,
                HomeUntappedWood = homeTrees,
                HomeUntappedStone = homeStone,
                HomeUntappedFood = homeFoodSpots,
                HasHomeWoodcutter = hasHomeWoodcutter,
                HasHomeQuarry = hasHomeQuarry,
                HasHomeFood = hasHomeFood,
                HasPathfinder = pathfinders >= 1,
                Woodcutters = woodcutters,
                Quarries = quarries,
                FoodHouses = totalFoodHouses,
                Barracks = barracks,
                ZonesNeedingQuarry = CanBuildMoreOf(BuildingType.StoneQuarry) ? CountZonesNeedingQuarry() : 0,
                ZonesNeedingWoodcutter = CanBuildMoreOf(BuildingType.Woodcutter) ? CountForestZonesWithoutWoodcutter() : 0,
                ZonesNeedingFood = CountFoodZonesWithoutHouse(),
                OwnedStoneLeft = CountTotalOwnedRemainingStone(),
                CurrentWood = econ.Wood,
                CurrentStone = econ.Stone,
                CurrentFood = econ.Food,
                IdleSoldiers = idleSoldiers,
                MaxSoldiers = _director.GetMaxSoldiers(ControlledFaction),
                CanExpandNeutral = canExpand,
                HasUrgentHomeSecurityNeutral = hasUrgentHomeSecurityNeutral,
                AllowNonSecurityExpansion = LastPacing.AllowNonSecurityExpansion,
                HasSafeHomeBuffer = hasSafeHomeBuffer,
                CanProtectThreatenedZone = canProtectThreatenedZone,
                HasUnprotectedHomeUnderThreat = hasUnprotectedHomeUnderThreat
            };

            _actionScratch.Clear();
            AddCandidateAction(AIActionKind.ClaimNeutralZone, decisionInput, allowOnlyCritical && !hasUrgentHomeSecurityNeutral);
            AddCandidateAction(AIActionKind.BuildWoodcutter, decisionInput, allowOnlyCritical && woodcutters >= 1);
            AddCandidateAction(AIActionKind.BuildPathfinder, decisionInput, allowOnlyCritical && pathfinders >= 1);
            AddCandidateAction(AIActionKind.BuildStoneQuarry, decisionInput, allowOnlyCritical && quarries >= 1);
            AddCandidateAction(AIActionKind.BuildFoodHouse, decisionInput, allowOnlyCritical && totalFoodHouses >= 1);
            AddCandidateAction(AIActionKind.BuildBarracks, decisionInput, allowOnlyCritical && barracks >= 1);
            AddCandidateAction(AIActionKind.BuildMilitiaGarrison, decisionInput, allowOnlyCritical && !hasUnprotectedHomeUnderThreat);

            // Insertion sort (small fixed list, zero GC)
            for (int i = 1; i < _actionScratch.Count; i++)
            {
                var key = _actionScratch[i];
                int j = i - 1;
                while (j >= 0 && _actionScratch[j].score < key.score)
                {
                    _actionScratch[j + 1] = _actionScratch[j];
                    j--;
                }
                _actionScratch[j + 1] = key;
            }

            for (int i = 0; i < _actionScratch.Count; i++)
            {
                if (_actionScratch[i].score <= -500f) break;
                if (TryExecuteAction(_actionScratch[i].action, hasUrgentHomeSecurityNeutral))
                {
                    return;
                }
            }
        }

        private void AddCandidateAction(AIActionKind kind, in DomesticDecisionInput input, bool skipForPendingQueue)
        {
            if (skipForPendingQueue) return;
            float score = EnemyAIStrategy.ScoreActionUtility(kind, input, CurrentPersonality, NextJitter(3.2f));
            if (score > -500f)
            {
                _actionScratch.Add((kind, score));
            }
        }

        private bool TryExecuteAction(AIActionKind action, bool hasUrgentHomeSecurityNeutral)
        {
            switch (action)
            {
                case AIActionKind.BuildWoodcutter:
                    return CanBuildMoreOf(BuildingType.Woodcutter) && TryBuildInBestOwnedZone(BuildingType.Woodcutter);
                case AIActionKind.BuildPathfinder:
                    return CanBuildMoreOf(BuildingType.PathfinderLodge) && TryBuildInBestOwnedZone(BuildingType.PathfinderLodge);
                case AIActionKind.BuildStoneQuarry:
                    return CanBuildMoreOf(BuildingType.StoneQuarry) && TryBuildInBestOwnedZone(BuildingType.StoneQuarry);
                case AIActionKind.BuildFoodHouse:
                    return TryBuildBestFoodHouse();
                case AIActionKind.BuildBarracks:
                    return CanBuildMoreOf(BuildingType.Barracks) && TryBuildInBestOwnedZone(BuildingType.Barracks);
                case AIActionKind.BuildMilitiaGarrison:
                    return TryBuildBestMilitiaReserve();
                case AIActionKind.ClaimNeutralZone:
                    if (TryClaimAdjacentNeutralZone(urgentHomeSecurityOnly: hasUrgentHomeSecurityNeutral && LastPacing.AllowNonSecurityExpansion == false))
                    {
                        _expandCooldown = LastPacing.ExpandCooldownSeconds;
                        return true;
                    }
                    return false;
                default:
                    return false;
            }
        }

        private void FillZoneNeighbors(Vector2Int zone, List<Vector2Int> dest)
        {
            dest.Clear();
            var topo = _director.World != null ? _director.World.Topology : null;
            if (topo != null)
            {
                IReadOnlyList<Vector2Int> nbrs = topo.GetNeighbors(zone);
                if (nbrs != null)
                {
                    for (int i = 0; i < nbrs.Count; i++) dest.Add(nbrs[i]);
                    return;
                }
            }

            if (zone.x > 0) dest.Add(new Vector2Int(zone.x - 1, zone.y));
            if (zone.x + 1 < GameConfig.ZoneGridCount) dest.Add(new Vector2Int(zone.x + 1, zone.y));
            if (zone.y > 0) dest.Add(new Vector2Int(zone.x, zone.y - 1));
            if (zone.y + 1 < GameConfig.ZoneGridCount) dest.Add(new Vector2Int(zone.x, zone.y + 1));
        }

        private bool ContainsZone(List<Vector2Int> list, Vector2Int zone)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == zone) return true;
            }
            return false;
        }

        private void InspectHomeSecurity(out bool hasUrgentNeutral, out bool hasSafeHomeBuffer, out bool opponentThreatensHome)
        {
            hasUrgentNeutral = false;
            hasSafeHomeBuffer = true;
            opponentThreatensHome = false;

            if (_director.Territory == null) return;

            Vector2Int home = HomeCoord;
            FillZoneNeighbors(home, _homeNeighborsScratch);

            for (int i = 0; i < _homeNeighborsScratch.Count; i++)
            {
                Vector2Int nbr = _homeNeighborsScratch[i];
                Faction owner = _director.Territory.GetZoneOwner(nbr);
                if (IsHostileOwner(owner))
                {
                    opponentThreatensHome = true;
                    hasSafeHomeBuffer = false;
                    continue;
                }

                if (_director.AreAllies(owner, ControlledFaction)) continue;

                // Neutral neighbor bordering AI Home Zone
                hasSafeHomeBuffer = false;
                if (!IsExploredByAI(nbr)) continue;

                FillZoneNeighbors(nbr, _neighborScratch);
                for (int j = 0; j < _neighborScratch.Count; j++)
                {
                    if (IsHostileOwner(_director.Territory.GetZoneOwner(_neighborScratch[j])))
                    {
                        hasUrgentNeutral = true;
                        opponentThreatensHome = true;
                        break;
                    }
                }
            }
        }

        private int CountCompletedOrPendingBuildings(Faction faction)
        {
            int count = 0;
            for (int i = 0; i < _director.Buildings.Count; i++)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != faction) continue;
                if (b.State == BuildingState.UnderDemolition) continue;
                count++;
            }
            return count;
        }

        private int CountFoodSourcesInZone(Vector2Int zone)
        {
            return _director.GetFertileFieldCountInZone(zone)
                + _director.GetFishShoalCountInZone(zone)
                + _director.GetDeerCountInZone(zone);
        }

        private bool HasAnyFoodHouseInZone(Vector2Int zone)
        {
            return HasCompleteOrPendingInZone(zone, BuildingType.Farm)
                || HasCompleteOrPendingInZone(zone, BuildingType.FishermanHut)
                || HasCompleteOrPendingInZone(zone, BuildingType.HunterLodge);
        }

        private bool HasActiveAssault()
        {
            for (int i = 0; i < _director.ActiveAssaults.Count; i++)
            {
                AssaultOperation op = _director.ActiveAssaults[i];
                if (op != null && op.Attacker == ControlledFaction && op.State != AssaultState.Completed && op.State != AssaultState.FailedCanceled)
                {
                    return true;
                }
            }
            return false;
        }

        private int CountPendingBuildings()
        {
            int count = 0;
            for (int i = 0; i < _director.Buildings.Count; i++)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != ControlledFaction) continue;
                if (b.State == BuildingState.Blueprint || b.State == BuildingState.UnderConstruction) count++;
            }
            return count;
        }

        private int CountTotalOwnedRemainingStone()
        {
            int total = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) == ControlledFaction)
                {
                    total += _director.GetRemainingStoneInZone(z);
                }
            }
            return total;
        }

        private int CountTotalOwnedStandingTrees()
        {
            int total = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) == ControlledFaction)
                {
                    total += _director.GetTreeCountInZone(z);
                }
            }
            return total;
        }

        private bool HasCompleteOrPendingInZone(Vector2Int zone, BuildingType type)
        {
            for (int i = 0; i < _director.Buildings.Count; i++)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != ControlledFaction) continue;
                if (b.ZoneCoord == zone && b.Type == type) return true;
            }
            return false;
        }

        private int CountZonesNeedingQuarry()
        {
            int count = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                if (_director.GetRemainingStoneInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.StoneQuarry)) count++;
            }
            return count;
        }

        private int CountForestZonesWithoutWoodcutter()
        {
            int count = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                if (_director.GetTreeCountInZone(z) >= 2 && !HasCompleteOrPendingInZone(z, BuildingType.Woodcutter)) count++;
            }
            return count;
        }

        private int CountFoodZonesWithoutHouse()
        {
            int count = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                if (_director.GetFertileFieldCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.Farm)) { count++; continue; }
                if (_director.GetFishShoalCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.FishermanHut)) { count++; continue; }
                if (_director.GetDeerCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.HunterLodge)) count++;
            }
            return count;
        }

        private void CleanupDepletedQuarries()
        {
            for (int i = _director.Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != ControlledFaction) continue;
                if (b.Type == BuildingType.StoneQuarry && b.State == BuildingState.Complete && _director.GetRemainingStoneInZone(b.ZoneCoord) <= 0)
                {
                    _director.TryDemolishBuilding(ControlledFaction, b, out _);
                }
            }
        }

        private bool TryBuildBestFoodHouse()
        {
            if (TryBuildInBestOwnedZone(BuildingType.Farm)) return true;
            if (TryBuildInBestOwnedZone(BuildingType.FishermanHut)) return true;
            return TryBuildInBestOwnedZone(BuildingType.HunterLodge);
        }

        private bool IsAdjacentToOpponent()
        {
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (!IsExploredByAI(z)) continue;
                if (IsHostileOwner(_director.Territory.GetZoneOwner(z)) && _director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction))
                    return true;
            }
            return false;
        }

        private bool TryBuildInBestOwnedZone(BuildingType type)
        {
            if (!CanBuildMoreOf(type)) return false;

            Vector2Int homeCoord = HomeCoord;
            int ownedZones = _director.Territory != null ? _director.Territory.GetOwnedZoneCount(ControlledFaction) : 1;

            _candidateZoneScratch.Clear();
            var candidates = _candidateZoneScratch;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            IslandTopology topo = _director.World != null ? _director.World.Topology : null;
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                if (!IsExploredByAI(z)) continue;
                if (type == BuildingType.StoneQuarry && _director.GetRemainingStoneInZone(z) <= 0) continue;
                if (type == BuildingType.Woodcutter && _director.GetTreeCountInZone(z) <= 0) continue;
                if (type == BuildingType.HunterLodge && _director.GetDeerCountInZone(z) <= 0) continue;
                if (type == BuildingType.Farm && (_director.GetFertileFieldCountInZone(z) <= 0 || HasCompleteOrPendingInZone(z, BuildingType.Farm))) continue;
                if (type == BuildingType.FishermanHut && (_director.GetFishShoalCountInZone(z) <= 0 || HasCompleteOrPendingInZone(z, BuildingType.FishermanHut))) continue;

                float score = HasCompleteOrPendingInZone(z, type) ? -100f : 0f;
                int homeProgress = topo != null && topo.PlayerCount >= 3
                    ? Mathf.Max(0, 8 - topo.GetHopDistance(ControlledFaction, z))
                    : (ControlledFaction == Faction.Red
                        ? (z.x + z.y)
                        : ((GameConfig.ZoneGridCount - 1) * 2 - (z.x + z.y)));

                // Use home-zone resources before expanding production elsewhere
                if (z == homeCoord && ownedZones <= 3) score += 22f;

                switch (type)
                {
                    case BuildingType.Woodcutter:
                        score += _director.GetTotalTreeCountInZone(z) * 5f;
                        break;
                    case BuildingType.StoneQuarry:
                        score += _director.GetRemainingStoneInZone(z) * 4f;
                        break;
                    case BuildingType.Farm:
                        score += 40f - _director.GetTotalTreeCountInZone(z) * 4f;
                        break;
                    case BuildingType.FishermanHut:
                        score += _director.HasBridgeInZone(z) ? 15f : 65f;
                        break;
                    case BuildingType.HunterLodge:
                        score += _director.GetDeerCountInZone(z) * 15f + _director.GetTotalTreeCountInZone(z) * 3f;
                        break;
                    case BuildingType.Barracks:
                        score += (z == homeCoord) ? 25f : homeProgress * 3f;
                        break;
                    case BuildingType.PathfinderLodge:
                        score += (z == homeCoord) ? 20f : 0f;
                        break;
                }
                score += NextJitter(2.5f);
                candidates.Add((z, score));
            }

            candidates.Sort((a, b) => b.score.CompareTo(a.score));

            float footprint = GameConfig.GetSpec(type).FootprintRadius;
            for (int idx = 0; idx < candidates.Count; idx++)
            {
                Vector2Int zone = candidates[idx].zone;
                Vector3 center = _director.Territory.GetZoneCenter(zone);

                // First pass prefers interior spots away from coastal/border edges so builders always reach all 4 sides
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    float margin = attempt < 16 ? footprint + 2.0f : footprint + 0.6f;
                    float spread = attempt < 16 ? 9.5f : 11.5f;
                    Vector3 candidate = center + new Vector3(
                        (float)(_rng.NextDouble() * 2.0 - 1.0) * spread,
                        0f,
                        (float)(_rng.NextDouble() * 2.0 - 1.0) * spread);
                    if (_director.World != null && _director.World.Topology != null)
                    {
                        candidate = _director.World.Topology.ClampInsideZone(candidate, zone, margin);
                        if (!_director.World.IsInsidePlayableIsland(candidate, margin + 1.0f)) continue;
                        candidate.y = _director.World.SampleHeight(candidate.x, candidate.z);
                    }
                    if (_director.TryPlaceBuilding(ControlledFaction, type, candidate, out _))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private bool TryClaimAdjacentNeutralZone(bool urgentHomeSecurityOnly)
        {
            if (!CanBuildMoreOf(BuildingType.DefenseTower)) return false;

            FactionEconomy econ = _director.GetEconomy(ControlledFaction);
            int ownedZones = _director.Territory != null ? _director.Territory.GetOwnedZoneCount(ControlledFaction) : 1;
            int ownedStoneLeft = CountTotalOwnedRemainingStone();
            int ownedTrees = CountTotalOwnedStandingTrees();

            FillZoneNeighbors(HomeCoord, _homeNeighborsScratch);

            _opponentCenterScratch.Clear();
            var opponentCenters = _opponentCenterScratch;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int coord = coords[i];
                if (!IsExploredByAI(coord)) continue;
                if (IsHostileOwner(_director.Territory.GetZoneOwner(coord)))
                {
                    opponentCenters.Add(_director.Territory.GetZoneCenter(coord));
                }
            }

            int totalFoodHouses = _director.CountBuildings(ControlledFaction, BuildingType.HunterLodge)
                + _director.CountBuildings(ControlledFaction, BuildingType.Farm)
                + _director.CountBuildings(ControlledFaction, BuildingType.FishermanHut);
            int woodcutters = _director.CountBuildings(ControlledFaction, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(ControlledFaction, BuildingType.StoneQuarry);
            Vector2Int mapCenterCoord = _director.World != null && _director.World.Topology != null
                ? _director.World.Topology.GetCenterZoneCoord()
                : new Vector2Int(2, 2);
            Vector3 centerZonePos = _director.Territory.GetZoneCenter(mapCenterCoord);

            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool foundAny = false;

            for (int ci = 0; ci < coords.Count; ci++)
            {
                Vector2Int z = coords[ci];
                if (!IsExploredByAI(z)) continue;
                if (_director.Territory.GetZoneOwner(z) != Faction.None) continue;
                if (!_director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction)) continue;

                bool hasAnyTowerInZone = false;
                for (int bi = 0; bi < _director.Buildings.Count; bi++)
                {
                    BuildingInstance b = _director.Buildings[bi];
                    if (b == null || b.IsDestroyed) continue;
                    if ((b.Type == BuildingType.DefenseTower || b.Type == BuildingType.TownHall)
                        && (_director.Territory.WorldToZone(b.transform.position) == z || b.ZoneCoord == z))
                    {
                        hasAnyTowerInZone = true;
                        break;
                    }
                }
                if (hasAnyTowerInZone) continue;

                bool isHomeNeighbor = ContainsZone(_homeNeighborsScratch, z);
                if (urgentHomeSecurityOnly && !isHomeNeighbor) continue;

                bool adjOpponent = false;
                FillZoneNeighbors(z, _neighborScratch);
                for (int n = 0; n < _neighborScratch.Count; n++)
                {
                    if (IsHostileOwner(_director.Territory.GetZoneOwner(_neighborScratch[n])))
                    {
                        adjOpponent = true;
                        break;
                    }
                }

                Vector3 center = _director.Territory.GetZoneCenter(z);
                float distRef;
                if (opponentCenters.Count > 0)
                {
                    float minDist = float.MaxValue;
                    for (int b = 0; b < opponentCenters.Count; b++)
                    {
                        float d = Vector3.Distance(center, opponentCenters[b]);
                        if (d < minDist) minDist = d;
                    }
                    distRef = minDist;
                }
                else
                {
                    distRef = Vector3.Distance(center, centerZonePos);
                }

                var eval = new NeutralZoneEvalInput
                {
                    IsHomeNeighbor = isHomeNeighbor,
                    IsAdjacentToOpponent = adjOpponent,
                    OpponentWithinTwoHopsOfHome = adjOpponent && isHomeNeighbor,
                    IsCenterZone = z == mapCenterCoord,
                    DistToOpponentOrCenter = distRef,
                    ZoneTrees = _director.GetTotalTreeCountInZone(z),
                    ZoneStone = _director.GetRemainingStoneInZone(z),
                    ZoneFertileFields = _director.GetFertileFieldCountInZone(z),
                    ZoneFishShoals = _director.GetFishShoalCountInZone(z),
                    ZoneHasBridge = _director.HasBridgeInZone(z),
                    ZoneDeer = _director.GetDeerCountInZone(z),
                    OwnedZones = ownedZones,
                    OwnedTrees = ownedTrees,
                    OwnedStoneLeft = ownedStoneLeft,
                    CurrentWood = econ != null ? econ.Wood : 0,
                    CurrentStone = econ != null ? econ.Stone : 0,
                    Woodcutters = woodcutters,
                    Quarries = quarries,
                    FoodHouses = totalFoodHouses
                };

                float score = EnemyAIStrategy.ScoreNeutralExpansionZone(eval, CurrentPersonality, NextJitter(3.0f));
                if (!foundAny || score > bestScore)
                {
                    bestScore = score;
                    bestZone = z;
                    foundAny = true;
                }
            }

            if (!foundAny) return false;

            Vector3 bestCenter = _director.Territory.GetZoneCenter(bestZone);
            if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, ControlledFaction, bestCenter, _director.Buildings, _director.ActiveAssaults, out bool isAss, out _)
                && !isAss && _director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, bestCenter, out _))
            {
                return true;
            }

            float footprint = GameConfig.GetSpec(BuildingType.DefenseTower).FootprintRadius;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                float margin = attempt < 10 ? footprint + 1.8f : footprint + 0.5f;
                Vector3 candidate = bestCenter + new Vector3(
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * 9f,
                    0f,
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * 9f);
                if (_director.World != null && _director.World.Topology != null)
                {
                    candidate = _director.World.Topology.ClampInsideZone(candidate, bestZone, margin);
                    candidate.y = _director.World.SampleHeight(candidate.x, candidate.z);
                }
                if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, ControlledFaction, candidate, _director.Buildings, _director.ActiveAssaults, out bool isAssault, out _)
                    && !isAssault && _director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryLaunchAdjacentAssault()
        {
            if (!CanBuildMoreOf(BuildingType.DefenseTower)) return false;

            FillZoneNeighbors(HomeCoord, _homeNeighborsScratch);

            int idleSoldiers = _director.CountAvailableSoldiers(ControlledFaction);
            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool found = false;

            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int ci = 0; ci < coords.Count; ci++)
            {
                Vector2Int z = coords[ci];
                if (!IsExploredByAI(z)) continue;
                Faction zoneOwner = _director.Territory.GetZoneOwner(z);
                if (!IsHostileOwner(zoneOwner)) continue;
                if (!_director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction)) continue;

                Vector2Int enemyHomeCoord = GetFactionHomeCoord(zoneOwner);
                Vector3 enemyHallPos = _director.GetFactionTownHallDefaultPos(zoneOwner);

                int valuableCount = 0;
                for (int i = 0; i < _director.Buildings.Count; i++)
                {
                    BuildingInstance b = _director.Buildings[i];
                    if (b == null || b.IsDestroyed || b.Owner != zoneOwner || b.ZoneCoord != z) continue;
                    if (b.Type == BuildingType.Barracks || b.Type == BuildingType.StoneQuarry || b.Type == BuildingType.Farm || b.Type == BuildingType.FishermanHut)
                    {
                        valuableCount++;
                    }
                }

                Vector3 center = _director.Territory.GetZoneCenter(z);
                bool bordersAiHome = ContainsZone(_homeNeighborsScratch, z);
                float distToEnemyHall = Vector3.Distance(center, enemyHallPos);
                float score = EnemyAIStrategy.ScoreAssaultTarget(
                    z == enemyHomeCoord,
                    bordersAiHome,
                    valuableCount,
                    idleSoldiers,
                    distToEnemyHall,
                    CurrentPersonality);

                if (!found || score > bestScore)
                {
                    bestScore = score;
                    bestZone = z;
                    found = true;
                }
            }

            if (!found) return false;

            // Defeat enemy Citizen Militia Reserve first before attempting to place a Watchtower
            if (_director.Territory.FindAnyEnemyMilitiaGarrisonInZone(bestZone, ControlledFaction, _director.Buildings) != null)
            {
                if (_director.HasActiveMilitiaSiegeInZone(bestZone)) return false;
                return _director.TryStartMilitiaSiege(ControlledFaction, bestZone, out _);
            }

            Vector3 targetCenter = _director.Territory.GetZoneCenter(bestZone);
            if (_director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, targetCenter, out _)) return true;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 candidate = targetCenter + new Vector3(
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * 6.5f,
                    0f,
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * 6.5f);
                if (_director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanBuildAnyMilitiaReserve(FactionEconomy econ, bool opponentThreatensHome, out bool unprotectedHomeUnderThreat)
        {
            unprotectedHomeUnderThreat = false;
            if (_director.Territory == null || econ == null) return false;
            BuildingSpec spec = GameConfig.GetSpec(BuildingType.MilitiaGarrison);
            if (!econ.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost)) return false;
            if (!CanBuildMoreOf(BuildingType.MilitiaGarrison)) return false;

            bool any = false;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                bool threatened = (z == HomeCoord && opponentThreatensHome) || IsZoneAdjacentToAnyEnemy(z);
                if (!threatened) continue;
                if (_director.HasActiveMilitiaSiegeInZone(z)) continue;
                if (_director.Territory.HasAnyMilitiaGarrisonInZone(z, _director.Buildings)) continue;
                if (_director.Fences != null && _director.Fences.GetCooldownRemaining(z) > 0.05f) continue;
                any = true;
                if (z == HomeCoord) unprotectedHomeUnderThreat = true;
            }
            return any;
        }

        private bool TryBuildBestMilitiaReserve()
        {
            if (_director.Territory == null) return false;
            FactionEconomy econ = _director.GetEconomy(ControlledFaction);
            BuildingSpec spec = GameConfig.GetSpec(BuildingType.MilitiaGarrison);
            if (econ == null || !econ.CanAfford(spec.WoodCost, spec.StoneCost, spec.FoodCost)) return false;
            if (!CanBuildMoreOf(BuildingType.MilitiaGarrison)) return false;

            InspectHomeSecurity(out _, out _, out bool opponentThreatensHome);
            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool found = false;

            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int z = coords[i];
                if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                if (_director.HasActiveMilitiaSiegeInZone(z)) continue;
                if (_director.Territory.HasAnyMilitiaGarrisonInZone(z, _director.Buildings)) continue;
                if (_director.Fences != null && _director.Fences.GetCooldownRemaining(z) > 0.05f) continue;

                bool adjEnemy = IsZoneAdjacentToAnyEnemy(z);
                if (!adjEnemy && !(z == HomeCoord && opponentThreatensHome)) continue;

                float s = (z == HomeCoord ? 100f : 50f) + (adjEnemy ? 35f : 0f);
                if (!found || s > bestScore)
                {
                    bestScore = s;
                    bestZone = z;
                    found = true;
                }
            }

            if (!found) return false;

            float footprint = spec.FootprintRadius;
            Vector3 center = _director.Territory.GetZoneCenter(bestZone);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                float margin = attempt < 16 ? footprint + 2.0f : footprint + 0.6f;
                float spread = attempt < 16 ? 9.5f : 11.5f;
                Vector3 candidate = center + new Vector3(
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * spread,
                    0f,
                    (float)(_rng.NextDouble() * 2.0 - 1.0) * spread);
                if (_director.World != null && _director.World.Topology != null)
                {
                    candidate = _director.World.Topology.ClampInsideZone(candidate, bestZone, margin);
                    if (!_director.World.IsInsidePlayableIsland(candidate, margin + 1.0f)) continue;
                    candidate.y = _director.World.SampleHeight(candidate.x, candidate.z);
                }
                if (_director.TryPlaceBuilding(ControlledFaction, BuildingType.MilitiaGarrison, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
