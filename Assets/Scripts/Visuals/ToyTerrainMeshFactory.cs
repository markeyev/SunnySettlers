using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Procedural static mesh builders for realistic faceted rocks, organic ground patches,
    /// spline-extruded cambered roads, pyramidal turret spires, and hollow markers.
    /// Zero MonoBehaviour classes; all generated visuals are collider-free.
    /// </summary>
    public static class ToyTerrainMeshFactory
    {
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        private static readonly Vector3[] BaseIcoVerts =
        {
            new Vector3(-1f,  1.618034f, 0f).normalized,
            new Vector3( 1f,  1.618034f, 0f).normalized,
            new Vector3(-1f, -1.618034f, 0f).normalized,
            new Vector3( 1f, -1.618034f, 0f).normalized,
            new Vector3(0f, -1f,  1.618034f).normalized,
            new Vector3(0f,  1f,  1.618034f).normalized,
            new Vector3(0f, -1f, -1.618034f).normalized,
            new Vector3(0f,  1f, -1.618034f).normalized,
            new Vector3( 1.618034f, 0f, -1f).normalized,
            new Vector3( 1.618034f, 0f,  1f).normalized,
            new Vector3(-1.618034f, 0f, -1f).normalized,
            new Vector3(-1.618034f, 0f,  1f).normalized
        };

        private static readonly int[] BaseIcoTris =
        {
            0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
            1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
            3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
            4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
        };

        public static void ClearCache()
        {
            MeshCache.Clear();
        }

        public static GameObject CreateMeshObject(
            Transform parent,
            string name,
            Mesh mesh,
            Vector3 localPos,
            Quaternion localRot,
            Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            if (material != null) mr.sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// Builds a crisp split-triangle faceted rock boulder rooted slightly below y=0.
        /// </summary>
        public static Mesh CreateFacetedRockMesh(
            int seed,
            float rx,
            float ry,
            float rz,
            float flatBottomFraction = 0.22f,
            float roughness = 0.28f)
        {
            string key = $"rock:{seed}:{rx:F2}:{ry:F2}:{rz:F2}:{flatBottomFraction:F2}:{roughness:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            List<Vector3> unitVerts = new List<Vector3>(BaseIcoVerts);
            List<int> tris = new List<int>(80 * 3);
            Dictionary<long, int> midCache = new Dictionary<long, int>();

            for (int t = 0; t < BaseIcoTris.Length; t += 3)
            {
                int a = BaseIcoTris[t];
                int b = BaseIcoTris[t + 1];
                int c = BaseIcoTris[t + 2];
                int ab = GetMidPoint(a, b, unitVerts, midCache);
                int bc = GetMidPoint(b, c, unitVerts, midCache);
                int ca = GetMidPoint(c, a, unitVerts, midCache);

                tris.Add(a); tris.Add(ab); tris.Add(ca);
                tris.Add(b); tris.Add(bc); tris.Add(ab);
                tris.Add(c); tris.Add(ca); tris.Add(bc);
                tris.Add(ab); tris.Add(bc); tris.Add(ca);
            }

            float p1 = HashFloat(seed, 1) * 6.28318f;
            float p2 = HashFloat(seed, 2) * 6.28318f;
            float p3 = HashFloat(seed, 3) * 6.28318f;

            Vector3 cutN1 = new Vector3(HashSigned(seed, 10), 0.55f + HashFloat(seed, 11) * 0.45f, HashSigned(seed, 12)).normalized;
            Vector3 cutN2 = new Vector3(HashSigned(seed, 13), 0.35f + HashFloat(seed, 14) * 0.50f, HashSigned(seed, 15)).normalized;
            Vector3 cutN3 = new Vector3(HashSigned(seed, 16), 0.25f + HashFloat(seed, 17) * 0.65f, HashSigned(seed, 18)).normalized;
            float cutD1 = 0.72f + HashFloat(seed, 19) * 0.18f;
            float cutD2 = 0.68f + HashFloat(seed, 20) * 0.20f;
            float cutD3 = 0.74f + HashFloat(seed, 21) * 0.16f;

            Vector3[] displaced = new Vector3[unitVerts.Count];
            for (int i = 0; i < unitVerts.Count; i++)
            {
                Vector3 d = unitVerts[i];
                float ridge =
                    Mathf.Sin(d.x * 3.7f + p1) * Mathf.Cos(d.z * 3.1f + p2) * 0.55f +
                    Mathf.Cos(d.y * 4.3f + d.x * 2.1f + p3) * 0.30f +
                    HashSigned(seed, 100 + i) * 0.28f;

                float radial = 1f + ridge * roughness;
                Vector3 p = d * radial;

                // Planar angular granite fracture planes
                float dot1 = Vector3.Dot(p, cutN1);
                if (dot1 > cutD1) p -= cutN1 * ((dot1 - cutD1) * 0.85f);
                float dot2 = Vector3.Dot(p, cutN2);
                if (dot2 > cutD2) p -= cutN2 * ((dot2 - cutD2) * 0.82f);
                float dot3 = Vector3.Dot(p, cutN3);
                if (dot3 > cutD3) p -= cutN3 * ((dot3 - cutD3) * 0.75f);

                // Flatten bottom firmly below y=0 and scale so stone extends upward to ~ry
                if (p.y < -flatBottomFraction) p.y = -flatBottomFraction;
                float normY = (p.y + flatBottomFraction) / (1f + flatBottomFraction);
                float baseSink = -0.07f * Mathf.Min(1f, ry);
                displaced[i] = new Vector3(p.x * rx, baseSink + normY * ry, p.z * rz);
            }

            // Duplicate vertices per triangle for crisp flat-shaded facets & clean triplanar UVs
            int triCount = tris.Count;
            Vector3[] flatVerts = new Vector3[triCount];
            Vector2[] flatUvs = new Vector2[triCount];
            int[] flatTris = new int[triCount];

            for (int i = 0; i < triCount; i += 3)
            {
                Vector3 v0 = displaced[tris[i]];
                Vector3 v1 = displaced[tris[i + 1]];
                Vector3 v2 = displaced[tris[i + 2]];

                flatVerts[i] = v0;
                flatVerts[i + 1] = v1;
                flatVerts[i + 2] = v2;

                Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
                float ax = Mathf.Abs(n.x);
                float ay = Mathf.Abs(n.y);
                float az = Mathf.Abs(n.z);

                flatUvs[i] = TriplanarUv(v0, ax, ay, az, 0.55f);
                flatUvs[i + 1] = TriplanarUv(v1, ax, ay, az, 0.55f);
                flatUvs[i + 2] = TriplanarUv(v2, ax, ay, az, 0.55f);

                flatTris[i] = i;
                flatTris[i + 1] = i + 1;
                flatTris[i + 2] = i + 2;
            }

            Mesh mesh = new Mesh { name = $"M_Rock_{seed}" };
            mesh.vertices = flatVerts;
            mesh.triangles = flatTris;
            mesh.uv = flatUvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds an organic multi-lobed feathered ground patch whose perimeter drops smoothly below y=0.
        /// Eliminates harsh circular cylinder discs on highlands, meadows, coves, and quarry floors.
        /// </summary>
        public static Mesh CreateOrganicPatchMesh(
            int seed,
            float rx,
            float rz,
            float centerHeight,
            float edgeDrop = -0.025f,
            int segments = 24)
        {
            string key = $"patch:{seed}:{rx:F2}:{rz:F2}:{centerHeight:F3}:{edgeDrop:F3}:{segments}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            segments = Mathf.Max(8, segments);
            float p1 = HashFloat(seed, 1) * 6.28318f;
            float p2 = HashFloat(seed, 2) * 6.28318f;
            float p3 = HashFloat(seed, 3) * 6.28318f;
            float a1 = 0.12f + HashFloat(seed, 4) * 0.12f;
            float a2 = 0.08f + HashFloat(seed, 5) * 0.10f;
            float a3 = 0.05f + HashFloat(seed, 6) * 0.06f;

            // Center + inner ring + outer feathered ring
            int vertCount = 1 + segments * 2;
            Vector3[] verts = new Vector3[vertCount];
            Vector2[] uvs = new Vector2[vertCount];
            List<int> tris = new List<int>(segments * 9);

            verts[0] = new Vector3(0f, centerHeight, 0f);
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i < segments; i++)
            {
                float theta = (i / (float)segments) * Mathf.PI * 2f;
                float mod = 1f +
                    a1 * Mathf.Sin(2f * theta + p1) +
                    a2 * Mathf.Cos(3f * theta + p2) +
                    a3 * Mathf.Sin(5f * theta + p3);
                mod = Mathf.Clamp(mod, 0.68f, 1.28f);

                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);
                float innerScale = 0.62f * mod;
                float outerScale = mod;

                Vector3 vi = new Vector3(cos * rx * innerScale, centerHeight * 0.80f, sin * rz * innerScale);
                Vector3 vo = new Vector3(cos * rx * outerScale, edgeDrop, sin * rz * outerScale);

                verts[1 + i] = vi;
                verts[1 + segments + i] = vo;

                uvs[1 + i] = new Vector2(vi.x * 0.24f + 0.5f, vi.z * 0.24f + 0.5f);
                uvs[1 + segments + i] = new Vector2(vo.x * 0.24f + 0.5f, vo.z * 0.24f + 0.5f);
            }

            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int inCur = 1 + i;
                int inNext = 1 + next;
                int outCur = 1 + segments + i;
                int outNext = 1 + segments + next;

                // Winding clockwise in XZ (0 -> inNext -> inCur) gives +Y normal
                tris.Add(0); tris.Add(inNext); tris.Add(inCur);
                tris.Add(inCur); tris.Add(inNext); tris.Add(outNext);
                tris.Add(inCur); tris.Add(outNext); tris.Add(outCur);
            }

            Mesh mesh = new Mesh { name = $"M_Patch_{seed}" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a continuous cambered Catmull-Rom road ribbon with tapered start/end caps
        /// and feathered outer verges mapped cleanly to road_cobble / road_dirt textures (u in [0,1]).
        /// </summary>
        public static Mesh CreateRoadRibbonMesh(
            Vector3[] waypoints,
            float roadWidth,
            float crownHeight = 0.052f,
            float vergeWidth = 0.52f,
            int samplesPerSegment = 7)
        {
            if (waypoints == null || waypoints.Length < 2)
            {
                return CreateOrganicPatchMesh(99, 1f, 1f, 0.02f);
            }

            int segCount = waypoints.Length - 1;
            int totalSamples = segCount * samplesPerSegment + 1;
            List<Vector3> spine = new List<Vector3>(totalSamples);

            for (int seg = 0; seg < segCount; seg++)
            {
                Vector3 p0 = waypoints[Mathf.Max(0, seg - 1)];
                Vector3 p1 = waypoints[seg];
                Vector3 p2 = waypoints[seg + 1];
                Vector3 p3 = waypoints[Mathf.Min(waypoints.Length - 1, seg + 2)];

                int startStep = seg == 0 ? 0 : 1;
                for (int s = startStep; s <= samplesPerSegment; s++)
                {
                    float t = s / (float)samplesPerSegment;
                    Vector3 pt = CatmullRom(p0, p1, p2, p3, t);
                    pt.y = 0f;
                    spine.Add(pt);
                }
            }

            int n = spine.Count;
            float halfW = roadWidth * 0.5f;
            float fullWidth = roadWidth + vergeWidth * 2f;

            // Compute cumulative arc length
            float[] arcDist = new float[n];
            for (int i = 1; i < n; i++)
            {
                arcDist[i] = arcDist[i - 1] + Vector3.Distance(spine[i - 1], spine[i]);
            }
            float totalLen = Mathf.Max(0.01f, arcDist[n - 1]);

            Vector3[] verts = new Vector3[n * 5];
            Vector2[] uvs = new Vector2[n * 5];
            int[] tris = new int[(n - 1) * 4 * 6];

            for (int i = 0; i < n; i++)
            {
                Vector3 tangent;
                if (i == 0) tangent = spine[1] - spine[0];
                else if (i == n - 1) tangent = spine[n - 1] - spine[n - 2];
                else tangent = spine[i + 1] - spine[i - 1];

                tangent.y = 0f;
                if (tangent.sqrMagnitude < 0.0001f) tangent = Vector3.forward;
                tangent.Normalize();

                Vector3 right = new Vector3(tangent.z, 0f, -tangent.x);

                // Smoothly taper height at start/end so terminals sink cleanly without seams
                float dStart = arcDist[i];
                float dEnd = totalLen - dStart;
                float endBlend = Mathf.Clamp01(Mathf.Min(dStart, dEnd) / 0.65f);
                float localCrown = Mathf.Lerp(-0.010f, crownHeight, endBlend);
                float localShoulder = Mathf.Lerp(-0.012f, crownHeight * 0.72f, endBlend);

                Vector3 c = spine[i];
                int row = i * 5;
                verts[row + 0] = c - right * (halfW + vergeWidth) + Vector3.up * -0.016f;
                verts[row + 1] = c - right * halfW + Vector3.up * localShoulder;
                verts[row + 2] = c + Vector3.up * localCrown;
                verts[row + 3] = c + right * halfW + Vector3.up * localShoulder;
                verts[row + 4] = c + right * (halfW + vergeWidth) + Vector3.up * -0.016f;

                float vCoord = arcDist[i] / Mathf.Max(1f, fullWidth * 0.85f);
                uvs[row + 0] = new Vector2(0.00f, vCoord);
                uvs[row + 1] = new Vector2(0.16f, vCoord);
                uvs[row + 2] = new Vector2(0.50f, vCoord);
                uvs[row + 3] = new Vector2(0.84f, vCoord);
                uvs[row + 4] = new Vector2(1.00f, vCoord);
            }

            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int r0 = i * 5;
                int r1 = (i + 1) * 5;
                for (int q = 0; q < 4; q++)
                {
                    int bl = r0 + q;
                    int br = r0 + q + 1;
                    int tl = r1 + q;
                    int tr = r1 + q + 1;

                    // Clockwise winding from above (bl -> tl -> tr, bl -> tr -> br) gives +Y normal
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "M_RoadRibbon" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a crisp split-triangle 4-sided pitched pyramid spire roof with slight overhang eaves.
        /// </summary>
        public static Mesh CreatePyramidRoofMesh(float baseWidth, float baseDepth, float height, float overhang = 0.18f)
        {
            string key = $"pyr:{baseWidth:F2}:{baseDepth:F2}:{height:F2}:{overhang:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float hw = baseWidth * 0.5f + overhang;
            float hd = baseDepth * 0.5f + overhang;
            Vector3 apex = new Vector3(0f, height, 0f);
            Vector3 fl = new Vector3(-hw, 0f, -hd);
            Vector3 fr = new Vector3(hw, 0f, -hd);
            Vector3 br = new Vector3(hw, 0f, hd);
            Vector3 bl = new Vector3(-hw, 0f, hd);

            // 4 side slopes + bottom cap (6 tris)
            Vector3[] verts =
            {
                // Front (-Z)
                fl, apex, fr,
                // Right (+X)
                fr, apex, br,
                // Back (+Z)
                br, apex, bl,
                // Left (-X)
                bl, apex, fl,
                // Bottom
                fl, fr, br,
                fl, br, bl
            };

            Vector2[] uvs =
            {
                new Vector2(0f, 0f), new Vector2(0.5f, 1.2f), new Vector2(1.2f, 0f),
                new Vector2(0f, 0f), new Vector2(0.5f, 1.2f), new Vector2(1.2f, 0f),
                new Vector2(0f, 0f), new Vector2(0.5f, 1.2f), new Vector2(1.2f, 0f),
                new Vector2(0f, 0f), new Vector2(0.5f, 1.2f), new Vector2(1.2f, 0f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };

            int[] tris = new int[verts.Length];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;

            Mesh mesh = new Mesh { name = "M_PyramidRoof" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a clean hollow flat ring mesh (replacing solid cylinder marker pucks).
        /// </summary>
        public static Mesh CreateHollowRingMesh(float innerRadius, float outerRadius, float height = 0.045f, int segments = 28)
        {
            string key = $"ring:{innerRadius:F2}:{outerRadius:F2}:{height:F3}:{segments}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            segments = Mathf.Max(12, segments);
            Vector3[] verts = new Vector3[segments * 2];
            Vector2[] uvs = new Vector2[segments * 2];
            int[] tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float theta = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(theta);
                float sin = Mathf.Sin(theta);
                verts[i * 2] = new Vector3(cos * innerRadius, height, sin * innerRadius);
                verts[i * 2 + 1] = new Vector3(cos * outerRadius, height, sin * outerRadius);
                float u = i / (float)segments;
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int in0 = i * 2;
                int out0 = i * 2 + 1;
                int in1 = next * 2;
                int out1 = next * 2 + 1;

                tris[ti++] = in0; tris[ti++] = in1; tris[ti++] = out1;
                tris[ti++] = in0; tris[ti++] = out1; tris[ti++] = out0;
            }

            Mesh mesh = new Mesh { name = "M_HollowRing" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t;
            float t3 = t2 * t;
            return 0.5f * (
                2f * p1 +
                (-p0 + p2) * t +
                (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 +
                (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        private static int GetMidPoint(int p1, int p2, List<Vector3> verts, Dictionary<long, int> cache)
        {
            long smaller = Mathf.Min(p1, p2);
            long larger = Mathf.Max(p1, p2);
            long key = (smaller << 32) + larger;
            if (cache.TryGetValue(key, out int idx)) return idx;

            Vector3 mid = ((verts[p1] + verts[p2]) * 0.5f).normalized;
            idx = verts.Count;
            verts.Add(mid);
            cache[key] = idx;
            return idx;
        }

        private static Vector2 TriplanarUv(Vector3 pos, float ax, float ay, float az, float scale)
        {
            if (ay >= ax && ay >= az) return new Vector2(pos.x * scale, pos.z * scale);
            if (ax >= az) return new Vector2(pos.z * scale, pos.y * scale);
            return new Vector2(pos.x * scale, pos.y * scale);
        }

        private static float HashFloat(int seed, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 747796405u + (uint)salt * 2891336453u + 277803737u;
                h = ((h >> ((int)(h >> 28) + 4)) ^ h) * 277803737u;
                h ^= h >> 22;
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        private static float HashSigned(int seed, int salt) => HashFloat(seed, salt) * 2f - 1f;
    }
}
