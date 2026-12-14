using System;
using UnityEngine;
using SunnySettlers.Core;
using SunnySettlers.UI;

namespace SunnySettlers.Networking
{
    /// <summary>
    /// Detects dedicated-server CLI mode (or UNITY_SERVER), strips UI/camera/audio overhead,
    /// caps tick rate at 30 Hz, and boots Netcode Server mode via PvPSessionManager.
    /// </summary>
    public class DedicatedServerBootstrap : MonoBehaviour
    {
        private DedicatedServerLaunchConfig _config;
        private bool _started;

        public void Initialize(DedicatedServerLaunchConfig config)
        {
            _config = config;
        }

        private void Start()
        {
            if (_started) return;
            _config ??= DedicatedServerArgsParser.Parse(DedicatedServerArgsParser.SafeGetCommandLineArgs());

#if UNITY_SERVER && !UNITY_EDITOR
            _config.IsDedicatedServer = true;
#endif
            if (!_config.IsDedicatedServer) return;

            _started = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Mathf.Max(15, _config.TargetTickRate);
            AudioListener.volume = 0f;

            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.enabled = false;
            }

            if (GameShellUI.Instance != null)
            {
                GameShellUI.Instance.gameObject.SetActive(false);
            }

            if (GameManager.Instance != null)
            {
                MatchConfig matchCfg = MatchQueueUtility.CreateMatchConfigForFormat(_config.Format, Faction.None, allHumanSeats: true);
                GameManager.Instance.ConfigureMatch(
                    MatchMode.DedicatedServer,
                    matchCfg,
                    _config.Queue == MatchQueueType.Ranked);
            }

            if (PvPSessionManager.Instance == null || !PvPSessionManager.Instance.StartDedicatedServer(_config))
            {
                Debug.LogError("[DedicatedServer] Failed to boot Dedicated Server; exiting.");
#if !UNITY_EDITOR
                Application.Quit(1);
#endif
            }
        }
    }
}
