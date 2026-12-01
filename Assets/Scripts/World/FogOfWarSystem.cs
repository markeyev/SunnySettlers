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

        private readonly bool[,] _blueExplored = new bool[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly bool[,] _redExplored = new bool[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly GameObject[,] _fogTiles = new GameObject[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];
        private readonly Coroutine[,] _dissipateCoroutines = new Coroutine[GameConfig.ZoneGridCount, GameConfig.ZoneGridCount];

        private DioramaWorldBuilder _world;
        private TerritorySystem _territory;
        private Transform _fogVisualRoot;
        private Mesh _sharedCloudMesh;

        public void Initialize(DioramaWorldBuilder world, TerritorySystem territory)
        {
            _world = world;
            _territory = territory;

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    _blueExplored[x, z] = false;
                    _redExplored[x, z] = false;
                }
            }

            Vector2Int blueHome = WorldToZone(GameConfig.BlueTownHallPos);
            Vector2Int redHome = WorldToZone(GameConfig.RedTownHallPos);
            _blueExplored[blueHome.x, blueHome.y] = true;
            _redExplored[redHome.x, redHome.y] = true;

            BuildFogBlanketVisuals(blueHome);
        }

        private void OnDestroy()
        {
            if (_sharedCloudMesh != null)
            {
                if (Application.isPlaying) Destroy(_sharedCloudMesh);
                else DestroyImmediate(_sharedCloudMesh);
                _sharedCloudMesh = null;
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
            if (Mathf.Abs(worldPos.x) > GameConfig.PlayableHalfExtent || Mathf.Abs(worldPos.z) > GameConfig.PlayableHalfExtent)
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

            if (faction == Faction.Blue)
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

                    // Pick the closest explored orthogonal neighbor as the departure vantage zone
                    Vector2Int bestNeighbor = default;
                    float bestNeighborDist = float.MaxValue;
                    bool hasExploredNeighbor = false;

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
        /// just outside the cloud mist skirt, facing straight toward targetZone.
        /// </summary>
        public Vector3 ComputeBorderVantagePoint(Vector2Int fromExploredZone, Vector2Int targetZone)
        {
            Vector3 fromCenter = GetZoneCenter(fromExploredZone);
            Vector3 toCenter = GetZoneCenter(targetZone);
            Vector3 dirToTarget = toCenter - fromCenter;
            dirToTarget.y = 0f;
            if (dirToTarget.sqrMagnitude < 0.01f) return fromCenter;
            dirToTarget.Normalize();

            Vector3 lateralDir = Vector3.Cross(Vector3.up, dirToTarget).normalized;
            float half = GameConfig.ZoneSize * 0.5f;

            // Stand ~3.4m inside the explored side of the shared border so the scout stands cleanly in sunlight outside the mist skirt
            Vector3 baseEdgeSpot = fromCenter + dirToTarget * (half - 3.4f);
            float[] lateralOffsets = { 0f, 3.0f, -3.0f, 6.0f, -6.0f, 9.0f, -9.0f };

            for (int i = 0; i < lateralOffsets.Length; i++)
            {
                Vector3 cand = baseEdgeSpot + lateralDir * lateralOffsets[i];
                cand = ClampInsideZone(cand, fromExploredZone, 3.0f);
                if (_world != null)
                {
                    if (_world.IsInRiverWater(cand)) continue;
                    if (_world.IsBlockedByLandmark(cand, 0.9f, out _)) continue;
                }
                return cand;
            }

            if (_world != null)
            {
                float preferredSide = _world.GetRiverSignedDistance(fromCenter) >= 0f ? 1f : -1f;
                return ClampInsideZone(_world.ClampOutOfRiverWater(baseEdgeSpot, preferredSide), fromExploredZone, 3.0f);
            }
            return ClampInsideZone(baseEdgeSpot, fromExploredZone, 3.0f);
        }

        private void BuildFogBlanketVisuals(Vector2Int blueHome)
        {
            _fogVisualRoot = new GameObject("FogOfWarClouds").transform;
            _fogVisualRoot.SetParent(transform, false);

            _sharedCloudMesh = CreateFogCloudTileMesh(GameConfig.ZoneSize, 2.0f, 3.8f, 1.45f);
            Material fogMat = Palette.GetLit(
                "FogCloudBank",
                Palette.FogCloudLight,
                0.04f,
                0f,
                null,
                new Color(0.18f, 0.21f, 0.25f));

            for (int x = 0; x < GameConfig.ZoneGridCount; x++)
            {
                for (int z = 0; z < GameConfig.ZoneGridCount; z++)
                {
                    Vector3 center = GetZoneCenter(new Vector2Int(x, z));
                    var go = new GameObject($"FogTile_{x}_{z}");
                    go.transform.SetParent(_fogVisualRoot, false);
                    go.transform.localPosition = center;
                    // Stepped 90-deg rotations vary cumulus silhouettes across tiles without breaking border overlap
                    go.transform.localRotation = Quaternion.Euler(0f, ((x * 3 + z * 5) % 4) * 90f, 0f);

                    var mf = go.AddComponent<MeshFilter>();
                    mf.sharedMesh = _sharedCloudMesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = fogMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;

                    _fogTiles[x, z] = go;
                    if (x == blueHome.x && z == blueHome.y)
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
            const int n = 19;
            float h = zoneSize * 0.5f;
            float outer = h + skirtWidth;

            var verts = new List<Vector3>(n * n + 960);
            var uvs = new List<Vector2>(n * n + 960);
            var tris = new List<int>((n - 1) * (n - 1) * 6 + 1800);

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
                new Vector4( 0.0f,  0.0f, 5.4f, 2.35f),
                new Vector4(-5.8f, -4.6f, 4.5f, 2.05f),
                new Vector4( 5.6f, -5.2f, 4.7f, 2.15f),
                new Vector4(-5.2f,  5.7f, 4.6f, 2.10f),
                new Vector4( 5.9f,  5.1f, 4.4f, 2.00f),
                new Vector4(-10.2f, -3.2f, 3.8f, 1.55f),
                new Vector4(-10.0f,  5.2f, 3.5f, 1.50f),
                new Vector4( 10.1f, -4.8f, 3.7f, 1.55f),
                new Vector4( 10.3f,  3.8f, 3.6f, 1.50f),
                new Vector4(-3.8f, -10.1f, 3.7f, 1.55f),
                new Vector4( 4.9f, -10.2f, 3.6f, 1.50f),
                new Vector4(-4.6f,  10.3f, 3.8f, 1.55f),
                new Vector4( 4.1f,  10.0f, 3.5f, 1.50f),
                new Vector4(-9.6f,  -9.5f, 3.2f, 1.35f),
                new Vector4( 9.5f,  -9.7f, 3.3f, 1.35f),
                new Vector4(-9.7f,   9.6f, 3.2f, 1.35f),
                new Vector4( 9.6f,   9.4f, 3.3f, 1.35f)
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
            const int rings = 5;
            const int segs = 12;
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

        private Vector2Int WorldToZone(Vector3 pos)
        {
            if (_territory != null) return _territory.WorldToZone(pos);
            return DioramaWorldBuilder.WorldToZoneCoord(pos);
        }

        private Vector3 GetZoneCenter(Vector2Int zone)
        {
            if (_territory != null) return _territory.GetZoneCenter(zone);
            float cx = GameConfig.ZoneOrigin + (zone.x + 0.5f) * GameConfig.ZoneSize;
            float cz = GameConfig.ZoneOrigin + (zone.y + 0.5f) * GameConfig.ZoneSize;
            return new Vector3(cx, 0f, cz);
        }

        private Vector3 ClampInsideZone(Vector3 pos, Vector2Int zone, float margin)
        {
            Vector3 c = GetZoneCenter(zone);
            float bound = GameConfig.ZoneSize * 0.5f - margin;
            pos.x = Mathf.Clamp(pos.x, c.x - bound, c.x + bound);
            pos.z = Mathf.Clamp(pos.z, c.z - bound, c.z + bound);
            pos.y = 0f;
            return pos;
        }
    }
}
