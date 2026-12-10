using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Visuals;

namespace SunnySettlers.Editor
{
    public static class UiIconStudioRenderer
    {
        public static void RenderMilitaryAndActionIconsBatch()
        {
            Scene prevScene = SceneManager.GetActiveScene();
            Scene tempScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(tempScene);

            string outDir = Path.Combine(Application.dataPath, "Resources", "UI", "Icons");
            Directory.CreateDirectory(outDir);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.56f, 0.58f, 0.64f, 1f);

            var keyGo = new GameObject("StudioKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.45f;
            key.color = new Color(1f, 0.96f, 0.86f, 1f);
            keyGo.transform.rotation = Quaternion.Euler(44f, -38f, 0f);

            var rimGo = new GameObject("StudioFillLight");
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.65f;
            rim.color = new Color(0.70f, 0.85f, 1f, 1f);
            rimGo.transform.rotation = Quaternion.Euler(26f, 145f, 0f);

            var camGo = new GameObject("StudioCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            cam.orthographic = true;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 100f;

            try
            {
                RenderBuilding(cam, BuildingType.Barracks, Path.Combine(outDir, "barracks.png"));
                RenderBuilding(cam, BuildingType.DefenseTower, Path.Combine(outDir, "tower.png"));
                RenderBuilding(cam, BuildingType.PathfinderLodge, Path.Combine(outDir, "scout.png"));
                RenderBuilding(cam, BuildingType.MilitiaGarrison, Path.Combine(outDir, "militia_garrison.png"));
                RenderDemolishAxe(cam, Path.Combine(outDir, "demolish_axe.png"));
                AssetDatabase.Refresh();
                Debug.Log("[UiIconStudioRenderer] Rendered all 5 Military/Action icons cleanly.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camGo);
                UnityEngine.Object.DestroyImmediate(keyGo);
                UnityEngine.Object.DestroyImmediate(rimGo);
                if (prevScene.IsValid() && !string.IsNullOrEmpty(prevScene.path))
                {
                    EditorSceneManager.OpenScene(prevScene.path, OpenSceneMode.Single);
                }
            }
        }

        private static void RenderBuilding(Camera cam, BuildingType type, string outPath)
        {
            var root = new GameObject($"Render_{type}");
            try
            {
                BuildingVisualRefs refs = ToyBuildingFactory.Build(type, Faction.Blue, root.transform);
                ToyBuildingFactory.SetVisibleStage(refs, BuildingState.Complete, 1f);
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ps.gameObject.SetActive(false);
                }
                Bounds b = ComputeBounds(root);
                FrameAndCapture(cam, b, new Vector3(1f, 0.72f, -1f).normalized, outPath, addOutline: true);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RenderVikingFence(Camera cam, string outPath)
        {
            var root = new GameObject("Render_Fence");
            try
            {
                Material barkMat = Palette.GetLit("StudioFenceBark", new Color(0.36f, 0.22f, 0.13f), 0.10f, 0f, "wood");
                Material barkAlt = Palette.GetLit("StudioFenceBarkAlt", new Color(0.29f, 0.17f, 0.10f), 0.12f, 0f, "wood");
                Material tipMat = Palette.GetLit("StudioFenceTip", new Color(0.72f, 0.54f, 0.32f), 0.20f, 0f, "wood");
                Material crossMat = Palette.GetLit("StudioFenceCross", new Color(0.24f, 0.14f, 0.08f), 0.12f, 0f, "wood");
                Material shieldMat = Palette.GetLit("StudioFenceBlue", Palette.TeamBlue, 0.25f, 0.1f);

                Mesh shaftMesh = CreateHexLogMesh();
                Mesh tipMesh = CreateHexTipMesh();

                // Horizontal binding beam behind logs
                ToyBuildingFactory.AddPart(root.transform, PrimitiveType.Cube, "Crossbar", new Vector3(0f, 0.62f, 0.06f), new Vector3(2.45f, 0.18f, 0.26f), Vector3.zero, crossMat);
                ToyBuildingFactory.AddPart(root.transform, PrimitiveType.Cube, "BottomSill", new Vector3(0f, 0.20f, 0.06f), new Vector3(2.40f, 0.14f, 0.24f), Vector3.zero, crossMat);

                float[] heights = { 1.12f, 1.28f, 1.42f, 1.32f, 1.18f, 1.24f };
                float[] tipHs = { 0.36f, 0.40f, 0.44f, 0.41f, 0.37f, 0.38f };
                for (int i = 0; i < heights.Length; i++)
                {
                    float x = -0.95f + i * 0.38f;
                    var s = new GameObject($"Log_{i}");
                    s.transform.SetParent(root.transform, false);
                    s.transform.localPosition = new Vector3(x, 0f, (i % 2 == 0) ? 0f : -0.02f);
                    s.transform.localScale = new Vector3(0.39f, heights[i], 0.39f);
                    s.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
                    s.AddComponent<MeshRenderer>().sharedMaterial = (i % 2 == 0) ? barkMat : barkAlt;

                    var t = new GameObject($"Tip_{i}");
                    t.transform.SetParent(root.transform, false);
                    t.transform.localPosition = new Vector3(x, heights[i], (i % 2 == 0) ? 0f : -0.02f);
                    t.transform.localScale = new Vector3(0.39f, tipHs[i], 0.39f);
                    t.AddComponent<MeshFilter>().sharedMesh = tipMesh;
                    t.AddComponent<MeshRenderer>().sharedMaterial = tipMat;
                }

                // Small blue heraldic shield crest on center log
                ToyBuildingFactory.AddPart(root.transform, PrimitiveType.Cube, "CrestRim", new Vector3(-0.02f, 0.68f, -0.20f), new Vector3(0.36f, 0.42f, 0.08f), Vector3.zero, crossMat);
                ToyBuildingFactory.AddPart(root.transform, PrimitiveType.Cube, "CrestBlue", new Vector3(-0.02f, 0.68f, -0.22f), new Vector3(0.28f, 0.34f, 0.08f), Vector3.zero, shieldMat);

                Bounds b = ComputeBounds(root);
                FrameAndCapture(cam, b, new Vector3(0.55f, 0.45f, -1f).normalized, outPath, addOutline: true);

                UnityEngine.Object.DestroyImmediate(shaftMesh);
                UnityEngine.Object.DestroyImmediate(tipMesh);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void RenderDemolishAxe(Camera cam, string outPath)
        {
            var root = new GameObject("Render_Axe");
            try
            {
                Material woodMat = Palette.GetLit("StudioAxeWood", Palette.TimberLight, 0.25f, 0f, "wood");
                Material pommelMat = Palette.GetLit("StudioAxePommel", Palette.TimberDark, 0.20f, 0f, "wood");
                Material crimsonMat = Palette.GetLit("StudioAxeCrimson", new Color(0.84f, 0.20f, 0.22f), 0.35f, 0.20f);
                Material edgeMat = Palette.GetLit("StudioAxeEdge", new Color(0.95f, 0.62f, 0.60f), 0.55f, 0.45f);
                Material collarMat = Palette.GetLit("StudioAxeCollar", Palette.SteelBright, 0.5f, 0.4f);

                var pivot = new GameObject("AxePivot");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localRotation = Quaternion.Euler(0f, 0f, -42f);

                // Long wooden handle + pommel cap
                ToyBuildingFactory.AddPart(pivot.transform, PrimitiveType.Cylinder, "Handle", Vector3.zero, new Vector3(0.16f, 1.18f, 0.16f), Vector3.zero, woodMat);
                ToyBuildingFactory.AddPart(pivot.transform, PrimitiveType.Sphere, "Pommel", new Vector3(0f, -1.16f, 0f), new Vector3(0.24f, 0.20f, 0.24f), Vector3.zero, pommelMat);
                ToyBuildingFactory.AddPart(pivot.transform, PrimitiveType.Cube, "Socket", new Vector3(0.05f, 0.72f, 0f), new Vector3(0.30f, 0.34f, 0.22f), Vector3.zero, collarMat);

                // Smooth swept crimson crescent blade mesh (clean bevelled silhouette)
                Mesh bladeMesh = CreateCurvedAxeBladeMesh(bevelOnly: false);
                var bladeGo = new GameObject("BladeBody");
                bladeGo.transform.SetParent(pivot.transform, false);
                bladeGo.transform.localPosition = new Vector3(0.10f, 0.72f, 0f);
                bladeGo.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
                bladeGo.AddComponent<MeshRenderer>().sharedMaterial = crimsonMat;

                Mesh edgeMesh = CreateCurvedAxeBladeMesh(bevelOnly: true);
                var edgeGo = new GameObject("BladeEdge");
                edgeGo.transform.SetParent(pivot.transform, false);
                edgeGo.transform.localPosition = new Vector3(0.11f, 0.72f, 0f);
                edgeGo.AddComponent<MeshFilter>().sharedMesh = edgeMesh;
                edgeGo.AddComponent<MeshRenderer>().sharedMaterial = edgeMat;

                Bounds b = ComputeBounds(root);
                FrameAndCapture(cam, b, new Vector3(0.14f, 0.12f, -1f).normalized, outPath, addOutline: true);
                UnityEngine.Object.DestroyImmediate(bladeMesh);
                UnityEngine.Object.DestroyImmediate(edgeMesh);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static Mesh CreateCurvedAxeBladeMesh(bool bevelOnly)
        {
            const int segs = 7;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float thick = bevelOnly ? 0.032f : 0.052f;
            float innerR = bevelOnly ? 0.56f : 0.04f;
            float outerR = bevelOnly ? 0.76f : 0.68f;

            for (int i = 0; i < segs; i++)
            {
                float t0 = i / (float)segs;
                float t1 = (i + 1) / (float)segs;
                float a0 = Mathf.Lerp(-0.78f, 0.78f, t0);
                float a1 = Mathf.Lerp(-0.78f, 0.78f, t1);
                float yHalf0 = Mathf.Lerp(0.16f, 0.56f, Mathf.Abs(t0 * 2f - 1f) < 0.01f ? 0f : 1f);
                float yIn0 = Mathf.Lerp(-0.18f, 0.18f, t0);
                float yIn1 = Mathf.Lerp(-0.18f, 0.18f, t1);
                float rO0 = outerR * (1f + 0.08f * Mathf.Cos(a0));
                float rO1 = outerR * (1f + 0.08f * Mathf.Cos(a1));

                Vector2 in0 = new Vector2(innerR, yIn0);
                Vector2 in1 = new Vector2(innerR, yIn1);
                Vector2 out0 = new Vector2(Mathf.Cos(a0) * rO0, Mathf.Sin(a0) * (rO0 * 0.92f));
                Vector2 out1 = new Vector2(Mathf.Cos(a1) * rO1, Mathf.Sin(a1) * (rO1 * 0.92f));

                AddQuad(verts, uvs, tris,
                    new Vector3(in0.x, in0.y, -thick), new Vector3(out0.x, out0.y, -thick * 0.5f),
                    new Vector3(out1.x, out1.y, -thick * 0.5f), new Vector3(in1.x, in1.y, -thick));
                AddQuad(verts, uvs, tris,
                    new Vector3(in1.x, in1.y, thick), new Vector3(out1.x, out1.y, thick * 0.5f),
                    new Vector3(out0.x, out0.y, thick * 0.5f), new Vector3(in0.x, in0.y, thick));
                AddQuad(verts, uvs, tris,
                    new Vector3(out0.x, out0.y, -thick * 0.5f), new Vector3(out0.x, out0.y, thick * 0.5f),
                    new Vector3(out1.x, out1.y, thick * 0.5f), new Vector3(out1.x, out1.y, -thick * 0.5f));
            }
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static void AddQuad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int idx = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(Vector2.zero); uv.Add(Vector2.right); uv.Add(Vector2.one); uv.Add(Vector2.up);
            t.Add(idx); t.Add(idx + 1); t.Add(idx + 2);
            t.Add(idx); t.Add(idx + 2); t.Add(idx + 3);
        }

        private static Bounds ComputeBounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(false);
            Bounds b = new Bounds(root.transform.position, Vector3.zero);
            bool any = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (!any) { b = renderers[i].bounds; any = true; }
                else b.Encapsulate(renderers[i].bounds);
            }
            if (!any) b = new Bounds(Vector3.zero, Vector3.one);
            return b;
        }

        private static void FrameAndCapture(Camera cam, Bounds b, Vector3 viewDir, string outPath, bool addOutline)
        {
            const int renderSize = 512;
            const int finalSize = 256;
            const int pad = 18;

            cam.transform.position = b.center + viewDir * 22f;
            cam.transform.LookAt(b.center);

            // Compute tight orthographic bounds in camera space
            Vector3 ext = b.extents;
            Vector3 c = b.center;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            Matrix4x4 w2c = cam.transform.worldToLocalMatrix;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 pt = w2c.MultiplyPoint3x4(c + new Vector3(ext.x * sx, ext.y * sy, ext.z * sz));
                minX = Mathf.Min(minX, pt.x); maxX = Mathf.Max(maxX, pt.x);
                minY = Mathf.Min(minY, pt.y); maxY = Mathf.Max(maxY, pt.y);
            }
            float span = Mathf.Max(maxX - minX, maxY - minY);
            cam.orthographicSize = span * 0.56f;

            var rt = new RenderTexture(renderSize, renderSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            cam.Render();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex512 = new Texture2D(renderSize, renderSize, TextureFormat.RGBA32, false);
            tex512.ReadPixels(new Rect(0, 0, renderSize, renderSize), 0, 0);
            tex512.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(rt);

            Color32[] src = tex512.GetPixels32();
            UnityEngine.Object.DestroyImmediate(tex512);

            if (addOutline)
            {
                var outlined = new Color32[src.Length];
                Array.Copy(src, outlined, src.Length);
                var ink = new Color32(28, 34, 46, 255);
                for (int y = 2; y < renderSize - 2; y++)
                {
                    for (int x = 2; x < renderSize - 2; x++)
                    {
                        int idx = y * renderSize + x;
                        if (src[idx].a >= 40) continue;
                        bool near = false;
                        for (int dy = -2; dy <= 2 && !near; dy++)
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            if (src[(y + dy) * renderSize + (x + dx)].a >= 140) { near = true; break; }
                        }
                        if (near) outlined[idx] = ink;
                    }
                }
                src = outlined;
            }

            // Auto-crop and 2x supersample downsample to crisp 256x256
            int minPx = renderSize, minPy = renderSize, maxPx = -1, maxPy = -1;
            for (int y = 0; y < renderSize; y++)
            {
                for (int x = 0; x < renderSize; x++)
                {
                    if (src[y * renderSize + x].a >= 16)
                    {
                        minPx = Mathf.Min(minPx, x); maxPx = Mathf.Max(maxPx, x);
                        minPy = Mathf.Min(minPy, y); maxPy = Mathf.Max(maxPy, y);
                    }
                }
            }
            if (maxPx < minPx) throw new Exception("Blank render for " + outPath);

            int cropW = maxPx - minPx + 1;
            int cropH = maxPy - minPy + 1;
            int avail = finalSize - pad * 2;
            float scale = Mathf.Min((float)avail / cropW, (float)avail / cropH);
            int dstW = Mathf.Max(1, Mathf.RoundToInt(cropW * scale));
            int dstH = Mathf.Max(1, Mathf.RoundToInt(cropH * scale));
            int dstX = (finalSize - dstW) / 2;
            int dstY = (finalSize - dstH) / 2;

            var outPx = new Color32[finalSize * finalSize];
            for (int y = 0; y < dstH; y++)
            {
                for (int x = 0; x < dstW; x++)
                {
                    float u = (x + 0.5f) / dstW * (cropW - 1) + minPx;
                    float v = (y + 0.5f) / dstH * (cropH - 1) + minPy;
                    outPx[(dstY + y) * finalSize + (dstX + x)] = SampleBilinear(src, renderSize, renderSize, u, v);
                }
            }

            var outTex = new Texture2D(finalSize, finalSize, TextureFormat.RGBA32, false);
            outTex.SetPixels32(outPx);
            outTex.Apply();
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(outTex);
        }

        private static Color32 SampleBilinear(Color32[] px, int w, int h, float fx, float fy)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1);
            int y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = fx - x0;
            float ty = fy - y0;

            Color c00 = px[y0 * w + x0];
            Color c10 = px[y0 * w + x1];
            Color c01 = px[y1 * w + x0];
            Color c11 = px[y1 * w + x1];
            Color top = Color.Lerp(c00, c10, tx);
            Color bot = Color.Lerp(c01, c11, tx);
            return (Color32)Color.Lerp(top, bot, ty);
        }

        private static Mesh CreateHexLogMesh()
        {
            const int sides = 6;
            var verts = new List<Vector3>(sides * 4);
            var uvs = new List<Vector2>(sides * 4);
            var tris = new List<int>(sides * 6);
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                Vector3 t0 = new Vector3(b0.x * 0.94f, 1f, b0.z * 0.94f);
                Vector3 t1 = new Vector3(b1.x * 0.94f, 1f, b1.z * 0.94f);
                int idx = verts.Count;
                verts.Add(b0); verts.Add(t0); verts.Add(t1); verts.Add(b1);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.up); uvs.Add(Vector2.one); uvs.Add(Vector2.right);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        private static Mesh CreateHexTipMesh()
        {
            const int sides = 6;
            var verts = new List<Vector3>(sides * 3);
            var uvs = new List<Vector2>(sides * 3);
            var tris = new List<int>(sides * 3);
            Vector3 apex = Vector3.up;
            for (int s = 0; s < sides; s++)
            {
                float a0 = (s / (float)sides) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)sides) * Mathf.PI * 2f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * 0.47f, 0f, Mathf.Sin(a0) * 0.47f);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * 0.47f, 0f, Mathf.Sin(a1) * 0.47f);
                int idx = verts.Count;
                verts.Add(b0); verts.Add(apex); verts.Add(b1);
                uvs.Add(Vector2.zero); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(Vector2.right);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }
            var m = new Mesh();
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
