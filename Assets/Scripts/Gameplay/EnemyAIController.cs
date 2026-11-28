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
        private float _thinkTimer = 14f;
        private float _matchElapsed;
        private float _expandCooldown = 25f;
        private float _assaultCooldown = 95f;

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
            _thinkTimer = 6.5f;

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
            if (hunters < 2 && TryBuildInOwnedZone(BuildingType.HunterLodge)) return;

            // Calmly claim adjacent unowned neutral zones (up to 3 total Red zones before considering war)
            if (_expandCooldown <= 0f && _director.Territory.RedZoneCount < 4 && econ.CanAfford(2, 3))
            {
                if (TryClaimAdjacentNeutralZone())
                {
                    _expandCooldown = 55f;
                    return;
                }
            }

            // Deliberate, non-spammy assault on an adjacent Blue zone once Red has a real army
            int idleSoldiers = _director.GetAvailableSoldiers(Faction.Red).Count;
            if (_matchElapsed >= 160f && _assaultCooldown <= 0f && idleSoldiers >= 4 && econ.CanAfford(2, 3))
            {
                if (TryLaunchAdjacentAssaultOnBlue())
                {
                    _assaultCooldown = 95f;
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
                    Vector3 center = _director.Territory.GetZoneCenter(z);

                    for (int attempt = 0; attempt < 14; attempt++)
                    {
                        Vector3 candidate = center + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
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
            for (int gx = GameConfig.ZoneGridCount - 1; gx >= 0; gx--)
            {
                for (int gz = GameConfig.ZoneGridCount - 1; gz >= 0; gz--)
                {
                    Vector2Int z = new Vector2Int(gx, gz);
                    if (_director.Territory.GetZoneOwner(z) != Faction.None) continue;
                    if (!_director.Territory.IsZoneAdjacentToFaction(z, Faction.Red)) continue;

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
