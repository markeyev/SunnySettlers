using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Competitive, zero-cheat strategic AI Rival for the Red Kingdom on the 25-zone map:
    /// follows exact Fog of War and per-building-type cap parity with Blue, builds a Pathfinder's Lodge
    /// early to scout adjacent zones, picks optimal zone types for each craft, scales to double Barracks
    /// and full 8-soldier parity, expands aggressively toward explored Stone & Center, clears depleted
    /// quarries, and launches decisive assaults only into explored border zones.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        public Faction ControlledFaction { get; private set; } = Faction.Red;
        public Faction OpponentFaction => FactionUtility.GetEnemy(ControlledFaction);

        private SettlementDirector _director;
        private float _thinkTimer = 3.0f;
        private float _matchElapsed;
        private float _expandCooldown = 10f;
        private float _assaultCooldown = 30f;
        private readonly List<(Vector2Int zone, float score)> _candidateZoneScratch = new List<(Vector2Int zone, float score)>(25);
        private readonly List<Vector3> _opponentCenterScratch = new List<Vector3>(25);

        public void Initialize(SettlementDirector director, Faction controlledFaction = Faction.Red)
        {
            _director = director;
            ControlledFaction = controlledFaction == Faction.None ? Faction.Red : controlledFaction;
        }

        private bool IsExploredByAI(Vector2Int zone)
        {
            return _director.Fog == null || _director.Fog.IsZoneExplored(ControlledFaction, zone);
        }

        private bool CanBuildMoreOf(BuildingType type)
        {
            return _director.CountBuildings(ControlledFaction, type) < _director.GetBuildingCap(ControlledFaction, type);
        }

        private void Update()
        {
            if (_director == null) return;
            if (GameManager.Instance != null && (GameManager.Instance.State != GameState.Playing || GameManager.Instance.IsOnlinePvP)) return;

            float dt = Time.deltaTime;
            _matchElapsed += dt;
            _expandCooldown = Mathf.Max(0f, _expandCooldown - dt);
            _assaultCooldown = Mathf.Max(0f, _assaultCooldown - dt);

            _thinkTimer -= dt;
            if (_thinkTimer > 0f) return;
            _thinkTimer = 2.0f;

            FactionEconomy econ = _director.GetEconomy(ControlledFaction);
            if (econ == null) return;

            CleanupDepletedQuarries();

            int idleSoldiers = _director.CountAvailableSoldiers(ControlledFaction);
            int enemySoldiers = _director.CountUnits(OpponentFaction, UnitType.Soldier);
            bool adjacentToEnemy = IsAdjacentToOpponent();

            BuildingSpec towerSpec = GameConfig.GetSpec(BuildingType.DefenseTower);

            // 1. Tactical Assault: launch when AI has full parity/advantage and no assault is already active
            if (_matchElapsed >= 75f && _assaultCooldown <= 0f && adjacentToEnemy && !HasActiveAssault()
                && CanBuildMoreOf(BuildingType.DefenseTower) && econ.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost))
            {
                bool strongSquad = (idleSoldiers >= 6 && idleSoldiers >= enemySoldiers)
                    || idleSoldiers >= GameConfig.GetMaxSoldiers(ControlledFaction)
                    || (idleSoldiers >= 5 && enemySoldiers <= 3);
                if (strongSquad && TryLaunchAdjacentAssault())
                {
                    _assaultCooldown = 30f;
                    return;
                }
            }

            // Avoid stalling builders/carriers with too many simultaneous blueprints
            int pendingSites = CountPendingBuildings();
            if (pendingSites >= 2) return;

            // Expansion takes priority over redundant domestic houses once core economy starts or Heartland Stone is low
            int ownedStoneLeft = CountTotalOwnedRemainingStone();
            int pathfinders = _director.CountBuildings(ControlledFaction, BuildingType.PathfinderLodge);
            int barracks = _director.CountBuildings(ControlledFaction, BuildingType.Barracks);
            int woodcutters = _director.CountBuildings(ControlledFaction, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(ControlledFaction, BuildingType.StoneQuarry);
            int totalFoodHouses = _director.CountBuildings(ControlledFaction, BuildingType.HunterLodge)
                + _director.CountBuildings(ControlledFaction, BuildingType.Farm)
                + _director.CountBuildings(ControlledFaction, BuildingType.FishermanHut);

            // 2. Essential Starter Core (Woodcutter -> Pathfinder Lodge -> Stone Quarry -> Food -> Barracks)
            if (woodcutters < 1 && CanBuildMoreOf(BuildingType.Woodcutter) && TryBuildInBestOwnedZone(BuildingType.Woodcutter)) return;
            if (pathfinders < 1 && CanBuildMoreOf(BuildingType.PathfinderLodge) && TryBuildInBestOwnedZone(BuildingType.PathfinderLodge)) return;
            if (quarries < 1 && CanBuildMoreOf(BuildingType.StoneQuarry) && CountZonesNeedingQuarry() > 0 && TryBuildInBestOwnedZone(BuildingType.StoneQuarry)) return;
            if (totalFoodHouses < 1 && TryBuildBestFoodHouse()) return;
            if (barracks < 1 && CanBuildMoreOf(BuildingType.Barracks) && TryBuildInBestOwnedZone(BuildingType.Barracks)) return;

            // 3. Aggressive Territory Expansion for explored Stone, Unlimited Food, and Center control
            bool lowStoneNeedExpansion = ownedStoneLeft < 10 && econ.Stone < 6;
            if ((lowStoneNeedExpansion || !adjacentToEnemy) && _expandCooldown <= 0f
                && CanBuildMoreOf(BuildingType.DefenseTower) && econ.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = 10f;
                    return;
                }
            }

            // Only queue secondary buildings when builders/deliveries are caught up cleanly
            if (pendingSites >= 1) return;

            // 4. Secondary Economy & Double-Barracks Army Scaling (obeys occupied-zone building caps)
            int ownedZones = _director.Territory != null ? _director.Territory.GetOwnedZoneCount(ControlledFaction) : 1;
            if (quarries < 2 && CanBuildMoreOf(BuildingType.StoneQuarry) && CountZonesNeedingQuarry() > 0 && TryBuildInBestOwnedZone(BuildingType.StoneQuarry)) return;
            if (totalFoodHouses < 2 && CountFoodZonesWithoutHouse() > 0 && TryBuildBestFoodHouse()) return;
            if (woodcutters < 2 && CanBuildMoreOf(BuildingType.Woodcutter) && CountForestZonesWithoutWoodcutter() > 0 && TryBuildInBestOwnedZone(BuildingType.Woodcutter)) return;

            if (barracks < 2 && CanBuildMoreOf(BuildingType.Barracks) && ownedZones >= 3 && (totalFoodHouses >= 2 || econ.Food >= 8) && econ.Food >= 6 && TryBuildInBestOwnedZone(BuildingType.Barracks))
            {
                return;
            }
            if (totalFoodHouses < 3 && CountFoodZonesWithoutHouse() > 0 && econ.Food < 14 && TryBuildBestFoodHouse()) return;

            // 5. Continued Frontier Expansion across remaining valuable explored neutral zones
            if (_expandCooldown <= 0f && ownedZones < GameConfig.TotalZones
                && CanBuildMoreOf(BuildingType.DefenseTower) && econ.CanAfford(towerSpec.WoodCost, towerSpec.StoneCost))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = adjacentToEnemy ? 20f : 10f;
                }
            }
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
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) == ControlledFaction)
                    {
                        total += _director.GetRemainingStoneInZone(z);
                    }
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
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                    if (_director.GetRemainingStoneInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.StoneQuarry)) count++;
                }
            }
            return count;
        }

        private int CountForestZonesWithoutWoodcutter()
        {
            int count = 0;
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                    if (_director.GetTreeCountInZone(z) >= 2 && !HasCompleteOrPendingInZone(z, BuildingType.Woodcutter)) count++;
                }
            }
            return count;
        }

        private int CountFoodZonesWithoutHouse()
        {
            int count = 0;
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                    if (_director.GetFertileFieldCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.Farm)) { count++; continue; }
                    if (_director.GetFishShoalCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.FishermanHut)) { count++; continue; }
                    if (_director.GetDeerCountInZone(z) > 0 && !HasCompleteOrPendingInZone(z, BuildingType.HunterLodge)) count++;
                }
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
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (!IsExploredByAI(z)) continue;
                    if (_director.Territory.GetZoneOwner(z) == OpponentFaction && _director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction))
                        return true;
                }
            }
            return false;
        }

        private bool TryBuildInBestOwnedZone(BuildingType type)
        {
            if (!CanBuildMoreOf(type)) return false;

            Vector2Int homeCoord = ControlledFaction == Faction.Red
                ? new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1)
                : Vector2Int.zero;

            _candidateZoneScratch.Clear();
            var candidates = _candidateZoneScratch;
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != ControlledFaction) continue;
                    if (!IsExploredByAI(z)) continue;
                    if (type == BuildingType.StoneQuarry && _director.GetRemainingStoneInZone(z) <= 0) continue;
                    if (type == BuildingType.Woodcutter && _director.GetTreeCountInZone(z) <= 0) continue;
                    if (type == BuildingType.HunterLodge && _director.GetDeerCountInZone(z) <= 0) continue;
                    if (type == BuildingType.Farm && (_director.GetFertileFieldCountInZone(z) <= 0 || HasCompleteOrPendingInZone(z, BuildingType.Farm))) continue;
                    if (type == BuildingType.FishermanHut && (_director.GetFishShoalCountInZone(z) <= 0 || HasCompleteOrPendingInZone(z, BuildingType.FishermanHut))) continue;

                    float score = HasCompleteOrPendingInZone(z, type) ? -100f : 0f;
                    int homeProgress = ControlledFaction == Faction.Red
                        ? (z.x + z.y)
                        : ((GameConfig.ZoneGridCount - 1) * 2 - (z.x + z.y));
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
                    candidates.Add((z, score));
                }
            }

            candidates.Sort((a, b) => b.score.CompareTo(a.score));

            for (int idx = 0; idx < candidates.Count; idx++)
            {
                Vector2Int zone = candidates[idx].zone;
                Vector3 center = _director.Territory.GetZoneCenter(zone);
                float minMargin = GameConfig.GetSpec(type).FootprintRadius + 0.5f;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    Vector3 candidate = center + new Vector3(Random.Range(-11f, 11f), 0f, Random.Range(-11f, 11f));
                    if (_director.World != null && _director.World.Topology != null)
                    {
                        candidate = _director.World.Topology.ClampInsideZone(candidate, zone, minMargin);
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

        private bool TryClaimAdjacentNeutralZone()
        {
            if (!CanBuildMoreOf(BuildingType.DefenseTower)) return false;

            int ownedStoneLeft = CountTotalOwnedRemainingStone();
            _opponentCenterScratch.Clear();
            var opponentCenters = _opponentCenterScratch;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    Vector2Int coord = new Vector2Int(x, z);
                    if (!IsExploredByAI(coord)) continue;
                    if (_director.Territory.GetZoneOwner(coord) == OpponentFaction)
                    {
                        opponentCenters.Add(_director.Territory.GetZoneCenter(coord));
                    }
                }
            }

            int totalFoodHouses = _director.CountBuildings(ControlledFaction, BuildingType.HunterLodge)
                + _director.CountBuildings(ControlledFaction, BuildingType.Farm)
                + _director.CountBuildings(ControlledFaction, BuildingType.FishermanHut);
            int woodcutters = _director.CountBuildings(ControlledFaction, BuildingType.Woodcutter);
            Vector3 centerZonePos = _director.Territory.GetZoneCenter(new Vector2Int(2, 2));

            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool foundAny = false;

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (!IsExploredByAI(z)) continue;
                    if (_director.Territory.GetZoneOwner(z) != Faction.None) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction)) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    float score;
                    if (opponentCenters.Count > 0)
                    {
                        float minDist = float.MaxValue;
                        for (int b = 0; b < opponentCenters.Count; b++)
                        {
                            float d = Vector3.Distance(center, opponentCenters[b]);
                            if (d < minDist) minDist = d;
                        }
                        score = -minDist * 0.60f;
                    }
                    else
                    {
                        score = -Vector3.Distance(center, centerZonePos) * 0.35f;
                    }
                    int zoneStone = _director.GetRemainingStoneInZone(z);
                    if (zoneStone > 0) score += (ownedStoneLeft < 14 ? 42f : 24f) + zoneStone * 0.6f;
                    if (z.x == 2 && z.y == 2) score += 22f;

                    bool hasUnlimitedFood = _director.GetFertileFieldCountInZone(z) > 0
                        || (_director.GetFishShoalCountInZone(z) > 0 && !_director.HasBridgeInZone(z));
                    if (hasUnlimitedFood) score += totalFoodHouses < 2 ? 34f : 16f;
                    else if (_director.GetFishShoalCountInZone(z) > 0) score += totalFoodHouses < 2 ? 20f : 10f;
                    else if (totalFoodHouses < 2 && _director.GetDeerCountInZone(z) > 0) score += 12f;

                    if (woodcutters < 2 && _director.GetTotalTreeCountInZone(z) >= 6) score += 12f;

                    if (!foundAny || score > bestScore)
                    {
                        bestScore = score;
                        bestZone = z;
                        foundAny = true;
                    }
                }
            }

            if (!foundAny) return false;

            Vector3 bestCenter = _director.Territory.GetZoneCenter(bestZone);
            if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, ControlledFaction, bestCenter, _director.Buildings, _director.ActiveAssaults, out bool isAss, out _)
                && !isAss && _director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, bestCenter, out _))
            {
                return true;
            }
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate = bestCenter + new Vector3(Random.Range(-9f, 9f), 0f, Random.Range(-9f, 9f));
                if (_director.World != null && _director.World.Topology != null)
                {
                    float margin = GameConfig.GetSpec(BuildingType.DefenseTower).FootprintRadius + 0.5f;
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

            Vector2Int enemyHomeCoord = OpponentFaction == Faction.Red
                ? new Vector2Int(GameConfig.ZoneGridCount - 1, GameConfig.ZoneGridCount - 1)
                : Vector2Int.zero;
            Vector3 enemyHallPos = OpponentFaction == Faction.Red
                ? (_director.World != null ? _director.World.RedTownHallPos : GameConfig.RedTownHallPos)
                : (_director.World != null ? _director.World.BlueTownHallPos : GameConfig.BlueTownHallPos);

            int idleSoldiers = _director.CountAvailableSoldiers(ControlledFaction);
            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool found = false;

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (!IsExploredByAI(z)) continue;
                    if (_director.Territory.GetZoneOwner(z) != OpponentFaction) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, ControlledFaction)) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    float score = -Vector3.Distance(center, enemyHallPos) * 0.6f;

                    if (z == enemyHomeCoord)
                    {
                        if (idleSoldiers >= 6) score += 65f;
                        else score -= 20f;
                    }

                    for (int i = 0; i < _director.Buildings.Count; i++)
                    {
                        BuildingInstance b = _director.Buildings[i];
                        if (b == null || b.IsDestroyed || b.Owner != OpponentFaction || b.ZoneCoord != z) continue;
                        if (b.Type == BuildingType.Barracks || b.Type == BuildingType.StoneQuarry || b.Type == BuildingType.Farm || b.Type == BuildingType.FishermanHut)
                        {
                            score += 24f;
                        }
                    }

                    if (!found || score > bestScore)
                    {
                        bestScore = score;
                        bestZone = z;
                        found = true;
                    }
                }
            }

            if (!found) return false;

            Vector3 targetCenter = _director.Territory.GetZoneCenter(bestZone);
            if (_director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, targetCenter, out _)) return true;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 candidate = targetCenter + new Vector3(Random.Range(-6.5f, 6.5f), 0f, Random.Range(-6.5f, 6.5f));
                if (_director.TryPlaceBuilding(ControlledFaction, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
