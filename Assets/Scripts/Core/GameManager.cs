using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using SunnySettlers.Audio;
using SunnySettlers.Platform;
using SunnySettlers.UI;
using SunnySettlers.Visuals;

namespace SunnySettlers.Core
{
    /// <summary>
    /// Single-owner GameState state machine (Title, Playing, Paused, Victory, Defeat)
    /// managing time scale, speed toggle, clean scene restart, and platform hooks.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public GameState State { get; private set; } = GameState.Title;
        public float SpeedMultiplier { get; private set; } = 1f;
        public float MatchElapsedSeconds { get; private set; }
        public IPlatformService Platform { get; private set; }

        private void Awake()
        {
            Instance = this;
            Platform = new LocalPlatformService();
        }

        private void Start()
        {
            var settings = Platform.LoadSettings();
            ToyAudioManager.Instance?.SetVolumes(settings.MusicVolume, settings.SfxVolume);
            SetStateImmediate(GameState.Title);
        }

        private void Update()
        {
            if (State == GameState.Playing)
            {
                MatchElapsedSeconds += Time.deltaTime;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (State == GameState.Playing || State == GameState.Paused)
                {
                    TogglePause();
                }
            }
        }

        public void StartNewGame()
        {
            MatchElapsedSeconds = 0f;
            SpeedMultiplier = 1f;
            Time.timeScale = 1f;
            State = GameState.Playing;
            ToyAudioManager.Instance?.SetPausedDuck(false);
            GameShellUI.Instance?.SyncState(GameState.Playing);
            GameShellUI.Instance?.ShowToast("Zones: [7] Defense Tower claims adjacent Neutral zones or invades Enemy zones (1 tower/zone). [6] Barracks turns 3F+1W into Soldiers.", false);
        }

        public void TogglePause()
        {
            if (State == GameState.Playing)
            {
                State = GameState.Paused;
                Time.timeScale = 0f;
                ToyAudioManager.Instance?.SetPausedDuck(true);
                GameShellUI.Instance?.ApplyStateImmediate(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                State = GameState.Playing;
                Time.timeScale = SpeedMultiplier;
                ToyAudioManager.Instance?.SetPausedDuck(false);
                GameShellUI.Instance?.ApplyStateImmediate(GameState.Playing);
            }
        }

        public void ToggleSpeed()
        {
            SpeedMultiplier = SpeedMultiplier > 1.5f ? 1f : 2f;
            if (State == GameState.Playing)
            {
                Time.timeScale = SpeedMultiplier;
            }
        }

        public void TriggerMatchEnd(bool playerWon)
        {
            State = playerWon ? GameState.Victory : GameState.Defeat;
            Time.timeScale = 1f;
            Platform?.RecordMatchResult(playerWon);
            if (playerWon)
            {
                Platform?.UnlockAchievement("FIRST_CONQUEST");
                ToyAudioManager.Instance?.PlayVictoryFanfare();
                FloatingFeedback.SpawnVictoryConfetti(GameConfig.RedTownHallPos);
            }
            else
            {
                ToyAudioManager.Instance?.PlayDefeatHorn();
            }
            GameShellUI.Instance?.SyncState(State, playerWon);
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            Palette.ClearCaches();
            ToyTerrainMeshFactory.ClearCache();
            MedievalBuildingMeshFactory.ClearCache();
            MedievalUnitMeshFactory.ClearCache();
            ProceduralMeshCombiner.ClearCache();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            Palette.ClearCaches();
            ToyTerrainMeshFactory.ClearCache();
            MedievalBuildingMeshFactory.ClearCache();
            MedievalUnitMeshFactory.ClearCache();
            ProceduralMeshCombiner.ClearCache();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void SaveVolumes(float music, float sfx)
        {
            var s = Platform.LoadSettings();
            s.MusicVolume = music;
            s.SfxVolume = sfx;
            Platform.SaveSettings(s);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void SetStateImmediate(GameState s)
        {
            State = s;
            Time.timeScale = 1f;
            GameShellUI.Instance?.ApplyStateImmediate(s);
        }
    }
}
