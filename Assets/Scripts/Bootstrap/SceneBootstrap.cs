using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SunnySettlers.Audio;
using SunnySettlers.CameraRig;
using SunnySettlers.Core;
using SunnySettlers.Gameplay;
using SunnySettlers.Networking;
using SunnySettlers.UI;
using SunnySettlers.World;

namespace SunnySettlers.Bootstrap
{
    /// <summary>
    /// Deterministic scene composition entry point creating and wiring every game subsystem cleanly.
    /// </summary>
    public class SceneBootstrap : MonoBehaviour
    {
        [SerializeField] private Material baseLitMaterial;
        [SerializeField] private Material baseLitEmissiveMaterial;
        [SerializeField] private Material baseLitTransparentMaterial;
        [SerializeField] private Material baseUnlitMaterial;

        private void Awake()
        {
            Palette.SetBaseMaterials(baseLitMaterial, baseLitEmissiveMaterial, baseLitTransparentMaterial, baseUnlitMaterial);

            EnsureAtmosphereDefaults();
            EnsureSunWeather();
            EnsureMainCamera();
            EnsureEventSystem();

            var gmObj = new GameObject("GameManager");
            gmObj.AddComponent<GameManager>();

            var audioObj = new GameObject("ToyAudioManager");
            audioObj.AddComponent<ToyAudioManager>();

            var worldObj = new GameObject("DioramaWorld");
            var world = worldObj.AddComponent<DioramaWorldBuilder>();
            world.BuildWorld();

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                DioramaCameraController camCtrl = mainCam.GetComponent<DioramaCameraController>();
                if (camCtrl != null) camCtrl.SetWorld(world);
            }

            var terrObj = new GameObject("TerritorySystem");
            var terr = terrObj.AddComponent<TerritorySystem>();
            terr.Initialize(world);

            var fogObj = new GameObject("FogOfWarSystem");
            var fog = fogObj.AddComponent<FogOfWarSystem>();
            fog.Initialize(world, terr);
            terr.SetFogOfWar(fog);

            var dirObj = new GameObject("SettlementDirector");
            var director = dirObj.AddComponent<SettlementDirector>();
            director.Initialize(world, terr, fog);

            var ambient = worldObj.AddComponent<AmbientAnimationSystem>();
            ambient.Initialize(world, fog, director);

            var aiObj = new GameObject("EnemyAIController");
            // Red first so FindAnyObjectByType<EnemyAIController>() consistently returns Red AI in 1v1 tests
            Faction[] aiOrder = { Faction.Red, Faction.Gold, Faction.Purple, Faction.Blue };
            for (int f = 0; f < aiOrder.Length; f++)
            {
                var aiCtrl = aiObj.AddComponent<EnemyAIController>();
                aiCtrl.Initialize(director, aiOrder[f]);
            }

            var placeObj = new GameObject("BuildPlacementController");
            var placement = placeObj.AddComponent<BuildPlacementController>();
            placement.Initialize(director);

            var mmObj = new GameObject("MatchmakingClient");
            mmObj.AddComponent<MatchmakingClient>();

            var uiObj = new GameObject("GameShellCanvas");
            var shellUi = uiObj.AddComponent<GameShellUI>();
            shellUi.Initialize(null, director, placement);

            DedicatedServerLaunchConfig dedicatedCfg = DedicatedServerArgsParser.Parse(DedicatedServerArgsParser.SafeGetCommandLineArgs());
            var dsObj = new GameObject("DedicatedServerBootstrap");
            var dsBoot = dsObj.AddComponent<DedicatedServerBootstrap>();
            dsBoot.Initialize(dedicatedCfg);

            var e2eObj = new GameObject("DedicatedE2EClientDriver");
            e2eObj.AddComponent<DedicatedE2EClientDriver>();
        }

        private void EnsureAtmosphereDefaults()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.FogMist;
            RenderSettings.fogDensity = 0.0018f;
        }

        private void EnsureSunWeather()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;

            Light sunLight = null;
            GameObject namedSun = GameObject.Find("SunKeyLight");
            if (namedSun != null)
                sunLight = namedSun.GetComponent<Light>();

            if (sunLight == null)
            {
                foreach (Light l in FindObjectsByType<Light>())
                {
                    if (l.type == LightType.Directional && l.gameObject.activeInHierarchy)
                    {
                        sunLight = l;
                        break;
                    }
                }
            }

            if (sunLight == null)
                return;

            Material runtimeSky = RenderSettings.skybox;
            if (runtimeSky != null && !runtimeSky.name.StartsWith("RuntimeSunnyToySkybox"))
            {
                runtimeSky = new Material(runtimeSky)
                {
                    name = "RuntimeSunnyToySkybox",
                    hideFlags = HideFlags.DontSave
                };
                RenderSettings.skybox = runtimeSky;
            }

            var weatherObj = new GameObject("SunWeatherController");
            var weather = weatherObj.AddComponent<SunWeatherController>();
            weather.Bind(sunLight, runtimeSky, ensureCloudCookie: true);
            weather.ApplyAtTime(190f, 0f);
        }

        private void EnsureMainCamera()
        {
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                mainCam = camObj.AddComponent<Camera>();
            }

            if (mainCam.GetComponent<DioramaCameraController>() == null)
            {
                mainCam.gameObject.AddComponent<DioramaCameraController>();
            }

            var mainData = mainCam.GetUniversalAdditionalCameraData();
            mainData.renderPostProcessing = true;
            mainData.renderType = CameraRenderType.Base;
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
