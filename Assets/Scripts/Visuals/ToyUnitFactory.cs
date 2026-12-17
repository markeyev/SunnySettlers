using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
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
        public GameObject SpyglassObj;
        public GameObject WalkingStaffObj;

        public GameObject WoodcutterHat;
        public GameObject StonemasonHat;

        public GameObject CarriedLog;
        public GameObject CarriedStone;
        public GameObject CarriedFood;
        public GameObject CarriedWheat;
        public GameObject CarriedFish;

        public UnitGender Gender = UnitGender.Male;
        public int LookVariantIndex = -1;
    }

    /// <summary>
    /// Constructs charming, cute-yet-realistic medieval figurines with warm expressive faces,
    /// natural curved limbs, draped cloth cowls, grounded medieval fabrics, heraldic livery, and authentic gear.
    /// Zero colliders are attached to visual mesh pieces.
    /// </summary>
    public static class ToyUnitFactory
    {
        public static ToyUnitRig Build(UnitType type, Faction faction, Transform parent)
        {
            return Build(type, faction, parent, true, true, null, -1);
        }

        public static ToyUnitRig Build(UnitType type, Faction faction, Transform parent, bool preferPrefab, bool combineJoints, UnitGender? gender = null, int lookIndex = -1)
        {
            if (preferPrefab)
            {
                GameObject prefab = Resources.Load<GameObject>($"Prefabs/Units/{type}");
                if (prefab != null)
                {
                    GameObject instance = Object.Instantiate(prefab, parent, false);
                    instance.name = $"ToyRig_{type}_{faction}";
                    var visualPrefab = instance.GetComponent<UnitVisualPrefab>();
                    if (visualPrefab != null)
                    {
                        visualPrefab.StripChildColliders();
                        visualPrefab.ApplyFaction(faction);
                        visualPrefab.ApplyAppearance(gender, lookIndex);
                        ToyUnitRig prefabRig = visualPrefab.ToUnitRig();
                        prefabRig.Gender = visualPrefab.ActiveGender;
                        prefabRig.LookVariantIndex = visualPrefab.ActiveLookIndex;
                        if (combineJoints)
                        {
                            CombineRigJoints(prefabRig);
                        }
                        return prefabRig;
                    }

                    Object.DestroyImmediate(instance);
                }
            }

            var rig = new ToyUnitRig();
            var root = new GameObject($"ToyRig_{type}_{faction}");
            root.transform.SetParent(parent, false);
            rig.Root = root.transform;

            var bodyPivot = new GameObject("BodyPivot").transform;
            bodyPivot.SetParent(root.transform, false);
            rig.BodyPivot = bodyPivot;

            // Grounded royal medieval heraldry + authentic natural linen, wool, leather & steel fabrics
            Color heraldic = Palette.GetHeraldicColor(faction);
            Color heraldicLight = Palette.GetHeraldicColor(faction, true);

            Color tunicBaseColor = GetTunicBaseColor(type, heraldic);
            Color sleeveBaseColor = GetSleeveBaseColor(type, heraldicLight);
            Color cowlColor = GetCowlColor(type, heraldic, heraldicLight);

            Material tunicMat = Palette.GetLit($"Tunic_{faction}_{type}", tunicBaseColor, 0.22f, 0f, "cloth");
            Material sleeveMat = type == UnitType.Soldier
                ? Palette.GetLit("ChainmailSleeve", Palette.SteelDark, 0.54f, 0.72f, "chainmail")
                : Palette.GetLit($"Sleeve_{faction}_{type}", sleeveBaseColor, 0.22f, 0f, "cloth");
            Material cowlMat = type == UnitType.Soldier
                ? Palette.GetLit("SoldierCollarMail", Palette.SteelDark, 0.56f, 0.74f, "chainmail")
                : Palette.GetLit($"Cowl_{faction}_{type}", cowlColor, 0.22f, 0f, "cloth");
            Material hoseMat = Palette.GetLit("WoolHose", Palette.WoolBrown, 0.20f, 0f, "cloth");
            Material bootMat = Palette.GetLit("TurnshoeBoot", Palette.LeatherDark, 0.26f, 0f, "leather");
            Material skinMat = Palette.GetLit(type == UnitType.Fisherman || type == UnitType.Hunter ? "SkinTan" : "SkinLight",
                type == UnitType.Fisherman || type == UnitType.Hunter ? Palette.SkinOlive : Palette.SkinLight, 0.26f, 0f);
            Material leatherMat = Palette.GetLit("LeatherTanned", Palette.LeatherTanned, 0.24f, 0f, "leather");
            Material woodMat = Palette.GetLit("ToolWood", Palette.OakPlankWarm, 0.26f, 0f, "wood");
            Material darkWoodMat = Palette.GetLit("DarkWood", Palette.OakBeamDark, 0.24f, 0f, "timber_beam");
            Material steelMat = Palette.GetLit("SteelPolished", Palette.SteelPolished, 0.64f, 0.78f);
            Material ironMat = Palette.GetLit("IronForged", Palette.IronForged, 0.44f, 0.65f, "wrought_iron");
            Material goldMat = Palette.GetLit("BrassGold", Palette.BronzeAged, 0.56f, 0.55f);
            Material eyeMat = Palette.GetLit("WarmEyes", Palette.WarmEyeBrown, 0.64f, 0f);
            Material eyeGlintMat = Palette.GetLit("EyeGlint", Palette.PureWhitePreserve, 0.72f, 0f);
            Material smileMat = Palette.GetLit("SmileWarm", Palette.SmileWarm, 0.28f, 0f);

            Color hairCol = GetHairColor(type);
            Material hairMat = Palette.GetLit($"Hair_{type}", hairCol, 0.22f, 0f, "cloth");

            // Tapered Wool Hose Legs + Rounded Medieval Leather Turnshoe Boots resting at y=0.0
            Mesh legMesh = MedievalUnitMeshFactory.CreateUnitLegMesh();
            Mesh bootMesh = MedievalUnitMeshFactory.CreateMedievalBootMesh();

            rig.LeftLeg = CreateJoint(bodyPivot, "LeftLeg", new Vector3(-0.105f, 0.44f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftLeg, "LegHose", legMesh, Vector3.zero, Quaternion.identity, hoseMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftLeg, "TurnshoeBoot", bootMesh, Vector3.zero, Quaternion.identity, bootMat);

            rig.RightLeg = CreateJoint(bodyPivot, "RightLeg", new Vector3(0.105f, 0.44f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightLeg, "LegHose", legMesh, Vector3.zero, Quaternion.identity, hoseMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightLeg, "TurnshoeBoot", bootMesh, Vector3.zero, Quaternion.identity, bootMat);

            // Sculpted Belted Medieval Torso + Tailored Neck Scarf (omit cowl on armored Knight so steel breastplate shines clean)
            rig.Torso = CreateJoint(bodyPivot, "Torso", new Vector3(0f, 0.44f, 0f));
            Mesh torsoMesh = MedievalUnitMeshFactory.CreateMedievalTorsoTunicMesh(true, type == UnitType.Soldier);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Tunic", torsoMesh, Vector3.zero, Quaternion.identity, tunicMat);
            if (type != UnitType.Soldier)
            {
                MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "NeckCowl", MedievalUnitMeshFactory.CreateNeckCowlCollarMesh(), Vector3.zero, Quaternion.identity, cowlMat);
            }
            else
            {
                MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "KnightGorget", MedievalUnitMeshFactory.CreateNeckCowlCollarMesh(),
                    new Vector3(0f, 0.03f, 0f), Quaternion.identity, steelMat, new Vector3(0.92f, 0.92f, 0.92f));
            }

            Mesh beltMesh = MedievalUnitMeshFactory.CreateBeltMesh(type == UnitType.Soldier ? 0.172f : 0.160f, type == UnitType.Soldier ? 0.130f : 0.120f, 0.072f);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Belt", beltMesh, new Vector3(0f, 0.12f, 0f), Quaternion.identity, leatherMat);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "Buckle", new Vector3(0f, 0.12f, type == UnitType.Soldier ? 0.132f : 0.122f), new Vector3(0.066f, 0.060f, 0.024f), Vector3.zero, goldMat), ShadowCastingMode.Off, false);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "BeltPouch", new Vector3(0.145f, 0.07f, 0.05f), new Vector3(0.062f, 0.084f, 0.052f), new Vector3(0f, 16f, -8f), bootMat);

            // Warm Charming Medieval Head + Framed Hair + Expressive Dual-Catchlight Eyes + Smile / Beard
            rig.Head = CreateJoint(rig.Torso, "Head", new Vector3(0f, 0.50f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HeadMesh", MedievalUnitMeshFactory.CreateSculptedHeadMesh(), Vector3.zero, Quaternion.identity, skinMat);
            float hairScale = (type == UnitType.Gatherer || type == UnitType.Fisherman || type == UnitType.Soldier) ? 0.90f : 0.96f;
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HairCap", MedievalUnitMeshFactory.CreateHairCapMesh((int)type % 3),
                Vector3.zero, Quaternion.identity, hairMat, new Vector3(hairScale, 0.96f, hairScale));

            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EarL", new Vector3(-0.114f, 0.142f, -0.004f), new Vector3(0.026f, 0.048f, 0.034f), Vector3.zero, skinMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EarR", new Vector3(0.114f, 0.142f, -0.004f), new Vector3(0.026f, 0.048f, 0.034f), Vector3.zero, skinMat), ShadowCastingMode.Off, false);

            // Expressive warm-brown eyes + dual sparkle glints + soft brows
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeL", new Vector3(-0.043f, 0.145f, 0.114f), new Vector3(0.039f, 0.045f, 0.024f), Vector3.zero, eyeMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "EyeR", new Vector3(0.043f, 0.145f, 0.114f), new Vector3(0.039f, 0.045f, 0.024f), Vector3.zero, eyeMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintL_Hi", new Vector3(-0.038f, 0.155f, 0.125f), Vector3.one * 0.013f, Vector3.zero, eyeGlintMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintR_Hi", new Vector3(0.048f, 0.155f, 0.125f), Vector3.one * 0.013f, Vector3.zero, eyeGlintMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintL_Lo", new Vector3(-0.049f, 0.138f, 0.123f), Vector3.one * 0.007f, Vector3.zero, eyeGlintMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Sphere, "GlintR_Lo", new Vector3(0.037f, 0.138f, 0.123f), Vector3.one * 0.007f, Vector3.zero, eyeGlintMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "BrowL", new Vector3(-0.043f, 0.184f, 0.117f), new Vector3(0.036f, 0.009f, 0.014f), new Vector3(0f, 0f, -4f), hairMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cube, "BrowR", new Vector3(0.043f, 0.184f, 0.117f), new Vector3(0.036f, 0.009f, 0.014f), new Vector3(0f, 0f, 4f), hairMat), ShadowCastingMode.Off, false);

            if (type == UnitType.Gatherer || type == UnitType.Fisherman)
            {
                MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "Beard", MedievalUnitMeshFactory.CreateBeardMesh(), Vector3.zero, Quaternion.identity, hairMat);
            }
            else
            {
                GameObject smile = MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "WarmSmile", MedievalUnitMeshFactory.CreateSmileMesh(), Vector3.zero, Quaternion.identity, smileMat);
                ProceduralMeshCombiner.SetShadowMode(smile, ShadowCastingMode.Off, false);
            }

            // Naturally Curved Arms & Sculpted Hands nestled cleanly at shoulders
            Mesh handMesh = MedievalUnitMeshFactory.CreateSculptedHandMesh();
            rig.LeftArm = CreateJoint(rig.Torso, "LeftArm", new Vector3(-0.200f, 0.398f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "Sleeve", MedievalUnitMeshFactory.CreateArmSleeveMesh(true), Vector3.zero, Quaternion.identity, sleeveMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "Hand", handMesh, new Vector3(0f, -0.295f, 0.032f), Quaternion.identity, skinMat);

            rig.RightArm = CreateJoint(rig.Torso, "RightArm", new Vector3(0.200f, 0.398f, 0f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "Sleeve", MedievalUnitMeshFactory.CreateArmSleeveMesh(false), Vector3.zero, Quaternion.identity, sleeveMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "Hand", handMesh, new Vector3(0f, -0.295f, 0.032f), Quaternion.identity, skinMat);

            // Carry anchor above front chest/arms
            rig.CarryAnchor = CreateJoint(rig.Torso, "CarryAnchor", new Vector3(0f, 0.34f, 0.27f));
            BuildCarriedCargoMeshes(rig, woodMat, darkWoodMat);

            // Unit-specific medieval gear, headgear, and sculpted tools
            switch (type)
            {
                case UnitType.Carrier:
                    BuildCarrierKit(rig, heraldic, woodMat, darkWoodMat, leatherMat);
                    break;
                case UnitType.Builder:
                    BuildBuilderKit(rig, heraldic, woodMat, darkWoodMat, steelMat, ironMat, leatherMat);
                    break;
                case UnitType.Gatherer:
                    BuildGathererKit(rig, heraldic, woodMat, darkWoodMat, steelMat, ironMat, leatherMat, goldMat);
                    break;
                case UnitType.Hunter:
                    BuildHunterKit(rig, woodMat, darkWoodMat, leatherMat, goldMat);
                    break;
                case UnitType.Soldier:
                    BuildSoldierKit(rig, heraldic, heraldicLight, steelMat, ironMat, goldMat, leatherMat);
                    break;
                case UnitType.Farmer:
                    BuildFarmerKit(rig, heraldic, woodMat, steelMat);
                    break;
                case UnitType.Fisherman:
                    BuildFishermanKit(rig, woodMat, darkWoodMat, leatherMat);
                    break;
                case UnitType.Pathfinder:
                    BuildPathfinderKit(rig, heraldic, woodMat, leatherMat, goldMat);
                    break;
                case UnitType.Militia:
                    BuildMilitiaKit(rig, heraldic, heraldicLight, woodMat, darkWoodMat, steelMat, leatherMat, goldMat);
                    break;
            }

            // Combine static meshes within each animated joint and toggleable tool/cargo container
            if (combineJoints)
            {
                CombineRigJoints(rig);
            }

            return rig;
        }

        private static void CombineRigJoints(ToyUnitRig rig)
        {
            var torsoExcluded = new HashSet<Transform> { rig.Head, rig.LeftArm, rig.RightArm, rig.CarryAnchor };
            ProceduralMeshCombiner.CombineStaticHierarchy(rig.Torso, torsoExcluded);

            var headExcluded = new HashSet<Transform>();
            if (rig.WoodcutterHat != null) headExcluded.Add(rig.WoodcutterHat.transform);
            if (rig.StonemasonHat != null) headExcluded.Add(rig.StonemasonHat.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(rig.Head, headExcluded);

            var leftArmExcluded = new HashSet<Transform>();
            if (rig.BowObj != null) leftArmExcluded.Add(rig.BowObj.transform);
            if (rig.ShieldObj != null) leftArmExcluded.Add(rig.ShieldObj.transform);
            if (rig.WalkingStaffObj != null) leftArmExcluded.Add(rig.WalkingStaffObj.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(rig.LeftArm, leftArmExcluded);

            var rightArmExcluded = new HashSet<Transform>();
            if (rig.AxeObj != null) rightArmExcluded.Add(rig.AxeObj.transform);
            if (rig.PickaxeObj != null) rightArmExcluded.Add(rig.PickaxeObj.transform);
            if (rig.HammerObj != null) rightArmExcluded.Add(rig.HammerObj.transform);
            if (rig.SawObj != null) rightArmExcluded.Add(rig.SawObj.transform);
            if (rig.SwordObj != null) rightArmExcluded.Add(rig.SwordObj.transform);
            if (rig.ScytheObj != null) rightArmExcluded.Add(rig.ScytheObj.transform);
            if (rig.FishingRodObj != null) rightArmExcluded.Add(rig.FishingRodObj.transform);
            if (rig.SpyglassObj != null) rightArmExcluded.Add(rig.SpyglassObj.transform);
            ProceduralMeshCombiner.CombineStaticHierarchy(rig.RightArm, rightArmExcluded);

            ProceduralMeshCombiner.CombineStaticHierarchy(rig.LeftLeg);
            ProceduralMeshCombiner.CombineStaticHierarchy(rig.RightLeg);

            if (rig.CarriedLog != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.CarriedLog.transform);
            if (rig.CarriedFood != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.CarriedFood.transform);
            if (rig.CarriedFish != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.CarriedFish.transform);
            if (rig.SawObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.SawObj.transform);
            if (rig.HammerObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.HammerObj.transform);
            if (rig.SwordObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.SwordObj.transform);
            if (rig.ShieldObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.ShieldObj.transform);
            if (rig.AxeObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.AxeObj.transform);
            if (rig.PickaxeObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.PickaxeObj.transform);
            if (rig.ScytheObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.ScytheObj.transform);
            if (rig.SpyglassObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.SpyglassObj.transform);
            if (rig.WalkingStaffObj != null) ProceduralMeshCombiner.CombineStaticHierarchy(rig.WalkingStaffObj.transform);
            if (rig.FishingRodObj != null)
            {
                var rodEx = new HashSet<Transform>();
                if (rig.FishingLineObj != null) rodEx.Add(rig.FishingLineObj.transform);
                ProceduralMeshCombiner.CombineStaticHierarchy(rig.FishingRodObj.transform, rodEx);
            }
        }

        public static Color GetTunicBaseColor(UnitType type, Color heraldic)
        {
            switch (type)
            {
                case UnitType.Builder:
                case UnitType.Farmer:
                    return Color.Lerp(Palette.WoolCream, heraldic, 0.28f); // warm medieval linen + clear faction tint
                case UnitType.Gatherer:
                    return Color.Lerp(Palette.WoolBrown, heraldic, 0.55f); // sturdy dyed medieval wool tunic
                case UnitType.Hunter:
                    return Color.Lerp(Palette.WoolForest, heraldic, 0.45f);
                case UnitType.Pathfinder:
                    return Color.Lerp(Palette.ScoutCloakMoss, heraldic, 0.45f);
                case UnitType.Militia:
                    return Color.Lerp(Palette.WoolCream, heraldic, 0.50f);
                default:
                    return heraldic;
            }
        }

        public static Color GetSleeveBaseColor(UnitType type, Color heraldicLight)
        {
            switch (type)
            {
                case UnitType.Builder:
                case UnitType.Farmer:
                case UnitType.Carrier:
                case UnitType.Pathfinder:
                    return Palette.LinenUnbleached;
                case UnitType.Militia:
                    return Palette.LinenUnbleached;
                case UnitType.Hunter:
                    return Color.Lerp(Palette.WoolForest, Palette.LinenUnbleached, 0.25f);
                default:
                    return Color.Lerp(heraldicLight, Palette.WoolCream, 0.35f);
            }
        }

        public static Color GetCowlColor(UnitType type, Color heraldic, Color heraldicLight)
        {
            switch (type)
            {
                case UnitType.Hunter: return Palette.WoolForest;
                case UnitType.Gatherer: return heraldic;
                case UnitType.Farmer:
                case UnitType.Fisherman:
                case UnitType.Militia: return heraldic;
                default: return heraldicLight;
            }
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

            var log = new GameObject("CarriedLog");
            log.transform.SetParent(rig.CarryAnchor, false);
            Mesh smallLog = MedievalUnitMeshFactory.CreateRoughLogMesh(0.068f, 0.54f, 8);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogA", smallLog, new Vector3(0f, -0.04f, -0.05f), Quaternion.Euler(0f, 0f, 90f), barkMat);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogB", smallLog, new Vector3(0f, -0.04f, 0.05f), Quaternion.Euler(0f, 0f, 90f), darkWoodMat);
            MedievalUnitMeshFactory.CreateMeshObject(log.transform, "LogC", smallLog, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(0f, 0f, 90f), barkMat);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(log.transform, PrimitiveType.Cylinder, "CordL", new Vector3(-0.14f, 0f, 0f), new Vector3(0.22f, 0.03f, 0.22f), new Vector3(0f, 0f, 90f), ropeMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(log.transform, PrimitiveType.Cylinder, "CordR", new Vector3(0.14f, 0f, 0f), new Vector3(0.22f, 0.03f, 0.22f), new Vector3(0f, 0f, 90f), ropeMat), ShadowCastingMode.Off, false);
            log.SetActive(false);
            rig.CarriedLog = log;

            var stone = new GameObject("CarriedStone");
            stone.transform.SetParent(rig.CarryAnchor, false);
            MedievalBuildingMeshFactory.CreateMeshObject(stone.transform, "StoneBlock",
                MedievalBuildingMeshFactory.CreateBeveledBlockMesh(0.32f, 0.24f, 0.28f, 0.035f),
                Vector3.zero, Quaternion.Euler(10f, 18f, 4f), stoneMat);
            stone.SetActive(false);
            rig.CarriedStone = stone;

            var food = new GameObject("CarriedFood");
            food.transform.SetParent(rig.CarryAnchor, false);
            MedievalUnitMeshFactory.CreateMeshObject(food.transform, "ProvisionBasket",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.12f, 0.16f, 0.20f),
                Vector3.zero, Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Sphere, "Roast", new Vector3(-0.04f, 0.10f, 0f), new Vector3(0.18f, 0.12f, 0.15f), Vector3.zero, Palette.GetLit("Meat", Palette.MeatCoral, 0.32f, 0f));
            ToyBuildingFactory.AddPart(food.transform, PrimitiveType.Sphere, "BreadLoaf", new Vector3(0.06f, 0.09f, 0.03f), new Vector3(0.13f, 0.09f, 0.11f), Vector3.zero, woodMat);
            food.SetActive(false);
            rig.CarriedFood = food;

            var wheat = new GameObject("CarriedWheat");
            wheat.transform.SetParent(rig.CarryAnchor, false);
            MedievalBuildingMeshFactory.CreateMeshObject(wheat.transform, "WheatSheaf",
                MedievalBuildingMeshFactory.CreateTiedWheatSheafMesh(0.14f, 0.44f),
                Vector3.zero, Quaternion.Euler(0f, 0f, 90f), Palette.GetLit("CarryWheat", Palette.WheatGold, 0.22f, 0f, "thatch"));
            wheat.SetActive(false);
            rig.CarriedWheat = wheat;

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
            Material capeMat = Palette.GetLit("CarrierCape", Palette.WoolCream, 0.22f, 0f, "cloth");
            Material wickerMat = Palette.GetLit("PackBasketWicker", Palette.StrawGold, 0.22f, 0f, "wicker");

            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "ShoulderCape", MedievalUnitMeshFactory.CreateShoulderCloakMesh(0.28f), Vector3.zero, Quaternion.identity, capeMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "CarrierHood", MedievalUnitMeshFactory.CreateMedievalHoodMesh(),
                new Vector3(0f, 0.005f, 0.008f), Quaternion.identity, hoodMat, new Vector3(1.07f, 1.04f, 1.07f));

            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "PackBasket",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.11f, 0.15f, 0.34f),
                new Vector3(0f, 0.25f, -0.19f), Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackRimL", new Vector3(-0.08f, 0.24f, -0.13f), new Vector3(0.035f, 0.34f, 0.04f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "PackRimR", new Vector3(0.08f, 0.24f, -0.13f), new Vector3(0.035f, 0.34f, 0.04f), Vector3.zero, leatherMat);
        }

        private static void BuildBuilderKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat, Material ironMat, Material leatherMat)
        {
            Material beretMat = Palette.GetLit("CarpenterBeret", Palette.WoolOchre, 0.22f, 0f, "cloth");
            Material trimMat = Palette.GetLit($"BuilderTrim_{teamColor}", teamColor, 0.24f, 0f, "cloth");

            // Authentic medieval wool master carpenter beret + clean proud faction headband + stitched leather apron
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "CarpenterBeret", MedievalUnitMeshFactory.CreateCraftsmanBeretMesh(),
                Vector3.zero, Quaternion.identity, beretMat, new Vector3(1.04f, 1.04f, 1.04f));
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "BeretBand", new Vector3(0f, 0.218f, -0.006f), new Vector3(0.272f, 0.022f, 0.280f), Vector3.zero, trimMat), ShadowCastingMode.Off, false);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "LeatherApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, leatherMat);

            var hammer = new GameObject("HammerObj");
            hammer.transform.SetParent(rig.RightArm, false);
            hammer.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
            MedievalUnitMeshFactory.CreateMeshObject(hammer.transform, "Haft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.32f, 0.018f), Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(hammer.transform, PrimitiveType.Cube, "HammerHead", new Vector3(0f, 0.03f, 0.30f), new Vector3(0.075f, 0.16f, 0.085f), Vector3.zero, ironMat);
            rig.HammerObj = hammer;

            var saw = new GameObject("SawObj");
            saw.transform.SetParent(rig.RightArm, false);
            saw.transform.localPosition = new Vector3(0f, -0.295f, 0.095f);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStileNear", new Vector3(0f, 0.06f, 0.04f), new Vector3(0.04f, 0.22f, 0.05f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStileFar", new Vector3(0f, 0.06f, 0.44f), new Vector3(0.04f, 0.22f, 0.05f), Vector3.zero, darkWoodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawStretch", new Vector3(0f, 0.14f, 0.24f), new Vector3(0.035f, 0.045f, 0.44f), Vector3.zero, woodMat);
            ToyBuildingFactory.AddPart(saw.transform, PrimitiveType.Cube, "SawBlade", new Vector3(0f, -0.02f, 0.24f), new Vector3(0.014f, 0.065f, 0.42f), Vector3.zero, steelMat);
            saw.SetActive(false);
            rig.SawObj = saw;
        }

        private static void BuildGathererKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material darkWoodMat, Material steelMat, Material ironMat, Material leatherMat, Material goldMat)
        {
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "WorkApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, leatherMat);

            var woodHat = new GameObject("WoodcutterHat");
            woodHat.transform.SetParent(rig.Head, false);
            Material hoodBurgundy = Palette.GetLit("WoodcutterHood", Palette.WoolBurgundy, 0.22f, 0f, "cloth");
            MedievalUnitMeshFactory.CreateMeshObject(woodHat.transform, "WoolHood", MedievalUnitMeshFactory.CreateMedievalHoodMesh(),
                new Vector3(0f, 0.005f, 0.008f), Quaternion.identity, hoodBurgundy, new Vector3(1.07f, 1.04f, 1.07f));
            rig.WoodcutterHat = woodHat;

            var stoneHat = new GameObject("StonemasonHat");
            stoneHat.transform.SetParent(rig.Head, false);
            MedievalUnitMeshFactory.CreateMeshObject(stoneHat.transform, "QuarryHelm", MedievalUnitMeshFactory.CreateKettleHelmetMesh(),
                Vector3.zero, Quaternion.identity, ironMat, new Vector3(0.94f, 0.98f, 0.92f));
            ToyBuildingFactory.AddPart(stoneHat.transform, PrimitiveType.Cylinder, "MasonEmblem", new Vector3(0f, 0.24f, 0.135f), new Vector3(0.056f, 0.02f, 0.056f), new Vector3(90f, 0f, 0f), goldMat);
            stoneHat.SetActive(false);
            rig.StonemasonHat = stoneHat;

            var axe = new GameObject("AxeObj");
            axe.transform.SetParent(rig.RightArm, false);
            axe.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
            axe.transform.localRotation = Quaternion.Euler(0f, 14f, -14f);
            MedievalUnitMeshFactory.CreateMeshObject(axe.transform, "AxeHaft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.46f, 0.020f), Vector3.zero, Quaternion.identity, woodMat);
            MedievalUnitMeshFactory.CreateMeshObject(axe.transform, "BeardedAxeBlade", MedievalUnitMeshFactory.CreateBeardedAxeBladeMesh(), new Vector3(0f, 0.02f, 0.41f), Quaternion.identity, steelMat);
            rig.AxeObj = axe;

            var pick = new GameObject("PickaxeObj");
            pick.transform.SetParent(rig.RightArm, false);
            pick.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
            MedievalUnitMeshFactory.CreateMeshObject(pick.transform, "PickHaft", MedievalUnitMeshFactory.CreateShapedHaftMesh(0.46f, 0.020f), Vector3.zero, Quaternion.identity, darkWoodMat);
            MedievalUnitMeshFactory.CreateMeshObject(pick.transform, "PickHead", MedievalUnitMeshFactory.CreatePickaxeHeadMesh(), new Vector3(0f, 0f, 0.42f), Quaternion.identity, ironMat);
            pick.SetActive(false);
            rig.PickaxeObj = pick;
        }

        private static void BuildHunterKit(ToyUnitRig rig, Material woodMat, Material darkWoodMat, Material leatherMat, Material goldMat)
        {
            Material forestMat = Palette.GetLit("HunterWool", Palette.WoolForest, 0.22f, 0f, "cloth");
            Material featherMat = Palette.GetLit("FeatherGold", Palette.AccentGold, 0.28f, 0f);
            Material fletchMat = Palette.GetLit("FletchRed", Palette.HeraldicRedLight, 0.22f, 0f);

            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "RangerCloak", MedievalUnitMeshFactory.CreateShoulderCloakMesh(0.42f), Vector3.zero, Quaternion.identity, forestMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "BycocketHat", MedievalUnitMeshFactory.CreateBycocketHatMesh(), Vector3.zero, Quaternion.identity, forestMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HatFeather", MedievalUnitMeshFactory.CreateSweepingPlumeMesh(0.18f, 0.10f),
                new Vector3(0.09f, 0.25f, -0.02f), Quaternion.Euler(14f, 18f, -18f), featherMat);

            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, "Quiver", new Vector3(-0.08f, 0.26f, -0.17f), new Vector3(0.10f, 0.20f, 0.10f), new Vector3(0f, 0f, -22f), leatherMat);
            for (int a = 0; a < 3; a++)
            {
                ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, $"ArrowShaft_{a}", new Vector3(-0.14f + a * 0.03f, 0.45f, -0.17f + (a % 2) * 0.02f), new Vector3(0.016f, 0.11f, 0.016f), new Vector3(0f, 0f, -22f), woodMat);
                ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, $"Fletch_{a}", new Vector3(-0.17f + a * 0.03f, 0.53f, -0.17f + (a % 2) * 0.02f), new Vector3(0.042f, 0.06f, 0.012f), new Vector3(0f, 0f, -22f), a == 1 ? fletchMat : featherMat);
            }

            var bow = new GameObject("BowObj");
            bow.transform.SetParent(rig.LeftArm, false);
            bow.transform.localPosition = new Vector3(0f, -0.295f, 0.105f);
            MedievalUnitMeshFactory.CreateMeshObject(bow.transform, "RecurveStave", MedievalUnitMeshFactory.CreateRecurveBowMesh(), Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cube, "GripWrap", Vector3.zero, new Vector3(0.05f, 0.12f, 0.055f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(bow.transform, PrimitiveType.Cylinder, "BowString", new Vector3(0f, 0f, -0.15f), new Vector3(0.012f, 0.44f, 0.012f), Vector3.zero, Palette.GetLit("BowString", Palette.PlasterCream, 0.2f, 0f));
            rig.BowObj = bow;
        }

        private static void BuildSoldierKit(ToyUnitRig rig, Color teamColor, Color teamLight, Material steelMat, Material ironMat, Material goldMat, Material leatherMat)
        {
            Material plumeMat = Palette.GetLit($"Plume_{teamColor}", teamLight, 0.26f, 0f, "cloth");
            Material shieldMat = Palette.GetLit($"Shield_{teamColor}", teamColor, 0.32f, 0.10f, "cloth");

            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "Breastplate", MedievalUnitMeshFactory.CreateBreastplateMesh(), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.LeftArm, "PauldronL", MedievalUnitMeshFactory.CreateShoulderPauldronMesh(true), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.RightArm, "PauldronR", MedievalUnitMeshFactory.CreateShoulderPauldronMesh(false), Vector3.zero, Quaternion.identity, steelMat);

            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "KettleHelm", MedievalUnitMeshFactory.CreateKettleHelmetMesh(), Vector3.zero, Quaternion.identity, steelMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "HelmPlume", MedievalUnitMeshFactory.CreateSweepingPlumeMesh(0.24f, 0.15f),
                new Vector3(0f, 0.33f, 0f), Quaternion.identity, plumeMat);

            var shield = new GameObject("ShieldObj");
            shield.transform.SetParent(rig.LeftArm, false);
            shield.transform.localPosition = new Vector3(-0.085f, -0.18f, 0.085f);
            MedievalBuildingMeshFactory.CreateMeshObject(shield.transform, "HeaterShield",
                MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.36f, 0.46f, 0.055f),
                Vector3.zero, Quaternion.Euler(0f, 90f, 0f), shieldMat);
            ToyBuildingFactory.AddPart(shield.transform, PrimitiveType.Sphere, "ShieldBoss", new Vector3(-0.06f, 0.04f, 0f), new Vector3(0.045f, 0.11f, 0.11f), Vector3.zero, goldMat);
            rig.ShieldObj = shield;

            var sword = new GameObject("SwordObj");
            sword.transform.SetParent(rig.RightArm, false);
            sword.transform.localPosition = new Vector3(0f, -0.295f, 0.085f);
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
            Material strawMat = Palette.GetLit("FarmerStrawHat", Palette.ThatchWarm, 0.20f, 0f, "thatch");
            Material apronMat = Palette.GetLit("FarmerApron", Palette.WoolCream, 0.22f, 0f, "cloth");
            Material bandMat = Palette.GetLit("FarmerBand", teamColor, 0.24f, 0f, "cloth");

            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "StrawHat",
                MedievalUnitMeshFactory.CreateStrawHarvestHatMesh(0.25f, 0.13f),
                new Vector3(0f, 0.21f, -0.01f), Quaternion.Euler(-6f, 0f, 0f), strawMat);
            ToyBuildingFactory.AddPart(rig.Head, PrimitiveType.Cylinder, "StrawRibbon", new Vector3(0f, 0.245f, -0.01f), new Vector3(0.235f, 0.018f, 0.235f), new Vector3(-6f, 0f, 0f), bandMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "FarmerApron", MedievalUnitMeshFactory.CreateApronMesh(),
                Vector3.zero, Quaternion.identity, apronMat);

            var scythe = new GameObject("ScytheObj");
            scythe.transform.SetParent(rig.RightArm, false);
            scythe.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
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
            Material oilskinMat = Palette.GetLit("FishermanOilskin", Palette.FishermanOilskin, 0.32f, 0f, "leather");
            Material wickerMat = Palette.GetLit("CreelWicker", Palette.StrawGold, 0.22f, 0f, "wicker");
            Material stringMat = Palette.GetLit("FishingString", Palette.SailWhite, 0.2f, 0f);
            Material bobberMat = Palette.GetLit("FishingBobber", Palette.HeraldicRed, 0.45f, 0f);

            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "OilskinHat", MedievalUnitMeshFactory.CreateAnglerOilskinHatMesh(),
                Vector3.zero, Quaternion.identity, oilskinMat, new Vector3(1.08f, 1.05f, 1.08f));
            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "FishCreel",
                MedievalUnitMeshFactory.CreateWickerBasketMesh(0.11f, 0.13f, 0.24f),
                new Vector3(0f, 0.22f, -0.18f), Quaternion.identity, wickerMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "CreelLid", new Vector3(0f, 0.35f, -0.18f), new Vector3(0.24f, 0.04f, 0.22f), Vector3.zero, leatherMat);

            var rod = new GameObject("FishingRodObj");
            rod.transform.SetParent(rig.RightArm, false);
            rod.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
            MedievalUnitMeshFactory.CreateMeshObject(rod.transform, "RodShaft",
                MedievalUnitMeshFactory.CreateFishingRodMesh(),
                Vector3.zero, Quaternion.identity, woodMat);
            ToyBuildingFactory.AddPart(rod.transform, PrimitiveType.Cylinder, "RodGrip", new Vector3(0f, 0.02f, 0.06f), new Vector3(0.044f, 0.09f, 0.044f), new Vector3(72f, 0f, 0f), darkWoodMat);
            rig.FishingRodObj = rod;

            var line = new GameObject("FishingLineObj");
            line.transform.SetParent(rod.transform, false);
            line.transform.localPosition = new Vector3(0f, 0.42f, 1.22f);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Cylinder, "Line", new Vector3(0f, -0.45f, 0f), new Vector3(0.012f, 0.46f, 0.012f), Vector3.zero, stringMat), ShadowCastingMode.Off, false);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(line.transform, PrimitiveType.Sphere, "BobberTop", new Vector3(0f, -0.90f, 0f), Vector3.one * 0.085f, Vector3.zero, bobberMat), ShadowCastingMode.Off, false);
            line.SetActive(false);
            rig.FishingLineObj = line;
        }

        private static void BuildPathfinderKit(ToyUnitRig rig, Color teamColor, Material woodMat, Material leatherMat, Material brassMat)
        {
            Material cloakMat = Palette.GetLit($"ScoutCloak_{teamColor}", Color.Lerp(Palette.ScoutCloakMoss, teamColor, 0.35f), 0.22f, 0f, "cloth");
            Material plumeMat = Palette.GetLit("ScoutPlume", Palette.AccentGold, 0.28f, 0f);
            Material scrollMat = Palette.GetLit("ScoutScroll", Palette.ScoutParchment, 0.22f, 0f, "cloth");
            Material lensMat = Palette.GetLit("SpyglassLens", Palette.WaterShallow, 0.85f, 0.1f);

            MedievalUnitMeshFactory.CreateMeshObject(rig.Torso, "ScoutCloak", MedievalUnitMeshFactory.CreateShoulderCloakMesh(0.42f), Vector3.zero, Quaternion.identity, cloakMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "ScoutHat", MedievalUnitMeshFactory.CreateBycocketHatMesh(), Vector3.zero, Quaternion.identity, cloakMat);
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "ScoutPlume", MedievalUnitMeshFactory.CreateSweepingPlumeMesh(0.18f, 0.10f),
                new Vector3(0.09f, 0.25f, -0.02f), Quaternion.Euler(14f, 18f, -18f), plumeMat);

            // Leather trail pack & rolled parchment scroll on back
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cube, "TrailSatchel", new Vector3(0f, 0.24f, -0.17f), new Vector3(0.22f, 0.26f, 0.12f), Vector3.zero, leatherMat);
            ToyBuildingFactory.AddPart(rig.Torso, PrimitiveType.Cylinder, "MapScroll", new Vector3(0f, 0.38f, -0.19f), new Vector3(0.065f, 0.14f, 0.065f), new Vector3(0f, 0f, 75f), scrollMat);

            // Wooden Explorer's Walking Staff in Left Hand
            var staff = new GameObject("WalkingStaffObj");
            staff.transform.SetParent(rig.LeftArm, false);
            staff.transform.localPosition = new Vector3(0f, -0.295f, 0.065f);
            staff.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            ToyBuildingFactory.AddPart(staff.transform, PrimitiveType.Cylinder, "StaffShaft", new Vector3(0f, 0.18f, 0f), new Vector3(0.036f, 0.56f, 0.036f), Vector3.zero, woodMat);
            ToyBuildingFactory.AddPart(staff.transform, PrimitiveType.Sphere, "StaffFerrule", new Vector3(0f, 0.74f, 0f), Vector3.one * 0.056f, Vector3.zero, brassMat);
            rig.WalkingStaffObj = staff;

            // Telescoping Brass Spyglass in Right Hand (angled +116° so -116° arm raise aims straight forward at horizon)
            var spyglass = new GameObject("SpyglassObj");
            spyglass.transform.SetParent(rig.RightArm, false);
            spyglass.transform.localPosition = new Vector3(-0.02f, -0.295f, 0.055f);
            spyglass.transform.localRotation = Quaternion.Euler(116f, 0f, 0f);
            ToyBuildingFactory.AddPart(spyglass.transform, PrimitiveType.Cylinder, "SpyTubeGrip", new Vector3(0f, 0f, 0.04f), new Vector3(0.046f, 0.08f, 0.046f), new Vector3(90f, 0f, 0f), leatherMat);
            ToyBuildingFactory.AddPart(spyglass.transform, PrimitiveType.Cylinder, "SpyBarrelMid", new Vector3(0f, 0f, 0.15f), new Vector3(0.054f, 0.09f, 0.054f), new Vector3(90f, 0f, 0f), brassMat);
            ToyBuildingFactory.AddPart(spyglass.transform, PrimitiveType.Cylinder, "SpyBarrelFront", new Vector3(0f, 0f, 0.25f), new Vector3(0.066f, 0.06f, 0.066f), new Vector3(90f, 0f, 0f), brassMat);
            ProceduralMeshCombiner.SetShadowMode(ToyBuildingFactory.AddPart(spyglass.transform, PrimitiveType.Cylinder, "SpyObjective", new Vector3(0f, 0f, 0.30f), new Vector3(0.056f, 0.014f, 0.056f), new Vector3(90f, 0f, 0f), lensMat), ShadowCastingMode.Off, false);
            rig.SpyglassObj = spyglass;
        }

        private static void BuildMilitiaKit(
            ToyUnitRig rig,
            Color teamColor,
            Color teamLight,
            Material woodMat,
            Material darkWoodMat,
            Material steelMat,
            Material leatherMat,
            Material goldMat)
        {
            Material shieldMat = Palette.GetLit($"MilitiaBuckler_{teamColor}", Color.Lerp(Palette.OakPlankWarm, teamColor, 0.35f), 0.25f, 0f, "wood");
            Material capMat = Palette.GetLit("MilitiaLeatherCap", Palette.LeatherDark, 0.26f, 0f, "leather");

            // Padded Leather Cap (distinct from armored Knight helmet)
            MedievalUnitMeshFactory.CreateMeshObject(rig.Head, "MilitiaCap", MedievalUnitMeshFactory.CreateCraftsmanBeretMesh(), Vector3.zero, Quaternion.identity, capMat);

            // Round Timber Buckler on Left Arm
            var shield = new GameObject("ShieldObj");
            shield.transform.SetParent(rig.LeftArm, false);
            shield.transform.localPosition = new Vector3(-0.08f, -0.18f, 0.08f);
            MedievalBuildingMeshFactory.CreateMeshObject(shield.transform, "TimberBuckler",
                MedievalBuildingMeshFactory.CreateHeaterShieldMesh(0.32f, 0.34f, 0.05f),
                Vector3.zero, Quaternion.Euler(0f, 90f, 0f), shieldMat);
            ToyBuildingFactory.AddPart(shield.transform, PrimitiveType.Sphere, "BucklerBoss", new Vector3(-0.05f, 0.02f, 0f), Vector3.one * 0.085f, Vector3.zero, goldMat);
            rig.ShieldObj = shield;

            // Stout Militia Halberd-Spear in Right Arm (uses SwordObj pivot so CombatSlash animates cleanly)
            var spear = new GameObject("SwordObj");
            spear.transform.SetParent(rig.RightArm, false);
            spear.transform.localPosition = new Vector3(0f, -0.295f, 0.075f);
            ToyBuildingFactory.AddPart(spear.transform, PrimitiveType.Cylinder, "SpearShaft", new Vector3(0f, 0.04f, 0.16f), new Vector3(0.034f, 0.42f, 0.034f), new Vector3(72f, 0f, 0f), darkWoodMat);
            ToyBuildingFactory.AddPart(spear.transform, PrimitiveType.Cube, "SpearHead", new Vector3(0f, 0.17f, 0.56f), new Vector3(0.048f, 0.025f, 0.18f), new Vector3(-18f, 0f, 0f), steelMat);
            ToyBuildingFactory.AddPart(spear.transform, PrimitiveType.Cube, "LeatherGrip", new Vector3(0f, 0f, -0.02f), new Vector3(0.040f, 0.040f, 0.12f), Vector3.zero, leatherMat);
            rig.SwordObj = spear;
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
