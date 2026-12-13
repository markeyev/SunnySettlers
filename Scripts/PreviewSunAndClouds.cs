using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SunnySettlers.Core;
using SunnySettlers.Editor;
using SunnySettlers.Visuals;
using SunnySettlers.World;

public static class PreviewSunAndClouds
{
    private const string PreviewRootName = "WeatherPreview_World";
    private const string PreviewSkyMatName = "PreviewSunnyToySkybox_Temp";
    private const float MorningElapsedSeconds = 60f;
    private const float MiddayElapsedSeconds = 660f;
    private const float AfternoonElapsedSeconds = 1255f;
    private const float BaseAfternoonDriftSeconds = 52f;

    private static Material _previewSkyMat;
    private static bool _liveDriftActive;
    private static float _liveElapsedSeconds;
    private static float _liveDriftSeconds;
    private static double _lastEditorTickTime;
    private static double _lastRepaintTime;

    public static void SetupMorningPreview()
    {
        SetupAt(matchElapsedSeconds: MorningElapsedSeconds, cloudDriftSeconds: 18f, label: "Morning (East Sun ~25 deg)");
    }

    public static void SetupMiddayPreview()
    {
        SetupAt(matchElapsedSeconds: MiddayElapsedSeconds, cloudDriftSeconds: 36f, label: "Midday (Overhead ~45 deg)");
    }

    public static void SetupAfternoonPreview()
    {
        SetupAt(matchElapsedSeconds: AfternoonElapsedSeconds, cloudDriftSeconds: BaseAfternoonDriftSeconds, label: "Golden Afternoon (West Sun ~25 deg)");
    }

    public static void StepAfternoonDriftPreview()
    {
        SetupAt(matchElapsedSeconds: AfternoonElapsedSeconds, cloudDriftSeconds: BaseAfternoonDriftSeconds + 10f, label: "Golden Afternoon (+10s Cloud Drift)");
    }

    public static void StartLiveAfternoonPreview()
    {
        SetupAt(matchElapsedSeconds: AfternoonElapsedSeconds, cloudDriftSeconds: BaseAfternoonDriftSeconds, label: "Golden Afternoon (Live Cloud Drift)");
        _liveElapsedSeconds = AfternoonElapsedSeconds;
        _liveDriftSeconds = BaseAfternoonDriftSeconds;
        _lastEditorTickTime = EditorApplication.timeSinceStartup;
        _lastRepaintTime = _lastEditorTickTime;
        SetLiveDriftEnabled(true);
    }

    public static void ClearPreview()
    {
        SetLiveDriftEnabled(false);

        GameObject existing = GameObject.Find(PreviewRootName);
        if (existing != null)
            Object.DestroyImmediate(existing);

        if (_previewSkyMat != null)
        {
            if (RenderSettings.skybox == _previewSkyMat)
                RenderSettings.skybox = null;
            Object.DestroyImmediate(_previewSkyMat);
            _previewSkyMat = null;
        }
    }

    private static void SetLiveDriftEnabled(bool enabled)
    {
        if (_liveDriftActive == enabled)
            return;

        _liveDriftActive = enabled;
        if (enabled)
            EditorApplication.update += OnEditorLiveUpdate;
        else
            EditorApplication.update -= OnEditorLiveUpdate;
    }

    private static void OnEditorLiveUpdate()
    {
        if (!_liveDriftActive || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            SetLiveDriftEnabled(false);
            return;
        }

        GameObject root = GameObject.Find(PreviewRootName);
        if (root == null)
        {
            SetLiveDriftEnabled(false);
            return;
        }

        var weather = root.GetComponentInChildren<SunWeatherController>();
        if (weather == null || weather.BoundSunLight == null)
        {
            SetLiveDriftEnabled(false);
            return;
        }

        double now = EditorApplication.timeSinceStartup;
        float dt = Mathf.Clamp((float)(now - _lastEditorTickTime), 0f, 0.25f);
        _lastEditorTickTime = now;
        _liveDriftSeconds += dt;

        weather.ApplyAtTime(_liveElapsedSeconds, _liveDriftSeconds);
        if (now - _lastRepaintTime >= 0.05)
        {
            _lastRepaintTime = now;
            SceneView.RepaintAll();
        }
    }

