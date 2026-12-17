using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

public static class BuildRemainingWorldVariants
{
    private const string SharedMeshFolder = "Assets/Art/World/Shared/Meshes";
    private const string MatFolder = "Assets/Art/Materials/WorldVariants";

    private sealed class PropMats
    {
        public Material Moss;
        public Material FernDark;
        public Material FernLight;
        public Material Plank;
        public Material TimberDark;
        public Material Iron;
        public Material Steel;
        public Material LanternGlow;
        public Material Quartz;
        public Material Lavender;
        public Material StoneDark;
        public Material Rope;
        public Material IvyVine;
    }

    public static string ApplyAll()
    {
        EnsureFolderTree(SharedMeshFolder);
        EnsureFolderTree(MatFolder);

        PropMats mats = CreateOrLoadMats();
        Mesh blobMesh = SaveMesh($"{SharedMeshFolder}/M_WorldVar_Blob.asset", "M_WorldVar_Blob", BuildOctaBlobMesh());
        Mesh prismMesh = SaveMesh($"{SharedMeshFolder}/M_WorldVar_Prism.asset", "M_WorldVar_Prism", BuildHexPrismMesh());
        Mesh crystalMesh = SaveMesh($"{SharedMeshFolder}/M_WorldVar_Crystal.asset", "M_WorldVar_Crystal", BuildCrystalSpireMesh());

        BuildStoneDepositVariants("Assets/Resources/Prefabs/World/StoneDeposit_Large.prefab", true, mats, blobMesh, prismMesh, crystalMesh);
        BuildStoneDepositVariants("Assets/Resources/Prefabs/World/StoneDeposit_Small.prefab", false, mats, blobMesh, prismMesh, crystalMesh);
        BuildBridgeVariants("Assets/Resources/Prefabs/World/WoodenBridge.prefab", mats, blobMesh, prismMesh);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Built StoneDeposit_Large=3, StoneDeposit_Small=3, WoodenBridge=3";
    }

