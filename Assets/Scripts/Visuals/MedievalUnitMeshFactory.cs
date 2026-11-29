using System.Collections.Generic;
using UnityEngine;

namespace SunnySettlers.Visuals
{
    /// <summary>
    /// Procedural character & gear mesh factory generating charming yet realistic medieval
    /// humanoid anatomy, tunics, armor, hairstyles, headgear, weapons, craftsman tools, and cargo.
    /// Zero colliders are created on visual meshes.
    /// </summary>
    public static class MedievalUnitMeshFactory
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

        // ---- Anatomy & Clothing ----

        /// <summary>
        /// Soft, charming stylized medieval human head (neck y=0, warm full cheeks, gentle nose, rounded crown y=0.30).
        /// </summary>
        public static Mesh CreateSculptedHeadMesh()
        {
            const string key = "unit_head_v2";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            float[] ys = { -0.02f, 0.03f, 0.065f, 0.115f, 0.17f, 0.228f, 0.278f, 0.302f };
            float[] zcs = { -0.004f, -0.004f, 0.009f, 0.014f, 0.008f, 0.000f, -0.006f, -0.008f };
            float[] rxs = { 0.064f, 0.062f, 0.096f, 0.118f, 0.119f, 0.108f, 0.074f, 0.018f };
            float[] rzs = { 0.064f, 0.064f, 0.100f, 0.120f, 0.122f, 0.114f, 0.076f, 0.018f };

            const int segs = 18;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            int stride = segs + 1;
            for (int r = 0; r < ys.Length; r++)
            {
                float v = r / (float)(ys.Length - 1);
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    float cosA = Mathf.Cos(a);
                    float sinA = Mathf.Sin(a);
                    float x = cosA * rxs[r];
                    float z = zcs[r] + sinA * rzs[r];

                    float frontFactor = Mathf.Clamp01(sinA);
                    if (r == 2 && frontFactor > 0.35f)
                    {
                        z += (frontFactor - 0.35f) * 0.014f;
                    }
                    if (r == 3 && frontFactor > 0.84f)
                    {
                        // Cute delicate sculpted button nose
                        float nose = Mathf.Pow((frontFactor - 0.84f) / 0.16f, 1.4f);
                        z += nose * 0.020f;
                    }
                    if (r == 4 && frontFactor > 0.72f)
                    {
                        z += (frontFactor - 0.72f) * 0.012f;
                    }

                    verts.Add(new Vector3(x, ys[r], z));
                    uvs.Add(new Vector2(u, v));
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride;
                int r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_UnitHead", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Subtle warm smiling lip curve sitting cleanly proud of face (+Z chin front).
        /// </summary>
        public static Mesh CreateSmileMesh()
        {
            const string key = "unit_smile_v2";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3[] pts =
            {
                new Vector3(-0.026f, 0.094f, 0.124f),
                new Vector3(0f, 0.085f, 0.132f),
                new Vector3(0.026f, 0.094f, 0.124f)
            };
            AppendBeamRing(verts, uvs, tris, pts, new[] { 0.0040f, 0.0062f, 0.0040f }, 6);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_UnitSmile", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Compact tailored medieval neckline collar / scarf hugging neck & upper collarbone cleanly.
        /// </summary>
        public static Mesh CreateNeckCowlCollarMesh()
        {
            const string key = "unit_neck_cowl_v2";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0.420f, 0.455f, 0.485f, 0.512f };
            float[] rxs = { 0.150f, 0.134f, 0.104f, 0.080f };
            float[] rzs = { 0.122f, 0.110f, 0.092f, 0.078f };
            const int segs = 16;
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    float sinA = Mathf.Sin(a);
                    float y = ys[r];
                    if (r == 0 && sinA > 0f) y -= sinA * 0.032f; // cozy pointed front scarf fold
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], y, sinA * rzs[r]));
                    uvs.Add(new Vector2(u, r / 3f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_NeckCowl", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted hairstyle cap with fuller framing side locks, soft bangs, and nape hair.
        /// </summary>
        public static Mesh CreateHairCapMesh(int style)
        {
            string key = $"unit_hair_v2:{style}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0.065f, 0.14f, 0.21f, 0.27f, 0.308f };
            float[] mults = { 0.99f, 1.07f, 1.10f, 1.00f, 0.42f };
            float backLength = style == 1 ? 0.035f : 0.075f;
            const int segs = 18;
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                float y = ys[r];
                float baseRx = (r == 4 ? 0.068f : 0.123f) * mults[r];
                float baseRz = (r == 4 ? 0.070f : 0.127f) * mults[r];
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float cosA = Mathf.Cos(a);
                    float sinA = Mathf.Sin(a);
                    float x = cosA * baseRx;
                    float z = sinA * baseRz - 0.008f;
                    float localY = y;

                    if (sinA > 0.28f && r < 2)
                    {
                        float bangWave = (style == 2) ? Mathf.Sin(cosA * 6f) * 0.012f : -Mathf.Abs(cosA) * 0.010f;
                        localY = Mathf.Lerp(localY, 0.212f + bangWave, (sinA - 0.28f) / 0.72f);
                    }
                    else if (sinA < -0.25f && r == 0)
                    {
                        localY -= backLength;
                    }

                    verts.Add(new Vector3(x, localY, z));
                    uvs.Add(new Vector2(s / (float)segs, r / 4f));
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride;
                int r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh($"M_UnitHair_{style}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted full medieval beard & mustache framing mouth cleanly.
        /// </summary>
        public static Mesh CreateBeardMesh()
        {
            const string key = "unit_beard_v2";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { -0.048f, 0.005f, 0.056f, 0.098f };
            float[] rxs = { 0.030f, 0.068f, 0.094f, 0.086f };
            float[] rzs = { 0.026f, 0.052f, 0.064f, 0.052f };
            float[] zc = { 0.094f, 0.084f, 0.072f, 0.068f };

            const int segs = 12;
            int stride = segs + 1;
            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], ys[r], zc[r] + Mathf.Sin(a) * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 3f));
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride;
                int r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_UnitBeard", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Authentic softly draped wool craftsman beret/cap with headband cuff for medieval builders.
        /// </summary>
        public static Mesh CreateCraftsmanBeretMesh()
        {
            const string key = "unit_craftsman_beret_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 16;

            float[] ys = { 0.21f, 0.238f, 0.265f, 0.305f, 0.335f, 0.345f };
            float[] rxs = { 0.124f, 0.128f, 0.158f, 0.152f, 0.092f, 0.022f };
            float[] rzs = { 0.128f, 0.132f, 0.162f, 0.156f, 0.096f, 0.022f };
            float[] xcs = { 0.000f, 0.002f, 0.018f, 0.026f, 0.016f, 0.008f };
            float[] zcs = { -0.006f, -0.006f, -0.010f, -0.012f, -0.010f, -0.008f };
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(xcs[r] + Mathf.Cos(a) * rxs[r], ys[r], zcs[r] + Mathf.Sin(a) * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 5f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_CraftsmanBeret", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted medieval torso & flared knee-grazing tunic skirt anchored at hip y=0 (skirt hem y=-0.10..shoulder y=0.45..collar y=0.51).
        /// </summary>
        public static Mesh CreateMedievalTorsoTunicMesh(bool hasFlaredSkirt, bool bulkyArmor)
        {
            string key = $"torso:{hasFlaredSkirt}:{bulkyArmor}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float armorPad = bulkyArmor ? 0.022f : 0f;
            float skirtBot = hasFlaredSkirt ? -0.10f : -0.02f;
            float skirtRx = hasFlaredSkirt ? 0.21f : 0.175f;
            float skirtRz = hasFlaredSkirt ? 0.155f : 0.130f;

            float[] ys = { skirtBot, 0.01f, 0.12f, 0.27f, 0.41f, 0.47f, 0.51f };
            float[] rxs = { skirtRx, 0.178f, 0.152f + armorPad * 0.5f, 0.188f + armorPad, 0.205f + armorPad, 0.125f, 0.078f };
            float[] rzs = { skirtRz, 0.135f, 0.114f + armorPad * 0.5f, 0.132f + armorPad, 0.126f + armorPad, 0.095f, 0.076f };

            const int segs = 16;
            int stride = segs + 1;
            for (int r = 0; r < ys.Length; r++)
            {
                float v = r / (float)(ys.Length - 1);
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    float pleat = (hasFlaredSkirt && r <= 1) ? 1f + Mathf.Cos(a * 6f) * 0.055f : 1f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r] * pleat, ys[r], Mathf.Sin(a) * rzs[r] * pleat));
                    uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride;
                int r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            // Cap bottom skirt inside shadow edge so under-angles look clean
            int bCenter = verts.Count;
            verts.Add(new Vector3(0f, skirtBot + 0.02f, 0f));
            uvs.Add(new Vector2(0.5f, 0.5f));
            for (int s = 0; s < segs; s++)
            {
                tris.Add(bCenter); tris.Add(s); tris.Add(s + 1);
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh($"M_Torso_{hasFlaredSkirt}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Cinch belt loop hugging torso waist around y=0.11.
        /// </summary>
        public static Mesh CreateBeltMesh(float rx = 0.162f, float rz = 0.122f, float height = 0.075f)
        {
            string key = $"belt:{rx:F3}:{rz:F3}:{height:F3}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float hh = height * 0.5f;
            float[] ys = { -hh, 0f, hh };
            float[] rxs = { rx * 1.02f, rx * 1.04f, rx };
            float[] rzs = { rz * 1.02f, rz * 1.04f, rz };
            const int segs = 16;
            int stride = segs + 1;
            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], ys[r], Mathf.Sin(a) * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 2f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_Belt", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Organically curved medieval tunic sleeve with gentle natural elbow bend and gathered wrist cuff.
        /// </summary>
        public static Mesh CreateArmSleeveMesh(bool leftSide = true)
        {
            string key = $"unit_arm_sleeve_v2:{leftSide}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float sx = leftSide ? -1f : 1f;
            Vector3[] pts =
            {
                new Vector3(sx * -0.015f, 0.025f, 0.00f),
                new Vector3(sx * 0.006f, -0.04f, -0.004f),
                new Vector3(sx * 0.020f, -0.14f, -0.012f),
                new Vector3(sx * 0.008f, -0.225f, 0.016f),
                new Vector3(0f, -0.258f, 0.030f),
                new Vector3(0f, -0.268f, 0.032f)
            };
            float[] rs = { 0.046f, 0.058f, 0.053f, 0.055f, 0.056f, 0.040f };
            AppendBeamRing(verts, uvs, tris, pts, rs, 10);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh($"M_ArmSleeve_{leftSide}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted compact hand attached near y=-0.295, z=0.032 on curved arm pivot.
        /// </summary>
        public static Mesh CreateSculptedHandMesh()
        {
            const string key = "unit_hand_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float[] ys = { -0.05f, -0.025f, 0.015f, 0.045f };
            float[] rs = { 0.022f, 0.044f, 0.042f, 0.034f };
            MedievalBuildingMeshFactory.AppendLathedRings(verts, uvs, tris, ys, rs, 10, true, true);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_Hand", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Tapered medieval trousered hose leg extending from hip y=0 down to boot top y=-0.27.
        /// </summary>
        public static Mesh CreateUnitLegMesh()
        {
            const string key = "unit_leg_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float[] ys = { -0.27f, -0.16f, -0.06f, 0.02f };
            float[] rs = { 0.054f, 0.060f, 0.070f, 0.052f };
            MedievalBuildingMeshFactory.AppendLathedRings(verts, uvs, tris, ys, rs, 10, true, true);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_LegHose", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Smooth Z-lofted rounded medieval leather turnshoe boot anchored cleanly so flat sole rests at y=-0.44.
        /// </summary>
        public static Mesh CreateMedievalBootMesh()
        {
            const string key = "unit_boot_v2";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Soft cuffed ankle shaft (y=-0.22 to -0.38)
            float[] ys = { -0.38f, -0.30f, -0.250f, -0.228f, -0.218f };
            float[] rs = { 0.060f, 0.057f, 0.068f, 0.070f, 0.054f };
            MedievalBuildingMeshFactory.AppendLathedRings(verts, uvs, tris, ys, rs, 12, true, true);

            // Smooth Z-lofted rounded foot from heel (-Z) to curved toe cap (+Z), resting cleanly at y = -0.44
            float[] zs = { -0.064f, -0.030f, 0.025f, 0.085f, 0.132f, 0.155f };
            float[] cys = { -0.402f, -0.398f, -0.398f, -0.406f, -0.418f, -0.428f };
            float[] rxs = { 0.038f, 0.060f, 0.062f, 0.058f, 0.044f, 0.018f };
            float[] rys = { 0.038f, 0.042f, 0.042f, 0.034f, 0.022f, 0.012f };
            AppendRoundedFootMesh(verts, uvs, tris, zs, cys, rxs, rys, 12);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_MedievalBoot", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        private static void AppendRoundedFootMesh(
            List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            float[] zs, float[] cys, float[] rxs, float[] rys, int segs)
        {
            int startVert = verts.Count;
            int stride = segs + 1;
            for (int r = 0; r < zs.Length; r++)
            {
                float v = r / (float)(zs.Length - 1);
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    float y = cys[r] + Mathf.Sin(a) * rys[r];
                    if (y < -0.44f) y = -0.44f; // flat sole contact at ground!
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], y, zs[r]));
                    uvs.Add(new Vector2(u, v));
                }
            }
            int backC = verts.Count; verts.Add(new Vector3(0f, cys[0], zs[0])); uvs.Add(new Vector2(0.5f, 0f));
            int frontC = verts.Count; verts.Add(new Vector3(0f, cys[zs.Length - 1], zs[zs.Length - 1])); uvs.Add(new Vector2(0.5f, 1f));

            for (int r = 0; r < zs.Length - 1; r++)
            {
                int r0 = startVert + r * stride, r1 = startVert + (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v10 = r0 + s + 1, v01 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                }
            }
            int endRow = startVert + (zs.Length - 1) * stride;
            for (int s = 0; s < segs; s++)
            {
                tris.Add(backC); tris.Add(startVert + s + 1); tris.Add(startVert + s);
                tris.Add(frontC); tris.Add(endRow + s); tris.Add(endRow + s + 1);
            }
        }

        /// <summary>
        /// Contoured front craftsman apron draping from chest down below belt along +Z front of torso.
        /// </summary>
        public static Mesh CreateApronMesh()
        {
            const string key = "unit_apron_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Smooth welded curved grids (separate front & back sheets so normals smooth cloth folds cleanly)
            float[] ys = { -0.09f, 0.02f, 0.12f, 0.24f, 0.37f };
            float[] halfAng = { 0.88f, 0.82f, 0.76f, 0.66f, 0.54f };
            float[] radX = { 0.216f, 0.184f, 0.162f, 0.194f, 0.200f };
            float[] radZ = { 0.166f, 0.146f, 0.126f, 0.144f, 0.138f };
            const int cols = 8;
            float thick = 0.012f;

            int stride = cols + 1;
            int frontBase = verts.Count;
            for (int r = 0; r < ys.Length; r++)
            {
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float a = Mathf.PI * 0.5f + Mathf.Lerp(-halfAng[r], halfAng[r], u);
                    Vector3 n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)).normalized;
                    Vector3 pt = new Vector3(Mathf.Cos(a) * radX[r], ys[r], Mathf.Sin(a) * radZ[r]);
                    verts.Add(pt + n * thick);
                    uvs.Add(new Vector2(u, r / (float)(ys.Length - 1)));
                }
            }
            int backBase = verts.Count;
            for (int r = 0; r < ys.Length; r++)
            {
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float a = Mathf.PI * 0.5f + Mathf.Lerp(-halfAng[r], halfAng[r], u);
                    Vector3 pt = new Vector3(Mathf.Cos(a) * radX[r], ys[r], Mathf.Sin(a) * radZ[r]);
                    verts.Add(pt);
                    uvs.Add(new Vector2(u, r / (float)(ys.Length - 1)));
                }
            }

            // Note: u goes from right-front (+X at a=PI/2-halfAng? Actually cos(PI/2-h)>0 = +X -> cos(PI/2+h)<0 = -X).
            // Viewed from +Z front looking at chest: +X is left, -X is right. Vertical +Y is up.
            // Outward +Z clockwise: (r, c+1) [BL] -> (r+1, c+1) [TL] -> (r+1, c) [TR] -> (r, c) [BR]
            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int f00 = frontBase + r * stride + c;
                    int f10 = frontBase + r * stride + c + 1;
                    int f01 = frontBase + (r + 1) * stride + c;
                    int f11 = frontBase + (r + 1) * stride + c + 1;
                    tris.Add(f10); tris.Add(f11); tris.Add(f01);
                    tris.Add(f10); tris.Add(f01); tris.Add(f00);

                    int b00 = backBase + r * stride + c;
                    int b10 = backBase + r * stride + c + 1;
                    int b01 = backBase + (r + 1) * stride + c;
                    int b11 = backBase + (r + 1) * stride + c + 1;
                    tris.Add(b00); tris.Add(b01); tris.Add(b11);
                    tris.Add(b00); tris.Add(b11); tris.Add(b10);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_Apron", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Draped double-sided medieval shoulder capelet/cloak wrapping back (-Z) of shoulders down to mid-thigh.
        /// </summary>
        public static Mesh CreateShoulderCloakMesh(float length = 0.46f)
        {
            string key = $"cloak:{length:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float topY = 0.44f;
            float botY = topY - length;
            float[] ys = { botY, Mathf.Lerp(botY, topY, 0.45f), Mathf.Lerp(botY, topY, 0.82f), topY };
            float[] spreads = { 1.15f, 1.08f, 0.96f, 0.85f };
            float[] rxs = { 0.25f, 0.23f, 0.21f, 0.16f };
            float[] rzs = { 0.21f, 0.18f, 0.15f, 0.12f };
            const int cols = 8;
            float thick = 0.015f;

            Vector3[,] outer = new Vector3[ys.Length, cols + 1];
            Vector3[,] inner = new Vector3[ys.Length, cols + 1];
            for (int r = 0; r < ys.Length; r++)
            {
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols;
                    float a = -Mathf.PI * 0.5f + Mathf.Lerp(-spreads[r], spreads[r], u);
                    Vector3 n = new Vector3(Mathf.Cos(a), -0.15f, Mathf.Sin(a)).normalized;
                    float wave = Mathf.Sin(u * Mathf.PI * 3f) * (1f - r / 3f) * 0.016f;
                    Vector3 p = new Vector3(Mathf.Cos(a) * rxs[r], ys[r], Mathf.Sin(a) * rzs[r] - (1f - r / 3f) * 0.04f + wave);
                    outer[r, c] = p + n * thick;
                    inner[r, c] = p;
                }
            }

            for (int r = 0; r < ys.Length - 1; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    Vector2 uv00 = new Vector2(c / (float)cols, r / 3f);
                    Vector2 uv10 = new Vector2((c + 1) / (float)cols, r / 3f);
                    Vector2 uv01 = new Vector2(c / (float)cols, (r + 1) / 3f);
                    Vector2 uv11 = new Vector2((c + 1) / (float)cols, (r + 1) / 3f);

                    MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, outer[r, c + 1], outer[r + 1, c + 1], outer[r + 1, c], outer[r, c], Vector3.back, uv10, uv11, uv01, uv00);
                    MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, inner[r, c], inner[r + 1, c], inner[r + 1, c + 1], inner[r, c + 1], Vector3.forward, uv00, uv01, uv11, uv10);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_ShoulderCloak", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sculpted medieval steel breastplate cuirass hugging torso with subtle medial ridge & waist fauld.
        /// </summary>
        public static Mesh CreateBreastplateMesh()
        {
            const string key = "unit_breastplate_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float[] ys = { 0.13f, 0.20f, 0.30f, 0.40f, 0.46f };
            float[] rxs = { 0.172f, 0.194f, 0.214f, 0.205f, 0.138f };
            float[] rzs = { 0.130f, 0.145f, 0.158f, 0.140f, 0.105f };
            const int segs = 16;
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f;
                    float sinA = Mathf.Sin(a);
                    float ridge = (sinA > 0.72f && r >= 1 && r <= 3) ? (sinA - 0.72f) * 0.036f : 0f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], ys[r], sinA * rzs[r] + ridge));
                    uvs.Add(new Vector2(u, r / 4f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_Breastplate", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Layered curved steel shoulder pauldron anchored at upper arm pivot.
        /// </summary>
        public static Mesh CreateShoulderPauldronMesh(bool leftSide)
        {
            string key = $"pauldron:{leftSide}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float sx = leftSide ? -1f : 1f;

            // 2 curved plates layered down outer upper arm
            for (int plate = 0; plate < 2; plate++)
            {
                float yTop = 0.06f - plate * 0.065f;
                float yBot = yTop - 0.085f;
                float rIn = 0.072f + plate * 0.008f;
                float rOut = 0.095f - plate * 0.004f;
                for (int i = 0; i < 4; i++)
                {
                    float a0 = Mathf.Lerp(-1.15f, 1.15f, i / 4f);
                    float a1 = Mathf.Lerp(-1.15f, 1.15f, (i + 1) / 4f);
                    Vector3 t0 = new Vector3(sx * Mathf.Cos(a0) * rIn, yTop, Mathf.Sin(a0) * rIn);
                    Vector3 t1 = new Vector3(sx * Mathf.Cos(a1) * rIn, yTop, Mathf.Sin(a1) * rIn);
                    Vector3 b0 = new Vector3(sx * Mathf.Cos(a0) * rOut, yBot, Mathf.Sin(a0) * rOut);
                    Vector3 b1 = new Vector3(sx * Mathf.Cos(a1) * rOut, yBot, Mathf.Sin(a1) * rOut);
                    Vector3 outN = new Vector3(sx * Mathf.Cos((a0 + a1) * 0.5f), 0.35f, Mathf.Sin((a0 + a1) * 0.5f)).normalized;

                    MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, b0, t0, t1, b1, outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                    MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, t0, b0, b1, t1, -outN, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh($"M_Pauldron_{leftSide}", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        // ---- Sculpted Medieval Headgear ----

        /// <summary>
        /// Organic woven medieval straw harvest hat (gently undulating brim + tapered crown).
        /// </summary>
        public static Mesh CreateStrawHarvestHatMesh(float brimRadius = 0.24f, float crownHeight = 0.13f)
        {
            string key = $"strawhat:{brimRadius:F2}:{crownHeight:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 16;

            float[] rList = { brimRadius, brimRadius * 0.68f, 0.125f, 0.112f, 0.088f, 0.02f };
            float[] yList = { -0.02f, 0.015f, 0.028f, crownHeight * 0.55f, crownHeight * 0.92f, crownHeight };
            int stride = segs + 1;

            // Top surface + underside rim (duplicated inner ring for clean shading)
            for (int r = 0; r < rList.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float brimDip = (r == 0) ? -Mathf.Abs(Mathf.Sin(a)) * 0.014f : 0f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rList[r], yList[r] + brimDip, Mathf.Sin(a) * rList[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 5f));
                }
            }
            for (int r = 0; r < rList.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }
            // Brim underside
            int uStart = verts.Count;
            for (int r = 0; r < 3; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float brimDip = (r == 0) ? -Mathf.Abs(Mathf.Sin(a)) * 0.014f : 0f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rList[r], yList[r] + brimDip - 0.008f, Mathf.Sin(a) * rList[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 2f));
                }
            }
            for (int r = 0; r < 2; r++)
            {
                int r0 = uStart + r * stride, r1 = uStart + (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v11); tris.Add(v10);
                    tris.Add(v00); tris.Add(v01); tris.Add(v11);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_StrawHat", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Soft draped medieval cloth hood/coif wrapping crown & nape with liripipe tail.
        /// </summary>
        public static Mesh CreateMedievalHoodMesh()
        {
            const string key = "unit_hood_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 14;
            float[] ys = { 0.14f, 0.21f, 0.28f, 0.32f };
            float[] rxs = { 0.125f, 0.128f, 0.115f, 0.045f };
            float[] rzs = { 0.130f, 0.135f, 0.125f, 0.055f };
            float[] zcs = { -0.015f, -0.015f, -0.025f, -0.065f };
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float sinA = Mathf.Sin(a);
                    float yVal = ys[r];
                    if (sinA > 0.25f && r == 0) yVal = Mathf.Lerp(yVal, 0.23f, (sinA - 0.25f) / 0.75f);
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], yVal, zcs[r] + sinA * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 3f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }
            // Short drooping hood tail (-Z)
            Vector3[] tail =
            {
                new Vector3(0f, 0.29f, -0.10f),
                new Vector3(0f, 0.25f, -0.17f),
                new Vector3(0f, 0.18f, -0.22f)
            };
            AppendBeamRing(verts, uvs, tris, tail, new[] { 0.048f, 0.032f, 0.014f }, 6);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_MedievalHood", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Turned-brim medieval ranger bycocket cap with swept peak (+Z/-Z) + separate curved feather builder.
        /// </summary>
        public static Mesh CreateBycocketHatMesh()
        {
            const string key = "unit_bycocket_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 16;

            float[] ys = { 0.19f, 0.23f, 0.29f, 0.34f, 0.36f };
            float[] rxs = { 0.165f, 0.125f, 0.108f, 0.068f, 0.020f };
            float[] rzs = { 0.195f, 0.145f, 0.130f, 0.092f, 0.035f };
            float[] zcs = { 0.01f, -0.01f, -0.025f, -0.055f, -0.095f };
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float sinA = Mathf.Sin(a);
                    float y = ys[r];
                    // Turned-up brim sides, pointed peak toward +Z
                    if (r == 0) y += Mathf.Abs(Mathf.Cos(a)) * 0.028f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], y, zcs[r] + sinA * rzs[r] + (r == 0 && sinA > 0.5f ? 0.03f : 0f)));
                    uvs.Add(new Vector2(s / (float)segs, r / 4f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_BycocketHat", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Authentic medieval steel kettle/sallet helmet with domed skull, medial ridge, and sloped protective brim.
        /// </summary>
        public static Mesh CreateKettleHelmetMesh()
        {
            const string key = "unit_kettlehelm_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 16;

            // Flared sloped brim up to domed steel crown
            float[] ys = { 0.175f, 0.215f, 0.225f, 0.27f, 0.32f, 0.345f };
            float[] rxs = { 0.185f, 0.130f, 0.125f, 0.122f, 0.094f, 0.022f };
            float[] rzs = { 0.205f, 0.140f, 0.134f, 0.130f, 0.100f, 0.024f };
            float[] zcs = { -0.01f, -0.005f, -0.005f, -0.006f, -0.006f, -0.006f };
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], ys[r], zcs[r] + Mathf.Sin(a) * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r / 5f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }
            // Underside brim shadow surface
            int u0 = verts.Count;
            for (int r = 0; r < 2; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], ys[r] - 0.008f, zcs[r] + Mathf.Sin(a) * rzs[r]));
                    uvs.Add(new Vector2(s / (float)segs, r));
                }
            }
            for (int s = 0; s < segs; s++)
            {
                int v00 = u0 + s, v01 = u0 + s + 1, v10 = u0 + stride + s, v11 = u0 + stride + s + 1;
                tris.Add(v00); tris.Add(v11); tris.Add(v10);
                tris.Add(v00); tris.Add(v01); tris.Add(v11);
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_KettleHelm", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Sweeping double-sided crest plume or hat feather (duplicated left+right verts).
        /// </summary>
        public static Mesh CreateSweepingPlumeMesh(float length = 0.24f, float height = 0.16f)
        {
            string key = $"plume:{length:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 5;

            for (int side = -1; side <= 1; side += 2)
            {
                int baseV = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    float z = Mathf.Lerp(0.06f, -length, u);
                    float yBot = Mathf.Sin(u * Mathf.PI) * 0.03f;
                    float arch = Mathf.Sin(u * Mathf.PI * 0.85f) * height + 0.03f;
                    verts.Add(new Vector3(0f, yBot, z)); uvs.Add(new Vector2(u, 0f));
                    verts.Add(new Vector3(0f, arch, z - 0.03f * u)); uvs.Add(new Vector2(u, 1f));
                }
                for (int i = 0; i < segs; i++)
                {
                    int r0 = baseV + i * 2, r1 = baseV + (i + 1) * 2;
                    if (side < 0)
                    {
                        tris.Add(r0); tris.Add(r1 + 1); tris.Add(r1);
                        tris.Add(r0); tris.Add(r0 + 1); tris.Add(r1 + 1);
                    }
                    else
                    {
                        tris.Add(r0); tris.Add(r1); tris.Add(r1 + 1);
                        tris.Add(r0); tris.Add(r1 + 1); tris.Add(r0 + 1);
                    }
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_Plume", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Angler sou'wester sloped oilskin rain hat with extended rear neck cape.
        /// </summary>
        public static Mesh CreateAnglerOilskinHatMesh()
        {
            const string key = "unit_anglerhat_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int segs = 16;

            float[] ys = { 0.18f, 0.22f, 0.29f, 0.325f };
            float[] rxs = { 0.175f, 0.125f, 0.105f, 0.025f };
            float[] rzs = { 0.195f, 0.130f, 0.110f, 0.025f };
            int stride = segs + 1;

            for (int r = 0; r < ys.Length; r++)
            {
                for (int s = 0; s <= segs; s++)
                {
                    float a = (s / (float)segs) * Mathf.PI * 2f;
                    float sinA = Mathf.Sin(a);
                    float y = ys[r];
                    float zExt = 0f;
                    // Sloped downward at back (-Z) to shed rain off collar
                    if (r == 0 && sinA < 0f)
                    {
                        y += sinA * 0.045f;
                        zExt = sinA * 0.045f;
                    }
                    verts.Add(new Vector3(Mathf.Cos(a) * rxs[r], y, sinA * rzs[r] + zExt));
                    uvs.Add(new Vector2(s / (float)segs, r / 3f));
                }
            }
            for (int r = 0; r < ys.Length - 1; r++)
            {
                int r0 = r * stride, r1 = (r + 1) * stride;
                for (int s = 0; s < segs; s++)
                {
                    int v00 = r0 + s, v01 = r0 + s + 1, v10 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                }
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_AnglerHat", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        // ---- Realistic Medieval Weapons, Tools & Backpacks ----

        /// <summary>
        /// Diamond-section medieval arming sword blade extending along +Z from crossguard (z=0) to needle point (z=length).
        /// </summary>
        public static Mesh CreateArmingSwordBladeMesh(float length = 0.50f, float baseHalfW = 0.036f, float spineThick = 0.018f)
        {
            string key = $"sword_blade:{length:F2}:{baseHalfW:F3}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float midZ = length * 0.72f;
            float midHalfW = baseHalfW * 0.78f;

            // Diamond 4-facet blade cross section along Z -> crisp steel highlight ridge!
            Vector3 bL = new Vector3(-baseHalfW, 0f, 0f), bR = new Vector3(baseHalfW, 0f, 0f);
            Vector3 bT = new Vector3(0f, spineThick, 0f), bB = new Vector3(0f, -spineThick, 0f);
            Vector3 mL = new Vector3(-midHalfW, 0f, midZ), mR = new Vector3(midHalfW, 0f, midZ);
            Vector3 mT = new Vector3(0f, spineThick * 0.8f, midZ), mB = new Vector3(0f, -spineThick * 0.8f, midZ);
            Vector3 tip = new Vector3(0f, 0f, length);

            // Body facets
            MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, bL, mL, mT, bT, new Vector3(-0.6f, 0.8f, 0f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, bT, mT, mR, bR, new Vector3(0.6f, 0.8f, 0f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, bR, mR, mB, bB, new Vector3(0.6f, -0.8f, 0f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, bB, mB, mL, bL, new Vector3(-0.6f, -0.8f, 0f), Vector2.zero, Vector2.right, Vector2.one, Vector2.up);

            // Tapered needle tip facets
            MedievalBuildingMeshFactory.AddOrientedTri(verts, uvs, tris, mL, tip, mT, new Vector3(-0.5f, 0.7f, 0.3f), Vector2.zero, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddOrientedTri(verts, uvs, tris, mT, tip, mR, new Vector3(0.5f, 0.7f, 0.3f), Vector2.zero, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddOrientedTri(verts, uvs, tris, mR, tip, mB, new Vector3(0.5f, -0.7f, 0.3f), Vector2.zero, Vector2.one, Vector2.up);
            MedievalBuildingMeshFactory.AddOrientedTri(verts, uvs, tris, mB, tip, mL, new Vector3(-0.5f, -0.7f, 0.3f), Vector2.zero, Vector2.one, Vector2.up);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_ArmingSwordBlade", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Forged steel bearded felling axe head protruding +Y/-Y at hand shaft end.
        /// </summary>
        public static Mesh CreateBeardedAxeBladeMesh()
        {
            const string key = "axe_blade_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Blade oriented along Y (cutting edge facing +Y, poll facing -Y) around shaft (z=0)
            Vector3[] innerPoly =
            {
                new Vector3(0f, -0.04f, -0.05f),
                new Vector3(0f, -0.04f, 0.05f),
                new Vector3(0f, 0.06f, 0.04f),
                new Vector3(0f, 0.06f, -0.04f)
            };
            Vector3[] edgePoly =
            {
                new Vector3(0f, 0.16f, -0.09f),
                new Vector3(0f, 0.20f, 0.01f),
                new Vector3(0f, 0.17f, 0.11f),
                new Vector3(0f, 0.09f, 0.11f)
            };

            float thickPoll = 0.024f;
            float thickEdge = 0.004f;

            // Left (-X) & Right (+X) tapered cheeks + cutting bevel
            for (int i = 0; i < 3; i++)
            {
                Vector3 p0L = new Vector3(-thickPoll, innerPoly[i].y, innerPoly[i].z);
                Vector3 p1L = new Vector3(-thickPoll, innerPoly[i + 1].y, innerPoly[i + 1].z);
                Vector3 e0L = new Vector3(-thickEdge, edgePoly[i].y, edgePoly[i].z);
                Vector3 e1L = new Vector3(-thickEdge, edgePoly[i + 1].y, edgePoly[i + 1].z);
                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, p0L, e0L, e1L, p1L, Vector3.left, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

                Vector3 p0R = new Vector3(thickPoll, innerPoly[i].y, innerPoly[i].z);
                Vector3 p1R = new Vector3(thickPoll, innerPoly[i + 1].y, innerPoly[i + 1].z);
                Vector3 e0R = new Vector3(thickEdge, edgePoly[i].y, edgePoly[i].z);
                Vector3 e1R = new Vector3(thickEdge, edgePoly[i + 1].y, edgePoly[i + 1].z);
                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, p1R, e1R, e0R, p0R, Vector3.right, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);

                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, e0L, e0R, e1R, e1L, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }
            // Socket collar around wooden shaft
            MedievalBuildingMeshFactory.AppendBox(verts, uvs, tris, new Vector3(0f, 0.0f, 0f), new Vector3(0.056f, 0.08f, 0.09f));

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_BeardedAxeBlade", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Twin-curved forged iron quarry pickaxe head spanning +/-Y around shaft socket (0,0,0).
        /// </summary>
        public static Mesh CreatePickaxeHeadMesh()
        {
            const string key = "pickaxe_head_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] curve =
            {
                new Vector3(0f, -0.22f, -0.055f),
                new Vector3(0f, -0.10f, -0.012f),
                new Vector3(0f, 0f, 0f),
                new Vector3(0f, 0.10f, -0.012f),
                new Vector3(0f, 0.22f, -0.055f)
            };
            float[] radii = { 0.006f, 0.022f, 0.032f, 0.022f, 0.006f };
            AppendBeamRing(verts, uvs, tris, curve, radii, 6);
            MedievalBuildingMeshFactory.AppendBox(verts, uvs, tris, Vector3.zero, new Vector3(0.058f, 0.072f, 0.078f));

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_PickaxeHead", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Curved yew recurve hunting bow centered at grip (0,0,0), limbs extending +/-Y and sweeping toward -Z.
        /// </summary>
        public static Mesh CreateRecurveBowMesh()
        {
            const string key = "recurve_bow_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] curve =
            {
                new Vector3(0f, -0.44f, -0.15f),
                new Vector3(0f, -0.30f, -0.09f),
                new Vector3(0f, -0.14f, -0.015f),
                new Vector3(0f, 0f, 0.01f),
                new Vector3(0f, 0.14f, -0.015f),
                new Vector3(0f, 0.30f, -0.09f),
                new Vector3(0f, 0.44f, -0.15f)
            };
            float[] radii = { 0.008f, 0.015f, 0.020f, 0.024f, 0.020f, 0.015f, 0.008f };
            AppendBeamRing(verts, uvs, tris, curve, radii, 6);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_RecurveBow", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Long curved crescent steel harvest scythe blade sweeping -X/+Z from tip of wooden snath.
        /// </summary>
        public static Mesh CreateScytheBladeMesh()
        {
            const string key = "scythe_blade_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] spine =
            {
                new Vector3(0.02f, 0f, 0.0f),
                new Vector3(-0.14f, 0.01f, 0.06f),
                new Vector3(-0.30f, 0.01f, 0.04f),
                new Vector3(-0.46f, 0f, -0.05f)
            };
            float[] widths = { 0.065f, 0.072f, 0.052f, 0.010f };

            for (int i = 0; i < spine.Length - 1; i++)
            {
                Vector3 p0 = spine[i];
                Vector3 p1 = spine[i + 1];
                Vector3 edge0 = p0 + new Vector3(0f, 0f, -widths[i]);
                Vector3 edge1 = p1 + new Vector3(0f, 0f, -widths[i + 1]);
                Vector3 t0 = p0 + new Vector3(0f, 0.014f, 0f);
                Vector3 t1 = p1 + new Vector3(0f, 0.014f, 0f);

                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, p0, t0, t1, p1, Vector3.forward, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, t0, edge0, edge1, t1, Vector3.up, Vector2.zero, Vector2.up, Vector2.one, Vector2.right);
                MedievalBuildingMeshFactory.AddFaceQuad(verts, uvs, tris, p0, p1, edge1, edge0, Vector3.down, Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            }

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_ScytheBlade", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Tapered hazelwood fishing rod sweeping gracefully forward from grip (0,0,0) to bent tip (0, 0.42, 1.22).
        /// </summary>
        public static Mesh CreateFishingRodMesh()
        {
            const string key = "fishing_rod_v1";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3[] curve =
            {
                new Vector3(0f, 0f, 0.02f),
                new Vector3(0f, 0.16f, 0.36f),
                new Vector3(0f, 0.32f, 0.72f),
                new Vector3(0f, 0.42f, 1.02f),
                new Vector3(0f, 0.42f, 1.22f)
            };
            float[] radii = { 0.026f, 0.019f, 0.014f, 0.009f, 0.005f };
            AppendBeamRing(verts, uvs, tris, curve, radii, 6);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_FishingRod", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Tapered medieval wicker pack basket / creel centered vertically around y=0..height.
        /// </summary>
        public static Mesh CreateWickerBasketMesh(float bottomRx = 0.10f, float topRx = 0.14f, float height = 0.30f)
        {
            string key = $"basket:{bottomRx:F2}:{topRx:F2}:{height:F2}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float hh = height * 0.5f;
            float[] ys = { -hh, -hh * 0.25f, hh * 0.45f, hh };
            float[] rs = { bottomRx, Mathf.Lerp(bottomRx, topRx, 0.55f), topRx, topRx * 1.06f };
            MedievalBuildingMeshFactory.AppendLathedRings(verts, uvs, tris, ys, rs, 10, true, true);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_WickerBasket", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Tapered hardwood handle with pommel swell along +Z.
        /// </summary>
        public static Mesh CreateShapedHaftMesh(float length = 0.44f, float gripRadius = 0.022f)
        {
            string key = $"haft:{length:F2}:{gripRadius:F3}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3[] pts =
            {
                new Vector3(0f, 0f, -0.04f),
                new Vector3(0f, 0f, length * 0.15f),
                new Vector3(0f, 0f, length * 0.60f),
                new Vector3(0f, 0f, length)
            };
            float[] rs = { gripRadius * 1.35f, gripRadius * 0.92f, gripRadius * 0.96f, gripRadius * 1.15f };
            AppendBeamRing(verts, uvs, tris, pts, rs, 7);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_ShapedHaft", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        /// <summary>
        /// Organic rustic felled oak log extending along Y from -length/2 to +length/2 with notched ends.
        /// </summary>
        public static Mesh CreateRoughLogMesh(float radius = 0.10f, float length = 0.68f, int segs = 9)
        {
            string key = $"rough_log:{radius:F3}:{length:F2}:{segs}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float hl = length * 0.5f;
            float[] ys = { -hl, -hl * 0.45f, 0f, hl * 0.45f, hl };
            float[] rs = { radius * 0.90f, radius * 1.02f, radius * 0.98f, radius * 1.03f, radius * 0.92f };
            MedievalBuildingMeshFactory.AppendLathedRings(verts, uvs, tris, ys, rs, segs, true, true);

            Mesh m = MedievalBuildingMeshFactory.BuildMesh("M_RoughLog", verts, uvs, tris);
            MeshCache[key] = m;
            return m;
        }

        // ---- Internal Tubular Helper (outward clockwise LH winding matching ToyTerrainMeshFactory) ----

        private static void AppendBeamRing(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3[] pts, float[] radii, int sides)
        {
            int ringStart = verts.Count;
            int stride = sides + 1;
            for (int r = 0; r < pts.Length; r++)
            {
                Vector3 fwd = r == 0
                    ? (pts[1] - pts[0]).normalized
                    : (r == pts.Length - 1 ? (pts[r] - pts[r - 1]).normalized : (pts[r + 1] - pts[r - 1]).normalized);
                if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.up;
                Vector3 refUp = Mathf.Abs(Vector3.Dot(fwd, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
                Vector3 sideA = Vector3.Cross(fwd, refUp).normalized;
                Vector3 sideB = Vector3.Cross(fwd, sideA).normalized;

                float v = r / (float)(pts.Length - 1);
                for (int s = 0; s <= sides; s++)
                {
                    float u = s / (float)sides;
                    float a = u * Mathf.PI * 2f;
                    Vector3 offset = (sideA * Mathf.Cos(a) + sideB * Mathf.Sin(a)) * radii[r];
                    verts.Add(pts[r] + offset);
                    uvs.Add(new Vector2(u, v));
                }
            }

            int startCenter = verts.Count;
            verts.Add(pts[0]); uvs.Add(new Vector2(0.5f, 0f));
            int endCenter = verts.Count;
            verts.Add(pts[pts.Length - 1]); uvs.Add(new Vector2(0.5f, 1f));

            for (int r = 0; r < pts.Length - 1; r++)
            {
                int r0 = ringStart + r * stride, r1 = ringStart + (r + 1) * stride;
                for (int s = 0; s < sides; s++)
                {
                    int v00 = r0 + s, v10 = r0 + s + 1, v01 = r1 + s, v11 = r1 + s + 1;
                    tris.Add(v00); tris.Add(v11); tris.Add(v01);
                    tris.Add(v00); tris.Add(v10); tris.Add(v11);
                }
            }

            int endRow = ringStart + (pts.Length - 1) * stride;
            for (int s = 0; s < sides; s++)
            {
                tris.Add(startCenter); tris.Add(ringStart + s + 1); tris.Add(ringStart + s);
                tris.Add(endCenter); tris.Add(endRow + s); tris.Add(endRow + s + 1);
            }
        }
    }
}
