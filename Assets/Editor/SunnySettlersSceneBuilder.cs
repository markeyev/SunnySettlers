using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SunnySettlers.Bootstrap;
using SunnySettlers.Core;

namespace SunnySettlers.Editor
{
    public static class SunnySettlersSceneBuilder
    {
        [MenuItem("SunnySettlers/Build & Save Main Scene")]
        public static string BuildAndSaveScene()
        {
            Directory.CreateDirectory("Assets/Materials");
            Directory.CreateDirectory("Assets/Settings");
            Directory.CreateDirectory("Assets/Scenes");

            // 1. Quality tier -> highest Desktop tier (PC)
            string[] qNames = QualitySettings.names;
            int pcTier = qNames.Length - 1;
            for (int i = 0; i < qNames.Length; i++)
            {
                if (qNames[i].Contains("PC") || qNames[i].Contains("High") || qNames[i].Contains("Ultra"))
                {
                    pcTier = i;
                }
            }
            QualitySettings.SetQualityLevel(pcTier, true);

            // Configure HDR & Shadow Distance on active URP asset
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urpAsset)
            {
                urpAsset.supportsHDR = true;
                urpAsset.shadowDistance = 120f;
                EditorUtility.SetDirty(urpAsset);
            }

            // 2. Create & save custom Palette Skybox material
            Shader skyShader = Shader.Find("SunnySettlers/SunnyToySkybox");
            Material skyMat = new Material(skyShader);
            skyMat.SetColor("_ZenithColor", Palette.SkyZenith);
            skyMat.SetColor("_HorizonColor", Palette.SkyHorizon);
            skyMat.SetColor("_GroundColor", Palette.MeadowAlt);
            skyMat.SetColor("_SunColor", Palette.SunWarm);
            skyMat.SetVector("_SunDir", new Vector4(0.45f, 0.72f, 0.35f, 0f));
            AssetDatabase.CreateAsset(skyMat, "Assets/Materials/SunnyToySkybox.mat");

            // 3. Create & save Volume Profile (ACES Tonemapping, Bloom, Vignette, ColorAdjustments)
            string profilePath = "Assets/Settings/SunnyDioramaVolumeProfile.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath) != null)
            {
                AssetDatabase.DeleteAsset(profilePath);
            }
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            AssetDatabase.AddObjectToAsset(tone, profile);

            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.28f);
            bloom.threshold.Override(1.08f);
            AssetDatabase.AddObjectToAsset(bloom, profile);

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.18f);
            vignette.color.Override(Palette.ShadowSlate);
            AssetDatabase.AddObjectToAsset(vignette, profile);

            var colorAdj = profile.Add<ColorAdjustments>(true);
            colorAdj.saturation.Override(10f);
            colorAdj.contrast.Override(6f);
            AssetDatabase.AddObjectToAsset(colorAdj, profile);

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // 4. Author clean MainGame.unity scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;

            // Key Sun Light
            var lightObj = new GameObject("SunKeyLight");
            var light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = Palette.SunWarm;
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.78f;
            lightObj.transform.rotation = Quaternion.Euler(46f, -32f, 0f);

            // Global Post-Process Volume
            var volObj = new GameObject("GlobalVolume");
            var vol = volObj.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;

            // Main Camera
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.farClipPlane = 260f;
            var camData = camObj.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            // Bootstrap
            var bootObj = new GameObject("GameBootstrap");
            bootObj.AddComponent<SceneBootstrap>();

            string scenePath = "Assets/Scenes/MainGame.unity";
            EditorSceneManager.SaveScene(scene, scenePath);

            // 5. Build Settings & Desktop Player Settings
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(scenePath, true)
            };

            PlayerSettings.companyName = "SunnySettlersStudio";
            PlayerSettings.productName = "Sunny Settlers";
            PlayerSettings.runInBackground = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return $"Built {scenePath} | Quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }
    }
}
