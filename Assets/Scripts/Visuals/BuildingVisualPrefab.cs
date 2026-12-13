using System;
using System.Collections.Generic;
using UnityEngine;
using SunnySettlers.Core;

namespace SunnySettlers.Visuals
{
    public enum FactionMaterialStyle
    {
        BannerCloth = 0,
        AwningStripe = 1,
        AssaultBanner = 2,
        FactionRoof = 3
    }

    [Serializable]
    public struct FactionTintSlot
    {
        public Renderer renderer;
        public int materialIndex;
        public FactionMaterialStyle style;
    }

    /// <summary>
    /// Authoring contract attached to baked or hand-built building prefabs under
    /// Assets/Resources/Prefabs/Buildings/&lt;BuildingType&gt;.prefab.
    /// Exposes construction stages, animated pivots, chimney smoke, and faction heraldry slots.
    /// </summary>
    public class BuildingVisualPrefab : MonoBehaviour
    {
        public BuildingType buildingType;
        public GameObject stage0Blueprint;
        public GameObject stage1Foundation;
        public GameObject stage2Framing;
        public GameObject stage3Complete;
        public GameObject assaultFlagRoot;

        public Transform pennantPivot;
        public Transform cranePivot;
        public Transform trainingDummyPivot;
        public Transform bellPivot;
        public ParticleSystem chimneySmoke;

        public FactionTintSlot[] factionTintSlots;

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
            Color teamColor = Palette.GetHeraldicColor(faction);
            Material bannerMat = null;
            Material stripeMat = null;
            Material assaultMat = null;
            Material roofMat = null;

            Material GetFactionMaterial(FactionMaterialStyle style)
            {
                switch (style)
                {
                    case FactionMaterialStyle.AwningStripe:
                        return stripeMat ??= Palette.GetLit("AwningStripe", teamColor, 0.24f, 0f, "stripe");
                    case FactionMaterialStyle.AssaultBanner:
                        return assaultMat ??= Palette.GetLit("AssaultBanner", teamColor, 0.26f, 0f, "cloth");
                    case FactionMaterialStyle.FactionRoof:
                        return roofMat ??= Palette.GetFactionRoofMaterial(faction);
                    case FactionMaterialStyle.BannerCloth:
                    default:
                        return bannerMat ??= Palette.GetLit("Banner", teamColor, 0.24f, 0f, "cloth");
                }
            }

            var handled = new HashSet<(Renderer, int)>();
            if (factionTintSlots != null)
            {
                for (int i = 0; i < factionTintSlots.Length; i++)
                {
                    FactionTintSlot slot = factionTintSlots[i];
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

                    if (TryInferFactionStyle(mat.name, out FactionMaterialStyle inferred))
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

        public BuildingVisualRefs ToVisualRefs()
        {
            var refs = new BuildingVisualRefs
            {
                Root = gameObject,
                Stage0Blueprint = EnsureStageObject(stage0Blueprint, "Stage0_Blueprint"),
                Stage1Foundation = EnsureStageObject(stage1Foundation, "Stage1_Foundation"),
                Stage2Framing = EnsureStageObject(stage2Framing, "Stage2_Framing"),
                Stage3Complete = EnsureStageObject(stage3Complete, "Stage3_Complete"),
                AssaultFlagRoot = EnsureStageObject(assaultFlagRoot, "AssaultSite"),
                PennantPivot = pennantPivot,
                CranePivot = cranePivot,
                TrainingDummyPivot = trainingDummyPivot,
                BellPivot = bellPivot,
                ChimneySmoke = chimneySmoke
            };

            if (factionTintSlots != null && factionTintSlots.Length > 0)
            {
                var unique = new List<Renderer>(factionTintSlots.Length);
                var seen = new HashSet<Renderer>();
                for (int i = 0; i < factionTintSlots.Length; i++)
                {
                    Renderer r = factionTintSlots[i].renderer;
                    if (r != null && seen.Add(r))
                    {
                        unique.Add(r);
                    }
                }
                refs.FactionBannerRenderers = unique.ToArray();
            }

            return refs;
        }

        public static bool TryInferFactionStyle(string materialName, out FactionMaterialStyle style)
        {
            style = FactionMaterialStyle.BannerCloth;
            if (string.IsNullOrEmpty(materialName)) return false;

            if (materialName.StartsWith("M_AwningStripe", StringComparison.OrdinalIgnoreCase))
            {
                style = FactionMaterialStyle.AwningStripe;
                return true;
            }
            if (materialName.StartsWith("M_AssaultBanner", StringComparison.OrdinalIgnoreCase))
            {
                style = FactionMaterialStyle.AssaultBanner;
                return true;
            }
            if (materialName.StartsWith("M_FactionRoof", StringComparison.OrdinalIgnoreCase))
            {
                style = FactionMaterialStyle.FactionRoof;
                return true;
            }
            if (materialName.StartsWith("M_Banner", StringComparison.OrdinalIgnoreCase))
            {
                style = FactionMaterialStyle.BannerCloth;
                return true;
            }
            return false;
        }

        private GameObject EnsureStageObject(GameObject existing, string fallbackName)
        {
            if (existing != null) return existing;
            Transform found = transform.Find(fallbackName);
            if (found != null) return found.gameObject;

            var go = new GameObject(fallbackName);
            go.transform.SetParent(transform, false);
            return go;
        }
    }
}
