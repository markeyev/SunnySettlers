using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    public class ToyUnitRig
    {
        public Transform Root;
        public Transform BodyPivot;
        public Transform Torso;
        public Transform Head;
        public Transform LeftArm;
        public Transform RightArm;
        public Transform LeftLeg;
        public Transform RightLeg;
        public Transform CarryAnchor;

        // Distinct swappable props & tools
        public GameObject AxeObj;
        public GameObject PickaxeObj;
        public GameObject HammerObj;
        public GameObject SawObj;
        public GameObject BowObj;
        public GameObject SwordObj;
        public GameObject ShieldObj;
        public GameObject ScytheObj;
        public GameObject FishingRodObj;
        public GameObject FishingLineObj;

        public GameObject WoodcutterHat;
        public GameObject StonemasonHat;

        public GameObject CarriedLog;
        public GameObject CarriedStone;
        public GameObject CarriedFood;
        public GameObject CarriedWheat;
        public GameObject CarriedFish;
    }

    /// <summary>
    /// Constructs charming articulated wooden-toy figurines with distinct silhouettes, headgear, and tools.
    /// </summary>
    public static class ToyUnitFactory
    {
        public static ToyUnitRig Build(UnitType type, Faction faction, Transform parent)
        {
            var rig = new ToyUnitRig();
            var root = new GameObject($"ToyRig_{type}_{faction}");
            root.transform.SetParent(parent, false);
            rig.Root = root.transform;

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            rig.BodyPivot = bodyPivot;

            Color teamColor = Palette.GetFactionColor(faction);
            Color teamLight = Palette.GetFactionColor(faction, true);

            Material tunicMat = Palette.GetLit($"Tunic_{faction}_{type}", teamColor, 0.28f, 0f, "cloth");
            Material trimMat = Palette.GetLit($"Trim_{faction}", teamLight, 0.30f, 0f, "cloth");
            Material skinMat = Palette.GetLit("ToySkin", Palette.SkinWarm, 0.32f, 0f);
            Material leatherMat = Palette.GetLit("Leather", Palette.LeatherBrown, 0.25f, 0f);
            Material woodMat = Palette.GetLit("ToolWood", Palette.TimberLight, 0.28f, 0f, "wood");
            Material darkWoodMat = Palette.GetLit("DarkWood", Palette.TimberDark, 0.25f, 0f, "wood");
            Material steelMat = Palette.GetLit("Steel", Palette.SteelBright, 0.72f, 0.75f);
            Material goldMat = Palette.GetLit("Gold", Palette.AccentGold, 0.6f, 0.45f);
            Material eyeMat = Palette.GetLit("Eyes", Palette.EyeInk, 0.6f, 0f);
            Material cheekMat = Palette.GetLit("Cheeks", Palette.CheekRose, 0.2f, 0f);

            // Legs (pivoted at hip y = 0.40)
            rig.LeftLeg = CreateJoint(bodyPivot, "LeftLeg", new Vector3(-0.12f, 0.40f, 0f));
            ToyBuildingFactory.AddPart(rig.LeftLeg, PrimitiveType.Capsule, "LegMesh", new Vector3(0f, -0.17f, 0f), new Vector3(0.14f, 0.17f, 0.14f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.LeftLeg, PrimitiveType.Sphere, "Boot", new Vector3(0f, -0.34f, 0.04f), new Vector3(0.16f, 0.12f, 0.21f), Vector3.zero, darkWoodMat);

            rig.RightLeg = CreateJoint(bodyPivot, "RightLeg", new Vector3(0.12f, 0.40f, 0f));
            ToyBuildingFactory.AddPart(rig.RightLeg, PrimitiveType.Capsule, "LegMesh", new Vector3(0f, -0.17f, 0f), new Vector3(0.14f, 0.17f, 0.14f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.RightLeg, PrimitiveType.Sphere, "Boot", new Vector3(0f, -0.34f, 0.04f), new Vector3(0.16f, 0.12f, 0.21f), Vector3.zero, darkWoodMat);

            // Torso (chunky rounded wooden peg-doll body)
            rig.Torso = CreateJoint(bodyPivot, "Torso", new Vector3(0f, 0.42f, 0f));
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Capsule, "Tunic", new Vector3(0f, 0.24f, 0f), new Vector3(0.42f, 0.28f, 0.34f), Vector3.zero, tunicMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, "Belt", new Vector3(0f, 0.10f, 0f), new Vector3(0.43f, 0.06f, 0.35f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "Buckle", new Vector3(0f, 0.10f, 0.18f), new Vector3(0.10f, 0.09f, 0.04f), Vector3.zero, goldMat);

            // Head (oversized charming toy sphere with eyes & rosy cheeks)
            rig.Head = CreateJoint(rig.Torso, "Head", new Vector3(0f, 0.56f, 0f));
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "HeadSphere", new Vector3(0f, 0.16f, 0f), new Vector3(0.38f, 0.36f, 0.38f), Vector3.zero, skinMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeL", new Vector3(-0.08f, 0.18f, 0.16f), Vector3.one * 0.055f, Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeR", new Vector3(0.08f, 0.18f, 0.16f), Vector3.one * 0.055f, Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "Nose", new Vector3(0f, 0.13f, 0.19f), Vector3.one * 0.065f, Vector3.zero, cheekMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "CheekL", new Vector3(-0.13f, 0.11f, 0.13f), new Vector3(0.08f, 0.05f, 0.05f), Vector3.zero, cheekMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "CheekR", new Vector3(0.13f, 0.11f, 0.13f), new Vector3(0.08f, 0.05f, 0.05f), Vector3.zero, cheekMat);

            // Arms (pivoted at shoulders)
            rig.LeftArm = CreateJoint(rig.Torso, "LeftArm", new Vector3(-0.26f, 0.42f, 0f));
            ToyBuildingFactory.AddPart(rig.LeftArm, PrimitiveType.Capsule, "ArmMesh", new Vector3(0f, -0.14f, 0f), new Vector3(0.12f, 0.16f, 0.12f), Vector3.zero, trimMat);
            ToyBuildingFactory.AddPart(rig.LeftArm, PrimitiveType.Sphere, "Hand", new Vector3(0f, -0.30f, 0f), Vector3.one * 0.12f, Vector3.zero, skinMat);

            rig.RightArm = CreateJoint(rig.Torso, "RightArm", new Vector3(0.26f, 0.42f, 0f));
            ToyBuildingFactory.AddPart(rig.RightArm, PrimitiveType.Capsule, "ArmMesh", new Vector3(0f, -0.14f, 0f), new Vector3(0.12f, 0.16f, 0.12f), Vector3.zero, trimMat);
            ToyBuildingFactory.AddPart(rig.RightArm, PrimitiveType.Sphere, "Hand", new Vector3(0f, -0.30f, 0f), Vector3.one * 0.12f, Vector3.zero, skinMat);

            // Carry anchor above front chest/arms
            rig.CarryAnchor = CreateJoint(rig.Torso, "CarryAnchor", new Vector3(0f, 0.36f, 0.28f));
            BuildCarriedCargoMeshes(rig, woodMat);

            // Unit-specific headgear, backpacks, and tools
            switch (type)
            {
                case UnitType.Carrier:
                    BuildCarrierKit(rig, teamColor, woodMat, darkWoodMat);
                    break;
                case UnitType.Builder:
                    BuildBuilderKit(rig, woodMat, darkWoodMat, steelMat, leatherMat);
                    break;
                case UnitType.Gatherer:
                    BuildGathererKit(rig, teamColor, woodMat, darkWoodMat, steelMat, goldMat);
                    break;
                case UnitType.Hunter:
                    BuildHunterKit(rig, teamColor, woodMat, darkWoodMat, steelMat);
                    break;
                case UnitType.Soldier:
                    BuildSoldierKit(rig, teamColor, teamLight, steelMat, goldMat, woodMat);
                    break;
                case UnitType.Farmer:
                    BuildFarmerKit(rig, teamColor, woodMat, darkWoodMat, steelMat, leatherMat);
                    break;
                case UnitType.Fisherman:
                    BuildFishermanKit(rig, woodMat, darkWoodMat, leatherMat);
                    break;
            }

            return rig;
        }

        public static void SetCarriedVisual(ToyUnitRig rig, ResourceType? resource, UnitType carrierType = UnitType.Carrier)
        {
            if (rig == null) return;
            if (rig.CarriedLog != null) rig.CarriedLog.SetActive(resource == ResourceType.Wood);
            if (rig.CarriedStone != null) rig.CarriedStone.SetActive(resource == ResourceType.Stone);
            if (rig.CarriedFood != null) rig.CarriedFood.SetActive(resource == ResourceType.Food && carrierType != UnitType.Farmer && carrierType != UnitType.Fisherman);
            if (rig.CarriedWheat != null) rig.CarriedWheat.SetActive(resource == ResourceType.Food && carrierType == UnitType.Farmer);
            if (rig.CarriedFish != null) rig.CarriedFish.SetActive(resource == ResourceType.Food && carrierType == UnitType.Fisherman);
        }

        public static void SetFishingLineActive(ToyUnitRig rig, bool active)
        {
            if (rig != null && rig.FishingLineObj != null)
            {
                rig.FishingLineObj.SetActive(active);
            }
        }

        public static void SetGathererKit(ToyUnitRig rig, GathererRole role)
        {
            if (rig == null) return;
            bool isWood = role == GathererRole.Woodcutter;
            if (rig.AxeObj != null) rig.AxeObj.SetActive(isWood);
            if (rig.PickaxeObj != null) rig.PickaxeObj.SetActive(!isWood);
            if (rig.WoodcutterHat != null) rig.WoodcutterHat.SetActive(isWood);
            if (rig.StonemasonHat != null) rig.StonemasonHat.SetActive(!isWood);
        }

        public static void SetBuilderTool(ToyUnitRig rig, bool useHammer)
        {
            if (rig == null) return;
            if (rig.HammerObj != null) rig.HammerObj.SetActive(useHammer);
            if (rig.SawObj != null) rig.SawObj.SetActive(!useHammer);
        }

        private static void BuildCarriedCargoMeshes(ToyUnitRig rig, Material woodMat)
        {
            // Log bundle
            var log = new GameObject("CarriedLog");
            log.transform.SetParent(rig.CarryAnchor, false);
            ToyBuildingFactory.AddPart(log.transform, PrimitiveType.Cylinder, "Log", Vector3.zero, new Vector3(0.18f, 0.34f, 0.18f), new Vector3(0f, 0f, 90f), Palette.GetLit("CarryLog", Palette.BarkBrown, 0.2f, 0f, "wood"));
            log.SetActive(false);
            rig.CarriedLog = log;

            // Stone block
            var stone = new GameObject("CarriedStone");
            stone.transform.SetParent(rig.CarryAnchor, false);
            ToyBuildingFactory.AddPart(stone.transform, PrimitiveType.Cube, "StoneBlock", Vector3.zero, new Vector3(0.32f, 0.26f, 0.30f), new Vector3(12f, 20f, 5f), Palette.GetLit("CarryStone", Palette.StoneLight, 0.25f, 0f, "stone"));
            stone.SetActive(false);
            rig.CarriedStone = stone;

            // Food roast / crate
            var food = new GameObject("CarriedFood");
            food.transform.SetParent(rig.CarryAnchor, false);
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Cube, "Crate", Vector3.zero, new Vector3(0.32f, 0.22f, 0.28f), Vector3.zero, woodMat);
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Sphere, "Meat", new Vector3(0f, 0.14f, 0f), new Vector3(0.24f, 0.16f, 0.20f), Vector3.zero, Palette.GetLit("Meat", Palette.MeatCoral, 0.35f, 0f));
            food.SetActive(false);
            rig.CarriedFood = food;

            // Golden wheat sheaf for Farmers
            var wheat = new GameObject("CarriedWheat");
            wheat.transform.SetParent(rig.CarryAnchor, false);
            ToyBuildingFactory.AddPart(wheat.transform, PrimitiveType.Cylinder, "WheatBundle", Vector3.zero, new Vector3(0.22f, 0.30f, 0.22f), new Vector3(0f, 0f, 90f), Palette.GetLit("CarryWheat", Palette.WheatGold, 0.2f, 0f, "cloth"));
            ToyBuildingFactory.AddPart(wheat.transform, PrimitiveType.Cylinder, "BindCord", Vector3.zero, new Vector3(0.24f, 0.05f, 0.24f), new Vector3(0f, 0f, 90f), Palette.GetLit("BindCord", Palette.TimberDark, 0.2f, 0f));
            wheat.SetActive(false);
            rig.CarriedWheat = wheat;

            // Fresh silver-blue river fish for Fishermen
            var fish = new GameObject("CarriedFish");
            fish.transform.SetParent(rig.CarryAnchor, false);
            ToyTerrainMeshFactory.CreateMeshObject(fish.transform, "FishBody", ToyTerrainMeshFactory.CreateFishBodyMesh(0.46f, 0.16f, 0.11f), Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Palette.GetLit("CarryFish", Palette.FishSilverBlue, 0.6f, 0.12f));
            ToyTerrainMeshFactory.CreateMeshObject(fish.transform, "FishTail", ToyTerrainMeshFactory.CreateFishTailFinMesh(0.14f), new Vector3(-0.22f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Palette.GetLit("CarryFishFin", Palette.FishCoralFin, 0.35f, 0f));
            fish.SetActive(false);
            rig.CarriedFish = fish;
        }

        private static void BuildCarrierKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat)
        {
            Material strawMat = Palette.GetLit("StrawHat", Palette.StrawGold, 0.22f, 0f, "cloth");
            Material bandMat = Palette.GetLit("HatBand", teamColor, 0.25f, 0f);
            // Wide sun hat (exaggerated brim)
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 0.32f, 0f), new Vector3(0.58f, 0.03f, 0.58f), new Vector3(-8f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "HatCrown", new Vector3(0f, 0.39f, -0.02f), new Vector3(0.34f, 0.08f, 0.34f), new Vector3(-8f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "HatBand", new Vector3(0f, 0.35f, -0.01f), new Vector3(0.36f, 0.03f, 0.36f), new Vector3(-8f, 0f, 0f), bandMat);

            // Wooden pack frame on back
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackFrame", new Vector3(0f, 0.28f, -0.20f), new Vector3(0.32f, 0.38f, 0.12f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackShelf", new Vector3(0f, 0.10f, -0.26f), new Vector3(0.34f, 0.06f, 0.18f), Vector3.zero, woodMat);
        }

        private static void BuildBuilderKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material steelMat, Material leatherMat)
        {
            Material capMat = Palette.GetLit("CarpenterCap", Palette.PlasterCream, 0.2f, 0f, "cloth");
            // Paper/linen carpenter cap + leather apron
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "CarpenterCap", new Vector3(0f, 0.34f, 0.01f), new Vector3(0.34f, 0.14f, 0.36f), new Vector3(-10f, 0f, 0f), capMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "CapVisor", new Vector3(0f, 0.28f, 0.18f), new Vector3(0.30f, 0.04f, 0.14f), new Vector3(12f, 0f, 0f), capMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "Apron", new Vector3(0f, 0.18f, 0.18f), new Vector3(0.28f, 0.34f, 0.05f), Vector3.zero, leatherMat);

            // Wooden mallet / hammer in right hand
            var hammer = new GameObject("HammerObj");
            hammer.transform.SetParent(rig.RightArm, false);
            hammer.transform.localPosition = new Vector3(0f, -0.30f, 0.12f);
            ToyBuildingFactory.AddPart(hammer.transform, PrimitiveType.Cylinder, "Handle", new Vector3(0f, 0f, 0.12f), new Vector3(0.05f, 0.20f, 0.05f), new Vector3(90f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(hammer.transform, PrimitiveType.Cube, "MalletHead", new Vector3(0f, 0.06f, 0.28f), new Vector3(0.14f, 0.22f, 0.14f), Vector3.zero, darkWoodMat);
            rig.HammerObj = hammer;

            // Hand saw in right hand (toggled during build)
            var saw = new GameObject("SawObj");
            saw.transform.SetParent(rig.RightArm, false);
            saw.transform.localPosition = new Vector3(0f, -0.30f, 0.14f);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawGrip", Vector3.zero, new Vector3(0.06f, 0.12f, 0.12f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawBlade", new Vector3(0f, -0.02f, 0.24f), new Vector3(0.03f, 0.11f, 0.42f), Vector3.zero, steelMat);
            saw.SetActive(false);
            rig.SawObj = saw;
        }

        private static void BuildGathererKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat, Material goldMat)
        {
            // Woodcutter wool beanie
            var woodHat = new GameObject("WoodcutterHat");
            woodHat.transform.SetParent(rig.Head, false);
            ToyBuildingFactory.AddPart(woodHat.transform, PrimitiveType.Sphere, "Beanie", new Vector3(0f, 0.30f, -0.02f), new Vector3(0.36f, 0.24f, 0.36f), Vector3.zero, Palette.GetLit("Beanie", Palette.RoofTerracotta, 0.2f, 0f, "cloth"));
            ToyBuildingFactory.AddPart(woodHat.transform, PrimitiveType.Sphere, "Pom", new Vector3(0f, 0.44f, -0.06f), Vector3.one * 0.12f, Vector3.zero, Palette.GetLit("Pom", Palette.PlasterCream, 0.2f, 0f));
            rig.WoodcutterHat = woodHat;

            // Stonemason helmet with brass lamp
            var stoneHat = new GameObject("StonemasonHat");
            stoneHat.transform.SetParent(rig.Head, false);
            ToyBuildingFactory.AddPart(stoneHat.transform, PrimitiveType.Sphere, "MinerHelm", new Vector3(0f, 0.30f, 0f), new Vector3(0.42f, 0.24f, 0.42f), Vector3.zero, Palette.GetLit("HelmSlate", Palette.StoneDark, 0.45f, 0.3f));
            ToyBuildingFactory.AddPart(stoneHat.transform, PrimitiveType.Cylinder, "Lamp", new Vector3(0f, 0.34f, 0.20f), new Vector3(0.11f, 0.06f, 0.11f), new Vector3(90f, 0f, 0f), Palette.GetLit("LampGlow", Palette.WindowWarm, 0.7f, 0.2f, null, Palette.WindowWarm * 0.8f));
            stoneHat.SetActive(false);
            rig.StonemasonHat = stoneHat;

            // Axe in right hand
            var axe = new GameObject("AxeObj");
            axe.transform.SetParent(rig.RightArm, false);
            axe.transform.localPosition = new Vector3(0f, -0.30f, 0.10f);
            ToyBuildingFactory.AddPart(axe.transform, PrimitiveType.Cylinder, "AxeHandle", new Vector3(0f, 0f, 0.18f), new Vector3(0.055f, 0.26f, 0.055f), new Vector3(90f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(axe.transform, PrimitiveType.Cube, "AxeBlade", new Vector3(0f, 0.06f, 0.40f), new Vector3(0.05f, 0.24f, 0.16f), Vector3.zero, steelMat);
            rig.AxeObj = axe;

            // Pickaxe in right hand
            var pick = new GameObject("PickaxeObj");
            pick.transform.SetParent(rig.RightArm, false);
            pick.transform.localPosition = new Vector3(0f, -0.30f, 0.10f);
            ToyBuildingFactory.AddPart(pick.transform, PrimitiveType.Cylinder, "PickHandle", new Vector3(0f, 0f, 0.18f), new Vector3(0.055f, 0.26f, 0.055f), new Vector3(90f, 0f, 0f), darkWoodMat);
            ToyBuildingFactory.AddPart(pick.transform, PrimitiveType.Cube, "PickHeadL", new Vector3(0f, 0.09f, 0.40f), new Vector3(0.05f, 0.20f, 0.08f), new Vector3(-20f, 0f, 0f), steelMat);
            ToyBuildingFactory.AddPart(pick.transform, PrimitiveType.Cube, "PickHeadR", new Vector3(0f, -0.09f, 0.40f), new Vector3(0.05f, 0.20f, 0.08f), new Vector3(20f, 0f, 0f), steelMat);
            pick.SetActive(false);
            rig.PickaxeObj = pick;
        }

        private static void BuildHunterKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat)
        {
            Material forestMat = Palette.GetLit("HunterGreen", Palette.FoliageDeep, 0.22f, 0f, "cloth");
            Material featherMat = Palette.GetLit("FeatherGold", Palette.AccentGold, 0.3f, 0f);
            // Pointed Robin-Hood style cap + feather + back quiver
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "CapBrim", new Vector3(0f, 0.30f, 0f), new Vector3(0.42f, 0.08f, 0.44f), new Vector3(-12f, 0f, 0f), forestMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "CapPeak", new Vector3(0f, 0.40f, -0.06f), new Vector3(0.22f, 0.22f, 0.34f), new Vector3(-28f, 0f, 0f), forestMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "Feather", new Vector3(0.14f, 0.42f, -0.08f), new Vector3(0.04f, 0.26f, 0.08f), new Vector3(-25f, 0f, -22f), featherMat);

            // Quiver + arrows on back
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, "Quiver", new Vector3(-0.08f, 0.28f, -0.20f), new Vector3(0.14f, 0.22f, 0.14f), new Vector3(0f, 0f, -20f), darkWoodMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Sphere, "Fletching1", new Vector3(-0.14f, 0.50f, -0.20f), Vector3.one * 0.06f, Vector3.zero, featherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Sphere, "Fletching2", new Vector3(-0.08f, 0.52f, -0.22f), Vector3.one * 0.06f, Vector3.zero, Palette.GetLit("FletchRed", Palette.TeamRedLight, 0.2f, 0f));

            // Curved wooden bow in left hand
            var bow = new GameObject("BowObj");
            bow.transform.SetParent(rig.LeftArm, false);
            bow.transform.localPosition = new Vector3(0f, -0.28f, 0.12f);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cube, "BowGrip", Vector3.zero, new Vector3(0.06f, 0.28f, 0.06f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cube, "BowLimbTop", new Vector3(0f, 0.22f, -0.06f), new Vector3(0.05f, 0.26f, 0.05f), new Vector3(-28f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cube, "BowLimbBot", new Vector3(0f, -0.22f, -0.06f), new Vector3(0.05f, 0.26f, 0.05f), new Vector3(28f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cylinder, "BowString", new Vector3(0f, 0f, -0.14f), new Vector3(0.015f, 0.34f, 0.015f), Vector3.zero, Palette.GetLit("BowString", Palette.PlasterCream, 0.2f, 0f));
            rig.BowObj = bow;
        }

        private static void BuildSoldierKit(ToyUnitRig rig, Color teamColor, Color teamLight, Material steelMat, Material goldMat, Material woodMat)
        {
            Material plumeMat = Palette.GetLit($"Plume_{teamColor}", teamLight, 0.3f, 0f);
            Material shieldMat = Palette.GetLit($"Shield_{teamColor}", teamColor, 0.35f, 0.1f, "cloth");

            // Kettle Helmet + Tall Plume
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "HelmDome", new Vector3(0f, 0.28f, 0f), new Vector3(0.42f, 0.28f, 0.42f), Vector3.zero, steelMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "HelmBrim", new Vector3(0f, 0.24f, 0f), new Vector3(0.52f, 0.03f, 0.52f), Vector3.zero, steelMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "Plume", new Vector3(0f, 0.48f, -0.06f), new Vector3(0.08f, 0.24f, 0.26f), new Vector3(-18f, 0f, 0f), plumeMat);

            // Kite Shield on Left Arm
            var shield = new GameObject("ShieldObj");
            shield.transform.SetParent(rig.LeftArm, false);
            shield.transform.localPosition = new Vector3(-0.08f, -0.18f, 0.10f);
            ToyBuildingFactory.AddPart(shield.transform, PrimitiveType.Cube, "ShieldBoard", Vector3.zero, new Vector3(0.08f, 0.46f, 0.36f), Vector3.zero, shieldMat);
            ToyBuildingFactory.AddPart(shield.transform, PrimitiveType.Sphere, "ShieldBoss", new Vector3(-0.05f, 0.02f, 0f), new Vector3(0.06f, 0.14f, 0.14f), Vector3.zero, goldMat);
            rig.ShieldObj = shield;

            // Broadsword in Right Hand
            var sword = new GameObject("SwordObj");
            sword.transform.SetParent(rig.RightArm, false);
            sword.transform.localPosition = new Vector3(0f, -0.28f, 0.10f);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Cylinder, "Hilt", Vector3.zero, new Vector3(0.05f, 0.09f, 0.05f), new Vector3(90f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Cube, "Crossguard", new Vector3(0f, 0f, 0.10f), new Vector3(0.22f, 0.06f, 0.06f), Vector3.zero, goldMat);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Cube, "Blade", new Vector3(0f, 0f, 0.36f), new Vector3(0.05f, 0.10f, 0.48f), Vector3.zero, steelMat);
            rig.SwordObj = sword;
        }

        private static void BuildFarmerKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat, Material leatherMat)
        {
            Material strawMat = Palette.GetLit("FarmerStrawHat", Palette.WheatGold, 0.20f, 0f, "cloth");
            Material apronMat = Palette.GetLit("FarmerApron", Palette.PlasterCream, 0.22f, 0f, "cloth");
            Material bandMat = Palette.GetLit("FarmerBand", teamColor, 0.25f, 0f);

            // Wide straw harvest hat + rustic linen overalls
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "StrawBrim", new Vector3(0f, 0.31f, 0f), new Vector3(0.62f, 0.03f, 0.62f), new Vector3(-6f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "StrawCrown", new Vector3(0f, 0.38f, -0.01f), new Vector3(0.34f, 0.09f, 0.34f), new Vector3(-6f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "StrawBand", new Vector3(0f, 0.34f, 0f), new Vector3(0.36f, 0.03f, 0.36f), new Vector3(-6f, 0f, 0f), bandMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "FarmerApron", new Vector3(0f, 0.18f, 0.18f), new Vector3(0.28f, 0.36f, 0.05f), Vector3.zero, apronMat);

            // Long harvest scythe in right hand
            var scythe = new GameObject("ScytheObj");
            scythe.transform.SetParent(rig.RightArm, false);
            scythe.transform.localPosition = new Vector3(0f, -0.28f, 0.08f);
            ToyBuildingFactory.AddPart(scythe.transform, PrimitiveType.Cylinder, "Snath", new Vector3(0f, 0.10f, 0.22f), new Vector3(0.05f, 0.48f, 0.05f), new Vector3(84f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(scythe.transform, PrimitiveType.Cube, "ScytheBlade", new Vector3(-0.18f, 0.16f, 0.64f), new Vector3(0.42f, 0.04f, 0.11f), new Vector3(0f, -18f, 0f), steelMat);
            rig.ScytheObj = scythe;
        }

        private static void BuildFishermanKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material leatherMat)
        {
            Material oilskinMat = Palette.GetLit("FishermanOilskin", Palette.FishermanOilskin, 0.34f, 0f, "cloth");
            Material stringMat = Palette.GetLit("FishingString", Palette.SailWhite, 0.2f, 0f);
            Material bobberMat = Palette.GetLit("FishingBobber", Palette.TeamRed, 0.45f, 0f);

            // Classic sloped sou'wester fisherman hat + back wicker creel basket
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "OilskinBrim", new Vector3(0f, 0.30f, -0.02f), new Vector3(0.50f, 0.03f, 0.54f), new Vector3(-12f, 0f, 0f), oilskinMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "OilskinCrown", new Vector3(0f, 0.33f, 0f), new Vector3(0.36f, 0.20f, 0.36f), Vector3.zero, oilskinMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "CreelBasket", new Vector3(0f, 0.24f, -0.22f), new Vector3(0.30f, 0.28f, 0.18f), Vector3.zero, woodMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "CreelLid", new Vector3(0f, 0.39f, -0.22f), new Vector3(0.32f, 0.06f, 0.20f), Vector3.zero, leatherMat);

            // Tapered bamboo fishing rod in right hand + toggleable line & red-and-white float bobber
            var rod = new GameObject("FishingRodObj");
            rod.transform.SetParent(rig.RightArm, false);
            rod.transform.localPosition = new Vector3(0f, -0.28f, 0.08f);
            ToyBuildingFactory.AddPart(rod.transform, PrimitiveType.Cylinder, "RodGrip", new Vector3(0f, 0.04f, 0.18f), new Vector3(0.055f, 0.20f, 0.055f), new Vector3(72f, 0f, 0f), darkWoodMat);
            ToyBuildingFactory.AddPart(rod.transform, PrimitiveType.Cylinder, "RodShaft", new Vector3(0f, 0.24f, 0.68f), new Vector3(0.032f, 0.56f, 0.032f), new Vector3(72f, 0f, 0f), woodMat);
            rig.FishingRodObj = rod;

            var line = new GameObject("FishingLineObj");
            line.transform.SetParent(rod.transform, false);
            line.transform.localPosition = new Vector3(0f, 0.42f, 1.22f);
            ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Cylinder, "Line", new Vector3(0f, -0.45f, 0f), new Vector3(0.015f, 0.46f, 0.015f), Vector3.zero, stringMat);
            ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Sphere, "BobberTop", new Vector3(0f, -0.90f, 0f), Vector3.one * 0.09f, Vector3.zero, bobberMat);
            line.SetActive(false);
            rig.FishingLineObj = line;
        }

        private static Transform CreateJoint(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }
    }
}
