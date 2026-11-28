using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Calm, strategic AI Rival for the Red Kingdom on the 9-zone map:
    /// develops its Heartland economy first, expands gradually into adjacent neutral zones,
    /// and only invades adjacent Blue zones once a strong army is ready.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        private SettlementDirector _director;
        private float _thinkTimer = 20f;
        private float _matchElapsed;
        private float _expandCooldown = 40f;
        private float _assaultCooldown = 120f;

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
            _thinkTimer = 10.5f;

            FactionEconomy econ = _director.RedEconomy;
            if (econ == null) return;

            // Avoid over-queuing blueprints if builders or carriers are still busy
            if (_director.FindSiteNeedingBuilder(Faction.Red) != null || _director.FindSiteNeedingDelivery(Faction.Red, out _) != null)
            {
                return;
            }

            int woodcutters = _director.CountBuildings(Faction.Red, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(Faction.Red, BuildingType.StoneQuarry);
            int hunters = _director.CountBuildings(Faction.Red, BuildingType.HunterLodge);
            int barracks = _director.CountBuildings(Faction.Red, BuildingType.Barracks);

            if (woodcutters < 1 && TryBuildInOwnedZone(BuildingType.Woodcutter)) return;
            if (quarries < 1 && TryBuildInOwnedZone(BuildingType.StoneQuarry)) return;
            if (hunters < 1 && TryBuildInOwnedZone(BuildingType.HunterLodge)) return;
            if (barracks < 1 && TryBuildInOwnedZone(BuildingType.Barracks)) return;
            if (woodcutters < 2 && TryBuildInOwnedZone(BuildingType.Woodcutter)) return;
            if (quarries < 2 && _director.GetRemainingStoneInZone(new Vector2Int(4, 4)) == 0 && TryBuildInOwnedZone(BuildingType.StoneQuarry)) return;

            // Calmly claim adjacent unowned neutral zones (Heartland + up to 4 neutral zones on the 25-zone map)
            if (_expandCooldown <= 0f && _director.Territory.RedZoneCount < 5 && econ.CanAfford(2, 3))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = 55f;
                    return;
                }
            }

            // Deliberate, non-spammy assault on an adjacent Blue zone once Red has a garrisoned army
            int idleSoldiers = _director.GetAvailableSoldiers(Faction.Red).Count;
            if (_matchElapsed >= 210f && _assaultCooldown <= 0f && idleSoldiers >= 4 && econ.CanAfford(2, 3))
            {
                if (TryLaunchAdjacentAssaultOnBlue())
                {
                    _assaultCooldown = 125f;
                }
            }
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
                    Vector3 center = _director.Territory.GetZoneCenter(z);

                    for (int attempt = 0; attempt < 14; attempt++)
                    {
                        Vector3 candidate = center + new Vector3(Random.Range(-8.5f, 8.5f), 0f, Random.Range(-8.5f, 8.5f));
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
            // Prefer neutral rocky highland zones with finite stone when Red's owned stone reserve is low
            int ownedStoneLeft = 0;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                    if (_director.Territory.GetZoneOwner(new Vector2Int(x, z)) == Faction.Red)
                        ownedStoneLeft += _director.GetRemainingStoneInZone(new Vector2Int(x, z));
            bool prioritizeStone = ownedStoneLeft < 10;

            for (int pass = 0; pass < 2; pass++)
            {
                for (int gx = GameConfig.ZoneGridCount - 1; gx >= 0; gx--)
                {
                    for (int gz = GameConfig.ZoneGridCount - 1; gz >= 0; gz--)
                    {
                        Vector2Int z = new Vector2Int(gx, gz);
                        if (_director.Territory.GetZoneOwner(z) != Faction.None) continue;
                        if (!_director.Territory.IsZoneAdjacentToFaction(z, Faction.Red)) continue;
                        if (pass == 0 && prioritizeStone && _director.GetRemainingStoneInZone(z) <= 0) continue;

                        Vector3 center = _director.Territory.GetZoneCenter(z);
                        for (int attempt = 0; attempt < 10; attempt++)
                        {
                            Vector3 candidate = center + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
                            if (_director.Territory.IsValidBuildSpot(BuildingType.DefenseTower, Faction.Red, candidate, _director.Buildings, _director.ActiveAssaults, out bool isAssault, out _)
                                && !isAssault)
                            {
                                if (_director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, candidate, out _))
                                {
                                    return true;
                                }
                            }
                        }
                    }
                }
            }
            return false;
        }

        private bool TryLaunchAdjacentAssaultOnBlue()
        {
            for (int gx = GameConfig.ZoneGridCount - 1; gx >= 0; gx--)
            {
                for (int gz = GameConfig.ZoneGridCount - 1; gz >= 0; gz--)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != Faction.Blue) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, Faction.Red)) continue;

                    Vector3 center = _director.Territory.GetZoneCenter(z);
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        Vector3 candidate = center + new Vector3(Random.Range(-5f, 5f), 0f, Random.Range(-5f, 5f));
                        if (_director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, candidate, out _))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }
    }
}