    private static void SetupAt(float matchElapsedSeconds, float cloudDriftSeconds, string label)
    {
        BuildingAssetWorkbench.OpenOrCreateWorkbenchScene();

        // Hide BuildingAssetWorkbench showcase objects if present so island diorama is uncluttered
        string[] wbNames = { "WorkbenchStage", "ActiveBuildingPreview", "ActiveUnitPreview", "PreviewStage" };
        foreach (string n in wbNames)
        {
            var go = GameObject.Find(n);
            if (go != null)
                go.SetActive(false);
        }

        ClearPreview();
        EnsureQualitySupportsCookies();

        var root = new GameObject(PreviewRootName);

        // Build full seed-42 island (meadows, river, trees, stone outcrops, bridges, boats)
        var builderGo = new GameObject("WorldBuilder");
        builderGo.transform.SetParent(root.transform, false);
        var builder = builderGo.AddComponent<DioramaWorldBuilder>();
        builder.BuildWorld(42);
        builder.SetBridgesOpen(true, false);

        // Spawn sample Blue village & nearby units so shadow angles on buildings/units are clearly visible
        Vector3 th = builder.BlueTownHallPos;
        SpawnBuildingGrounded(root.transform, builder, "Prefabs/Buildings/TownHall", th, 0f, Faction.Blue, 3.6f);
        SpawnBuildingGrounded(root.transform, builder, "Prefabs/Buildings/Woodcutter", th + new Vector3(-9.5f, 0f, 6.5f), 25f, Faction.Blue, 2.0f);
        SpawnBuildingGrounded(root.transform, builder, "Prefabs/Buildings/PathfinderLodge", th + new Vector3(11.0f, 0f, -4.5f), -18f, Faction.Blue, 2.1f);
        SpawnBuildingGrounded(root.transform, builder, "Prefabs/Buildings/MilitiaGarrison", th + new Vector3(11.5f, 0f, 8.5f), -35f, Faction.Blue, 2.5f);
        SpawnBuildingGrounded(root.transform, builder, "Prefabs/Buildings/DefenseTower", th + new Vector3(18.5f, 0f, 15.0f), 15f, Faction.Blue, 1.8f);

        SpawnUnitGrounded(root.transform, builder, "Prefabs/Units/Pathfinder", th + new Vector3(4.2f, 0f, 3.8f), 40f, Faction.Blue);
        SpawnUnitGrounded(root.transform, builder, "Prefabs/Units/Woodcutter", th + new Vector3(-5.0f, 0f, 4.5f), -70f, Faction.Blue);
        SpawnUnitGrounded(root.transform, builder, "Prefabs/Units/Soldier", th + new Vector3(14.5f, 0f, 12.0f), 30f, Faction.Blue);
        SpawnUnitGrounded(root.transform, builder, "Prefabs/Units/Builder", th + new Vector3(7.0f, 0f, -2.5f), -15f, Faction.Blue);

        // Locate / prepare SunKeyLight
        Light sunLight = FindOrEnsureSunLight(root.transform);
        Material skyMat = EnsurePreviewSkyboxMaterial();

        var weatherGo = new GameObject("SunWeatherController");
        weatherGo.transform.SetParent(root.transform, false);
        var weather = weatherGo.AddComponent<SunWeatherController>();
        weather.SetPreviewHoldOverride(true);
        weather.Bind(sunLight, skyMat, ensureCloudCookie: true);
        weather.ApplyAtTime(matchElapsedSeconds, cloudDriftSeconds);

        // Frame SceneView over Blue village + surrounding hills, trees, rocks, and valley
        Vector3 focus = th + new Vector3(9f, 1.2f, 8f);
        FrameSceneView(focus, Quaternion.Euler(34f, 26f, 0f), 22f);

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.IsValid())
            EditorSceneManager.MarkSceneDirty(scene);

