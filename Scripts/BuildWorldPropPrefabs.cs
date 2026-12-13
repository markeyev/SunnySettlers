using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

/// <summary>
/// Out-of-Assets builder for promo-inspired WoodenBridge, StoneDeposit_Large, and StoneDeposit_Small prefabs,
/// plus dedicated AssetWorkbench showcase layouts for side-by-side Full/Partial/Depleted verification.
/// </summary>
public static class BuildWorldPropPrefabs
{
    private const string WorldPrefabsFolder = "Assets/Resources/Prefabs/World";
    private const string BridgeMeshFolder = "Assets/Art/World/Bridge/Meshes";
    private const string StoneMeshFolder = "Assets/Art/World/StoneDeposits/Meshes";
    private const string MaterialsFolder = "Assets/Art/Materials";
    private const string ShowcaseRootName = "__ShowcaseProps";

    private const string BridgePrefabPath = WorldPrefabsFolder + "/WoodenBridge.prefab";
    private const string LargeStonePrefabPath = WorldPrefabsFolder + "/StoneDeposit_Large.prefab";
    private const string SmallStonePrefabPath = WorldPrefabsFolder + "/StoneDeposit_Small.prefab";

    public static string BuildAll()
    {
        EnsureFolderTree(WorldPrefabsFolder);
        EnsureFolderTree(BridgeMeshFolder);
        EnsureFolderTree(StoneMeshFolder);
        EnsureFolderTree(MaterialsFolder);

        // Load persisted pattern textures & base URP material
        Texture2D woodTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Pat_wood.png");
        Texture2D beamTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Pat_timber_beam.png");
        Texture2D rockTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Textures/Pat_rock.png");
        Material baseLit = Resources.Load<Material>("BaseMaterials/BaseUrpLit");
        Material baseTrans = Resources.Load<Material>("BaseMaterials/BaseUrpLitTransparent");

        // Persisted bridge & quarry materials
        Material plankWarmMat = EnsureLitMat("M_BridgePlankWarm", baseLit, Hex("#C78D52"), 0.24f, 0f, woodTex, Vector2.one);
        Material plankMidMat = EnsureLitMat("M_BridgePlankMid", baseLit, Hex("#B27A42"), 0.24f, 0f, woodTex, Vector2.one);
        Material timberDarkMat = EnsureLitMat("M_BridgeTimberDark", baseLit, Hex("#624026"), 0.22f, 0f, beamTex, Vector2.one);
        Material ironMat = FindMatByPrefix("M_IronForged_") ?? EnsureLitMat("M_BridgeIron", baseLit, Palette.IronForged, 0.44f, 0.65f, null, Vector2.one);

        Material graniteBrightMat = EnsureLitMat("M_QuarryGraniteBright", baseLit, Hex("#D2D7DE"), 0.18f, 0f, rockTex, new Vector2(1.2f, 1.2f));
        Material graniteMidMat = EnsureLitMat("M_QuarryGraniteMid", baseLit, Hex("#AAB2BC"), 0.16f, 0f, rockTex, new Vector2(1.2f, 1.2f));
        Material graniteShadeMat = EnsureLitMat("M_QuarryGraniteShade", baseLit, Hex("#7D8590"), 0.14f, 0f, rockTex, new Vector2(1.2f, 1.2f));
        Material activeDustMat = EnsureLitMat("M_QuarryActiveDust", baseLit, Hex("#9FA4AB"), 0.08f, 0f, rockTex, new Vector2(2.0f, 2.0f));
        Material depletedDustMat = EnsureLitMat("M_QuarryDepletedDust", baseLit, Hex("#675F55"), 0.06f, 0f, rockTex, new Vector2(2.0f, 2.0f));
        Material depletedRubbleMat = EnsureLitMat("M_QuarryDepletedRubble", baseLit, Hex("#545961"), 0.10f, 0f, rockTex, new Vector2(1.4f, 1.4f));

        // Showcase-only river material (not referenced by prefabs)
        EnsureTransparentMat("M_ShowcaseRiverWater", baseTrans, new Color(0.20f, 0.62f, 0.72f, 0.86f), 0.26f);

        BuildWoodenBridgePrefab(plankWarmMat, plankMidMat, timberDarkMat, ironMat, graniteMidMat, graniteShadeMat);
        BuildLargeStoneDepositPrefab(graniteBrightMat, graniteMidMat, graniteShadeMat, activeDustMat, depletedDustMat, depletedRubbleMat, timberDarkMat);
        BuildSmallStoneDepositPrefab(graniteBrightMat, graniteMidMat, graniteShadeMat, activeDustMat, depletedDustMat, depletedRubbleMat, timberDarkMat);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Built WoodenBridge, StoneDeposit_Large, StoneDeposit_Small";
    }

