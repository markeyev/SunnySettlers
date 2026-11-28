using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Competitive, strategic AI Rival for the Red Kingdom on the 25-zone map:
    /// develops Heartland & expansion economy, clears depleted quarries, contests central rocky
    /// territory across the river bridges, and launches 5-soldier raids when ready.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        private SettlementDirector _director;
        private float _thinkTimer = 5.0f;
        private float _matchElapsed;
        private float _expandCooldown = 18f;
        private float _assaultCooldown = 60f;

        public void Initialize(SettlementDirector director)
        {
            _director = director;
        }

        private void Update()
        {
            if (_director == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

            float dt = Time.deltaTime;
            _matchElapsed += dt;
            _expandCooldown = Mathf.Max(0f, _expandCooldown - dt);
            _assaultCooldown = Mathf.Max(0f, _assaultCooldown - dt);

            _thinkTimer -= dt;
            if (_thinkTimer > 0f) return;
            _thinkTimer = 4.5f;

            FactionEconomy econ = _director.RedEconomy;
            if (econ == null) return;

            CleanupDepletedQuarries();

            // Avoid over-queuing blueprints if builders or carriers are still busy
            if (_director.FindSiteNeedingBuilder(Faction.Red) != null || _director.FindSiteNeedingDelivery(Faction.Red, out _) != null)
            {
                return;
            }

            int woodcutters = _director.CountBuildings(Faction.Red, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(Faction.Red, BuildingType.StoneQuarry);
            int totalFoodHouses = _director.CountBuildings(Faction.Red, BuildingType.HunterLodge)
                + _director.CountBuildings(Faction.Red, BuildingType.Farm)
                + _director.CountBuildings(Faction.Red, BuildingType.FishermanHut);
            int barracks = _director.CountBuildings(Faction.Red, BuildingType.Barracks);
            int deerZones = CountOwnedDeerZones();

            if (woodcutters < 1 && TryBuildInOwnedZone(BuildingType.Woodcutter)) return;
            if (quarries < 1 && TryBuildInOwnedZone(BuildingType.StoneQuarry)) return;
            if (totalFoodHouses < 1 && TryBuildFoodHouseInOwnedZones()) return;
            if (barracks < 1 && TryBuildInOwnedZone(BuildingType.Barracks)) return;

            int idleSoldiers = _director.GetAvailableSoldiers(Faction.Red).Count;
            bool adjacentToBlue = IsAdjacentToBlue();

            // 1. Launch 5-soldier invasion on an adjacent Blue zone as soon as frontier & army are ready
            if (_matchElapsed >= 100f && _assaultCooldown <= 0f && idleSoldiers >= 5 && econ.CanAfford(2, 3))
            {
                if (TryLaunchAdjacentAssaultOnBlue())
                {
                    _assaultCooldown = 65f;
                    return;
                }
            }

            // 2. Push actively toward center/Blue frontier until adjacent to a Blue zone
            if (!adjacentToBlue && _expandCooldown <= 0f && _director.Territory.RedZoneCount < 10 && econ.CanAfford(2, 3))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = 12f;
                    return;
                }
            }

            // 3. Scale secondary economy cleanly (Red stays at 1 Barracks for fair reinforcement pacing)
            if (woodcutters < 2 && TryBuildInOwnedZone(BuildingType.Woodcutter)) return;
            if (totalFoodHouses < 2 && (CountOwnedFoodZones() >= 2 || deerZones >= 2) && TryBuildFoodHouseInOwnedZones()) return;
            if (quarries < 2 && _director.GetRemainingStoneInZone(new Vector2Int(4, 4)) < 8 && TryBuildInOwnedZone(BuildingType.StoneQuarry)) return;

            // 4. Continue claiming additional neutral highlands once already bordering Blue
            if (adjacentToBlue && _expandCooldown <= 0f && _director.Territory.RedZoneCount < 10 && econ.CanAfford(2, 3))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = 32f;
                }
            }
        }

        private void CleanupDepletedQuarries()
        {
            for (int i = _director.Buildings.Count - 1; i >= 0; i--)
            {
                BuildingInstance b = _director.Buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != Faction.Red) continue;
                if (b.Type == BuildingType.StoneQuarry && b.State == BuildingState.Complete && _director.GetRemainingStoneInZone(b.ZoneCoord) <= 0)
                {
                    _director.TryDemolishBuilding(Faction.Red, b, out _);
                }
            }
        }

        private int CountOwnedDeerZones()
        {
            int c = 0;
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) == Faction.Red && _director.GetDeerCountInZone(z) > 0) c++;
                }
            }
            return c;
        }

        private int CountOwnedFoodZones()
        {
            int c = 0;
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) == Faction.Red &&
                        (_director.GetDeerCountInZone(z) > 0 || _director.GetFertileFieldCountInZone(z) > 0 || _director.GetFishShoalCountInZone(z) > 0))
                    {
                        c++;
                    }
                }
            }
            return c;
        }

        private bool TryBuildFoodHouseInOwnedZones()
        {
            if (TryBuildInOwnedZone(BuildingType.Farm)) return true;
            if (TryBuildInOwnedZone(BuildingType.FishermanHut)) return true;
            return TryBuildInOwnedZone(BuildingType.HunterLodge);
        }

        private bool IsAdjacentToBlue()
        {
            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) == Faction.Blue && _director.Territory.IsZoneAdjacentToFaction(z, Faction.Red))
                        return true;
                }
            }
            return false;
        }

        private bool TryBuildInOwnedZone(BuildingType type)
        {
            for (int gx = GameConfig.ZoneGridCount - 1; gx >= 0; gx--)
            {
                for (int gz = GameConfig.ZoneGridCount - 1; gz >= 0; gz--)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != Faction.Red) continue;
                    if (type == BuildingType.StoneQuarry && _director.GetRemainingStoneInZone(z) <= 0) continue;
                    if (type == BuildingType.Woodcutter && _director.GetTreeCountInZone(z) <= 0) continue;
                    if (type == BuildingType.HunterLodge && _director.GetDeerCountInZone(z) <= 0) continue;
                    if (type == BuildingType.Farm && _director.GetFertileFieldCountInZone(z) <= 0) continue;
                    if (type == BuildingType.FishermanHut && _director.GetFishShoalCountInZone(z) <= 0) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        Vector3 candidate = center + new Vector3(Random.Range(-9f, 9f), 0f, Random.Range(-9f, 9f));
                        if (_director.TryPlaceBuilding(Faction.Red, type, candidate, out _))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private bool TryClaimAdjacentNeutralZone()
        {
            int ownedStoneLeft = 0;
            var blueCenters = new List<Vector3>();
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    Vector2Int coord = new Vector2Int(x, z);
                    Faction owner = _director.Territory.GetZoneOwner(coord);
                    if (owner == Faction.Red) ownedStoneLeft += _director.GetRemainingStoneInZone(coord);
                    else if (owner == Faction.Blue) blueCenters.Add(_director.Territory.GetZoneCenter(coord));
                }
            }

            int totalFoodHouses = _director.CountBuildings(Faction.Red, BuildingType.HunterLodge)
                + _director.CountBuildings(Faction.Red, BuildingType.Farm)
                + _director.CountBuildings(Faction.Red, BuildingType.FishermanHut);
            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool foundAny = false;

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != Faction.None) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, Faction.Red)) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    float minBlueDist = float.MaxValue;
                    for (int b = 0; b < blueCenters.Count; b++)
                    {
                        float d = Vector3.Distance(center, blueCenters[b]);
                        if (d < minBlueDist) minBlueDist = d;
                    }

                    float score = -minBlueDist;
                    if (_director.GetRemainingStoneInZone(z) > 0) score += ownedStoneLeft < 20 ? 28f : 16f;
                    if (z.x == 2 && z.y == 2) score += 14f;
                    if (totalFoodHouses < 2 && (_director.GetFertileFieldCountInZone(z) > 0 || _director.GetFishShoalCountInZone(z) > 0)) score += 14f;
                    if (totalFoodHouses < 2 && _director.GetDeerCountInZone(z) > 0) score += 10f;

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
            if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, bestCenter, _director.Buildings, _director.ActiveAssaults, out bool isAss, out _)
                && !isAss && _director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, bestCenter, out _))
            {
                return true;
            }
            for (int attempt = 0; attempt < 10; attempt++)
            {
                Vector3 candidate = bestCenter + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, candidate, _director.Buildings, _director.ActiveAssaults, out bool isAssault, out _)
                    && !isAssault && _director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryLaunchAdjacentAssaultOnBlue()
        {
            Vector2Int bestZone = default;
            float bestScore = float.MinValue;
            bool found = false;

            for (int gx = 0; gx < GameConfig.ZoneGridCount; gx++)
            {
                for (int gz = 0; gz < GameConfig.ZoneGridCount; gz++)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != Faction.Blue) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, Faction.Red)) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    float score = -Vector3.Distance(center, GameConfig.BlueTownHallPos);
                    for (int i = 0; i < _director.Buildings.Count; i++)
                    {
                        BuildingInstance b = _director.Buildings[i];
                        if (b != null && !b.IsDestroyed && b.Owner == Faction.Blue && b.ZoneCoord == z)
                        {
                            if (b.Type == BuildingType.Barracks || b.Type == BuildingType.StoneQuarry) score += 18f;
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
            if (_director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, targetCenter, out _)) return true;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                Vector3 candidate = targetCenter + new Vector3(Random.Range(-6.5f, 6.5f), 0f, Random.Range(-6.5f, 6.5f));
                if (_director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
