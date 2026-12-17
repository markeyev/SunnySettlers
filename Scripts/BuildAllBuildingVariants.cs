using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;

public static class BuildAllBuildingVariants
{
    private const string MatFolder = "Assets/Art/Materials";

    private sealed class VarMats
    {
        public Material IvyVine;
        public Material IvyDark;
        public Material IvyBright;
        public Material Moss;
        public Material TimberDark;
        public Material PlankWarm;
        public Material Iron;
        public Material Steel;
        public Material Brass;
        public Material LanternGlow;
        public Material EmberGlow;
        public Material Rope;
        public Material Burlap;
        public Material StoneLight;
        public Material StoneDark;
        public Material FlowerPink;
        public Material FlowerYellow;
        public Material FlowerLavender;
        public Material MushroomRed;
        public Material WaterBlue;
        public Material FishSilver;
        public Material Leather;
        public Material Parchment;
        public Material NetRope;
    }

    private struct CylPt
    {
        public float AngleDeg;
        public float Y;
        public float Radius;

        public CylPt(float angleDeg, float y, float radius)
        {
            AngleDeg = angleDeg;
            Y = y;
            Radius = radius;
        }
    }

    public static string ApplyAll()
    {
        EnsureFolderTree(MatFolder);
        VarMats mats = CreateOrLoadMaterials();

        BuildingType[] allTypes = (BuildingType[])Enum.GetValues(typeof(BuildingType));
        for (int i = 0; i < allTypes.Length; i++)
        {
            BuildingType t = allTypes[i];
            if (!BuildingAssetBaker.HasBakedPrefab(t))
            {
                BuildingAssetBaker.BakeBuildingToPrefab(t, false);
            }
        }

        AssetDatabase.SaveAssets();

        var summary = new List<string>(allTypes.Length);
        for (int i = 0; i < allTypes.Length; i++)
        {
            BuildingType t = allTypes[i];
            int count = ApplyVariantsForBuilding(t, mats);
            summary.Add($"{t}={count}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildingAssetWorkbench.LoadBuildingOnWorkbench(BuildingType.DefenseTower, false);
        FrameScene(new Vector3(0f, 2.25f, 0f), 35f, 22f, 4.6f);

        return "Variants Built -> " + string.Join(", ", summary);
    }

    public static string Preview(string buildingName, int variantIndex, float yawDeg, float dist, float targetY)
    {
        BuildingType type = (BuildingType)Enum.Parse(typeof(BuildingType), buildingName, true);
        BuildingAssetWorkbench.LoadBuildingOnWorkbench(type, false);
        int resolved = BuildingAssetWorkbench.SetPreviewVariant(variantIndex);
        FrameScene(new Vector3(0f, targetY, 0f), yawDeg, 24f, dist);
        return $"{type} V{resolved} | {BuildingAssetWorkbench.GetActiveAssetSummary()}";
    }

    private static void FrameScene(Vector3 target, float yawDeg, float pitchDeg, float distance)
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAtDirect(target, Quaternion.Euler(pitchDeg, yawDeg, 0f), distance);
            sv.Repaint();
        }
    }

    private static int ApplyVariantsForBuilding(BuildingType type, VarMats mats)
    {
        string prefabPath = BuildingAssetBaker.GetPrefabPath(type);
        string meshPrefix = $"Assets/Art/Buildings/{type}/Meshes/M_Var_{type}";
        EnsureFolderTree($"Assets/Art/Buildings/{type}/Meshes");

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null)
        {
            throw new InvalidOperationException("Failed to load prefab at " + prefabPath);
        }

        int variantCount;
        try
        {
            BuildingVisualPrefab vp = root.GetComponent<BuildingVisualPrefab>();
            if (vp == null || vp.stage3Complete == null)
            {
                throw new InvalidOperationException($"Missing BuildingVisualPrefab/stage3Complete on {type}");
            }

            Transform stage3 = vp.stage3Complete.transform;
            int minRebuildIndex = (type == BuildingType.DefenseTower && stage3.Find("Variant_0") != null) ? 1 : 0;

            for (int c = stage3.childCount - 1; c >= 0; c--)
            {
                Transform ch = stage3.GetChild(c);
                if (ch == null || !ch.name.StartsWith("Variant_", StringComparison.OrdinalIgnoreCase)) continue;
                string suffix = ch.name.Substring("Variant_".Length);
                if (int.TryParse(suffix, out int idx) && idx >= minRebuildIndex)
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }
                else if (!int.TryParse(suffix, out _))
                {
                    UnityEngine.Object.DestroyImmediate(ch.gameObject);
                }
            }

            switch (type)
            {
                case BuildingType.DefenseTower:
                    variantCount = 4;
                    BuildDefenseTowerVariants(stage3, meshPrefix, mats, minRebuildIndex == 0);
                    break;
                case BuildingType.TownHall:
                    variantCount = 3;
                    BuildTownHallVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.Woodcutter:
                    variantCount = 4;
                    BuildWoodcutterVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.StoneQuarry:
                    variantCount = 4;
                    BuildStoneQuarryVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.HunterLodge:
                    variantCount = 4;
                    BuildHunterLodgeVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.Farm:
                    variantCount = 4;
                    BuildFarmVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.FishermanHut:
                    variantCount = 4;
                    BuildFishermanHutVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.Barracks:
                    variantCount = 4;
                    BuildBarracksVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.MilitiaGarrison:
                    variantCount = 4;
                    BuildMilitiaGarrisonVariants(stage3, meshPrefix, mats);
                    break;
                case BuildingType.PathfinderLodge:
                    variantCount = 4;
                    BuildPathfinderLodgeVariants(stage3, meshPrefix, mats);
                    break;
                default:
                    variantCount = 0;
                    break;
            }