    public static string SetupShowcase(string mode)
    {
        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();
        ClearShowcaseObjects();

        // Hide active asset root & footprint ring during multi-prop showcase
        GameObject activeRoot = GameObject.Find("ActiveAssetRoot");
        if (activeRoot != null)
        {
            for (int i = activeRoot.transform.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(activeRoot.transform.GetChild(i).gameObject);
            }
        }
        GameObject ring = GameObject.Find("FootprintRing");
        if (ring != null) ring.SetActive(false);

        var root = new GameObject(ShowcaseRootName).transform;
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0) view = SceneView.sceneViews[0] as SceneView;

        if (mode == "bridge")
        {
            BuildBridgeShowcaseScene(root);
            PositionScaleRef(new Vector3(-0.9f, 0.14f, -4.4f), Quaternion.Euler(0f, 18f, 0f));
            if (view != null) view.LookAtDirect(new Vector3(0f, 0.65f, 0f), Quaternion.Euler(28f, -44f, 0f), 7.4f);
        }
        else if (mode == "stone_large")
        {
            BuildStoneStatesShowcase(root, LargeStonePrefabPath, new[] { 8, 2, 0 }, spacing: 3.1f);
            PositionScaleRef(new Vector3(-4.6f, 0f, -0.4f), Quaternion.Euler(0f, -15f, 0f));
            if (view != null) view.LookAtDirect(new Vector3(-0.35f, 0.65f, 0f), Quaternion.Euler(24f, 174f, 0f), 6.2f);
        }
        else if (mode == "stone_small")
        {
            BuildStoneStatesShowcase(root, SmallStonePrefabPath, new[] { 5, 1, 0 }, spacing: 2.3f);
            PositionScaleRef(new Vector3(-3.6f, 0f, -0.3f), Quaternion.Euler(0f, -15f, 0f));
            if (view != null) view.LookAtDirect(new Vector3(-0.3f, 0.45f, 0f), Quaternion.Euler(24f, 174f, 0f), 4.9f);
        }

