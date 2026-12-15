using System.IO;
using UnityEditor;
using UnityEditor.Build;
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
        public static void BuildAndSaveSceneBatch()
        {
            string summary = BuildAndSaveScene();
            Debug.Log($"[SunnySettlersSceneBuilder] {summary}");
        }

        [MenuItem("SunnySettlers/Build Linux Dedicated Server")]
        public static void BuildLinuxDedicatedServerBatch()
        {
            BuildTarget prevTarget = EditorUserBuildSettings.activeBuildTarget;
            StandaloneBuildSubtarget prevSubtarget = EditorUserBuildSettings.standaloneBuildSubtarget;
            try
            {
                Directory.CreateDirectory("Builds/Server");
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/MainGame.unity" },
                    locationPathName = "Builds/Server/SunnySettlers.x86_64",
                    target = BuildTarget.StandaloneLinux64,
                    subtarget = (int)StandaloneBuildSubtarget.Server,
                    options = BuildOptions.None
                };

                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    throw new System.Exception($"Linux Dedicated Server build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
                }

                Debug.Log($"[SunnySettlersSceneBuilder] Linux Dedicated Server built cleanly ({report.summary.totalSize} bytes)");
            }
            finally
            {
                EditorUserBuildSettings.standaloneBuildSubtarget = prevSubtarget == StandaloneBuildSubtarget.Server
                    ? StandaloneBuildSubtarget.Player
                    : prevSubtarget;
                if (prevTarget != BuildTarget.StandaloneLinux64)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, prevTarget);
                }
            }
        }

        [MenuItem("SunnySettlers/Build WebGL (itch.io)")]
        public static void BuildWebGLBatch()
        {
            BuildTarget prevTarget = EditorUserBuildSettings.activeBuildTarget;
            try
            {
                if (prevTarget != BuildTarget.WebGL)
                {
                    if (!EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                    {
                        throw new System.Exception("Failed to switch active build target to WebGL before building.");
                    }
                }

                Directory.CreateDirectory("Builds/WebGL");
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { "Assets/Scenes/MainGame.unity" },
                    locationPathName = "Builds/WebGL",
                    target = BuildTarget.WebGL,
                    options = BuildOptions.None
                };

                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                {
                    throw new System.Exception($"WebGL build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
                }

                Debug.Log($"[SunnySettlersSceneBuilder] WebGL built cleanly ({report.summary.totalSize} bytes)");
            }
            finally
            {
                if (prevTarget != BuildTarget.WebGL)
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, prevTarget);
                }
            }
        }

        [MenuItem("SunnySettlers/Build & Save Main Scene")]
        public static string BuildAndSaveScene()
        {
            Directory.CreateDirectory("Assets/Materials");
            Directory.CreateDirectory("Assets/Resources/BaseMaterials");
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

            // 2. Create & save custom Palette Skybox + Base URP Materials (so builds never strip shaders)
            Shader skyShader = Shader.Find("SunnySettlers/SunnyToySkybox");
            string skyPath = "Assets/Materials/SunnyToySkybox.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(skyPath) != null) AssetDatabase.DeleteAsset(skyPath);
            Material skyMat = new Material(skyShader);
            skyMat.SetColor("_ZenithColor", Palette.SkyZenith);
            skyMat.SetColor("_HorizonColor", Palette.SkyHorizon);
            skyMat.SetColor("_GroundColor", Palette.MeadowAlt);
            skyMat.SetColor("_SunColor", Palette.SunWarm);
            skyMat.SetVector("_SunDir", new Vector4(0.45f, 0.72f, 0.35f, 0f));
            AssetDatabase.CreateAsset(skyMat, skyPath);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            Shader urpUnlit = Shader.Find("Universal Render Pipeline/Unlit");

            Material baseLit = SaveBaseMaterial("Assets/Resources/BaseMaterials/BaseUrpLit.mat", urpLit, mat =>
            {
                mat.SetColor("_BaseColor", Palette.PureWhitePreserve);
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                mat.SetFloat("_Smoothness", 0.28f);
            });

            Material baseLitEmissive = SaveBaseMaterial("Assets/Resources/BaseMaterials/BaseUrpLitEmissive.mat", urpLit, mat =>
            {
                mat.SetColor("_BaseColor", Palette.WindowWarm);
                mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Palette.WindowWarm * 0.5f);
            });

            Material baseLitTransparent = SaveBaseMaterial("Assets/Resources/BaseMaterials/BaseUrpLitTransparent.mat", urpLit, mat =>
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_AlphaClip", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.5f));
            });

            Material baseUnlit = SaveBaseMaterial("Assets/Resources/BaseMaterials/BaseUrpUnlit.mat", urpUnlit, mat =>
            {
                mat.SetColor("_BaseColor", Palette.TeamBlue);
            });

            Shader islandShader = Shader.Find("SunnySettlers/SunnyIslandTerrain");
            if (islandShader != null)
            {
                SaveBaseMaterial("Assets/Resources/BaseMaterials/BaseIslandTerrain.mat", islandShader, mat =>
                {
                    mat.SetColor("_BaseColor", Palette.PureWhitePreserve);
                });
            }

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
            VolumeProfile loadedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            Material loadedSkyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);

            // 4. Author clean MainGame.unity scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = loadedSkyMat;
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
            vol.sharedProfile = loadedProfile;

            // Main Camera
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.farClipPlane = 260f;
            var camData = camObj.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;

            // Bootstrap + wire serialized base URP materials so player builds never strip shaders
            var bootObj = new GameObject("GameBootstrap");
            var bootComp = bootObj.AddComponent<SceneBootstrap>();
            var so = new SerializedObject(bootComp);
            so.FindProperty("baseLitMaterial").objectReferenceValue = baseLit;
            so.FindProperty("baseLitEmissiveMaterial").objectReferenceValue = baseLitEmissive;
            so.FindProperty("baseLitTransparentMaterial").objectReferenceValue = baseLitTransparent;
            so.FindProperty("baseUnlitMaterial").objectReferenceValue = baseUnlit;
            so.ApplyModifiedPropertiesWithoutUndo();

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

        [MenuItem("SunnySettlers/Apply itch.io Release Player Settings")]
        public static void ApplyItchReleasePlayerSettings()
        {
            PlayerSettings.companyName = "SunnySettlersStudio";
            PlayerSettings.productName = "Sunny Settlers";
            if (string.IsNullOrWhiteSpace(PlayerSettings.bundleVersion))
            {
                PlayerSettings.bundleVersion = "0.28.1";
            }
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.sunnysettlersstudio.sunnysettlers");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.sunnysettlersstudio.sunnysettlers");

            const string iconPath = "Assets/Textures/AppIcon.png";
            if (File.Exists(iconPath))
            {
                AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
                var importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
                if (importer != null)
                {
                    bool changed = false;
                    if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
                    if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; changed = true; }
                    if (!importer.isReadable) { importer.isReadable = true; changed = true; }
                    if (changed) importer.SaveAndReimport();
                }

                Texture2D iconTex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
                if (iconTex != null)
                {
                    PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { iconTex }, IconKind.Any);
                }
            }

            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            PlayerSettings.WebGL.template = "PROJECT:ItchResponsive";

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SunnySettlersSceneBuilder] Applied itch.io PlayerSettings (bundleVersion={PlayerSettings.bundleVersion}, id={PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Standalone)}, WebGLTemplate={PlayerSettings.WebGL.template})");
        }

        private static Material SaveBaseMaterial(string assetPath, Shader shader, System.Action<Material> configure)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null)
            {
                AssetDatabase.DeleteAsset(assetPath);
            }
            var mat = new Material(shader);
            configure?.Invoke(mat);
            AssetDatabase.CreateAsset(mat, assetPath);
            AssetDatabase.SaveAssets();
            return AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        }
    }
}
