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
        private readonly Faction[,] _zoneOwners = new Faction[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly BuildingInstance[,] _zoneControllers = new BuildingInstance[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly bool[,] _zoneContested = new bool[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];

        private Transform _borderVisualRoot;
        private DioramaWorldBuilder _world;
        private FogOfWarSystem _fog;
        private readonly List<Mesh> _ownedBorderMeshes = new List<Mesh>();

        public int BlueZoneCount { get; private set; }
        public int RedZoneCount { get; private set; }
        public float BluePercent => (BlueZoneCount / (float)GameConfig.TotalZones) * 100f;
        public float RedPercent => (RedZoneCount / (float)GameConfig.TotalZones) * 100f;

        public void SetFogOfWar(FogOfWarSystem fog)
        {
            _fog = fog;
        }

        public int GetOwnedZoneCount(Faction faction)
        {
            if (faction == Faction.Blue) return BlueZoneCount;
            if (faction == Faction.Red) return RedZoneCount;
            return 0;
        }

        private void OnDestroy()
        {
            ProceduralMeshCombiner.DestroyOwnedMeshes(_ownedBorderMeshes);
        }

        public void Initialize(DioramaWorldBuilder world = null)
        {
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
            int gx = Mathf.FloorToInt((worldPos.x - GameConfig.ZoneOrigin) / GameConfig.ZoneSize);
            int gz = Mathf.FloorToInt((worldPos.z - GameConfig.ZoneOrigin) / GameConfig.ZoneSize);
            gx = Mathf.Clamp(gx, 0, GameConfig.ZoneGridCount - 1);
            gz = Mathf.Clamp(gz, 0, GameConfig.ZoneGridCount - 1);
            return new Vector2Int(gx, gz);
        }

        public bool IsInsidePlayableZones(Vector3 worldPos)
        {
            return Mathf.Abs(worldPos.x) <= GameConfig.PlayableHalfExtent
                && Mathf.Abs(worldPos.z) <= GameConfig.PlayableHalfExtent;
        }

        public Vector3 GetZoneCenter(Vector2Int zone)
        {
            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        public Faction GetZoneOwner(Vector2Int zone)
        {
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.ZoneGridCount || zone.y >= GameConfig.ZoneGridCount)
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
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.ZoneGridCount || zone.y >= GameConfig.ZoneGridCount)
            {
                return null;
            }
            return _zoneControllers[zone.x, zone.y];
        }

        public bool IsZoneAdjacentToFaction(Vector2Int zone, Faction faction)
        {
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
            int n = GameConfig.ZoneGridCount;
            for (int x = 0; x < n; x++)
            {
                for (int z = 0; z < n; z++)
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
                    // Completed TownHall or DefenseTower controls its zone
                    if (_zoneControllers[zc.x, zc.y] == null || b.Type == BuildingType.DefenseTower)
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
                    if (zc.x >= 0 && zc.y >= 0 && zc.x < n && zc.y < n)
                    {
                        _zoneContested[zc.x, zc.y] = true;
                    }
                }
            }

            BlueZoneCount = 0;
            RedZoneCount = 0;
            for (int x = 0; x < n; x++)
            {
                for (int z = 0; z < n; z++)
                {
                    if (_zoneOwners[x, z] == Faction.Blue) BlueZoneCount++;
                    else if (_zoneOwners[x, z] == Faction.Red) RedZoneCount++;
                }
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
            float outerBound = GameConfig.PlayableHalfExtent - spec.FootprintRadius - 0.5f;
            if (Mathf.Abs(worldPos.x) > outerBound || Mathf.Abs(worldPos.z) > outerBound)
            {
                reason = "Too close to island coast!";
                return false;
            }

            Vector2Int zone = WorldToZone(worldPos);
            Vector3 zCenter = GetZoneCenter(zone);
            float halfZone = GameConfig.ZoneSize * 0.5f - spec.FootprintRadius - 0.6f;
            if (Mathf.Abs(worldPos.x - zCenter.x) > halfZone || Mathf.Abs(worldPos.z - zCenter.z) > halfZone)
            {
                reason = "Keep inside zone borders (away from seam)!";
                return false;
            }

            // Fog of War Gate: cannot build or invade inside unexplored zones
            if (_fog != null && !_fog.IsZoneExplored(builderFaction, zone))
            {
                reason = $"Zone ({zone.x},{zone.y}) is unexplored! Send a Pathfinder to scout it first.";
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
            Faction enemyFaction = builderFaction == Faction.Blue ? Faction.Red : Faction.Blue;

            if (type != BuildingType.DefenseTower)
            {
                if (zoneOwner == builderFaction)
                {
                    if (_world != null)
                    {
                        if (type == BuildingType.StoneQuarry && CountRemainingStoneInZone(zone) <= 0)
                        {
                            reason = $"No Stone in Zone ({zone.x},{zone.y})! Build in a rocky highland zone.";
                            return false;
                        }
                        if (type == BuildingType.Woodcutter && CountTotalTreesInZone(zone) <= 0)
                        {
                            reason = $"No Trees in Zone ({zone.x},{zone.y})! Build in a forested zone.";
                            return false;
                        }
                        if (type == BuildingType.HunterLodge && CountWildlifeInZone(zone) <= 0)
                        {
                            reason = $"No Deer in Zone ({zone.x},{zone.y})! Build in a zone with wildlife.";
                            return false;
                        }
                        if (type == BuildingType.Farm && CountFertileFieldsInZone(zone) <= 0)
                        {
                            reason = $"No Fertile Field in Zone ({zone.x},{zone.y})! Build in a zone with golden crop fields.";
                            return false;
                        }
                        if (type == BuildingType.FishermanHut && CountFishShoalsInZone(zone) <= 0)
                        {
                            reason = $"No Fish Shoal in Zone ({zone.x},{zone.y})! Build in a river zone with fish.";
                            return false;
                        }
                    }
                    return true;
                }
                reason = zoneOwner == enemyFaction
                    ? $"Zone ({zone.x},{zone.y}) is Enemy land! Conquer it with a Defense Tower first."
                    : $"Zone ({zone.x},{zone.y}) is unowned! Claim it with a Defense Tower first.";
                return false;
            }

            // Defense Tower strict 1-per-zone & adjacent expansion rules:
            if (zoneOwner == builderFaction)
            {
                reason = $"You already control Zone ({zone.x},{zone.y}) (1 tower max per zone)!";
                return false;
            }

            // Reject if builder already has a DefenseTower / blueprint / assault inside this zone
            if (buildings != null)
            {
                for (int i = 0; i < buildings.Count; i++)
                {
                    BuildingInstance b = buildings[i];
                    if (b == null || b.IsDestroyed) continue;
                    if (WorldToZone(b.transform.position) != zone) continue;
                    if (b.Owner == builderFaction && (b.Type == BuildingType.DefenseTower || b.Type == BuildingType.TownHall))
                    {
                        reason = $"Only 1 Defense Tower allowed in Zone ({zone.x},{zone.y})!";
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
                        reason = $"Zone ({zone.x},{zone.y}) already has an active siege!";
                        return false;
                    }
                }
            }

            if (!IsZoneAdjacentToFaction(zone, builderFaction))
            {
                reason = $"Zone ({zone.x},{zone.y}) is too far — expand into an adjacent zone!";
                return false;
            }

            // Check if an enemy controlling structure or unfinished enemy tower is inside this zone
            BuildingInstance enemyTowerInZone = FindEnemyTowerOrHallInZone(zone, enemyFaction, buildings);
            if (zoneOwner == enemyFaction || enemyTowerInZone != null)
            {
                isEnemyLandAssault = true;
                return true;
            }

            // Unowned adjacent neutral zone with no enemy tower -> peaceful claim!
            return true;
        }

        public BuildingInstance FindEnemyTowerOrHallInZone(Vector2Int zone, Faction enemyFaction, IReadOnlyList<BuildingInstance> buildings)
        {
            if (buildings == null) return null;
            BuildingInstance best = null;
            for (int i = 0; i < buildings.Count; i++)
            {
                BuildingInstance b = buildings[i];
                if (b == null || b.IsDestroyed || b.Owner != enemyFaction) continue;
                if (WorldToZone(b.transform.position) != zone) continue;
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

            Material blueBand = Palette.GetUnlit("BlueBorder", Palette.TeamBlue);
            Material redBand = Palette.GetUnlit("RedBorder", Palette.TeamRed);
            Material neutralBand = Palette.GetLit("NeutralBorder", Palette.StoneLight, 0.15f, 0f);
            Material contestedBand = Palette.GetUnlit("ContestedBorder", Palette.AccentGold);
            Material postMat = Palette.GetLit("BorderPost", Palette.TimberDark, 0.2f, 0f, "wood");

            int n = GameConfig.ZoneGridCount;
            float size = GameConfig.ZoneSize;
            float half = size * 0.5f;

            // Draw crisp inner grid lines for neutral vs owned zones
            for (int x = 0; x < n; x++)
            {
                for (int z = 0; z < n; z++)
                {
                    Vector2Int coord = new Vector2Int(x, z);
                    Vector3 center = GetZoneCenter(coord);
                    bool blueSeen = _fog == null || _fog.IsZoneExplored(Faction.Blue, coord);
                    Faction owner = blueSeen ? _zoneOwners[x, z] : Faction.None;
                    bool contested = blueSeen && _zoneContested[x, z];

                    Material bandMat = contested ? contestedBand
                        : owner == Faction.Blue ? blueBand
                        : owner == Faction.Red ? redBand
                        : neutralBand;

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

            ProceduralMeshCombiner.CombineStaticHierarchy(_borderVisualRoot, null, false, _ownedBorderMeshes);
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
