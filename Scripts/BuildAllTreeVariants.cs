using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;
using SunnySettlers.World;

public static class BuildAllTreeVariants
{
    private const string MatFolder = "Assets/Art/Materials/Trees";
    private const string SharedMeshFolder = "Assets/Art/World/Trees/Shared/Meshes";
    private const string WorldPrefabFolder = "Assets/Resources/Prefabs/World";

    private sealed class TreeMats
    {
        public Material PineBark;
        public Material OakBark;
        public Material BirchBark;
        public Material BirchStripe;
        public Material Deadwood;
        public Material Cone;

        public Material PineDeep;
        public Material PineMid;
        public Material PineTip;

        public Material OakDeep;
        public Material OakMid;
        public Material OakSunlit;

        public Material AutumnRusset;
        public Material AutumnAmber;
        public Material AutumnGold;
        public Material AutumnCrimson;
        public Material BirchLimeGold;

        public Material Litter;
        public Material Moss;
        public Material Rock;
        public Material MushroomRed;
        public Material MushroomStem;
        public Material ShelfFungi;
        public Material BlossomCream;
        public Material BlossomPink;
        public Material FlowerLavender;
        public Material NestStraw;
        public Material BerryRed;

        public Mesh BlobMesh;   // 12-tri faceted icosa/octahedral gem (replaces 760-tri Sphere)
        public Mesh PrismMesh;  // 12-tri 6-sided prism (replaces 700-tri Capsule/Cylinder)
    }

    public static string ApplyAll()
    {
        EnsureFolderTree(MatFolder);
        EnsureFolderTree(SharedMeshFolder);
        EnsureFolderTree(WorldPrefabFolder);

        TreeMats m = CreateOrLoadMaterials();
        m.BlobMesh = SaveDirectMesh($"{SharedMeshFolder}/M_Tree_LowPolyBlob.asset", "M_Tree_LowPolyBlob", BuildOctaBlobMesh());
        m.PrismMesh = SaveDirectMesh($"{SharedMeshFolder}/M_Tree_LowPolyPrism.asset", "M_Tree_LowPolyPrism", BuildHexPrismMesh());

        BuildTreePrefab("Tree_Pine", root => BuildPineVariants(root.transform, m));
        BuildTreePrefab("Tree_Oak", root => BuildOakVariants(root.transform, m));
        BuildTreePrefab("Tree_AutumnOak", root => BuildAutumnOakVariants(root.transform, m));
        BuildTreePrefab("Tree_Birch", root => BuildBirchVariants(root.transform, m));

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        return ShowcaseAll16();
    }

    public static string ShowcaseFamily(string familyName)
    {
        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();
        GameObject activeRoot = GameObject.Find("ActiveAssetRoot");
        if (activeRoot == null) activeRoot = new GameObject("ActiveAssetRoot");
        ClearChildren(activeRoot.transform);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldPrefabFolder}/{familyName}.prefab");
        if (prefab == null) throw new InvalidOperationException("Missing prefab: " + familyName);