        SunWeatherState st = SunWeatherController.EvaluateSunState(matchElapsedSeconds);
        Debug.Log($"[WeatherPreview] {label} | Pitch={st.PitchDegrees:F1} deg, Yaw={st.YawDegrees:F1} deg, SunColor={st.SunColor}, CookieSize={sunLight.GetUniversalAdditionalLightData().lightCookieSize}, CookieOffset={sunLight.GetUniversalAdditionalLightData().lightCookieOffset}");
    }

    private static void EnsureQualitySupportsCookies()
    {
        var current = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
        if (current != null && current.supportsLightCookies)
            return;

        // Switch to Medium/High preset if available so Scene View renders directional light cookies
        for (int i = QualitySettings.names.Length - 1; i >= 0; i--)
        {
            var rp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
            if (rp != null && rp.supportsLightCookies)
            {
                QualitySettings.SetQualityLevel(i, applyExpensiveChanges: false);
                return;
            }
        }
    }

    private static Light FindOrEnsureSunLight(Transform parent)
    {
        Light found = null;
        var named = GameObject.Find("SunKeyLight");
        if (named != null)
            found = named.GetComponent<Light>();

        if (found == null)
        {
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                {
                    found = l;
                    break;
                }
            }
        }

        if (found == null)
        {
            var go = new GameObject("PreviewSunKeyLight");
            go.transform.SetParent(parent, false);
            found = go.AddComponent<Light>();
            found.type = LightType.Directional;
        }

        found.enabled = true;
        found.shadows = LightShadows.Soft;
        return found;
    }

    private static Material EnsurePreviewSkyboxMaterial()
    {
        if (_previewSkyMat == null)
        {
            Shader skyShader = Shader.Find("SunnySettlers/SunnyToySkybox");
            Material template = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/SunnyToySkybox.mat");
            if (template != null)
            {
                _previewSkyMat = new Material(template);
            }
            else if (skyShader != null)
            {
                _previewSkyMat = new Material(skyShader);
                _previewSkyMat.SetColor("_ZenithColor", new Color(0.29f, 0.61f, 0.90f, 1f));
                _previewSkyMat.SetColor("_HorizonColor", new Color(0.84f, 0.94f, 0.99f, 1f));
                _previewSkyMat.SetColor("_GroundColor", new Color(0.24f, 0.43f, 0.56f, 1f));
                _previewSkyMat.SetColor("_SunColor", new Color(1.00f, 0.96f, 0.82f, 1f));
                _previewSkyMat.SetFloat("_SunSize", 0.045f);
            }

            if (_previewSkyMat != null)
            {
                _previewSkyMat.name = PreviewSkyMatName;
                _previewSkyMat.hideFlags = HideFlags.DontSave;
            }
        }

        if (_previewSkyMat != null)
            RenderSettings.skybox = _previewSkyMat;

        return _previewSkyMat;
    }

    private static void SpawnBuildingGrounded(Transform parent, DioramaWorldBuilder builder, string resourcePath, Vector3 xzPos, float yaw, Faction faction, float footprint)
    {
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null)
            return;

        float y = builder.SampleBuildingBaseHeight(xzPos.x, xzPos.z, footprint);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null)
            inst = Object.Instantiate(prefab, parent);

        inst.transform.position = new Vector3(xzPos.x, y, xzPos.z);
        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        var vp = inst.GetComponent<BuildingVisualPrefab>();
        if (vp != null)
        {
            if (vp.stage0Blueprint != null) vp.stage0Blueprint.SetActive(false);
            if (vp.stage1Foundation != null) vp.stage1Foundation.SetActive(false);
            if (vp.stage2Framing != null) vp.stage2Framing.SetActive(false);
            if (vp.stage3Complete != null) vp.stage3Complete.SetActive(true);
            if (vp.assaultFlagRoot != null) vp.assaultFlagRoot.SetActive(false);
            vp.ApplyFaction(faction);
        }
    }

    private static void SpawnUnitGrounded(Transform parent, DioramaWorldBuilder builder, string resourcePath, Vector3 xzPos, float yaw, Faction faction)
    {
        var prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null)
            return;

        float y = builder.SampleHeight(xzPos.x, xzPos.z);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null)
            inst = Object.Instantiate(prefab, parent);

        inst.transform.position = new Vector3(xzPos.x, y, xzPos.z);
        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        var uvp = inst.GetComponent<UnitVisualPrefab>();
        if (uvp != null)
            uvp.ApplyFaction(faction);
    }

    private static void FrameSceneView(Vector3 focus, Quaternion rotation, float size)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null && SceneView.sceneViews.Count > 0)
            view = SceneView.sceneViews[0] as SceneView;

        if (view != null)
        {
            view.in2DMode = false;
            view.sceneLighting = true;
            view.LookAtDirect(focus, rotation, size);
            view.Repaint();
        }
        SceneView.RepaintAll();
    }
}
