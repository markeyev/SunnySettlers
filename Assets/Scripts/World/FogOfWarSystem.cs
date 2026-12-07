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

        private readonly bool[,] _blueExplored = new bool[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly bool[,] _redExplored = new bool[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly GameObject[,] _fogTiles = new GameObject[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly Vector3[,] _fogTileRestPos = new Vector3[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly Coroutine[,] _dissipateCoroutines = new Coroutine[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];

        private DioramaWorldBuilder _world;
        private TerritorySystem _territory;
        private Transform _fogVisualRoot;
        private Mesh _sharedCloudMesh;
        private readonly Mesh[,] _zoneCloudMeshes = new Mesh[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory, Faction viewerFaction = Faction.Blue)
        {
            _world = world;
            _territory = territory;
            ViewerFaction = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    _blueExplored[x, z] = false;
                    _redExplored[x, z] = false;
                }
            }

            Vector2Int blueHome = WorldToZone(_world != null ? _world.BlueTownHallPos : GameConfig.BlueTownHallPos);
            Vector2Int redHome = WorldToZone(_world != null ? _world.RedTownHallPos : GameConfig.RedTownHallPos);
            _blueExplored[blueHome.x, blueHome.y] = true;
            _redExplored[redHome.x, redHome.y] = true;

            Vector2Int viewerHome = ViewerFaction == Faction.Red ? redHome : blueHome;
            BuildFogBlanketVisuals(viewerHome);
        }

        public uint PackExploredBitmask(Faction faction)
        {
            uint mask = 0u;
            int bit = 0;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    if (IsZoneExplored(faction, new Vector2Int(x, z)))
                    {
                        mask |= (1u << bit);
                    }
                    bit++;
                }
            }
            return mask;
        }

        public void ApplyExploredBitmask(Faction faction, uint mask)
        {
            int bit = 0;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    if ((mask & (1u << bit)) != 0u)
                    {
                        Vector2Int zone = new Vector2Int(x, z);
                        if (!IsZoneExplored(faction, zone))
                        {
                            RevealZone(faction, zone);
                        }
                    }
                    bit++;
                }
            }
        }

        public void SetViewerFaction(Faction viewerFaction)
        {
            Faction resolved = viewerFaction == Faction.None ? Faction.Blue : viewerFaction;
            ViewerFaction = resolved;

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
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

        private void OnDestroy()
        {
            if (_sharedCloudMesh != null)
            {
                if (Application.isPlaying) Destroy(_sharedCloudMesh);
                else DestroyImmediate(_sharedCloudMesh);
                _sharedCloudMesh = null;
            }

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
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
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.ZoneGridCount || zone.y >= GameConfig.ZoneGridCount)
            {
                return false;
            }
            if (faction == Faction.Blue) return _blueExplored[zone.x, zone.y];
            if (faction == Faction.Red) return _redExplored[zone.x, zone.y];
            return true;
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
            bool[,] grid = faction == Faction.Red ? _redExplored : _blueExplored;
            int count = 0;
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    if (grid[x, z]) count++;
                }
            }
            return count;
        }

        public bool RevealZone(Faction faction, Vector2Int zone)
        {
            if (zone.x < 0 || zone.y < 0 || zone.x >= GameConfig.ZoneGridCount || zone.y >= GameConfig.ZoneGridCount)
            {
                return false;
            }

            bool[,] grid = faction == Faction.Red ? _redExplored : _blueExplored;
            if (grid[zone.x, zone.y]) return false;

            grid[zone.x, zone.y] = true;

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

            Vector3 heartlandPos = faction == Faction.Red ? GameConfig.RedTownHallPos : GameConfig.BlueTownHallPos;
            int[] dx = { -1, 1, 0, 0 };
            int[] dz = { 0, 0, -1, 1 };

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    var cand = new Vector2Int(x, z);
                    if (IsZoneExplored(faction, cand)) continue;

                    // Pick the closest explored neighbor (Voronoi adjacency) as the departure vantage zone
                    Vector2Int bestNeighbor = default;
                    float bestNeighborDist = float.MaxValue;
                    bool hasExploredNeighbor = false;

                    if (_world != null && _world.Topology != null)
                    {
                        IReadOnlyList<Vector2Int> neighbors = _world.Topology.GetNeighbors(cand);
                        for (int k = 0; k < neighbors.Count; k++)
                        {
                            Vector2Int nb = neighbors[k];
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
                    else
                    {
                        for (int k = 0; k < 4; k++)
                        {
                            var nb = new Vector2Int(x + dx[k], z + dz[k]);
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
                    float score = Vector3.Distance(candCenter, heartlandPos) * 0.65f + bestNeighborDist * 0.35f;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        targetZone = cand;
                        fromExploredZone = bestNeighbor;
                        found = true;
                    }
                }
            }

            return found;
        }

        /// <summary>
        /// Computes a dry, unblocked vantage spot standing cleanly on the border edge inside fromExploredZone
        /// just outside the cloud mist skirt, facing straight toward targetZone. Never selects bridges or river water.
        /// </summary>
        public Vector3 ComputeBorderVantagePoint(Vector2Int fromExploredZone, Vector2Int targetZone, Vector3? scoutPos = null)
        {
            Vector3 fromCenter = GetZoneCenter(fromExploredZone);
            Vector3 baseEdgeSpot;
            Vector3 lateralDir;
            Vector3 inwardDir;

            if (_world != null && _world.Topology != null
                && _world.Topology.TryGetSharedEdge(fromExploredZone, targetZone, out Vector3 mid, out Vector3 inwardNormal, out Vector3 edgeA, out Vector3 edgeB))
            {
                inwardDir = inwardNormal;
                baseEdgeSpot = mid + inwardNormal * 3.4f;
                lateralDir = edgeB - edgeA;
                lateralDir.y = 0f;
                if (lateralDir.sqrMagnitude > 0.001f) lateralDir.Normalize();
                else lateralDir = Vector3.Cross(Vector3.up, inwardNormal).normalized;
            }
            else
            {
                Vector3 toCenter = GetZoneCenter(targetZone);
                Vector3 dirToTarget = toCenter - fromCenter;
                dirToTarget.y = 0f;
                if (dirToTarget.sqrMagnitude < 0.01f) return fromCenter;
                dirToTarget.Normalize();
                inwardDir = -dirToTarget;
                lateralDir = Vector3.Cross(Vector3.up, dirToTarget).normalized;
                baseEdgeSpot = fromCenter + dirToTarget * (GameConfig.ZoneSize * 0.5f - 3.4f);
            }

            float[] lateralOffsets = { 0f, 3.0f, -3.0f, 6.0f, -6.0f, 9.0f, -9.0f };
            float[] inwardPulls = { 0f, 2.8f, 5.4f };

            float scoutSide = 0f;
            if (scoutPos.HasValue && _world != null)
            {
                float s = _world.GetRiverSignedDistance(scoutPos.Value);
                if (Mathf.Abs(s) > 1.0f) scoutSide = Mathf.Sign(s);
            }

            // Pass 0 prefers scout's current river bank so pathfinders don't cross bridges unnecessarily; Pass 1 allows either bank
            for (int sidePass = 0; sidePass < 2; sidePass++)
            {
                if (sidePass == 0 && scoutSide == 0f) continue;

                for (int r = 0; r < inwardPulls.Length; r++)
                {
                    Vector3 rowOrigin = baseEdgeSpot + inwardDir * inwardPulls[r];
                    for (int i = 0; i < lateralOffsets.Length; i++)
                    {
                        Vector3 cand = ClampInsideZone(rowOrigin + lateralDir * lateralOffsets[i], fromExploredZone, 2.8f);
                        if (_world != null)
                        {
                            float rivSigned = _world.GetRiverSignedDistance(cand);
                            if (Mathf.Abs(rivSigned) < 3.4f) continue; // Keep clear of river channel AND bridges
                            if (sidePass == 0 && Mathf.Sign(rivSigned) != scoutSide) continue;
                            if (_world.IsBlockedByLandmark(cand, 1.1f, out _)) continue;
                            cand.y = _world.SampleHeight(cand.x, cand.z);
                        }
                        return cand;
                    }
                }
            }

            if (_world != null)
            {
                float preferredSide = scoutSide != 0f ? scoutSide : (_world.GetRiverSignedDistance(fromCenter) >= 0f ? 1f : -1f);
                Vector3 dryCenter = ClampInsideZone(_world.ClampOutOfRiverWater(fromCenter, preferredSide), fromExploredZone, 2.8f);
                if (Mathf.Abs(_world.GetRiverSignedDistance(dryCenter)) < 3.4f)
                {
                    dryCenter = ClampInsideZone(_world.ClampOutOfRiverWater(dryCenter + inwardDir * 4.0f, preferredSide), fromExploredZone, 2.8f);
                }
                dryCenter.y = _world.SampleHeight(dryCenter.x, dryCenter.z);
                return dryCenter;
            }
            return ClampInsideZone(baseEdgeSpot, fromExploredZone, 2.8f);
        }

        private void BuildFogBlanketVisuals(Vector2Int viewerHome)
        {
            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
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

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    Vector2Int coord = new Vector2Int(x, z);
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
                    if (x == viewerHome.x && z == viewerHome.y)
                    {
                        go.SetActive(false);
                    }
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