        for (int v = 0; v < 4; v++)
        {
            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, activeRoot.transform) as GameObject;
            inst.name = $"{familyName}_V{v}";
            inst.transform.localPosition = new Vector3(-4.5f + v * 3.0f, 0f, 0f);
            TreeVisualPrefab tvp = inst.GetComponent<TreeVisualPrefab>();
            if (tvp != null) tvp.ApplyVariant(v);
        }

        FrameScene(new Vector3(0f, 1.45f, 0f), 160f, 18f, 9.2f);
        return $"Showcase {familyName} V0..V3";
    }

    public static string ShowcaseAll16()
    {
        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();
        GameObject activeRoot = GameObject.Find("ActiveAssetRoot");
        if (activeRoot == null) activeRoot = new GameObject("ActiveAssetRoot");
        ClearChildren(activeRoot.transform);

        string[] families = { "Tree_Pine", "Tree_Oak", "Tree_AutumnOak", "Tree_Birch" };
        for (int r = 0; r < families.Length; r++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldPrefabFolder}/{families[r]}.prefab");
            if (prefab == null) continue;
            for (int v = 0; v < 4; v++)
            {
                GameObject inst = PrefabUtility.InstantiatePrefab(prefab, activeRoot.transform) as GameObject;
                inst.name = $"{families[r]}_V{v}";
                inst.transform.localPosition = new Vector3(-4.5f + v * 3.0f, 0f, -4.5f + r * 3.0f);
                TreeVisualPrefab tvp = inst.GetComponent<TreeVisualPrefab>();
                if (tvp != null) tvp.ApplyVariant(v);
            }
        }

        FrameScene(new Vector3(0f, 1.25f, 0f), 152f, 26f, 13.8f);
        return "Tree Gallery 4x4 (16 variants, low-poly optimized) live on AssetWorkbench";
    }

    private static void BuildTreePrefab(string familyName, Action<GameObject> buildAction)
    {
        string prefabPath = $"{WorldPrefabFolder}/{familyName}.prefab";
        string meshFolder = $"Assets/Art/World/Trees/{familyName}/Meshes";
        EnsureFolderTree(meshFolder);

        GameObject root = new GameObject(familyName);
        try
        {
            TreeVisualPrefab tvp = root.AddComponent<TreeVisualPrefab>();
            tvp.treeFamily = familyName;

            buildAction(root);
            tvp.StripChildColliders();
            tvp.variantRoots = tvp.DiscoverVariantRoots();
            if (tvp.VariantCount > 0)
            {
                tvp.ApplyVariant(0);
            }

            var meshCache = new Dictionary<Mesh, Mesh>();
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (AssetDatabase.Contains(mf.sharedMesh)) continue;
                mf.sharedMesh = PersistMeshCopy(mf.sharedMesh, meshFolder, meshCache, usedNames);
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    // =========================================================================
    // 1. PINE TREE VARIANTS (V0..V3)
    // =========================================================================

    private static void BuildPineVariants(Transform root, TreeMats m)
    {
        Transform v0 = CreateVariant(root, 0);
        AddRootPatch(v0, 1, 0.94f, m.Litter);
        AddMesh(v0, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(1, 0.19f, 0.05f, 2.60f, 8, 5, 0.08f, 1.55f), Vector3.zero, Quaternion.identity, m.PineBark);
        AddRootFlares(v0, 0f, 0.16f, 0.28f, 4, m.PineBark, m.PrismMesh);
        AddPineBough(v0, "B0", 1, 1.24f, 0.95f, 9, 0.24f, 0.88f, 15f, m.PineDeep);
        AddPineBough(v0, "B1", 11, 1.02f, 0.88f, 9, 0.20f, 1.48f, 52f, m.PineMid);
        AddPineBough(v0, "B2", 21, 0.76f, 0.80f, 8, 0.16f, 2.04f, 118f, m.PineMid);
        AddPineBough(v0, "B3", 31, 0.46f, 0.86f, 7, 0.11f, 2.54f, 200f, m.PineTip);
        AddPinecones(v0, new[] { new Vector3(0.42f, 0.84f, 0.30f), new Vector3(-0.36f, 0.84f, 0.38f), new Vector3(0.18f, 1.44f, -0.34f) }, m.Cone, m.BlobMesh);
        AddMossyRocks(v0, new[] { new Vector3(-0.38f, 0.02f, 0.22f), new Vector3(0.32f, 0.02f, -0.26f) }, 101, m.Rock, m.Moss, m.BlobMesh);
        AddToadstools(v0, new Vector3(0.36f, 0.02f, 0.34f), m.MushroomRed, m.MushroomStem, m.BlobMesh, m.PrismMesh);

        Transform v1 = CreateVariant(root, 1);
        AddRootPatch(v1, 2, 1.02f, m.Litter);
        AddMesh(v1, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(2, 0.23f, 0.06f, 2.75f, 8, 5, 0.10f, 1.60f), Vector3.zero, Quaternion.identity, m.PineBark);
        AddRootFlares(v1, 18f, 0.20f, 0.34f, 5, m.PineBark, m.PrismMesh);
        AddMesh(v1, "DeadSnag", ToyTerrainMeshFactory.CreateBranchMesh(0.065f, 0.022f, 0.62f, 6), new Vector3(0.08f, 0.68f, 0f), Quaternion.Euler(52f, 65f, 0f), m.Deadwood);
        AddPineBough(v1, "B0", 12, 1.38f, 0.92f, 10, 0.26f, 0.92f, 35f, m.PineDeep);
        AddPineBough(v1, "B1", 22, 1.14f, 0.85f, 9, 0.22f, 1.54f, 105f, m.PineMid);
        AddPineBough(v1, "B2", 32, 0.84f, 0.82f, 8, 0.18f, 2.12f, 210f, m.PineMid);
        AddPineBough(v1, "B3", 42, 0.48f, 0.84f, 7, 0.12f, 2.66f, 300f, m.PineTip);
        AddShelfFungi(v1, 0.18f, 0.92f, -30f, m.ShelfFungi, m.PrismMesh);
        AddMossyRocks(v1, new[] { new Vector3(-0.46f, 0.02f, -0.24f), new Vector3(0.42f, 0.02f, 0.28f) }, 111, m.Rock, m.Moss, m.BlobMesh);

        Transform v2 = CreateVariant(root, 2);
        AddRootPatch(v2, 3, 0.88f, m.Litter);
        AddMesh(v2, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(3, 0.17f, 0.04f, 3.10f, 8, 5, 0.06f, 1.50f), Vector3.zero, Quaternion.identity, m.PineBark);
        AddRootFlares(v2, 35f, 0.14f, 0.25f, 4, m.PineBark, m.PrismMesh);
        AddPineBough(v2, "B0", 13, 1.04f, 0.80f, 9, 0.22f, 0.82f, 0f, m.PineDeep);
        AddPineBough(v2, "B1", 23, 0.90f, 0.78f, 9, 0.20f, 1.38f, 44f, m.PineDeep);
        AddPineBough(v2, "B2", 33, 0.74f, 0.76f, 8, 0.18f, 1.92f, 96f, m.PineMid);
        AddPineBough(v2, "B3", 43, 0.56f, 0.74f, 8, 0.14f, 2.42f, 152f, m.PineMid);
        AddPineBough(v2, "B4", 53, 0.38f, 0.84f, 7, 0.10f, 2.90f, 215f, m.PineTip);
        AddFernClump(v2, new Vector3(-0.34f, 0.02f, 0.26f), 121, m.PineMid, m.PineTip);
        AddBerryBush(v2, new Vector3(0.32f, 0.02f, 0.22f), m.OakDeep, m.BerryRed, m.BlobMesh);

        Transform v3 = CreateVariant(root, 3);
        AddRootPatch(v3, 4, 0.96f, m.Litter);
        GameObject leanPivot = new GameObject("LeanPivot");
        leanPivot.transform.SetParent(v3, false);
        leanPivot.transform.localRotation = Quaternion.Euler(0f, 25f, -7.5f);
        AddMesh(leanPivot.transform, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(4, 0.20f, 0.05f, 2.65f, 8, 5, 0.10f, 1.55f), Vector3.zero, Quaternion.identity, m.PineBark);
        AddPineBough(leanPivot.transform, "B0", 14, 1.16f, 0.88f, 9, 0.24f, 0.94f, 20f, m.PineDeep);
        AddPineBough(leanPivot.transform, "B1", 24, 0.94f, 0.84f, 8, 0.20f, 1.54f, 85f, m.PineMid);
        AddPineBough(leanPivot.transform, "B2", 34, 0.68f, 0.78f, 8, 0.16f, 2.08f, 160f, m.PineMid);
        AddPineBough(leanPivot.transform, "B3", 44, 0.44f, 0.80f, 7, 0.11f, 2.55f, 240f, m.PineTip);
        AddRootFlares(v3, 12f, 0.18f, 0.36f, 4, m.PineBark, m.PrismMesh);
        AddMossyRocks(v3, new[] { new Vector3(-0.32f, 0.02f, -0.18f) }, 131, m.Rock, m.Moss, m.BlobMesh);
        AddLowPolyPart(v3, "FallenBranch", m.PrismMesh, new Vector3(0.44f, 0.05f, -0.28f), new Vector3(0.08f, 0.36f, 0.08f), Quaternion.Euler(88f, 38f, 0f), m.Deadwood, false);
    }

    // =========================================================================
    // 2. OAK TREE VARIANTS (V0..V3)
    // =========================================================================

    private static void BuildOakVariants(Transform root, TreeMats m)
    {
        Transform v0 = CreateVariant(root, 0);
        AddRootPatch(v0, 5, 0.98f, m.Litter);
        AddMesh(v0, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(5, 0.26f, 0.12f, 1.62f, 8, 5, 0.14f, 1.65f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v0, 8f, 0.22f, 0.34f, 5, m.OakBark, m.PrismMesh);
        AddOakBranches(v0, 4, 15f, 1.15f, 0.95f, m.OakBark);
        AddOakCanopy(v0, 10, 1f, m.OakDeep, m.OakMid, m.OakSunlit);
        AddShelfFungi(v0, 0.21f, 0.68f, 35f, m.ShelfFungi, m.PrismMesh);
        AddFernClump(v0, new Vector3(-0.42f, 0.02f, 0.28f), 201, m.OakDeep, m.OakSunlit);

        Transform v1 = CreateVariant(root, 1);
        AddRootPatch(v1, 6, 1.04f, m.Litter);
        AddMesh(v1, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(6, 0.30f, 0.14f, 1.48f, 9, 5, 0.16f, 1.70f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v1, 24f, 0.24f, 0.38f, 5, m.OakBark, m.PrismMesh);
        AddLowPolyPart(v1, "Knothole", m.BlobMesh, new Vector3(0.06f, 0.62f, 0.20f), new Vector3(0.11f, 0.14f, 0.05f), Quaternion.identity, m.BirchStripe, false);
        AddOakBranches(v1, 4, 52f, 1.08f, 1.04f, m.OakBark);
        AddOakCanopy(v1, 12, 1.12f, m.OakDeep, m.OakMid, m.OakSunlit);
        AddTrunkIvy(v1, 0.21f, 1.32f, 211, m.PineBark, m.OakDeep, m.OakSunlit, m.BlobMesh, m.PrismMesh);
        AddMossyRocks(v1, new[] { new Vector3(0.42f, 0.02f, -0.26f) }, 212, m.Rock, m.Moss, m.BlobMesh);
        AddWildflowers(v1, new Vector3(-0.36f, 0.02f, 0.38f), 213, m.Moss, m.BlossomPink, m.BlossomCream, m.BlobMesh);

        Transform v2 = CreateVariant(root, 2);
        AddRootPatch(v2, 7, 1.00f, m.Litter);
        AddMesh(v2, "TrunkBase", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(7, 0.25f, 0.17f, 0.96f, 8, 4, 0.10f, 1.55f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v2, 42f, 0.20f, 0.34f, 4, m.OakBark, m.PrismMesh);
        AddMesh(v2, "ForkL", ToyTerrainMeshFactory.CreateBranchMesh(0.13f, 0.07f, 1.18f, 7), new Vector3(0f, 0.86f, 0f), Quaternion.Euler(0f, 18f, 24f), m.OakBark);
        AddMesh(v2, "ForkR", ToyTerrainMeshFactory.CreateBranchMesh(0.13f, 0.07f, 1.14f, 7), new Vector3(0f, 0.86f, 0f), Quaternion.Euler(0f, 198f, 22f), m.OakBark);
        AddCanopyLobe(v2, "LobeL", 22, 0.88f, 0.72f, 0.84f, new Vector3(-0.46f, 1.92f, 0.14f), m.OakDeep);
        AddCanopyLobe(v2, "LobeR", 23, 0.86f, 0.70f, 0.82f, new Vector3(0.46f, 1.98f, -0.14f), m.OakMid);
        AddCanopyLobe(v2, "LobeC", 24, 0.82f, 0.68f, 0.80f, new Vector3(0.02f, 2.38f, 0.04f), m.OakSunlit);
        AddCanopyLobe(v2, "LobeF", 25, 0.64f, 0.54f, 0.64f, new Vector3(0.10f, 1.78f, 0.50f), m.OakMid);
        AddCanopyLobe(v2, "LobeB", 26, 0.62f, 0.52f, 0.62f, new Vector3(-0.12f, 1.82f, -0.48f), m.OakDeep);
        AddBirdsNest(v2, new Vector3(-0.22f, 1.24f, 0.08f), m.NestStraw, m.BlossomCream, m.PrismMesh, m.BlobMesh);
        AddToadstools(v2, new Vector3(0.38f, 0.02f, 0.30f), m.MushroomRed, m.MushroomStem, m.BlobMesh, m.PrismMesh);

        Transform v3 = CreateVariant(root, 3);
        AddRootPatch(v3, 8, 0.96f, m.Litter);
        AddMesh(v3, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(8, 0.24f, 0.11f, 1.66f, 8, 5, 0.13f, 1.60f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v3, 55f, 0.20f, 0.32f, 4, m.OakBark, m.PrismMesh);
        AddOakBranches(v3, 3, 28f, 1.18f, 0.92f, m.OakBark);
        AddOakCanopy(v3, 14, 0.98f, m.OakDeep, m.OakMid, m.OakSunlit);
        AddBlossomClusters(v3, m.BlossomPink, m.BlossomCream, m.BlobMesh);
        AddFernClump(v3, new Vector3(0.38f, 0.02f, -0.30f), 231, m.OakDeep, m.OakSunlit);
    }

    // =========================================================================
    // 3. AUTUMN OAK VARIANTS (V0..V3)
    // =========================================================================

    private static void BuildAutumnOakVariants(Transform root, TreeMats m)
    {
        Transform v0 = CreateVariant(root, 0);
        AddRootPatch(v0, 9, 0.98f, m.Litter);
        AddMesh(v0, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(9, 0.24f, 0.11f, 1.58f, 8, 5, 0.14f, 1.65f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v0, 12f, 0.20f, 0.32f, 4, m.OakBark, m.PrismMesh);
        AddOakBranches(v0, 3, 18f, 1.15f, 0.92f, m.OakBark);
        AddOakCanopy(v0, 16, 1.0f, m.AutumnRusset, m.AutumnAmber, m.AutumnGold);
        AddFallenLeaves(v0, 301, m.AutumnRusset, m.AutumnAmber, m.AutumnGold);
        AddToadstools(v0, new Vector3(-0.38f, 0.02f, 0.32f), m.MushroomRed, m.MushroomStem, m.BlobMesh, m.PrismMesh);

        Transform v1 = CreateVariant(root, 1);
        AddRootPatch(v1, 10, 0.96f, m.Litter);
        AddMesh(v1, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(10, 0.23f, 0.10f, 1.76f, 8, 5, 0.12f, 1.60f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v1, 32f, 0.19f, 0.32f, 4, m.OakBark, m.PrismMesh);
        AddOakBranches(v1, 4, 42f, 1.26f, 0.96f, m.OakBark);
        AddOakCanopy(v1, 18, 1.04f, m.AutumnCrimson, m.AutumnRusset, m.AutumnAmber);
        AddTrunkIvy(v1, 0.18f, 1.20f, 311, m.PineBark, m.OakDeep, m.AutumnCrimson, m.BlobMesh, m.PrismMesh);
        AddMossyRocks(v1, new[] { new Vector3(-0.42f, 0.02f, -0.22f) }, 312, m.Rock, m.Moss, m.BlobMesh);
        AddFallenLeaves(v1, 313, m.AutumnCrimson, m.AutumnRusset, m.AutumnAmber);

        Transform v2 = CreateVariant(root, 2);
        AddRootPatch(v2, 11, 1.02f, m.Litter);
        AddMesh(v2, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(11, 0.27f, 0.13f, 1.48f, 8, 5, 0.15f, 1.68f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v2, 60f, 0.22f, 0.36f, 5, m.OakBark, m.PrismMesh);
        AddOakBranches(v2, 4, 8f, 1.12f, 1.02f, m.OakBark);
        AddOakCanopy(v2, 20, 1.08f, m.AutumnAmber, m.AutumnGold, m.AutumnGold);
        AddShelfFungi(v2, 0.22f, 0.56f, -45f, m.ShelfFungi, m.PrismMesh);
        AddShelfFungi(v2, 0.20f, 0.88f, -15f, m.ShelfFungi, m.PrismMesh);
        AddFernClump(v2, new Vector3(0.42f, 0.02f, 0.26f), 321, m.AutumnRusset, m.AutumnGold);
        AddFallenLeaves(v2, 322, m.AutumnGold, m.AutumnAmber, m.AutumnRusset);

        Transform v3 = CreateVariant(root, 3);
        AddRootPatch(v3, 12, 0.96f, m.Litter);
        AddMesh(v3, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(12, 0.24f, 0.11f, 1.64f, 8, 5, 0.16f, 1.65f), Vector3.zero, Quaternion.identity, m.OakBark);
        AddRootFlares(v3, 4f, 0.20f, 0.34f, 4, m.OakBark, m.PrismMesh);
        AddOakBranches(v3, 4, 24f, 1.18f, 1.14f, m.OakBark);
        AddCanopyLobe(v3, "Lobe1", 28, 0.72f, 0.56f, 0.70f, new Vector3(0.48f, 1.94f, 0.32f), m.AutumnRusset);
        AddCanopyLobe(v3, "Lobe2", 29, 0.68f, 0.54f, 0.66f, new Vector3(-0.46f, 2.02f, -0.26f), m.AutumnAmber);
        AddCanopyLobe(v3, "Lobe3", 30, 0.62f, 0.50f, 0.60f, new Vector3(-0.14f, 2.34f, 0.38f), m.AutumnGold);
        AddCanopyLobe(v3, "Lobe4", 31, 0.58f, 0.48f, 0.56f, new Vector3(0.18f, 2.46f, -0.18f), m.AutumnCrimson);
        AddFallenLeaves(v3, 331, m.AutumnCrimson, m.AutumnRusset, m.AutumnGold);
        AddLowPolyPart(v3, "FallenBough", m.PrismMesh, new Vector3(-0.46f, 0.045f, -0.32f), new Vector3(0.075f, 0.34f, 0.075f), Quaternion.Euler(88f, -40f, 0f), m.Deadwood, false);
    }

    // =========================================================================
    // 4. SILVER BIRCH VARIANTS (V0..V3)
    // =========================================================================

    private static void BuildBirchVariants(Transform root, TreeMats m)
    {
        Transform v0 = CreateVariant(root, 0);
        AddRootPatch(v0, 13, 0.90f, m.Litter);
        AddMesh(v0, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(13, 0.19f, 0.08f, 1.82f, 8, 5, 0.10f, 1.45f), Vector3.zero, Quaternion.identity, m.BirchBark);
        AddBirchBands(v0, Vector3.zero, Quaternion.identity, 0.16f, 0.11f, new[] { 0.42f, 0.78f, 1.15f, 1.48f }, m.BirchStripe, m.PrismMesh);
        AddRootFlares(v0, 20f, 0.15f, 0.26f, 4, m.BirchBark, m.PrismMesh);
        AddOakBranches(v0, 3, 22f, 1.32f, 0.88f, m.BirchBark);
        AddBirchCanopy(v0, 32, 0.95f, m.AutumnAmber, m.AutumnGold, m.BirchLimeGold);
        AddFernClump(v0, new Vector3(-0.34f, 0.02f, 0.28f), 401, m.OakDeep, m.OakSunlit);
        AddToadstools(v0, new Vector3(0.32f, 0.02f, -0.24f), m.MushroomRed, m.MushroomStem, m.BlobMesh, m.PrismMesh);

        Transform v1 = CreateVariant(root, 1);
        AddRootPatch(v1, 14, 0.98f, m.Litter);
        Transform stemA = new GameObject("StemA").transform;
        stemA.SetParent(v1, false);
        stemA.localPosition = new Vector3(-0.14f, 0f, -0.05f);
        stemA.localRotation = Quaternion.Euler(4f, 0f, 9f);
        AddMesh(stemA, "TrunkA", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(14, 0.15f, 0.07f, 1.92f, 8, 5, 0.09f, 1.40f), Vector3.zero, Quaternion.identity, m.BirchBark);
        AddBirchBands(stemA, Vector3.zero, Quaternion.identity, 0.13f, 0.09f, new[] { 0.46f, 0.92f, 1.38f }, m.BirchStripe, m.PrismMesh);

        Transform stemB = new GameObject("StemB").transform;
        stemB.SetParent(v1, false);
        stemB.localPosition = new Vector3(0.14f, 0f, 0.06f);
        stemB.localRotation = Quaternion.Euler(-4f, 0f, -10f);
        AddMesh(stemB, "TrunkB", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(15, 0.14f, 0.06f, 1.76f, 8, 5, 0.08f, 1.40f), Vector3.zero, Quaternion.identity, m.BirchBark);
        AddBirchBands(stemB, Vector3.zero, Quaternion.identity, 0.12f, 0.08f, new[] { 0.38f, 0.86f, 1.28f }, m.BirchStripe, m.PrismMesh);

        AddCanopyLobe(v1, "TwinA", 36, 0.78f, 0.68f, 0.76f, new Vector3(-0.42f, 2.02f, -0.10f), m.AutumnGold);
        AddCanopyLobe(v1, "TwinB", 37, 0.76f, 0.64f, 0.74f, new Vector3(0.40f, 1.88f, 0.12f), m.AutumnAmber);
        AddCanopyLobe(v1, "TwinTop", 38, 0.72f, 0.62f, 0.70f, new Vector3(-0.08f, 2.46f, 0.04f), m.BirchLimeGold);
        AddCanopyLobe(v1, "TwinSide", 39, 0.56f, 0.50f, 0.56f, new Vector3(0.16f, 1.72f, -0.44f), m.AutumnGold);
        AddMossyRocks(v1, new[] { new Vector3(0.02f, 0.02f, -0.28f) }, 411, m.Rock, m.Moss, m.BlobMesh);
        AddFallenLeaves(v1, 412, m.AutumnGold, m.AutumnAmber, m.BirchLimeGold);

        Transform v2 = CreateVariant(root, 2);
        AddRootPatch(v2, 16, 0.88f, m.Litter);
        AddMesh(v2, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(16, 0.17f, 0.07f, 2.12f, 8, 5, 0.08f, 1.40f), Vector3.zero, Quaternion.identity, m.BirchBark);
        AddBirchBands(v2, Vector3.zero, Quaternion.identity, 0.15f, 0.09f, new[] { 0.45f, 0.88f, 1.32f, 1.72f }, m.BirchStripe, m.PrismMesh);
        AddRootFlares(v2, 48f, 0.14f, 0.24f, 4, m.BirchBark, m.PrismMesh);
        AddOakBranches(v2, 3, 62f, 1.56f, 0.78f, m.BirchBark);
        AddBirchCanopy(v2, 40, 0.90f, m.BirchLimeGold, m.AutumnGold, m.OakSunlit);
        AddWildflowers(v2, new Vector3(-0.34f, 0.02f, 0.26f), 421, m.Moss, m.FlowerLavender, m.BlossomCream, m.BlobMesh);
        AddMossyRocks(v2, new[] { new Vector3(0.30f, 0.02f, 0.24f) }, 422, m.Rock, m.Moss, m.BlobMesh);

        Transform v3 = CreateVariant(root, 3);
        AddRootPatch(v3, 17, 0.92f, m.Litter);
        Transform arch = new GameObject("ArchPivot").transform;
        arch.SetParent(v3, false);
        arch.localRotation = Quaternion.Euler(0f, -35f, 8f);
        AddMesh(arch, "Trunk", ToyTerrainMeshFactory.CreateTaperedTrunkMesh(17, 0.18f, 0.08f, 1.92f, 8, 5, 0.12f, 1.45f), Vector3.zero, Quaternion.identity, m.BirchBark);
        AddBirchBands(arch, Vector3.zero, Quaternion.identity, 0.15f, 0.10f, new[] { 0.40f, 0.84f, 1.26f, 1.60f }, m.BirchStripe, m.PrismMesh);
        AddOakBranches(arch, 3, 12f, 1.36f, 0.88f, m.BirchBark);
        AddBirchCanopy(arch, 44, 0.96f, m.AutumnAmber, m.AutumnGold, m.BirchLimeGold);
        AddShelfFungi(arch, 0.15f, 0.64f, 20f, m.ShelfFungi, m.PrismMesh);
        AddRootFlares(v3, 15f, 0.14f, 0.26f, 4, m.BirchBark, m.PrismMesh);
        AddFernClump(v3, new Vector3(0.36f, 0.02f, -0.26f), 431, m.OakDeep, m.OakSunlit);
        AddFernClump(v3, new Vector3(-0.34f, 0.02f, 0.30f), 432, m.PineMid, m.BirchLimeGold);
    }

    // =========================================================================
    // LOW-POLY MODULAR DETAIL BUILDERS (12-TRI PRIMITIVES, ZERO COLLIDERS)
    // =========================================================================

    private static Transform CreateVariant(Transform parent, int idx)
    {
        GameObject go = new GameObject($"Variant_{idx}");
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void AddRootPatch(Transform p, int seed, float radius, Material litterMat)
    {
        Mesh m = ToyTerrainMeshFactory.CreateOrganicPatchMesh(seed, radius, radius * 0.90f, 0.014f, -0.02f, 14);
        GameObject go = AddMesh(p, "RootPatch", m, Vector3.zero, Quaternion.identity, litterMat);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void AddPineBough(Transform p, string name, int seed, float r, float h, int segs, float droop, float y, float yawDeg, Material mat)
    {
        Mesh m = ToyTerrainMeshFactory.CreatePineBoughTierMesh(seed, r, h, segs, droop);
        AddMesh(p, name, m, new Vector3(0f, y, 0f), Quaternion.Euler(0f, yawDeg, 0f), mat);
    }

    private static void AddOakBranches(Transform p, int count, float baseYaw, float yStart, float len, Material mat)
    {
        Mesh bMesh = ToyTerrainMeshFactory.CreateBranchMesh(0.095f, 0.038f, len, 6);
        for (int i = 0; i < count; i++)
        {
            float yaw = baseYaw + i * (360f / count);
            AddMesh(p, $"Branch_{i}", bMesh, new Vector3(0f, yStart + (i % 2) * 0.10f, 0f),
                Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(36f, 0f, 0f), mat);
        }
    }

    private static void AddOakCanopy(Transform p, int seedBase, float scale, Material deep, Material mid, Material top)
    {
        AddCanopyLobe(p, "Main", seedBase + 0, 0.96f * scale, 0.80f * scale, 0.92f * scale, new Vector3(0f, 2.02f, 0f), mid);
        AddCanopyLobe(p, "Low1", seedBase + 1, 0.68f * scale, 0.56f * scale, 0.66f * scale, new Vector3(0.54f * scale, 1.74f, 0.32f * scale), deep);
        AddCanopyLobe(p, "Low2", seedBase + 2, 0.66f * scale, 0.54f * scale, 0.64f * scale, new Vector3(-0.50f * scale, 1.80f, -0.30f * scale), mid);
        AddCanopyLobe(p, "Low3", seedBase + 3, 0.62f * scale, 0.52f * scale, 0.62f * scale, new Vector3(-0.12f * scale, 1.76f, 0.55f * scale), deep);
        AddCanopyLobe(p, "Low4", seedBase + 4, 0.60f * scale, 0.50f * scale, 0.58f * scale, new Vector3(0.38f * scale, 1.86f, -0.46f * scale), deep);
        AddCanopyLobe(p, "Shoulder", seedBase + 5, 0.58f * scale, 0.48f * scale, 0.56f * scale, new Vector3(-0.42f * scale, 2.22f, 0.24f * scale), top);
        AddCanopyLobe(p, "Crown", seedBase + 6, 0.66f * scale, 0.56f * scale, 0.64f * scale, new Vector3(0.08f * scale, 2.46f, -0.08f * scale), top);
    }

    private static void AddBirchCanopy(Transform p, int seedBase, float scale, Material matA, Material matB, Material matC)
    {
        AddCanopyLobe(p, "Main", seedBase + 0, 0.80f * scale, 0.72f * scale, 0.78f * scale, new Vector3(0f, 2.22f, 0f), matB);
        AddCanopyLobe(p, "Side1", seedBase + 1, 0.58f * scale, 0.52f * scale, 0.56f * scale, new Vector3(0.46f * scale, 1.96f, 0.24f * scale), matA);
        AddCanopyLobe(p, "Side2", seedBase + 2, 0.56f * scale, 0.50f * scale, 0.54f * scale, new Vector3(-0.44f * scale, 2.02f, -0.24f * scale), matB);
        AddCanopyLobe(p, "Side3", seedBase + 3, 0.52f * scale, 0.48f * scale, 0.52f * scale, new Vector3(-0.10f * scale, 1.94f, 0.44f * scale), matA);
        AddCanopyLobe(p, "Top", seedBase + 4, 0.56f * scale, 0.54f * scale, 0.54f * scale, new Vector3(0.05f * scale, 2.66f, -0.04f * scale), matC);
    }

    private static void AddCanopyLobe(Transform p, string name, int seed, float rx, float ry, float rz, Vector3 pos, Material mat)
    {
        Mesh m = ToyTerrainMeshFactory.CreateCanopyClusterMesh(seed, rx, ry, rz, 0.24f);
        AddMesh(p, name, m, pos, Quaternion.Euler(0f, (seed * 37) % 360, 0f), mat);
    }

    private static void AddRootFlares(Transform p, float yawOffset, float width, float spread, int count, Material mat, Mesh prismMesh)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (yawOffset + i * (360f / count)) * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Cos(a) * spread * 0.55f, 0.14f, Mathf.Sin(a) * spread * 0.55f);
            float yawDeg = -Mathf.Atan2(Mathf.Sin(a), Mathf.Cos(a)) * Mathf.Rad2Deg + 90f;
            AddLowPolyPart(p, $"RootFlare_{i}", prismMesh, pos, new Vector3(width * 0.72f, spread * 0.68f, width * 0.72f),
                Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(58f, 0f, 0f), mat, false);
        }
    }

    private static void AddPinecones(Transform p, Vector3[] positions, Material coneMat, Mesh blobMesh)
    {
        for (int i = 0; i < positions.Length; i++)
        {
            AddLowPolyPart(p, $"Pinecone_{i}", blobMesh, positions[i], new Vector3(0.08f, 0.13f, 0.08f), Quaternion.Euler(12f, i * 40f, 8f), coneMat, false);
        }
    }

    private static void AddShelfFungi(Transform p, float trunkR, float y, float yawDeg, Material fungiMat, Mesh prismMesh)
    {
        float rad = yawDeg * Mathf.Deg2Rad;
        for (int i = 0; i < 3; i++)
        {
            float a = rad + (i - 1) * 0.22f;
            float dy = y + (i - 1) * 0.07f;
            AddLowPolyPart(p, $"ShelfFungi_{i}", prismMesh,
                new Vector3(Mathf.Cos(a) * trunkR, dy, Mathf.Sin(a) * trunkR),
                new Vector3(0.16f - i * 0.02f, 0.018f, 0.14f), Quaternion.Euler(0f, -yawDeg, 0f), fungiMat, false);
        }
    }

    private static void AddBirchBands(Transform p, Vector3 origin, Quaternion rot, float baseR, float topR, float[] heights, Material stripeMat, Mesh prismMesh)
    {
        for (int i = 0; i < heights.Length; i++)
        {
            float t = Mathf.Clamp01(heights[i] / 1.9f);
            float r = Mathf.Lerp(baseR, topR, t) * 2.15f;
            AddLowPolyPart(p, $"BirchBand_{i}", prismMesh, origin + Vector3.up * heights[i],
                new Vector3(r, 0.022f, r), rot, stripeMat, false);
        }
    }

    private static void AddMossyRocks(Transform p, Vector3[] positions, int seed, Material rockMat, Material mossMat, Mesh blobMesh)
    {
        for (int i = 0; i < positions.Length; i++)
        {
            Mesh rMesh = ToyTerrainMeshFactory.CreateFacetedRockMesh(seed + i * 7, 0.24f, 0.16f, 0.22f, 0.24f, 0.30f);
            AddMesh(p, $"Rock_{i}", rMesh, positions[i], Quaternion.Euler(0f, i * 62f, 0f), rockMat);
            AddLowPolyPart(p, $"RockMoss_{i}", blobMesh, positions[i] + new Vector3(0.03f, 0.12f, -0.02f),
                new Vector3(0.24f, 0.09f, 0.20f), Quaternion.identity, mossMat, false);
        }
    }

    private static void AddToadstools(Transform p, Vector3 pos, Material capMat, Material stemMat, Mesh blobMesh, Mesh prismMesh)
    {
        var holder = new GameObject("Toadstools");
        holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 3; i++)
        {
            float ox = (i - 1) * 0.09f;
            float oz = (i % 2) * 0.07f;
            float h = 0.08f + (i % 2) * 0.03f;
            AddLowPolyPart(holder.transform, $"Stem_{i}", prismMesh, new Vector3(ox, h * 0.5f, oz), new Vector3(0.035f, h * 0.5f, 0.035f), Quaternion.identity, stemMat, false);
            AddLowPolyPart(holder.transform, $"Cap_{i}", blobMesh, new Vector3(ox, h + 0.015f, oz), new Vector3(0.115f, 0.06f, 0.115f), Quaternion.identity, capMat, false);
        }
    }

    private static void AddFernClump(Transform p, Vector3 pos, int seed, Material darkMat, Material lightMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("Ferns");
        holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos;
        for (int f = 0; f < 5; f++)
        {
            float yaw = f * 72f + (float)(rng.NextDouble() * 20.0 - 10.0);
            Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            GameObject frond = AddPrim(holder.transform, PrimitiveType.Cube, $"Frond_{f}", dir * 0.13f + Vector3.up * 0.09f,
                new Vector3(0.08f, 0.025f, 0.30f), new Vector3(-28f, yaw, 0f), f % 2 == 0 ? darkMat : lightMat);
            frond.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    private static void AddBerryBush(Transform p, Vector3 pos, Material bushMat, Material berryMat, Mesh blobMesh)
    {
        var holder = new GameObject("BerryBush");
        holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos;
        AddLowPolyPart(holder.transform, "BushCore", blobMesh, new Vector3(0f, 0.14f, 0f), new Vector3(0.38f, 0.30f, 0.36f), Quaternion.identity, bushMat, true);
        for (int b = 0; b < 5; b++)
        {
            float a = b * 72f * Mathf.Deg2Rad;
            AddLowPolyPart(holder.transform, $"Berry_{b}", blobMesh,
                new Vector3(Mathf.Cos(a) * 0.15f, 0.18f + (b % 2) * 0.04f, Mathf.Sin(a) * 0.14f), Vector3.one * 0.06f, Quaternion.identity, berryMat, false);
        }
    }

    private static void AddWildflowers(Transform p, Vector3 pos, int seed, Material mossMat, Material flA, Material flB, Mesh blobMesh)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("Wildflowers");
        holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos;
        AddLowPolyPart(holder.transform, "Tuft", blobMesh, new Vector3(0f, 0.04f, 0f), new Vector3(0.36f, 0.09f, 0.32f), Quaternion.identity, mossMat, false);
        for (int i = 0; i < 6; i++)
        {
            float fx = (float)(rng.NextDouble() * 0.26 - 0.13);
            float fz = (float)(rng.NextDouble() * 0.22 - 0.11);
            AddLowPolyPart(holder.transform, $"Fl_{i}", blobMesh, new Vector3(fx, 0.10f, fz), Vector3.one * 0.075f, Quaternion.identity, i % 2 == 0 ? flA : flB, false);
        }
    }

    private static void AddTrunkIvy(Transform p, float trunkR, float maxH, int seed, Material vineMat, Material darkLeaf, Material brightLeaf, Mesh blobMesh, Mesh prismMesh)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("TrunkIvy");
        holder.transform.SetParent(p, false);
        const int steps = 12;
        Vector3 prev = Vector3.zero;
        for (int i = 0; i < steps; i++)
        {
            float t = i / (float)(steps - 1);
            float ang = -0.6f + t * 2.4f;
            float y = Mathf.Lerp(0.08f, maxH, t);
            float r = Mathf.Lerp(trunkR + 0.04f, trunkR * 0.72f, t);
            Vector3 cur = new Vector3(Mathf.Cos(ang) * r, y, Mathf.Sin(ang) * r);
            if (i > 0)
            {
                Vector3 mid = (prev + cur) * 0.5f;
                Vector3 diff = cur - prev;
                AddLowPolyPart(holder.transform, $"VineSeg_{i}", prismMesh, mid,
                    new Vector3(0.036f, diff.magnitude * 0.55f, 0.036f), Quaternion.FromToRotation(Vector3.up, diff), vineMat, false);
            }
            if (i % 2 == 1)
            {
                AddLowPolyPart(holder.transform, $"IvyLeaf_{i}", blobMesh, cur + new Vector3(Mathf.Cos(ang) * 0.04f, 0.02f, Mathf.Sin(ang) * 0.04f),
                    new Vector3(0.15f, 0.07f, 0.13f), Quaternion.Euler(20f, (float)rng.NextDouble() * 180f, 0f), (i % 4 == 1) ? darkLeaf : brightLeaf, false);
            }
            prev = cur;
        }
    }

    private static void AddBirdsNest(Transform p, Vector3 pos, Material strawMat, Material eggMat, Mesh prismMesh, Mesh blobMesh)
    {
        var holder = new GameObject("BirdsNest");
        holder.transform.SetParent(p, false);
        holder.transform.localPosition = pos;
        AddLowPolyPart(holder.transform, "NestCup", prismMesh, Vector3.zero, new Vector3(0.24f, 0.055f, 0.24f), Quaternion.identity, strawMat, false);
        AddLowPolyPart(holder.transform, "Egg1", blobMesh, new Vector3(-0.04f, 0.05f, 0.02f), new Vector3(0.06f, 0.072f, 0.06f), Quaternion.identity, eggMat, false);
        AddLowPolyPart(holder.transform, "Egg2", blobMesh, new Vector3(0.04f, 0.05f, -0.02f), new Vector3(0.058f, 0.07f, 0.058f), Quaternion.identity, eggMat, false);
    }

    private static void AddBlossomClusters(Transform p, Material pinkMat, Material creamMat, Mesh blobMesh)
    {
        Vector3[] pts =
        {
            new Vector3(-0.56f, 2.02f, 0.56f),
            new Vector3(0.64f, 1.88f, 0.44f),
            new Vector3(0.22f, 2.58f, 0.36f),
            new Vector3(-0.34f, 2.38f, -0.44f),
            new Vector3(0.48f, 2.18f, -0.50f),
            new Vector3(-0.14f, 1.66f, 0.78f),
            new Vector3(0.18f, 2.74f, -0.18f)
        };
        for (int i = 0; i < pts.Length; i++)
        {
            AddLowPolyPart(p, $"Blossom_{i}", blobMesh, pts[i], Vector3.one * 0.17f, Quaternion.Euler(0f, i * 35f, 0f), i % 2 == 0 ? pinkMat : creamMat, false);
        }
    }

    private static void AddFallenLeaves(Transform p, int seed, Material mA, Material mB, Material mC)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("FallenLeaves");
        holder.transform.SetParent(p, false);
        for (int i = 0; i < 8; i++)
        {
            float a = (float)(rng.NextDouble() * Math.PI * 2.0);
            float r = 0.28f + (float)rng.NextDouble() * 0.58f;
            Material mat = (i % 3 == 0) ? mA : (i % 3 == 1 ? mB : mC);
            GameObject leaf = AddPrim(holder.transform, PrimitiveType.Cube, $"Leaf_{i}",
                new Vector3(Mathf.Cos(a) * r, 0.018f, Mathf.Sin(a) * r),
                new Vector3(0.11f, 0.018f, 0.08f), new Vector3(0f, (float)rng.NextDouble() * 180f, 0f), mat);
            leaf.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    // =========================================================================
    // LOW-POLY SHARED MESHES (8-12 TRIANGLES EACH)
    // =========================================================================

    private static Mesh BuildOctaBlobMesh()
    {
        var verts = new Vector3[]
        {
            new Vector3(0f, 0.55f, 0f),
            new Vector3(0.55f, 0f, 0f),
            new Vector3(0f, 0f, 0.55f),
            new Vector3(-0.55f, 0f, 0f),
            new Vector3(0f, 0f, -0.55f),
            new Vector3(0f, -0.55f, 0f)
        };
        int[] tris =
        {
            0, 2, 1,  0, 3, 2,  0, 4, 3,  0, 1, 4,
            5, 1, 2,  5, 2, 3,  5, 3, 4,  5, 4, 1
        };
        Mesh m = new Mesh { name = "M_Tree_LowPolyBlob" };
        m.vertices = verts;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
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
        Mesh m = new Mesh { name = "M_Tree_LowPolyPrism" };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh SaveDirectMesh(string assetPath, string name, Mesh src)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null)
        {
            src.name = name;
            AssetDatabase.CreateAsset(src, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }
        existing.Clear();
        existing.name = name;
        CopyMeshData(src, existing);
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(src);
        return existing;
    }

    // =========================================================================
    // SHARED ASSET & SCENE HELPERS
    // =========================================================================

    private static GameObject AddLowPolyPart(Transform p, string name, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, bool castShadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = castShadows;
        return go;
    }

    private static GameObject AddMesh(Transform p, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(p, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        return go;
    }

    private static GameObject AddPrim(Transform p, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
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
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        return go;
    }

    private static Mesh PersistMeshCopy(Mesh source, string meshFolder, Dictionary<Mesh, Mesh> cache, HashSet<string> usedNames)
    {
        if (cache.TryGetValue(source, out Mesh cached) && cached != null) return cached;

        string baseName = string.IsNullOrEmpty(source.name) ? "TreeMesh" : Sanitize(source.name);
        string uniqueName = baseName;
        int idx = 1;
        while (!usedNames.Add(uniqueName))
        {
            uniqueName = $"{baseName}_{idx++}";
        }

        string assetPath = $"{meshFolder}/{uniqueName}.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null)
        {
            Mesh copy = new Mesh { name = uniqueName };
            CopyMeshData(source, copy);
            AssetDatabase.CreateAsset(copy, assetPath);
            Mesh loaded = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            cache[source] = loaded;
            return loaded;
        }

        existing.Clear();
        existing.name = uniqueName;
        CopyMeshData(source, existing);
        EditorUtility.SetDirty(existing);
        cache[source] = existing;
        return existing;
    }

    private static void CopyMeshData(Mesh src, Mesh dst)
    {
        dst.vertices = src.vertices;
        dst.normals = src.normals;
        dst.uv = src.uv;
        dst.triangles = src.triangles;
        if (dst.normals == null || dst.normals.Length != dst.vertexCount) dst.RecalculateNormals();
        dst.RecalculateBounds();
    }

    private static string Sanitize(string raw)
    {
        var sb = new System.Text.StringBuilder(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            sb.Append(char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_');
        }
        return sb.ToString();
    }

    private static TreeMats CreateOrLoadMaterials()
    {
        return new TreeMats
        {
            PineBark = LoadOrCreateMat("M_Tree_PineBark.mat", Palette.BarkDeep, 0.16f, 0f),
            OakBark = LoadOrCreateMat("M_Tree_OakBark.mat", Palette.BarkWarm, 0.18f, 0f),
            BirchBark = LoadOrCreateMat("M_Tree_BirchBark.mat", Palette.BirchBark, 0.18f, 0f),
            BirchStripe = LoadOrCreateMat("M_Tree_BirchStripe.mat", Palette.IronForged, 0.16f, 0f),
            Deadwood = LoadOrCreateMat("M_Tree_Deadwood.mat", Palette.OakWeathered, 0.16f, 0f),
            Cone = LoadOrCreateMat("M_Tree_Cone.mat", Palette.TimberDark, 0.18f, 0f),

            PineDeep = LoadOrCreateMat("M_Tree_PineDeep.mat", Palette.PineDeep, 0.20f, 0f),
            PineMid = LoadOrCreateMat("M_Tree_PineMid.mat", Palette.PineMid, 0.22f, 0f),
            PineTip = LoadOrCreateMat("M_Tree_PineTip.mat", Palette.PineTip, 0.24f, 0f),

            OakDeep = LoadOrCreateMat("M_Tree_OakDeep.mat", Palette.OakDeep, 0.20f, 0f),
            OakMid = LoadOrCreateMat("M_Tree_OakMid.mat", Palette.OakMid, 0.22f, 0f),
            OakSunlit = LoadOrCreateMat("M_Tree_OakSunlit.mat", Palette.OakSunlit, 0.24f, 0f),

            AutumnRusset = LoadOrCreateMat("M_Tree_AutumnRusset.mat", Palette.AutumnRusset, 0.22f, 0f),
            AutumnAmber = LoadOrCreateMat("M_Tree_AutumnAmber.mat", Palette.AutumnAmber, 0.24f, 0f),
            AutumnGold = LoadOrCreateMat("M_Tree_AutumnGold.mat", Palette.AutumnGoldLeaf, 0.26f, 0f),
            AutumnCrimson = LoadOrCreateMat("M_Tree_AutumnCrimson.mat", Palette.RoofTerracottaRich, 0.22f, 0f),
            BirchLimeGold = LoadOrCreateMat("M_Tree_BirchLimeGold.mat", Color.Lerp(Palette.AutumnGoldLeaf, Palette.OakSunlit, 0.45f), 0.25f, 0f),

            Litter = LoadOrCreateMat("M_Tree_Litter.mat", Palette.HighlandGrass, 0.10f, 0f),
            Moss = LoadOrCreateMat("M_Tree_Moss.mat", Palette.GrassTuftLush, 0.18f, 0f),
            Rock = LoadOrCreateMat("M_Tree_Rock.mat", Palette.GraniteMid, 0.20f, 0f),
            MushroomRed = LoadOrCreateMat("M_Tree_MushroomRed.mat", Palette.MushroomRed, 0.30f, 0f),
            MushroomStem = LoadOrCreateMat("M_Tree_MushroomStem.mat", Palette.PlasterCream, 0.20f, 0f),
            ShelfFungi = LoadOrCreateMat("M_Tree_ShelfFungi.mat", Palette.SandstoneWarm, 0.18f, 0f),
            BlossomCream = LoadOrCreateMat("M_Tree_BlossomCream.mat", Palette.LighthouseCream, 0.24f, 0f),
            BlossomPink = LoadOrCreateMat("M_Tree_BlossomPink.mat", Palette.FlowerPink, 0.26f, 0f),
            FlowerLavender = LoadOrCreateMat("M_Tree_FlowerLavender.mat", Palette.FlowerLavender, 0.26f, 0f),
            NestStraw = LoadOrCreateMat("M_Tree_NestStraw.mat", Palette.ThatchGolden, 0.18f, 0f),
            BerryRed = LoadOrCreateMat("M_Tree_BerryRed.mat", Palette.AlertCoral, 0.32f, 0f),
        };
    }

    private static Material LoadOrCreateMat(string fileName, Color color, float smoothness, float metallic)
    {
        string path = MatFolder + "/" + fileName;
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) urpLit = Shader.Find("Standard");
            mat = new Material(urpLit);
            AssetDatabase.CreateAsset(mat, path);
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void FrameScene(Vector3 target, float yawDeg, float pitchDeg, float dist)
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(target, Quaternion.Euler(pitchDeg, yawDeg, 0f), dist);
            sv.Repaint();
        }
    }

    private static void ClearChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
        }
    }

    private static void EnsureFolderTree(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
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
