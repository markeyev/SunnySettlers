using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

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
                float v = (i / (float)segments) * 14f;
                uvs[i * 2] = new Vector2(0f, v);
                uvs[i * 2 + 1] = new Vector2(1f, v);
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

        /// <summary>
        /// Builds a tapered, slightly curving tree trunk with flared buttress roots below y=0.
        /// </summary>
        public static Mesh CreateTaperedTrunkMesh(
            int seed,
            float baseRadius,
            float topRadius,
            float height,
            int radialSegs = 8,
            int heightSegs = 5,
            float bend = 0.14f,
            float rootFlare = 1.55f)
        {
            string key = $"trunk:{seed}:{baseRadius:F2}:{topRadius:F2}:{height:F2}:{radialSegs}:{heightSegs}:{bend:F2}:{rootFlare:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            radialSegs = Mathf.Max(5, radialSegs);
            heightSegs = Mathf.Max(2, heightSegs);

            float bendAngle = HashFloat(seed, 1) * Mathf.PI * 2f;
            float rootPhase = HashFloat(seed, 2) * Mathf.PI * 2f;
            Vector3 bendDir = new Vector3(Mathf.Cos(bendAngle), 0f, Mathf.Sin(bendAngle));

            int ringVerts = radialSegs + 1;
            int totalVerts = (heightSegs + 1) * ringVerts + 1; // +1 top cap center
            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];
            List<int> tris = new List<int>(heightSegs * radialSegs * 6 + radialSegs * 3);

            for (int hs = 0; hs <= heightSegs; hs++)
            {
                float t = hs / (float)heightSegs;
                float y = Mathf.Lerp(-0.08f, height, t);
                float baseR = Mathf.Lerp(baseRadius, topRadius, Mathf.Pow(t, 0.88f));
                float flareT = Mathf.Pow(1f - t, 3.2f);
                Vector3 center = bendDir * (bend * t * t);

                for (int rs = 0; rs <= radialSegs; rs++)
                {
                    float u = rs / (float)radialSegs;
                    float theta = u * Mathf.PI * 2f;
                    float rootRib = 1f + (rootFlare - 1f) * flareT * (0.65f + 0.35f * Mathf.Cos(4f * theta + rootPhase));
                    float r = baseR * rootRib;

                    int idx = hs * ringVerts + rs;
                    verts[idx] = center + new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r);
                    uvs[idx] = new Vector2(u * 2f, t * height * 0.85f);
                }
            }

            Vector3 topCenter = bendDir * bend + Vector3.up * height;
            int topCenterIdx = totalVerts - 1;
            verts[topCenterIdx] = topCenter;
            uvs[topCenterIdx] = new Vector2(0.5f, height * 0.85f);

            for (int hs = 0; hs < heightSegs; hs++)
            {
                int row0 = hs * ringVerts;
                int row1 = (hs + 1) * ringVerts;
                for (int rs = 0; rs < radialSegs; rs++)
                {
                    int v00 = row0 + rs;
                    int v10 = row0 + rs + 1;
                    int v01 = row1 + rs;
                    int v11 = row1 + rs + 1;

                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
                }
            }

            int topRow = heightSegs * ringVerts;
            for (int rs = 0; rs < radialSegs; rs++)
            {
                tris.Add(topCenterIdx); tris.Add(topRow + rs + 1); tris.Add(topRow + rs);
            }

            Mesh mesh = new Mesh { name = $"M_Trunk_{seed}" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a clean 6-sided tapered wooden branch extending from (0,0,0) along +Y.
        /// </summary>
        public static Mesh CreateBranchMesh(float baseRadius, float tipRadius, float length, int radialSegs = 6)
        {
            string key = $"branch:{baseRadius:F2}:{tipRadius:F2}:{length:F2}:{radialSegs}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            radialSegs = Mathf.Max(5, radialSegs);
            int ringVerts = radialSegs + 1;
            Vector3[] verts = new Vector3[ringVerts * 2 + 1];
            Vector2[] uvs = new Vector2[ringVerts * 2 + 1];
            List<int> tris = new List<int>(radialSegs * 9);

            for (int rs = 0; rs <= radialSegs; rs++)
            {
                float u = rs / (float)radialSegs;
                float theta = u * Mathf.PI * 2f;
                float c = Mathf.Cos(theta);
                float s = Mathf.Sin(theta);
                verts[rs] = new Vector3(c * baseRadius, -0.02f, s * baseRadius);
                verts[ringVerts + rs] = new Vector3(c * tipRadius, length, s * tipRadius);
                uvs[rs] = new Vector2(u, 0f);
                uvs[ringVerts + rs] = new Vector2(u, length);
            }
            int tipCenterIdx = verts.Length - 1;
            verts[tipCenterIdx] = new Vector3(0f, length, 0f);
            uvs[tipCenterIdx] = new Vector2(0.5f, length);

            for (int rs = 0; rs < radialSegs; rs++)
            {
                int v00 = rs;
                int v10 = rs + 1;
                int v01 = ringVerts + rs;
                int v11 = ringVerts + rs + 1;
                tris.Add(v00); tris.Add(v01); tris.Add(v11);
                tris.Add(v00); tris.Add(v11); tris.Add(v10);
                tris.Add(tipCenterIdx); tris.Add(v11); tris.Add(v01);
            }

            Mesh mesh = new Mesh { name = "M_Branch" };
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a sculpted drooping multi-frond pine bough tier with faceted normals and closed underside.
        /// </summary>
        public static Mesh CreatePineBoughTierMesh(int seed, float radius, float height, int lobes = 9, float droop = 0.22f)
        {
            string key = $"pine:{seed}:{radius:F2}:{height:F2}:{lobes}:{droop:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            lobes = Mathf.Max(6, lobes);
            int rimCount = lobes * 2;
            float phase = HashFloat(seed, 5) * Mathf.PI * 2f;

            Vector3 topApex = new Vector3(0f, height, 0f);
            Vector3 botCenter = new Vector3(0f, -0.04f, 0f);
            Vector3[] midRing = new Vector3[rimCount];
            Vector3[] outerRing = new Vector3[rimCount];

            for (int i = 0; i < rimCount; i++)
            {
                float theta = (i / (float)rimCount) * Mathf.PI * 2f + phase;
                bool isTip = (i % 2) == 0;
                float rJitter = 1f + HashSigned(seed, 30 + i) * 0.12f;
                float outerR = radius * (isTip ? 1.12f : 0.72f) * rJitter;
                float outerY = isTip ? -droop * (0.85f + HashFloat(seed, 60 + i) * 0.3f) : 0.05f;
                float midR = radius * (isTip ? 0.56f : 0.42f);
                float midY = height * (isTip ? 0.48f : 0.54f);

                float c = Mathf.Cos(theta);
                float s = Mathf.Sin(theta);
                midRing[i] = new Vector3(c * midR, midY, s * midR);
                outerRing[i] = new Vector3(c * outerR, outerY, s * outerR);
            }

            List<Vector3> verts = new List<Vector3>(rimCount * 12);
            List<Vector2> uvs = new List<Vector2>(rimCount * 12);

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(a.x * 0.6f + 0.5f, a.z * 0.6f + a.y * 0.4f));
                uvs.Add(new Vector2(b.x * 0.6f + 0.5f, b.z * 0.6f + b.y * 0.4f));
                uvs.Add(new Vector2(c.x * 0.6f + 0.5f, c.z * 0.6f + c.y * 0.4f));
            }

            for (int i = 0; i < rimCount; i++)
            {
                int next = (i + 1) % rimCount;
                // Upper cone (mid -> apex)
                AddTri(midRing[i], topApex, midRing[next]);
                // Lower flared fronds (outer -> mid)
                AddTri(outerRing[i], midRing[i], midRing[next]);
                AddTri(outerRing[i], midRing[next], outerRing[next]);
                // Enclosed bottom
                AddTri(botCenter, outerRing[i], outerRing[next]);
            }

            int[] tris = new int[verts.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;

            Mesh mesh = new Mesh { name = $"M_PineTier_{seed}" };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris;
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds an asymmetric multi-lobed broadleaf foliage cluster with crisp faceted normals.
        /// </summary>
        public static Mesh CreateCanopyClusterMesh(int seed, float rx, float ry, float rz, float lumpiness = 0.24f)
        {
            string key = $"canopy:{seed}:{rx:F2}:{ry:F2}:{rz:F2}:{lumpiness:F2}";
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

            Vector3[] displaced = new Vector3[unitVerts.Count];
            for (int i = 0; i < unitVerts.Count; i++)
            {
                Vector3 d = unitVerts[i];
                float billow =
                    Mathf.Sin(d.x * 3.2f + p1) * Mathf.Cos(d.z * 3.4f + p2) * 0.55f +
                    Mathf.Sin(d.y * 3.8f + d.x * 2.3f + p3) * 0.35f +
                    HashSigned(seed, 80 + i) * 0.20f;

                Vector3 p = d * (1f + billow * lumpiness);
                float yScale = p.y < 0f ? ry * 0.72f : ry;
                displaced[i] = new Vector3(p.x * rx, p.y * yScale, p.z * rz);
            }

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
                float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
                flatUvs[i] = TriplanarUv(v0, ax, ay, az, 0.7f);
                flatUvs[i + 1] = TriplanarUv(v1, ax, ay, az, 0.7f);
                flatUvs[i + 2] = TriplanarUv(v2, ax, ay, az, 0.7f);

                flatTris[i] = i;
                flatTris[i + 1] = i + 1;
                flatTris[i + 2] = i + 2;
            }

            Mesh mesh = new Mesh { name = $"M_Canopy_{seed}" };
            mesh.vertices = flatVerts;
            mesh.triangles = flatTris;
            mesh.uv = flatUvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a natural arched riverside reed clump of slender 3-sided prism blades.
        /// </summary>
        public static Mesh CreateReedClumpMesh(int seed, float spread = 0.34f, float height = 0.78f, int bladeCount = 7)
        {
            string key = $"reeds:{seed}:{spread:F2}:{height:F2}:{bladeCount}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            List<Vector3> verts = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> tris = new List<int>();

            for (int b = 0; b < bladeCount; b++)
            {
                float ang = (b / (float)bladeCount) * Mathf.PI * 2f + HashFloat(seed, b) * 0.6f;
                float lean = spread * (0.55f + HashFloat(seed, 20 + b) * 0.75f);
                float bh = height * (0.72f + HashFloat(seed, 40 + b) * 0.45f);
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 side = new Vector3(-dir.z, 0f, dir.x);

                Vector3 root = dir * (spread * 0.25f) + Vector3.up * -0.02f;
                Vector3 mid = root + dir * (lean * 0.42f) + Vector3.up * (bh * 0.56f);
                Vector3 tip = root + dir * lean + Vector3.up * bh;

                float bwBase = 0.042f;
                float bwMid = 0.028f;
                int baseIdx = verts.Count;

                // Front-back triangular prism so blades read cleanly from every camera angle
                Vector3 bL = root - side * bwBase;
                Vector3 bR = root + side * bwBase;
                Vector3 bBk = root - dir * bwBase;
                Vector3 mL = mid - side * bwMid;
                Vector3 mR = mid + side * bwMid;
                Vector3 mBk = mid - dir * bwMid;

                verts.Add(bL); verts.Add(bR); verts.Add(bBk);
                verts.Add(mL); verts.Add(mR); verts.Add(mBk);
                verts.Add(tip);

                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(0.5f, 0f));
                uvs.Add(new Vector2(0f, 0.55f)); uvs.Add(new Vector2(1f, 0.55f)); uvs.Add(new Vector2(0.5f, 0.55f));
                uvs.Add(new Vector2(0.5f, 1f));

                // Lower quad strips
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 3); tris.Add(baseIdx + 4);
                tris.Add(baseIdx + 0); tris.Add(baseIdx + 4); tris.Add(baseIdx + 1);

                tris.Add(baseIdx + 1); tris.Add(baseIdx + 4); tris.Add(baseIdx + 5);
                tris.Add(baseIdx + 1); tris.Add(baseIdx + 5); tris.Add(baseIdx + 2);

                tris.Add(baseIdx + 2); tris.Add(baseIdx + 5); tris.Add(baseIdx + 3);
                tris.Add(baseIdx + 2); tris.Add(baseIdx + 3); tris.Add(baseIdx + 0);

                // Taper to tip
                tris.Add(baseIdx + 3); tris.Add(baseIdx + 6); tris.Add(baseIdx + 4);
                tris.Add(baseIdx + 4); tris.Add(baseIdx + 6); tris.Add(baseIdx + 5);
                tris.Add(baseIdx + 5); tris.Add(baseIdx + 6); tris.Add(baseIdx + 3);
            }

            Mesh mesh = new Mesh { name = $"M_Reeds_{seed}" };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a continuous opaque sandy riverbank & stony riverbed channel along centerline.
        /// </summary>
        public static Mesh CreateRiverChannelMesh(
            Vector3[] centerline,
            float bankOuterHalfW,
            float bankCrestHalfW,
            float channelHalfW,
            float bankHeight = 0.026f,
            float bedDepth = -0.04f)
        {
            int n = centerline.Length;
            float[] arcDist = ComputeArcDistances(centerline);

            Vector3[] verts = new Vector3[n * 7];
            Vector2[] uvs = new Vector2[n * 7];
            int[] tris = new int[(n - 1) * 6 * 6];

            for (int i = 0; i < n; i++)
            {
                Vector3 right = ComputeRibbonRight(centerline, i);
                Vector3 c = centerline[i];
                int row = i * 7;

                verts[row + 0] = c - right * bankOuterHalfW + Vector3.up * -0.020f;
                verts[row + 1] = c - right * bankCrestHalfW + Vector3.up * bankHeight;
                verts[row + 2] = c - right * channelHalfW + Vector3.up * 0.004f;
                verts[row + 3] = c + Vector3.up * bedDepth;
                verts[row + 4] = c + right * channelHalfW + Vector3.up * 0.004f;
                verts[row + 5] = c + right * bankCrestHalfW + Vector3.up * bankHeight;
                verts[row + 6] = c + right * bankOuterHalfW + Vector3.up * -0.020f;

                float vCoord = arcDist[i] * 0.20f;
                uvs[row + 0] = new Vector2(0.00f, vCoord);
                uvs[row + 1] = new Vector2(0.16f, vCoord);
                uvs[row + 2] = new Vector2(0.30f, vCoord);
                uvs[row + 3] = new Vector2(0.50f, vCoord);
                uvs[row + 4] = new Vector2(0.70f, vCoord);
                uvs[row + 5] = new Vector2(0.84f, vCoord);
                uvs[row + 6] = new Vector2(1.00f, vCoord);
            }

            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int r0 = i * 7;
                int r1 = (i + 1) * 7;
                for (int q = 0; q < 6; q++)
                {
                    int bl = r0 + q, br = r0 + q + 1;
                    int tl = r1 + q, tr = r1 + q + 1;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "M_RiverChannel" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a continuous translucent river surface ribbon whose UVs scroll smoothly downstream,
        /// with optional per-station width multipliers for flaring estuaries at river mouths.
        /// </summary>
        public static Mesh CreateRiverWaterMesh(
            Vector3[] centerline,
            float waterHalfW,
            float centerY = 0.048f,
            float edgeY = 0.015f,
            float uvLengthScale = 0.18f,
            float[] widthScales = null)
        {
            int n = centerline.Length;
            float[] arcDist = ComputeArcDistances(centerline);

            Vector3[] verts = new Vector3[n * 5];
            Vector2[] uvs = new Vector2[n * 5];
            int[] tris = new int[(n - 1) * 4 * 6];

            for (int i = 0; i < n; i++)
            {
                Vector3 right = ComputeRibbonRight(centerline, i);
                Vector3 c = centerline[i];
                float halfW = waterHalfW * (widthScales != null && i < widthScales.Length ? widthScales[i] : 1f);
                int row = i * 5;

                verts[row + 0] = c - right * halfW + Vector3.up * edgeY;
                verts[row + 1] = c - right * (halfW * 0.55f) + Vector3.up * (centerY * 0.88f);
                verts[row + 2] = c + Vector3.up * centerY;
                verts[row + 3] = c + right * (halfW * 0.55f) + Vector3.up * (centerY * 0.88f);
                verts[row + 4] = c + right * halfW + Vector3.up * edgeY;

                float vCoord = arcDist[i] * uvLengthScale;
                uvs[row + 0] = new Vector2(0.00f, vCoord);
                uvs[row + 1] = new Vector2(0.22f, vCoord);
                uvs[row + 2] = new Vector2(0.50f, vCoord);
                uvs[row + 3] = new Vector2(0.78f, vCoord);
                uvs[row + 4] = new Vector2(1.00f, vCoord);
            }

            int ti = 0;
            for (int i = 0; i < n - 1; i++)
            {
                int r0 = i * 5;
                int r1 = (i + 1) * 5;
                for (int q = 0; q < 4; q++)
                {
                    int bl = r0 + q, br = r0 + q + 1;
                    int tl = r1 + q, tr = r1 + q + 1;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "M_RiverSurface" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a clean subdivided horizontal water surface grid centered at (0,0,0).
        /// </summary>
        public static Mesh CreateWaterPlaneMesh(float sizeX, float sizeZ, int segX, int segZ, float uvTiles)
        {
            string key = $"wplane:{sizeX:F1}:{sizeZ:F1}:{segX}:{segZ}:{uvTiles:F1}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            segX = Mathf.Max(1, segX);
            segZ = Mathf.Max(1, segZ);
            int cols = segX + 1;
            int rows = segZ + 1;
            Vector3[] verts = new Vector3[cols * rows];
            Vector2[] uvs = new Vector2[cols * rows];
            int[] tris = new int[segX * segZ * 6];

            for (int iz = 0; iz <= segZ; iz++)
            {
                float tz = iz / (float)segZ;
                float z = (tz - 0.5f) * sizeZ;
                for (int ix = 0; ix <= segX; ix++)
                {
                    float tx = ix / (float)segX;
                    float x = (tx - 0.5f) * sizeX;
                    int idx = iz * cols + ix;
                    verts[idx] = new Vector3(x, 0f, z);
                    uvs[idx] = new Vector2(tx * uvTiles, tz * uvTiles);
                }
            }

            int ti = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int bl = iz * cols + ix;
                    int br = bl + 1;
                    int tl = (iz + 1) * cols + ix;
                    int tr = tl + 1;
                    tris[ti++] = bl; tris[ti++] = tl; tris[ti++] = tr;
                    tris[ti++] = bl; tris[ti++] = tr; tris[ti++] = br;
                }
            }

            Mesh mesh = new Mesh { name = "M_WaterPlane" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a continuous organic rounded-square shoreline surf foam ribbon around +/-halfExtent.
        /// </summary>
        public static Mesh CreateCoastalFoamMesh(float halfExtent, float bandWidth, float height = 0.02f, int segsPerSide = 28)
        {
            string key = $"foam:{halfExtent:F1}:{bandWidth:F2}:{height:F3}:{segsPerSide}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            int totalPts = segsPerSide * 4;
            Vector3[] loop = new Vector3[totalPts];
            int idx = 0;

            // Traverse CCW around island perimeter in XZ so outward right = (tangent.z, 0, -tangent.x)
            for (int i = 0; i < segsPerSide; i++)
            {
                float t = i / (float)segsPerSide;
                float z = Mathf.Lerp(-halfExtent, halfExtent, t);
                loop[idx++] = new Vector3(halfExtent + Mathf.Sin(t * Mathf.PI * 5f) * 0.45f, 0f, z);
            }
            for (int i = 0; i < segsPerSide; i++)
            {
                float t = i / (float)segsPerSide;
                float x = Mathf.Lerp(halfExtent, -halfExtent, t);
                loop[idx++] = new Vector3(x, 0f, halfExtent + Mathf.Sin(t * Mathf.PI * 5f + 1.2f) * 0.45f);
            }
            for (int i = 0; i < segsPerSide; i++)
            {
                float t = i / (float)segsPerSide;
                float z = Mathf.Lerp(halfExtent, -halfExtent, t);
                loop[idx++] = new Vector3(-halfExtent + Mathf.Sin(t * Mathf.PI * 5f + 2.4f) * 0.45f, 0f, z);
            }
            for (int i = 0; i < segsPerSide; i++)
            {
                float t = i / (float)segsPerSide;
                float x = Mathf.Lerp(-halfExtent, halfExtent, t);
                loop[idx++] = new Vector3(x, 0f, -halfExtent + Mathf.Sin(t * Mathf.PI * 5f + 3.6f) * 0.45f);
            }

            float halfBand = bandWidth * 0.5f;
            Vector3[] verts = new Vector3[(totalPts + 1) * 2];
            Vector2[] uvs = new Vector2[(totalPts + 1) * 2];
            int[] tris = new int[totalPts * 6];
            float cumDist = 0f;

            for (int i = 0; i <= totalPts; i++)
            {
                int cur = i % totalPts;
                int prev = (cur - 1 + totalPts) % totalPts;
                int next = (cur + 1) % totalPts;
                if (i > 0) cumDist += Vector3.Distance(loop[prev], loop[cur]);

                Vector3 tangent = (loop[next] - loop[prev]).normalized;
                Vector3 outward = new Vector3(tangent.z, 0f, -tangent.x);

                int row = i * 2;
                verts[row + 0] = loop[cur] - outward * halfBand + Vector3.up * height;
                verts[row + 1] = loop[cur] + outward * halfBand + Vector3.up * height;

                float vCoord = cumDist * 0.12f;
                uvs[row + 0] = new Vector2(0f, vCoord);
                uvs[row + 1] = new Vector2(1f, vCoord);
            }

            int ti = 0;
            for (int i = 0; i < totalPts; i++)
            {
                int r0 = i * 2;
                int r1 = (i + 1) * 2;
                tris[ti++] = r0; tris[ti++] = r1; tris[ti++] = r1 + 1;
                tris[ti++] = r0; tris[ti++] = r1 + 1; tris[ti++] = r0 + 1;
            }

            Mesh mesh = new Mesh { name = "M_CoastalFoam" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a continuous 3D sculpted island heightfield mesh covering meadow grass (submesh 0),
        /// elevated rocky highland grass (submesh 1), and coastal beaches/sandy banks (submesh 2).
        /// </summary>
        public static Mesh CreateOrganicIslandTerrainMesh(
            int gridRes,
            float halfSpan,
            Func<float, float> samplePlayableRadius,
            Func<float, float> sampleShoalRadius,
            Func<float, float, float> sampleHeight)
        {
            int vCountSide = gridRes + 1;
            int totalVerts = vCountSide * vCountSide;
            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];
            float[] radii = new float[totalVerts];
            float[] shoalRadii = new float[totalVerts];
            float invSpan = 1f / (halfSpan * 2f);

            for (int iz = 0; iz <= gridRes; iz++)
            {
                float tz = iz / (float)gridRes;
                float pz = Mathf.Lerp(-halfSpan, halfSpan, tz);
                for (int ix = 0; ix <= gridRes; ix++)
                {
                    float tx = ix / (float)gridRes;
                    float px = Mathf.Lerp(-halfSpan, halfSpan, tx);
                    int idx = iz * vCountSide + ix;
                    float r = Mathf.Sqrt(px * px + pz * pz);
                    float ang = r > 0.001f ? Mathf.Atan2(pz, px) : 0f;
                    float py = sampleHeight(px, pz);

                    verts[idx] = new Vector3(px, py, pz);
                    uvs[idx] = new Vector2((px + halfSpan) * invSpan, (pz + halfSpan) * invSpan);
                    radii[idx] = r;
                    shoalRadii[idx] = sampleShoalRadius(ang);
                }
            }

            var tris = new List<int>(gridRes * gridRes * 6);
            for (int iz = 0; iz < gridRes; iz++)
            {
                for (int ix = 0; ix < gridRes; ix++)
                {
                    int a = iz * vCountSide + ix;
                    int b = a + 1;
                    int c = a + vCountSide;
                    int d = c + 1;

                    float maxShoal = Mathf.Max(Mathf.Max(shoalRadii[a], shoalRadii[b]), Mathf.Max(shoalRadii[c], shoalRadii[d]));
                    float minR = Mathf.Min(Mathf.Min(radii[a], radii[b]), Mathf.Min(radii[c], radii[d]));
                    if (minR > maxShoal + 5.0f) continue;

                    tris.Add(a); tris.Add(c); tris.Add(b);
                    tris.Add(b); tris.Add(c); tris.Add(d);
                }
            }

            var mesh = new Mesh { name = "M_OrganicIslandTerrain" };
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Generates a smooth bilinearly filtered world-space terrain albedo texture blending seabed/coastal sand,
        /// riverbank pebbles, meadow grass, olive highland peaks, and rocky steep slopes with crisp micro-grain.
        /// Eliminates hard discrete submesh triangle sawtooth boundaries on curved beaches and slopes.
        /// </summary>
        public static Texture2D CreateOrganicIslandAlbedoTexture(
            int texSize,
            float halfSpan,
            Func<float, float> samplePlayableRadius,
            Func<float, float, float> sampleHeight,
            Func<float, float, float> sampleAbsRiverDist,
            int seed)
        {
            const int gRes = 160;
            int gSide = gRes + 1;
            float[] gridH = new float[gSide * gSide];
            float[] gridRiv = new float[gSide * gSide];
            float[] gridSlope = new float[gSide * gSide];
            float step = (halfSpan * 2f) / gRes;

            for (int iz = 0; iz <= gRes; iz++)
            {
                float pz = -halfSpan + iz * step;
                for (int ix = 0; ix <= gRes; ix++)
                {
                    float px = -halfSpan + ix * step;
                    int idx = iz * gSide + ix;
                    gridH[idx] = sampleHeight(px, pz);
                    gridRiv[idx] = sampleAbsRiverDist(px, pz);
                }
            }

            float invTwoStep = 1f / (2f * step);
            for (int iz = 0; iz <= gRes; iz++)
            {
                int zm = Mathf.Max(0, iz - 1);
                int zp = Mathf.Min(gRes, iz + 1);
                for (int ix = 0; ix <= gRes; ix++)
                {
                    int xm = Mathf.Max(0, ix - 1);
                    int xp = Mathf.Min(gRes, ix + 1);
                    float dx = (gridH[iz * gSide + xp] - gridH[iz * gSide + xm]) * invTwoStep;
                    float dz = (gridH[zp * gSide + ix] - gridH[zm * gSide + ix]) * invTwoStep;
                    gridSlope[iz * gSide + ix] = Mathf.Atan(Mathf.Sqrt(dx * dx + dz * dz)) * Mathf.Rad2Deg;
                }
            }

            Color colSandDry = Palette.SandCoast;
            Color colSandWet = Palette.SandCoast * 0.78f;
            Color colRiverPebble = Palette.RiverBedSand;
            Color colRiverSilt = Palette.RiverBedDark;
            Color colMeadow = Palette.MeadowGrass;
            Color colMeadowAlt = Palette.MeadowAlt;
            Color colMeadowSun = Palette.MeadowHighlight;
            Color colHighland = Palette.HighlandGrass;
            Color colSlopeRock = Color.Lerp(Palette.GraniteMoss, Palette.SandstoneWarm, 0.45f);

            var pixels = new Color32[texSize * texSize];
            float offX = HashFloat(seed, 101) * 37.3f;
            float offZ = HashFloat(seed, 102) * 41.7f;

            for (int iy = 0; iy < texSize; iy++)
            {
                float v = (iy + 0.5f) / texSize;
                float pz = Mathf.Lerp(-halfSpan, halfSpan, v);
                float fz = Mathf.Clamp(v * gRes, 0f, gRes - 0.001f);
                int z0 = (int)fz;
                float tz = fz - z0;
                int row0 = z0 * gSide;
                int row1 = (z0 + 1) * gSide;

                for (int ix = 0; ix < texSize; ix++)
                {
                    float u = (ix + 0.5f) / texSize;
                    float px = Mathf.Lerp(-halfSpan, halfSpan, u);
                    float fx = Mathf.Clamp(u * gRes, 0f, gRes - 0.001f);
                    int x0 = (int)fx;
                    float tx = fx - x0;

                    int i00 = row0 + x0;
                    int i10 = i00 + 1;
                    int i01 = row1 + x0;
                    int i11 = i01 + 1;

                    float h = Mathf.Lerp(Mathf.Lerp(gridH[i00], gridH[i10], tx), Mathf.Lerp(gridH[i01], gridH[i11], tx), tz);
                    float absRiv = Mathf.Lerp(Mathf.Lerp(gridRiv[i00], gridRiv[i10], tx), Mathf.Lerp(gridRiv[i01], gridRiv[i11], tx), tz);
                    float slope = Mathf.Lerp(Mathf.Lerp(gridSlope[i00], gridSlope[i10], tx), Mathf.Lerp(gridSlope[i01], gridSlope[i11], tx), tz);

                    float r = Mathf.Sqrt(px * px + pz * pz);
                    float ang = r > 0.001f ? Mathf.Atan2(pz, px) : 0f;
                    float playR = samplePlayableRadius(ang);

                    // Multi-scale organic warp + high-frequency micro-grain
                    float nCoarse = Mathf.Sin(px * 0.14f + offX) * Mathf.Cos(pz * 0.15f + offZ)
                                  + 0.5f * Mathf.Cos((px - pz) * 0.24f - offX);
                    float nFine = Mathf.PerlinNoise(px * 0.28f + offX, pz * 0.28f + offZ) - 0.5f;
                    float grain = (HashFloat(ix * 73856 + iy * 19349, seed) - 0.5f) * 0.045f;

                    float meadowVar = Mathf.Clamp01(0.5f + nFine * 0.85f + nCoarse * 0.18f);
                    Color meadowCol = meadowVar < 0.55f
                        ? Color.Lerp(colMeadowAlt, colMeadow, meadowVar / 0.55f)
                        : Color.Lerp(colMeadow, colMeadowSun, (meadowVar - 0.55f) / 0.45f);

                    float highT = SmoothRange(1.95f, 3.15f, h + nFine * 0.35f);
                    Color turfCol = Color.Lerp(meadowCol, colHighland, highT);

                    // Subtle earthen/mossy mineral tint on steep hillsides
                    float slopeT = SmoothRange(21f, 35f, slope + nFine * 2.5f) * 0.42f;
                    turfCol = Color.Lerp(turfCol, colSlopeRock, slopeT);

                    // Smooth organic coastal beach transition
                    float coastEdge = r + nCoarse * 0.95f + nFine * 1.15f;
                    float landFromCoast = SmoothRange(playR + 0.55f, playR - 3.65f, coastEdge)
                                        * SmoothRange(0.14f, 0.70f, h + nFine * 0.08f);

                    // Smooth riverbank sand -> pebble -> turf blend (zero hard curb lines)
                    float rivJitter = absRiv + nFine * 0.55f;
                    float landFromRiver = SmoothRange(1.95f, 4.45f, rivJitter);
                    float landMask = landFromCoast * landFromRiver;

                    float wetT = SmoothRange(-1.10f, 0.15f, h);
                    Color sandCol = Color.Lerp(colSandWet, colSandDry, wetT);
                    if (absRiv < 3.6f && r < playR + 2.5f)
                    {
                        float bedSiltT = SmoothRange(2.35f, 0.85f, absRiv);
                        Color bankTone = Color.Lerp(colSandDry, colRiverPebble, SmoothRange(3.8f, 1.9f, absRiv));
                        bankTone = Color.Lerp(bankTone, colRiverSilt, bedSiltT * 0.65f);
                        sandCol = Color.Lerp(sandCol, bankTone, SmoothRange(playR + 2.5f, playR - 2.0f, r));
                    }

                    Color finalCol = Color.Lerp(sandCol, turfCol, landMask);
                    finalCol.r = Mathf.Clamp01(finalCol.r + grain);
                    finalCol.g = Mathf.Clamp01(finalCol.g + grain);
                    finalCol.b = Mathf.Clamp01(finalCol.b + grain * 0.7f);
                    finalCol.a = 1f;
                    pixels[iy * texSize + ix] = finalCol;
                }
            }

            var tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, true)
            {
                name = "T_OrganicIslandAlbedo",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 8
            };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>
        /// Builds a continuous wavy surf-foam ring tracing the organic shoreline contour.
        /// </summary>
        public static Mesh CreateOrganicCoastalFoamMesh(Func<float, float> sampleFoamRadius, float bandWidth, float height = 0.02f, int segments = 112)
        {
            Vector3[] loop = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float ang = (i / (float)segments) * Mathf.PI * 2f;
                float wave = Mathf.Sin(ang * 14f) * 0.45f + Mathf.Cos(ang * 22f) * 0.25f;
                float r = sampleFoamRadius(ang) + wave;
                loop[i] = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            }

            float halfBand = bandWidth * 0.5f;
            Vector3[] verts = new Vector3[(segments + 1) * 2];
            Vector2[] uvs = new Vector2[(segments + 1) * 2];
            int[] tris = new int[segments * 6];
            float cumDist = 0f;

            for (int i = 0; i <= segments; i++)
            {
                int cur = i % segments;
                int prev = (cur - 1 + segments) % segments;
                int next = (cur + 1) % segments;
                if (i > 0) cumDist += Vector3.Distance(loop[prev], loop[cur]);

                Vector3 tangent = (loop[next] - loop[prev]).normalized;
                Vector3 outward = new Vector3(tangent.z, 0f, -tangent.x);

                int row = i * 2;
                verts[row + 0] = loop[cur] - outward * halfBand + Vector3.up * height;
                verts[row + 1] = loop[cur] + outward * halfBand + Vector3.up * height;

                float vCoord = cumDist * 0.12f;
                uvs[row + 0] = new Vector2(0f, vCoord);
                uvs[row + 1] = new Vector2(1f, vCoord);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int r0 = i * 2;
                int r1 = (i + 1) * 2;
                tris[ti++] = r0; tris[ti++] = r1; tris[ti++] = r1 + 1;
                tris[ti++] = r0; tris[ti++] = r1 + 1; tris[ti++] = r0 + 1;
            }

            var mesh = new Mesh { name = "M_OrganicCoastalFoam" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float[] ComputeArcDistances(Vector3[] pts)
        {
            float[] dist = new float[pts.Length];
            for (int i = 1; i < pts.Length; i++)
            {
                dist[i] = dist[i - 1] + Vector3.Distance(pts[i - 1], pts[i]);
            }
            return dist;
        }

        private static Vector3 ComputeRibbonRight(Vector3[] pts, int i)
        {
            Vector3 t = i == 0
                ? pts[1] - pts[0]
                : (i == pts.Length - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1]);
            t.y = 0f;
            if (t.sqrMagnitude < 0.0001f) t = Vector3.forward;
            t.Normalize();
            return new Vector3(t.z, 0f, -t.x);
        }

        /// <summary>
        /// Combines hundreds of arched 3D grass tufts into one batched double-sided mesh
        /// with root-to-tip UVs for rich sunlit meadows in a single draw call.
        /// </summary>
        public static Mesh CreateBatchedGrassFieldMesh(
            List<Vector3> positions,
            List<float> scales,
            List<float> yaws,
            int seed,
            int bladesPerTuft = 5)
        {
            int count = positions != null ? positions.Count : 0;
            if (count == 0) return new Mesh { name = "M_EmptyGrass" };

            int vertsPerBlade = 10; // 5 front + 5 back for clean double-sided visibility from all angles
            int totalVerts = count * bladesPerTuft * vertsPerBlade;
            int totalIndices = count * bladesPerTuft * 18; // 6 tris * 3

            Vector3[] verts = new Vector3[totalVerts];
            Vector2[] uvs = new Vector2[totalVerts];
            int[] tris = new int[totalIndices];

            int vi = 0;
            int ti = 0;

            for (int t = 0; t < count; t++)
            {
                Vector3 pos = positions[t];
                float sc = (scales != null && t < scales.Count) ? scales[t] : 1f;
                float baseYaw = (yaws != null && t < yaws.Count) ? yaws[t] : 0f;

                for (int b = 0; b < bladesPerTuft; b++)
                {
                    int salt = t * 17 + b;
                    float ang = baseYaw + (b / (float)bladesPerTuft) * Mathf.PI * 2f + HashSigned(seed, salt) * 0.42f;
                    Vector3 outDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    Vector3 sideDir = new Vector3(-outDir.z, 0f, outDir.x);

                    float bh = sc * (0.28f + HashFloat(seed, 5000 + salt) * 0.19f);
                    float bw = sc * (0.048f + HashFloat(seed, 9000 + salt) * 0.022f);
                    float lean = sc * (0.11f + HashFloat(seed, 13000 + salt) * 0.14f);
                    Vector3 rootOrigin = pos + outDir * (sc * 0.055f);

                    Vector3 vBL = rootOrigin - sideDir * bw + Vector3.up * -0.015f;
                    Vector3 vBR = rootOrigin + sideDir * bw + Vector3.up * -0.015f;
                    Vector3 vML = rootOrigin + outDir * (lean * 0.42f) - sideDir * (bw * 0.62f) + Vector3.up * (bh * 0.56f);
                    Vector3 vMR = rootOrigin + outDir * (lean * 0.42f) + sideDir * (bw * 0.62f) + Vector3.up * (bh * 0.56f);
                    Vector3 vTip = rootOrigin + outDir * lean + Vector3.up * bh;

                    Vector2 uvBL = new Vector2(0f, 0f);
                    Vector2 uvBR = new Vector2(1f, 0f);
                    Vector2 uvML = new Vector2(0f, 0.55f);
                    Vector2 uvMR = new Vector2(1f, 0.55f);
                    Vector2 uvTip = new Vector2(0.5f, 1f);

                    int f0 = vi;
                    verts[vi] = vBL; uvs[vi++] = uvBL;
                    verts[vi] = vBR; uvs[vi++] = uvBR;
                    verts[vi] = vML; uvs[vi++] = uvML;
                    verts[vi] = vMR; uvs[vi++] = uvMR;
                    verts[vi] = vTip; uvs[vi++] = uvTip;

                    // Front face winding
                    tris[ti++] = f0 + 0; tris[ti++] = f0 + 2; tris[ti++] = f0 + 3;
                    tris[ti++] = f0 + 0; tris[ti++] = f0 + 3; tris[ti++] = f0 + 1;
                    tris[ti++] = f0 + 2; tris[ti++] = f0 + 4; tris[ti++] = f0 + 3;

                    int b0 = vi;
                    verts[vi] = vBL; uvs[vi++] = uvBL;
                    verts[vi] = vBR; uvs[vi++] = uvBR;
                    verts[vi] = vML; uvs[vi++] = uvML;
                    verts[vi] = vMR; uvs[vi++] = uvMR;
                    verts[vi] = vTip; uvs[vi++] = uvTip;

                    // Back face winding for opposite-side sunlight & camera orbit
                    tris[ti++] = b0 + 0; tris[ti++] = b0 + 3; tris[ti++] = b0 + 2;
                    tris[ti++] = b0 + 0; tris[ti++] = b0 + 1; tris[ti++] = b0 + 3;
                    tris[ti++] = b0 + 2; tris[ti++] = b0 + 3; tris[ti++] = b0 + 4;
                }
            }

            Mesh mesh = new Mesh { name = $"M_BatchedGrass_{seed}" };
            if (totalVerts > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds an anatomical sculpted quadruped deer torso extending along +Z (haunches to chest/withers).
        /// </summary>
        public static Mesh CreateSculptedDeerBodyMesh()
        {
            const string key = "deer_body_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            // Profiles from rump (-Z) to brisket/chest (+Z): (z, yOffset, halfWidth, halfHeight)
            float[] zs = { -0.44f, -0.34f, -0.18f, 0.00f, 0.16f, 0.30f, 0.42f };
            float[] cys = { 0.02f, 0.03f, 0.02f, 0.00f, 0.01f, 0.03f, 0.06f };
            float[] rxs = { 0.06f, 0.15f, 0.175f, 0.155f, 0.165f, 0.16f, 0.065f };
            float[] rys = { 0.07f, 0.17f, 0.185f, 0.165f, 0.195f, 0.195f, 0.08f };

            Mesh mesh = BuildZLoftedBodyMesh("M_DeerBody", zs, cys, rxs, rys, 12);
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds an elongated sculpted deer head tapering smoothly from brow/cranium (+Z = -0.12) to snout (+Z = +0.20).
        /// </summary>
        public static Mesh CreateSculptedDeerHeadMesh()
        {
            const string key = "deer_head_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float[] zs = { -0.13f, -0.05f, 0.03f, 0.11f, 0.18f, 0.21f };
            float[] cys = { 0.01f, 0.01f, -0.01f, -0.035f, -0.05f, -0.055f };
            float[] rxs = { 0.055f, 0.088f, 0.082f, 0.056f, 0.040f, 0.024f };
            float[] rys = { 0.055f, 0.086f, 0.078f, 0.054f, 0.038f, 0.024f };

            Mesh mesh = BuildZLoftedBodyMesh("M_DeerHead", zs, cys, rxs, rys, 10);
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a gracefully curved, forked stag antler anchored at (0,0,0).
        /// </summary>
        public static Mesh CreateDeerAntlerMesh(bool leftSide)
        {
            string key = $"deer_antler:{leftSide}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float sx = leftSide ? -1f : 1f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] mainBeam =
            {
                new Vector3(0f, 0f, 0f),
                new Vector3(sx * 0.055f, 0.11f, -0.035f),
                new Vector3(sx * 0.115f, 0.22f, -0.040f),
                new Vector3(sx * 0.135f, 0.34f, 0.005f),
                new Vector3(sx * 0.110f, 0.43f, 0.045f)
            };
            AppendTaperedTube(verts, uvs, tris, mainBeam, new[] { 0.019f, 0.015f, 0.013f, 0.010f, 0.004f }, 6);

            Vector3[] browTine =
            {
                mainBeam[1],
                mainBeam[1] + new Vector3(sx * 0.015f, 0.06f, 0.075f),
                mainBeam[1] + new Vector3(sx * 0.020f, 0.11f, 0.115f)
            };
            AppendTaperedTube(verts, uvs, tris, browTine, new[] { 0.012f, 0.009f, 0.003f }, 5);

            Vector3[] upperTine =
            {
                mainBeam[2],
                mainBeam[2] + new Vector3(sx * 0.045f, 0.09f, 0.055f),
                mainBeam[2] + new Vector3(sx * 0.055f, 0.17f, 0.070f)
            };
            AppendTaperedTube(verts, uvs, tris, upperTine, new[] { 0.011f, 0.008f, 0.003f }, 5);

            Mesh mesh = new Mesh { name = $"M_Antler_{leftSide}" };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a streamlined fusiform fish body extending from tail base (-Z) to snout (+Z), with dorsal & pectoral fins.
        /// </summary>
        public static Mesh CreateFishBodyMesh(float length, float height, float width)
        {
            string key = $"fish_body:{length:F2}:{height:F2}:{width:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float hl = length * 0.5f;
            float hh = height * 0.5f;
            float hw = width * 0.5f;

            float[] zs = { -hl, -hl * 0.62f, -hl * 0.16f, hl * 0.30f, hl * 0.72f, hl };
            float[] cys = { 0f, 0f, 0.004f, 0.004f, -0.004f, -0.006f };
            float[] rxs = { hw * 0.24f, hw * 0.52f, hw * 0.90f, hw, hw * 0.64f, hw * 0.18f };
            float[] rys = { hh * 0.28f, hh * 0.58f, hh * 0.95f, hh, hh * 0.66f, hh * 0.20f };

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            AppendZLoftedRings(verts, uvs, tris, zs, cys, rxs, rys, 10);

            // Sculpted dorsal fin ridge along top back (separate front/back verts so normals don't cancel)
            Vector3 df0 = new Vector3(0f, hh * 0.85f, -hl * 0.22f);
            Vector3 df1 = new Vector3(0f, hh * 0.88f, hl * 0.16f);
            Vector3 df2 = new Vector3(0f, hh * 1.55f, -hl * 0.18f);
            Vector3 df3 = new Vector3(0f, hh * 1.40f, hl * 0.04f);
            int d0 = verts.Count;
            verts.Add(df0); uvs.Add(new Vector2(0f, 0f));
            verts.Add(df1); uvs.Add(new Vector2(1f, 0f));
            verts.Add(df2); uvs.Add(new Vector2(0.2f, 1f));
            verts.Add(df3); uvs.Add(new Vector2(0.8f, 1f));
            tris.Add(d0 + 0); tris.Add(d0 + 2); tris.Add(d0 + 3);
            tris.Add(d0 + 0); tris.Add(d0 + 3); tris.Add(d0 + 1);

            int d1 = verts.Count;
            verts.Add(df0); uvs.Add(new Vector2(0f, 0f));
            verts.Add(df1); uvs.Add(new Vector2(1f, 0f));
            verts.Add(df2); uvs.Add(new Vector2(0.2f, 1f));
            verts.Add(df3); uvs.Add(new Vector2(0.8f, 1f));
            tris.Add(d1 + 0); tris.Add(d1 + 3); tris.Add(d1 + 2);
            tris.Add(d1 + 0); tris.Add(d1 + 1); tris.Add(d1 + 3);

            // Paired pectoral fins flaring outward slightly behind head
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 rootF = new Vector3(side * hw * 0.84f, -hh * 0.25f, hl * 0.34f);
                Vector3 rootB = new Vector3(side * hw * 0.80f, -hh * 0.32f, hl * 0.12f);
                Vector3 tipF = new Vector3(side * hw * 1.68f, -hh * 0.42f, hl * 0.08f);
                Vector3 tipB = new Vector3(side * hw * 1.52f, -hh * 0.48f, -hl * 0.10f);

                int p0 = verts.Count;
                verts.Add(rootF); uvs.Add(new Vector2(0f, 0f));
                verts.Add(rootB); uvs.Add(new Vector2(1f, 0f));
                verts.Add(tipF); uvs.Add(new Vector2(0.2f, 1f));
                verts.Add(tipB); uvs.Add(new Vector2(0.8f, 1f));
                tris.Add(p0 + 0); tris.Add(p0 + 2); tris.Add(p0 + 3);
                tris.Add(p0 + 0); tris.Add(p0 + 3); tris.Add(p0 + 1);

                int p1 = verts.Count;
                verts.Add(rootF); uvs.Add(new Vector2(0f, 0f));
                verts.Add(rootB); uvs.Add(new Vector2(1f, 0f));
                verts.Add(tipF); uvs.Add(new Vector2(0.2f, 1f));
                verts.Add(tipB); uvs.Add(new Vector2(0.8f, 1f));
                tris.Add(p1 + 0); tris.Add(p1 + 3); tris.Add(p1 + 2);
                tris.Add(p1 + 0); tris.Add(p1 + 1); tris.Add(p1 + 3);
            }

            Mesh mesh = new Mesh { name = $"M_FishBody_{length:F2}" };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a forked crescent caudal tail fin pivoted at (0,0,0) and trailing along -Z for wag animation.
        /// </summary>
        public static Mesh CreateFishTailFinMesh(float size)
        {
            string key = $"fish_tail:{size:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            Vector3 baseTop = new Vector3(0f, size * 0.22f, 0f);
            Vector3 baseBot = new Vector3(0f, -size * 0.22f, 0f);
            Vector3 forkMid = new Vector3(0f, 0f, -size * 0.48f);
            Vector3 tipTop = new Vector3(0f, size * 0.62f, -size * 0.92f);
            Vector3 tipBot = new Vector3(0f, -size * 0.62f, -size * 0.92f);

            // Double-sided fin
            Vector3[] verts =
            {
                baseTop, baseBot, forkMid, tipTop, tipBot,
                baseTop, baseBot, forkMid, tipTop, tipBot
            };
            Vector2[] uvs =
            {
                new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0.6f, 0.5f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0.6f, 0.5f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            int[] tris =
            {
                0, 3, 2,  0, 2, 1,  1, 2, 4,
                5, 7, 8,  5, 6, 7,  6, 9, 7
            };

            Mesh mesh = new Mesh { name = $"M_FishTail_{size:F2}" };
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            MeshCache[key] = mesh;
            return mesh;
        }

        /// <summary>
        /// Builds a solid 3D terrain-conforming plowed earth bed with lengthwise crop furrows and
        /// a sloped outer embankment skirt embedded into the hillside so it never floats on slopes.
        /// </summary>
        public static Mesh Create3DFurrowedSoilBedMesh(
            int seed,
            float halfWidth,
            float halfDepth,
            Func<float, float, float> sampleLocalGroundY,
            int gridX = 14,
            int gridZ = 12,
            float bedRise = 0.14f,
            float furrowAmp = 0.055f,
            float skirtDepth = 0.55f)
        {
            gridX = Mathf.Max(4, gridX);
            gridZ = Mathf.Max(4, gridZ);

            int strideX = gridX + 1;
            int topVertCount = strideX * (gridZ + 1);
            int rimCount = 2 * (gridX + gridZ);
            var verts = new List<Vector3>(topVertCount + rimCount * 2);
            var uvs = new List<Vector2>(topVertCount + rimCount * 2);
            var tris = new List<int>(gridX * gridZ * 6 + rimCount * 6);

            var topPositions = new Vector3[topVertCount];
            var groundHeights = new float[topVertCount];
            var topUvs = new Vector2[topVertCount];

            for (int iz = 0; iz <= gridZ; iz++)
            {
                float v = iz / (float)gridZ;
                float szRaw = v * 2f - 1f;
                for (int ix = 0; ix <= gridX; ix++)
                {
                    float u = ix / (float)gridX;
                    float sxRaw = u * 2f - 1f;

                    float maxAbs = Mathf.Max(Mathf.Abs(sxRaw), Mathf.Abs(szRaw));
                    float sx = sxRaw;
                    float sz = szRaw;
                    if (maxAbs > 0.0001f)
                    {
                        float superR = Mathf.Pow(
                            Mathf.Pow(Mathf.Abs(sxRaw), 3.8f) + Mathf.Pow(Mathf.Abs(szRaw), 3.8f),
                            1f / 3.8f);
                        float scale = maxAbs / Mathf.Max(0.0001f, superR);
                        sx *= scale;
                        sz *= scale;
                    }

                    // Gentle deterministic organic waviness near outer rim
                    float edgeFactor = Mathf.SmoothStep(0.55f, 1.0f, maxAbs);
                    float ang = Mathf.Atan2(sz, sx);
                    float wobble = 1f + edgeFactor * (
                        Mathf.Sin(ang * 3f + seed * 0.37f) * 0.035f +
                        Mathf.Cos(ang * 5f + seed * 0.71f) * 0.025f);
                    float lx = sx * halfWidth * wobble;
                    float lz = sz * halfDepth * wobble;

                    float groundY = sampleLocalGroundY != null ? sampleLocalGroundY(lx, lz) : 0f;
                    float interiorMask = 1f - Mathf.SmoothStep(0.76f, 1.0f, maxAbs);
                    float furrowWave = Mathf.Cos(v * Mathf.PI * 12f) * furrowAmp;
                    float topY = groundY + 0.04f + interiorMask * (bedRise + furrowWave);

                    int idx = iz * strideX + ix;
                    topPositions[idx] = new Vector3(lx, topY, lz);
                    groundHeights[idx] = groundY;
                    topUvs[idx] = new Vector2(u, v);
                    verts.Add(topPositions[idx]);
                    uvs.Add(topUvs[idx]);
                }
            }

            for (int iz = 0; iz < gridZ; iz++)
            {
                for (int ix = 0; ix < gridX; ix++)
                {
                    int i00 = iz * strideX + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + strideX;
                    int i11 = i01 + 1;

                    tris.Add(i00); tris.Add(i01); tris.Add(i11);
                    tris.Add(i00); tris.Add(i11); tris.Add(i10);
                }
            }

            // Collect CCW perimeter loop so side embankment walls wrap seamlessly into terrain
            var perimeterIndices = new List<int>(rimCount);
            for (int ix = 0; ix <= gridX; ix++) perimeterIndices.Add(ix);
            for (int iz = 1; iz <= gridZ; iz++) perimeterIndices.Add(iz * strideX + gridX);
            for (int ix = gridX - 1; ix >= 0; ix--) perimeterIndices.Add(gridZ * strideX + ix);
            for (int iz = gridZ - 1; iz >= 1; iz--) perimeterIndices.Add(iz * strideX);

            int skirtStartVert = verts.Count;
            for (int k = 0; k < perimeterIndices.Count; k++)
            {
                int topIdx = perimeterIndices[k];
                Vector3 tp = topPositions[topIdx];
                Vector2 outXZ = new Vector2(tp.x, tp.z);
                outXZ = outXZ.sqrMagnitude > 0.0001f ? outXZ.normalized : Vector2.up;

                verts.Add(tp);
                uvs.Add(topUvs[topIdx]);

                Vector3 bp = new Vector3(
                    tp.x + outXZ.x * 0.28f,
                    groundHeights[topIdx] - skirtDepth,
                    tp.z + outXZ.y * 0.28f);
                verts.Add(bp);
                uvs.Add(topUvs[topIdx]);
            }

            for (int k = 0; k < perimeterIndices.Count; k++)
            {
                int next = (k + 1) % perimeterIndices.Count;
                int t0 = skirtStartVert + k * 2;
                int b0 = t0 + 1;
                int t1 = skirtStartVert + next * 2;
                int b1 = t1 + 1;

                tris.Add(t0); tris.Add(t1); tris.Add(b1);
                tris.Add(t0); tris.Add(b1); tris.Add(b0);
            }

            Mesh mesh = new Mesh { name = $"M_FurrowedSoilBed3D_{seed}" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds a batched double-sided golden wheat crop field arranged along tilled rows with fuller nodding ears.
        /// </summary>
        public static Mesh CreateBatchedWheatFieldMesh(int seed, float halfWidth, float halfDepth, int rowCount, int stalksPerRow)
        {
            return CreateBatchedWheatFieldMesh(seed, halfWidth, halfDepth, rowCount, stalksPerRow, null, 0f);
        }

        /// <summary>
        /// Builds a batched double-sided golden wheat crop field conformed onto sampled local ground heights.
        /// </summary>
        public static Mesh CreateBatchedWheatFieldMesh(
            int seed,
            float halfWidth,
            float halfDepth,
            int rowCount,
            int stalksPerRow,
            Func<float, float, float> sampleLocalGroundY,
            float baseSoilOffset = 0.14f)
        {
            string key = sampleLocalGroundY == null
                ? $"wheat:{seed}:{halfWidth:F2}:{halfDepth:F2}:{rowCount}:{stalksPerRow}:{baseSoilOffset:F3}"
                : null;
            if (key != null && MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            int clusters = rowCount * stalksPerRow * 2;
            int vertsPerStalk = 12; // 6 front + 6 back (stem + plump grain ear)
            Vector3[] verts = new Vector3[clusters * vertsPerStalk];
            Vector2[] uvs = new Vector2[clusters * vertsPerStalk];
            int[] tris = new int[clusters * 24];

            int vi = 0;
            int ti = 0;

            for (int r = 0; r < rowCount; r++)
            {
                float zBase = Mathf.Lerp(-halfDepth, halfDepth, (r + 0.5f) / rowCount);
                for (int c = 0; c < stalksPerRow; c++)
                {
                    float xBase = Mathf.Lerp(-halfWidth, halfWidth, (c + 0.5f) / stalksPerRow);
                    for (int sub = 0; sub < 2; sub++)
                    {
                        int salt = r * 73 + c * 19 + sub * 7;
                        float px = xBase + HashSigned(seed, salt + 1) * 0.24f;
                        float pz = zBase + HashSigned(seed, salt + 2) * 0.16f;
                        float py = (sampleLocalGroundY != null ? sampleLocalGroundY(px, pz) : 0f) + baseSoilOffset;
                        Vector3 pos = new Vector3(px, py, pz);

                        float yaw = HashFloat(seed, salt + 3) * Mathf.PI * 2f;
                        Vector3 leanDir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                        Vector3 sideDir = new Vector3(-leanDir.z, 0f, leanDir.x);

                        float stalkH = 0.62f + HashFloat(seed, salt + 4) * 0.22f;
                        float earStart = stalkH * 0.66f;
                        float lean = 0.10f + HashFloat(seed, salt + 5) * 0.10f;
                        float stemW = 0.032f;
                        float earW = 0.068f;

                        Vector3 vBL = pos - sideDir * stemW;
                        Vector3 vBR = pos + sideDir * stemW;
                        Vector3 vML = pos + leanDir * (lean * 0.45f) - sideDir * earW + Vector3.up * earStart;
                        Vector3 vMR = pos + leanDir * (lean * 0.45f) + sideDir * earW + Vector3.up * earStart;
                        Vector3 vTip = pos + leanDir * lean + Vector3.up * stalkH;
                        Vector3 vAwns = pos + leanDir * (lean * 1.18f) + Vector3.up * (stalkH + 0.08f);

                        Vector2 uvBL = new Vector2(0f, 0f), uvBR = new Vector2(1f, 0f);
                        Vector2 uvML = new Vector2(0f, 0.58f), uvMR = new Vector2(1f, 0.58f);
                        Vector2 uvTip = new Vector2(0.5f, 0.94f), uvAwns = new Vector2(0.5f, 1.0f);

                        int f0 = vi;
                        verts[vi] = vBL; uvs[vi++] = uvBL;
                        verts[vi] = vBR; uvs[vi++] = uvBR;
                        verts[vi] = vML; uvs[vi++] = uvML;
                        verts[vi] = vMR; uvs[vi++] = uvMR;
                        verts[vi] = vTip; uvs[vi++] = uvTip;
                        verts[vi] = vAwns; uvs[vi++] = uvAwns;

                        tris[ti++] = f0 + 0; tris[ti++] = f0 + 2; tris[ti++] = f0 + 3;
                        tris[ti++] = f0 + 0; tris[ti++] = f0 + 3; tris[ti++] = f0 + 1;
                        tris[ti++] = f0 + 2; tris[ti++] = f0 + 4; tris[ti++] = f0 + 3;
                        tris[ti++] = f0 + 4; tris[ti++] = f0 + 5; tris[ti++] = f0 + 3;

                        int b0 = vi;
                        verts[vi] = vBL; uvs[vi++] = uvBL;
                        verts[vi] = vBR; uvs[vi++] = uvBR;
                        verts[vi] = vML; uvs[vi++] = uvML;
                        verts[vi] = vMR; uvs[vi++] = uvMR;
                        verts[vi] = vTip; uvs[vi++] = uvTip;
                        verts[vi] = vAwns; uvs[vi++] = uvAwns;

                        tris[ti++] = b0 + 0; tris[ti++] = b0 + 3; tris[ti++] = b0 + 2;
                        tris[ti++] = b0 + 0; tris[ti++] = b0 + 1; tris[ti++] = b0 + 3;
                        tris[ti++] = b0 + 2; tris[ti++] = b0 + 3; tris[ti++] = b0 + 4;
                        tris[ti++] = b0 + 4; tris[ti++] = b0 + 3; tris[ti++] = b0 + 5;
                    }
                }
            }

            Mesh mesh = new Mesh { name = $"M_BatchedWheat_{seed}" };
            if (verts.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.triangles = tris;
            mesh.uv = uvs;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (key != null) MeshCache[key] = mesh;
            return mesh;
        }

        private static Mesh BuildZLoftedBodyMesh(string meshName, float[] zs, float[] cys, float[] rxs, float[] rys, int radialSegs)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            AppendZLoftedRings(verts, uvs, tris, zs, cys, rxs, rys, radialSegs);
            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = verts.ToArray();
            mesh.triangles = tris.ToArray();
            mesh.uv = uvs.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AppendZLoftedRings(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            float[] zs,
            float[] cys,
            float[] rxs,
            float[] rys,
            int radialSegs)
        {
            int startVert = verts.Count;
            int rings = zs.Length;
            int ringVerts = radialSegs + 1;
            float zMin = zs[0];
            float zSpan = Mathf.Max(0.01f, zs[rings - 1] - zMin);

            for (int r = 0; r < rings; r++)
            {
                float vCoord = (zs[r] - zMin) / zSpan;
                for (int s = 0; s <= radialSegs; s++)
                {
                    float uCoord = s / (float)radialSegs;
                    float theta = uCoord * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(theta) * rxs[r], cys[r] + Mathf.Sin(theta) * rys[r], zs[r]));
                    uvs.Add(new Vector2(uCoord, vCoord));
                }
            }

            int backCenter = verts.Count;
            verts.Add(new Vector3(0f, cys[0], zs[0]));
            uvs.Add(new Vector2(0.5f, 0f));

            int frontCenter = verts.Count;
            verts.Add(new Vector3(0f, cys[rings - 1], zs[rings - 1]));
            uvs.Add(new Vector2(0.5f, 1f));

            for (int r = 0; r < rings - 1; r++)
            {
                int row0 = startVert + r * ringVerts;
                int row1 = startVert + (r + 1) * ringVerts;
                for (int s = 0; s < radialSegs; s++)
                {
                    int v00 = row0 + s, v10 = row0 + s + 1;
                    int v01 = row1 + s, v11 = row1 + s + 1;
                    // Outward normals along +Z axis in left-handed Unity space
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                }
            }

            int frontRow = startVert + (rings - 1) * ringVerts;
            for (int s = 0; s < radialSegs; s++)
            {
                tris.Add(backCenter); tris.Add(startVert + s + 1); tris.Add(startVert + s);
                tris.Add(frontCenter); tris.Add(frontRow + s); tris.Add(frontRow + s + 1);
            }
        }

        private static void AppendTaperedTube(
            List<Vector3> verts,
            List<Vector2> uvs,
            List<int> tris,
            Vector3[] points,
            float[] radii,
            int radialSegs)
        {
            int startVert = verts.Count;
            int count = points.Length;
            int ringVerts = radialSegs + 1;

            for (int i = 0; i < count; i++)
            {
                Vector3 fwd = i == 0 ? points[1] - points[0] : (i == count - 1 ? points[i] - points[i - 1] : points[i + 1] - points[i - 1]);
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.up;
                fwd.Normalize();
                Vector3 refUp = Mathf.Abs(Vector3.Dot(fwd, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                Vector3 sideA = Vector3.Cross(fwd, refUp).normalized;
                Vector3 sideB = Vector3.Cross(fwd, sideA).normalized;

                float vCoord = i / (float)Mathf.Max(1, count - 1);
                for (int s = 0; s <= radialSegs; s++)
                {
                    float uCoord = s / (float)radialSegs;
                    float theta = uCoord * Mathf.PI * 2f;
                    Vector3 offset = (sideA * Mathf.Cos(theta) + sideB * Mathf.Sin(theta)) * radii[i];
                    verts.Add(points[i] + offset);
                    uvs.Add(new Vector2(uCoord, vCoord));
                }
            }

            int startCenter = verts.Count;
            verts.Add(points[0]);
            uvs.Add(new Vector2(0.5f, 0f));

            int endCenter = verts.Count;
            verts.Add(points[count - 1]);
            uvs.Add(new Vector2(0.5f, 1f));

            for (int i = 0; i < count - 1; i++)
            {
                int row0 = startVert + i * ringVerts;
                int row1 = startVert + (i + 1) * ringVerts;
                for (int s = 0; s < radialSegs; s++)
                {
                    int v00 = row0 + s, v10 = row0 + s + 1;
                    int v01 = row1 + s, v11 = row1 + s + 1;
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                }
            }

            int endRow = startVert + (count - 1) * ringVerts;
            for (int s = 0; s < radialSegs; s++)
            {
                tris.Add(startCenter); tris.Add(startVert + s + 1); tris.Add(startVert + s);
                tris.Add(endCenter); tris.Add(endRow + s); tris.Add(endRow + s + 1);
            }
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

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float denom = edge1 - edge0;
            if (Mathf.Abs(denom) < 1e-5f) return x >= edge1 ? 1f : 0f;
            float t = Mathf.Clamp01((x - edge0) / denom);
            return t * t * (3f - 2f * t);
        }

        private static float HashSigned(int seed, int salt) => HashFloat(seed, salt) * 2f - 1f;
    }
}
