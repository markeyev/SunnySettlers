using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Procedural architectural mesh factory generating sculpted, beveled medieval building geometry:
    /// bell-cast pitched roofs, gables, bargeboards, arched stone portals, corbels, spires, barrels,
    /// spoked wheels, river skiffs, waving swallowtail pennants, and craft props.
    /// Zero colliders are created on visual meshes.
    /// </summary>
    public static class MedievalBuildingMeshFactory
    {
        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        public static void ClearCache()
        {
            foreach (var kv in MeshCache)
            {
                if (kv.Value != null) Object.Destroy(kv.Value);
            }
            MeshCache.Clear();
        }

        public static GameObject CreateMeshObject(
            Transform parent,
            string name,
            Mesh mesh,
            Vector3 localPos,
            Quaternion localRot,
            Material material,
            Vector3? localScale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            if (localScale.HasValue) go.transform.localScale = localScale.Value;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            return go;
        }

        /// <summary>
        /// Trapezoidal battered stone plinth sunk slightly below y=0 (-0.06..height) with crisp beveled stone coping rim.
        /// </summary>
        public static Mesh CreateBatteredPlinthMesh(float bottomW, float bottomD, float topW, float topD, float height)
        {
            string key = $"plinth:{bottomW:F2}:{bottomD:F2}:{topW:F2}:{topD:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float y0 = -0.06f;
            float y1 = height * 0.72f;
            float y2 = height;
            float bw = bottomW * 0.5f, bd = bottomD * 0.5f;
            float mw = Mathf.Lerp(bottomW, topW, 0.72f) * 0.5f, md = Mathf.Lerp(bottomD, topD, 0.72f) * 0.5f;
            float tw = topW * 0.5f, td = topD * 0.5f;

            // Lower battered batter body + slightly recessed coping bevel
            AppendTaperedBoxSection(verts, uvs, tris, y0, y1, bw, bd, mw, md, 0.75f);
            AppendTaperedBoxSection(verts, uvs, tris, y1, y2, mw + 0.03f, md + 0.03f, tw, td, 0.75f, capTop: true);

            Mesh m = BuildMesh($"M_Plinth_{bottomW:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Extruded pitched medieval gable roof with bell-cast eave flare along +/-X slopes and solid thickness.
        /// Ridge runs along Z axis.
        /// </summary>
        public static Mesh CreateGableRoofMesh(float width, float depth, float ridgeHeight, float thickness = 0.16f, float eaveBellFlare = 0.12f)
        {
            string key = $"gable_roof:{width:F2}:{depth:F2}:{ridgeHeight:F2}:{thickness:F2}:{eaveBellFlare:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            float hd = depth * 0.5f;

            // Profile points along right slope from ridge (x=0, y=ridgeHeight) down to eave (x=hw, y=0)
            // Subtle concave bell-cast kick at outer eave
            Vector2[] rTop =
            {
                new Vector2(0f, ridgeHeight),
                new Vector2(hw * 0.42f, ridgeHeight * 0.58f),
                new Vector2(hw * 0.78f, ridgeHeight * 0.21f + eaveBellFlare * 0.25f),
                new Vector2(hw, -eaveBellFlare * 0.15f)
            };

            Vector2[] rBot = new Vector2[rTop.Length];
            for (int i = 0; i < rTop.Length; i++)
            {
                Vector2 tangent = i == 0
                    ? rTop[1] - rTop[0]
                    : (i == rTop.Length - 1 ? rTop[i] - rTop[i - 1] : rTop[i + 1] - rTop[i - 1]);
                Vector2 inNorm = new Vector2(-tangent.y, -tangent.x).normalized; // inward/downward
                if (i == 0) inNorm = new Vector2(0f, -1f);
                rBot[i] = rTop[i] + inNorm * thickness;
                if (i == 0) rBot[i].x = 0f;
            }

            float uvTileZ = depth * 0.45f;
            float uvTileSlope = Mathf.Sqrt(hw * hw + ridgeHeight * ridgeHeight) * 0.52f;

            // Build both Left (-X) and Right (+X) roof slopes with crisp normals
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                // Top tiled surfaces
                for (int i = 0; i < rTop.Length - 1; i++)
                {
                    float u0 = (i / (float)(rTop.Length - 1)) * uvTileSlope;
                    float u1 = ((i + 1) / (float)(rTop.Length - 1)) * uvTileSlope;
                    Vector3 a = new Vector3(s * rTop[i].x, rTop[i].y, -hd);
                    Vector3 b = new Vector3(s * rTop[i].x, rTop[i].y, hd);
                    Vector3 c = new Vector3(s * rTop[i + 1].x, rTop[i + 1].y, hd);
                    Vector3 d = new Vector3(s * rTop[i + 1].x, rTop[i + 1].y, -hd);
                    Vector3 n = new Vector3(s * ridgeHeight, hw, 0f).normalized;
                    AddFaceQuad(verts, uvs, tris, a, b, c, d, n,
                        new Vector2(0f, 1f - u0), new Vector2(uvTileZ, 1f - u0), new Vector2(uvTileZ, 1f - u1), new Vector2(0f, 1f - u1));

                    // Underside soffit
                    Vector3 ba = new Vector3(s * rBot[i].x, rBot[i].y, -hd);
                    Vector3 bb = new Vector3(s * rBot[i].x, rBot[i].y, hd);
                    Vector3 bc = new Vector3(s * rBot[i + 1].x, rBot[i + 1].y, hd);
                    Vector3 bd = new Vector3(s * rBot[i + 1].x, rBot[i + 1].y, -hd);
                    AddFaceQuad(verts, uvs, tris, ba, bd, bc, bb, -n,
                        new Vector2(0f, u0), new Vector2(0f, u1), new Vector2(uvTileZ, u1), new Vector2(uvTileZ, u0));

                    // Front (-Z) and Back (+Z) fascia thickness edges
                    Vector3 fN = new Vector3(0f, 0f, -1f);
                    AddFaceQuad(verts, uvs, tris, ba, a, d, bd, fN,
                        new Vector2(u0, 0f), new Vector2(u0, 0.15f), new Vector2(u1, 0.15f), new Vector2(u1, 0f));
                    AddFaceQuad(verts, uvs, tris, b, bb, bc, c, -fN,
                        new Vector2(u0, 0.15f), new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u1, 0.15f));
                }

                // Eave outer drip edge
                int last = rTop.Length - 1;
                Vector3 eTopF = new Vector3(s * rTop[last].x, rTop[last].y, -hd);
                Vector3 eTopB = new Vector3(s * rTop[last].x, rTop[last].y, hd);
                Vector3 eBotF = new Vector3(s * rBot[last].x, rBot[last].y, -hd);
                Vector3 eBotB = new Vector3(s * rBot[last].x, rBot[last].y, hd);
                AddFaceQuad(verts, uvs, tris, eBotF, eTopF, eTopB, eBotB, new Vector3(s, 0f, 0f),
                    new Vector2(0f, 0f), new Vector2(0f, 0.2f), new Vector2(uvTileZ, 0.2f), new Vector2(uvTileZ, 0f));
            }

            Mesh m = BuildMesh($"M_GableRoof_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Solid triangular gable wall prism tucked flush under a pitched roof (eliminates stepped cube gables).
        /// </summary>
        public static Mesh CreateGableWallMesh(float width, float height, float depth)
        {
            string key = $"gable_wall:{width:F2}:{height:F2}:{depth:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            Vector3 fL = new Vector3(-hw, 0f, -hd);
            Vector3 fR = new Vector3(hw, 0f, -hd);
            Vector3 fPeak = new Vector3(0f, height, -hd);
            Vector3 bL = new Vector3(-hw, 0f, hd);
            Vector3 bR = new Vector3(hw, 0f, hd);
            Vector3 bPeak = new Vector3(0f, height, hd);

            // Front triangle (-Z) & Back triangle (+Z)
            AddOrientedTri(verts, uvs, tris, fL, fPeak, fR, Vector3.back,
                new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(1f, 0f));
            AddOrientedTri(verts, uvs, tris, bR, bPeak, bL, Vector3.forward,
                new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(1f, 0f));

            // Left/Right sloped tops & bottom
            AddFaceQuad(verts, uvs, tris, fL, bL, bPeak, fPeak, new Vector3(-height, hw, 0f).normalized,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            AddFaceQuad(verts, uvs, tris, fR, fPeak, bPeak, bR, new Vector3(height, hw, 0f).normalized,
                Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            AddFaceQuad(verts, uvs, tris, fL, fR, bR, bL, Vector3.down,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            Mesh m = BuildMesh($"M_GableWall_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Crossed medieval gable timber bargeboards meeting cleanly at the roof peak with projecting finials.
        /// </summary>
        public static Mesh CreateBargeboardMesh(float width, float ridgeHeight, float boardThickness = 0.09f, float boardDepth = 0.14f, float apexCross = 0.22f)
        {
            string key = $"bargeboard:{width:F2}:{ridgeHeight:F2}:{boardThickness:F2}:{boardDepth:F2}:{apexCross:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            Vector3 apex = new Vector3(0f, ridgeHeight, 0f);
            Vector3 leftEave = new Vector3(-hw, 0f, 0f);
            Vector3 rightEave = new Vector3(hw, 0f, 0f);

            Vector3 dirL = (apex - leftEave).normalized;
            Vector3 dirR = (apex - rightEave).normalized;

            AppendBeamBetween(verts, uvs, tris, leftEave - dirL * 0.06f, apex + dirL * apexCross, boardThickness, boardDepth);
            AppendBeamBetween(verts, uvs, tris, rightEave - dirR * 0.06f, apex + dirR * apexCross, boardThickness, boardDepth);

            Mesh m = BuildMesh($"M_Bargeboard_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Half-round peaked ceramic/timber roof ridge beam running along Z.
        /// </summary>
        public static Mesh CreateRidgeCapMesh(float length, float radius = 0.13f)
        {
            string key = $"ridge_cap:{length:F2}:{radius:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hl = length * 0.5f;
            Vector3[] profile =
            {
                new Vector3(-radius, -radius * 0.3f, 0f),
                new Vector3(-radius * 0.55f, radius * 0.65f, 0f),
                new Vector3(0f, radius * 0.95f, 0f),
                new Vector3(radius * 0.55f, radius * 0.65f, 0f),
                new Vector3(radius, -radius * 0.3f, 0f)
            };

            for (int i = 0; i < profile.Length - 1; i++)
            {
                Vector3 p0 = profile[i];
                Vector3 p1 = profile[i + 1];
                Vector3 seg = p1 - p0;
                Vector3 outN = new Vector3(-seg.y, seg.x, 0f).normalized;
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(p0.x, p0.y, -hl),
                    new Vector3(p0.x, p0.y, hl),
                    new Vector3(p1.x, p1.y, hl),
                    new Vector3(p1.x, p1.y, -hl),
                    outN,
                    new Vector2(0f, i * 0.25f), new Vector2(length * 0.5f, i * 0.25f),
                    new Vector2(length * 0.5f, (i + 1) * 0.25f), new Vector2(0f, (i + 1) * 0.25f));
            }
            // End caps
            for (int end = -1; end <= 1; end += 2)
            {
                float z = end * hl;
                Vector3 n = new Vector3(0f, 0f, end);
                Vector3 center = new Vector3(0f, -radius * 0.3f, z);
                for (int i = 0; i < profile.Length - 1; i++)
                {
                    Vector3 a = new Vector3(profile[i].x, profile[i].y, z);
                    Vector3 b = new Vector3(profile[i + 1].x, profile[i + 1].y, z);
                    AddOrientedTri(verts, uvs, tris, center, a, b, n, Vector2.zero, Vector2.up, Vector2.right);
                }
            }

            Mesh m = BuildMesh($"M_RidgeCap_{length:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Crisp 4-sided (tower) or 8-sided (octagonal belfry) bell-cast medieval spire roof with fascia soffit.
        /// </summary>
        public static Mesh CreatePyramidalSpireMesh(float baseW, float baseD, float height, int sides = 4, float eaveBellFlare = 0.16f)
        {
            string key = $"spire:{baseW:F2}:{baseD:F2}:{height:F2}:{sides}:{eaveBellFlare:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float rx = baseW * 0.5f;
            float rz = baseD * 0.5f;
            float angleOffset = sides == 4 ? Mathf.PI * 0.25f : Mathf.PI / sides;
            float radialBoost = sides == 4 ? 1.4142f : 1.0f / Mathf.Cos(Mathf.PI / sides);

            // Tiers from base (y=0) to tip (y=height) creating graceful medieval bell-cast sweep
            float[] tFracs = { 0f, 0.28f, 0.65f, 1.0f };
            float[] radMults = { 1f, 0.62f - eaveBellFlare * 0.35f, 0.28f, 0.0f };
            float[] yVals = { 0f, height * 0.24f, height * 0.62f, height };

            for (int s = 0; s < sides; s++)
            {
                float a0 = angleOffset + (s / (float)sides) * Mathf.PI * 2f;
                float a1 = angleOffset + ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector2 dir0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radialBoost;
                Vector2 dir1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radialBoost;
                float midA = (a0 + a1) * 0.5f;
                Vector3 facetOut = new Vector3(Mathf.Cos(midA) * height, Mathf.Min(rx, rz) * 0.85f, Mathf.Sin(midA) * height).normalized;

                for (int t = 0; t < tFracs.Length - 1; t++)
                {
                    Vector3 p00 = new Vector3(dir0.x * rx * radMults[t], yVals[t], dir0.y * rz * radMults[t]);
                    Vector3 p01 = new Vector3(dir1.x * rx * radMults[t], yVals[t], dir1.y * rz * radMults[t]);
                    Vector3 p10 = new Vector3(dir0.x * rx * radMults[t + 1], yVals[t + 1], dir0.y * rz * radMults[t + 1]);
                    Vector3 p11 = new Vector3(dir1.x * rx * radMults[t + 1], yVals[t + 1], dir1.y * rz * radMults[t + 1]);

                    float v0 = tFracs[t] * height * 0.55f;
                    float v1 = tFracs[t + 1] * height * 0.55f;
                    if (t < tFracs.Length - 2)
                    {
                        AddFaceQuad(verts, uvs, tris, p00, p10, p11, p01, facetOut,
                            new Vector2(0f, v0), new Vector2(0.18f, v1), new Vector2(0.82f, v1), new Vector2(1f, v0));
                    }
                    else
                    {
                        AddOrientedTri(verts, uvs, tris, p00, new Vector3(0f, height, 0f), p01, facetOut,
                            new Vector2(0f, v0), new Vector2(0.5f, v1), new Vector2(1f, v0));
                    }
                }

                // Bottom soffit cap so camera angles from below never see hollow underside
                Vector3 b0 = new Vector3(dir0.x * rx, 0f, dir0.y * rz);
                Vector3 b1 = new Vector3(dir1.x * rx, 0f, dir1.y * rz);
                AddOrientedTri(verts, uvs, tris, b0, b1, Vector3.zero, Vector3.down,
                    Vector2.zero, Vector2.right, Vector2.up);
            }

            Mesh m = BuildMesh($"M_Spire_{sides}_{baseW:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// True semicircular medieval stone arch surround built from beveled voussoirs, projecting keystone, and jambs.
        /// Front faces -Z cleanly from y=0 to height.
        /// </summary>
        public static Mesh CreateStoneArchPortalMesh(float width, float height, float depth, int archSegments = 8)
        {
            string key = $"arch_portal:{width:F2}:{height:F2}:{depth:F2}:{archSegments}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float innerR = width * 0.34f;
            float ringThick = width * 0.16f;
            float outerR = innerR + ringThick;
            float jambH = Mathf.Max(0.20f, height - innerR - ringThick * 0.6f);

            // Molded stone side jamb piers with plinth bases
            float jambX = innerR + ringThick * 0.5f;
            AppendBox(verts, uvs, tris, new Vector3(-jambX, jambH * 0.5f, 0f), new Vector3(ringThick, jambH, depth));
            AppendBox(verts, uvs, tris, new Vector3(jambX, jambH * 0.5f, 0f), new Vector3(ringThick, jambH, depth));
            AppendBox(verts, uvs, tris, new Vector3(-jambX, 0.08f, -0.02f), new Vector3(ringThick + 0.07f, 0.16f, depth + 0.05f));
            AppendBox(verts, uvs, tris, new Vector3(jambX, 0.08f, -0.02f), new Vector3(ringThick + 0.07f, 0.16f, depth + 0.05f));
            // Impost capital blocks at springline
            AppendBox(verts, uvs, tris, new Vector3(-jambX, jambH, -0.02f), new Vector3(ringThick + 0.06f, 0.10f, depth + 0.05f));
            AppendBox(verts, uvs, tris, new Vector3(jambX, jambH, -0.02f), new Vector3(ringThick + 0.06f, 0.10f, depth + 0.05f));

            // Semicircular arch voussoirs around springline center (0, jambH, 0)
            Vector3 archCenter = new Vector3(0f, jambH, 0f);
            float hd = depth * 0.5f;
            int midSeg = archSegments / 2;
            for (int i = 0; i < archSegments; i++)
            {
                float a0 = Mathf.PI * (1f - i / (float)archSegments);
                float a1 = Mathf.PI * (1f - (i + 1) / (float)archSegments);
                bool isKeystone = (i == midSeg) || (archSegments % 2 == 1 && i == midSeg);
                float rIn = innerR;
                float rOut = outerR + (isKeystone ? 0.055f : 0f);
                float zPad = isKeystone ? hd + 0.035f : hd;

                Vector3 i0 = archCenter + new Vector3(Mathf.Cos(a0) * rIn, Mathf.Sin(a0) * rIn, 0f);
                Vector3 i1 = archCenter + new Vector3(Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn, 0f);
                Vector3 o0 = archCenter + new Vector3(Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut, 0f);
                Vector3 o1 = archCenter + new Vector3(Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut, 0f);

                // Extruded stone voussoir wedge (-zPad..+zPad)
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(i0.x, i0.y, -zPad), new Vector3(o0.x, o0.y, -zPad),
                    new Vector3(o1.x, o1.y, -zPad), new Vector3(i1.x, i1.y, -zPad),
                    Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(i1.x, i1.y, zPad), new Vector3(o1.x, o1.y, zPad),
                    new Vector3(o0.x, o0.y, zPad), new Vector3(i0.x, i0.y, zPad),
                    Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

                float midA = (a0 + a1) * 0.5f;
                Vector3 outRDir = new Vector3(Mathf.Cos(midA), Mathf.Sin(midA), 0f);
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(o0.x, o0.y, -zPad), new Vector3(o0.x, o0.y, zPad),
                    new Vector3(o1.x, o1.y, zPad), new Vector3(o1.x, o1.y, -zPad),
                    outRDir, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(i1.x, i1.y, -zPad), new Vector3(i1.x, i1.y, zPad),
                    new Vector3(i0.x, i0.y, zPad), new Vector3(i0.x, i0.y, -zPad),
                    -outRDir, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

                // Side bevels on protruding keystone
                if (isKeystone)
                {
                    Vector3 tang0 = new Vector3(Mathf.Sin(a0), -Mathf.Cos(a0), 0f);
                    Vector3 tang1 = new Vector3(-Mathf.Sin(a1), Mathf.Cos(a1), 0f);
                    AddFaceQuad(verts, uvs, tris,
                        new Vector3(i0.x, i0.y, -zPad), new Vector3(i0.x, i0.y, zPad),
                        new Vector3(o0.x, o0.y, zPad), new Vector3(o0.x, o0.y, -zPad),
                        tang0, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    AddFaceQuad(verts, uvs, tris,
                        new Vector3(o1.x, o1.y, -zPad), new Vector3(o1.x, o1.y, zPad),
                        new Vector3(i1.x, i1.y, zPad), new Vector3(i1.x, i1.y, -zPad),
                        tang1, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            }

            Mesh m = BuildMesh($"M_ArchPortal_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Matching semicircular-arched oak plank door fitting cleanly inside CreateStoneArchPortalMesh.
        /// </summary>
        public static Mesh CreateArchedDoorMesh(float width, float height, float thickness, int archSegments = 8)
        {
            string key = $"arched_door:{width:F2}:{height:F2}:{thickness:F2}:{archSegments}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float r = width * 0.5f;
            float rectH = Mathf.Max(0.18f, height - r);
            float ht = thickness * 0.5f;

            AppendBox(verts, uvs, tris, new Vector3(0f, rectH * 0.5f, 0f), new Vector3(width, rectH, thickness));

            Vector3 cFront = new Vector3(0f, rectH, -ht);
            Vector3 cBack = new Vector3(0f, rectH, ht);
            for (int i = 0; i < archSegments; i++)
            {
                float a0 = Mathf.PI * (1f - i / (float)archSegments);
                float a1 = Mathf.PI * (1f - (i + 1) / (float)archSegments);
                Vector3 p0F = cFront + new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0f);
                Vector3 p1F = cFront + new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0f);
                Vector3 p0B = cBack + new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0f);
                Vector3 p1B = cBack + new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0f);

                AddOrientedTri(verts, uvs, tris, cFront, p0F, p1F, Vector3.back,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f), new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f));
                AddOrientedTri(verts, uvs, tris, cBack, p1B, p0B, Vector3.forward,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f + Mathf.Cos(a1) * 0.5f, 0.5f + Mathf.Sin(a1) * 0.5f), new Vector2(0.5f + Mathf.Cos(a0) * 0.5f, 0.5f + Mathf.Sin(a0) * 0.5f));

                Vector3 outN = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f), 0f);
                AddFaceQuad(verts, uvs, tris, p0F, p0B, p1B, p1F, outN,
                    Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }

            Mesh m = BuildMesh($"M_ArchedDoor_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Stepped/curved medieval timber or stone corbel bracket projecting along +Z from y=0..height.
        /// </summary>
        public static Mesh CreateCorbelMesh(float width, float height, float projection)
        {
            string key = $"corbel:{width:F2}:{height:F2}:{projection:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            Vector2[] profile =
            {
                new Vector2(0f, 0f),
                new Vector2(projection * 0.25f, height * 0.18f),
                new Vector2(projection * 0.45f, height * 0.48f),
                new Vector2(projection * 0.85f, height * 0.78f),
                new Vector2(projection, height),
                new Vector2(0f, height)
            };

            // Side faces (-X, +X)
            for (int i = 1; i < profile.Length - 1; i++)
            {
                Vector3 aL = new Vector3(-hw, profile[0].y, profile[0].x);
                Vector3 bL = new Vector3(-hw, profile[i].y, profile[i].x);
                Vector3 cL = new Vector3(-hw, profile[i + 1].y, profile[i + 1].x);
                AddOrientedTri(verts, uvs, tris, aL, bL, cL, Vector3.left, Vector2.zero, Vector2.up, Vector2.one);

                Vector3 aR = new Vector3(hw, profile[0].y, profile[0].x);
                Vector3 bR = new Vector3(hw, profile[i].y, profile[i].x);
                Vector3 cR = new Vector3(hw, profile[i + 1].y, profile[i + 1].x);
                AddOrientedTri(verts, uvs, tris, aR, cR, bR, Vector3.right, Vector2.zero, Vector2.one, Vector2.up);
            }

            // Perimeter quads
            for (int i = 0; i < profile.Length; i++)
            {
                Vector2 p0 = profile[i];
                Vector2 p1 = profile[(i + 1) % profile.Length];
                Vector2 edge = p1 - p0;
                Vector3 outN = new Vector3(0f, -edge.x, edge.y).normalized;
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(-hw, p0.y, p0.x),
                    new Vector3(hw, p0.y, p0.x),
                    new Vector3(hw, p1.y, p1.x),
                    new Vector3(-hw, p1.y, p1.x),
                    outN, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            Mesh m = BuildMesh($"M_Corbel_{width:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Tapered medieval hearth chimney stack with stepped stone drip ledge and overhanging crown collar.
        /// </summary>
        public static Mesh CreateTaperedChimneyMesh(float baseW, float baseD, float topW, float topD, float height)
        {
            string key = $"chimney:{baseW:F2}:{baseD:F2}:{topW:F2}:{topD:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float h1 = height * 0.40f;
            float h2 = height * 0.88f;
            float mw = Mathf.Lerp(baseW, topW, 0.45f) * 0.5f;
            float md = Mathf.Lerp(baseD, topD, 0.45f) * 0.5f;

            // Lower hearth breast tapering via drip shoulder into upper flue shaft + stepped crown
            AppendTaperedBoxSection(verts, uvs, tris, 0f, h1, baseW * 0.5f, baseD * 0.5f, mw, md, 0.8f);
            AppendBox(verts, uvs, tris, new Vector3(0f, h1 + 0.04f, 0f), new Vector3(mw * 2.15f, 0.08f, md * 2.15f), 0.8f);
            AppendTaperedBoxSection(verts, uvs, tris, h1 + 0.05f, h2, mw * 0.90f, md * 0.90f, topW * 0.5f, topD * 0.5f, 0.8f);
            AppendBox(verts, uvs, tris, new Vector3(0f, (h2 + height) * 0.5f, 0f), new Vector3(topW + 0.16f, height - h2, topD + 0.16f), 0.8f);

            Mesh m = BuildMesh($"M_Chimney_{height:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Bulged oak-stave barrel resting along Y from -height/2 to +height/2.
        /// </summary>
        public static Mesh CreateStavedBarrelMesh(float midRadius, float endRadius, float height, int segs = 12)
        {
            string key = $"barrel:{midRadius:F2}:{endRadius:F2}:{height:F2}:{segs}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hh = height * 0.5f;
            float[] ys = { -hh, -hh * 0.55f, 0f, hh * 0.55f, hh };
            float[] rs = { endRadius, Mathf.Lerp(endRadius, midRadius, 0.72f), midRadius, Mathf.Lerp(endRadius, midRadius, 0.72f), endRadius };
            AppendLathedRings(verts, uvs, tris, ys, rs, segs, capBottom: true, capTop: true);

            Mesh m = BuildMesh($"M_Barrel_{height:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Hollow spoked wooden wagon wheel centered at origin, lying perpendicular to X axis.
        /// </summary>
        public static Mesh CreateSpokedWheelMesh(float radius, float rimThick, float depth, int spokes = 8)
        {
            string key = $"wheel:{radius:F2}:{rimThick:F2}:{depth:F2}:{spokes}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int ringSegs = 16;
            float rOut = radius;
            float rIn = Mathf.Max(0.05f, radius - rimThick);
            float hd = depth * 0.5f;

            for (int i = 0; i < ringSegs; i++)
            {
                float a0 = (i / (float)ringSegs) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)ringSegs) * Mathf.PI * 2f;
                Vector3 out0 = new Vector3(0f, Mathf.Cos(a0) * rOut, Mathf.Sin(a0) * rOut);
                Vector3 out1 = new Vector3(0f, Mathf.Cos(a1) * rOut, Mathf.Sin(a1) * rOut);
                Vector3 in0 = new Vector3(0f, Mathf.Cos(a0) * rIn, Mathf.Sin(a0) * rIn);
                Vector3 in1 = new Vector3(0f, Mathf.Cos(a1) * rIn, Mathf.Sin(a1) * rIn);
                Vector3 radDir = new Vector3(0f, Mathf.Cos((a0 + a1) * 0.5f), Mathf.Sin((a0 + a1) * 0.5f));

                AddFaceQuad(verts, uvs, tris, out0 + Vector3.left * hd, out0 + Vector3.right * hd, out1 + Vector3.right * hd, out1 + Vector3.left * hd, radDir, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, in1 + Vector3.left * hd, in1 + Vector3.right * hd, in0 + Vector3.right * hd, in0 + Vector3.left * hd, -radDir, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, in0 + Vector3.left * hd, out0 + Vector3.left * hd, out1 + Vector3.left * hd, in1 + Vector3.left * hd, Vector3.left, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, out1 + Vector3.right * hd, out0 + Vector3.right * hd, in0 + Vector3.right * hd, in1 + Vector3.right * hd, Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }

            // Wooden hub & spokes
            AppendBox(verts, uvs, tris, Vector3.zero, new Vector3(depth * 1.45f, radius * 0.34f, radius * 0.34f));
            for (int s = 0; s < spokes; s++)
            {
                float a = (s / (float)spokes) * Mathf.PI * 2f;
                Vector3 end = new Vector3(0f, Mathf.Cos(a) * (rIn + 0.02f), Mathf.Sin(a) * (rIn + 0.02f));
                AppendBeamBetween(verts, uvs, tris, Vector3.zero, end, depth * 0.55f, rimThick * 0.42f);
            }

            Mesh m = BuildMesh($"M_Wheel_{radius:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted clinker-built medieval river rowboat/skiff extending along Z, with floor & wooden thwart benches.
        /// </summary>
        public static Mesh CreateWoodenSkiffMesh(float length, float beam, float depth)
        {
            string key = $"skiff:{length:F2}:{beam:F2}:{depth:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hl = length * 0.5f;
            float hb = beam * 0.5f;
            // Longitudinal stations: stern transom (-Z) to curved bow tip (+Z)
            float[] zs = { -hl, -hl * 0.55f, 0f, hl * 0.55f, hl * 0.90f, hl };
            float[] halfTop = { hb * 0.55f, hb * 0.92f, hb, hb * 0.85f, hb * 0.36f, 0.03f };
            float[] halfKeel = { hb * 0.25f, hb * 0.55f, hb * 0.62f, hb * 0.46f, hb * 0.14f, 0.01f };
            float[] gunwaleY = { depth * 0.88f, depth * 0.84f, depth * 0.82f, depth * 0.90f, depth * 1.05f, depth * 1.15f };
            float wall = 0.045f;

            for (int i = 0; i < zs.Length - 1; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float s = side;
                    Vector3 g0 = new Vector3(s * halfTop[i], gunwaleY[i], zs[i]);
                    Vector3 g1 = new Vector3(s * halfTop[i + 1], gunwaleY[i + 1], zs[i + 1]);
                    Vector3 k0 = new Vector3(s * halfKeel[i], 0f, zs[i]);
                    Vector3 k1 = new Vector3(s * halfKeel[i + 1], 0f, zs[i + 1]);
                    Vector3 gi0 = new Vector3(s * Mathf.Max(0.01f, halfTop[i] - wall), gunwaleY[i], zs[i]);
                    Vector3 gi1 = new Vector3(s * Mathf.Max(0.01f, halfTop[i + 1] - wall), gunwaleY[i + 1], zs[i + 1]);
                    Vector3 ki0 = new Vector3(s * Mathf.Max(0.01f, halfKeel[i] - wall), wall, zs[i]);
                    Vector3 ki1 = new Vector3(s * Mathf.Max(0.01f, halfKeel[i + 1] - wall), wall, zs[i + 1]);

                    // Exterior & interior hull planks + gunwale rim
                    Vector3 outN = new Vector3(s, -0.35f, 0f).normalized;
                    AddFaceQuad(verts, uvs, tris, k0, g0, g1, k1, outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    AddFaceQuad(verts, uvs, tris, gi0, ki0, ki1, gi1, -outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    AddFaceQuad(verts, uvs, tris, gi0, g0, g1, gi1, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }

                // Hull floor interior & exterior keel
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(-halfKeel[i] + wall, wall, zs[i]),
                    new Vector3(halfKeel[i] - wall, wall, zs[i]),
                    new Vector3(halfKeel[i + 1] - wall, wall, zs[i + 1]),
                    new Vector3(-halfKeel[i + 1] + wall, wall, zs[i + 1]),
                    Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                AddFaceQuad(verts, uvs, tris,
                    new Vector3(-halfKeel[i], 0f, zs[i]),
                    new Vector3(-halfKeel[i + 1], 0f, zs[i + 1]),
                    new Vector3(halfKeel[i + 1], 0f, zs[i + 1]),
                    new Vector3(halfKeel[i], 0f, zs[i]),
                    Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            // Stern transom board & two wooden rower bench thwarts
            AddFaceQuad(verts, uvs, tris,
                new Vector3(-halfKeel[0], 0f, zs[0]),
                new Vector3(-halfTop[0], gunwaleY[0], zs[0]),
                new Vector3(halfTop[0], gunwaleY[0], zs[0]),
                new Vector3(halfKeel[0], 0f, zs[0]),
                Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            AppendBox(verts, uvs, tris, new Vector3(0f, depth * 0.56f, -hl * 0.25f), new Vector3(beam * 0.72f, 0.05f, 0.20f));
            AppendBox(verts, uvs, tris, new Vector3(0f, depth * 0.56f, hl * 0.28f), new Vector3(beam * 0.64f, 0.05f, 0.20f));

            Mesh m = BuildMesh($"M_Skiff_{length:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Gracefully undulating double-sided medieval swallowtail pennant or hanging banner anchored at x=0 extending +X.
        /// Separate front & back vertices ensure clean URP lighting without zeroed normals.
        /// </summary>
        public static Mesh CreateWavingPennantMesh(float length, float height, bool swallowtail = true)
        {
            string key = $"pennant:{length:F2}:{height:F2}:{swallowtail}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            const int segs = 6;
            float hh = height * 0.5f;
            float notchX = swallowtail ? length * 0.74f : length;

            for (int side = -1; side <= 1; side += 2)
            {
                int baseV = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float xTop = u * length;
                    float zWave = Mathf.Sin(u * Mathf.PI * 2.1f) * 0.08f * u;
                    float taper = Mathf.Lerp(1f, swallowtail ? 0.58f : 0.35f, u);
                    float midCutX = u >= 0.82f ? Mathf.Lerp(xTop, notchX, (u - 0.82f) / 0.18f) : xTop;

                    verts.Add(new Vector3(xTop, hh * taper, zWave)); uvs.Add(new Vector2(u, 1f));
                    verts.Add(new Vector3(midCutX, 0f, zWave * 0.9f)); uvs.Add(new Vector2(u, 0.5f));
                    verts.Add(new Vector3(xTop, -hh * taper, zWave)); uvs.Add(new Vector2(u, 0f));
                }

                for (int i = 0; i < segs; i++)
                {
                    int r0 = baseV + i * 3;
                    int r1 = baseV + (i + 1) * 3;
                    if (side < 0)
                    {
                        tris.Add(r0 + 0); tris.Add(r1 + 0); tris.Add(r1 + 1);
                        tris.Add(r0 + 0); tris.Add(r1 + 1); tris.Add(r0 + 1);
                        tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r1 + 2);
                        tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r0 + 2);
                    }
                    else
                    {
                        tris.Add(r0 + 0); tris.Add(r1 + 1); tris.Add(r1 + 0);
                        tris.Add(r0 + 0); tris.Add(r0 + 1); tris.Add(r1 + 1);
                        tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r1 + 1);
                        tris.Add(r0 + 1); tris.Add(r0 + 2); tris.Add(r1 + 2);
                    }
                }
            }

            Mesh m = BuildMesh($"M_Pennant_{length:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Bowed medieval heater shield facing -Z cleanly around local origin.
        /// </summary>
        public static Mesh CreateHeaterShieldMesh(float width, float height, float thickness)
        {
            string key = $"shield:{width:F2}:{height:F2}:{thickness:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            float hh = height * 0.5f;
            float ht = thickness * 0.5f;
            float bow = width * 0.14f;

            // Vertical stations from bottom point to slightly arched top
            float[] yFrac = { -1.0f, -0.52f, 0.05f, 0.65f, 0.96f };
            float[] wFrac = { 0.04f, 0.58f, 0.94f, 1.00f, 0.92f };
            int xCols = 4; // -1, -0.35, +0.35, +1

            Vector3[,] frontGrid = new Vector3[yFrac.Length, xCols];
            Vector3[,] backGrid = new Vector3[yFrac.Length, xCols];
            float[] uCol = { -1f, -0.35f, 0.35f, 1f };

            for (int r = 0; r < yFrac.Length; r++)
            {
                for (int c = 0; c < xCols; c++)
                {
                    float x = uCol[c] * hw * wFrac[r];
                    float y = yFrac[r] * hh + (r == yFrac.Length - 1 ? (1f - Mathf.Abs(uCol[c])) * 0.025f : 0f);
                    float zBow = -bow * (1f - uCol[c] * uCol[c]);
                    frontGrid[r, c] = new Vector3(x, y, zBow - ht);
                    backGrid[r, c] = new Vector3(x, y, zBow + ht);
                }
            }

            for (int r = 0; r < yFrac.Length - 1; r++)
            {
                for (int c = 0; c < xCols - 1; c++)
                {
                    Vector2 uv00 = new Vector2((uCol[c] + 1f) * 0.5f, (yFrac[r] + 1f) * 0.5f);
                    Vector2 uv10 = new Vector2((uCol[c + 1] + 1f) * 0.5f, (yFrac[r] + 1f) * 0.5f);
                    Vector2 uv01 = new Vector2((uCol[c] + 1f) * 0.5f, (yFrac[r + 1] + 1f) * 0.5f);
                    Vector2 uv11 = new Vector2((uCol[c + 1] + 1f) * 0.5f, (yFrac[r + 1] + 1f) * 0.5f);

                    AddFaceQuad(verts, uvs, tris, frontGrid[r, c], frontGrid[r + 1, c], frontGrid[r + 1, c + 1], frontGrid[r, c + 1], Vector3.back, uv00, uv01, uv11, uv10);
                    AddFaceQuad(verts, uvs, tris, backGrid[r, c + 1], backGrid[r + 1, c + 1], backGrid[r + 1, c], backGrid[r, c], Vector3.forward, uv10, uv11, uv01, uv00);
                }

                // Left & Right rim edges
                AddFaceQuad(verts, uvs, tris, backGrid[r, 0], backGrid[r + 1, 0], frontGrid[r + 1, 0], frontGrid[r, 0], Vector3.left, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, frontGrid[r, xCols - 1], frontGrid[r + 1, xCols - 1], backGrid[r + 1, xCols - 1], backGrid[r, xCols - 1], Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }

            for (int c = 0; c < xCols - 1; c++)
            {
                AddFaceQuad(verts, uvs, tris, frontGrid[yFrac.Length - 1, c], backGrid[yFrac.Length - 1, c], backGrid[yFrac.Length - 1, c + 1], frontGrid[yFrac.Length - 1, c + 1], Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, backGrid[0, c], frontGrid[0, c], frontGrid[0, c + 1], backGrid[0, c + 1], Vector3.down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }

            Mesh m = BuildMesh($"M_HeaterShield_{width:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Lathed flared medieval bronze church/town bell hanging downward from y=height to y=0.
        /// </summary>
        public static Mesh CreateMedievalBellMesh(float radius, float height)
        {
            string key = $"bell:{radius:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0f, height * 0.14f, height * 0.35f, height * 0.72f, height * 0.94f, height };
            float[] rs = { radius, radius * 0.78f, radius * 0.62f, radius * 0.56f, radius * 0.40f, radius * 0.14f };
            AppendLathedRings(verts, uvs, tris, ys, rs, 14, capBottom: true, capTop: true);

            Mesh m = BuildMesh($"M_Bell_{radius:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Hourglass pinched-waist golden wheat sheaf sitting cleanly on y=0..height.
        /// </summary>
        public static Mesh CreateTiedWheatSheafMesh(float baseRadius, float height)
        {
            string key = $"sheaf:{baseRadius:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0f, height * 0.28f, height * 0.54f, height * 0.80f, height * 0.96f, height };
            float[] rs = { baseRadius, baseRadius * 0.82f, baseRadius * 0.52f, baseRadius * 0.88f, baseRadius * 0.94f, baseRadius * 0.35f };
            AppendLathedRings(verts, uvs, tris, ys, rs, 12, capBottom: true, capTop: true);

            Mesh m = BuildMesh($"M_WheatSheaf_{height:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Clean chamfered/beveled ashlar block, merlon, or masonry stone centered at origin.
        /// </summary>
        public static Mesh CreateBeveledBlockMesh(float w, float h, float d, float bevel = 0.035f)
        {
            string key = $"bevblock:{w:F2}:{h:F2}:{d:F2}:{bevel:F3}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float b = Mathf.Min(bevel, Mathf.Min(w, Mathf.Min(h, d)) * 0.28f);
            float hh = h * 0.5f;
            float hw = w * 0.5f;
            float hd = d * 0.5f;
            AppendTaperedBoxSection(verts, uvs, tris, -hh, -hh + b, hw - b, hd - b, hw, hd, 1f, capBottom: true);
            AppendTaperedBoxSection(verts, uvs, tris, -hh + b, hh - b, hw, hd, hw, hd, 1f);
            AppendTaperedBoxSection(verts, uvs, tris, hh - b, hh, hw, hd, hw - b, hd - b, 1f, capTop: true);

            Mesh m = BuildMesh($"M_BeveledBlock_{w:F2}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Forged blacksmith anvil resting on y=0..height with tapered horn pointing +X.
        /// </summary>
        public static Mesh CreateAnvilMesh(float length = 0.64f, float height = 0.36f)
        {
            string key = $"anvil:{length:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            AppendBox(verts, uvs, tris, new Vector3(0f, height * 0.14f, 0f), new Vector3(length * 0.58f, height * 0.28f, length * 0.34f));
            AppendTaperedBoxSection(verts, uvs, tris, height * 0.26f, height * 0.65f, length * 0.22f, length * 0.13f, length * 0.16f, length * 0.10f, 1f);
            AppendBox(verts, uvs, tris, new Vector3(-length * 0.06f, height * 0.82f, 0f), new Vector3(length * 0.56f, height * 0.34f, length * 0.26f));
            AppendTaperedBoxSection(verts, uvs, tris, height * 0.70f, height * 0.96f, length * 0.20f, length * 0.11f, length * 0.08f, length * 0.05f, 1f);
            // Tapered conical anvil horn toward +X
            AppendBeamBetween(verts, uvs, tris, new Vector3(length * 0.16f, height * 0.83f, 0f), new Vector3(length * 0.50f, height * 0.86f, 0f), 0.07f, 0.08f);

            Mesh m = BuildMesh("M_Anvil", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Cast-iron medieval hearth cauldron hanging from y=height/2 down to rounded belly.
        /// </summary>
        public static Mesh CreateCauldronMesh(float radius = 0.22f, float height = 0.30f)
        {
            string key = $"cauldron:{radius:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0f, height * 0.18f, height * 0.52f, height * 0.82f, height * 0.92f, height };
            float[] rs = { radius * 0.38f, radius * 0.84f, radius, radius * 0.82f, radius * 0.72f, radius * 0.84f };
            AppendLathedRings(verts, uvs, tris, ys, rs, 12, capBottom: true, capTop: true);

            Mesh m = BuildMesh("M_Cauldron", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Cylindrical tapered wicker fish-trap cone resting horizontally along Z.
        /// </summary>
        public static Mesh CreateWickerTrapMesh(float radius = 0.16f, float length = 0.46f)
        {
            string key = $"trap:{radius:F2}:{length:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { -length * 0.5f, -length * 0.15f, length * 0.25f, length * 0.5f };
            float[] rs = { radius * 0.38f, radius * 0.92f, radius, radius * 0.78f };
            AppendLathedRings(verts, uvs, tris, ys, rs, 10, capBottom: true, capTop: true);

            Mesh m = BuildMesh("M_WickerTrap", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Wooden A-frame trestle sawhorse anchored at floor y=0.
        /// </summary>
        public static Mesh CreateWoodenSawhorseMesh(float length = 0.82f, float height = 0.48f)
        {
            string key = $"sawhorse:{length:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            AppendBox(verts, uvs, tris, new Vector3(0f, height, 0f), new Vector3(length, 0.08f, 0.10f));
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * length * 0.34f;
                for (int side = -1; side <= 1; side += 2)
                {
                    AppendBeamBetween(verts, uvs, tris, new Vector3(x, 0f, side * 0.22f), new Vector3(x, height - 0.02f, side * 0.02f), 0.06f, 0.06f);
                }
            }

            Mesh m = BuildMesh("M_Sawhorse", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Irregular organic packed-earth clearing mound blending cottages smoothly into meadow grass (no grey rectangle slab).
        /// </summary>
        public static Mesh CreateOrganicDirtPadMesh(float rx, float rz, float height = 0.045f, int segs = 18, int seed = 1)
        {
            string key = $"dirtpad:{rx:F2}:{rz:F2}:{height:F3}:{segs}:{seed}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] outerR = new float[segs + 1];
            float[] innerR = new float[segs + 1];
            for (int s = 0; s <= segs; s++)
            {
                int ws = s % segs;
                float a = (ws / (float)segs) * Mathf.PI * 2f;
                float wobble = 1f + Mathf.Sin(a * 3f + seed * 1.7f) * 0.09f + Mathf.Cos(a * 5f - seed * 0.9f) * 0.05f;
                outerR[s] = wobble;
                innerR[s] = wobble * 0.78f;
            }

            int centerIdx = verts.Count;
            verts.Add(new Vector3(0f, height, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));

            int innerStart = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * rx * innerR[s];
                float z = Mathf.Sin(a) * rz * innerR[s];
                verts.Add(new Vector3(x, height, z));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.38f, 0.5f + Mathf.Sin(a) * 0.38f));
            }

            int outerStart = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * rx * outerR[s];
                float z = Mathf.Sin(a) * rz * outerR[s];
                verts.Add(new Vector3(x, -0.025f, z));
                uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }

            // Center disk (+Y normal -> clockwise from above: center, s+1, s)
            for (int s = 0; s < segs; s++)
            {
                tris.Add(centerIdx); tris.Add(innerStart + s + 1); tris.Add(innerStart + s);
            }
            // Feathered earth shoulder skirt
            for (int s = 0; s < segs; s++)
            {
                int i0 = innerStart + s, i1 = innerStart + s + 1;
                int o0 = outerStart + s, o1 = outerStart + s + 1;
                tris.Add(o0); tris.Add(i0); tris.Add(i1);
                tris.Add(o0); tris.Add(i1); tris.Add(o1);
            }

            Mesh m = BuildMesh($"M_DirtPad_{seed}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Thick organically rounded half-hipped ancient reed thatch roof with overhanging brow.
        /// Ridge runs along Z; eave overhang dips gracefully around perimeter.
        /// </summary>
        public static Mesh CreateRoundedThatchRoofMesh(float width, float depth, float ridgeHeight, float thickness = 0.22f)
        {
            string key = $"thatchroof:{width:F2}:{depth:F2}:{ridgeHeight:F2}:{thickness:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            float hipZ = hd * 0.72f;

            // Cross-section from left eave -> ridge -> right eave (convex pillowed thatch curve)
            float[] ux = { -1.0f, -0.78f, -0.45f, 0f, 0.45f, 0.78f, 1.0f };
            float[] ty = { -0.08f, 0.24f, 0.66f, 1.0f, 0.66f, 0.24f, -0.08f };
            // Longitudinal stations with hip bevel at both ends
            float[] uz = { -1.0f, -0.78f, -0.35f, 0.35f, 0.78f, 1.0f };
            float[] edgeDrop = { 0.42f, 0.88f, 1.0f, 1.0f, 0.88f, 0.42f };

            int rows = uz.Length;
            int cols = ux.Length;
            Vector3[,] topGrid = new Vector3[rows, cols];
            Vector3[,] botGrid = new Vector3[rows, cols];

            for (int r = 0; r < rows; r++)
            {
                float zBase = uz[r] * hd;
                float hipInset = Mathf.Abs(uz[r]) > 0.78f ? Mathf.Lerp(1f, 0.82f, (Mathf.Abs(uz[r]) - 0.78f) / 0.22f) : 1f;
                for (int c = 0; c < cols; c++)
                {
                    float x = ux[c] * hw * hipInset;
                    float y = ty[c] * ridgeHeight * edgeDrop[r] + (r == 2 || r == 3 ? -0.03f : 0f);
                    float z = Mathf.Abs(ux[c]) < 0.35f && Mathf.Abs(uz[r]) > 0.85f ? Mathf.Sign(uz[r]) * Mathf.Lerp(hd, hipZ, 0.35f) : zBase;
                    topGrid[r, c] = new Vector3(x, y, z);
                    botGrid[r, c] = new Vector3(x * 0.94f, y - thickness, z * 0.94f);
                }
            }

            // Smooth welded top & bottom thatch shells
            int topBase = verts.Count;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    verts.Add(topGrid[r, c]);
                    uvs.Add(new Vector2(r / (float)(rows - 1) * depth * 0.45f, c / (float)(cols - 1) * 1.4f));
                }
            }
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    int v00 = topBase + r * cols + c, v10 = topBase + (r + 1) * cols + c;
                    int v01 = topBase + r * cols + c + 1, v11 = topBase + (r + 1) * cols + c + 1;
                    // +Y outward normal
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            // Pillowy outer rim border quads connecting topGrid to botGrid around all 4 edges
            for (int c = 0; c < cols - 1; c++)
            {
                AddFaceQuad(verts, uvs, tris, botGrid[0, c], topGrid[0, c], topGrid[0, c + 1], botGrid[0, c + 1], Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, botGrid[rows - 1, c + 1], topGrid[rows - 1, c + 1], topGrid[rows - 1, c], botGrid[rows - 1, c], Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            for (int r = 0; r < rows - 1; r++)
            {
                AddFaceQuad(verts, uvs, tris, botGrid[r + 1, 0], topGrid[r + 1, 0], topGrid[r, 0], botGrid[r, 0], Vector3.left, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, botGrid[r, cols - 1], topGrid[r, cols - 1], topGrid[r + 1, cols - 1], botGrid[r + 1, cols - 1], Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            // Underside soffit
            for (int r = 0; r < rows - 1; r++)
            {
                for (int c = 0; c < cols - 1; c++)
                {
                    AddFaceQuad(verts, uvs, tris, botGrid[r, c], botGrid[r, c + 1], botGrid[r + 1, c + 1], botGrid[r + 1, c], Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                }
            }

            Mesh m = BuildMesh($"M_RoundedThatch_{width:F1}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Faceted battered circular/polygonal ancient medieval stone tower shaft anchored from y=-0.05..height.
        /// </summary>
        public static Mesh CreateRoundTowerShaftMesh(float bottomRadius, float topRadius, float height, int sides = 10)
        {
            string key = $"roundtower:{bottomRadius:F2}:{topRadius:F2}:{height:F2}:{sides}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float y0 = -0.05f;
            float yPlinth = height * 0.22f;
            float midR = Mathf.Lerp(bottomRadius, topRadius, 0.35f);
            float uCircum = bottomRadius * 2.1f;

            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                float midA = (a0 + a1) * 0.5f;
                Vector3 outN = new Vector3(Mathf.Cos(midA), 0.12f, Mathf.Sin(midA)).normalized;

                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, y0, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, y0, Mathf.Sin(a1) * bottomRadius);
                Vector3 m0 = new Vector3(Mathf.Cos(a0) * midR, yPlinth, Mathf.Sin(a0) * midR);
                Vector3 m1 = new Vector3(Mathf.Cos(a1) * midR, yPlinth, Mathf.Sin(a1) * midR);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);

                float u0 = (s / (float)sides) * uCircum;
                float u1 = ((s + 1) / (float)sides) * uCircum;
                AddFaceQuad(verts, uvs, tris, b0, m0, m1, b1, outN, new Vector2(u0, 0f), new Vector2(u0, 0.35f), new Vector2(u1, 0.35f), new Vector2(u1, 0f));
                AddFaceQuad(verts, uvs, tris, m0, t0, t1, m1, outN, new Vector2(u0, 0.35f), new Vector2(u0, 1.35f), new Vector2(u1, 1.35f), new Vector2(u1, 0.35f));

                // Top cap wedge
                AddOrientedTri(verts, uvs, tris, new Vector3(0f, height, 0f), t1, t0, Vector3.up, Vector2.zero, Vector2.right, Vector2.up);
            }

            Mesh m = BuildMesh($"M_RoundTower_{sides}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Overhanging polygonal medieval timber hoarding defense gallery resting on tower top (DefenseTower 2W top).
        /// </summary>
        public static Mesh CreateWoodenHoardingGalleryMesh(float innerRadius, float outerRadius, float height, int sides = 10)
        {
            string key = $"hoarding:{innerRadius:F2}:{outerRadius:F2}:{height:F2}:{sides}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float wallThick = 0.14f;
            float inWallR = outerRadius - wallThick;

            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 outN = new Vector3(Mathf.Cos((a0 + a1) * 0.5f), 0f, Mathf.Sin((a0 + a1) * 0.5f));

                Vector3 ob0 = new Vector3(Mathf.Cos(a0) * outerRadius, 0f, Mathf.Sin(a0) * outerRadius);
                Vector3 ob1 = new Vector3(Mathf.Cos(a1) * outerRadius, 0f, Mathf.Sin(a1) * outerRadius);
                Vector3 ot0 = new Vector3(Mathf.Cos(a0) * outerRadius, height, Mathf.Sin(a0) * outerRadius);
                Vector3 ot1 = new Vector3(Mathf.Cos(a1) * outerRadius, height, Mathf.Sin(a1) * outerRadius);

                Vector3 ib0 = new Vector3(Mathf.Cos(a0) * inWallR, 0.08f, Mathf.Sin(a0) * inWallR);
                Vector3 ib1 = new Vector3(Mathf.Cos(a1) * inWallR, 0.08f, Mathf.Sin(a1) * inWallR);
                Vector3 it0 = new Vector3(Mathf.Cos(a0) * inWallR, height, Mathf.Sin(a0) * inWallR);
                Vector3 it1 = new Vector3(Mathf.Cos(a1) * inWallR, height, Mathf.Sin(a1) * inWallR);

                Vector3 under0 = new Vector3(Mathf.Cos(a0) * innerRadius * 0.85f, 0f, Mathf.Sin(a0) * innerRadius * 0.85f);
                Vector3 under1 = new Vector3(Mathf.Cos(a1) * innerRadius * 0.85f, 0f, Mathf.Sin(a1) * innerRadius * 0.85f);

                // Exterior timber planks, inner parapet wall, top plate cap, underside soffit
                AddFaceQuad(verts, uvs, tris, ob0, ot0, ot1, ob1, outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, ib1, it1, it0, ib0, -outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, it0, ot0, ot1, it1, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, ob0, ob1, under1, under0, Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            Mesh m = BuildMesh($"M_WoodenHoarding_{sides}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Rustic woven hazel wattle fence panel with projecting stakes along X (-length/2..+length/2, y=0..height).
        /// </summary>
        public static Mesh CreateWattleFenceSegmentMesh(float length = 1.10f, float height = 0.56f)
        {
            string key = $"wattlefence:{length:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            AppendBox(verts, uvs, tris, new Vector3(0f, height * 0.44f, 0f), new Vector3(length, height * 0.78f, 0.055f), 1.4f);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * (length * 0.42f);
                AppendBeamBetween(verts, uvs, tris, new Vector3(x, -0.02f, 0f), new Vector3(x, height + 0.08f, 0f), 0.065f, 0.065f);
            }

            Mesh m = BuildMesh("M_WattleFence", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Gently curved mono-pitched medieval lean-to / pavilion awning sloping downward from highX (-width/2) to lowX (+width/2).
        /// </summary>
        public static Mesh CreateCurvedRoofLeanToMesh(float width, float depth, float highY, float lowY, float thickness = 0.11f)
        {
            string key = $"leanto:{width:F2}:{depth:F2}:{highY:F2}:{lowY:F2}:{thickness:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float hw = width * 0.5f;
            float hd = depth * 0.5f;
            float[] xs = { -hw, -hw * 0.3f, hw * 0.4f, hw };
            float[] ys = {
                highY,
                Mathf.Lerp(highY, lowY, 0.38f) - 0.04f,
                Mathf.Lerp(highY, lowY, 0.76f) - 0.05f,
                lowY
            };

            Vector3 upN = new Vector3(highY - lowY, width, 0f).normalized;
            for (int i = 0; i < xs.Length - 1; i++)
            {
                Vector3 t0 = new Vector3(xs[i], ys[i], -hd);
                Vector3 t1 = new Vector3(xs[i], ys[i], hd);
                Vector3 t2 = new Vector3(xs[i + 1], ys[i + 1], hd);
                Vector3 t3 = new Vector3(xs[i + 1], ys[i + 1], -hd);

                Vector3 b0 = t0 - Vector3.up * thickness;
                Vector3 b1 = t1 - Vector3.up * thickness;
                Vector3 b2 = t2 - Vector3.up * thickness;
                Vector3 b3 = t3 - Vector3.up * thickness;

                AddFaceQuad(verts, uvs, tris, t0, t1, t2, t3, upN, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
                AddFaceQuad(verts, uvs, tris, b0, b3, b2, b1, -upN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, b0, t0, t3, b3, Vector3.back, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                AddFaceQuad(verts, uvs, tris, t1, b1, b2, t2, Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
            }
            int last = xs.Length - 1;
            AddFaceQuad(verts, uvs, tris,
                new Vector3(xs[last], ys[last] - thickness, -hd),
                new Vector3(xs[last], ys[last], -hd),
                new Vector3(xs[last], ys[last], hd),
                new Vector3(xs[last], ys[last] - thickness, hd),
                Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

            Mesh m = BuildMesh("M_CurvedLeanTo", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Smooth bell-cast conical medieval turret spire roof (sides = 10 or 12).
        /// </summary>
        public static Mesh CreateConicalTurretRoofMesh(float radius, float height, int sides = 12, float bellFlare = 0.16f)
        {
            return CreatePyramidalSpireMesh(radius * 2f, radius * 2f, height, sides, bellFlare);
        }

        // ---- Internal Geometry Helpers (strict LH clockwise outward winding) ----

        public static void AppendBox(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 center, Vector3 size, float uvScale = 1f)
        {
            Vector3 h = size * 0.5f;
            AppendTaperedBoxSection(verts, uvs, tris, center.y - h.y, center.y + h.y, h.x, h.z, h.x, h.z, uvScale,
                capBottom: true, capTop: true, offsetXZ: new Vector2(center.x, center.z));
        }

        public static void AppendBeamBetween(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 start, Vector3 end, float width, float depth)
        {
            Vector3 dir = end - start;
            float len = dir.magnitude;
            if (len < 0.0005f) return;
            dir /= len;

            Vector3 refUp = Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.92f ? Vector3.forward : Vector3.up;
            Vector3 sideA = Vector3.Cross(refUp, dir).normalized * (width * 0.5f);
            Vector3 sideB = Vector3.Cross(dir, sideA).normalized * (depth * 0.5f);

            Vector3[] c0 = { start - sideA - sideB, start + sideA - sideB, start + sideA + sideB, start - sideA + sideB };
            Vector3[] c1 = { end - sideA - sideB, end + sideA - sideB, end + sideA + sideB, end - sideA + sideB };
            Vector3[] sideNormals = { -sideB.normalized, sideA.normalized, sideB.normalized, -sideA.normalized };

            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                AddFaceQuad(verts, uvs, tris, c0[i], c1[i], c1[next], c0[next], sideNormals[i],
                    new Vector2(0f, 0f), new Vector2(0f, len), new Vector2(0.3f, len), new Vector2(0.3f, 0f));
            }
            AddFaceQuad(verts, uvs, tris, c0[3], c0[2], c0[1], c0[0], -dir, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            AddFaceQuad(verts, uvs, tris, c1[0], c1[1], c1[2], c1[3], dir, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }

        public static void AppendTaperedBoxSection(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            float y0, float y1, float hw0, float hd0, float hw1, float hd1,
            float uvScale = 1f, bool capBottom = false, bool capTop = false, Vector2? offsetXZ = null)
        {
            float ox = offsetXZ.HasValue ? offsetXZ.Value.x : 0f;
            float oz = offsetXZ.HasValue ? offsetXZ.Value.y : 0f;

            Vector3 b0 = new Vector3(ox - hw0, y0, oz - hd0);
            Vector3 b1 = new Vector3(ox + hw0, y0, oz - hd0);
            Vector3 b2 = new Vector3(ox + hw0, y0, oz + hd0);
            Vector3 b3 = new Vector3(ox - hw0, y0, oz + hd0);

            Vector3 t0 = new Vector3(ox - hw1, y1, oz - hd1);
            Vector3 t1 = new Vector3(ox + hw1, y1, oz - hd1);
            Vector3 t2 = new Vector3(ox + hw1, y1, oz + hd1);
            Vector3 t3 = new Vector3(ox - hw1, y1, oz + hd1);

            float h = (y1 - y0) * uvScale;
            float uw = hw0 * 2f * uvScale;
            float ud = hd0 * 2f * uvScale;

            AddFaceQuad(verts, uvs, tris, b0, t0, t1, b1, Vector3.back, Vector2.zero, new Vector2(0f, h), new Vector2(uw, h), new Vector2(uw, 0f));
            AddFaceQuad(verts, uvs, tris, b1, t1, t2, b2, Vector3.right, Vector2.zero, new Vector2(0f, h), new Vector2(ud, h), new Vector2(ud, 0f));
            AddFaceQuad(verts, uvs, tris, b2, t2, t3, b3, Vector3.forward, Vector2.zero, new Vector2(0f, h), new Vector2(uw, h), new Vector2(uw, 0f));
            AddFaceQuad(verts, uvs, tris, b3, t3, t0, b0, Vector3.left, Vector2.zero, new Vector2(0f, h), new Vector2(ud, h), new Vector2(ud, 0f));

            if (capTop)
            {
                AddFaceQuad(verts, uvs, tris, t0, t3, t2, t1, Vector3.up, Vector2.zero, new Vector2(0f, ud), new Vector2(uw, ud), new Vector2(uw, 0f));
            }
            if (capBottom)
            {
                AddFaceQuad(verts, uvs, tris, b3, b0, b1, b2, Vector3.down, Vector2.zero, new Vector2(0f, ud), new Vector2(uw, ud), new Vector2(uw, 0f));
            }
        }

        public static void AppendLathedRings(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            float[] ys, float[] radii, int segs, bool capBottom, bool capTop)
        {
            int ringStart = verts.Count;
            int ringStride = segs + 1;
            float minY = ys[0];
            float spanY = Mathf.Max(0.001f, ys[ys.Length - 1] - minY);

            for (int r = 0; r < ys.Length; r++)
            {
                float v = (ys[r] - minY) / spanY;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * radii[r], ys[r], Mathf.Sin(a) * radii[r]));
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = ringStart + r * ringStride;
                int r1 = ringStart + (r + 1) * ringStride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s;
                    int v01 = r0 + s + 1;
                    int v10 = r1 + s;
                    int v11 = r1 + s + 1;
                    // Outward winding verified for Unity LH lathe (+Y up, +theta left)
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            if (capBottom && radii[0] > 0.001f)
            {
                int cIdx = verts.Count;
                verts.Add(new Vector3(0f, ys[0], 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s < segs; s++)
                {
                    float a0 = (s / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                    int i0 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a0) * radii[0], ys[0], Mathf.Sin(a0) * radii[0]));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.4f, 0.5f + Mathf.Sin(a0) * 0.4f));
                    int i1 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a1) * radii[0], ys[0], Mathf.Sin(a1) * radii[0]));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.4f, 0.5f + Mathf.Sin(a1) * 0.4f));
                    tris.Add(cIdx); tris.Add(i0); tris.Add(i1);
                }
            }

            if (capTop && radii[radii.Length - 1] > 0.001f)
            {
                int top = ys.Length - 1;
                int cIdx = verts.Count;
                verts.Add(new Vector3(0f, ys[top], 0f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int s = 0; s < segs; s++)
                {
                    float a0 = (s / (float)segs) * Mathf.PI * 2f;
                    float a1 = ((s + 1) / (float)segs) * Mathf.PI * 2f;
                    int i0 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a0) * radii[top], ys[top], Mathf.Sin(a0) * radii[top]));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a0) * 0.4f, 0.5f + Mathf.Sin(a0) * 0.4f));
                    int i1 = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a1) * radii[top], ys[top], Mathf.Sin(a1) * radii[top]));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a1) * 0.4f, 0.5f + Mathf.Sin(a1) * 0.4f));
                    tris.Add(cIdx); tris.Add(i1); tris.Add(i0);
                }
            }
        }

        public static void AddFaceQuad(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3,
            Vector3 desiredOutwardNormal,
            Vector2 uv0, Vector2 uv1, Vector2 uv2, Vector2 uv3)
        {
            int i = verts.Count;
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, desiredOutwardNormal) >= 0f)
            {
                verts.Add(p0); uvs.Add(uv0);
                verts.Add(p1); uvs.Add(uv1);
                verts.Add(p2); uvs.Add(uv2);
                verts.Add(p3); uvs.Add(uv3);
            }
            else
            {
                verts.Add(p0); uvs.Add(uv0);
                verts.Add(p3); uvs.Add(uv3);
                verts.Add(p2); uvs.Add(uv2);
                verts.Add(p1); uvs.Add(uv1);
            }
            tris.Add(i + 0); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i + 0); tris.Add(i + 2); tris.Add(i + 3);
        }

        public static void AddOrientedTri(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 p0, Vector3 p1, Vector3 p2,
            Vector3 desiredOutwardNormal,
            Vector2 uv0, Vector2 uv1, Vector2 uv2)
        {
            int i = verts.Count;
            Vector3 n = Vector3.Cross(p1 - p0, p2 - p0);
            if (Vector3.Dot(n, desiredOutwardNormal) >= 0f)
            {
                verts.Add(p0); uvs.Add(uv0);
                verts.Add(p1); uvs.Add(uv1);
                verts.Add(p2); uvs.Add(uv2);
            }
            else
            {
                verts.Add(p0); uvs.Add(uv0);
                verts.Add(p2); uvs.Add(uv2);
                verts.Add(p1); uvs.Add(uv1);
            }
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        public static Mesh BuildMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