    private static void BuildStoneDepositVariants(string prefabPath, bool isLarge, PropMats m, Mesh blob, Mesh prism, Mesh crystal)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) throw new InvalidOperationException("Failed to load " + prefabPath);

        try
        {
            StoneDepositVisualPrefab svp = root.GetComponent<StoneDepositVisualPrefab>();
            if (svp == null || svp.activeBaseGroup == null)
            {
                throw new InvalidOperationException("Missing StoneDepositVisualPrefab/activeBaseGroup on " + prefabPath);
            }

            Transform activeGroup = svp.activeBaseGroup.transform;
            RemoveChildrenByPrefix(activeGroup, "Variant_");

            float s = isLarge ? 1.0f : 0.72f;

            // V0: Lush Mossy Granite (moss cushions & alpine fern fronds tucked onto stone ledges)
            Transform v0 = CreateChild(activeGroup, "Variant_0");
            Vector3[] mossPts =
            {
                new Vector3(-0.68f * s, 0.24f * s, -0.45f * s),
                new Vector3(0.72f * s, 0.20f * s, 0.38f * s),
                new Vector3(0.10f * s, 0.56f * s, -0.35f * s),
                new Vector3(-0.32f * s, 0.42f * s, 0.58f * s)
            };
            for (int i = 0; i < mossPts.Length; i++)
            {
                AddMeshPart(v0, $"Moss_{i}", blob, mossPts[i], new Vector3(0.38f, 0.14f, 0.34f), Quaternion.Euler(0f, i * 40f, 0f), m.Moss, false);
            }
            for (int f = 0; f < 4; f++)
            {
                float yaw = f * 90f + 25f;
                Vector3 fBase = new Vector3(-0.78f * s, 0.08f, -0.62f * s);
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                AddPrim(v0, PrimitiveType.Cube, $"Fern_{f}", fBase + dir * 0.14f, new Vector3(0.08f, 0.025f, 0.32f), new Vector3(-28f, yaw, 0f), f % 2 == 0 ? m.FernDark : m.FernLight, false);
            }

            // V1: Miner's Seam (wooden crate, iron pickaxe & timber splitting wedges)
            Transform v1 = CreateChild(activeGroup, "Variant_1");
            Vector3 cratePos = new Vector3(0.88f * s, 0.18f, -0.66f * s);
            AddPrim(v1, PrimitiveType.Cube, "MinerCrate", cratePos, new Vector3(0.36f, 0.32f, 0.34f), new Vector3(0f, 22f, 0f), m.Plank, true);
            AddPrim(v1, PrimitiveType.Cube, "CrateBand", cratePos, new Vector3(0.38f, 0.08f, 0.36f), new Vector3(0f, 22f, 0f), m.TimberDark, false);
            AddMeshPart(v1, "PickHandle", prism, new Vector3(0.58f * s, 0.38f, -0.78f * s), new Vector3(0.045f, 0.68f, 0.045f), Quaternion.Euler(22f, 15f, -18f), m.Plank, false);
            AddPrim(v1, PrimitiveType.Cube, "PickHead", new Vector3(0.68f * s, 0.64f, -0.64f * s), new Vector3(0.32f, 0.06f, 0.06f), new Vector3(22f, 15f, -18f), m.Steel, false);
            AddPrim(v1, PrimitiveType.Cube, "SplitWedge", new Vector3(-0.62f * s, 0.28f * s, -0.58f * s), new Vector3(0.07f, 0.18f, 0.07f), new Vector3(12f, 0f, -15f), m.Iron, false);

            // V2: Quartz Crystal Vein & Alpine Wildflowers
            Transform v2 = CreateChild(activeGroup, "Variant_2");
            Vector3[] crystalBases =
            {
                new Vector3(0.52f * s, 0.34f * s, -0.52f * s),
                new Vector3(-0.56f * s, 0.38f * s, 0.42f * s),
                new Vector3(0.18f * s, 0.64f * s, -0.18f * s)
            };
            for (int c = 0; c < crystalBases.Length; c++)
            {
                AddMeshPart(v2, $"QuartzA_{c}", crystal, crystalBases[c], new Vector3(0.13f, 0.28f, 0.13f), Quaternion.Euler(18f, c * 110f, -14f), m.Quartz, false);
                AddMeshPart(v2, $"QuartzB_{c}", crystal, crystalBases[c] + new Vector3(0.09f, -0.04f, 0.06f), new Vector3(0.09f, 0.19f, 0.09f), Quaternion.Euler(-15f, c * 110f + 40f, 22f), m.Quartz, false);
            }
            for (int fl = 0; fl < 4; fl++)
            {
                float a = fl * 90f * Mathf.Deg2Rad;
                AddMeshPart(v2, $"AlpineFlower_{fl}", blob, new Vector3(-0.76f * s + Mathf.Cos(a) * 0.12f, 0.08f, -0.58f * s + Mathf.Sin(a) * 0.12f),
                    Vector3.one * 0.09f, Quaternion.identity, m.Lavender, false);
            }

            svp.variantOverlays = new[] { v0.gameObject, v1.gameObject, v2.gameObject };
            svp.StripChildColliders();
            svp.ApplyVariant(0);
            svp.ApplyRemainingState(8, 8, false);
            EditorUtility.SetDirty(svp);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void BuildBridgeVariants(string prefabPath, PropMats m, Mesh blob, Mesh prism)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) throw new InvalidOperationException("Failed to load " + prefabPath);

        try
        {
            RemoveChildrenByPrefix(root.transform, "Variant_");

            // Measure existing bridge rail/deck bounds so variants fit cleanly onto corner posts & haunches
            Bounds bridgeBounds = new Bounds(Vector3.zero, Vector3.zero);
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (i == 0) bridgeBounds = rends[i].bounds;
                else bridgeBounds.Encapsulate(rends[i].bounds);
            }

            float halfX = Mathf.Max(1.20f, Mathf.Min(1.50f, bridgeBounds.extents.x * 0.72f));
            float entryZ = Mathf.Max(2.35f, Mathf.Min(3.25f, bridgeBounds.extents.z * 0.76f));
            float railTopY = Mathf.Max(0.85f, bridgeBounds.max.y * 0.92f);

            // V0: Clean Classic Timber Arch Bridge (empty overlay)
            Transform v0 = CreateChild(root.transform, "Variant_0");

            // V1: Lantern-Post Watch Bridge (4 corner iron lanterns + coiled dock rope at entry)
            Transform v1 = CreateChild(root.transform, "Variant_1");
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 postTop = new Vector3(sx * halfX, railTopY, sz * entryZ);
                    AddMeshPart(v1, $"LanternPost_{sx}_{sz}", prism, postTop + Vector3.up * 0.22f, new Vector3(0.08f, 0.44f, 0.08f), Quaternion.identity, m.Iron, false);
                    AddMeshPart(v1, $"LanternGlow_{sx}_{sz}", blob, postTop + Vector3.up * 0.46f, new Vector3(0.16f, 0.20f, 0.16f), Quaternion.identity, m.LanternGlow, false);
                    AddMeshPart(v1, $"LanternCap_{sx}_{sz}", prism, postTop + Vector3.up * 0.58f, new Vector3(0.20f, 0.04f, 0.20f), Quaternion.identity, m.Iron, false);
                }
            }
            AddMeshPart(v1, "EntryRopeCoil", prism, new Vector3(-halfX - 0.16f, 0.16f, -entryZ - 0.18f), new Vector3(0.28f, 0.08f, 0.28f), Quaternion.identity, m.Rope, false);

            // V2: Mossy Stone-Bollard Bridge (carved stone entry bollards + mossy stone cushions + ivy sprigs)
            Transform v2 = CreateChild(root.transform, "Variant_2");
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 bolPos = new Vector3(sx * (halfX + 0.18f), 0.26f, sz * (entryZ + 0.22f));
                    AddMeshPart(v2, $"StoneBollard_{sx}_{sz}", prism, bolPos, new Vector3(0.26f, 0.52f, 0.26f), Quaternion.identity, m.StoneDark, true);
                    AddMeshPart(v2, $"BollardCap_{sx}_{sz}", blob, bolPos + Vector3.up * 0.26f, new Vector3(0.28f, 0.14f, 0.28f), Quaternion.identity, m.StoneDark, false);
                    AddMeshPart(v2, $"BollardMoss_{sx}_{sz}", blob, bolPos + new Vector3(-sx * 0.06f, 0.22f, 0.04f), new Vector3(0.20f, 0.09f, 0.18f), Quaternion.identity, m.Moss, false);
                }

                // Hanging side ivy sprigs along bridge flank
                Vector3 flankPos = new Vector3(sx * (halfX + 0.08f), 0.52f, 0f);
                AddMeshPart(v2, $"BridgeVine_{sx}", prism, flankPos, new Vector3(0.05f, 0.54f, 0.05f), Quaternion.Euler(22f, 0f, sx * 8f), m.IvyVine, false);
                for (int lv = 0; lv < 3; lv++)
                {
                    AddMeshPart(v2, $"BridgeIvyLeaf_{sx}_{lv}", blob, flankPos + new Vector3(sx * 0.04f, -0.14f + lv * 0.15f, (lv - 1) * 0.14f),
                        new Vector3(0.18f, 0.09f, 0.16f), Quaternion.Euler(0f, lv * 45f, 0f), lv % 2 == 0 ? m.FernDark : m.Moss, false);
                }
            }

            WorldPropVariantPrefab propVp = root.GetComponent<WorldPropVariantPrefab>();
            if (propVp == null) propVp = root.AddComponent<WorldPropVariantPrefab>();
            propVp.propName = "WoodenBridge";
            propVp.variantRoots = new[] { v0.gameObject, v1.gameObject, v2.gameObject };
            propVp.StripChildColliders();
            propVp.ApplyVariant(0);
            EditorUtility.SetDirty(propVp);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static PropMats CreateOrLoadMats()
    {
        return new PropMats
        {
            Moss = LoadOrCreateMat("M_WorldVar_Moss.mat", Palette.GrassTuftLush, 0.18f, 0f, null),
            FernDark = LoadOrCreateMat("M_WorldVar_FernDark.mat", Palette.OakDeep, 0.20f, 0f, null),
            FernLight = LoadOrCreateMat("M_WorldVar_FernLight.mat", Palette.FoliageBright, 0.24f, 0f, null),
            Plank = LoadOrCreateMat("M_WorldVar_Plank.mat", Palette.OakPlankWarm, 0.24f, 0f, null),
            TimberDark = LoadOrCreateMat("M_WorldVar_TimberDark.mat", Palette.OakBeamDark, 0.22f, 0f, null),
            Iron = LoadOrCreateMat("M_WorldVar_Iron.mat", Palette.IronForged, 0.44f, 0.65f, null),
            Steel = LoadOrCreateMat("M_WorldVar_Steel.mat", Palette.SteelPolished, 0.64f, 0.78f, null),
            LanternGlow = LoadOrCreateMat("M_WorldVar_LanternGlow.mat", Palette.WindowWarm, 0.62f, 0f, Palette.WindowWarm * 0.70f),
            Quartz = LoadOrCreateMat("M_WorldVar_Quartz.mat", Palette.SailWhite, 0.78f, 0.10f, Palette.WaterFoam * 0.20f),
            Lavender = LoadOrCreateMat("M_WorldVar_Lavender.mat", Palette.FlowerLavender, 0.26f, 0f, null),
            StoneDark = LoadOrCreateMat("M_WorldVar_StoneDark.mat", Palette.GraniteDark, 0.18f, 0f, null),
            Rope = LoadOrCreateMat("M_WorldVar_Rope.mat", Palette.ThatchGolden, 0.18f, 0f, null),
            IvyVine = LoadOrCreateMat("M_WorldVar_IvyVine.mat", Color.Lerp(Palette.BarkWarm, Palette.FoliageDeep, 0.35f), 0.18f, 0f, null),
        };
    }

    private static Material LoadOrCreateMat(string fileName, Color col, float smooth, float metal, Color? emission)
    {
        string path = MatFolder + "/" + fileName;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Mesh BuildOctaBlobMesh()
    {
        var verts = new Vector3[]
        {
            new Vector3(0f, 0.55f, 0f), new Vector3(0.55f, 0f, 0f), new Vector3(0f, 0f, 0.55f),
            new Vector3(-0.55f, 0f, 0f), new Vector3(0f, 0f, -0.55f), new Vector3(0f, -0.55f, 0f)
        };
        int[] tris = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
        Mesh m = new Mesh { name = "M_WorldVar_Blob" };
        m.vertices = verts; m.triangles = tris;
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildHexPrismMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int sides = 6;
        for (int i = 0; i <= sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
            verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f));
        }
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = i * 2 + 1, b1 = (i + 1) * 2, t1 = (i + 1) * 2 + 1;
            tris.Add(b0); tris.Add(t0); tris.Add(t1);
            tris.Add(b0); tris.Add(t1); tris.Add(b1);
        }
        int topC = verts.Count; verts.Add(new Vector3(0f, 0.5f, 0f));
        int botC = verts.Count; verts.Add(new Vector3(0f, -0.5f, 0f));
        for (int i = 0; i < sides; i++)
        {
            tris.Add(topC); tris.Add((i + 1) * 2 + 1); tris.Add(i * 2 + 1);
            tris.Add(botC); tris.Add(i * 2); tris.Add((i + 1) * 2);
        }
        Mesh m = new Mesh { name = "M_WorldVar_Prism" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh BuildCrystalSpireMesh()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        const int sides = 5;
        for (int i = 0; i <= sides; i++)
        {
            float a = (i / (float)sides) * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f));
            verts.Add(new Vector3(Mathf.Cos(a) * 0.36f, 0.72f, Mathf.Sin(a) * 0.36f));
        }
        for (int i = 0; i < sides; i++)
        {
            int b0 = i * 2, t0 = i * 2 + 1, b1 = (i + 1) * 2, t1 = (i + 1) * 2 + 1;
            tris.Add(b0); tris.Add(t0); tris.Add(t1);
            tris.Add(b0); tris.Add(t1); tris.Add(b1);
        }
        int tip = verts.Count; verts.Add(new Vector3(0f, 1.05f, 0f));
        for (int i = 0; i < sides; i++)
        {
            tris.Add(i * 2 + 1); tris.Add(tip); tris.Add((i + 1) * 2 + 1);
        }
        Mesh m = new Mesh { name = "M_WorldVar_Crystal" };
        m.SetVertices(verts); m.SetTriangles(tris, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    private static Mesh SaveMesh(string path, string name, Mesh src)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            src.name = name;
            AssetDatabase.CreateAsset(src, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }
        existing.Clear();
        existing.name = name;
        existing.vertices = src.vertices;
        existing.normals = src.normals;
        existing.triangles = src.triangles;
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(src);
        return existing;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void RemoveChildrenByPrefix(Transform p, string prefix)
    {
        for (int i = p.childCount - 1; i >= 0; i--)
        {
            Transform ch = p.GetChild(i);
            if (ch != null && ch.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Object.DestroyImmediate(ch.gameObject);
            }
        }
    }

    private static GameObject AddMeshPart(Transform p, string name, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool castShadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = castShadows;
        return go;
    }

    private static GameObject AddPrim(Transform p, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool castShadows)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(p, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = castShadows;
        return go;
    }

    private static void EnsureFolderTree(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
