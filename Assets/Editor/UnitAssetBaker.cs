using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Editor
{
    /// <summary>
    /// Converts procedural C# units into editable Unity Prefabs with persisted .mat, .png, and .asset meshes,
    /// and prepares edited unit workbench instances for clean prefab saving.
    /// </summary>
    public static class UnitAssetBaker
    {
        public const string PrefabResourcesFolder = "Assets/Resources/Prefabs/Units";
        public const string UnitMaterialsFolder = "Assets/Art/Materials/Units";
        public const string UnitsArtFolder = "Assets/Art/Units";

        public static string GetPrefabPath(UnitType type)
        {
            return $"{PrefabResourcesFolder}/{type}.prefab";
        }

        public static bool HasBakedPrefab(UnitType type)
        {
            return AssetDatabase.LoadAssetAtPath<GameObject>(GetPrefabPath(type)) != null;
        }

        public static bool RevertUnitToProcedural(UnitType type)
        {
            string path = GetPrefabPath(type);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return false;
            bool deleted = AssetDatabase.DeleteAsset(path);
            AssetDatabase.SaveAssets();
            return deleted;
        }

        public static string GetBlueFactionMaterialPath(UnitType type, UnitFactionMaterialStyle style)
        {
            return $"{UnitMaterialsFolder}/M_Unit_{type}_{style}_Blue.mat";
        }

        public static GameObject BakeUnitToPrefab(UnitType type, bool overwrite = true)
        {
            string prefabPath = GetPrefabPath(type);
            if (!overwrite)
            {
                GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                if (existing != null) return existing;
            }

            BuildingAssetBaker.EnsureFolderTree(PrefabResourcesFolder);
            BuildingAssetBaker.EnsureFolderTree(BuildingAssetBaker.SharedTexturesFolder);
            BuildingAssetBaker.EnsureFolderTree(UnitMaterialsFolder);
            string meshFolder = $"{UnitsArtFolder}/{type}/Meshes";
            BuildingAssetBaker.EnsureFolderTree(meshFolder);

            var tempParent = new GameObject($"__BakeUnitTemp_{type}");
            try
            {
                ToyUnitRig rig = ToyUnitFactory.Build(
                    type,
                    Faction.Blue,
                    tempParent.transform,
                    preferPrefab: false,
                    combineJoints: false);

                if (rig == null || rig.Root == null)
                {
                    throw new InvalidOperationException($"ToyUnitFactory returned null for {type}.");
                }

                GameObject rootGo = rig.Root.gameObject;
                rootGo.name = type.ToString();

                foreach (Collider col in rootGo.GetComponentsInChildren<Collider>(true))
                {
                    if (col != null) UnityEngine.Object.DestroyImmediate(col);
                }

                var matCache = new Dictionary<Material, Material>();
                var texCache = new Dictionary<Texture2D, Texture2D>();
                var meshCache = new Dictionary<Mesh, Mesh>();
                var usedMeshNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                Renderer[] renderers = rootGo.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    Renderer rend = renderers[r];
                    if (rend == null) continue;
                    Material[] mats = rend.sharedMaterials;
                    if (mats == null || mats.Length == 0) continue;

                    bool changed = false;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        Material persisted = BuildingAssetBaker.PersistMaterialWithResolver(
                            mats[m],
                            matCache,
                            texCache,
                            (mat, tex) => ResolveUnitMaterialPath(type, mat, tex));
                        if (persisted != null && persisted != mats[m])
                        {
                            mats[m] = persisted;
                            changed = true;
                        }
                    }

                    if (changed)
                    {
                        rend.sharedMaterials = mats;
                    }
                }

                MeshFilter[] filters = rootGo.GetComponentsInChildren<MeshFilter>(true);
                for (int f = 0; f < filters.Length; f++)
                {
                    MeshFilter mf = filters[f];
                    if (mf == null || mf.sharedMesh == null) continue;
                    Mesh persistedMesh = BuildingAssetBaker.PersistMesh(mf.sharedMesh, meshFolder, meshCache, usedMeshNames);
                    if (persistedMesh != null && persistedMesh != mf.sharedMesh)
                    {
                        mf.sharedMesh = persistedMesh;
                    }
                }

                var vp = rootGo.GetComponent<UnitVisualPrefab>();
                if (vp == null)
                {
                    vp = rootGo.AddComponent<UnitVisualPrefab>();
                }
                vp.unitType = type;
                vp.bodyPivot = rig.BodyPivot;
                vp.torso = rig.Torso;
                vp.head = rig.Head;
                vp.leftArm = rig.LeftArm;
                vp.rightArm = rig.RightArm;
                vp.leftLeg = rig.LeftLeg;
                vp.rightLeg = rig.RightLeg;
                vp.carryAnchor = rig.CarryAnchor;

                vp.axeObj = rig.AxeObj;
                vp.pickaxeObj = rig.PickaxeObj;
                vp.hammerObj = rig.HammerObj;
                vp.sawObj = rig.SawObj;
                vp.bowObj = rig.BowObj;
                vp.swordObj = rig.SwordObj;
                vp.shieldObj = rig.ShieldObj;
                vp.scytheObj = rig.ScytheObj;
                vp.fishingRodObj = rig.FishingRodObj;
                vp.fishingLineObj = rig.FishingLineObj;
                vp.spyglassObj = rig.SpyglassObj;
                vp.walkingStaffObj = rig.WalkingStaffObj;
                vp.woodcutterHat = rig.WoodcutterHat;
                vp.stonemasonHat = rig.StonemasonHat;

                vp.carriedLog = rig.CarriedLog;
                vp.carriedStone = rig.CarriedStone;
                vp.carriedFood = rig.CarriedFood;
                vp.carriedWheat = rig.CarriedWheat;
                vp.carriedFish = rig.CarriedFish;

                vp.factionTintSlots = ScanFactionTintSlots(rootGo);
                vp.ResetPoseToNeutral();
                ToyUnitFactory.SetCarriedVisual(rig, null, type);

                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(rootGo, prefabPath);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[UnitAssetBaker] Baked {type} -> {prefabPath}");
                return savedPrefab;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempParent);
            }
        }

        public static void PrepareInstanceForPrefabSave(GameObject instanceRoot)
        {
            if (instanceRoot == null) return;

            var vp = instanceRoot.GetComponent<UnitVisualPrefab>();
            if (vp == null)
            {
                vp = instanceRoot.AddComponent<UnitVisualPrefab>();
            }

            vp.StripChildColliders();
            vp.ResetPoseToNeutral();
            ToyUnitFactory.SetCarriedVisual(vp.ToUnitRig(), null, vp.unitType);
            vp.RefreshAppearanceReferences();
            vp.ApplyAppearance(UnitGender.Male, 0);

            var handled = new HashSet<(Renderer, int)>();
            if (vp.factionTintSlots != null)
            {
                for (int i = 0; i < vp.factionTintSlots.Length; i++)
                {
                    UnitFactionTintSlot slot = vp.factionTintSlots[i];
                    if (slot.renderer == null || slot.materialIndex < 0) continue;
                    Material[] mats = slot.renderer.sharedMaterials;
                    if (mats == null || slot.materialIndex >= mats.Length) continue;

                    Material blueAsset = AssetDatabase.LoadAssetAtPath<Material>(GetBlueFactionMaterialPath(vp.unitType, slot.style));
                    if (blueAsset != null)
                    {
                        mats[slot.materialIndex] = blueAsset;
                        slot.renderer.sharedMaterials = mats;
                    }
                    handled.Add((slot.renderer, slot.materialIndex));
                }
            }

            Renderer[] allRenderers = instanceRoot.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < allRenderers.Length; r++)
            {
                Renderer rend = allRenderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;

                Material[] mats = rend.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;
                bool changed = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (handled.Contains((rend, m)) || mats[m] == null) continue;
                    if (UnitVisualPrefab.TryInferFactionStyle(mats[m].name, out UnitFactionMaterialStyle style))
                    {
                        Material blueAsset = AssetDatabase.LoadAssetAtPath<Material>(GetBlueFactionMaterialPath(vp.unitType, style));
                        if (blueAsset != null)
                        {
                            mats[m] = blueAsset;
                            changed = true;
                        }
                    }
                }
                if (changed)
                {
                    rend.sharedMaterials = mats;
                }
            }

            vp.factionTintSlots = ScanFactionTintSlots(instanceRoot);
            EditorUtility.SetDirty(vp);
        }

        private static string ResolveUnitMaterialPath(UnitType type, Material mat, Texture2D persistedTex)
        {
            if (UnitVisualPrefab.TryInferFactionStyle(mat.name, out UnitFactionMaterialStyle style))
            {
                return GetBlueFactionMaterialPath(type, style);
            }

            return BuildingAssetBaker.ResolveSharedMaterialAssetPath(mat, persistedTex);
        }

        private static UnitFactionTintSlot[] ScanFactionTintSlots(GameObject root)
        {
            var slots = new List<UnitFactionTintSlot>();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;
                Material[] mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null) continue;
                    if (UnitVisualPrefab.TryInferFactionStyle(mat.name, out UnitFactionMaterialStyle style))
                    {
                        slots.Add(new UnitFactionTintSlot
                        {
                            renderer = rend,
                            materialIndex = m,
                            style = style
                        });
                    }
                }
            }
            return slots.ToArray();
        }
    }
}