            BuildingAssetBaker.PrepareInstanceForPrefabSave(root);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return variantCount;
    }

    // =========================================================================
    // PER-BUILDING VARIANT DEFINITIONS
    // =========================================================================

    private static void BuildDefenseTowerVariants(Transform stage3, string mp, VarMats m, bool buildV0Fallback)
    {
        if (buildV0Fallback)
        {
            Transform v0 = CreateVariantRoot(stage3, 0);
            AddCylinderIvy(v0, mp + "_V0_Ivy", Vector2.zero, 1.18f, 0.96f, 3.05f, 10,
                new[] { new CylPt(232f, 0f, 0.03f), new CylPt(214f, 1.4f, 0.02f), new CylPt(216f, 2.9f, 0.012f) },
                1001, m.IvyVine, m.IvyDark, m.IvyBright);
        }

        // V1: Door iron lantern bracket, spare spear & buckler rack, mossy buttress cushions
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddLanternBracket(v1, new Vector3(0.50f, 1.08f, -0.96f), 0f, m.Iron, m.LanternGlow);
        AddSpearRack(v1, new Vector3(0.76f, 0.02f, -0.84f), -36f, m.TimberDark, m.PlankWarm, m.Steel, m.Leather);
        AddMossCluster(v1, new Vector3(-0.78f, 0.05f, -0.78f), 1.05f, 1101, m.Moss, m.IvyDark);
        AddMossCluster(v1, new Vector3(0.84f, 0.05f, 0.72f), 0.95f, 1102, m.Moss, m.IvyDark);

        // V2: Right-side climbing ivy wrap, supply barrel + crate + coiled rope, mossy base tufts
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddCylinderIvy(v2, mp + "_V2_Ivy", Vector2.zero, 1.18f, 0.96f, 3.05f, 10,
            new[]
            {
                new CylPt(330f, 0.02f, 0.026f),
                new CylPt(342f, 0.80f, 0.022f),
                new CylPt(18f, 1.75f, 0.018f),
                new CylPt(34f, 2.68f, 0.012f)
            }, 1201, m.IvyVine, m.IvyDark, m.IvyBright);
        AddBarrel(v2, new Vector3(-0.74f, 0.02f, -0.88f), m.PlankWarm, m.Iron);
        AddCrate(v2, new Vector3(-1.02f, 0.02f, -0.44f), 0.36f, m.PlankWarm, m.TimberDark);
        AddCoiledRope(v2, new Vector3(-0.74f, 0.64f, -0.88f), m.Rope);
        AddMossCluster(v2, new Vector3(0.76f, 0.05f, -0.78f), 1.0f, 1202, m.Moss, m.IvyDark);

        // V3: Hanging hoarding pulley + rope/bucket, iron brazier by entrance, rear-buttress ivy sprig
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddPulleyBucket(v3, new Vector3(-1.14f, 2.92f, -0.48f), -58f, 1.32f, m.TimberDark, m.PlankWarm, m.Rope, m.Iron);
        AddBrazier(v3, new Vector3(-0.62f, 0.02f, -1.20f), m.Iron, m.EmberGlow);
        AddCylinderIvy(v3, mp + "_V3_Ivy", Vector2.zero, 1.18f, 0.96f, 3.05f, 10,
            new[]
            {
                new CylPt(142f, 0.02f, 0.024f),
                new CylPt(156f, 0.85f, 0.018f),
                new CylPt(148f, 1.65f, 0.011f)
            }, 1301, m.IvyVine, m.IvyDark, m.IvyBright);
    }

    private static void BuildTownHallVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Flowerboxes under front windows + hanging guild signboard
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddFlowerBox(v0, new Vector3(-1.52f, 0.78f, -1.35f), 0f, 0.62f, m.TimberDark, m.Moss, m.FlowerPink, m.FlowerYellow);
        AddFlowerBox(v0, new Vector3(0.84f, 0.78f, -1.35f), 0f, 0.62f, m.TimberDark, m.Moss, m.FlowerYellow, m.FlowerPink);
        AddFlowerBox(v0, new Vector3(-0.34f, 2.12f, -1.52f), 0f, 0.64f, m.TimberDark, m.Moss, m.FlowerPink, m.FlowerLavender);
        AddGuildSign(v0, new Vector3(0.58f, 1.56f, -1.42f), m.TimberDark, m.PlankWarm, m.Brass);

        // V1: Climbing ivy spiraling up CornerStairTurret + wooden bench & grain sack
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddCylinderIvy(v1, mp + "_V1_TurretIvy", new Vector2(1.88f, -0.78f), 0.84f, 0.72f, 3.88f, 10,
            new[]
            {
                new CylPt(225f, 0.04f, 0.026f),
                new CylPt(295f, 0.95f, 0.021f),
                new CylPt(335f, 1.95f, 0.017f),
                new CylPt(35f, 2.90f, 0.013f),
                new CylPt(75f, 3.65f, 0.010f)
            }, 2101, m.IvyVine, m.IvyDark, m.IvyBright);
        AddWoodenBench(v1, new Vector3(0.76f, 0.02f, -1.62f), 0f, 0.82f, m.PlankWarm, m.TimberDark);
        AddSack(v1, new Vector3(-1.38f, 0.02f, -1.52f), 25f, m.Burlap, m.Rope);

        // V2: Market barrels & grain sacks by steps + lavender/yellow flowerboxes + mossy turret plinth
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddBarrel(v2, new Vector3(-1.38f, 0.02f, -1.56f), m.PlankWarm, m.Iron);
        AddSack(v2, new Vector3(-1.02f, 0.02f, -1.68f), -18f, m.Burlap, m.Rope);
        AddSack(v2, new Vector3(0.68f, 0.02f, -1.58f), 32f, m.Burlap, m.Rope);
        AddFlowerBox(v2, new Vector3(-1.52f, 0.78f, -1.35f), 0f, 0.62f, m.TimberDark, m.Moss, m.FlowerLavender, m.FlowerYellow);
        AddFlowerBox(v2, new Vector3(0.84f, 0.78f, -1.35f), 0f, 0.62f, m.TimberDark, m.Moss, m.FlowerYellow, m.FlowerLavender);
        AddMossCluster(v2, new Vector3(2.42f, 0.05f, -1.28f), 1.0f, 2201, m.Moss, m.IvyDark);
    }

    private static void BuildWoodcutterVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Mossy roof patches, wild ferns & red toadstools, woodchip scatter
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddMossCluster(v0, new Vector3(-0.68f, 1.56f, -0.34f), 0.85f, 3001, m.Moss, m.IvyDark);
        AddMossCluster(v0, new Vector3(0.18f, 1.88f, 0.28f), 0.75f, 3002, m.Moss, m.IvyDark);
        AddFernAndMushrooms(v0, new Vector3(1.02f, 0.02f, -1.10f), 3003, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);
        AddFernAndMushrooms(v0, new Vector3(-1.34f, 0.02f, 0.28f), 3004, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);
        AddWoodchips(v0, new Vector3(0.62f, 0.02f, -1.08f), 3005, m.PlankWarm, m.TimberDark);

        // V1: Kindling bundle & leaning bucksaw, coiled rope on shed post, extra split logs
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddSawAndKindling(v1, new Vector3(-1.28f, 0.02f, -0.02f), m.TimberDark, m.PlankWarm, m.Steel, m.Rope);
        AddCoiledRope(v1, new Vector3(1.16f, 0.02f, -0.78f), m.Rope);
        AddPrim(v1, PrimitiveType.Cylinder, "ExtraSplitLogA", new Vector3(1.38f, 0.09f, -0.52f), new Vector3(0.14f, 0.26f, 0.14f), new Vector3(90f, 22f, 0f), m.TimberDark);
        AddPrim(v1, PrimitiveType.Cylinder, "ExtraSplitLogB", new Vector3(1.48f, 0.09f, -0.36f), new Vector3(0.13f, 0.24f, 0.13f), new Vector3(90f, -14f, 0f), m.PlankWarm);

        // V2: Back-left log wall climbing ivy, hanging shed lantern, log stool & woodchips
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddWallIvy(v2, mp + "_V2_Ivy", new Vector3(-1.20f, 0.04f, 0.68f), new Vector3(-1.20f, 1.24f, -0.22f), Vector3.left, 0.14f, 3201, m.IvyVine, m.IvyDark, m.IvyBright);
        AddLanternBracket(v2, new Vector3(1.12f, 1.02f, -0.62f), 0f, m.Iron, m.LanternGlow);
        AddPrim(v2, PrimitiveType.Cylinder, "ExtraStumpSeat", new Vector3(-0.34f, 0.16f, -1.16f), new Vector3(0.28f, 0.16f, 0.28f), Vector3.zero, m.TimberDark);
        AddWoodchips(v2, new Vector3(0.62f, 0.02f, -1.08f), 3202, m.PlankWarm, m.TimberDark);

        // V3: Firewood hand-barrow + sawhorse ferns/mushrooms + lean-to moss
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddWheelbarrow(v3, new Vector3(1.36f, 0.02f, -0.96f), -35f, false, m.PlankWarm, m.TimberDark, m.Iron, m.StoneLight);
        AddFernAndMushrooms(v3, new Vector3(-1.44f, 0.02f, -0.78f), 3301, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);
        AddMossCluster(v3, new Vector3(0.92f, 0.96f, 0.24f), 0.72f, 3302, m.Moss, m.IvyDark);
    }

    private static void BuildStoneQuarryVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Wooden mason wheelbarrow with granite chunks + pebble/moss scatter
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddWheelbarrow(v0, new Vector3(-0.18f, 0.02f, -1.14f), 28f, true, m.PlankWarm, m.TimberDark, m.Iron, m.StoneLight);
        AddMossCluster(v0, new Vector3(0.58f, 0.04f, -1.04f), 0.85f, 4001, m.Moss, m.IvyDark);
        AddRubbleChips(v0, new Vector3(0.36f, 0.03f, -0.82f), 4002, m.StoneLight, m.StoneDark);

        // V1: Quarry lantern post, leaning iron crowbar & sledgehammer, moss tufts between blocks
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddLanternPost(v1, new Vector3(0.16f, 0.02f, -1.18f), m.Iron, m.LanternGlow);
        AddMasonTools(v1, new Vector3(-0.08f, 0.02f, -0.46f), m.Iron, m.Steel, m.PlankWarm);
        AddMossCluster(v1, new Vector3(1.12f, 0.04f, -0.28f), 0.90f, 4101, m.Moss, m.IvyDark);

        // V2: Extra dressed granite block pallet, coiled crane rope, mossy pavilion roof patch
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddPrim(v2, PrimitiveType.Cube, "SkidPallet", new Vector3(-1.44f, 0.06f, -0.66f), new Vector3(0.56f, 0.08f, 0.52f), new Vector3(0f, 15f, 0f), m.TimberDark);
        AddPrim(v2, PrimitiveType.Cube, "DressedBlockA", new Vector3(-1.46f, 0.24f, -0.68f), new Vector3(0.34f, 0.26f, 0.34f), new Vector3(0f, 15f, 0f), m.StoneLight);
        AddPrim(v2, PrimitiveType.Cube, "DressedBlockB", new Vector3(-1.42f, 0.48f, -0.64f), new Vector3(0.28f, 0.22f, 0.28f), new Vector3(0f, 38f, 0f), m.StoneDark);
        AddCoiledRope(v2, new Vector3(0.28f, 0.02f, 0.84f), m.Rope);
        AddMossCluster(v2, new Vector3(-0.98f, 1.56f, 0.14f), 0.82f, 4201, m.Moss, m.IvyDark);

        // V3: Tool crate & wooden bucket, climbing moss/ivy up pavilion back-left boards
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddCrate(v3, new Vector3(-1.38f, 0.02f, -0.78f), 0.42f, m.PlankWarm, m.TimberDark);
        AddBucket(v3, new Vector3(-0.94f, 0.02f, -0.98f), m.PlankWarm, m.Iron, true, m.WaterBlue);
        AddWallIvy(v3, mp + "_V3_Ivy", new Vector3(-1.44f, 0.08f, 0.72f), new Vector3(-1.44f, 1.16f, -0.22f), Vector3.left, 0.12f, 4301, m.IvyVine, m.IvyDark, m.IvyBright);
        AddMossCluster(v3, new Vector3(0.18f, 0.04f, -0.96f), 0.90f, 4302, m.Moss, m.IvyDark);
    }

    private static void BuildHunterLodgeVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Ivy climbing fieldstone chimney, porch lantern, ferns & mushrooms by hearth
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddWallIvy(v0, mp + "_V0_ChimneyIvy", new Vector3(0.84f, 0.04f, 0.64f), new Vector3(0.76f, 2.28f, 0.64f), Vector3.forward, 0.08f, 5001, m.IvyVine, m.IvyDark, m.IvyBright);
        AddLanternBracket(v0, new Vector3(0.54f, 0.96f, -0.72f), 0f, m.Iron, m.LanternGlow);
        AddFernAndMushrooms(v0, new Vector3(-1.42f, 0.02f, -0.78f), 5002, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);

        // V1: Stacked split firewood against right wall + hanging herb bundles under front eave
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddFirewoodStack(v1, new Vector3(1.06f, 0.02f, 0.22f), 90f, m.TimberDark, m.PlankWarm);
        AddHangingHerbBundle(v1, new Vector3(-0.62f, 1.16f, -0.76f), m.IvyDark, m.Rope);
        AddHangingHerbBundle(v1, new Vector3(-0.34f, 1.16f, -0.76f), m.IvyBright, m.Rope);

        // V2: Arrow barrel/quiver stand by archery target + pelts & rope on low bench
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddBarrel(v2, new Vector3(0.92f, 0.02f, -1.04f), m.PlankWarm, m.Iron);
        for (int a = 0; a < 3; a++)
        {
            AddPrim(v2, PrimitiveType.Cylinder, $"QuiverArrow_{a}", new Vector3(0.88f + a * 0.04f, 0.70f, -1.02f), new Vector3(0.02f, 0.22f, 0.02f), new Vector3(8f * (a - 1), 0f, 10f * (a - 1)), m.PlankWarm);
        }
        AddWoodenBench(v2, new Vector3(-1.32f, 0.02f, -0.34f), 90f, 0.70f, m.PlankWarm, m.TimberDark);
        AddPrim(v2, PrimitiveType.Cylinder, "RolledPelt", new Vector3(-1.32f, 0.34f, -0.34f), new Vector3(0.14f, 0.22f, 0.14f), new Vector3(90f, 0f, 0f), m.Leather);

        // V3: Moss patches on roof, two camp log stools by firepit, wildflowers along steps
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddMossCluster(v3, new Vector3(-0.48f, 1.62f, -0.36f), 0.85f, 5301, m.Moss, m.IvyDark);
        AddPrim(v3, PrimitiveType.Cylinder, "CampStoolA", new Vector3(-0.72f, 0.14f, -1.24f), new Vector3(0.24f, 0.14f, 0.24f), Vector3.zero, m.TimberDark);
        AddPrim(v3, PrimitiveType.Cylinder, "CampStoolB", new Vector3(-1.44f, 0.14f, -0.74f), new Vector3(0.24f, 0.14f, 0.24f), Vector3.zero, m.PlankWarm);
        AddWildflowerPatch(v3, new Vector3(0.56f, 0.02f, -1.32f), 5302, m.Moss, m.FlowerPink, m.FlowerYellow);
    }

    private static void BuildFarmVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Wooden scarecrow + meadow wildflowers
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddScarecrow(v0, new Vector3(1.48f, 0.02f, -0.96f), -22f, m.TimberDark, m.Rope, m.Burlap, m.Parchment);
        AddWildflowerPatch(v0, new Vector3(-1.36f, 0.02f, -0.86f), 6001, m.Moss, m.FlowerYellow, m.FlowerPink);
        AddWildflowerPatch(v0, new Vector3(0.18f, 0.02f, 1.38f), 6002, m.Moss, m.FlowerPink, m.FlowerLavender);

        // V1: Wooden watering trough + spoked wagon wheel leaning on left barn wall
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddWaterTrough(v1, new Vector3(1.22f, 0.02f, -1.48f), 12f, m.TimberDark, m.PlankWarm, m.WaterBlue);
        AddBucket(v1, new Vector3(0.70f, 0.02f, -1.48f), m.PlankWarm, m.Iron, true, m.WaterBlue);
        Mesh wheelMesh = SaveMeshAsset(mp + "_V1_Wheel.asset", "M_Var_FarmWheel", BuildWheelMesh(0.38f, 0.055f, 8));
        AddMeshChild(v1, "LeaningWheel", wheelMesh, new Vector3(-1.50f, 0.37f, 0.06f), Quaternion.Euler(0f, 90f, 14f), m.PlankWarm);

        // V2: Hanging golden wheat braids under eave, grain sacks by barrel, ivy on chimney
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddHangingHerbBundle(v2, new Vector3(-0.88f, 1.24f, -0.90f), m.Rope, m.TimberDark);
        AddHangingHerbBundle(v2, new Vector3(-0.56f, 1.24f, -0.90f), m.Rope, m.TimberDark);
        AddSack(v2, new Vector3(0.68f, 0.02f, -1.24f), 20f, m.Burlap, m.Rope);
        AddSack(v2, new Vector3(1.28f, 0.02f, -1.16f), -35f, m.Burlap, m.Rope);
        AddWallIvy(v2, mp + "_V2_ChimneyIvy", new Vector3(-1.32f, 0.06f, 0.66f), new Vector3(-1.26f, 2.28f, 0.66f), Vector3.left, 0.09f, 6201, m.IvyVine, m.IvyDark, m.IvyBright);

        // V3: Stacked hay bales with upright pitchfork + flowerbox under front window
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddHayBalesWithPitchfork(v3, new Vector3(1.48f, 0.02f, -0.98f), m.Rope, m.TimberDark, m.Iron);
        AddFlowerBox(v3, new Vector3(-0.94f, 0.56f, -0.92f), 0f, 0.58f, m.TimberDark, m.Moss, m.FlowerYellow, m.FlowerPink);
    }

    private static void BuildFishermanHutVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Draped fishing net hanging off left roof eave/pier + shoreline reeds & cattails
        Transform v0 = CreateVariantRoot(stage3, 0);
        Mesh netMesh = SaveMeshAsset(mp + "_V0_Net.asset", "M_Var_FishNet", BuildDrapedNetMesh(0.76f, 0.88f, 0.12f));
        AddMeshChild(v0, "DrapedFishingNet", netMesh, new Vector3(-1.18f, 0.28f, 0.12f), Quaternion.Euler(0f, -90f, 0f), m.NetRope);
        AddReedsCluster(v0, new Vector3(-1.30f, 0.02f, -0.74f), 7001, m.IvyDark, m.TimberDark);
        AddReedsCluster(v0, new Vector3(0.56f, 0.02f, -0.84f), 7002, m.IvyDark, m.TimberDark);

        // V1: Coiled mooring rope & cork buoys on pier edge + fish crate with silver trout
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddCoiledRope(v1, new Vector3(0.36f, 0.29f, -0.86f), m.Rope);
        AddPrim(v1, PrimitiveType.Sphere, "FloatBuoyA", new Vector3(0.58f, 0.36f, -0.88f), Vector3.one * 0.14f, Vector3.zero, m.MushroomRed);
        AddPrim(v1, PrimitiveType.Sphere, "FloatBuoyB", new Vector3(0.66f, 0.35f, -0.74f), Vector3.one * 0.12f, Vector3.zero, m.FlowerYellow);
        AddCrate(v1, new Vector3(0.72f, 0.02f, -1.20f), 0.38f, m.PlankWarm, m.TimberDark);
        for (int f = 0; f < 3; f++)
        {
            AddPrim(v1, PrimitiveType.Capsule, $"CrateTrout_{f}", new Vector3(0.66f + f * 0.06f, 0.42f, -1.20f), new Vector3(0.06f, 0.12f, 0.06f), new Vector3(72f, f * 35f, 20f), m.FishSilver);
        }

        // V2: Extra wicker traps, leaning spare oars against left wall, mossy cobbles/chimney
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddPrim(v2, PrimitiveType.Cylinder, "ExtraTrapA", new Vector3(1.48f, 0.16f, -0.18f), new Vector3(0.28f, 0.20f, 0.28f), new Vector3(88f, 35f, 0f), m.Rope);
        AddPrim(v2, PrimitiveType.Cylinder, "ExtraTrapB", new Vector3(1.52f, 0.38f, -0.16f), new Vector3(0.26f, 0.18f, 0.26f), new Vector3(84f, -20f, 0f), m.Rope);
        AddPrim(v2, PrimitiveType.Cylinder, "SpareOarShaft", new Vector3(-1.24f, 0.72f, 0.26f), new Vector3(0.04f, 0.62f, 0.04f), new Vector3(0f, 0f, -14f), m.PlankWarm);
        AddPrim(v2, PrimitiveType.Cube, "SpareOarBlade", new Vector3(-1.38f, 0.22f, 0.26f), new Vector3(0.04f, 0.32f, 0.14f), new Vector3(0f, 0f, -14f), m.TimberDark);
        AddMossCluster(v2, new Vector3(-0.92f, 0.05f, 0.56f), 0.90f, 7201, m.Moss, m.IvyDark);

        // V3: Hanging nautical lantern under front gable, sea-moss patches on roof, rear reeds
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddLanternBracket(v3, new Vector3(-0.02f, 1.32f, -0.76f), 0f, m.Iron, m.LanternGlow);
        AddMossCluster(v3, new Vector3(-0.62f, 1.66f, -0.24f), 0.80f, 7301, m.Moss, m.IvyDark);
        AddReedsCluster(v3, new Vector3(0.68f, 0.02f, 1.06f), 7302, m.IvyDark, m.TimberDark);
    }

    private static void BuildBarracksVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Sharpening grindstone, quench bucket, door torch sconce
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddGrindstone(v0, new Vector3(1.56f, 0.02f, -0.18f), 15f, m.TimberDark, m.StoneLight, m.Iron);
        AddBucket(v0, new Vector3(1.06f, 0.02f, 0.72f), m.PlankWarm, m.Iron, true, m.WaterBlue);
        AddLanternBracket(v0, new Vector3(0.28f, 1.04f, -0.92f), 0f, m.Iron, m.EmberGlow);

        // V1: Stacked supply crates & oak barrel + climbing ivy on rear-left stone corner
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddCrate(v1, new Vector3(-1.76f, 0.02f, -0.18f), 0.42f, m.PlankWarm, m.TimberDark);
        AddCrate(v1, new Vector3(-1.76f, 0.44f, -0.18f), 0.30f, m.PlankWarm, m.TimberDark);
        AddBarrel(v1, new Vector3(-1.76f, 0.02f, 0.32f), m.PlankWarm, m.Iron);
        AddWallIvy(v1, mp + "_V1_Ivy", new Vector3(-1.58f, 0.04f, 0.96f), new Vector3(-1.52f, 1.48f, -0.16f), Vector3.left, 0.14f, 8101, m.IvyVine, m.IvyDark, m.IvyBright);

        // V2: Twin archway torches + upright spear/lance stand
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddLanternBracket(v2, new Vector3(-0.98f, 1.08f, -0.90f), 0f, m.Iron, m.EmberGlow);
        AddLanternBracket(v2, new Vector3(0.30f, 1.08f, -0.90f), 0f, m.Iron, m.EmberGlow);
        AddSpearRack(v2, new Vector3(0.76f, 0.02f, -1.24f), -18f, m.TimberDark, m.PlankWarm, m.Steel, m.Leather);

        // V3: Standing iron coal brazier, mossy stone corner tufts, stacked timber planks
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddBrazier(v3, new Vector3(0.78f, 0.02f, -1.16f), m.Iron, m.EmberGlow);
        AddMossCluster(v3, new Vector3(-1.58f, 0.05f, -0.84f), 0.95f, 8301, m.Moss, m.IvyDark);
        AddPrim(v3, PrimitiveType.Cube, "SparePlankA", new Vector3(-1.74f, 0.06f, 0.24f), new Vector3(0.26f, 0.08f, 0.78f), new Vector3(0f, 8f, 0f), m.PlankWarm);
        AddPrim(v3, PrimitiveType.Cube, "SparePlankB", new Vector3(-1.74f, 0.14f, 0.24f), new Vector3(0.24f, 0.08f, 0.76f), new Vector3(0f, -6f, 0f), m.TimberDark);
    }

    private static void BuildMilitiaGarrisonVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Climbing ivy on front-left corner + iron rally brazier
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddWallIvy(v0, mp + "_V0_Ivy", new Vector3(-0.82f, 0.08f, -0.70f), new Vector3(-0.80f, 1.32f, 0.32f), Vector3.left, 0.12f, 9001, m.IvyVine, m.IvyDark, m.IvyBright);
        AddBrazier(v0, new Vector3(0.86f, 0.02f, -1.04f), m.Iron, m.EmberGlow);

        // V1: Corner barricade barrel & sandbag sacks + hanging lantern on front-left post
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddBarrel(v1, new Vector3(1.04f, 0.02f, -0.86f), m.PlankWarm, m.Iron);
        AddSack(v1, new Vector3(1.06f, 0.02f, -0.44f), 14f, m.Burlap, m.Rope);
        AddSack(v1, new Vector3(0.68f, 0.02f, -1.06f), -25f, m.Burlap, m.Rope);
        AddLanternBracket(v1, new Vector3(-0.76f, 1.18f, -0.84f), 0f, m.Iron, m.LanternGlow);

        // V2: Leaning militia halberd/spear rack + mossy tufts around fieldstone base curb
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddSpearRack(v2, new Vector3(1.08f, 0.02f, 0.56f), 78f, m.TimberDark, m.PlankWarm, m.Steel, m.Leather);
        AddMossCluster(v2, new Vector3(-0.98f, 0.05f, -0.64f), 0.90f, 9201, m.Moss, m.IvyDark);
        AddMossCluster(v2, new Vector3(0.96f, 0.05f, -0.58f), 0.85f, 9202, m.Moss, m.IvyDark);

        // V3: Twin doorway torch sconces + crate & coiled rope
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddLanternBracket(v3, new Vector3(-0.46f, 1.14f, -0.82f), 0f, m.Iron, m.EmberGlow);
        AddLanternBracket(v3, new Vector3(0.46f, 1.14f, -0.82f), 0f, m.Iron, m.EmberGlow);
        AddCrate(v3, new Vector3(-1.06f, 0.02f, -0.84f), 0.36f, m.PlankWarm, m.TimberDark);
        AddCoiledRope(v3, new Vector3(-1.06f, 0.38f, -0.84f), m.Rope);
    }

    private static void BuildPathfinderLodgeVariants(Transform stage3, string mp, VarMats m)
    {
        // V0: Climbing ivy on lookout tower stilt + split-log bench & rolled bedroll
        Transform v0 = CreateVariantRoot(stage3, 0);
        AddWallIvy(v0, mp + "_V0_TowerIvy", new Vector3(1.42f, 0.04f, 0.68f), new Vector3(1.42f, 1.66f, 0.64f), Vector3.right, 0.07f, 10001, m.IvyVine, m.IvyDark, m.IvyBright);
        AddWoodenBench(v0, new Vector3(-1.38f, 0.02f, -0.26f), 90f, 0.78f, m.PlankWarm, m.TimberDark);
        AddPrim(v0, PrimitiveType.Cylinder, "ScoutBedroll", new Vector3(-1.38f, 0.34f, -0.26f), new Vector3(0.14f, 0.24f, 0.14f), new Vector3(90f, 0f, 0f), m.Leather);

        // V1: Hanging lantern under lookout deck + coiled rope & scroll crate beside map table
        Transform v1 = CreateVariantRoot(stage3, 1);
        AddLanternBracket(v1, new Vector3(0.54f, 1.54f, -0.28f), 0f, m.Iron, m.LanternGlow);
        AddCrate(v1, new Vector3(1.36f, 0.02f, -0.96f), 0.34f, m.PlankWarm, m.TimberDark);
        AddPrim(v1, PrimitiveType.Cylinder, "ScrollA", new Vector3(1.32f, 0.44f, -0.96f), new Vector3(0.05f, 0.18f, 0.05f), new Vector3(12f, 0f, 16f), m.Parchment);
        AddPrim(v1, PrimitiveType.Cylinder, "ScrollB", new Vector3(1.42f, 0.44f, -0.94f), new Vector3(0.05f, 0.18f, 0.05f), new Vector3(-10f, 0f, -12f), m.Parchment);
        AddCoiledRope(v1, new Vector3(1.36f, 0.02f, -0.54f), m.Rope);

        // V2: Forged iron weathervane finial on lookout tower + ferns & mushrooms around signpost/stilts
        Transform v2 = CreateVariantRoot(stage3, 2);
        AddWeathervane(v2, new Vector3(0.96f, 3.44f, 0.24f), m.Iron, m.Brass);
        AddFernAndMushrooms(v2, new Vector3(-1.42f, 0.02f, -0.78f), 10201, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);
        AddFernAndMushrooms(v2, new Vector3(1.44f, 0.02f, -0.22f), 10202, m.IvyDark, m.IvyBright, m.MushroomRed, m.Parchment);

        // V3: Leaning scout staff & pack, supply barrel under lookout deck, mossy cabin roof patches
        Transform v3 = CreateVariantRoot(stage3, 3);
        AddPrim(v3, PrimitiveType.Cylinder, "LeaningStaff", new Vector3(-1.26f, 0.56f, -0.36f), new Vector3(0.032f, 0.56f, 0.032f), new Vector3(0f, 0f, -16f), m.TimberDark);
        AddPrim(v3, PrimitiveType.Cube, "ScoutBackpack", new Vector3(-1.32f, 0.16f, -0.30f), new Vector3(0.24f, 0.28f, 0.18f), new Vector3(10f, 25f, 0f), m.Leather);
        AddBarrel(v3, new Vector3(0.96f, 0.02f, 0.36f), m.PlankWarm, m.Iron);
        AddMossCluster(v3, new Vector3(-0.74f, 1.56f, -0.22f), 0.78f, 10301, m.Moss, m.IvyDark);
    }

    // =========================================================================
    // REUSABLE MODULAR PROP HELPERS (ZERO COLLIDERS)
    // =========================================================================

    private static Transform CreateVariantRoot(Transform stage3, int index)
    {
        GameObject go = new GameObject($"Variant_{index}");
        go.transform.SetParent(stage3, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject AddPrim(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.On;
        mr.receiveShadows = true;
        return go;
    }

    private static GameObject AddMeshChild(Transform parent, string name, Mesh mesh, Vector3 pos, Quaternion rot, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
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

    private static void AddLanternBracket(Transform parent, Vector3 pos, float yawDeg, Material ironMat, Material glowMat)
    {
        var holder = new GameObject("WallLantern");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "BracketArm", new Vector3(0f, 0.08f, -0.09f), new Vector3(0.04f, 0.04f, 0.22f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "BracketBrace", new Vector3(0f, 0.01f, -0.06f), new Vector3(0.035f, 0.14f, 0.035f), new Vector3(45f, 0f, 0f), ironMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "LanternGlow", new Vector3(0f, -0.03f, -0.18f), new Vector3(0.11f, 0.09f, 0.11f), Vector3.zero, glowMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "LanternCap", new Vector3(0f, 0.07f, -0.18f), new Vector3(0.14f, 0.035f, 0.14f), Vector3.zero, ironMat);
    }

    private static void AddLanternPost(Transform parent, Vector3 pos, Material ironMat, Material glowMat)
    {
        var holder = new GameObject("LanternPost");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;

        AddPrim(holder.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 0.44f, 0f), new Vector3(0.07f, 0.44f, 0.07f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "CrossArm", new Vector3(0.10f, 0.86f, 0f), new Vector3(0.24f, 0.045f, 0.045f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "GlowCore", new Vector3(0.18f, 0.74f, 0f), new Vector3(0.12f, 0.09f, 0.12f), Vector3.zero, glowMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Cap", new Vector3(0.18f, 0.83f, 0f), new Vector3(0.15f, 0.035f, 0.15f), Vector3.zero, ironMat);
    }

    private static void AddBrazier(Transform parent, Vector3 pos, Material ironMat, Material emberMat)
    {
        var holder = new GameObject("IronBrazier");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;

        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            AddPrim(holder.transform, PrimitiveType.Cylinder, $"Leg_{i}", new Vector3(Mathf.Cos(a) * 0.12f, 0.22f, Mathf.Sin(a) * 0.12f),
                new Vector3(0.04f, 0.22f, 0.04f), new Vector3(Mathf.Sin(a) * -12f, 0f, Mathf.Cos(a) * 12f), ironMat);
        }
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Bowl", new Vector3(0f, 0.42f, 0f), new Vector3(0.32f, 0.08f, 0.32f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Sphere, "Embers", new Vector3(0f, 0.48f, 0f), new Vector3(0.24f, 0.12f, 0.24f), Vector3.zero, emberMat);
    }

    private static void AddBarrel(Transform parent, Vector3 pos, Material plankMat, Material ironMat)
    {
        var holder = new GameObject("Barrel");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Body", new Vector3(0f, 0.24f, 0f), new Vector3(0.34f, 0.24f, 0.34f), Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "HoopB", new Vector3(0f, 0.10f, 0f), new Vector3(0.36f, 0.025f, 0.36f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "HoopT", new Vector3(0f, 0.38f, 0f), new Vector3(0.36f, 0.025f, 0.36f), Vector3.zero, ironMat);
    }

    private static void AddCrate(Transform parent, Vector3 pos, float size, Material plankMat, Material darkMat)
    {
        var holder = new GameObject("Crate");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cube, "Box", new Vector3(0f, size * 0.5f, 0f), Vector3.one * size, Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Trim", new Vector3(0f, size * 0.5f, 0f), new Vector3(size + 0.025f, size * 0.18f, size + 0.025f), Vector3.zero, darkMat);
    }

    private static void AddSack(Transform parent, Vector3 pos, float rotY, Material burlapMat, Material ropeMat)
    {
        var holder = new GameObject("GrainSack");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        AddPrim(holder.transform, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.15f, 0f), new Vector3(0.30f, 0.32f, 0.26f), Vector3.zero, burlapMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Tie", new Vector3(0f, 0.28f, 0f), new Vector3(0.12f, 0.025f, 0.12f), Vector3.zero, ropeMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "TopFold", new Vector3(0f, 0.33f, 0f), new Vector3(0.15f, 0.04f, 0.15f), new Vector3(8f, 0f, 0f), burlapMat);
    }

    private static void AddCoiledRope(Transform parent, Vector3 pos, Material ropeMat)
    {
        var holder = new GameObject("CoiledRope");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 3; i++)
        {
            float d = 0.22f - i * 0.03f;
            AddPrim(holder.transform, PrimitiveType.Cylinder, $"Ring_{i}", new Vector3(0f, 0.025f + i * 0.04f, 0f), new Vector3(d, 0.022f, d), Vector3.zero, ropeMat);
        }
    }

    private static void AddBucket(Transform parent, Vector3 pos, Material plankMat, Material ironMat, bool hasWater, Material waterMat)
    {
        var holder = new GameObject("Bucket");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Body", new Vector3(0f, 0.12f, 0f), new Vector3(0.22f, 0.12f, 0.22f), Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Rim", new Vector3(0f, 0.21f, 0f), new Vector3(0.235f, 0.015f, 0.235f), Vector3.zero, ironMat);
        if (hasWater)
        {
            AddPrim(holder.transform, PrimitiveType.Cylinder, "Water", new Vector3(0f, 0.20f, 0f), new Vector3(0.19f, 0.015f, 0.19f), Vector3.zero, waterMat);
        }
    }

    private static void AddMossCluster(Transform parent, Vector3 pos, float scale, int seed, Material mossMat, Material darkMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("MossCluster");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 4; i++)
        {
            float dx = (float)(rng.NextDouble() * 0.24 - 0.12) * scale;
            float dz = (float)(rng.NextDouble() * 0.24 - 0.12) * scale;
            float sx = (0.14f + (float)rng.NextDouble() * 0.10f) * scale;
            float sy = (0.06f + (float)rng.NextDouble() * 0.05f) * scale;
            AddPrim(holder.transform, PrimitiveType.Sphere, $"Moss_{i}", new Vector3(dx, sy * 0.35f, dz), new Vector3(sx, sy, sx * 0.9f), Vector3.zero, i % 2 == 0 ? mossMat : darkMat);
        }
    }

    private static void AddFernAndMushrooms(Transform parent, Vector3 pos, int seed, Material darkLeaf, Material brightLeaf, Material capMat, Material stemMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("FernPatch");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;

        for (int f = 0; f < 5; f++)
        {
            float yaw = f * 72f + (float)(rng.NextDouble() * 25.0 - 12.5);
            Quaternion rot = Quaternion.Euler(36f, yaw, 0f);
            Vector3 dir = rot * Vector3.forward;
            AddPrim(holder.transform, PrimitiveType.Cube, $"Frond_{f}", dir * 0.08f + Vector3.up * 0.06f,
                new Vector3(0.06f, 0.02f, 0.22f), new Vector3(-28f, yaw, 0f), f % 2 == 0 ? darkLeaf : brightLeaf);
        }

        for (int s = 0; s < 2; s++)
        {
            float mx = 0.08f + s * 0.07f;
            float mz = -0.04f + s * 0.08f;
            float h = 0.055f + s * 0.015f;
            AddPrim(holder.transform, PrimitiveType.Cylinder, $"ShroomStem_{s}", new Vector3(mx, h * 0.5f, mz), new Vector3(0.024f, h * 0.5f, 0.024f), Vector3.zero, stemMat);
            AddPrim(holder.transform, PrimitiveType.Sphere, $"ShroomCap_{s}", new Vector3(mx, h + 0.01f, mz), new Vector3(0.065f, 0.038f, 0.065f), Vector3.zero, capMat);
        }
    }

    private static void AddFlowerBox(Transform parent, Vector3 pos, float yawDeg, float width, Material boxMat, Material mossMat, Material flowerA, Material flowerB)
    {
        var holder = new GameObject("FlowerBox");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "Trough", Vector3.zero, new Vector3(width, 0.14f, 0.16f), Vector3.zero, boxMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Greenery", new Vector3(0f, 0.08f, 0f), new Vector3(width * 0.90f, 0.08f, 0.12f), Vector3.zero, mossMat);
        for (int i = 0; i < 4; i++)
        {
            float fx = Mathf.Lerp(-width * 0.34f, width * 0.34f, i / 3f);
            AddPrim(holder.transform, PrimitiveType.Sphere, $"Bloom_{i}", new Vector3(fx, 0.13f + (i % 2) * 0.02f, -0.02f), Vector3.one * 0.075f, Vector3.zero, i % 2 == 0 ? flowerA : flowerB);
        }
    }

    private static void AddWildflowerPatch(Transform parent, Vector3 pos, int seed, Material mossMat, Material flowerA, Material flowerB)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("Wildflowers");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Sphere, "Tuft", new Vector3(0f, 0.03f, 0f), new Vector3(0.24f, 0.07f, 0.22f), Vector3.zero, mossMat);
        for (int i = 0; i < 4; i++)
        {
            float fx = (float)(rng.NextDouble() * 0.18 - 0.09);
            float fz = (float)(rng.NextDouble() * 0.16 - 0.08);
            AddPrim(holder.transform, PrimitiveType.Sphere, $"Flower_{i}", new Vector3(fx, 0.08f, fz), Vector3.one * 0.055f, Vector3.zero, i % 2 == 0 ? flowerA : flowerB);
        }
    }

    private static void AddSpearRack(Transform parent, Vector3 pos, float yawDeg, Material darkMat, Material plankMat, Material steelMat, Material leatherMat)
    {
        var holder = new GameObject("SpearRack");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "PostL", new Vector3(-0.22f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.06f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "PostR", new Vector3(0.22f, 0.26f, 0f), new Vector3(0.06f, 0.52f, 0.06f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Rail", new Vector3(0f, 0.44f, 0f), new Vector3(0.50f, 0.05f, 0.05f), Vector3.zero, darkMat);

        for (int s = 0; s < 3; s++)
        {
            float sx = -0.14f + s * 0.14f;
            AddPrim(holder.transform, PrimitiveType.Cylinder, $"SpearShaft_{s}", new Vector3(sx, 0.56f, -0.05f), new Vector3(0.025f, 0.56f, 0.025f), new Vector3(-10f, 0f, 0f), plankMat);
            AddPrim(holder.transform, PrimitiveType.Cube, $"SpearHead_{s}", new Vector3(sx, 1.15f, -0.15f), new Vector3(0.05f, 0.14f, 0.02f), new Vector3(-10f, 0f, 0f), steelMat);
        }
        AddPrim(holder.transform, PrimitiveType.Cylinder, "LeaningBuckler", new Vector3(0.16f, 0.22f, -0.11f), new Vector3(0.32f, 0.03f, 0.32f), new Vector3(74f, 0f, 0f), leatherMat);
    }

    private static void AddPulleyBucket(Transform parent, Vector3 pos, float yawDeg, float dropLen, Material darkMat, Material plankMat, Material ropeMat, Material ironMat)
    {
        var holder = new GameObject("HoistPulley");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "Beam", new Vector3(0f, 0f, -0.18f), new Vector3(0.10f, 0.10f, 0.48f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Rope", new Vector3(0f, -dropLen * 0.5f, -0.38f), new Vector3(0.022f, dropLen * 0.5f, 0.022f), Vector3.zero, ropeMat);
        AddBucket(holder.transform, new Vector3(0f, -dropLen - 0.22f, -0.38f), plankMat, ironMat, false, ironMat);
    }

    private static void AddGuildSign(Transform parent, Vector3 pos, Material darkMat, Material plankMat, Material brassMat)
    {
        var holder = new GameObject("GuildSign");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cube, "Arm", new Vector3(0f, 0.22f, -0.18f), new Vector3(0.06f, 0.06f, 0.42f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Board", new Vector3(0f, -0.02f, -0.26f), new Vector3(0.05f, 0.34f, 0.40f), Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Sphere, "Emblem", new Vector3(0f, -0.02f, -0.26f), new Vector3(0.07f, 0.16f, 0.16f), Vector3.zero, brassMat);
    }

    private static void AddWoodenBench(Transform parent, Vector3 pos, float yawDeg, float length, Material plankMat, Material darkMat)
    {
        var holder = new GameObject("WoodenBench");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        AddPrim(holder.transform, PrimitiveType.Cube, "Seat", new Vector3(0f, 0.26f, 0f), new Vector3(length, 0.06f, 0.24f), Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "LegL", new Vector3(-length * 0.36f, 0.12f, 0f), new Vector3(0.07f, 0.24f, 0.20f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "LegR", new Vector3(length * 0.36f, 0.12f, 0f), new Vector3(0.07f, 0.24f, 0.20f), Vector3.zero, darkMat);
    }

    private static void AddWoodchips(Transform parent, Vector3 pos, int seed, Material plankMat, Material darkMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("Woodchips");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 6; i++)
        {
            float dx = (float)(rng.NextDouble() * 0.56 - 0.28);
            float dz = (float)(rng.NextDouble() * 0.56 - 0.28);
            if (Mathf.Abs(dx) < 0.12f && Mathf.Abs(dz) < 0.12f) dx += 0.18f;
            AddPrim(holder.transform, PrimitiveType.Cube, $"Chip_{i}", new Vector3(dx, 0.015f, dz),
                new Vector3(0.07f, 0.02f, 0.03f), new Vector3(0f, (float)rng.NextDouble() * 180f, 0f), i % 2 == 0 ? plankMat : darkMat);
        }
    }

    private static void AddSawAndKindling(Transform parent, Vector3 pos, Material darkMat, Material plankMat, Material steelMat, Material ropeMat)
    {
        var holder = new GameObject("SawAndKindling");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "KindlingBundle", new Vector3(0f, 0.14f, 0.14f), new Vector3(0.18f, 0.24f, 0.18f), new Vector3(90f, 0f, 0f), plankMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "BundleTie", new Vector3(0f, 0.14f, 0.14f), new Vector3(0.19f, 0.02f, 0.19f), new Vector3(90f, 0f, 0f), ropeMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "SawFrame", new Vector3(0.05f, 0.44f, -0.18f), new Vector3(0.04f, 0.62f, 0.22f), new Vector3(0f, 0f, -14f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "SawBlade", new Vector3(0.01f, 0.44f, -0.18f), new Vector3(0.015f, 0.56f, 0.07f), new Vector3(0f, 0f, -14f), steelMat);
    }

    private static void AddWheelbarrow(Transform parent, Vector3 pos, float yawDeg, bool stoneLoad, Material plankMat, Material darkMat, Material ironMat, Material stoneMat)
    {
        var holder = new GameObject("Wheelbarrow");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cylinder, "FrontWheel", new Vector3(0f, 0.12f, -0.34f), new Vector3(0.24f, 0.04f, 0.24f), new Vector3(0f, 0f, 90f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "FrameL", new Vector3(-0.14f, 0.20f, 0f), new Vector3(0.045f, 0.045f, 0.86f), new Vector3(-8f, 0f, 0f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "FrameR", new Vector3(0.14f, 0.20f, 0f), new Vector3(0.045f, 0.045f, 0.86f), new Vector3(-8f, 0f, 0f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Tray", new Vector3(0f, 0.30f, -0.06f), new Vector3(0.32f, 0.16f, 0.44f), new Vector3(-6f, 0f, 0f), plankMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Stand", new Vector3(0f, 0.10f, 0.18f), new Vector3(0.26f, 0.18f, 0.04f), Vector3.zero, ironMat);
        if (stoneLoad)
        {
            AddPrim(holder.transform, PrimitiveType.Cube, "StoneChunkA", new Vector3(-0.05f, 0.40f, -0.08f), new Vector3(0.15f, 0.12f, 0.15f), new Vector3(12f, 25f, 0f), stoneMat);
            AddPrim(holder.transform, PrimitiveType.Cube, "StoneChunkB", new Vector3(0.07f, 0.39f, -0.02f), new Vector3(0.12f, 0.11f, 0.12f), new Vector3(-8f, -15f, 0f), stoneMat);
        }
        else
        {
            AddPrim(holder.transform, PrimitiveType.Cylinder, "FirewoodA", new Vector3(-0.05f, 0.41f, -0.06f), new Vector3(0.10f, 0.18f, 0.10f), new Vector3(90f, 10f, 0f), darkMat);
            AddPrim(holder.transform, PrimitiveType.Cylinder, "FirewoodB", new Vector3(0.06f, 0.41f, -0.06f), new Vector3(0.10f, 0.18f, 0.10f), new Vector3(90f, -8f, 0f), plankMat);
        }
    }

    private static void AddRubbleChips(Transform parent, Vector3 pos, int seed, Material lightMat, Material darkMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("RubbleScatter");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 6; i++)
        {
            float a = i * 60f * Mathf.Deg2Rad;
            float r = 0.28f + (float)rng.NextDouble() * 0.14f;
            float s = 0.06f + (float)rng.NextDouble() * 0.05f;
            AddPrim(holder.transform, PrimitiveType.Cube, $"Pebble_{i}", new Vector3(Mathf.Cos(a) * r, s * 0.35f, Mathf.Sin(a) * r),
                new Vector3(s * 1.3f, s, s), new Vector3(12f, i * 48f, 0f), i % 2 == 0 ? lightMat : darkMat);
        }
    }

    private static void AddMasonTools(Transform parent, Vector3 pos, Material ironMat, Material steelMat, Material plankMat)
    {
        var holder = new GameObject("MasonTools");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Crowbar", new Vector3(-0.08f, 0.36f, 0f), new Vector3(0.03f, 0.36f, 0.03f), new Vector3(14f, 0f, -8f), steelMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "HammerHandle", new Vector3(0.08f, 0.34f, 0f), new Vector3(0.032f, 0.34f, 0.032f), new Vector3(16f, 0f, 10f), plankMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "HammerHead", new Vector3(0.14f, 0.65f, 0.08f), new Vector3(0.18f, 0.09f, 0.09f), new Vector3(16f, 0f, 10f), ironMat);
    }

    private static void AddFirewoodStack(Transform parent, Vector3 pos, float yawDeg, Material darkMat, Material plankMat)
    {
        var holder = new GameObject("FirewoodStack");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
        for (int r = 0; r < 2; r++)
        {
            for (int c = 0; c < 3 - r; c++)
            {
                AddPrim(holder.transform, PrimitiveType.Cylinder, $"SplitLog_{r}_{c}",
                    new Vector3(-0.14f + c * 0.14f + r * 0.07f, 0.07f + r * 0.11f, 0f),
                    new Vector3(0.11f, 0.22f, 0.11f), new Vector3(90f, 0f, 0f), (r + c) % 2 == 0 ? darkMat : plankMat);
            }
        }
    }

    private static void AddHangingHerbBundle(Transform parent, Vector3 pos, Material leafMat, Material ropeMat)
    {
        var holder = new GameObject("HangingBundle");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Tie", new Vector3(0f, -0.04f, 0f), new Vector3(0.04f, 0.04f, 0.04f), Vector3.zero, ropeMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Bundle", new Vector3(0f, -0.16f, 0f), new Vector3(0.10f, 0.12f, 0.10f), new Vector3(5f, 0f, 0f), leafMat);
    }

    private static void AddScarecrow(Transform parent, Vector3 pos, float yawDeg, Material darkMat, Material strawMat, Material shirtMat, Material patchMat)
    {
        var holder = new GameObject("Scarecrow");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cylinder, "Stake", new Vector3(0f, 0.56f, 0f), new Vector3(0.06f, 0.56f, 0.06f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Crossbar", new Vector3(0f, 0.88f, 0f), new Vector3(0.68f, 0.06f, 0.06f), new Vector3(0f, 0f, 6f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Shirt", new Vector3(0f, 0.72f, 0f), new Vector3(0.26f, 0.42f, 0.16f), Vector3.zero, shirtMat);
        AddPrim(holder.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.04f, 0f), Vector3.one * 0.20f, Vector3.zero, strawMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 1.13f, 0f), new Vector3(0.32f, 0.02f, 0.32f), new Vector3(-6f, 0f, 8f), strawMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "HatCrown", new Vector3(-0.02f, 1.20f, 0f), new Vector3(0.18f, 0.07f, 0.18f), new Vector3(-6f, 0f, 8f), patchMat);
    }

    private static void AddWaterTrough(Transform parent, Vector3 pos, float yawDeg, Material darkMat, Material plankMat, Material waterMat)
    {
        var holder = new GameObject("WaterTrough");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "Base", new Vector3(0f, 0.09f, 0f), new Vector3(0.66f, 0.14f, 0.34f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Rim", new Vector3(0f, 0.22f, 0f), new Vector3(0.70f, 0.14f, 0.38f), Vector3.zero, plankMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "WaterSurface", new Vector3(0f, 0.28f, 0f), new Vector3(0.60f, 0.04f, 0.28f), Vector3.zero, waterMat);
    }

    private static void AddHayBalesWithPitchfork(Transform parent, Vector3 pos, Material strawMat, Material darkMat, Material ironMat)
    {
        var holder = new GameObject("HayBales");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;

        AddPrim(holder.transform, PrimitiveType.Cube, "Bale1", new Vector3(-0.18f, 0.16f, 0f), new Vector3(0.42f, 0.30f, 0.30f), new Vector3(0f, 12f, 0f), strawMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Bale2", new Vector3(0.18f, 0.16f, 0.12f), new Vector3(0.40f, 0.30f, 0.30f), new Vector3(0f, -18f, 0f), strawMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "Bale3", new Vector3(0f, 0.45f, 0.06f), new Vector3(0.40f, 0.28f, 0.28f), new Vector3(0f, 34f, 0f), strawMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "ForkHandle", new Vector3(-0.22f, 0.62f, -0.14f), new Vector3(0.03f, 0.48f, 0.03f), new Vector3(12f, 0f, -10f), darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "ForkTines", new Vector3(-0.14f, 0.22f, -0.22f), new Vector3(0.16f, 0.20f, 0.03f), new Vector3(12f, 0f, -10f), ironMat);
    }

    private static void AddReedsCluster(Transform parent, Vector3 pos, int seed, Material leafMat, Material cattailMat)
    {
        var rng = new System.Random(seed);
        var holder = new GameObject("Reeds");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        for (int i = 0; i < 6; i++)
        {
            float dx = (float)(rng.NextDouble() * 0.24 - 0.12);
            float dz = (float)(rng.NextDouble() * 0.24 - 0.12);
            float h = 0.36f + (float)rng.NextDouble() * 0.24f;
            float leanX = (float)(rng.NextDouble() * 18 - 9);
            float leanZ = (float)(rng.NextDouble() * 18 - 9);
            AddPrim(holder.transform, PrimitiveType.Cylinder, $"Reed_{i}", new Vector3(dx, h * 0.5f, dz), new Vector3(0.024f, h * 0.5f, 0.024f), new Vector3(leanX, 0f, leanZ), leafMat);
            if (i < 2)
            {
                AddPrim(holder.transform, PrimitiveType.Capsule, $"Cattail_{i}", new Vector3(dx, h - 0.06f, dz), new Vector3(0.045f, 0.07f, 0.045f), new Vector3(leanX, 0f, leanZ), cattailMat);
            }
        }
    }

    private static void AddGrindstone(Transform parent, Vector3 pos, float yawDeg, Material darkMat, Material stoneMat, Material ironMat)
    {
        var holder = new GameObject("Grindstone");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        holder.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

        AddPrim(holder.transform, PrimitiveType.Cube, "FrameL", new Vector3(-0.14f, 0.24f, 0f), new Vector3(0.06f, 0.48f, 0.36f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "FrameR", new Vector3(0.14f, 0.24f, 0f), new Vector3(0.06f, 0.48f, 0.36f), Vector3.zero, darkMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Wheel", new Vector3(0f, 0.40f, 0f), new Vector3(0.42f, 0.07f, 0.42f), new Vector3(0f, 0f, 90f), stoneMat);
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Axle", new Vector3(0f, 0.40f, 0f), new Vector3(0.04f, 0.22f, 0.04f), new Vector3(0f, 0f, 90f), ironMat);
    }

    private static void AddWeathervane(Transform parent, Vector3 pos, Material ironMat, Material brassMat)
    {
        var holder = new GameObject("Weathervane");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = pos;
        AddPrim(holder.transform, PrimitiveType.Cylinder, "Spindle", new Vector3(0f, 0.20f, 0f), new Vector3(0.035f, 0.20f, 0.035f), Vector3.zero, ironMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "ArrowBar", new Vector3(0f, 0.36f, 0f), new Vector3(0.44f, 0.04f, 0.04f), new Vector3(0f, 25f, 0f), brassMat);
        AddPrim(holder.transform, PrimitiveType.Cube, "TailFin", new Vector3(-0.18f, 0.38f, 0.08f), new Vector3(0.14f, 0.14f, 0.03f), new Vector3(0f, 25f, 0f), brassMat);
    }

    // =========================================================================
    // PERSISTED MESH BUILDERS (FLAT WALL IVY, CYLINDER IVY, WHEEL, NET)
    // =========================================================================

    private static void AddWallIvy(
        Transform parent,
        string meshPathPrefix,
        Vector3 startPos,
        Vector3 endPos,
        Vector3 wallOutNormal,
        float swayWidth,
        int seed,
        Material vineMat,
        Material darkMat,
        Material brightMat)
    {
        var rng = new System.Random(seed);
        Vector3 outN = wallOutNormal.normalized;
        Vector3 upDir = (endPos - startPos).normalized;
        Vector3 sideAxis = Vector3.Cross(upDir, outN).normalized;

        const int sampleCount = 16;
        var points = new List<Vector3>(sampleCount);
        var normals = new List<Vector3>(sampleCount);
        var radii = new List<float>(sampleCount);

        float phase = (float)rng.NextDouble() * Mathf.PI * 2f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            float sway = Mathf.Sin(t * Mathf.PI * 2.2f + phase) * swayWidth * Mathf.Sin(t * Mathf.PI);
            Vector3 p = Vector3.Lerp(startPos, endPos, t) + sideAxis * sway + outN * 0.016f;
            points.Add(p);
            normals.Add(outN);
            radii.Add(Mathf.Lerp(0.025f, 0.010f, t));
        }

        BuildTubeAndLeaves(parent, meshPathPrefix, points, normals, radii, rng, vineMat, darkMat, brightMat);
    }

    private static void AddCylinderIvy(
        Transform parent,
        string meshPathPrefix,
        Vector2 centerXZ,
        float bottomR,
        float topR,
        float height,
        int sides,
        CylPt[] ctrl,
        int seed,
        Material vineMat,
        Material darkMat,
        Material brightMat)
    {
        var rng = new System.Random(seed);
        const int sampleCount = 20;
        var points = new List<Vector3>(sampleCount);
        var normals = new List<Vector3>(sampleCount);
        var radii = new List<float>(sampleCount);

        float y0 = -0.05f;
        float yPlinth = height * 0.22f;
        float midR = Mathf.Lerp(bottomR, topR, 0.35f);
        float sector = Mathf.PI * 2f / sides;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            EvaluatePolyline(ctrl, t, out float angDeg, out float y, out float rad);

            float clampedY = Mathf.Clamp(y, y0, height);
            float rVert = clampedY <= yPlinth
                ? Mathf.Lerp(bottomR, midR, Mathf.InverseLerp(y0, yPlinth, clampedY))
                : Mathf.Lerp(midR, topR, Mathf.InverseLerp(yPlinth, height, clampedY));

            float theta = angDeg * Mathf.Deg2Rad;
            float local = ((theta % sector) + sector) % sector - sector * 0.5f;
            float rWall = rVert * (Mathf.Cos(sector * 0.5f) / Mathf.Cos(local)) + 0.016f;

            Vector3 p = new Vector3(centerXZ.x + Mathf.Cos(theta) * rWall, y, centerXZ.y + Mathf.Sin(theta) * rWall);
            Vector3 outN = new Vector3(Mathf.Cos(theta), 0.08f, Mathf.Sin(theta)).normalized;

            points.Add(p);
            normals.Add(outN);
            radii.Add(rad);
        }

        BuildTubeAndLeaves(parent, meshPathPrefix, points, normals, radii, rng, vineMat, darkMat, brightMat);
    }

    private static void BuildTubeAndLeaves(
        Transform parent,
        string meshPathPrefix,
        List<Vector3> points,
        List<Vector3> normals,
        List<float> radii,
        System.Random rng,
        Material vineMat,
        Material darkMat,
        Material brightMat)
    {
        var vineVerts = new List<Vector3>();
        var vineUvs = new List<Vector2>();
        var vineTris = new List<int>();
        var darkVerts = new List<Vector3>();
        var darkUvs = new List<Vector2>();
        var darkTris = new List<int>();
        var brightVerts = new List<Vector3>();
        var brightUvs = new List<Vector2>();
        var brightTris = new List<int>();

        int sampleCount = points.Count;
        for (int i = 0; i < sampleCount; i++)
        {
            Vector3 tangent = i == 0 ? (points[1] - points[0]).normalized
                : (i == sampleCount - 1 ? (points[i] - points[i - 1]).normalized : (points[i + 1] - points[i - 1]).normalized);
            Vector3 U = normals[i];
            Vector3 V = Vector3.Cross(tangent, U).normalized;
            if (V.sqrMagnitude < 0.0001f) V = Vector3.right;
            U = Vector3.Cross(V, tangent).normalized;

            float rad = radii[i];
            float vCoord = i / (float)(sampleCount - 1);
            vineVerts.Add(points[i] + U * rad); vineUvs.Add(new Vector2(0.00f, vCoord));
            vineVerts.Add(points[i] + V * rad); vineUvs.Add(new Vector2(0.25f, vCoord));
            vineVerts.Add(points[i] - U * rad); vineUvs.Add(new Vector2(0.50f, vCoord));
            vineVerts.Add(points[i] - V * rad); vineUvs.Add(new Vector2(0.75f, vCoord));
        }

        for (int i = 0; i < sampleCount - 1; i++)
        {
            int r0 = i * 4;
            int r1 = (i + 1) * 4;
            for (int k = 0; k < 4; k++)
            {
                int kNext = (k + 1) % 4;
                vineTris.Add(r0 + k); vineTris.Add(r0 + kNext); vineTris.Add(r1 + kNext);
                vineTris.Add(r0 + k); vineTris.Add(r1 + kNext); vineTris.Add(r1 + k);
            }
        }

        Vector3 tipDir = (points[sampleCount - 1] - points[sampleCount - 2]).normalized;
        int tipIdx = vineVerts.Count;
        vineVerts.Add(points[sampleCount - 1] + tipDir * (radii[sampleCount - 1] * 1.4f));
        vineUvs.Add(new Vector2(0.5f, 1f));
        int rLast = (sampleCount - 1) * 4;
        for (int k = 0; k < 4; k++)
        {
            int kNext = (k + 1) % 4;
            vineTris.Add(rLast + k);
            vineTris.Add(rLast + kNext);
            vineTris.Add(tipIdx);
        }

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)(sampleCount - 1);
            Vector3 segDir = i == 0 ? (points[1] - points[0]).normalized : (points[i] - points[i - 1]).normalized;
            Vector3 outN = normals[i];
            Vector3 sideTangent = Vector3.Cross(segDir, outN).normalized;

            int count = (i == 0) ? 4 : (t < 0.72f ? 2 : 1);
            for (int l = 0; l < count; l++)
            {
                bool isBright = rng.NextDouble() < 0.42;
                float sideSign = (l % 2 == 0 ? 1f : -1f) * (0.4f + (float)rng.NextDouble() * 0.6f);
                Vector3 center = points[i]
                    + sideTangent * (sideSign * (0.04f + (float)rng.NextDouble() * 0.04f))
                    + outN * (isBright ? 0.025f : 0.012f);

                float scale = Mathf.Lerp(1.05f, 0.70f, t);
                float len = (0.11f + (float)rng.NextDouble() * 0.06f) * scale;
                float wid = (0.09f + (float)rng.NextDouble() * 0.05f) * scale;
                float thick = 0.022f * scale;

                Vector3 fwd = (Quaternion.AngleAxis(sideSign * 42f, outN) * segDir + outN * 0.16f).normalized;
                if (isBright) AddLeafDiamond(brightVerts, brightUvs, brightTris, center, fwd, outN, len, wid, thick);
                else AddLeafDiamond(darkVerts, darkUvs, darkTris, center, fwd, outN, len, wid, thick);
            }
        }

        Mesh vineMesh = SaveMeshAsset(meshPathPrefix + "_Vines.asset", "M_Var_Vines", BuildMesh("V", vineVerts, vineUvs, vineTris));
        Mesh darkMesh = SaveMeshAsset(meshPathPrefix + "_Dark.asset", "M_Var_LeavesDark", BuildMesh("D", darkVerts, darkUvs, darkTris));
        Mesh brightMesh = SaveMeshAsset(meshPathPrefix + "_Bright.asset", "M_Var_LeavesBright", BuildMesh("B", brightVerts, brightUvs, brightTris));

        AddMeshChild(parent, "IvyVines", vineMesh, Vector3.zero, Quaternion.identity, vineMat);
        AddMeshChild(parent, "IvyLeavesDark", darkMesh, Vector3.zero, Quaternion.identity, darkMat);
        AddMeshChild(parent, "IvyLeavesBright", brightMesh, Vector3.zero, Quaternion.identity, brightMat);
    }

    private static void AddLeafDiamond(
        List<Vector3> verts, List<Vector2> uvs, List<int> tris,
        Vector3 center, Vector3 fwd, Vector3 outN,
        float length, float width, float thickness)
    {
        Vector3 f = fwd.normalized;
        Vector3 o = outN.normalized;
        Vector3 side = Vector3.Cross(o, f).normalized;
        if (side.sqrMagnitude < 0.0001f) side = Vector3.right;
        o = Vector3.Cross(f, side).normalized;

        float halfL = length * 0.5f;
        float halfW = width * 0.5f;
        float halfT = thickness * 0.5f;

        int iBase = verts.Count;
        verts.Add(center - f * halfL); uvs.Add(new Vector2(0.5f, 0.0f));
        verts.Add(center - side * halfW - f * (halfL * 0.12f)); uvs.Add(new Vector2(0.0f, 0.4f));
        verts.Add(center + f * halfL); uvs.Add(new Vector2(0.5f, 1.0f));
        verts.Add(center + side * halfW - f * (halfL * 0.12f)); uvs.Add(new Vector2(1.0f, 0.4f));
        verts.Add(center + o * halfT); uvs.Add(new Vector2(0.5f, 0.5f));
        verts.Add(center - o * halfT); uvs.Add(new Vector2(0.5f, 0.5f));

        int b = iBase + 0, l = iBase + 1, t = iBase + 2, r = iBase + 3, cTop = iBase + 4, cBot = iBase + 5;
        tris.Add(cTop); tris.Add(b); tris.Add(l);
        tris.Add(cTop); tris.Add(l); tris.Add(t);
        tris.Add(cTop); tris.Add(t); tris.Add(r);
        tris.Add(cTop); tris.Add(r); tris.Add(b);

        tris.Add(cBot); tris.Add(l); tris.Add(b);
        tris.Add(cBot); tris.Add(t); tris.Add(l);
        tris.Add(cBot); tris.Add(r); tris.Add(t);
        tris.Add(cBot); tris.Add(b); tris.Add(r);
    }

    private static void EvaluatePolyline(CylPt[] pts, float t, out float angleDeg, out float y, out float radius)
    {
        float scaled = Mathf.Clamp01(t) * (pts.Length - 1);
        int idx = Mathf.Min(Mathf.FloorToInt(scaled), pts.Length - 2);
        float u = scaled - idx;
        angleDeg = Mathf.LerpAngle(pts[idx].AngleDeg, pts[idx + 1].AngleDeg, u);
        y = Mathf.Lerp(pts[idx].Y, pts[idx + 1].Y, u);
        radius = Mathf.Lerp(pts[idx].Radius, pts[idx + 1].Radius, u);
    }

    private static Mesh BuildWheelMesh(float outerR, float thickness, int spokes)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int segs = 16;
        float innerR = outerR * 0.78f;
        float halfT = thickness * 0.5f;

        for (int i = 0; i < segs; i++)
        {
            float a0 = (i / (float)segs) * Mathf.PI * 2f;
            float a1 = ((i + 1) / (float)segs) * Mathf.PI * 2f;
            Vector3 c0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
            Vector3 c1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);

            AddQuad(verts, uvs, tris, c0 * innerR + Vector3.forward * halfT, c0 * outerR + Vector3.forward * halfT, c1 * outerR + Vector3.forward * halfT, c1 * innerR + Vector3.forward * halfT);
            AddQuad(verts, uvs, tris, c1 * innerR - Vector3.forward * halfT, c1 * outerR - Vector3.forward * halfT, c0 * outerR - Vector3.forward * halfT, c0 * innerR - Vector3.forward * halfT);
            AddQuad(verts, uvs, tris, c0 * outerR - Vector3.forward * halfT, c1 * outerR - Vector3.forward * halfT, c1 * outerR + Vector3.forward * halfT, c0 * outerR + Vector3.forward * halfT);
        }

        for (int s = 0; s < spokes; s++)
        {
            float a = (s / (float)spokes) * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            Vector3 perp = new Vector3(-Mathf.Sin(a), Mathf.Cos(a), 0f) * 0.024f;
            Vector3 p0 = dir * 0.04f;
            Vector3 p1 = dir * (innerR + 0.01f);
            AddQuad(verts, uvs, tris, p0 - perp + Vector3.forward * (halfT * 0.7f), p1 - perp + Vector3.forward * (halfT * 0.7f), p1 + perp + Vector3.forward * (halfT * 0.7f), p0 + perp + Vector3.forward * (halfT * 0.7f));
            AddQuad(verts, uvs, tris, p0 + perp - Vector3.forward * (halfT * 0.7f), p1 + perp - Vector3.forward * (halfT * 0.7f), p1 - perp - Vector3.forward * (halfT * 0.7f), p0 - perp - Vector3.forward * (halfT * 0.7f));
        }

        return BuildMesh("Wheel", verts, uvs, tris);
    }

    private static Mesh BuildDrapedNetMesh(float width, float height, float sag)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        const int strips = 5;
        float stripW = 0.022f;
        for (int s = 0; s < strips; s++)
        {
            float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, s / (float)(strips - 1));
            Vector3 p0 = new Vector3(x, height, 0f);
            Vector3 pMid = new Vector3(x * 0.94f, height * 0.5f, -sag);
            Vector3 p1 = new Vector3(x, 0f, -0.04f);

            AddQuad(verts, uvs, tris, p0 - Vector3.right * stripW, pMid - Vector3.right * stripW, pMid + Vector3.right * stripW, p0 + Vector3.right * stripW);
            AddQuad(verts, uvs, tris, pMid - Vector3.right * stripW, p1 - Vector3.right * stripW, p1 + Vector3.right * stripW, pMid + Vector3.right * stripW);
            AddQuad(verts, uvs, tris, p0 + Vector3.right * stripW - Vector3.forward * 0.015f, pMid + Vector3.right * stripW - Vector3.forward * 0.015f, pMid - Vector3.right * stripW - Vector3.forward * 0.015f, p0 - Vector3.right * stripW - Vector3.forward * 0.015f);
            AddQuad(verts, uvs, tris, pMid + Vector3.right * stripW - Vector3.forward * 0.015f, p1 + Vector3.right * stripW - Vector3.forward * 0.015f, p1 - Vector3.right * stripW - Vector3.forward * 0.015f, pMid - Vector3.right * stripW - Vector3.forward * 0.015f);
        }

        const int rows = 4;
        for (int r = 0; r < rows; r++)
        {
            float t = (r + 0.5f) / rows;
            float y = Mathf.Lerp(height * 0.92f, 0.08f, t);
            float z = -sag * Mathf.Sin(t * Mathf.PI);
            Vector3 pL = new Vector3(-width * 0.5f, y, z);
            Vector3 pR = new Vector3(width * 0.5f, y, z);
            AddQuad(verts, uvs, tris, pL - Vector3.up * stripW, pR - Vector3.up * stripW, pR + Vector3.up * stripW, pL + Vector3.up * stripW);
            AddQuad(verts, uvs, tris, pR - Vector3.up * stripW - Vector3.forward * 0.015f, pL - Vector3.up * stripW - Vector3.forward * 0.015f, pL + Vector3.up * stripW - Vector3.forward * 0.015f, pR + Vector3.up * stripW - Vector3.forward * 0.015f);
        }

        return BuildMesh("DrapedNet", verts, uvs, tris);
    }

    private static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int i = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(1, 0));
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    private static Mesh BuildMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        Mesh m = new Mesh { name = name };
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    private static Mesh SaveMeshAsset(string assetPath, string meshName, Mesh source)
    {
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        if (existing == null)
        {
            source.name = meshName;
            AssetDatabase.CreateAsset(source, assetPath);
            return AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
        }

        existing.Clear();
        existing.name = meshName;
        existing.SetVertices(source.vertices);
        existing.SetUVs(0, source.uv);
        existing.SetTriangles(source.triangles, 0);
        existing.RecalculateNormals();
        existing.RecalculateBounds();
        EditorUtility.SetDirty(existing);
        UnityEngine.Object.DestroyImmediate(source);
        return existing;
    }

    private static VarMats CreateOrLoadMaterials()
    {
        return new VarMats
        {
            IvyVine = LoadOrCreateMat("M_Var_IvyVine.mat", Color.Lerp(Palette.BarkWarm, Palette.FoliageDeep, 0.35f), 0.18f, 0f, null),
            IvyDark = LoadOrCreateMat("M_Var_IvyDark.mat", Palette.OakDeep, 0.22f, 0f, null),
            IvyBright = LoadOrCreateMat("M_Var_IvyBright.mat", Palette.FoliageBright, 0.26f, 0f, null),
            Moss = LoadOrCreateMat("M_Var_Moss.mat", Palette.GrassTuftLush, 0.18f, 0f, null),
            TimberDark = LoadOrCreateMat("M_Var_TimberDark.mat", Palette.OakBeamDark, 0.24f, 0f, null),
            PlankWarm = LoadOrCreateMat("M_Var_PlankWarm.mat", Palette.OakPlankWarm, 0.25f, 0f, null),
            Iron = LoadOrCreateMat("M_Var_Iron.mat", Palette.IronForged, 0.44f, 0.65f, null),
            Steel = LoadOrCreateMat("M_Var_Steel.mat", Palette.SteelPolished, 0.64f, 0.78f, null),
            Brass = LoadOrCreateMat("M_Var_Brass.mat", Palette.BronzeAged, 0.56f, 0.62f, null),
            LanternGlow = LoadOrCreateMat("M_Var_LanternGlow.mat", Palette.WindowWarm, 0.60f, 0f, Palette.WindowWarm * 0.65f),
            EmberGlow = LoadOrCreateMat("M_Var_EmberGlow.mat", Palette.RoofTerracotta, 0.45f, 0f, Palette.RoofTerracotta * 1.1f),
            Rope = LoadOrCreateMat("M_Var_Rope.mat", Palette.ThatchGolden, 0.20f, 0f, null),
            Burlap = LoadOrCreateMat("M_Var_Burlap.mat", Palette.SandstoneWarm, 0.16f, 0f, null),
            StoneLight = LoadOrCreateMat("M_Var_StoneLight.mat", Palette.GraniteLight, 0.22f, 0f, null),
            StoneDark = LoadOrCreateMat("M_Var_StoneDark.mat", Palette.GraniteDark, 0.18f, 0f, null),
            FlowerPink = LoadOrCreateMat("M_Var_FlowerPink.mat", Palette.FlowerPink, 0.26f, 0f, null),
            FlowerYellow = LoadOrCreateMat("M_Var_FlowerYellow.mat", Palette.FlowerYellow, 0.26f, 0f, null),
            FlowerLavender = LoadOrCreateMat("M_Var_FlowerLavender.mat", Palette.FlowerLavender, 0.26f, 0f, null),
            MushroomRed = LoadOrCreateMat("M_Var_MushroomRed.mat", Palette.MushroomRed, 0.30f, 0f, null),
            WaterBlue = LoadOrCreateMat("M_Var_WaterBlue.mat", Palette.WaterShallow, 0.75f, 0.05f, null),
            FishSilver = LoadOrCreateMat("M_Var_FishSilver.mat", Palette.FishSilverBlue, 0.55f, 0.12f, null),
            Leather = LoadOrCreateMat("M_Var_Leather.mat", Palette.LeatherTanned, 0.24f, 0f, null),
            Parchment = LoadOrCreateMat("M_Var_Parchment.mat", Palette.PlasterCream, 0.20f, 0f, null),
            NetRope = LoadOrCreateMat("M_Var_NetRope.mat", Palette.OakWeathered, 0.18f, 0f, null),
        };
    }

    private static Material LoadOrCreateMat(string fileName, Color color, float smoothness, float metallic, Color? emission)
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
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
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
