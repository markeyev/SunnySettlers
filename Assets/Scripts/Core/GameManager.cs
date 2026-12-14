using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using SunnySettlers.Audio;
using SunnySettlers.CameraRig;
using SunnySettlers.Gameplay;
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

        public System.Action OnNetworkPauseToggleRequested;
        public System.Action OnMatchExitCleanup;
        public System.Action<bool> OnMatchEndedCallback;

        public GameState State { get; private set; } = GameState.Title;
        public MatchMode CurrentMatchMode { get; private set; } = MatchMode.SinglePlayerVsAI;
        public MatchConfig CurrentMatchConfig { get; private set; } = MatchConfig.Create1v1();
        public Faction LocalFaction { get; private set; } = Faction.Blue;
        public bool IsLocalEliminatedSpectating { get; private set; }
        public bool IsDedicatedServer => CurrentMatchMode == MatchMode.DedicatedServer;
        public bool IsRankedMatch { get; private set; }
        public bool IsLocalLiveMenuOpen { get; private set; }
        public bool IsOnlinePvP =>
            CurrentMatchMode == MatchMode.OnlinePvPHost ||
            CurrentMatchMode == MatchMode.OnlinePvPClient ||
            CurrentMatchMode == MatchMode.DedicatedServer;
        public float SpeedMultiplier { get; private set; } = 1f;
        public float MatchElapsedSeconds { get; private set; }
        public IPlatformService Platform { get; private set; }
        public DisplaySettingsService DisplaySettings { get; private set; }

        private void Awake()
        {
            Instance = this;
            Platform = new LocalPlatformService();
            DisplaySettings = new DisplaySettingsService();
        }

        private void Start()
        {
            var settings = Platform.LoadSettings();
            ToyAudioManager.Instance?.SetVolumes(settings.MusicVolume, settings.SfxVolume);
            DisplaySettings.Initialize(settings.FrameCapMode, settings.QualityPreset, GameState.Title);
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

        public void ConfigureMatch(MatchMode mode, Faction localFaction, bool isRanked = false)
        {
            MatchConfig cfg = CurrentMatchConfig != null ? CurrentMatchConfig.Clone() : MatchConfig.Create1v1(localFaction);
            cfg.LocalFaction = localFaction == Faction.None ? Faction.Blue : localFaction;
            ConfigureMatch(mode, cfg, isRanked);
        }

        public void ConfigureMatch(MatchMode mode, MatchConfig config, bool isRanked = false)
        {
            CurrentMatchMode = mode;
            CurrentMatchConfig = config != null ? config.Clone() : MatchConfig.Create1v1();
            LocalFaction = CurrentMatchConfig.LocalFaction == Faction.None ? Faction.Blue : CurrentMatchConfig.LocalFaction;
            IsRankedMatch = isRanked && (mode == MatchMode.OnlinePvPClient || mode == MatchMode.DedicatedServer);
            IsLocalLiveMenuOpen = false;
            IsLocalEliminatedSpectating = false;
            if (IsOnlinePvP)
            {
                SpeedMultiplier = 1f;
                if (State == GameState.Playing)
                {
                    Time.timeScale = 1f;
                }
            }
        }

        public void SetLocalEliminatedSpectating(bool spectating = true)
        {
            IsLocalEliminatedSpectating = spectating;
        }

        public void NotifyMatchWinningTeam(int winningTeamId)
        {
            int localTeam = CurrentMatchConfig != null ? CurrentMatchConfig.GetTeamId(LocalFaction) : -1;
            bool playerWon = localTeam >= 0 && localTeam == winningTeamId;
            TriggerMatchEnd(playerWon);
        }

        public void SetMatchElapsedFromNetwork(float elapsed)
        {
            MatchElapsedSeconds = elapsed;
        }

        public void ApplyNetworkPause(bool paused)
        {
            if (IsRankedMatch && paused) return;
            GameState target = paused ? GameState.Paused : GameState.Playing;
            State = target;
            Time.timeScale = paused ? 0f : SpeedMultiplier;
            if (IsDedicatedServer) return;
            ToyAudioManager.Instance?.SetPausedDuck(paused);
            DisplaySettings?.ApplyFramePacing(State);
            GameShellUI.Instance?.ApplyStateImmediate(target);
        }

        public void StartNewGame()
        {
            MatchElapsedSeconds = 0f;
            SpeedMultiplier = 1f;
            Time.timeScale = 1f;
            State = GameState.Playing;
            IsLocalLiveMenuOpen = false;
            if (IsDedicatedServer) return;

            var director = SettlementDirector.Instance;
            if (CurrentMatchMode == MatchMode.SinglePlayerVsAI && director != null && CurrentMatchConfig != null)
            {
                bool needsRebuild = director.MatchConfig == null
                    || director.MatchConfig.PlayerCount != CurrentMatchConfig.PlayerCount
                    || director.MatchConfig.Format != CurrentMatchConfig.Format
                    || director.LocalFaction != LocalFaction;
                if (needsRebuild)
                {
                    int seed = director.World != null && director.World.CurrentSeed != 0
                        ? director.World.CurrentSeed
                        : UnityEngine.Random.Range(1000, 999999);
                    director.ResetForSeed(seed, LocalFaction, authoritativeSim: true, matchConfig: CurrentMatchConfig);
                    FindAnyObjectByType<DioramaCameraController>()?.FocusOnFactionHome(LocalFaction);
                }
            }

            ToyAudioManager.Instance?.SetPausedDuck(false);
            DisplaySettings?.ApplyFramePacing(State);
            GameShellUI.Instance?.SyncState(GameState.Playing);
            GameShellUI.Instance?.ShowToast("Build [8] Pathfinder's Lodge (max 1) to scout Fog of War! Each building type caps at occupied zones.", false);
        }

        public void TogglePause()
        {
            if (IsDedicatedServer) return;
            if (IsRankedMatch && State == GameState.Playing)
            {
                IsLocalLiveMenuOpen = !IsLocalLiveMenuOpen;
                GameShellUI.Instance?.SetRankedLiveMenuOpen(IsLocalLiveMenuOpen);
                return;
            }
            if (IsOnlinePvP && OnNetworkPauseToggleRequested != null)
            {
                OnNetworkPauseToggleRequested.Invoke();
                return;
            }
            if (State == GameState.Playing)
            {
                State = GameState.Paused;
                Time.timeScale = 0f;
                ToyAudioManager.Instance?.SetPausedDuck(true);
                DisplaySettings?.ApplyFramePacing(State);
                GameShellUI.Instance?.ApplyStateImmediate(GameState.Paused);
            }
            else if (State == GameState.Paused)
            {
                State = GameState.Playing;
                Time.timeScale = SpeedMultiplier;
                ToyAudioManager.Instance?.SetPausedDuck(false);
                DisplaySettings?.ApplyFramePacing(State);
                GameShellUI.Instance?.ApplyStateImmediate(GameState.Playing);
            }
        }

        public void ToggleSpeed()
        {
            if (IsOnlinePvP)
            {
                SpeedMultiplier = 1f;
                return;
            }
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
            IsLocalLiveMenuOpen = false;
            if (IsDedicatedServer)
            {
                OnMatchEndedCallback?.Invoke(playerWon);
                return;
            }
            Platform?.RecordMatchResult(playerWon);
            if (playerWon)
            {
                Platform?.UnlockAchievement("FIRST_CONQUEST");
                ToyAudioManager.Instance?.PlayVictoryFanfare();
                var world = SettlementDirector.Instance != null ? SettlementDirector.Instance.World : null;
                Vector3 confettiPos = world != null
                    ? world.GetTownHallPos(LocalFaction)
                    : GameConfig.GetDefaultTownHallPos(LocalFaction);
                if (confettiPos == Vector3.zero) confettiPos = GameConfig.GetDefaultTownHallPos(LocalFaction);
                FloatingFeedback.SpawnVictoryConfetti(confettiPos);
            }
            else
            {
                ToyAudioManager.Instance?.PlayDefeatHorn();
            }
            DisplaySettings?.ApplyFramePacing(State);
            GameShellUI.Instance?.SyncState(State, playerWon);
            OnMatchEndedCallback?.Invoke(playerWon);
        }

        public void RestartMatch()
        {
            OnMatchExitCleanup?.Invoke();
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
            OnMatchExitCleanup?.Invoke();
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

        public FramePacingMode CycleFramePacingMode()
        {
            FramePacingMode next = DisplaySettingsService.NextFramePacingMode(
                DisplaySettings != null ? DisplaySettings.CurrentFramePacingMode : FramePacingMode.VSync);
            DisplaySettings?.SetFramePacingMode(next, State);
            var s = Platform.LoadSettings();
            s.FrameCapMode = (int)next;
            Platform.SaveSettings(s);
            return next;
        }

        public string CycleQualityPreset()
        {
            string next = DisplaySettingsService.NextQualityPresetName(
                DisplaySettings != null ? DisplaySettings.CurrentQualityPreset : "Medium");
            DisplaySettings?.ApplyQualityPreset(next, State);
            var s = Platform.LoadSettings();
            s.QualityPreset = next;
            Platform.SaveSettings(s);
            return next;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            DisplaySettings?.SetApplicationFocus(hasFocus, State);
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
            DisplaySettings?.ApplyFramePacing(s);
            GameShellUI.Instance?.ApplyStateImmediate(s);
        }
    }
}
