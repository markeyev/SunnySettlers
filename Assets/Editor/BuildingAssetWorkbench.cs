using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using SunnySettlers.Core;
using SunnySettlers.Visuals;

namespace SunnySettlers.Editor
{
    /// <summary>
    /// Manages the AssetWorkbench.unity studio scene for interactive co-editing of building prefabs
    /// alongside a MainGame-matched lighting setup, footprint ring, and scale-reference settler.
    /// </summary>
    public static class BuildingAssetWorkbench
    {
        public const string WorkbenchScenePath = "Assets/Scenes/AssetWorkbench.unity";
        private const string ActiveAssetRootName = "ActiveAssetRoot";
        private const string FootprintRingName = "FootprintRing";
        private const string ScaleRefName = "ScaleRef_Settler";

        public static void OpenOrCreateWorkbenchScene()
        {
            if (File.Exists(WorkbenchScenePath))
            {
                Scene active = SceneManager.GetActiveScene();
                if (!active.IsValid() || active.path != WorkbenchScenePath)
                {
                    EditorSceneManager.OpenScene(WorkbenchScenePath, OpenSceneMode.Single);
                }
                EnsureWorkbenchEnvironment();
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EnsureWorkbenchEnvironment();
            EditorSceneManager.SaveScene(scene, WorkbenchScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[BuildingAssetWorkbench] Created {WorkbenchScenePath}");
        }

        public static GameObject LoadBuildingOnWorkbench(BuildingType type, bool bakeIfMissing = false)
        {
            OpenOrCreateWorkbenchScene();

            Transform root = GetOrCreateActiveRoot();
            ClearActiveRoot(root);

            if (bakeIfMissing && !BuildingAssetBaker.HasBakedPrefab(type))
            {
                BuildingAssetBaker.BakeBuildingToPrefab(type, overwrite: true);
            }

            GameObject instance = null;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BuildingAssetBaker.GetPrefabPath(type));
            if (prefab != null)
            {
                instance = PrefabUtility.InstantiatePrefab(prefab, root) as GameObject;
                if (instance != null)
                {
                    var vp = instance.GetComponent<BuildingVisualPrefab>();
                    if (vp != null)
                    {
                        vp.ApplyFaction(Faction.Blue);
                        if (vp.VariantCount > 0)
                        {
                            vp.ApplyVariant(0);
                        }
                    }
                    BuildingVisualRefs refs = vp != null ? vp.ToVisualRefs() : null;
                    if (refs != null)
                    {
                        ToyBuildingFactory.SetVisibleStage(refs, BuildingState.Complete, 1f);
                    }
                }
            }
            else
            {
                BuildingVisualRefs procRefs = ToyBuildingFactory.Build(type, Faction.Blue, root, preferPrefab: false, combineStages: false);
                if (procRefs != null && procRefs.Root != null)
                {
                    procRefs.Root.name = $"{type}_ProceduralPreview_ClickBakeToEdit";
                    ToyBuildingFactory.SetVisibleStage(procRefs, BuildingState.Complete, 1f);
                    instance = procRefs.Root;
                }
            }

            UpdateFootprintRingDiameter(GameConfig.GetSpec(type).FootprintRadius * 2f);
            PositionScaleRef(new Vector3(3.2f, 0f, 0f), Quaternion.Euler(0f, -25f, 0f));

            if (instance != null)
            {
                Selection.activeGameObject = instance;
                FrameObjectInSceneView(instance);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return instance;
        }

        public static GameObject LoadUnitOnWorkbench(UnitType type, bool bakeIfMissing = false)
        {
            OpenOrCreateWorkbenchScene();

            Transform root = GetOrCreateActiveRoot();
            ClearActiveRoot(root);

            if (bakeIfMissing && !UnitAssetBaker.HasBakedPrefab(type))
            {
                UnitAssetBaker.BakeUnitToPrefab(type, overwrite: true);
            }

            GameObject instance = null;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(UnitAssetBaker.GetPrefabPath(type));
            if (prefab != null)
            {
                instance = PrefabUtility.InstantiatePrefab(prefab, root) as GameObject;
                if (instance != null)
                {
                    var vp = instance.GetComponent<UnitVisualPrefab>();
                    if (vp != null)
                    {
                        vp.ApplyFaction(Faction.Blue);
                        vp.ResetPoseToNeutral();
                        vp.ApplyAppearance(UnitGender.Male, 0);
                    }
                }
            }
            else
            {
                ToyUnitRig procRig = ToyUnitFactory.Build(type, Faction.Blue, root, preferPrefab: false, combineJoints: false);
                if (procRig != null && procRig.Root != null)
                {
                    procRig.Root.gameObject.name = $"{type}_ProceduralPreview_ClickBakeToEdit";
                    instance = procRig.Root.gameObject;
                }
            }

            UpdateFootprintRingDiameter(0.95f);
            PositionScaleRef(new Vector3(1.35f, 0f, 0f), Quaternion.Euler(0f, -15f, 0f));

            if (instance != null)
            {
                Selection.activeGameObject = instance;
                FrameUnitInSceneView(instance);
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            return instance;
        }

        public static string SaveActiveWorkbenchPrefab()
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            if (vp != null)
            {
                if (!PrefabUtility.IsPartOfPrefabInstance(vp.gameObject))
                {
                    return $"{vp.gameObject.name} is not connected to a prefab asset. Click 'Bake C# -> Editable Prefab' first.";
                }

                BuildingAssetBaker.PrepareInstanceForPrefabSave(vp.gameObject);
                PrefabUtility.ApplyPrefabInstance(vp.gameObject, InteractionMode.UserAction);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

                string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(vp.gameObject);
                Debug.Log($"[BuildingAssetWorkbench] Saved prefab edits -> {assetPath}");
                return $"Saved {vp.buildingType} edits -> {assetPath}";
            }

            if (FindActiveUnitVisualPrefab() != null)
            {
                return SaveActiveUnitPrefab();
            }

            return "No BuildingVisualPrefab or UnitVisualPrefab found under ActiveAssetRoot. Bake the asset to a prefab first.";
        }

        public static string SaveActiveUnitPrefab()
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null)
            {
                return "No UnitVisualPrefab found under ActiveAssetRoot. Bake the unit to a prefab first.";
            }

            if (!PrefabUtility.IsPartOfPrefabInstance(vp.gameObject))
            {
                return $"{vp.gameObject.name} is not connected to a prefab asset. Click 'Bake C# -> Editable Prefab' first.";
            }

            UnitAssetBaker.PrepareInstanceForPrefabSave(vp.gameObject);
            PrefabUtility.ApplyPrefabInstance(vp.gameObject, InteractionMode.UserAction);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());

