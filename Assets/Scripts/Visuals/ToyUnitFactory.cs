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
    /// Constructs charming yet realistic medieval figurines with sculpted anatomy,
    /// tailored historical attire, hairstyles, headgear, armor, and authentic craft tools.
    /// Zero colliders are attached to visual mesh pieces.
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

            // Materials sourced cleanly from Palette
            Material tunicMat = Palette.GetLit($"Tunic_{faction}_{type}", teamColor, 0.24f, 0f, "cloth");
            Material sleeveMat = type == UnitType.Soldier
                ? Palette.GetLit("ChainmailSleeve", Palette.SteelDark, 0.56f, 0.72f, "chainmail")
                : (type == UnitType.Builder || type == UnitType.Farmer
                    ? Palette.GetLit("LinenSleeves", Palette.LinenUnbleached, 0.22f, 0f, "cloth")
                    : Palette.GetLit($"Trim_{faction}", teamLight, 0.26f, 0f, "cloth"));
            Material hoseMat = Palette.GetLit("WoolHose", Palette.ClothShadow, 0.22f, 0f, "cloth");
            Material bootMat = Palette.GetLit("TurnshoeBoot", Palette.LeatherDark, 0.26f, 0f, "leather");
            Material skinMat = Palette.GetLit(type == UnitType.Fisherman || type == UnitType.Hunter ? "SkinTan" : "SkinLight",
                type == UnitType.Fisherman || type == UnitType.Hunter ? Palette.SkinOlive : Palette.SkinLight, 0.28f, 0f);
            Material leatherMat = Palette.GetLit("LeatherTanned", Palette.LeatherTanned, 0.26f, 0f, "leather");
            Material woodMat = Palette.GetLit("ToolWood", Palette.OakPlankWarm, 0.28f, 0f, "wood");
            Material darkWoodMat = Palette.GetLit("DarkWood", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material steelMat = Palette.GetLit("SteelPolished", Palette.SteelPolished, 0.65f, 0.80f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.45f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("BrassGold", Palette.BronzeAged, 0.56f, 0.55f);
            Material eyeMat = Palette.GetLit("Eyes", Palette.EyeInk, 0.62f, 0f);
            Material eyeGlintMat = Palette.GetLit("EyeGlint", Palette.PureWhitePreserve, 0.70f, 0f);

            Color hairCol = GetHairColor(type);
            Material hairMat = Palette.GetLit($"Hair_{type}", hairCol, 0.22f, 0f, "cloth");

            // Sculpted Hose Legs + Cuffed Leather Turnshoe Boots touching y = 0.0
            Mesh legMesh = MedievalUnitMeshFactory.CreateUnitLegMesh();
            Mesh bootMesh = MedievalUnitMeshFactory.CreateMedievalBootMesh();

            rig.LeftLeg = CreateJoint(bodyPivot, "LeftLeg", new Vector3(-0.105f, 0.44f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftLeg, "LegHose", legMesh, Vector3.zero, Quaternion.identity, hoseMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftLeg, "TurnshoeBoot", bootMesh, Vector3.zero, Quaternion.identity, bootMat);

            rig.RightLeg = CreateJoint(bodyPivot, "RightLeg", new Vector3(0.105f, 0.44f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightLeg, "LegHose", legMesh, Vector3.zero, Quaternion.identity, hoseMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightLeg, "TurnshoeBoot", bootMesh, Vector3.zero, Quaternion.identity, bootMat);

            // Sculpted Flared Medieval Torso Tunic + Stitched Belt + Brass Buckle & Side Pouch
            rig.Torso = CreateJoint(bodyPivot, "Torso", new Vector3(0f, 0.44f, 0f));
            Mesh torsoMesh = MedievalUnitMeshFactory.CreateMedievalTorsoTunicMesh(true, type == UnitType.Soldier);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Tunic", torsoMesh, Vector3.zero, Quaternion.identity, tunicMat);

            Mesh beltMesh = MedievalUnitMeshFactory.CreateBeltMesh(type == UnitType.Soldier ? 0.172f : 0.160f, type == UnitType.Soldier ? 0.130f : 0.120f, 0.072f);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Belt", beltMesh, new Vector3(0f, 0.12f, 0f), Quaternion.identity, leatherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "Buckle", new Vector3(0f, 0.12f, type == UnitType.Soldier ? 0.132f : 0.122f), new Vector3(0.068f, 0.062f, 0.025f), Vector3.zero, goldMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "BeltPouch", new Vector3(0.145f, 0.07f, 0.05f), new Vector3(0.065f, 0.088f, 0.055f), new Vector3(0f, 16f, -8f), bootMat);

            // Sculpted Stylized Humanoid Head + Subtle Catchlight Eyes + Eyebrows + Ears + Hair
            rig.Head = CreateJoint(rig.Torso, "Head", new Vector3(0f, 0.50f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HeadMesh", MedievalUnitMeshFactory.CreateSculptedHeadMesh(), Vector3.zero, Quaternion.identity, skinMat);
            float hairScale = (type == UnitType.Builder || type == UnitType.Gatherer || type == UnitType.Fisherman || type == UnitType.Soldier) ? 0.90f : 0.97f;
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HairCap", MedievalUnitMeshFactory.CreateHairCapMesh((int)type % 3),
                Vector3.zero, Quaternion.identity, hairMat, new Vector3(hairScale, 0.96f, hairScale));

            // Ears
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EarL", new Vector3(-0.112f, 0.142f, -0.004f), new Vector3(0.028f, 0.050f, 0.036f), Vector3.zero, skinMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EarR", new Vector3(0.112f, 0.142f, -0.004f), new Vector3(0.028f, 0.050f, 0.036f), Vector3.zero, skinMat);

            // Expressive eyes + tiny white catchlights + gentle cheerful brows
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeL", new Vector3(-0.046f, 0.148f, 0.111f), new Vector3(0.033f, 0.039f, 0.024f), Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeR", new Vector3(0.046f, 0.148f, 0.111f), new Vector3(0.033f, 0.039f, 0.024f), Vector3.zero, eyeMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintL", new Vector3(-0.041f, 0.156f, 0.121f), Vector3.one * 0.011f, Vector3.zero, eyeGlintMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintR", new Vector3(0.051f, 0.156f, 0.121f), Vector3.one * 0.011f, Vector3.zero, eyeGlintMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "BrowL", new Vector3(-0.046f, 0.184f, 0.115f), new Vector3(0.040f, 0.011f, 0.016f), new Vector3(0f, 0f, -4f), hairMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "BrowR", new Vector3(0.046f, 0.184f, 0.115f), new Vector3(0.040f, 0.011f, 0.016f), new Vector3(0f, 0f, 4f), hairMat);

            if (type == UnitType.Gatherer || type == UnitType.Fisherman)
            {
                MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "Beard", MedievalUnitMeshFactory.CreateBeardMesh(), Vector3.zero, Quaternion.identity, hairMat);
            }

            // Sculpted Arms & Hands (tucked cleanly into torso shoulder sockets)
            Mesh armSleeve = MedievalUnitMeshFactory.CreateArmSleeveMesh();
            Mesh handMesh = MedievalUnitMeshFactory.CreateSculptedHandMesh();

            rig.LeftArm = CreateJoint(rig.Torso, "LeftArm", new Vector3(-0.198f, 0.398f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "Sleeve", armSleeve, Vector3.zero, Quaternion.identity, sleeveMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "Hand", handMesh, new Vector3(0f, -0.295f, 0.008f), Quaternion.identity, skinMat);

            rig.RightArm = CreateJoint(rig.Torso, "RightArm", new Vector3(0.198f, 0.398f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "Sleeve", armSleeve, Vector3.zero, Quaternion.identity, sleeveMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "Hand", handMesh, new Vector3(0f, -0.295f, 0.008f), Quaternion.identity, skinMat);

            // Carry anchor above front chest/arms
            rig.CarryAnchor = CreateJoint(rig.Torso, "CarryAnchor", new Vector3(0f, 0.34f, 0.27f));
            BuildCarriedCargoMeshes(rig, woodMat, darkWoodMat);

            // Unit-specific tailored medieval gear, headgear, and sculpted tools
            switch (type)
            {
                case UnitType.Carrier:
                    BuildCarrierKit(rig, teamColor, woodMat, darkWoodMat, leatherMat);
                    break;
                case UnitType.Builder:
                    BuildBuilderKit(rig, woodMat, darkWoodMat, steelMat, ironMat, leatherMat);
                    break;
                case UnitType.Gatherer:
                    BuildGathererKit(rig, teamColor, woodMat, darkWoodMat, steelMat, ironMat, leatherMat, goldMat);
                    break;
                case UnitType.Hunter:
                    BuildHunterKit(rig, woodMat, darkWoodMat, leatherMat, goldMat);
                    break;
                case UnitType.Soldier:
                    BuildSoldierKit(rig, teamColor, teamLight, steelMat, ironMat, goldMat, leatherMat);
                    break;
                case UnitType.Farmer:
                    BuildFarmerKit(rig, teamColor, woodMat, steelMat);
                    break;
                case UnitType.Fisherman:
                    BuildFishermanKit(rig, woodMat, darkWoodMat, leatherMat);
                    break;
            }

            return rig;
        }

        private static Color GetHairColor(UnitType type)
        {
            switch (type)
            {
                case UnitType.Gatherer: return Palette.HairAuburn;
                case UnitType.Hunter:
                case UnitType.Farmer: return Palette.HairBlonde;
                case UnitType.Fisherman: return Palette.HairSilver;
                case UnitType.Soldier: return Palette.HairDarkBrown;
                default: return Palette.HairChestnut;
            }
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

        // ---- Carried Cargo ----

        private static void BuildCarriedCargoMeshes(ToyUnitRig rig, Material woodMat, Material darkWoodMat)
        {
            Material barkMat = Palette.GetLit("CarryBark", Palette.BarkWarm, 0.20f, 0f, "bark");
            Material ropeMat = Palette.GetLit("CargoRope", Palette.StrawGold, 0.22f, 0f, "cloth");
            Material stoneMat = Palette.GetLit("CarryStone", Palette.GraniteLight, 0.24f, 0f, "stone");
            Material wickerMat = Palette.GetLit("CarryWicker", Palette.OakPlankWarm, 0.24f, 0f, "wicker");

            // Lashed triple oak log bundle
            var log = new GameObject("CarriedLog");
            log.transform.SetParent(rig.CarryAnchor, false);
            Mesh smallLog = MedievalUnitMeshFactory.CreateRoughLogMesh(0.068f, 0.54f, 8);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogA", smallLog, new Vector3(0f, -0.04f, -0.05f), Quaternion.Euler(0f, 0f, 90f), barkMat);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogB", smallLog, new Vector3(0f, -0.04f, 0.05f), Quaternion.Euler(0f, 0f, 90f), darkWoodMat);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogC", smallLog, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 0f, 90f), barkMat);
            ToyBuildingFactory.AddPart(log.transform, PrimitiveType.Cylinder, "CordL", new Vector3(-0.14f, 0f, 0f), new Vector3(0.22f, 0.03f, 0.22f), new Vector3(0f, 0f, 90f), ropeMat);
            ToyBuildingFactory.AddPart(log.transform, PrimitiveType.Cylinder, "CordR", new Vector3(0.14f, 0f, 0f), new Vector3(0.22f, 0.03f, 0.22f), new Vector3(0f, 0f, 90f), ropeMat);
            log.SetActive(false);
            rig.CarriedLog = log;

            // Beveled Chiseled Ashlar Granite Block
            var stone = new GameObject("CarriedStone");
            stone.transform.SetParent(rig.CarryAnchor, false);
            MedievalBuildingMeshFactory.CreateMeshObject(stone.transform, "StoneBlock",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.32f, 0.24f, 0.28f, 0.035f),
                Vector3.zero, Quaternion.Euler(10f, 18f, 4f), stoneMat);
            stone.SetActive(false);
            rig.CarriedStone = stone;

            // Wicker provision basket with roast & bread loaf
            var food = new GameObject("CarriedFood");
            food.transform.SetParent(rig.CarryAnchor, false);
            MedievalUnitMeshFactory.CreateMeshObject(food.transform, "ProvisionBasket",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.12f, 0.16f, 0.20f),
                Vector3.zero, Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Sphere, "Roast", new Vector3(-0.04f, 0.10f, 0f), new Vector3(0.18f, 0.12f, 0.15f), Vector3.zero, Palette.GetLit("Meat", Palette.MeatCoral, 0.32f, 0f));
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Sphere, "BreadLoaf", new Vector3(0.06f, 0.09f, 0.03f), new Vector3(0.13f, 0.09f, 0.11f), Vector3.zero, woodMat);
            food.SetActive(false);
            rig.CarriedFood = food;

            // Tied Hourglass Golden Wheat Sheaf for Farmers
            var wheat = new GameObject("CarriedWheat");
            wheat.transform.SetParent(rig.CarryAnchor, false);
            MedievalBuildingMeshFactory.CreateMeshObject(wheat.transform, "WheatSheaf",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.14f, 0.44f),
                Vector3.zero, Quaternion.Euler(0f, 0f, 90f), Palette.GetLit("CarryWheat", Palette.WheatGold, 0.22f, 0f, "thatch"));
            wheat.SetActive(false);
            rig.CarriedWheat = wheat;

            // Glistening River Trout for Fishermen
            var fish = new GameObject("CarriedFish");
            fish.transform.SetParent(rig.CarryAnchor, false);
            ToyTerrainMeshFactory.CreateMeshObject(fish.transform, "FishBody", ToyTerrainMeshFactory.CreateFishBodyMesh(0.46f, 0.16f, 0.11f), Vector3.zero, Quaternion.Euler(0f, 90f, 0f), Palette.GetLit("CarryFish", Palette.FishSilverBlue, 0.58f, 0.12f));
            ToyTerrainMeshFactory.CreateMeshObject(fish.transform, "FishTail", ToyTerrainMeshFactory.CreateFishTailFinMesh(0.14f), new Vector3(-0.22f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), Palette.GetLit("CarryFishFin", Palette.FishCoralFin, 0.34f, 0f));
            fish.SetActive(false);
            rig.CarriedFish = fish;
        }

        // ---- Unit Kits ----

        private static void BuildCarrierKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material leatherMat)
        {
            Material hoodMat = Palette.GetLit($"CarrierHood_{teamColor}", teamColor, 0.24f, 0f, "cloth");
            Material capeMat = Palette.GetLit("CarrierCape", Palette.LinenUnbleached, 0.24f, 0f, "cloth");
            Material wickerMat = Palette.GetLit("PackBasketWicker", Palette.StrawGold, 0.22f, 0f, "wicker");

            // Draped shoulder capelet & tailored cloth hood sized cleanly over hair
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "ShoulderCape", MedievalUnitMeshFactory.CreateShoulderCloakMesh(0.28f), Vector3.zero, Quaternion.identity, capeMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "CarrierHood", MedievalUnitMeshFactory.CreateMedievalHoodMesh(),
                new Vector3(0f, 0.005f, 0.008f), Quaternion.identity, hoodMat, new Vector3(1.07f, 1.04f, 1.07f));

            // Woven Wicker Back Pack-Basket & Wooden Frame Struts
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "PackBasket",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.11f, 0.15f, 0.34f),
                new Vector3(0f, 0.25f, -0.19f), Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackRimL", new Vector3(-0.08f, 0.24f, -0.13f), new Vector3(0.035f, 0.34f, 0.04f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackRimR", new Vector3(0.08f, 0.24f, -0.13f), new Vector3(0.035f, 0.34f, 0.04f), Vector3.zero, leatherMat);
        }

        private static void BuildBuilderKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material steelMat, Material ironMat, Material leatherMat)
        {
            Material coifMat = Palette.GetLit("CarpenterCoif", Palette.LinenUnbleached, 0.22f, 0f, "cloth");
            Material ochreTrim = Palette.GetLit("BuilderCapTrim", Palette.WoolOchre, 0.24f, 0f, "cloth");

            // Medieval Craftsman Cap (ochre cuff band + linen crown) + Heavy Contoured Leather Carpenter Apron
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "LinenCoif", MedievalUnitMeshFactory.CreateMedievalHoodMesh(),
                new Vector3(0f, 0.01f, 0.012f), Quaternion.identity, coifMat, new Vector3(1.07f, 1.03f, 1.06f));
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "CoifBand", new Vector3(0f, 0.21f, 0.0f), new Vector3(0.26f, 0.025f, 0.27f), new Vector3(-6f, 0f, 0f), ochreTrim);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "LeatherApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, leatherMat);

            // Forged Iron Claw/Carpenter Hammer in Right Hand
            var hammer = new GameObject("HammerObj");
            hammer.transform.SetParent(rig.RightArm, false);
            hammer.transform.localPosition = new Vector3(0f, -0.30f, 0.06f);
            MedievalUnitMeshFactory.CreateMeshObject(hammer.transform, "Haft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.32f, 0.018f), Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(hammer.transform, PrimitiveType.Cube, "HammerHead", new Vector3(0f, 0.03f, 0.30f), new Vector3(0.075f, 0.16f, 0.085f), Vector3.zero, ironMat);
            rig.HammerObj = hammer;

            // Wooden Bow Saw in Right Hand (toggled during build)
            var saw = new GameObject("SawObj");
            saw.transform.SetParent(rig.RightArm, false);
            saw.transform.localPosition = new Vector3(0f, -0.30f, 0.08f);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStileNear", new Vector3(0f, 0.06f, 0.04f), new Vector3(0.04f, 0.22f, 0.05f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStileFar", new Vector3(0f, 0.06f, 0.44f), new Vector3(0.04f, 0.22f, 0.05f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStretch", new Vector3(0f, 0.14f, 0.24f), new Vector3(0.035f, 0.045f, 0.44f), Vector3.zero, woodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawBlade", new Vector3(0f, -0.02f, 0.24f), new Vector3(0.014f, 0.065f, 0.42f), Vector3.zero, steelMat);
            saw.SetActive(false);
            rig.SawObj = saw;
        }

        private static void BuildGathererKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat, Material ironMat, Material leatherMat, Material goldMat)
        {
            // Heavy Leather Worker Apron
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "WorkApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, leatherMat);

            // Woodcutter Warm Wool Medieval Hood fitted cleanly over hair
            var woodHat = new GameObject("WoodcutterHat");
            woodHat.transform.SetParent(rig.Head, false);
            Material hoodBurgundy = Palette.GetLit("WoodcutterHood", Palette.WoolBurgundy, 0.22f, 0f, "cloth");
            MedievalUnitMeshFactory.CreateMeshObject(woodHat.transform, "WoolHood", MedievalUnitMeshFactory.CreateMedievalHoodMesh(),
                new Vector3(0f, 0.005f, 0.008f), Quaternion.identity, hoodBurgundy, new Vector3(1.07f, 1.04f, 1.07f));
            rig.WoodcutterHat = woodHat;

            // Stonemason Riveted Iron & Leather Quarry Skullcap + Brass Forehead Badge
            var stoneHat = new GameObject("StonemasonHat");
            stoneHat.transform.SetParent(rig.Head, false);
            MedievalUnitMeshFactory.CreateMeshObject(stoneHat.transform, "QuarryHelm", MedievalUnitMeshFactory.CreateKettleHelmetMesh(),
                Vector3.zero, Quaternion.identity, ironMat, new Vector3(0.92f, 0.96f, 0.90f));
            ToyBuildingFactory.AddPart(stoneHat.transform, PrimitiveType.Cylinder, "MasonEmblem", new Vector3(0f, 0.24f, 0.135f), new Vector3(0.06f, 0.02f, 0.06f), new Vector3(90f, 0f, 0f), goldMat);
            stoneHat.SetActive(false);
            rig.StonemasonHat = stoneHat;

            // Sculpted Bearded Woodcutter's Felling Axe in Right Hand
            var axe = new GameObject("AxeObj");
            axe.transform.SetParent(rig.RightArm, false);
            axe.transform.localPosition = new Vector3(0f, -0.30f, 0.06f);
            MedievalUnitMeshFactory.CreateMeshObject(axe.transform, "AxeHaft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.46f, 0.020f), Vector3.zero, Quaternion.identity, woodMat);
            MedievalUnitMeshFactory.CreateMeshObject(axe.transform, "BeardedAxeBlade", MedievalUnitMeshFactory.CreateBeardedAxeBladeMesh(), new Vector3(0f, 0.02f, 0.41f), Quaternion.identity, steelMat);
            rig.AxeObj = axe;

            // Forged Twin-Curved Quarry Pickaxe in Right Hand
            var pick = new GameObject("PickaxeObj");
            pick.transform.SetParent(rig.RightArm, false);
            pick.transform.localPosition = new Vector3(0f, -0.30f, 0.06f);
            MedievalUnitMeshFactory.CreateMeshObject(pick.transform, "PickHaft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.46f, 0.020f), Vector3.zero, Quaternion.identity, darkWoodMat);
            MedievalUnitMeshFactory.CreateMeshObject(pick.transform, "PickHead", MedievalUnitMeshFactory.CreatePickaxeHeadMesh(), new Vector3(0f, 0f, 0.42f), Quaternion.identity, ironMat);
            pick.SetActive(false);
            rig.PickaxeObj = pick;
        }

        private static void BuildHunterKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material leatherMat, Material goldMat)
        {
            Material forestMat = Palette.GetLit("HunterWool", Palette.WoolForest, 0.22f, 0f, "cloth");
            Material featherMat = Palette.GetLit("FeatherGold", Palette.AccentGold, 0.30f, 0f);
            Material fletchMat = Palette.GetLit("FletchRed", Palette.TeamRedLight, 0.22f, 0f);

            // Forest Capelet + Classic Turned-Brim Bycocket Hat with Curved Feather
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "RangerCloak", MedievalUnitMeshFactory.CreateShoulderCloakMesh(0.42f), Vector3.zero, Quaternion.identity, forestMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "BycocketHat", MedievalUnitMeshFactory.CreateBycocketHatMesh(), Vector3.zero, Quaternion.identity, forestMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HatFeather", MedievalUnitMeshFactory.CreateSweepingPlumeMesh(0.18f, 0.10f),
                new Vector3(0.09f, 0.25f, -0.02f), Quaternion.Euler(14f, 18f, -18f), featherMat);

            // Leather Quiver + Three Arrows Strapped Diagonal Across Back
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, "Quiver", new Vector3(-0.08f, 0.26f, -0.17f), new Vector3(0.10f, 0.20f, 0.10f), new Vector3(0f, 0f, -22f), leatherMat);
            for (int a = 0; a < 3; a++)
            {
                ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, $"ArrowShaft_{a}", new Vector3(-0.14f + a * 0.03f, 0.45f, -0.17f + (a % 2) * 0.02f), new Vector3(0.016f, 0.11f, 0.016f), new Vector3(0f, 0f, -22f), woodMat);
                ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, $"Fletch_{a}", new Vector3(-0.17f + a * 0.03f, 0.53f, -0.17f + (a % 2) * 0.02f), new Vector3(0.042f, 0.06f, 0.012f), new Vector3(0f, 0f, -22f), a == 1 ? fletchMat : featherMat);
            }

            // Sculpted Double-Curved Yew Recurve Bow + Bowstring in Left Hand
            var bow = new GameObject("BowObj");
            bow.transform.SetParent(rig.LeftArm, false);
            bow.transform.localPosition = new Vector3(0f, -0.29f, 0.09f);
            MedievalUnitMeshFactory.CreateMeshObject(bow.transform, "RecurveStave", MedievalUnitMeshFactory.CreateRecurveBowMesh(), Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cube, "GripWrap", Vector3.zero, new Vector3(0.05f, 0.12f, 0.055f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cylinder, "BowString", new Vector3(0f, 0f, -0.15f), new Vector3(0.012f, 0.44f, 0.012f), Vector3.zero, Palette.GetLit("BowString", Palette.PlasterCream, 0.2f, 0f));
            rig.BowObj = bow;
        }

        private static void BuildSoldierKit(ToyUnitRig rig, Color teamColor, Color teamLight, Material steelMat, Material ironMat, Material goldMat, Material leatherMat)
        {
            Material plumeMat = Palette.GetLit($"Plume_{teamColor}", teamLight, 0.28f, 0f, "cloth");
            Material shieldMat = Palette.GetLit($"Shield_{teamColor}", teamColor, 0.34f, 0.10f, "cloth");

            // Steel Breastplate Cuirass & Layered Shoulder Pauldrons
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Breastplate", MedievalUnitMeshFactory.CreateBreastplateMesh(), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "PauldronL", MedievalUnitMeshFactory.CreateShoulderPauldronMesh(true), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "PauldronR", MedievalUnitMeshFactory.CreateShoulderPauldronMesh(false), Vector3.zero, Quaternion.identity, steelMat);

            // Polished Steel Kettle Helmet + Riveted Rim + Sweeping Team Horsehair Plume
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "KettleHelm", MedievalUnitMeshFactory.CreateKettleHelmetMesh(), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HelmPlume", MedievalUnitMeshFactory.CreateSweepingPlumeMesh(0.24f, 0.15f),
                new Vector3(0f, 0.33f, 0f), Quaternion.identity, plumeMat);

            // Bowed Medieval Heater Shield on Left Arm with Brass Boss
            var shield = new GameObject("ShieldObj");
            shield.transform.SetParent(rig.LeftArm, false);
            shield.transform.localPosition = new Vector3(-0.085f, -0.18f, 0.07f);
            MedievalBuildingMeshFactory.CreateMeshObject(shield.transform, "HeaterShield",
                MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.36f, 0.46f, 0.055f),
                Vector3.zero, Quaternion.Euler(0f, 90f, 0f), shieldMat);
            ToyBuildingFactory.AddPart(shield.transform, PrimitiveType.Sphere, "ShieldBoss", new Vector3(-0.06f, 0.04f, 0f), new Vector3(0.045f, 0.11f, 0.11f), Vector3.zero, goldMat);
            rig.ShieldObj = shield;

            // Diamond-Section Medieval Arming Broadsword in Right Hand
            var sword = new GameObject("SwordObj");
            sword.transform.SetParent(rig.RightArm, false);
            sword.transform.localPosition = new Vector3(0f, -0.295f, 0.07f);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Cylinder, "LeatherGrip", new Vector3(0f, 0f, -0.02f), new Vector3(0.036f, 0.085f, 0.036f), new Vector3(90f, 0f, 0f), leatherMat);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Sphere, "WheelPommel", new Vector3(0f, 0f, -0.105f), new Vector3(0.065f, 0.055f, 0.055f), Vector3.zero, goldMat);
            ToyBuildingFactory.AddPart(sword.transform, PrimitiveType.Cube, "Crossguard", new Vector3(0f, 0f, 0.065f), new Vector3(0.20f, 0.032f, 0.038f), Vector3.zero, goldMat);
            MedievalUnitMeshFactory.CreateMeshObject(sword.transform, "SwordBlade",
                MedievalUnitMeshFactory.CreateArmingSwordBladeMesh(0.50f, 0.036f, 0.017f),
                new Vector3(0f, 0f, 0.08f), Quaternion.identity, steelMat);
            rig.SwordObj = sword;
        }

        private static void BuildFarmerKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material steelMat)
        {
            Material strawMat = Palette.GetLit("FarmerStrawHat", Palette.ThatchGolden, 0.20f, 0f, "thatch");
            Material apronMat = Palette.GetLit("FarmerApron", Palette.LinenUnbleached, 0.22f, 0f, "cloth");
            Material bandMat = Palette.GetLit("FarmerBand", teamColor, 0.25f, 0f, "cloth");

            // Organic Drooping Straw Harvest Hat + Team Hatband + Linen Apron
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "StrawHat",
                MedievalUnitMeshFactory.CreateStrawHarvestHatMesh(0.25f, 0.13f),
                new Vector3(0f, 0.21f, -0.01f), Quaternion.Euler(-6f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "StrawRibbon", new Vector3(0f, 0.245f, -0.01f), new Vector3(0.235f, 0.018f, 0.235f), new Vector3(-6f, 0f, 0f), bandMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "FarmerApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, apronMat);

            // Long Curved-Snath Harvest Scythe with Sculpted Crescent Steel Blade
            var scythe = new GameObject("ScytheObj");
            scythe.transform.SetParent(rig.RightArm, false);
            scythe.transform.localPosition = new Vector3(0f, -0.295f, 0.06f);
            MedievalUnitMeshFactory.CreateMeshObject(scythe.transform, "Snath",
                MedievalUnitMeshFactory.CreateShapedHaftMesh(0.76f, 0.018f),
                new Vector3(0f, -0.02f, -0.10f), Quaternion.Euler(-10f, 0f, 0f), woodMat);
            ToyBuildingFactory.AddPart(scythe.transform, PrimitiveType.Cylinder, "NibGrip", new Vector3(-0.04f, 0.04f, 0.14f), new Vector3(0.022f, 0.048f, 0.022f), new Vector3(0f, 0f, 90f), woodMat);
            MedievalUnitMeshFactory.CreateMeshObject(scythe.transform, "ScytheBlade",
                MedievalUnitMeshFactory.CreateScytheBladeMesh(),
                new Vector3(0f, 0.11f, 0.64f), Quaternion.identity, steelMat);
            rig.ScytheObj = scythe;
        }

        private static void BuildFishermanKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material leatherMat)
        {
            Material oilskinMat = Palette.GetLit("FishermanOilskin", Palette.FishermanOilskin, 0.34f, 0f, "leather");
            Material wickerMat = Palette.GetLit("CreelWicker", Palette.StrawGold, 0.22f, 0f, "wicker");
            Material stringMat = Palette.GetLit("FishingString", Palette.SailWhite, 0.2f, 0f);
            Material bobberMat = Palette.GetLit("FishingBobber", Palette.TeamRed, 0.45f, 0f);

            // Sloped Medieval Oilskin Sou'wester Hat + Wicker Fish Creel Basket on Back
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "OilskinHat", MedievalUnitMeshFactory.CreateAnglerOilskinHatMesh(),
                Vector3.zero, Quaternion.identity, oilskinMat, new Vector3(1.08f, 1.05f, 1.08f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "FishCreel",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.11f, 0.13f, 0.24f),
                new Vector3(0f, 0.22f, -0.18f), Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "CreelLid", new Vector3(0f, 0.35f, -0.18f), new Vector3(0.24f, 0.04f, 0.22f), Vector3.zero, leatherMat);

            // Tapered Hazelwood Fishing Rod + Line & Cork/Red Bobber
            var rod = new GameObject("FishingRodObj");
            rod.transform.SetParent(rig.RightArm, false);
            rod.transform.localPosition = new Vector3(0f, -0.295f, 0.06f);
            MedievalUnitMeshFactory.CreateMeshObject(rod.transform, "RodShaft",
                MedievalUnitMeshFactory.CreateFishingRodMesh(),
                Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(rod.transform, PrimitiveType.Cylinder, "RodGrip", new Vector3(0f, 0.02f, 0.06f), new Vector3(0.044f, 0.09f, 0.044f), new Vector3(72f, 0f, 0f), darkWoodMat);
            rig.FishingRodObj = rod;

            var line = new GameObject("FishingLineObj");
            line.transform.SetParent(rod.transform, false);
            line.transform.localPosition = new Vector3(0f, 0.42f, 1.22f);
            ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Cylinder, "Line", new Vector3(0f, -0.45f, 0f), new Vector3(0.012f, 0.46f, 0.012f), Vector3.zero, stringMat);
            ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Sphere, "BobberTop", new Vector3(0f, -0.90f, 0f), Vector3.one * 0.085f, Vector3.zero, bobberMat);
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