        if (view != null) view.Repaint();
        return $"Showcase ready: {mode}";
    }

    public static string FinishCleanWorkbench()
    {
        ClearShowcaseObjects();
        GameObject ring = GameObject.Find("FootprintRing");
        if (ring != null)
        {
            ring.SetActive(true);
            ring.transform.localScale = new Vector3(4.0f, 0.004f, 4.0f);
        }

        BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.TownHall);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        return "Workbench cleaned and all assets saved.";
    }

    private static void BuildBridgeShowcaseScene(Transform root)
    {
        Material riverMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/M_ShowcaseRiverWater.mat");
        Material grassMat = Palette.GetLit("WorkbenchGrass", Palette.MeadowGrass, 0.14f, 0f);
        Material dirtMat = Palette.GetLit("ShowcaseTrail", Palette.RoadDirt, 0.12f, 0f);
        Material gravelMat = AssetDatabase.LoadAssetAtPath<Material>(MaterialsFolder + "/M_QuarryDepletedDust.mat");

        // Shallow river bed + translucent river water running along X (bridge crosses along Z)
        AddPrimitive(root, PrimitiveType.Cube, "ShowcaseRiverBed", new Vector3(0f, -0.48f, 0f), new Vector3(13f, 0.16f, 4.4f), Vector3.zero, gravelMat);
        GameObject water = AddPrimitive(root, PrimitiveType.Cube, "ShowcaseRiverWater", new Vector3(0f, -0.02f, 0f), new Vector3(13f, 0.08f, 4.1f), Vector3.zero, riverMat);
        ProceduralMeshCombiner.SetShadowMode(water, ShadowCastingMode.Off, false);

        // Two grass banks + sandy dirt trail approaching both sides of bridge
        AddPrimitive(root, PrimitiveType.Cube, "BankNear", new Vector3(0f, -0.06f, -4.3f), new Vector3(13f, 0.22f, 4.6f), Vector3.zero, grassMat);
        AddPrimitive(root, PrimitiveType.Cube, "BankFar", new Vector3(0f, -0.06f, 4.3f), new Vector3(13f, 0.22f, 4.6f), Vector3.zero, grassMat);
        AddPrimitive(root, PrimitiveType.Cube, "TrailNear", new Vector3(0f, 0.055f, -4.9f), new Vector3(2.4f, 0.03f, 3.2f), Vector3.zero, dirtMat);
        AddPrimitive(root, PrimitiveType.Cube, "TrailFar", new Vector3(0f, 0.055f, 4.9f), new Vector3(2.4f, 0.03f, 3.2f), Vector3.zero, dirtMat);

        GameObject bridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BridgePrefabPath);
        GameObject inst = PrefabUtility.InstantiatePrefab(bridgePrefab, root) as GameObject;
        if (inst != null)
        {
            inst.transform.position = new Vector3(0f, 0.14f, 0f);
        }
    }

    private static void BuildStoneStatesShowcase(Transform root, string prefabPath, int[] states, float spacing)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        int maxAmount = states[0];
        for (int i = 0; i < states.Length; i++)
        {
            float x = (i - 1) * spacing;
            GameObject inst = PrefabUtility.InstantiatePrefab(prefab, root) as GameObject;
            if (inst != null)
            {
                inst.name = $"{prefab.name}_State_{states[i]}of{maxAmount}";
                inst.transform.position = new Vector3(x, 0f, 0f);
                var vp = inst.GetComponent<StoneDepositVisualPrefab>();
                if (vp != null)
                {
                    vp.ApplyRemainingState(states[i], maxAmount, false);
                }
            }
        }
    }

    private static void BuildWoodenBridgePrefab(
        Material plankWarmMat,
        Material plankMidMat,
        Material timberDarkMat,
        Material ironMat,
        Material graniteMidMat,
        Material graniteShadeMat)
    {
        var temp = new GameObject("WoodenBridge");
        try
        {
            Transform b = temp.transform;

            Mesh plankMesh = PersistMesh(BridgeMeshFolder, "BridgePlank",
                () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(2.96f, 0.105f, 0.37f, 0.022f));
            Mesh rampMesh = PersistMesh(BridgeMeshFolder, "BridgeRampApron",
                () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(2.88f, 0.10f, 0.62f, 0.022f));
            Mesh newelCapMesh = PersistMesh(BridgeMeshFolder, "BridgeNewelCap",
                () => MedievalBuildingMeshFactory.CreatePyramidalSpireMesh(0.28f, 0.28f, 0.13f, 4, 0.01f));
            Mesh rockBankAMesh = PersistMesh(BridgeMeshFolder, "BridgeBankRockA",
                () => CreateQuarryMonolithMesh(710, 0.36f, 0.26f, 0.34f, 0.72f));
            Mesh rockBankBMesh = PersistMesh(BridgeMeshFolder, "BridgeBankRockB",
                () => CreateQuarryMonolithMesh(711, 0.30f, 0.22f, 0.28f, 0.68f));

            const float halfLen = 3.95f;
            float ArchTopY(float z)
            {
                float t = Mathf.Clamp01(1f - (z * z) / (halfLen * halfLen));
                return 0.22f + t * 0.44f;
            }
            float ArchSlopeDeg(float z)
            {
                // dy/dz = -0.88 * z / (halfLen^2); Unity X rotation tilts +Z downward for positive angle
                float dydz = (-0.88f * z) / (halfLen * halfLen);
                return -Mathf.Atan(dydz) * Mathf.Rad2Deg;
            }

            // 1. 17 crisp beveled transverse oak deck planks hugging exact IsOnBridge arch
            const int plankCount = 17;
            for (int i = 0; i < plankCount; i++)
            {
                float z = Mathf.Lerp(-3.44f, 3.44f, i / (float)(plankCount - 1));
                float topY = ArchTopY(z);
                float pitch = ArchSlopeDeg(z);
                CreateMeshPart(b, $"Plank_{i:D2}", plankMesh,
                    new Vector3(0f, topY - 0.052f, z),
                    Quaternion.Euler(pitch, 0f, 0f),
                    (i % 2 == 0) ? plankWarmMat : plankMidMat);
            }

            // 2. Sloped wooden bank approach ramps grounding both ends cleanly into dirt paths
            for (int end = -1; end <= 1; end += 2)
            {
                float zRamp = end * 3.84f;
                string tag = end < 0 ? "S" : "N";
                CreateMeshPart(b, $"ApproachRamp_{tag}", rampMesh,
                    new Vector3(0f, 0.12f, zRamp),
                    Quaternion.Euler(end * 15f, 0f, 0f),
                    plankMidMat);
                AddPrimitive(b, PrimitiveType.Cube, $"SillTimber_{tag}",
                    new Vector3(0f, 0.06f, end * 3.55f),
                    new Vector3(3.16f, 0.14f, 0.22f),
                    Vector3.zero, timberDarkMat);
            }

            // 3. Curved dark-oak side stringer beams & inner under-deck arched joists (8 segments each)
            const int segs = 8;
            for (int s = 0; s < segs; s++)
            {
                float z0 = Mathf.Lerp(-3.55f, 3.55f, s / (float)segs);
                float z1 = Mathf.Lerp(-3.55f, 3.55f, (s + 1) / (float)segs);
                Vector3 mid = new Vector3(0f, (ArchTopY(z0) + ArchTopY(z1)) * 0.5f - 0.13f, (z0 + z1) * 0.5f);
                Vector3 dir = new Vector3(0f, ArchTopY(z1) - ArchTopY(z0), z1 - z0);
                float segLen = dir.magnitude + 0.06f;
                Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);

                for (int side = -1; side <= 1; side += 2)
                {
                    AddPrimitive(b, PrimitiveType.Cube, $"SideStringer_{side}_{s}",
                        new Vector3(side * 1.44f, mid.y, mid.z),
                        new Vector3(0.15f, 0.18f, segLen),
                        rot.eulerAngles, timberDarkMat);
                    AddPrimitive(b, PrimitiveType.Cube, $"InnerJoist_{side}_{s}",
                        new Vector3(side * 0.68f, mid.y - 0.02f, mid.z),
                        new Vector3(0.12f, 0.14f, segLen),
                        rot.eulerAngles, timberDarkMat);
                }
            }

            // 4. Submerged timber pile piers & angled knee braces supporting the arch over river water
            for (int end = -1; end <= 1; end += 2)
            {
                float zPier = end * 1.65f;
                float deckUnderY = ArchTopY(zPier) - 0.14f;
                for (int side = -1; side <= 1; side += 2)
                {
                    float xPier = side * 1.30f;
                    AddPrimitive(b, PrimitiveType.Cylinder, $"TimberPile_{end}_{side}",
                        new Vector3(xPier, (deckUnderY - 0.72f) * 0.5f, zPier),
                        new Vector3(0.18f, (deckUnderY + 0.72f) * 0.5f, 0.18f),
                        Vector3.zero, timberDarkMat);
                    AddPrimitive(b, PrimitiveType.Cube, $"PileStrut_{end}_{side}",
                        new Vector3(xPier, deckUnderY - 0.22f, zPier - end * 0.34f),
                        new Vector3(0.11f, 0.11f, 0.72f),
                        new Vector3(end * 34f, 0f, 0f), timberDarkMat);
                }
                AddPrimitive(b, PrimitiveType.Cube, $"PierCrossBeam_{end}",
                    new Vector3(0f, deckUnderY - 0.06f, zPier),
                    new Vector3(2.90f, 0.13f, 0.16f),
                    Vector3.zero, timberDarkMat);
            }

            // 5. Promo-style square oak posts, end newel posts with pyramid caps, and curved arched handrails
            float[] postZs = { -3.42f, -2.06f, -0.68f, 0.68f, 2.06f, 3.42f };
            for (int side = -1; side <= 1; side += 2)
            {
                float xRail = side * 1.42f;
                for (int p = 0; p < postZs.Length; p++)
                {
                    float pz = postZs[p];
                    float deckY = ArchTopY(pz);
                    bool isEndNewel = (p == 0 || p == postZs.Length - 1);
                    float postH = isEndNewel ? 0.88f : 0.74f;
                    float postW = isEndNewel ? 0.19f : 0.13f;

                    AddPrimitive(b, PrimitiveType.Cube, $"RailPost_{side}_{p}",
                        new Vector3(xRail, deckY + postH * 0.5f - 0.14f, pz),
                        new Vector3(postW, postH, postW),
                        Vector3.zero, timberDarkMat);

                    if (isEndNewel)
                    {
                        float capBaseY = deckY + postH - 0.14f;
                        CreateMeshPart(b, $"NewelCap_{side}_{p}", newelCapMesh,
                            new Vector3(xRail, capBaseY, pz),
                            Quaternion.identity, timberDarkMat);
                        AddPrimitive(b, PrimitiveType.Cube, $"NewelCollar_{side}_{p}",
                            new Vector3(xRail, deckY + 0.06f, pz),
                            new Vector3(0.22f, 0.055f, 0.22f),
                            Vector3.zero, ironMat);
                    }
                }

                // Segmented curved top handrail & lower rail connecting every post pair
                for (int p = 0; p < postZs.Length - 1; p++)
                {
                    float z0 = postZs[p];
                    float z1 = postZs[p + 1];
                    float y0 = ArchTopY(z0) + 0.56f;
                    float y1 = ArchTopY(z1) + 0.56f;
                    Vector3 dir = new Vector3(0f, y1 - y0, z1 - z0);
                    float len = dir.magnitude + 0.04f;
                    Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);

                    AddPrimitive(b, PrimitiveType.Cube, $"TopRail_{side}_{p}",
                        new Vector3(xRail, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                        new Vector3(0.14f, 0.10f, len),
                        rot.eulerAngles, plankWarmMat);
                    AddPrimitive(b, PrimitiveType.Cube, $"LowerRail_{side}_{p}",
                        new Vector3(xRail, (y0 + y1) * 0.5f - 0.30f, (z0 + z1) * 0.5f),
                        new Vector3(0.085f, 0.075f, len),
                        rot.eulerAngles, timberDarkMat);
                }
            }

            // 6. Small natural riverside boulders tucked organically outside the bank landings
            CreateMeshPart(b, "BankBoulder_SW", rockBankAMesh, new Vector3(-1.88f, -0.02f, -3.22f), Quaternion.Euler(0f, 25f, 0f), graniteMidMat);
            CreateMeshPart(b, "BankBoulder_SE", rockBankBMesh, new Vector3(1.84f, -0.02f, -3.35f), Quaternion.Euler(0f, -40f, 0f), graniteShadeMat);
            CreateMeshPart(b, "BankBoulder_NW", rockBankBMesh, new Vector3(-1.82f, -0.02f, 3.28f), Quaternion.Euler(0f, 115f, 0f), graniteShadeMat);
            CreateMeshPart(b, "BankBoulder_NE", rockBankAMesh, new Vector3(1.90f, -0.02f, 3.18f), Quaternion.Euler(0f, -15f, 0f), graniteMidMat);

            PrefabUtility.SaveAsPrefabAsset(temp, BridgePrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    private static void BuildLargeStoneDepositPrefab(
        Material brightMat,
        Material midMat,
        Material shadeMat,
        Material activeDustMat,
        Material depletedDustMat,
        Material depletedRubbleMat,
        Material darkWoodMat)
    {
        var temp = new GameObject("StoneDeposit_Large");
        try
        {
            Transform r = temp.transform;

            Mesh activeFloorMesh = PersistMesh(StoneMeshFolder, "Large_ActiveFloor",
                () => ToyTerrainMeshFactory.CreateOrganicPatchMesh(21, 1.48f, 1.32f, 0.025f, -0.015f, 16));
            Mesh depletedFloorMesh = PersistMesh(StoneMeshFolder, "Large_DepletedFloor",
                () => ToyTerrainMeshFactory.CreateOrganicPatchMesh(22, 1.42f, 1.26f, 0.022f, -0.020f, 16));
            Mesh cutBlockA = PersistMesh(StoneMeshFolder, "Large_CutBlockA",
                () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.46f, 0.24f, 0.34f, 0.03f));
            Mesh cutBlockB = PersistMesh(StoneMeshFolder, "Large_CutBlockB",
                () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.38f, 0.20f, 0.30f, 0.028f));

            // 6 bold stepped angular granite quarry monoliths (index 0 = last standing when 1 left; 5 = first mined)
            Mesh mono0 = PersistMesh(StoneMeshFolder, "Large_Monolith0", () => CreateQuarryMonolithMesh(101, 0.48f, 0.92f, 0.42f, 0.72f));
            Mesh mono1 = PersistMesh(StoneMeshFolder, "Large_Monolith1", () => CreateQuarryMonolithMesh(102, 0.44f, 1.04f, 0.40f, 0.68f));
            Mesh mono2 = PersistMesh(StoneMeshFolder, "Large_Monolith2", () => CreateQuarryMonolithMesh(103, 0.46f, 0.98f, 0.42f, 0.74f));
            Mesh mono3 = PersistMesh(StoneMeshFolder, "Large_Monolith3", () => CreateQuarryMonolithMesh(104, 0.50f, 1.24f, 0.44f, 0.70f));
            Mesh mono4 = PersistMesh(StoneMeshFolder, "Large_Monolith4", () => CreateQuarryMonolithMesh(105, 0.58f, 1.58f, 0.50f, 0.66f));
            Mesh mono5 = PersistMesh(StoneMeshFolder, "Large_Monolith5", () => CreateQuarryMonolithMesh(106, 0.46f, 1.38f, 0.42f, 0.64f));

            Mesh flatRubbleA = PersistMesh(StoneMeshFolder, "Large_FlatRubbleA", () => CreateQuarryMonolithMesh(121, 0.24f, 0.085f, 0.19f, 0.60f));
            Mesh flatRubbleB = PersistMesh(StoneMeshFolder, "Large_FlatRubbleB", () => CreateQuarryMonolithMesh(122, 0.18f, 0.065f, 0.16f, 0.55f));

            // ActiveBaseGroup: light dust apron + fresh chiseled cut blocks (hidden when 0 stone left!)
            var activeGroup = new GameObject("ActiveBaseGroup").transform;
            activeGroup.SetParent(r, false);
            GameObject activeFloor = CreateMeshPart(activeGroup, "ActiveQuarryApron", activeFloorMesh, Vector3.zero, Quaternion.identity, activeDustMat);
            ProceduralMeshCombiner.SetShadowMode(activeFloor, ShadowCastingMode.Off, true);
            CreateMeshPart(activeGroup, "CutBlock_1", cutBlockA, new Vector3(-0.62f, 0.11f, -0.58f), Quaternion.Euler(0f, 22f, 0f), brightMat);
            CreateMeshPart(activeGroup, "CutBlock_2", cutBlockB, new Vector3(-0.56f, 0.32f, -0.56f), Quaternion.Euler(0f, 10f, 0f), midMat);
            CreateMeshPart(activeGroup, "CutBlock_3", cutBlockA, new Vector3(0.66f, 0.11f, -0.44f), Quaternion.Euler(0f, -34f, 0f), brightMat);

            // RockChunks[0..5]: bright sunlit pale-grey angular quarry cliff slabs
            var chunks = new Transform[6];
            chunks[0] = CreateMeshPart(r, "RockChunk0", mono0, new Vector3(-0.14f, 0f, -0.18f), Quaternion.Euler(0f, 12f, 0f), brightMat).transform;
            chunks[1] = CreateMeshPart(r, "RockChunk1", mono1, new Vector3(0.54f, 0f, -0.12f), Quaternion.Euler(0f, -26f, 0f), midMat).transform;
            chunks[2] = CreateMeshPart(r, "RockChunk2", mono2, new Vector3(-0.64f, 0f, 0.14f), Quaternion.Euler(0f, 48f, 0f), shadeMat).transform;
            chunks[3] = CreateMeshPart(r, "RockChunk3", mono3, new Vector3(0.32f, 0f, 0.42f), Quaternion.Euler(0f, 118f, 0f), brightMat).transform;
            chunks[4] = CreateMeshPart(r, "RockChunk4", mono4, new Vector3(-0.08f, 0f, 0.22f), Quaternion.Euler(0f, -8f, 0f), brightMat).transform;
            chunks[5] = CreateMeshPart(r, "RockChunk5", mono5, new Vector3(-0.46f, 0.18f, 0.34f), Quaternion.Euler(4f, 32f, -6f), midMat).transform;

            // DepletedBaseGroup: flat dark quarry scar + tiny flat rubble chips + fallen marker peg
            var depletedGroup = new GameObject("DepletedBaseGroup").transform;
            depletedGroup.SetParent(r, false);
            GameObject depFloor = CreateMeshPart(depletedGroup, "DepletedScar", depletedFloorMesh, Vector3.zero, Quaternion.identity, depletedDustMat);
            ProceduralMeshCombiner.SetShadowMode(depFloor, ShadowCastingMode.Off, true);

            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f + 0.4f;
                float rad = (i % 2 == 0) ? 0.56f : 0.32f;
                GameObject chip = CreateMeshPart(
                    depletedGroup,
                    $"DepletedChip_{i}",
                    (i % 2 == 0) ? flatRubbleA : flatRubbleB,
                    new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad),
                    Quaternion.Euler(0f, i * 62f, 0f),
                    depletedRubbleMat);
                ProceduralMeshCombiner.SetShadowMode(chip, ShadowCastingMode.Off, true);
            }
            AddPrimitive(depletedGroup, PrimitiveType.Cylinder, "FallenQuarryPeg",
                new Vector3(0.24f, 0.032f, -0.46f), new Vector3(0.055f, 0.24f, 0.055f), new Vector3(88f, 28f, 0f), darkWoodMat);

            var vp = temp.AddComponent<StoneDepositVisualPrefab>();
            vp.isLargeDeposit = true;
            vp.activeBaseGroup = activeGroup.gameObject;
            vp.rockChunks = chunks;
            vp.depletedBaseGroup = depletedGroup.gameObject;
            vp.ApplyRemainingState(8, 8, false);

            PrefabUtility.SaveAsPrefabAsset(temp, LargeStonePrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    private static void BuildSmallStoneDepositPrefab(
        Material brightMat,
        Material midMat,
        Material shadeMat,
        Material activeDustMat,
        Material depletedDustMat,
        Material depletedRubbleMat,
        Material darkWoodMat)
    {
        var temp = new GameObject("StoneDeposit_Small");
        try
        {
            Transform r = temp.transform;

            Mesh activeFloorMesh = PersistMesh(StoneMeshFolder, "Small_ActiveFloor",
                () => ToyTerrainMeshFactory.CreateOrganicPatchMesh(31, 0.96f, 0.88f, 0.022f, -0.015f, 14));
            Mesh depletedFloorMesh = PersistMesh(StoneMeshFolder, "Small_DepletedFloor",
                () => ToyTerrainMeshFactory.CreateOrganicPatchMesh(32, 0.92f, 0.84f, 0.018f, -0.018f, 14));
            Mesh cutBlock = PersistMesh(StoneMeshFolder, "Small_CutBlock",
                () => MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.34f, 0.18f, 0.26f, 0.026f));

            Mesh mono0 = PersistMesh(StoneMeshFolder, "Small_Monolith0", () => CreateQuarryMonolithMesh(201, 0.36f, 0.72f, 0.32f, 0.70f));
            Mesh mono1 = PersistMesh(StoneMeshFolder, "Small_Monolith1", () => CreateQuarryMonolithMesh(202, 0.32f, 0.56f, 0.30f, 0.72f));
            Mesh mono2 = PersistMesh(StoneMeshFolder, "Small_Monolith2", () => CreateQuarryMonolithMesh(203, 0.42f, 0.94f, 0.38f, 0.66f));
            Mesh mono3 = PersistMesh(StoneMeshFolder, "Small_Monolith3", () => CreateQuarryMonolithMesh(204, 0.30f, 0.64f, 0.28f, 0.70f));

            Mesh flatRubble = PersistMesh(StoneMeshFolder, "Small_FlatRubble", () => CreateQuarryMonolithMesh(221, 0.18f, 0.065f, 0.15f, 0.55f));

            var activeGroup = new GameObject("ActiveBaseGroup").transform;
            activeGroup.SetParent(r, false);
            GameObject activeFloor = CreateMeshPart(activeGroup, "ActiveQuarryApron", activeFloorMesh, Vector3.zero, Quaternion.identity, activeDustMat);
            ProceduralMeshCombiner.SetShadowMode(activeFloor, ShadowCastingMode.Off, true);
            CreateMeshPart(activeGroup, "CutBlock_1", cutBlock, new Vector3(0.42f, 0.085f, -0.34f), Quaternion.Euler(0f, -24f, 0f), brightMat);

            var chunks = new Transform[4];
            chunks[0] = CreateMeshPart(r, "RockChunk0", mono0, new Vector3(-0.18f, 0f, -0.10f), Quaternion.Euler(0f, 18f, 0f), brightMat).transform;
            chunks[1] = CreateMeshPart(r, "RockChunk1", mono1, new Vector3(0.28f, 0f, -0.06f), Quaternion.Euler(0f, -38f, 0f), midMat).transform;
            chunks[2] = CreateMeshPart(r, "RockChunk2", mono2, new Vector3(0.02f, 0f, 0.22f), Quaternion.Euler(0f, 8f, 0f), brightMat).transform;
            chunks[3] = CreateMeshPart(r, "RockChunk3", mono3, new Vector3(-0.34f, 0f, 0.20f), Quaternion.Euler(0f, 74f, 0f), shadeMat).transform;

            var depletedGroup = new GameObject("DepletedBaseGroup").transform;
            depletedGroup.SetParent(r, false);
            GameObject depFloor = CreateMeshPart(depletedGroup, "DepletedScar", depletedFloorMesh, Vector3.zero, Quaternion.identity, depletedDustMat);
            ProceduralMeshCombiner.SetShadowMode(depFloor, ShadowCastingMode.Off, true);

            for (int i = 0; i < 4; i++)
            {
                float ang = (i / 4f) * Mathf.PI * 2f + 0.55f;
                GameObject chip = CreateMeshPart(
                    depletedGroup,
                    $"DepletedChip_{i}",
                    flatRubble,
                    new Vector3(Mathf.Cos(ang) * 0.30f, 0f, Mathf.Sin(ang) * 0.28f),
                    Quaternion.Euler(0f, i * 85f, 0f),
                    depletedRubbleMat);
                ProceduralMeshCombiner.SetShadowMode(chip, ShadowCastingMode.Off, true);
            }
            AddPrimitive(depletedGroup, PrimitiveType.Cylinder, "FallenQuarryPeg",
                new Vector3(0.18f, 0.028f, -0.26f), new Vector3(0.048f, 0.18f, 0.048f), new Vector3(88f, -22f, 0f), darkWoodMat);

            var vp = temp.AddComponent<StoneDepositVisualPrefab>();
            vp.isLargeDeposit = false;
            vp.activeBaseGroup = activeGroup.gameObject;
            vp.rockChunks = chunks;
            vp.depletedBaseGroup = depletedGroup.gameObject;
            vp.ApplyRemainingState(5, 5, false);

            PrefabUtility.SaveAsPrefabAsset(temp, SmallStonePrefabPath);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    /// <summary>
    /// Builds a crisp angular, flat-faceted granite quarry monolith (stepped cliff-like sides and chiseled crown)
    /// matching the clean stylized quarry geometry in the promo artwork.
    /// </summary>
    private static Mesh CreateQuarryMonolithMesh(int seed, float rx, float height, float rz, float topTaper)
    {
        const int sides = 7;
        const int rings = 4;
        var ringVerts = new Vector3[rings, sides];

        float Hash01(int a, int b)
        {
            uint x = (uint)(a * 73856093 ^ b * 19349663 ^ seed * 83492791);
            x ^= x >> 13;
            x *= 0x5bd1e995u;
            x ^= x >> 15;
            return (x & 0xFFFFu) / 65535f;
        }

        float baseSink = -0.05f * Mathf.Min(1f, height);
        float slantX = (Hash01(1, 2) - 0.5f) * 0.22f * rx;
        float slantZ = (Hash01(3, 4) - 0.5f) * 0.22f * rz;

        for (int r = 0; r < rings; r++)
        {
            float t = r / (float)(rings - 1);
            float y = Mathf.Lerp(baseSink, height, t);
            float radial = r == 0 ? 1.04f : (r == 1 ? 0.96f : (r == 2 ? Mathf.Lerp(0.96f, topTaper, 0.55f) : topTaper * 0.78f));

            for (int s = 0; s < sides; s++)
            {
                float ang = (s / (float)sides) * Mathf.PI * 2f + Hash01(10, s) * 0.22f;
                float jag = 0.84f + Hash01(r + 1, s + 20) * 0.28f;
                float px = Mathf.Cos(ang) * rx * radial * jag + slantX * t;
                float pz = Mathf.Sin(ang) * rz * radial * jag + slantZ * t;
                float py = y;
                if (r == rings - 1)
                {
                    // Chiseled angled quarry top plane
                    py += Mathf.Cos(ang + Hash01(5, 6) * 6.28f) * height * 0.10f;
                }
                ringVerts[r, s] = new Vector3(px, py, pz);
            }
        }

        Vector3 topCenter = new Vector3(slantX, height * 1.03f, slantZ);
        var flatVerts = new List<Vector3>();
        var flatUvs = new List<Vector2>();
        var flatTris = new List<int>();

        void AddTri(Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = flatVerts.Count;
            flatVerts.Add(a);
            flatVerts.Add(b);
            flatVerts.Add(c);

            Vector3 n = Vector3.Cross(b - a, c - a);
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            flatUvs.Add(TriplanarUv(a, ax, ay, az));
            flatUvs.Add(TriplanarUv(b, ax, ay, az));
            flatUvs.Add(TriplanarUv(c, ax, ay, az));

            flatTris.Add(idx);
            flatTris.Add(idx + 1);
            flatTris.Add(idx + 2);
        }

        for (int r = 0; r < rings - 1; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int sNext = (s + 1) % sides;
                Vector3 bl = ringVerts[r, s];
                Vector3 br = ringVerts[r, sNext];
                Vector3 tl = ringVerts[r + 1, s];
                Vector3 tr = ringVerts[r + 1, sNext];

                AddTri(bl, tl, tr);
                AddTri(bl, tr, br);
            }
        }

        for (int s = 0; s < sides; s++)
        {
            int sNext = (s + 1) % sides;
            AddTri(ringVerts[rings - 1, s], topCenter, ringVerts[rings - 1, sNext]);
        }

        var mesh = new Mesh { name = $"M_QuarryMono_{seed}" };
        mesh.SetVertices(flatVerts);
        mesh.SetUVs(0, flatUvs);
        mesh.SetTriangles(flatTris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector2 TriplanarUv(Vector3 p, float ax, float ay, float az)
    {
        if (ay >= ax && ay >= az) return new Vector2(p.x, p.z) * 0.55f;
        if (ax >= az) return new Vector2(p.z, p.y) * 0.55f;
        return new Vector2(p.x, p.y) * 0.55f;
    }

    private static void ClearShowcaseObjects()
    {
        GameObject existing = GameObject.Find(ShowcaseRootName);
        if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
    }

    private static void PositionScaleRef(Vector3 pos, Quaternion rot)
    {
        GameObject sr = GameObject.Find("ScaleRef_Settler");
        if (sr != null)
        {
            sr.transform.position = pos;
            sr.transform.rotation = rot;
        }
    }

    private static Material EnsureLitMat(string fileName, Material template, Color color, float smoothness, float metallic, Texture2D tex, Vector2 uvScale)
    {
        string path = $"{MaterialsFolder}/{fileName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = fileName;
        }

        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        mat.SetTexture("_BaseMap", tex != null ? tex : Texture2D.whiteTexture);
        mat.SetTextureScale("_BaseMap", uvScale);
        mat.enableInstancing = true;

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static Material EnsureTransparentMat(string fileName, Material template, Color color, float smoothness)
    {
        string path = $"{MaterialsFolder}/{fileName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew)
        {
            mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.name = fileName;
        }
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", smoothness);
        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static Material FindMatByPrefix(string prefix)
    {
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            if (Path.GetFileNameWithoutExtension(path).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return AssetDatabase.LoadAssetAtPath<Material>(path);
            }
        }
        return null;
    }

    private static Mesh PersistMesh(string folder, string name, Func<Mesh> factory)
    {
        string path = $"{folder}/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
        {
            AssetDatabase.DeleteAsset(path);
        }
        Mesh m = factory();
        Mesh copy = UnityEngine.Object.Instantiate(m);
        copy.name = name;
        AssetDatabase.CreateAsset(copy, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    private static GameObject AddPrimitive(
        Transform parent,
        PrimitiveType primitive,
        string name,
        Vector3 localPos,
        Vector3 localScale,
        Vector3 localEuler,
        Material material)
    {
        GameObject go = GameObject.CreatePrimitive(primitive);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        go.transform.localRotation = Quaternion.Euler(localEuler);

        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);

        Renderer r = go.GetComponent<Renderer>();
        if (r != null && material != null) r.sharedMaterial = material;
        return go;
    }

    private static GameObject CreateMeshPart(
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
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static Color Hex(string hex)
    {
        return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
    }

    private static void EnsureFolderTree(string assetFolderPath)
    {
        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }
            current = next;
        }
    }
}
