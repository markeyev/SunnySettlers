using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    public enum UnitFactionMaterialStyle
    {
        Tunic = 0,
        Sleeve = 1,
        Cowl = 2,
        CarrierHood = 3,
        BuilderTrim = 4,
        SoldierPlume = 5,
        SoldierShield = 6,
        FarmerBand = 7,
        ScoutCloak = 8,
        MilitiaBuckler = 9
    }

    [Serializable]
    public struct UnitFactionTintSlot
    {
        public Renderer renderer;
        public int materialIndex;
        public UnitFactionMaterialStyle style;
    }

    /// <summary>
    /// Authoring contract attached to baked or hand-built unit prefabs under
    /// Assets/Resources/Prefabs/Units/&lt;UnitType&gt;.prefab.
    /// Exposes animated ToyUnitRig pivots, swappable tools/cargo, and faction livery slots.
    /// </summary>
    public class UnitVisualPrefab : MonoBehaviour
    {
        public UnitType unitType;

        [Header("Rig Pivots")]
        public Transform bodyPivot;
        public Transform torso;
        public Transform head;
        public Transform leftArm;
        public Transform rightArm;
        public Transform leftLeg;
        public Transform rightLeg;
        public Transform carryAnchor;

        [Header("Tools & Headgear")]
        public GameObject axeObj;
        public GameObject pickaxeObj;
        public GameObject hammerObj;
        public GameObject sawObj;
        public GameObject bowObj;
        public GameObject swordObj;
        public GameObject shieldObj;
        public GameObject scytheObj;
        public GameObject fishingRodObj;
        public GameObject fishingLineObj;
        public GameObject spyglassObj;
        public GameObject walkingStaffObj;
        public GameObject woodcutterHat;
        public GameObject stonemasonHat;

        [Header("Carried Cargo")]
        public GameObject carriedLog;
        public GameObject carriedStone;
        public GameObject carriedFood;
        public GameObject carriedWheat;
        public GameObject carriedFish;

        [Header("Faction Livery Slots")]
        public UnitFactionTintSlot[] factionTintSlots;

        public void StripChildColliders()
        {
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null)
                {
                    DestroyImmediate(colliders[i]);
                }
            }
        }

        public void ApplyFaction(Faction faction)
        {
            Color heraldic = Palette.GetHeraldicColor(faction);
            Color heraldicLight = Palette.GetHeraldicColor(faction, true);
            var cache = new Dictionary<UnitFactionMaterialStyle, Material>();

            Material GetFactionMaterial(UnitFactionMaterialStyle style)
            {
                if (cache.TryGetValue(style, out Material cached) && cached != null)
                {
                    return cached;
                }

                Material created;
                switch (style)
                {
                    case UnitFactionMaterialStyle.Tunic:
                        created = Palette.GetLit($"Tunic_{faction}_{unitType}", ToyUnitFactory.GetTunicBaseColor(unitType, heraldic), 0.22f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.Sleeve:
                        created = unitType == UnitType.Soldier
                            ? Palette.GetLit("ChainmailSleeve", Palette.SteelDark, 0.54f, 0.72f, "chainmail")
                            : Palette.GetLit($"Sleeve_{faction}_{unitType}", ToyUnitFactory.GetSleeveBaseColor(unitType, heraldicLight), 0.22f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.Cowl:
                        created = unitType == UnitType.Soldier
                            ? Palette.GetLit("SoldierCollarMail", Palette.SteelDark, 0.56f, 0.74f, "chainmail")
                            : Palette.GetLit($"Cowl_{faction}_{unitType}", ToyUnitFactory.GetCowlColor(unitType, heraldic, heraldicLight), 0.22f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.CarrierHood:
                        created = Palette.GetLit($"CarrierHood_{heraldic}", heraldic, 0.24f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.BuilderTrim:
                        created = Palette.GetLit($"BuilderTrim_{heraldic}", heraldic, 0.24f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.SoldierPlume:
                        created = Palette.GetLit($"Plume_{heraldic}", heraldicLight, 0.26f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.SoldierShield:
                        created = Palette.GetLit($"Shield_{heraldic}", heraldic, 0.32f, 0.10f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.FarmerBand:
                        created = Palette.GetLit("FarmerBand", heraldic, 0.24f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.ScoutCloak:
                        created = Palette.GetLit($"ScoutCloak_{heraldic}", Color.Lerp(Palette.ScoutCloakMoss, heraldic, 0.35f), 0.22f, 0f, "cloth");
                        break;
                    case UnitFactionMaterialStyle.MilitiaBuckler:
                        created = Palette.GetLit($"MilitiaBuckler_{heraldic}", Color.Lerp(Palette.OakPlankWarm, heraldic, 0.35f), 0.25f, 0f, "wood");
                        break;
                    default:
                        created = Palette.GetLit($"Tunic_{faction}_{unitType}", heraldic, 0.22f, 0f, "cloth");
                        break;
                }

                cache[style] = created;
                return created;
            }

            var handled = new HashSet<(Renderer, int)>();
            if (factionTintSlots != null)
            {
                for (int i = 0; i < factionTintSlots.Length; i++)
                {
                    UnitFactionTintSlot slot = factionTintSlots[i];
                    if (slot.renderer == null || slot.materialIndex < 0) continue;

                    Material[] mats = slot.renderer.sharedMaterials;
                    if (mats == null || slot.materialIndex >= mats.Length) continue;

                    mats[slot.materialIndex] = GetFactionMaterial(slot.style);
                    slot.renderer.sharedMaterials = mats;
                    handled.Add((slot.renderer, slot.materialIndex));
                }
            }

            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;

                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (handled.Contains((rend, m))) continue;
                    Material mat = mats[m];
                    if (mat == null) continue;

                    if (TryInferFactionStyle(mat.name, out UnitFactionMaterialStyle inferred))
                    {
                        mats[m] = GetFactionMaterial(inferred);
                        changed = true;
                    }
                }

                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }
        }

        public ToyUnitRig ToUnitRig()
        {
            return new ToyUnitRig
            {
                Root = transform,
                BodyPivot = bodyPivot,
                Torso = torso,
                Head = head,
                LeftArm = leftArm,
                RightArm = rightArm,
                LeftLeg = leftLeg,
                RightLeg = rightLeg,
                CarryAnchor = carryAnchor,
                AxeObj = axeObj,
                PickaxeObj = pickaxeObj,
                HammerObj = hammerObj,
                SawObj = sawObj,
                BowObj = bowObj,
                SwordObj = swordObj,
                ShieldObj = shieldObj,
                ScytheObj = scytheObj,
                FishingRodObj = fishingRodObj,
                FishingLineObj = fishingLineObj,
                SpyglassObj = spyglassObj,
                WalkingStaffObj = walkingStaffObj,
                WoodcutterHat = woodcutterHat,
                StonemasonHat = stonemasonHat,
                CarriedLog = carriedLog,
                CarriedStone = carriedStone,
                CarriedFood = carriedFood,
                CarriedWheat = carriedWheat,
                CarriedFish = carriedFish
            };
        }

        public void ResetPoseToNeutral()
        {
            if (bodyPivot != null)
            {
                bodyPivot.localPosition = Vector3.zero;
                bodyPivot.localRotation = Quaternion.identity;
            }
            if (torso != null) torso.localRotation = Quaternion.identity;
            if (head != null) head.localRotation = Quaternion.identity;
            if (leftArm != null) leftArm.localRotation = Quaternion.identity;
            if (rightArm != null) rightArm.localRotation = Quaternion.identity;
            if (leftLeg != null) leftLeg.localRotation = Quaternion.identity;
            if (rightLeg != null) rightLeg.localRotation = Quaternion.identity;
        }

        public static bool TryInferFactionStyle(string materialName, out UnitFactionMaterialStyle style)
        {
            style = UnitFactionMaterialStyle.Tunic;
            if (string.IsNullOrEmpty(materialName)) return false;

            if (materialName.StartsWith("M_Unit_", StringComparison.OrdinalIgnoreCase))
            {
                foreach (UnitFactionMaterialStyle candidate in Enum.GetValues(typeof(UnitFactionMaterialStyle)))
                {
                    if (materialName.IndexOf($"_{candidate}_", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        style = candidate;
                        return true;
                    }
                }
            }

            if (materialName.StartsWith("M_Tunic_", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.Tunic; return true; }
            if (materialName.StartsWith("M_Sleeve_", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.Sleeve; return true; }
            if (materialName.StartsWith("M_Cowl_", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.Cowl; return true; }
            if (materialName.StartsWith("M_CarrierHood", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.CarrierHood; return true; }
            if (materialName.StartsWith("M_BuilderTrim", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.BuilderTrim; return true; }
            if (materialName.StartsWith("M_Plume", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.SoldierPlume; return true; }
            if (materialName.StartsWith("M_Shield", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.SoldierShield; return true; }
            if (materialName.StartsWith("M_FarmerBand", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.FarmerBand; return true; }
            if (materialName.StartsWith("M_ScoutCloak", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.ScoutCloak; return true; }
            if (materialName.StartsWith("M_MilitiaBuckler", StringComparison.OrdinalIgnoreCase)) { style = UnitFactionMaterialStyle.MilitiaBuckler; return true; }

            return false;
        }
    }
}
