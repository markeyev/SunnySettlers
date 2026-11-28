using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Gameplay
{
    /// <summary>
    /// Active AI Rival for the Red Kingdom: builds resource economy, trains defenders,
    /// expands frontier towers, and launches counter-assaults onto Blue land.
    /// </summary>
    public class EnemyAIController : MonoBehaviour
    {
        private SettlementDirector _director;
        private float _thinkTimer = 2.5f;
        private float _matchElapsed;
        private float _assaultCooldown = 55f;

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
            _assaultCooldown = Mathf.Max(0f, _assaultCooldown - dt);
            _thinkTimer -= dt;
            if (_thinkTimer > 0f) return;
            _thinkTimer = 3.5f;

            FactionEconomy econ = _director.RedEconomy;
            if (econ == null) return;

            // Avoid over-queuing blueprints if builders are already busy
            if (_director.FindSiteNeedingBuilder(Faction.Red) != null || _director.FindSiteNeedingDelivery(Faction.Red, out _) != null)
            {
                return;
            }

            int woodcutters = _director.CountBuildings(Faction.Red, BuildingType.Woodcutter);
            int quarries = _director.CountBuildings(Faction.Red, BuildingType.StoneQuarry);
            int hunters = _director.CountBuildings(Faction.Red, BuildingType.HunterLodge);
            int barracks = _director.CountBuildings(Faction.Red, BuildingType.Barracks);
            int towers = _director.CountBuildings(Faction.Red, BuildingType.DefenseTower);

            if (woodcutters < 1 && TryBuildInRedLand(BuildingType.Woodcutter)) return;
            if (quarries < 1 && TryBuildInRedLand(BuildingType.StoneQuarry)) return;
            if (hunters < 1 && TryBuildInRedLand(BuildingType.HunterLodge)) return;
            if (barracks < 1 && TryBuildInRedLand(BuildingType.Barracks)) return;
            if (woodcutters < 2 && TryBuildInRedLand(BuildingType.Woodcutter)) return;
            if (towers < 2 && TryBuildTowardsCenter(BuildingType.DefenseTower)) return;

            // Launch Red counter-assault Defense Tower onto Blue land once army is ready!
            int idleSoldiers = _director.GetAvailableSoldiers(Faction.Red).Count;
            if (_matchElapsed > 70f && _assaultCooldown <= 0f && idleSoldiers >= 4 && econ.CanAfford(2, 3))
            {
                if (TryLaunchAssaultOnBlue())
                {
                    _assaultCooldown = 48f;
                }
            }
        }

        private bool TryBuildInRedLand(BuildingType type)
        {
            BuildingInstance hall = _director.GetTownHall(Faction.Red);
            if (hall == null) return false;

            for (int attempt = 0; attempt < 18; attempt++)
            {
                float angle = Random.Range(0f, 360f);
                float dist = Random.Range(6.5f, 14.5f);
                Vector3 candidate = hall.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * dist;
                if (_director.TryPlaceBuilding(Faction.Red, type, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryBuildTowardsCenter(BuildingType type)
        {
            BuildingInstance hall = _director.GetTownHall(Faction.Red);
            if (hall == null) return false;

            Vector3 dirToCenter = (Vector3.zero - hall.transform.position).normalized;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                Vector3 candidate = hall.transform.position + dirToCenter * Random.Range(10f, 20f)
                    + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f));
                if (_director.TryPlaceBuilding(Faction.Red, type, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }

        private bool TryLaunchAssaultOnBlue()
        {
            BuildingInstance blueHall = _director.GetTownHall(Faction.Blue);
            if (blueHall == null) return false;

            Vector3 fromRed = (GameConfig.RedTownHallPos - blueHall.transform.position).normalized;
            for (int attempt = 0; attempt < 18; attempt++)
            {
                Vector3 candidate = blueHall.transform.position + fromRed * Random.Range(8.5f, 14.5f)
                    + new Vector3(Random.Range(-6f, 6f), 0f, Random.Range(-6f, 6f));
                if (_director.TryPlaceBuilding(Faction.Red, BuildingType.DefenseTower, candidate, out _))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