            string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(vp.gameObject);
            Debug.Log($"[BuildingAssetWorkbench] Saved unit prefab edits -> {assetPath}");
            return $"Saved {vp.unitType} edits -> {assetPath}";
        }

        public static void SetPreviewStage(BuildingState state, float progress = 1f)
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            if (vp != null)
            {
                ToyBuildingFactory.SetVisibleStage(vp.ToVisualRefs(), state, progress);
                SceneView.RepaintAll();
                return;
            }

            // Fallback for unbaked procedural preview
            GameObject root = GameObject.Find(ActiveAssetRootName);
            if (root == null || root.transform.childCount == 0) return;
            Transform building = root.transform.GetChild(0);
            SetChildActive(building, "Stage0_Blueprint", state == BuildingState.Blueprint);
            SetChildActive(building, "Stage1_Foundation", state == BuildingState.UnderConstruction && progress < 0.45f);
            SetChildActive(building, "Stage2_Framing", state == BuildingState.UnderConstruction && progress >= 0.45f);
            SetChildActive(building, "Stage3_Complete", state == BuildingState.Complete);
            SetChildActive(building, "AssaultSite", state == BuildingState.AssaultContested);
            SceneView.RepaintAll();
        }

        public static void SetPreviewFaction(Faction faction)
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            if (vp == null) return;
            vp.ApplyFaction(faction);
            SceneView.RepaintAll();
        }

        public static int GetActiveBuildingVariantCount()
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            return vp != null ? vp.VariantCount : 0;
        }

        public static int GetActiveBuildingVariantIndex()
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            return vp != null ? vp.ActiveVariantIndex : -1;
        }

        public static int SetPreviewVariant(int variantIndex)
        {
            BuildingVisualPrefab vp = FindActiveBuildingVisualPrefab();
            if (vp == null || vp.VariantCount == 0) return -1;
            int resolved = vp.ApplyVariant(variantIndex);
            SceneView.RepaintAll();
            return resolved;
        }

        public static BuildingVisualPrefab FindActiveBuildingVisualPrefab()
        {
            GameObject root = GameObject.Find(ActiveAssetRootName);
            if (root == null) return null;
            return root.GetComponentInChildren<BuildingVisualPrefab>(true);
        }

        public static UnitVisualPrefab FindActiveUnitVisualPrefab()
        {
            GameObject root = GameObject.Find(ActiveAssetRootName);
            if (root == null) return null;
            return root.GetComponentInChildren<UnitVisualPrefab>(true);
        }

        public static void SetUnitPreviewFaction(Faction faction)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            vp.ApplyFaction(faction);
            SceneView.RepaintAll();
        }

        public static UnitGender GetActiveUnitGender()
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            return vp != null ? vp.ActiveGender : UnitGender.Male;
        }

        public static int GetActiveUnitLookCount()
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            return vp != null ? vp.LookVariantCount : 0;
        }

        public static int GetActiveUnitLookIndex()
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            return vp != null ? vp.ActiveLookIndex : -1;
        }

        public static void SetUnitPreviewGender(UnitGender gender)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            vp.ApplyAppearance(gender, Mathf.Max(0, vp.ActiveLookIndex));
            SceneView.RepaintAll();
        }

        public static int SetUnitPreviewLook(int lookIndex)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return -1;
            vp.ApplyAppearance(vp.ActiveGender, lookIndex);
            SceneView.RepaintAll();
            return vp.ActiveLookIndex;
        }

        public static void SetUnitPreviewCarry(ResourceType? cargo)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            ToyUnitFactory.SetCarriedVisual(vp.ToUnitRig(), cargo, vp.unitType);
            SceneView.RepaintAll();
        }

        public static void SetUnitPreviewGathererRole(GathererRole role)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            ToyUnitFactory.SetGathererKit(vp.ToUnitRig(), role);
            SceneView.RepaintAll();
        }

        public static void SetUnitPreviewBuilderHammer(bool useHammer)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            ToyUnitFactory.SetBuilderTool(vp.ToUnitRig(), useHammer);
            SceneView.RepaintAll();
        }

        public static void SetUnitPreviewFishingLine(bool active)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;
            ToyUnitFactory.SetFishingLineActive(vp.ToUnitRig(), active);
            SceneView.RepaintAll();
        }

        public static void SetUnitPreviewPose(string poseName)
        {
            UnitVisualPrefab vp = FindActiveUnitVisualPrefab();
            if (vp == null) return;

            vp.ResetPoseToNeutral();
            switch (poseName)
            {
                case "Walk":
                    SetRot(vp.leftLeg, -24f, 0f, 0f);
                    SetRot(vp.rightLeg, 24f, 0f, 0f);
                    SetRot(vp.leftArm, 22f, 0f, 0f);
                    SetRot(vp.rightArm, -22f, 0f, 0f);
                    SetRot(vp.torso, 4f, 0f, 0f);
                    break;
                case "Carry":
                    SetRot(vp.leftArm, -52f, 0f, 10f);
                    SetRot(vp.rightArm, -52f, 0f, -10f);
                    SetRot(vp.torso, 6f, 0f, 0f);
                    break;
                case "Swing":
                    SetRot(vp.torso, 14f, -18f, 0f);
                    SetRot(vp.rightArm, -118f, 0f, -12f);
                    SetRot(vp.leftArm, -35f, 14f, 18f);
                    SetRot(vp.leftLeg, -12f, 0f, 0f);
                    SetRot(vp.rightLeg, 14f, 0f, 0f);
                    break;
                case "Spyglass":
                    SetRot(vp.rightArm, -116f, -10f, 0f);
                    SetRot(vp.leftArm, 14f, 0f, 10f);
                    SetRot(vp.head, -6f, 6f, 0f);
                    break;
                case "Neutral":
                default:
                    break;
            }
            SceneView.RepaintAll();
        }

        public static string GetActiveBuildingSummary() => GetActiveAssetSummary();

        public static string GetActiveAssetSummary()
        {
            GameObject root = GameObject.Find(ActiveAssetRootName);
            if (root == null || root.transform.childCount == 0)
            {
                return "Workbench ActiveAssetRoot is empty.";
            }

            Transform active = root.transform.GetChild(0);
            var bvp = active.GetComponent<BuildingVisualPrefab>();
            var uvp = active.GetComponent<UnitVisualPrefab>();
            bool isPrefab = PrefabUtility.IsPartOfPrefabInstance(active.gameObject);
            string prefabPath = isPrefab ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(active.gameObject) : "(procedural preview)";
            int meshCount = active.GetComponentsInChildren<MeshFilter>(true).Length;
            int rendererCount = active.GetComponentsInChildren<Renderer>(true).Length;
            int childCount = active.GetComponentsInChildren<Transform>(true).Length - 1;

            Bounds bounds = CalculateHierarchyBounds(active.gameObject);
            string typeLabel = bvp != null ? bvp.buildingType.ToString() : (uvp != null ? uvp.unitType.ToString() : active.name);
            return $"Active={typeLabel} | Prefab={prefabPath} | Children={childCount} | Meshes={meshCount} | Renderers={rendererCount} | BoundsSize={bounds.size:F2} | Center={bounds.center:F2}";
        }

        private static void EnsureWorkbenchEnvironment()
        {
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SunnyToySkybox.mat");
            if (skyMat != null) RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;

            if (GameObject.Find("SunKeyLight") == null)
            {
                var lightObj = new GameObject("SunKeyLight");
                var light = lightObj.AddComponent<Light>();
                light.type = LightType.Directional;
                light.color = Palette.SunWarm;
                light.intensity = 1.25f;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.78f;
                lightObj.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            }

            if (GameObject.Find("GlobalVolume") == null)
            {
                VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SunnyDioramaVolumeProfile.asset");
                if (profile != null)
                {
                    var volObj = new GameObject("GlobalVolume");
                    var vol = volObj.AddComponent<Volume>();
                    vol.isGlobal = true;
                    vol.sharedProfile = profile;
                }
            }

            if (GameObject.Find("Main Camera") == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                var cam = camObj.AddComponent<Camera>();
                cam.fieldOfView = 45f;
                cam.farClipPlane = 260f;
                camObj.transform.position = new Vector3(6.5f, 5.4f, -6.5f);
                camObj.transform.LookAt(new Vector3(0f, 1.2f, 0f));
                var camData = camObj.AddComponent<UniversalAdditionalCameraData>();
                camData.renderPostProcessing = true;
            }

            if (GameObject.Find("WorkbenchTurntable") == null)
            {
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ground.name = "WorkbenchTurntable";
                ground.transform.position = new Vector3(0f, -0.05f, 0f);
                ground.transform.localScale = new Vector3(14f, 0.05f, 14f);
                Collider col = ground.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                Renderer r = ground.GetComponent<Renderer>();
                if (r != null) r.sharedMaterial = Palette.GetLit("WorkbenchGrass", Palette.MeadowGrass, 0.14f, 0f);
            }

            if (GameObject.Find(FootprintRingName) == null)
            {
                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = FootprintRingName;
                ring.transform.position = new Vector3(0f, 0.008f, 0f);
                ring.transform.localScale = new Vector3(4.0f, 0.004f, 4.0f);
                Collider col = ring.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
                Renderer r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    r.sharedMaterial = Palette.GetTransparent("WorkbenchFootprint", new Color(Palette.AccentGold.r, Palette.AccentGold.g, Palette.AccentGold.b, 0.28f));
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            if (GameObject.Find(ScaleRefName) == null)
            {
                var scaleParent = new GameObject(ScaleRefName);
                scaleParent.transform.position = new Vector3(3.2f, 0f, 0f);
                scaleParent.transform.rotation = Quaternion.Euler(0f, -25f, 0f);
                ToyUnitFactory.Build(UnitType.Carrier, Faction.Blue, scaleParent.transform);
            }

            if (GameObject.Find(ActiveAssetRootName) == null)
            {
                new GameObject(ActiveAssetRootName);
            }
        }

        private static Transform GetOrCreateActiveRoot()
        {
            Transform root = GameObject.Find(ActiveAssetRootName)?.transform;
            if (root == null)
            {
                root = new GameObject(ActiveAssetRootName).transform;
            }
            return root;
        }

        private static void ClearActiveRoot(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.DestroyImmediate(root.GetChild(i).gameObject);
            }
        }

        private static void UpdateFootprintRingDiameter(float diameter)
        {
            GameObject ring = GameObject.Find(FootprintRingName);
            if (ring == null) return;
            ring.transform.localScale = new Vector3(diameter, 0.004f, diameter);
        }

        private static void PositionScaleRef(Vector3 pos, Quaternion rot)
        {
            GameObject sr = GameObject.Find(ScaleRefName);
            if (sr == null) return;
            sr.transform.position = pos;
            sr.transform.rotation = rot;
        }

        private static void FrameObjectInSceneView(GameObject target)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null && SceneView.sceneViews.Count > 0)
            {
                view = SceneView.sceneViews[0] as SceneView;
            }
            if (view == null || target == null) return;

            Bounds b = CalculateHierarchyBounds(target);
            view.LookAt(b.center, Quaternion.Euler(28f, -38f, 0f), Mathf.Max(5.5f, b.extents.magnitude * 2.4f));
            view.Repaint();
        }

        private static void FrameUnitInSceneView(GameObject target)
        {
            SceneView view = SceneView.lastActiveSceneView;
            if (view == null && SceneView.sceneViews.Count > 0)
            {
                view = SceneView.sceneViews[0] as SceneView;
            }
            if (view == null || target == null) return;

            Bounds b = CalculateHierarchyBounds(target);
            view.LookAt(b.center, Quaternion.Euler(20f, 152f, 0f), Mathf.Max(1.65f, b.extents.magnitude * 2.6f));
            view.Repaint();
        }

        private static void SetRot(Transform t, float x, float y, float z)
        {
            if (t != null) t.localRotation = Quaternion.Euler(x, y, z);
        }

        private static Bounds CalculateHierarchyBounds(GameObject go)
        {
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(false);
            if (renderers.Length == 0)
            {
                renderers = go.GetComponentsInChildren<Renderer>(true);
            }

            bool hasBounds = false;
            Bounds total = new Bounds(go.transform.position, Vector3.one);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] is ParticleSystemRenderer) continue;
                if (!hasBounds)
                {
                    total = renderers[i].bounds;
                    hasBounds = true;
                }
                else
                {
                    total.Encapsulate(renderers[i].bounds);
                }
            }
            return total;
        }

        private static void SetChildActive(Transform parent, string childName, bool active)
        {
            Transform child = parent.Find(childName);
            if (child != null) child.gameObject.SetActive(active);
        }
    }
}
