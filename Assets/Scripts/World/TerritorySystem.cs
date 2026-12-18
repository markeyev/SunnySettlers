using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Owns the discrete 3x3 (9-zone) territory grid.
    /// Whoever controls the completed Defense Tower (or Town Hall) in a zone owns the zone.
    /// Enforces max 1 tower per zone, orthogonal adjacency expansion, and crisp 9-zone borders.
    /// </summary>
    public class TerritorySystem : MonoBehaviour
    {
        private readonly Faction[,] _zoneOwners = new Faction[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly BuildingInstance[,] _zoneControllers = new BuildingInstance[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly bool[,] _zoneContested = new bool[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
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
            _world != null && _world.Topology != null ? _world.Topology.AllZoneCoords : FallbackCoords5x5;

        private Transform _borderVisualRoot;
        private DioramaWorldBuilder _world;
        private FogOfWarSystem _fog;
        private ZoneFenceSystem _fences;
        private MatchConfig _matchConfig;
        private readonly List<Mesh> _ownedBorderMeshes = new List<Mesh>();
        private readonly int[] _ownedCounts = new int[FactionUtility.MaxPlayableFactions];

        public int BlueZoneCount => _ownedCounts[0];
        public int RedZoneCount => _ownedCounts[1];
        public int GoldZoneCount => _ownedCounts[2];
        public int PurpleZoneCount => _ownedCounts[3];
        public int TotalZoneCount => _world != null && _world.Topology != null ? _world.Topology.TotalZones : GameConfig.TotalZones;
        public Faction ViewerFaction { get; private set; } = Faction.Blue;
        public float BluePercent => (BlueZoneCount / (float)TotalZoneCount) * 100f;
        public float RedPercent => (RedZoneCount / (float)TotalZoneCount) * 100f;

        public float GetOwnedPercent(Faction faction) => (GetOwnedZoneCount(faction) / (float)TotalZoneCount) * 100f;

        public void SetMatchConfig(MatchConfig matchConfig)
        {
            _matchConfig = matchConfig;
        }

        public bool AreAllies(Faction a, Faction b)
        {
            if (a == Faction.None || b == Faction.None) return false;
            if (_matchConfig != null) return _matchConfig.AreAllies(a, b);
            return a == b;
        }

        public bool AreEnemies(Faction a, Faction b)
        {
            if (a == Faction.None || b == Faction.None || a == b) return false;
            if (_matchConfig != null) return _matchConfig.AreEnemies(a, b);
            return a != b;
        }

        public int GetTeamOwnedZoneCount(int teamId, MatchConfig config = null)
        {
            MatchConfig cfg = config ?? _matchConfig;
            if (cfg == null) return 0;
            int total = 0;
            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction f = FactionUtility.FromIndex(i);
                if (cfg.IsFactionActive(f) && cfg.GetTeamId(f) == teamId)
                {
                    total += _ownedCounts[i];
                }
            }
            return total;
        }

        public void SetViewerFaction(Faction viewerFaction)
        {
            ViewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            if (_borderVisualRoot != null)
            {
                RebuildBorderMarkers();
            }
        }

        public void SetFogOfWar(FogOfWarSystem fog)
        {
            _fog = fog;
        }

        public void SetFenceSystem(ZoneFenceSystem fences)
        {
            _fences = fences;
        }

        public bool IsValidCoordPublic(Vector2Int zone)
        {
            if (_world != null && _world.Topology != null) return _world.Topology.IsValidCoord(zone);
            return zone.x >= 0 && zone.y >= 0 && zone.x < GameConfig.ZoneGridCount && zone.y < GameConfig.ZoneGridCount;
        }

        public int GetOwnedZoneCount(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            return idx >= 0 ? _ownedCounts[idx] : 0;
        }

        private void OnDestroy()
        {
            ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedBorderMeshes);
        }

        public void Initialize(DioramaWorldBuilder world = null)
        {
            if (_borderVisualRoot != null)
            {
                ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedBorderMeshes);
                if (Application.isPlaying) Destroy(_borderVisualRoot.gameObject);
                else DestroyImmediate(_borderVisualRoot.gameObject);
                _borderVisualRoot = null;
            }
            _world = world;
            _borderVisualRoot = new GameObject("TerritoryBorders").transform;
            _borderVisualRoot.SetParent(transform, false);
        }

        public int CountRemainingStoneInZone(Vector2Int zone)
        {
            if (_world == null) return 0;
            int total = 0;
            var nodes = _world.ResourceNodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node == null || node.Type != ResourceType.Stone || !node.IsAvailable) continue;
                if (WorldToZone(node.transform.position) == zone)
                {
                    total += node.RemainingAmount;
                }
            }
            return total;
        }

        public int CountAvailableTreesInZone(Vector2Int zone)
        {
            if (_world == null) return 0;
            int total = 0;
            var nodes = _world.ResourceNodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node == null || node.Type != ResourceType.Wood) continue;
                if (WorldToZone(node.transform.position) == zone)
                {
                    total++;
                }
            }
            return total;
        }

        public int CountStandingTreesInZone(Vector2Int zone)
        {
            if (_world == null) return 0;
            int total = 0;
            var nodes = _world.ResourceNodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                if (node == null || node.Type != ResourceType.Wood || !node.IsAvailable) continue;
                if (WorldToZone(node.transform.position) == zone)
                {
                    total++;
                }
            }
            return total;
        }

        public int CountTotalTreesInZone(Vector2Int zone)
        {
            return _world != null ? _world.CountTotalTreesInZone(zone) : 0;
        }

        public int CountWildlifeInZone(Vector2Int zone)
        {
            if (_world == null) return 0;
            int total = 0;
            var deerList = _world.Wildlife;
            for (int i = 0; i < deerList.Count; i++)
            {
                WildlifeAgent deer = deerList[i];
                if (deer != null && deer.HomeZone == zone) total++;
            }
            return total;
        }

        public int CountAliveWildlifeInZone(Vector2Int zone)
        {
            if (_world == null) return 0;
            int total = 0;
            var deerList = _world.Wildlife;
            for (int i = 0; i < deerList.Count; i++)
            {
                WildlifeAgent deer = deerList[i];
                if (deer != null && deer.HomeZone == zone && (deer.IsAlive || deer.HasMeatPickup)) total++;
            }
            return total;
        }

        public int CountFishShoalsInZone(Vector2Int zone) => _world != null ? _world.CountFishShoalsInZone(zone) : 0;
        public int CountFertileFieldsInZone(Vector2Int zone) => _world != null ? _world.CountFertileFieldsInZone(zone) : 0;
        public bool HasBridgeInZone(Vector2Int zone) => _world != null && _world.HasBridgeInZone(zone);

        public Vector2Int WorldToZone(Vector3 worldPos)
        {
            if (_world != null && _world.Topology != null)
                return _world.Topology.WorldToZone(worldPos);

            int gx = Mathf.FloorToInt((worldPos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize);
            int gz = Mathf.FloorToInt((worldPos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize);
            gx = Mathf.Clamp(gx, 0, GameConfig.ZoneGridCount - 1);
            gz = Mathf.Clamp(gz, 0, GameConfig.ZoneGridCount - 1);
            return new Vector2Int(gx, gz);
        }

        public bool IsInsidePlayableZones(Vector3 worldPos)
        {
            if (_world != null)
                return _world.IsInsidePlayableIsland(worldPos);

            return Mathf.Abs(worldPos.x) <= GameConfig.PlayableHalfExtent
                && Mathf.Abs(worldPos.z) <= GameConfig.PlayableHalfExtent;
        }

        public Vector3 GetZoneCenter(Vector2Int zone)
        {
            if (_world != null && _world.Topology != null)
            {
                Vector2 c = _world.Topology.GetZoneCentroidXZ(zone);
                return new Vector3(c.x, _world.SampleHeight(c.x, c.y), c.y);
            }

            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        /// <summary>
        /// Computes a horizontal yaw rotation so a building's local front door (-Z) faces toward zoneCenter.
        /// Keeps starter buildings positioned near the exact zone centroid unrotated.
        /// </summary>
        public static Quaternion ComputeFacingZoneCenterRotation(Vector3 worldPos, Vector3 zoneCenter)
        {
            Vector3 toCenter = new Vector3(zoneCenter.x - worldPos.x, 0f, zoneCenter.z - worldPos.z);
            if (toCenter.sqrMagnitude < 0.04f)
            {
                return Quaternion.identity;
            }
            return Quaternion.LookRotation(-toCenter.normalized, Vector3.up);
        }

        public Quaternion GetBuildingRotationFacingZoneCenter(Vector3 worldPos, Vector2Int zone)
        {
            return ComputeFacingZoneCenterRotation(worldPos, GetZoneCenter(zone));
        }

        public Faction GetZoneOwner(Vector2Int zone)
        {
            if (!IsValidCoordPublic(zone))
            {
                return Faction.None;
            }
            return _zoneOwners[zone.x, zone.y];
        }

        public Faction GetOwnerAt(Vector3 worldPos)
        {
            if (!IsInsidePlayableZones(worldPos)) return Faction.None;
            return GetZoneOwner(WorldToZone(worldPos));
        }

        public BuildingInstance GetZoneController(Vector2Int zone)
        {
            if (!IsValidCoordPublic(zone))
            {
                return null;
            }
            return _zoneControllers[zone.x, zone.y];
        }

        public bool IsZoneAdjacentToFaction(Vector2Int zone, Faction faction)
        {
            if (_world != null && _world.Topology != null)
            {
                IReadOnlyList<Vector2Int> neighbors = _world.Topology.GetNeighbors(zone);
                for (int i = 0; i < neighbors.Count; i++)
                {
                    Vector2Int nb = neighbors[i];
                    if (!IsValidCoordPublic(nb)) continue;
                    if (_zoneOwners[nb.x, nb.y] == faction) return true;
                }
                return false;
            }

            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };
            for (int i = 0; i < 4; i++)
            {
                int nx = zone.x + dx[i];
                int nz = zone.y + dz[i];
                if (nx < 0 || nz < 0 || nx >= GameConfig.ZoneGridCount || nz >= GameConfig.ZoneGridCount) continue;
                if (_zoneOwners[nx, nz] == faction) return true;
            }
            return false;
        }

        public void Recalculate(IReadOnlyList<BuildingInstance> buildings, IReadOnlyList<AssaultOperation> assaults = null)
        {
            for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                {
                    _zoneOwners[x, z] = Faction.None;
                    _zoneControllers[x, z] = null;
                    _zoneContested[x, z] = false;
                }
            }

            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.IsDestroyed || b.State != BuildingState.Complete) continue;
                    if (b.Type != BuildingType.TownHall && b.Type != BuildingType.DefenseTower) continue;

                    Vector2Int zc = WorldToZone(b.transform.position);
                    // Completed TownHall or first completed DefenseTower controls its zone
                    if (_zoneControllers[zc.x, zc.y] == null
                        || (b.Type == BuildingType.DefenseTower && _zoneControllers[zc.x, zc.y].Type != BuildingType.TownHall && _zoneControllers[zc.x, zc.y].Type != BuildingType.DefenseTower))
                    {
                        _zoneOwners[zc.x, zc.y] = b.Owner;
                        _zoneControllers[zc.x, zc.y] = b;
                    }
                }
            }

            if (assaults != null)
            {
                for (int i = 0; i < assaults.Count; i++)
                {
                    AssaultOperation op = assaults[i];
                    if (op == null || op.State == AssaultState.Completed || op.State == AssaultState.FailedCanceled) continue;
                    Vector2Int zc = op.TargetZone;
                    if (IsValidCoordPublic(zc))
                    {
                        _zoneContested[zc.x, zc.y] = true;
                    }
                }
            }

            for (int f = 0; f < _ownedCounts.Length; f++) _ownedCounts[f] = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int c = coords[i];
                int idx = FactionUtility.ToIndex(_zoneOwners[c.x, c.y]);
                if (idx >= 0) _ownedCounts[idx]++;
            }

            RebuildBorderMarkers();
        }

        public bool IsValidBuildSpot(
            BuildingType type,
            Faction builderFaction,
            Vector3 worldPos,
            IReadOnlyList<BuildingInstance> buildings,
            IReadOnlyList<AssaultOperation> assaults,
            out bool isEnemyLandAssault,
            out string reason)
        {
            isEnemyLandAssault = false;
            reason = "";

            BuildingSpec spec = GameConfig.GetSpec(type);
            if (_world != null && _world.Topology != null)
            {
                if (!_world.IsInsidePlayableIsland(worldPos, spec.FootprintRadius + 1.2f))
                {
                    reason = "Too close to island coast!";
                    return false;
                }
            }
            else
            {
                float outerBound = GameConfig.PlayableHalfExtent - spec.FootprintRadius - 0.5f;
                if (Mathf.Abs(worldPos.x) > outerBound || Mathf.Abs(worldPos.z) > outerBound)
                {
                    reason = "Too close to island coast!";
                    return false;
                }
            }

            Vector2Int zone = WorldToZone(worldPos);
            if (_world != null && _world.Topology != null)
            {
                if (_world.Topology.GetDistanceToZoneBorder(zone, worldPos) < spec.FootprintRadius + 0.35f)
                {
                    reason = "Keep inside your territory borders!";
                    return false;
                }
            }
            else
            {
                Vector3 zCenter = GetZoneCenter(zone);
                float halfZone = GameConfig.ZoneSize * 0.5f - spec.FootprintRadius - 0.6f;
                if (Mathf.Abs(worldPos.x - zCenter.x) > halfZone || Mathf.Abs(worldPos.z - zCenter.z) > halfZone)
                {
                    reason = "Keep inside your territory borders!";
                    return false;
                }
            }

            if (_world != null && _world.SampleSlopeDegrees(worldPos.x, worldPos.z) > 28f)
            {
                reason = "Slope is too steep here!";
                return false;
            }

            // Fog of War Gate: cannot build or invade inside unexplored zones
            if (_fog != null && !_fog.IsZoneExplored(builderFaction, zone))
            {
                reason = "This zone is unexplored! Send a Pathfinder to scout it first.";
                return false;
            }

            // Global Building Cap Gate: Pathfinder's Lodge = 1 max; all other types <= occupied zones count
            int ownedZones = Mathf.Max(1, GetOwnedZoneCount(builderFaction));
            int maxAllowed = GameConfig.GetMaxBuildingsAllowed(type, ownedZones);
            int existingCount = 0;
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.IsDestroyed || b.Owner != builderFaction) continue;
                    if (b.Type == type) existingCount++;
                }
            }
            if (existingCount >= maxAllowed)
            {
                reason = type == BuildingType.PathfinderLodge
                    ? "Limit reached: Only 1 Pathfinder's Lodge allowed!"
                    : $"Limit reached: {spec.DisplayName} ({existingCount}/{maxAllowed}). Claim more zones!";
                return false;
            }

            if (_world != null && _world.IsBlockedByLandmark(worldPos, spec.FootprintRadius, out string landmarkReason))
            {
                reason = landmarkReason;
                return false;
            }

            // Footprint clearance against existing buildings
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    float minDist = spec.FootprintRadius + GameConfig.GetSpec(b.Type).FootprintRadius + 1.2f;
                    Vector3 delta = worldPos - b.transform.position;
                    delta.y = 0f;
                    if (delta.magnitude < minDist)
                    {
                        reason = "Too close to another building!";
                        return false;
                    }
                }
            }

            Faction zoneOwner = GetZoneOwner(zone);

            if (type != BuildingType.DefenseTower)
            {
                if (zoneOwner == builderFaction)
                {
                    if (_world != null)
                    {
                        if (type == BuildingType.StoneQuarry && CountRemainingStoneInZone(zone) <= 0)
                        {
                            reason = "No Stone left in this zone! Build in a rocky zone with stone.";
                            return false;
                        }
                        if (type == BuildingType.Woodcutter && CountStandingTreesInZone(zone) <= 0)
                        {
                            reason = "No Trees left in this zone! Build in a forested zone.";
                            return false;
                        }
                        if (type == BuildingType.HunterLodge && CountAliveWildlifeInZone(zone) <= 0)
                        {
                            reason = "No Deer in this zone! Build in a zone with wildlife.";
                            return false;
                        }
                        if (type == BuildingType.Farm && CountFertileFieldsInZone(zone) <= 0)
                        {
                            reason = "No Fertile Field in this zone! Build in a zone with golden crop fields.";
                            return false;
                        }
                        if (type == BuildingType.FishermanHut && CountFishShoalsInZone(zone) <= 0)
                        {
                            reason = "No Fish Shoal in this zone! Build in a river zone with fish.";
                            return false;
                        }
                    }

                    if ((type == BuildingType.Farm || type == BuildingType.FishermanHut || type == BuildingType.MilitiaGarrison) && buildings != null)
                    {
                        for (int i = 0; i < buildings.Count; i++)
                        {
                            BuildingInstance b = buildings[i];
                            if (b == null || b.IsDestroyed) continue;
                            if (b.Type == type && WorldToZone(b.transform.position) == zone)
                            {
                                reason = type == BuildingType.Farm
                                    ? "Only 1 Farm allowed per zone!"
                                    : (type == BuildingType.FishermanHut
                                        ? "Only 1 Fisherman's Hut allowed per zone!"
                                        : "Only 1 Militia Bellhouse allowed per zone!");
                                return false;
                            }
                        }
                    }

                    if (type == BuildingType.MilitiaGarrison)
                    {
                        if (_fences != null && _fences.GetCooldownRemaining(zone) > 0.05f)
                        {
                            reason = $"Militia Bellhouse cooldown: {Mathf.CeilToInt(_fences.GetCooldownRemaining(zone))}s remaining after attack!";
                            return false;
                        }
                        if (assaults != null)
                        {
                            for (int i = 0; i < assaults.Count; i++)
                            {
                                AssaultOperation op = assaults[i];
                                if (op != null && op.TargetZone == zone &&
                                    op.State != AssaultState.Completed && op.State != AssaultState.FailedCanceled)
                                {
                                    reason = "Cannot build a Militia Bellhouse during an active siege!";
                                    return false;
                                }
                            }
                        }
                    }
                    return true;
                }
                reason = AreEnemies(builderFaction, zoneOwner)
                    ? $"This zone belongs to {FactionUtility.GetDisplayName(zoneOwner)}! Conquer it first."
                    : (zoneOwner != Faction.None
                        ? $"This zone belongs to your Ally ({FactionUtility.GetDisplayName(zoneOwner)})!"
                        : "This zone is unowned! Claim it with a Watchtower first.");
                return false;
            }

            // Watchtower strict 1-per-zone & adjacent expansion rules:
            if (zoneOwner == builderFaction)
            {
                reason = "You already control this zone (1 Watchtower max per zone)!";
                return false;
            }
            if (zoneOwner != Faction.None && AreAllies(builderFaction, zoneOwner))
            {
                reason = $"This zone is controlled by Ally {FactionUtility.GetDisplayName(zoneOwner)}!";
                return false;
            }

            // Reject if builder or an ally already has a DefenseTower / blueprint / TownHall inside this zone
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    if (WorldToZone(b.transform.position) != zone && b.ZoneCoord != zone) continue;
                    if (b.Type != BuildingType.DefenseTower && b.Type != BuildingType.TownHall) continue;

                    if (b.Owner == builderFaction)
                    {
                        reason = "Only 1 Watchtower allowed per zone!";
                        return false;
                    }
                    if (AreAllies(builderFaction, b.Owner))
                    {
                        reason = $"Ally {FactionUtility.GetDisplayName(b.Owner)} already has a Watchtower in this zone!";
                        return false;
                    }
                }
            }

            if (assaults != null)
            {
                for (int i = 0; i < assaults.Count; i++)
                {
                    AssaultOperation op = assaults[i];
                    if (op == null || op.State == AssaultState.Completed || op.State == AssaultState.FailedCanceled) continue;
                    if (op.TargetZone == zone)
                    {
                        reason = "This zone already has an active siege!";
                        return false;
                    }
                }
            }

            if (!IsZoneAdjacentToFaction(zone, builderFaction))
            {
                reason = "Too far — expand into an adjacent zone!";
                return false;
            }

            if (_world != null && !_world.AreBridgesOpen && !_world.IsOnFactionHomeSide(builderFaction, worldPos))
            {
                float rem = Mathf.Max(0f, GameConfig.BridgesOpenMatchSeconds - (GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f));
                reason = $"River bridges open in {GameConfig.FormatCountdownMMSS(rem)}! Expand on your side first.";
                return false;
            }

            // Check if any hostile controlling structure or unfinished hostile tower is inside this zone
            BuildingInstance enemyTowerInZone = FindAnyEnemyTowerOrHallInZone(zone, builderFaction, buildings);
            bool hostileOwner = AreEnemies(builderFaction, zoneOwner);
            if (hostileOwner || enemyTowerInZone != null)
            {
                if (_world != null && !_world.AreBridgesOpen && enemyTowerInZone != null && !_world.IsOnFactionHomeSide(builderFaction, enemyTowerInZone.transform.position))
                {
                    float rem = Mathf.Max(0f, GameConfig.BridgesOpenMatchSeconds - (GameManager.Instance != null ? GameManager.Instance.MatchElapsedSeconds : 0f));
                    reason = $"River bridges open in {GameConfig.FormatCountdownMMSS(rem)}! Cannot cross the river yet.";
                    return false;
                }
                BuildingInstance garrison = FindAnyEnemyMilitiaGarrisonInZone(zone, builderFaction, buildings);
                if (garrison != null)
                {
                    reason = $"This zone is protected by Militia! Click it to attack first ({Mathf.CeilToInt(garrison.CurrentHp)} HP).";
                    return false;
                }
                isEnemyLandAssault = true;
                return true;
            }

            // Unowned adjacent neutral zone with no enemy tower -> peaceful claim!
            return true;
        }

        public BuildingInstance FindCompletedMilitiaGarrisonInZone(Vector2Int zone, Faction owner, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return null;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != owner) continue;
                if (b.Type == BuildingType.MilitiaGarrison && b.State == BuildingState.Complete && b.CurrentHp > 0f && WorldToZone(b.transform.position) == zone)
                {
                    return b;
                }
            }
            return null;
        }

        public bool HasAnyMilitiaGarrisonInZone(Vector2Int zone, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return false;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b != null && !b.IsDestroyed && b.Type == BuildingType.MilitiaGarrison && WorldToZone(b.transform.position) == zone)
                {
                    return true;
                }
            }
            return false;
        }

        public BuildingInstance FindAnyEnemyMilitiaGarrisonInZone(Vector2Int zone, Faction attackerFaction, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return null;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null || b.IsDestroyed || !AreEnemies(attackerFaction, b.Owner)) continue;
                if (b.Type == BuildingType.MilitiaGarrison && b.State == BuildingState.Complete && b.CurrentHp > 0f && WorldToZone(b.transform.position) == zone)
                {
                    return b;
                }
            }
            return null;
        }

        public BuildingInstance FindEnemyTowerOrHallInZone(Vector2Int zone, Faction enemyFaction, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return null;
            BuildingInstance best = null;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != enemyFaction) continue;
                if (WorldToZone(b.transform.position) != zone && b.ZoneCoord != zone) continue;
                if (b.Type == BuildingType.DefenseTower || b.Type == BuildingType.TownHall)
                {
                    if (b.State == BuildingState.Complete) return b;
                    if (best == null) best = b;
                }
            }
            return best;
        }

        public BuildingInstance FindAnyEnemyTowerOrHallInZone(Vector2Int zone, Faction attackerFaction, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return null;
            BuildingInstance best = null;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null || b.IsDestroyed || !AreEnemies(attackerFaction, b.Owner)) continue;
                if (WorldToZone(b.transform.position) != zone && b.ZoneCoord != zone) continue;
                if (b.Type == BuildingType.DefenseTower || b.Type == BuildingType.TownHall)
                {
                    if (b.State == BuildingState.Complete) return b;
                    if (best == null) best = b;
                }
            }
            return best;
        }

        private void RebuildBorderMarkers()
        {
            if (_borderVisualRoot == null) return;
            ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedBorderMeshes);
            // Detach and deactivate immediately because Destroy() is deferred until end-of-frame;
            // otherwise CombineStaticHierarchy would re-merge previous frames' stale border meshes.
            for (int i = _borderVisualRoot.childCount - 1; i >= 0; i--)
            {
                Transform oldChild = _borderVisualRoot.GetChild(i);
                oldChild.SetParent(null, false);
                oldChild.gameObject.SetActive(false);
                Destroy(oldChild.gameObject);
            }

            Material[] factionBands =
            {
                Palette.GetUnlit("BlueBorder", Palette.TeamBlue),
                Palette.GetUnlit("RedBorder", Palette.TeamRed),
                Palette.GetUnlit("GoldBorder", Palette.TeamGold),
                Palette.GetUnlit("PurpleBorder", Palette.TeamPurple)
            };
            Material neutralBand = Palette.GetLit("NeutralBorder", Palette.StoneLight, 0.15f, 0f);
            Material contestedBand = Palette.GetUnlit("ContestedBorder", Palette.AccentGold);
            Material postMat = Palette.GetLit("BorderPost", Palette.TimberDark, 0.2f, 0f, "wood");

            int n = GameConfig.ZoneGridCount;
            bool hasTopology = _world != null && _world.Topology != null;

            Material ResolveBandMat(Faction owner, bool contested)
            {
                if (contested) return contestedBand;
                int idx = FactionUtility.ToIndex(owner);
                return (idx >= 0 && idx < factionBands.Length) ? factionBands[idx] : neutralBand;
            }

            if (hasTopology)
            {
                IReadOnlyList<Vector2Int> coords = _world.Topology.AllZoneCoords;
                for (int i = 0; i < coords.Count; i++)
                {
                    Vector2Int coord = coords[i];
                    bool localSeen = _fog == null || _fog.IsZoneExplored(ViewerFaction, coord);
                    Faction owner = localSeen ? _zoneOwners[coord.x, coord.y] : Faction.None;
                    bool contested = localSeen && _zoneContested[coord.x, coord.y];

                    Material bandMat = ResolveBandMat(owner, contested);
                    bool ownedOrContested = owner != Faction.None || contested;
                    AddVoronoiPolygonBorders(coord, bandMat, postMat, ownedOrContested);
                }
            }
            else
            {
                float size = GameConfig.ZoneSize;
                float half = size * 0.5f;

                // Draw crisp inner grid lines for neutral vs owned zones
                for (int x = 0; x < n; x++)
                {
                    for (int z = 0; z < n; z++)
                    {
                        Vector2Int coord = new Vector2Int(x, z);
                        Vector3 center = GetZoneCenter(coord);
                        bool localSeen = _fog == null || _fog.IsZoneExplored(ViewerFaction, coord);
                        Faction owner = localSeen ? _zoneOwners[x, z] : Faction.None;
                        bool contested = localSeen && _zoneContested[x, z];

                        Material bandMat = ResolveBandMat(owner, contested);

                        float inset = owner == Faction.None && !contested ? 0.0f : 0.22f;
                        float edgeThickness = owner == Faction.None && !contested ? 0.14f : 0.24f;
                        float edgeHeight = owner == Faction.None && !contested ? 0.04f : 0.12f;
                        float edgeLen = size - inset * 2f;

                        // North, South, East, West edges of this zone
                        AddZoneEdge(center + new Vector3(0f, edgeHeight * 0.5f, half - inset), new Vector3(edgeLen, edgeHeight, edgeThickness), bandMat, postMat, owner != Faction.None || contested, true);
                        AddZoneEdge(center + new Vector3(0f, edgeHeight * 0.5f, -half + inset), new Vector3(edgeLen, edgeHeight, edgeThickness), bandMat, postMat, owner != Faction.None || contested, true);
                        AddZoneEdge(center + new Vector3(half - inset, edgeHeight * 0.5f, 0f), new Vector3(edgeThickness, edgeHeight, edgeLen), bandMat, postMat, owner != Faction.None || contested, false);
                        AddZoneEdge(center + new Vector3(-half + inset, edgeHeight * 0.5f, 0f), new Vector3(edgeThickness, edgeHeight, edgeLen), bandMat, postMat, owner != Faction.None || contested, false);
                    }
                }
            }

            ProceduralMeshCombiner.CombineStaticHierarchy(_borderVisualRoot, null, false, _ownedBorderMeshes);
        }

        private void AddVoronoiPolygonBorders(Vector2Int coord, Material bandMat, Material postMat, bool ownedOrContested)
        {
            IReadOnlyList<Vector2> poly = _world.Topology.GetZonePolygon(coord);
            if (poly == null || poly.Count < 3) return;

            Vector2 centroid = _world.Topology.GetZoneCentroidXZ(coord);
            float inset = ownedOrContested ? 0.24f : 0.0f;
            float edgeThickness = ownedOrContested ? 0.24f : 0.14f;
            float edgeHeight = ownedOrContested ? 0.17f : 0.08f;

            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 rawA = poly[i];
                Vector2 rawB = poly[(i + 1) % poly.Count];

                Vector2 a = inset > 0.001f ? rawA + (centroid - rawA).normalized * inset : rawA;
                Vector2 b = inset > 0.001f ? rawB + (centroid - rawB).normalized * inset : rawB;

                float segLen = Vector2.Distance(a, b);
                if (segLen < 0.22f) continue;

                int steps = Mathf.Max(1, Mathf.CeilToInt(segLen / 3.0f));
                for (int s = 0; s < steps; s++)
                {
                    Vector2 p0 = Vector2.Lerp(a, b, s / (float)steps);
                    Vector2 p1 = Vector2.Lerp(a, b, (s + 1) / (float)steps);
                    Vector2 midXZ = (p0 + p1) * 0.5f;
                    float y0 = _world.SampleHeight(p0.x, p0.y);
                    float y1 = _world.SampleHeight(p1.x, p1.y);
                    float yMid = _world.SampleHeight(midXZ.x, midXZ.y);
                    Vector3 v0 = new Vector3(p0.x, Mathf.Max(y0, yMid - 0.02f) + edgeHeight * 0.5f + 0.09f, p0.y);
                    Vector3 v1 = new Vector3(p1.x, Mathf.Max(y1, yMid - 0.02f) + edgeHeight * 0.5f + 0.09f, p1.y);
                    Vector3 delta = v1 - v0;
                    float len3 = delta.magnitude;
                    if (len3 < 0.05f) continue;

                    Quaternion rot = Quaternion.LookRotation(delta / len3, Vector3.up);
                    GameObject band = ToyBuildingFactory.AddPart(
                        _borderVisualRoot,
                        PrimitiveType.Cube,
                        "ZoneBorder",
                        (v0 + v1) * 0.5f,
                        new Vector3(edgeThickness, edgeHeight, len3 + 0.10f),
                        rot.eulerAngles,
                        bandMat);
                    ProceduralMeshCombiner.SetShadowMode(band, UnityEngine.Rendering.ShadowCastingMode.Off, true);
                }

                if (ownedOrContested)
                {
                    AddBorderPostAt(a, postMat, bandMat);
                    if (segLen > 12f)
                    {
                        AddBorderPostAt((a + b) * 0.5f, postMat, bandMat);
                    }
                }
            }
        }

        private void AddBorderPostAt(Vector2 xz, Material postMat, Material bandMat)
        {
            float y = _world.SampleHeight(xz.x, xz.y);
            Vector3 ground = new Vector3(xz.x, y, xz.y);
            GameObject post = ToyBuildingFactory.AddPart(
                _borderVisualRoot,
                PrimitiveType.Cube,
                "BorderPost",
                ground + Vector3.up * 0.20f,
                new Vector3(0.16f, 0.68f, 0.16f),
                Vector3.zero,
                postMat);
            ProceduralMeshCombiner.SetShadowMode(post, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            GameObject cap = ToyBuildingFactory.AddPart(
                _borderVisualRoot,
                PrimitiveType.Cube,
                "BorderCap",
                ground + Vector3.up * 0.60f,
                Vector3.one * 0.22f,
                new Vector3(45f, 45f, 0f),
                bandMat);
            ProceduralMeshCombiner.SetShadowMode(cap, UnityEngine.Rendering.ShadowCastingMode.Off, true);
        }

        private void AddZoneEdge(Vector3 centerPos, Vector3 scale, Material bandMat, Material postMat, bool addPosts, bool alongX)
        {
            GameObject band = ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Cube, "ZoneBorder", centerPos, scale, Vector3.zero, bandMat);
            ProceduralMeshCombiner.SetShadowMode(band, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            if (!addPosts) return;

            for (int p = -1; p <= 1; p++)
            {
                Vector3 offset = alongX ? new Vector3(p * 8f, 0f, 0f) : new Vector3(0f, 0f, p * 8f);
                GameObject post = ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Cube, "BorderPost", centerPos + offset + Vector3.up * 0.28f, new Vector3(0.16f, 0.56f, 0.16f), Vector3.zero, postMat);
                ProceduralMeshCombiner.SetShadowMode(post, UnityEngine.Rendering.ShadowCastingMode.Off, true);
                GameObject cap = ToyBuildingFactory.AddPart(_borderVisualRoot, PrimitiveType.Cube, "BorderCap", centerPos + offset + Vector3.up * 0.62f, Vector3.one * 0.22f, new Vector3(45f, 45f, 0f), bandMat);
                ProceduralMeshCombiner.SetShadowMode(cap, UnityEngine.Rendering.ShadowCastingMode.Off, true);
            }
        }
    }
}
