using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.World
{
    /// <summary>
    /// Discrete 5x5 per-faction Fog of War controller.
    /// Each kingdom starts with only its Heartland zone explored; Pathfinders scout borders to reveal
    /// adjacent zones one by one while smooth cloud banks conceal unexplored regions for the player.
    /// </summary>
    public class FogOfWarSystem : MonoBehaviour
    {
        public event Action<Faction, Vector2Int> OnZoneRevealed;

        public Faction ViewerFaction { get; private set; } = Faction.Blue;
        public MatchConfig MatchConfig => _matchConfig;
        public int TotalZoneCount => _world != null && _world.Topology != null ? _world.Topology.TotalZones : GameConfig.TotalZones;

        private readonly bool[,,] _explored = new bool[FactionUtility.MaxPlayableFactions, GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private MatchConfig _matchConfig = MatchConfig.Create1v1();
        private readonly GameObject[,] _fogTiles = new GameObject[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly Vector3[,] _fogTileRestPos = new Vector3[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
        private readonly Coroutine[,] _dissipateCoroutines = new Coroutine[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];

        private DioramaWorldBuilder _world;
        private TerritorySystem _territory;
        private Transform _fogVisualRoot;
        private Mesh _sharedCloudMesh;
        private readonly Mesh[,] _zoneCloudMeshes = new Mesh[GameConfig.MaxZoneGridCount, GameConfig.MaxZoneGridCount];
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

        private bool IsValidZone(Vector2Int zone)
        {
            if (_world != null && _world.Topology != null) return _world.Topology.IsValidCoord(zone);
            return zone.x >= 0 && zone.y >= 0 && zone.x < GameConfig.ZoneGridCount && zone.y < GameConfig.ZoneGridCount;
        }

        public void SetMatchConfig(MatchConfig matchConfig)
        {
            _matchConfig = matchConfig != null ? matchConfig.Clone() : MatchConfig.Create1v1();
        }

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory, Faction viewerFaction = Faction.Blue, MatchConfig matchConfig = null)
        {
            _world = world;
            _territory = territory;
            ViewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            _matchConfig = matchConfig != null ? matchConfig.Clone() : MatchConfig.Create1v1();

            for (int f = 0; f < FactionUtility.MaxPlayableFactions; f++)
            {
                for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
                {
                    for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                    {
                        _explored[f, x, z] = false;
                    }
                }
            }

            var active = new List<Faction>(4);
            _matchConfig.GetActiveFactions(active);
            for (int i = 0; i < active.Count; i++)
            {
                Faction f = active[i];
                Vector2Int home = _world != null && _world.Topology != null
                    ? _world.Topology.GetHomeZoneCoord(f)
                    : WorldToZone(GetFactionTownHallPos(f));
                MarkExploredWithAllies(f, home);
            }

            Vector2Int viewerHome = _world != null && _world.Topology != null
                ? _world.Topology.GetHomeZoneCoord(ViewerFaction)
                : WorldToZone(GetFactionTownHallPos(ViewerFaction));
            BuildFogBlanketVisuals(viewerHome);
        }

        private Vector3 GetFactionTownHallPos(Faction faction)
        {
            if (_world != null)
            {
                Vector3 pos = _world.GetTownHallPos(faction);
                if (pos != Vector3.zero) return pos;
            }
            return GameConfig.GetDefaultTownHallPos(faction);
        }

        private void MarkExploredWithAllies(Faction faction, Vector2Int zone)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx >= 0) _explored[idx, zone.x, zone.y] = true;
            if (_matchConfig == null) return;

            for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
            {
                Faction other = FactionUtility.FromIndex(i);
                if (other != faction && _matchConfig.AreAllies(faction, other))
                {
                    _explored[i, zone.x, zone.y] = true;
                }
            }
        }

        public uint PackExploredBitmask(Faction faction) => (uint)PackExploredBitmask64(faction);

        public ulong PackExploredBitmask64(Faction faction)
        {
            ulong mask = 0UL;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            int count = Mathf.Min(coords.Count, 64);
            for (int bit = 0; bit < count; bit++)
            {
                if (IsZoneExplored(faction, coords[bit]))
                {
                    mask |= (1UL << bit);
                }
            }
            return mask;
        }

        public void ApplyExploredBitmask(Faction faction, ulong mask)
        {
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            int count = Mathf.Min(coords.Count, 64);
            for (int bit = 0; bit < count; bit++)
            {
                if ((mask & (1UL << bit)) != 0UL)
                {
                    Vector2Int zone = coords[bit];
                    if (!IsZoneExplored(faction, zone))
                    {
                        RevealZone(faction, zone);
                    }
                }
            }
        }

        public void RevealAllZones(Faction faction)
        {
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                RevealZone(faction, coords[i]);
            }
        }

        public void SetViewerFaction(Faction viewerFaction)
        {
            Faction resolved = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            ViewerFaction = resolved;

            for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                {
                    if (_dissipateCoroutines[x, z] != null)
                    {
                        StopCoroutine(_dissipateCoroutines[x, z]);
                        _dissipateCoroutines[x, z] = null;
                    }

                    GameObject tile = _fogTiles[x, z];
                    if (tile != null)
                    {
                        tile.transform.localPosition = _fogTileRestPos[x, z];
                        tile.transform.localScale = Vector3.one;
                        tile.SetActive(!IsZoneExplored(ViewerFaction, new Vector2Int(x, z)));
                    }
                }
            }
        }

        public void SetFogVisualsVisible(bool visible)
        {
            if (_fogVisualRoot != null && _fogVisualRoot.gameObject.activeSelf != visible)
            {
                _fogVisualRoot.gameObject.SetActive(visible);
            }
        }

        private void OnDestroy()
        {
            if (_sharedCloudMesh != null)
            {
                if (Application.isPlaying) Destroy(_sharedCloudMesh);
                else DestroyImmediate(_sharedCloudMesh);
                _sharedCloudMesh = null;
            }

            for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                {
                    if (_zoneCloudMeshes[x, z] != null)
                    {
                        if (Application.isPlaying) Destroy(_zoneCloudMeshes[x, z]);
                        else DestroyImmediate(_zoneCloudMeshes[x, z]);
                        _zoneCloudMeshes[x, z] = null;
                    }
                }
            }
        }

        public bool IsZoneExplored(Faction faction, Vector2Int zone)
        {
            if (!IsValidZone(zone))
            {
                return false;
            }
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0) return true;
            return _explored[idx, zone.x, zone.y];
        }

        public bool IsPositionExplored(Faction faction, Vector3 worldPos)
        {
            bool inside = _world != null
                ? _world.IsInsidePlayableIsland(worldPos)
                : (Mathf.Abs(worldPos.x) <= GameConfig.PlayableHalfExtent && Mathf.Abs(worldPos.z) <= GameConfig.PlayableHalfExtent);
            if (!inside)
            {
                return true;
            }
            return IsZoneExplored(faction, WorldToZone(worldPos));
        }

        public int GetExploredCount(Faction faction)
        {
            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0) return TotalZoneCount;
            int count = 0;
            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int c = coords[i];
                if (_explored[idx, c.x, c.y]) count++;
            }
            return count;
        }

        public bool RevealZone(Faction faction, Vector2Int zone)
        {
            if (!IsValidZone(zone))
            {
                return false;
            }

            int idx = FactionUtility.ToIndex(faction);
            if (idx < 0) return false;

            bool anyNew = RevealZoneSingle(faction, idx, zone);
            if (_matchConfig != null)
            {
                for (int i = 0; i < FactionUtility.MaxPlayableFactions; i++)
                {
                    if (i == idx) continue;
                    Faction other = FactionUtility.FromIndex(i);
                    if (_matchConfig.AreAllies(faction, other))
                    {
                        RevealZoneSingle(other, i, zone);
                    }
                }
            }
            return anyNew;
        }

        private bool RevealZoneSingle(Faction faction, int factionIdx, Vector2Int zone)
        {
            if (_explored[factionIdx, zone.x, zone.y]) return false;

            _explored[factionIdx, zone.x, zone.y] = true;

            if (faction == ViewerFaction)
            {
                GameObject tile = _fogTiles[zone.x, zone.y];
                if (tile != null && tile.activeSelf)
                {
                    if (_dissipateCoroutines[zone.x, zone.y] != null)
                    {
                        StopCoroutine(_dissipateCoroutines[zone.x, zone.y]);
                    }
                    if (gameObject.activeInHierarchy)
                    {
                        _dissipateCoroutines[zone.x, zone.y] = StartCoroutine(DissipateFogTileRoutine(tile, zone));
                    }
                    else
                    {
                        tile.SetActive(false);
                    }
                }
            }

            OnZoneRevealed?.Invoke(faction, zone);
            return true;
        }

        public bool TryFindNextUnexploredAdjacentZone(
            Faction faction,
            Vector3 fromPos,
            out Vector2Int targetZone,
            out Vector2Int fromExploredZone)
        {
            targetZone = default;
            fromExploredZone = default;
            float bestScore = float.MaxValue;
            bool found = false;

            Vector3 heartlandPos = GetFactionTownHallPos(faction);
            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };

            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int cand = coords[i];
                if (IsZoneExplored(faction, cand)) continue;
                if (_world != null && !_world.AreBridgesOpen && !_world.ZoneHasDryLandOnFactionSide(cand, faction)) continue;

                // Pick the closest explored neighbor (Voronoi adjacency) with a reachable border vantage
                Vector2Int bestNeighbor = default;
                float bestNeighborDist = float.MaxValue;
                float bestNeighborRank = float.MaxValue;
                bool bestHasReachableEdge = true;
                bool hasExploredNeighbor = false;

                if (_world != null && _world.Topology != null)
                {
                    IReadOnlyList<Vector2Int> neighbors = _world.Topology.GetNeighbors(cand);
                    for (int k = 0; k < neighbors.Count; k++)
                    {
                        Vector2Int nb = neighbors[k];
                        if (!IsZoneExplored(faction, nb)) continue;
                        if (_world != null && !_world.AreBridgesOpen && !_world.ZoneHasDryLandOnFactionSide(nb, faction)) continue;
                        float d = Vector3.Distance(GetZoneCenter(nb), fromPos);
                        bool reachableEdge = HasReachableBorderVantage(nb, cand, faction);
                        float rank = d + (reachableEdge ? 0f : 1000f);
                        if (rank < bestNeighborRank)
                        {
                            bestNeighborRank = rank;
                            bestNeighborDist = d;
                            bestNeighbor = nb;
                            bestHasReachableEdge = reachableEdge;
                            hasExploredNeighbor = true;
                        }
                    }
                }
                else
                {
                    for (int k = 0; k < 4; k++)
                    {
                        var nb = new Vector2Int(cand.x + dx[k], cand.y + dz[k]);
                        if (!IsZoneExplored(faction, nb)) continue;
                        float d = Vector3.Distance(GetZoneCenter(nb), fromPos);
                        if (d < bestNeighborDist)
                        {
                            bestNeighborDist = d;
                            bestNeighbor = nb;
                            hasExploredNeighbor = true;
                        }
                    }
                }

                if (!hasExploredNeighbor) continue;

                Vector3 candCenter = GetZoneCenter(cand);
                float score = Vector3.Distance(candCenter, heartlandPos) * 0.65f + bestNeighborDist * 0.35f + (bestHasReachableEdge ? 0f : 1000f);
                if (score < bestScore)
                {
                    bestScore = score;
                    targetZone = cand;
                    fromExploredZone = bestNeighbor;
                    found = true;
                }
            }

            return found;
        }

        private bool HasReachableBorderVantage(Vector2Int nb, Vector2Int cand, Faction faction)
        {
            if (_world == null || _world.Topology == null) return true;
            if (!_world.Topology.TryGetSharedEdge(nb, cand, out _, out Vector3 inwardDir, out Vector3 edgeA, out Vector3 edgeB))
                return true;

            float[] ts = { 0.5f, 0.25f, 0.75f, 0.1f, 0.9f };
            float[] dists = { 2.2f, 3.5f };
            for (int di = 0; di < dists.Length; di++)
            {
                float d = dists[di];
                for (int ti = 0; ti < ts.Length; ti++)
                {
                    Vector3 pt = ClampInsideZone(Vector3.Lerp(edgeA, edgeB, ts[ti]) + inwardDir * d, nb, 1.15f);
                    pt = _world.ClampInsidePlayableIsland(pt, 1.85f);
                    if (Mathf.Abs(_world.GetRiverSignedDistance(pt)) < 2.95f) continue;
                    if (!_world.AreBridgesOpen && !_world.IsOnFactionHomeSide(faction, pt)) continue;
                    if (IsBlockedByHardCliff(pt, 0.55f)) continue;
                    if (_world.Topology.GetDistanceToZoneBorder(cand, pt) <= 7.5f) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Computes a dry, unblocked, physically reachable vantage spot standing cleanly inside fromExploredZone
        /// right outside targetZone's cloud skirt, facing toward targetZone. Scores candidates along the shared
        /// border so the scout always walks close to the opening zone instead of stalling at the zone center.
        /// </summary>
        public Vector3 ComputeBorderVantagePoint(Vector2Int fromExploredZone, Vector2Int targetZone, Vector3? scoutPos = null)
        {
            Vector3 fromCenter = GetZoneCenter(fromExploredZone);
            Vector3 edgeA = default;
            Vector3 edgeB = default;
            Vector3 mid = default;
            Vector3 inwardDir = default;
            bool hasSharedEdge = _world != null && _world.Topology != null
                && _world.Topology.TryGetSharedEdge(fromExploredZone, targetZone, out mid, out inwardDir, out edgeA, out edgeB);

            if (!hasSharedEdge)
            {
                Vector3 toCenter = GetZoneCenter(targetZone);
                Vector3 dirToTarget = toCenter - fromCenter;
                dirToTarget.y = 0f;
                if (dirToTarget.sqrMagnitude < 0.01f) return fromCenter;
                dirToTarget.Normalize();
                inwardDir = -dirToTarget;
                Vector3 lateralDir = Vector3.Cross(Vector3.up, dirToTarget).normalized;
                mid = Vector3.Lerp(fromCenter, toCenter, 0.5f);
                edgeA = mid - lateralDir * 6f;
                edgeB = mid + lateralDir * 6f;
            }

            float[] edgeTs = { 0.50f, 0.35f, 0.65f, 0.20f, 0.80f, 0.08f, 0.92f };
            float[] inwardDists = { 2.2f, 3.5f, 4.8f };

            float scoutSide = 0f;
            if (scoutPos.HasValue && _world != null)
            {
                float s = _world.GetRiverSignedDistance(scoutPos.Value);
                if (Mathf.Abs(s) > 1.0f) scoutSide = Mathf.Sign(s);
            }

            Vector3 bestCand = ClampInsideZone(mid + inwardDir * 3.0f, fromExploredZone, 1.2f);
            float bestScore = float.MaxValue;
            bool foundAny = false;

            for (int dIdx = 0; dIdx < inwardDists.Length; dIdx++)
            {
                float inwardDist = inwardDists[dIdx];
                for (int tIdx = 0; tIdx < edgeTs.Length; tIdx++)
                {
                    Vector3 borderPt = Vector3.Lerp(edgeA, edgeB, edgeTs[tIdx]);
                    Vector3 toCenter = fromCenter - borderPt;
                    toCenter.y = 0f;
                    Vector3 pullDir = toCenter.sqrMagnitude > 0.01f
                        ? Vector3.Lerp(inwardDir, toCenter.normalized, 0.30f).normalized
                        : inwardDir;

                    Vector3 raw = borderPt + pullDir * inwardDist;
                    Vector3 cand = ClampInsideZone(raw, fromExploredZone, 1.15f);

                    float targetEdgeDist = _world != null && _world.Topology != null
                        ? _world.Topology.GetDistanceToZoneBorder(targetZone, cand)
                        : DistPointToSegmentXZ(cand, edgeA, edgeB);

                    float penalty = targetEdgeDist + Mathf.Abs(edgeTs[tIdx] - 0.5f) * 1.2f;

                    if (_world != null)
                    {
                        cand = _world.ClampInsidePlayableIsland(cand, 1.85f);
                        float rivSigned = _world.GetRiverSignedDistance(cand);
                        if (Mathf.Abs(rivSigned) < 2.95f) continue; // Keep clear of 2.45m MoveTowards river clamp & bridges
                        if (!_world.AreBridgesOpen && scoutSide != 0f && Mathf.Sign(rivSigned) != scoutSide) continue;
                        if (IsBlockedByHardCliff(cand, 0.55f)) continue;

                        if (scoutSide != 0f && Mathf.Sign(rivSigned) != scoutSide)
                        {
                            penalty += 5.0f;
                        }
                        if (_world.IsBlockedByLandmark(cand, 0.9f, out _))
                        {
                            penalty += 3.5f;
                        }
                        targetEdgeDist = _world.Topology != null
                            ? _world.Topology.GetDistanceToZoneBorder(targetZone, cand)
                            : DistPointToSegmentXZ(cand, edgeA, edgeB);
                        penalty = targetEdgeDist
                            + Mathf.Abs(edgeTs[tIdx] - 0.5f) * 1.2f
                            + (scoutSide != 0f && Mathf.Sign(rivSigned) != scoutSide ? 5.0f : 0f)
                            + (_world.IsBlockedByLandmark(cand, 0.9f, out _) ? 3.5f : 0f);
                    }

                    if (penalty < bestScore)
                    {
                        bestScore = penalty;
                        bestCand = cand;
                        foundAny = true;
                    }
                }
            }

            if (foundAny)
            {
                if (_world != null) bestCand.y = _world.SampleHeight(bestCand.x, bestCand.z);
                return bestCand;
            }

            // Safe dry fallback kept right near the shared edge rather than collapsing back to fromCenter
            Vector3 edgeFallback = ClampInsideZone(mid + inwardDir * 3.0f, fromExploredZone, 1.2f);
            if (_world != null)
            {
                float prefSide = scoutSide != 0f ? scoutSide : (_world.GetRiverSignedDistance(edgeFallback) >= 0f ? 1f : -1f);
                edgeFallback = _world.ClampOutOfRiverWater(edgeFallback, prefSide);
                if (Mathf.Abs(_world.GetRiverSignedDistance(edgeFallback)) < 2.95f)
                {
                    edgeFallback = _world.ClampOutOfRiverWater(edgeFallback + inwardDir * 3.0f, prefSide);
                }
                edgeFallback = _world.ClampInsidePlayableIsland(edgeFallback, 1.85f);
                if (!_world.AreBridgesOpen && scoutSide != 0f)
                {
                    edgeFallback = _world.KeepOnSideOfRiver(edgeFallback, scoutSide, 3.0f);
                }
                edgeFallback.y = _world.SampleHeight(edgeFallback.x, edgeFallback.z);
            }
            return edgeFallback;
        }

        private bool IsBlockedByHardCliff(Vector3 pos, float radius)
        {
            if (_world == null) return false;
            var landmarks = _world.BlockedLandmarks;
            for (int i = 0; i < landmarks.Count; i++)
            {
                Vector4 lm = landmarks[i];
                if (lm.w < 1.5f || lm.w > 2.5f) continue; // cliff landmarks only (kind == 2)
                float dx = pos.x - lm.x;
                float dz = pos.z - lm.y;
                float minD = lm.z + radius;
                if (dx * dx + dz * dz < minD * minD) return true;
            }
            return false;
        }

        private static float DistPointToSegmentXZ(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 p2 = new Vector2(p.x, p.z);
            Vector2 a2 = new Vector2(a.x, a.z);
            Vector2 b2 = new Vector2(b.x, b.z);
            Vector2 ab = b2 - a2;
            float lenSq = ab.sqrMagnitude;
            if (lenSq < 0.0001f) return Vector2.Distance(p2, a2);
            float t = Mathf.Clamp01(Vector2.Dot(p2 - a2, ab) / lenSq);
            return Vector2.Distance(p2, a2 + ab * t);
        }

        private void BuildFogBlanketVisuals(Vector2Int viewerHome)
        {
            for (int x = 0; x < GameConfig.MaxZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.MaxZoneGridCount; z++)
                {
                    if (_dissipateCoroutines[x, z] != null)
                    {
                        StopCoroutine(_dissipateCoroutines[x, z]);
                        _dissipateCoroutines[x, z] = null;
                    }
                    if (_zoneCloudMeshes[x, z] != null)
                    {
                        if (Application.isPlaying) Destroy(_zoneCloudMeshes[x, z]);
                        else DestroyImmediate(_zoneCloudMeshes[x, z]);
                        _zoneCloudMeshes[x, z] = null;
                    }
                    _fogTiles[x, z] = null;
                }
            }
            if (_fogVisualRoot != null)
            {
                if (Application.isPlaying) Destroy(_fogVisualRoot.gameObject);
                else DestroyImmediate(_fogVisualRoot.gameObject);
                _fogVisualRoot = null;
            }

            _fogVisualRoot = new GameObject("FogOfWarClouds").transform;
            _fogVisualRoot.SetParent(transform, false);

            Material fogMat = Palette.GetLit(
                "FogCloudBank",
                Palette.FogCloudLight,
                0.04f,
                0f,
                null,
                new Color(0.18f, 0.21f, 0.25f));

            bool hasTopology = _world != null && _world.Topology != null;
            if (!hasTopology)
            {
                _sharedCloudMesh = CreateFogCloudTileMesh(GameConfig.ZoneSize, 2.0f, 3.8f, 1.45f);
            }

            IReadOnlyList<Vector2Int> coords = GetAllZoneCoords();
            for (int i = 0; i < coords.Count; i++)
            {
                Vector2Int coord = coords[i];
                int x = coord.x;
                int z = coord.y;
                var go = new GameObject($"FogTile_{x}_{z}");
                go.transform.SetParent(_fogVisualRoot, false);

                var mf = go.AddComponent<MeshFilter>();
                if (hasTopology)
                {
                    Vector2 centroid = _world.Topology.GetZoneCentroidXZ(coord);
                    Mesh polyMesh = CreatePolygonFogTileMesh(
                        _world.Topology.GetZonePolygon(coord),
                        centroid,
                        _world.SampleHeight,
                        x * 7 + z * 13);
                    _zoneCloudMeshes[x, z] = polyMesh;
                    mf.sharedMesh = polyMesh;
                    go.transform.localPosition = new Vector3(centroid.x, 0f, centroid.y);
                    go.transform.localRotation = Quaternion.identity;
                }
                else
                {
                    Vector3 center = GetZoneCenter(coord);
                    go.transform.localPosition = center;
                    go.transform.localRotation = Quaternion.Euler(0f, ((x * 3 + z * 5) % 4) * 90f, 0f);
                    mf.sharedMesh = _sharedCloudMesh;
                }

                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = fogMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _fogTiles[x, z] = go;
                _fogTileRestPos[x, z] = go.transform.localPosition;
                if (IsZoneExplored(ViewerFaction, coord) || (x == viewerHome.x && z == viewerHome.y))
                {
                    go.SetActive(false);
                }
            }
        }

        private IEnumerator DissipateFogTileRoutine(GameObject tile, Vector2Int zone)
        {
            Transform tr = tile.transform;
            Vector3 startPos = tr.localPosition;
            Vector3 startScale = Vector3.one;

            yield return Ease.Tween(0.95f, t =>
            {
                if (tr == null) return;
                float s = Mathf.Lerp(1f, 0.12f, t);
                tr.localPosition = startPos + Vector3.up * (t * 2.4f);
                tr.localScale = new Vector3(startScale.x * s, Mathf.Lerp(1f, 0.25f, t), startScale.z * s);
            }, Ease.OutCubic, false);

            if (tile != null)
            {
                tile.SetActive(false);
                tr.localPosition = startPos;
                tr.localScale = Vector3.one;
            }
            _dissipateCoroutines[zone.x, zone.y] = null;
        }

        /// <summary>
        /// Builds a soft billowing cumulus cloud blanket spanning the 26m zone plateau with scalloped
        /// overlapping perimeter cloud skirts and puffy dome clusters so fog borders read as fluffy clouds.
        /// </summary>
        private static Mesh CreateFogCloudTileMesh(float zoneSize, float skirtWidth, float baseHeight, float puffAmp)
        {
            const int n = 13;
            float h = zoneSize * 0.5f;
            float outer = h + skirtWidth;

            var verts = new List<Vector3>(n * n + 520);
            var uvs = new List<Vector2>(n * n + 520);
            var tris = new List<int>((n - 1) * (n - 1) * 6 + 960);

            for (int iz = 0; iz < n; iz++)
            {
                float tz = iz / (float)(n - 1);
                float pz = Mathf.Lerp(-outer, outer, tz);
                for (int ix = 0; ix < n; ix++)
                {
                    float tx = ix / (float)(n - 1);
                    float px = Mathf.Lerp(-outer, outer, tx);

                    float dx = Mathf.Max(0f, Mathf.Abs(px) - h);
                    float dz = Mathf.Max(0f, Mathf.Abs(pz) - h);
                    float outDist = Mathf.Sqrt(dx * dx + dz * dz);

                    float wobble = 0.42f * Mathf.Sin(px * 0.58f + pz * 0.37f) + 0.25f * Mathf.Cos(pz * 0.82f - px * 0.49f);
                    float effectiveSkirt = Mathf.Max(0.75f, skirtWidth + wobble);

                    float y;
                    if (outDist >= effectiveSkirt - 0.02f)
                    {
                        y = -0.06f;
                    }
                    else if (outDist > 0.001f)
                    {
                        float skirtT = 1f - Mathf.Clamp01(outDist / effectiveSkirt);
                        float roll = Mathf.Sin(skirtT * Mathf.PI * 0.5f);
                        float rimBillow = 0.22f * Mathf.Abs(Mathf.Sin(px * 0.42f) * Mathf.Cos(pz * 0.42f));
                        y = -0.06f + roll * (baseHeight + rimBillow);
                    }
                    else
                    {
                        float normX = Mathf.Clamp(px / h, -1f, 1f);
                        float normZ = Mathf.Clamp(pz / h, -1f, 1f);
                        float centerMask = Mathf.Cos(normX * Mathf.PI * 0.46f) * Mathf.Cos(normZ * Mathf.PI * 0.46f);
                        float wave = 0.55f + 0.45f * Mathf.Sin(px * 0.34f + 0.5f) * Mathf.Cos(pz * 0.32f - 0.4f);
                        y = baseHeight + wave * puffAmp * centerMask;
                    }

                    verts.Add(new Vector3(px, y, pz));
                    uvs.Add(new Vector2(tx, tz));
                }
            }

            for (int iz = 0; iz < n - 1; iz++)
            {
                for (int ix = 0; ix < n - 1; ix++)
                {
                    int a = iz * n + ix;
                    int b = a + 1;
                    int c = a + n;
                    int d = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            // Sculpted cumulus cloud pillows distributed across the canopy and perimeter shoulders
            Vector4[] puffs =
            {
                new Vector4( 0.0f,  0.0f, 5.8f, 2.35f),
                new Vector4(-5.8f, -4.8f, 4.8f, 2.05f),
                new Vector4( 5.6f, -5.2f, 4.9f, 2.15f),
                new Vector4(-5.2f,  5.7f, 4.8f, 2.10f),
                new Vector4( 5.9f,  5.1f, 4.6f, 2.00f),
                new Vector4(-9.8f,  0.2f, 4.1f, 1.55f),
                new Vector4( 9.8f, -0.4f, 4.1f, 1.55f),
                new Vector4( 0.3f, -9.8f, 4.1f, 1.55f),
                new Vector4(-0.4f,  9.8f, 4.1f, 1.55f),
                new Vector4(-9.5f, -9.4f, 3.6f, 1.40f),
                new Vector4( 9.4f, -9.6f, 3.6f, 1.40f),
                new Vector4(-9.6f,  9.5f, 3.6f, 1.40f),
                new Vector4( 9.5f,  9.3f, 3.6f, 1.40f)
            };

            for (int p = 0; p < puffs.Length; p++)
            {
                Vector4 pf = puffs[p];
                AddCloudPuffDome(verts, uvs, tris, new Vector3(pf.x, baseHeight * 0.72f, pf.y), pf.z, pf.w);
            }

            var mesh = new Mesh { name = "M_FogCloudTile" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddCloudPuffDome(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3 center,
            float radiusXZ,
            float heightY)
        {
            const int rings = 4;
            const int segs = 8;
            int baseIdx = verts.Count;

            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = (v * 0.62f) * Mathf.PI;
                float sinPhi = Mathf.Sin(phi);
                float cosPhi = Mathf.Cos(phi);

                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float theta = u * Mathf.PI * 2f;
                    float x = center.x + Mathf.Cos(theta) * sinPhi * radiusXZ;
                    float z = center.z + Mathf.Sin(theta) * sinPhi * radiusXZ;
                    float y = center.y + cosPhi * heightY;
                    verts.Add(new Vector3(x, y, z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = baseIdx + r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.Add(a); tris.Add(b); tris.Add(c);
                    tris.Add(b); tris.Add(d); tris.Add(c);
                }
            }
        }

        private static Mesh CreatePolygonFogTileMesh(
            IReadOnlyList<Vector2> polyXZ,
            Vector2 centroidXZ,
            Func<float, float, float> sampleHeight,
            int seed)
        {
            if (polyXZ == null || polyXZ.Count < 3)
                return CreateFogCloudTileMesh(GameConfig.ZoneSize, 2.0f, 3.8f, 1.45f);

            var rim = new List<Vector2>(32);
            for (int i = 0; i < polyXZ.Count; i++)
            {
                Vector2 a = polyXZ[i];
                Vector2 b = polyXZ[(i + 1) % polyXZ.Count];
                float segLen = Vector2.Distance(a, b);
                if (segLen < 0.05f) continue;

                int steps = Mathf.Max(2, Mathf.CeilToInt(segLen / 3.2f));
                for (int s = 0; s < steps; s++)
                {
                    rim.Add(Vector2.Lerp(a, b, s / (float)steps));
                }
            }

            if (rim.Count < 6)
                return CreateFogCloudTileMesh(GameConfig.ZoneSize, 2.0f, 3.8f, 1.45f);

            // Guarantee CCW order in (x, z) so upward +Y winding matches left-handed clockwise view from above
            float signedArea = 0f;
            for (int i = 0; i < rim.Count; i++)
            {
                Vector2 p0 = rim[i];
                Vector2 p1 = rim[(i + 1) % rim.Count];
                signedArea += p0.x * p1.y - p1.x * p0.y;
            }
            if (signedArea < 0f) rim.Reverse();

            int count = rim.Count;
            var verts = new List<Vector3>(1 + count * 3 + 320);
            var uvs = new List<Vector2>(1 + count * 3 + 320);
            var tris = new List<int>(count * 15 + 640);

            float avgR = 0f;
            for (int i = 0; i < count; i++)
            {
                avgR += (rim[i] - centroidXZ).magnitude;
            }
            avgR /= count;

            float centerRawH = sampleHeight != null ? sampleHeight(centroidXZ.x, centroidXZ.y) : 0f;
            float centerY = Mathf.Max(centerRawH, 0.45f);
            verts.Add(new Vector3(0f, centerY + 4.95f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int ring1Start = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 w = Vector2.Lerp(centroidXZ, rim[i], 0.55f);
                float wave = 0.28f * Mathf.Sin(w.x * 0.28f + seed * 0.4f) * Mathf.Cos(w.y * 0.25f);
                float rawH = sampleHeight != null ? sampleHeight(w.x, w.y) : 0f;
                float h = Mathf.Max(rawH, 0.45f);
                verts.Add(new Vector3(w.x - centroidXZ.x, h + 4.55f + wave, w.y - centroidXZ.y));
                uvs.Add(new Vector2(0.5f, 0.72f));
            }

            int ring2Start = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 radial = rim[i] - centroidXZ;
                float rLen = radial.magnitude;
                Vector2 rDir = rLen > 0.001f ? radial / rLen : Vector2.right;
                Vector2 w = rim[i] + rDir * 0.35f;
                float wave = 0.22f * Mathf.Cos(w.x * 0.34f - w.y * 0.29f + seed);
                float rawH = sampleHeight != null ? sampleHeight(w.x, w.y) : 0f;
                float h = Mathf.Max(rawH, 0.45f);
                verts.Add(new Vector3(w.x - centroidXZ.x, h + 3.65f + wave, w.y - centroidXZ.y));
                uvs.Add(new Vector2(0.5f, 0.88f));
            }

            int ring3Start = verts.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 radial = rim[i] - centroidXZ;
                float rLen = radial.magnitude;
                Vector2 rDir = rLen > 0.001f ? radial / rLen : Vector2.right;
                float wobble = 0.48f * Mathf.Sin(rim[i].x * 0.52f + rim[i].y * 0.35f + seed)
                             + 0.28f * Mathf.Cos(rim[i].y * 0.78f - rim[i].x * 0.44f);
                float push = Mathf.Max(1.10f, 1.85f + wobble);
                Vector2 w = rim[i] + rDir * push;
                float rawH = sampleHeight != null ? sampleHeight(w.x, w.y) : 0f;
                float h = Mathf.Max(rawH, 0.0f);
                verts.Add(new Vector3(w.x - centroidXZ.x, h - 0.18f, w.y - centroidXZ.y));
                uvs.Add(new Vector2(0.5f, 1.0f));
            }

            for (int i = 0; i < count; i++)
            {
                int next = (i + 1) % count;

                tris.Add(0);
                tris.Add(ring1Start + next);
                tris.Add(ring1Start + i);

                tris.Add(ring1Start + i);
                tris.Add(ring1Start + next);
                tris.Add(ring2Start + next);
                tris.Add(ring1Start + i);
                tris.Add(ring2Start + next);
                tris.Add(ring2Start + i);

                tris.Add(ring2Start + i);
                tris.Add(ring2Start + next);
                tris.Add(ring3Start + next);
                tris.Add(ring2Start + i);
                tris.Add(ring3Start + next);
                tris.Add(ring3Start + i);
            }

            float centerDomeR = Mathf.Clamp(avgR * 0.52f, 5.5f, 9.5f);
            AddCloudPuffDome(verts, uvs, tris, new Vector3(0f, centerY + 4.65f, 0f), centerDomeR, 2.25f);
            for (int k = 0; k < 8; k++)
            {
                int rimIdx = (k * count) / 8;
                Vector2 domeW = Vector2.Lerp(centroidXZ, rim[rimIdx], 0.62f);
                float radialDist = (rim[rimIdx] - centroidXZ).magnitude;
                float rawDomeH = sampleHeight != null ? sampleHeight(domeW.x, domeW.y) : 0f;
                float domeH = Mathf.Max(rawDomeH, 0.45f);
                float baseRad = Mathf.Clamp(radialDist * 0.34f, 3.4f, 5.4f);
                float radXZ = baseRad + 0.85f * Mathf.Abs(Mathf.Sin(seed * 1.3f + k * 2.1f));
                float htY = 1.75f + 0.55f * Mathf.Abs(Mathf.Cos(seed + k * 1.7f));
                AddCloudPuffDome(verts, uvs, tris, new Vector3(domeW.x - centroidXZ.x, domeH + 4.15f, domeW.y - centroidXZ.y), radXZ, htY);
            }

            var mesh = new Mesh { name = "FogCloudPolygonTileMesh" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Vector2Int WorldToZone(Vector3 pos)
        {
            if (_territory != null) return _territory.WorldToZone(pos);
            if (_world != null && _world.Topology != null) return _world.Topology.WorldToZone(pos);
            return DioramaWorldBuilder.WorldToZoneCoordFallback(pos);
        }

        private Vector3 GetZoneCenter(Vector2Int zone)
        {
            if (_territory != null) return _territory.GetZoneCenter(zone);
            if (_world != null && _world.Topology != null)
            {
                Vector2 c = _world.Topology.GetZoneCentroidXZ(zone);
                return new Vector3(c.x, _world.SampleHeight(c.x, c.y), c.y);
            }
            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        private Vector3 ClampInsideZone(Vector3 pos, Vector2Int zone, float margin)
        {
            if (_world != null && _world.Topology != null)
            {
                Vector3 p = _world.Topology.ClampInsideZone(pos, zone, margin);
                p.y = _world.SampleHeight(p.x, p.z);
                return p;
            }
            Vector3 c = GetZoneCenter(zone);
            float bound = GameConfig.ZoneSize * 0.5f - margin;
            pos.x = Mathf.Clamp(pos.x, c.x - bound, c.x + bound);
            pos.z = Mathf.Clamp(pos.z, c.z - bound, c.z + bound);
            pos.y = 0f;
            return pos;
        }
    }
}
