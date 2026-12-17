using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using SunnySettlers.Core;
using SunnySettlers.Editor;

public static class FixHunterHatHair
{
    private const string PrefabPath = "Assets/Resources/Prefabs/Units/Hunter.prefab";
    private const string MeshFolder = "Assets/Art/Units/Hunter/Meshes";
    private const string ClosedHatMeshPath = MeshFolder + "/M_BycocketHat_Closed.asset";
    private const string HunterFeatherMeshPath = MeshFolder + "/M_HunterFeather.asset";
    private const string RedFeatherMaterialPath = "Assets/Art/Materials/M_FletchRed_58de7f.mat";

    public static string Apply()
    {
        if (!UnitAssetBaker.HasBakedPrefab(UnitType.Hunter))
        {
            UnitAssetBaker.BakeUnitToPrefab(UnitType.Hunter, true);
        }

        Mesh closedHatMesh = BuildAndPersistClosedBycocketHatMesh();
        Mesh hunterFeatherMesh = BuildAndPersistHunterFeatherMesh();
        Material redFeatherMat = LoadRedFeatherMaterial();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        if (root == null)
        {
            throw new System.InvalidOperationException("Failed to load Hunter prefab at " + PrefabPath);
        }

        try
        {
            Transform head = root.transform.Find("BodyPivot/Torso/Head");
            if (head == null)
            {
                throw new System.InvalidOperationException("BodyPivot/Torso/Head not found on Hunter prefab.");
            }

            Transform hairCap = head.Find("HairCap");
            Transform bycocketHat = head.Find("BycocketHat");
            if (hairCap == null || bycocketHat == null)
            {
                throw new System.InvalidOperationException(
                    "Missing HairCap or BycocketHat under Head. hairCap=" + (hairCap != null) + ", bycocketHat=" + (bycocketHat != null));
            }

            MeshFilter hatFilter = bycocketHat.GetComponent<MeshFilter>();
            if (hatFilter == null)
            {
                throw new System.InvalidOperationException("BycocketHat is missing a MeshFilter.");
            }

            hatFilter.sharedMesh = closedHatMesh;

            hairCap.localPosition = new Vector3(0f, -0.015f, 0f);
            hairCap.localScale = new Vector3(0.91f, 0.80f, 0.91f);

            bycocketHat.localPosition = new Vector3(0f, 0.008f, 0f);
            bycocketHat.localScale = new Vector3(1.04f, 1.05f, 1.04f);

            Transform feather = head.Find("HatFeather");
            if (feather == null)
            {
                throw new System.InvalidOperationException("HatFeather not found under BodyPivot/Torso/Head.");
            }

            MeshFilter featherFilter = feather.GetComponent<MeshFilter>();
            MeshRenderer featherRenderer = feather.GetComponent<MeshRenderer>();
            if (featherFilter == null || featherRenderer == null)
            {
                throw new System.InvalidOperationException("HatFeather is missing MeshFilter or MeshRenderer.");
            }

            featherFilter.sharedMesh = hunterFeatherMesh;
            featherRenderer.sharedMaterial = redFeatherMat;
            feather.localPosition = new Vector3(0.132f, 0.232f, -0.005f);
            feather.localRotation = Quaternion.identity;
            feather.localScale = Vector3.one;

            UnitAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        BuildingAssetWorkbench.LoadUnitOnWorkbench(UnitType.Hunter);
        FrameFrontTop();

        return BuildingAssetWorkbench.GetActiveAssetSummary();
    }

    public static string Save()
    {
        BuildingAssetWorkbench.SaveActiveWorkbenchPrefab();
        AssetDatabase.SaveAssets();
        return BuildingAssetWorkbench.GetActiveAssetSummary();
    }

    public static string FrameFrontTop()
    {
        BuildingAssetWorkbench.LoadUnitOnWorkbench(UnitType.Hunter);
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 1.08f, 0f), Quaternion.Euler(32f, 150f, 0f), 0.80f);
            sv.Repaint();
        }
        return "Framed front-top";
    }

    public static string FrameBackTop()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 1.08f, 0f), Quaternion.Euler(32f, -35f, 0f), 0.80f);
            sv.Repaint();
        }
        return "Framed back-top";
    }

    public static string FrameTop()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(new Vector3(0f, 1.15f, 0f), Quaternion.Euler(72f, -25f, 0f), 0.65f);
            sv.Repaint();
        }
        return "Framed top";
    }

    private static Material LoadRedFeatherMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(RedFeatherMaterialPath);
        if (mat != null)
        {
            return mat;
        }

        string[] guids = AssetDatabase.FindAssets("M_FletchRed t:Material");
        if (guids != null && guids.Length > 0)
        {
            string foundPath = AssetDatabase.GUIDToAssetPath(guids[0]);
            mat = AssetDatabase.LoadAssetAtPath<Material>(foundPath);
            if (mat != null)
            {
                return mat;
            }
        }

        throw new System.InvalidOperationException("Failed to locate red feather material (M_FletchRed).");
    }

    private static Mesh BuildAndPersistClosedBycocketHatMesh()
    {
        EnsureFolderTree(MeshFolder);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int segs = 16;
        int stride = segs + 1;

        float[] ys = { 0.19f, 0.23f, 0.29f, 0.34f, 0.36f };
        float[] rxs = { 0.165f, 0.125f, 0.108f, 0.068f, 0.020f };
        float[] rzs = { 0.195f, 0.145f, 0.130f, 0.092f, 0.035f };
        float[] zcs = { 0.01f, -0.01f, -0.025f, -0.055f, -0.095f };

        for (int r = 0; r < ys.Length; r++)
        {
            for (int s = 0; s <= segs; s++)
            {
                float a = (s / (float)segs) * Mathf.PI * 2f;
                float sinA = Mathf.Sin(a);
                float y = ys[r];
                if (r == 0)
                {
                    y += Mathf.Abs(Mathf.Cos(a)) * 0.028f;
                }

                Vector3 pos = new Vector3(
                    Mathf.Cos(a) * rxs[r],
                    y,
                    zcs[r] + sinA * rzs[r] + (r == 0 && sinA > 0.5f ? 0.03f : 0f));
                verts.Add(pos);
                uvs.Add(new Vector2(s / (float)segs, r / 4f));
            }
        }

        for (int r = 0; r < ys.Length - 1; r++)
        {
            int r0 = r * stride;
            int r1 = (r + 1) * stride;
            for (int s = 0; s < segs; s++)
            {
                int v00 = r0 + s;
                int v01 = r0 + s + 1;
                int v10 = r1 + s;
                int v11 = r1 + s + 1;
                tris.Add(v00); tris.Add(v10); tris.Add(v11);
                tris.Add(v00); tris.Add(v11); tris.Add(v01);
            }
        }

        int apexIdx = verts.Count;
        verts.Add(new Vector3(0f, 0.368f, -0.095f));
        uvs.Add(new Vector2(0.5f, 1f));
        int rLast = (ys.Length - 1) * stride;
        for (int s = 0; s < segs; s++)
        {
            tris.Add(rLast + s);
            tris.Add(apexIdx);
            tris.Add(rLast + s + 1);
        }

        return SaveMeshAsset(ClosedHatMeshPath, "M_BycocketHat_Closed", verts, uvs, tris);
    }

    private static Mesh BuildAndPersistHunterFeatherMesh()
    {
        EnsureFolderTree(MeshFolder);

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int steps = 8;
        Vector3 rightDir = new Vector3(0.32f, 0f, 0.95f).normalized;
        Vector3 thickDir = new Vector3(0.95f, 0f, -0.32f).normalized;

        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)steps;
            Vector3 center = new Vector3(
                0.015f * t + 0.035f * t * t,
                0.205f * t,
                -0.010f * t - 0.075f * t * t);

            float w = t <= 0.15f
                ? Mathf.Lerp(0.003f, 0.007f, t / 0.15f)
                : Mathf.Sin(Mathf.Clamp01((t - 0.10f) / 0.90f) * Mathf.PI) * 0.026f + 0.002f * (1f - t);
            float th = Mathf.Max(0.002f, w * 0.22f);

            verts.Add(center + rightDir * w);  uvs.Add(new Vector2(0.0f, t));
            verts.Add(center - thickDir * th); uvs.Add(new Vector2(0.25f, t));
            verts.Add(center - rightDir * w);  uvs.Add(new Vector2(0.5f, t));
            verts.Add(center + thickDir * th); uvs.Add(new Vector2(0.75f, t));
        }

        for (int i = 0; i < steps - 1; i++)
        {
            int r0 = i * 4;
            int r1 = (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int kNext = (k + 1) % 4;
                tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r1 + kNext);
                tris.Add(r0 + k); tris.Add(r1 + kNext); tris.Add(r0 + kNext);
            }
        }

        int baseIdx = verts.Count;
        verts.Add(Vector3.zero);
        uvs.Add(new Vector2(0.5f, 0f));
        for (int k = 0; k < 4; k++)
        {
            int kNext = (k + 1) % 4;
            tris.Add(baseIdx);
            tris.Add(kNext);
            tris.Add(k);
        }

        int tipIdx = verts.Count;
        verts.Add(new Vector3(0.050f, 0.205f, -0.085f));
        uvs.Add(new Vector2(0.5f, 1f));
        int rLast = (steps - 1) * 4;
        for (int k = 0; k < 4; k++)
        {
            int kNext = (k + 1) % 4;
            tris.Add(rLast + k);
            tris.Add(tipIdx);
            tris.Add(rLast + kNext);
        }

        return SaveMeshAsset(HunterFeatherMeshPath, "M_HunterFeather", verts, uvs, tris);
    }

    private static Mesh SaveMeshAsset(string assetPath, string meshName, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        bool isNew = mesh == null;
        if (isNew)
        {
            mesh = new Mesh { name = meshName };
        }
        else
        {
            mesh.Clear();
            mesh.name = meshName;
        }

        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew)
        {
            AssetDatabase.CreateAsset(mesh, assetPath);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static void EnsureFolderTree(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
