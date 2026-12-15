using System;
using UnityEngine;

namespace SunnySettlers.Core
{
    public enum FramePacingMode
    {
        VSync = 0,
        Cap60 = 1,
        Cap120 = 2,
        Cap144 = 3
    }

    public readonly struct FramePacingDecision
    {
        public readonly int VSyncCount;
        public readonly int TargetFrameRate;

        public FramePacingDecision(int vSyncCount, int targetFrameRate)
        {
            VSyncCount = vSyncCount;
            TargetFrameRate = targetFrameRate;
        }
    }

    /// <summary>
    /// Manages frame rate pacing (VSync, FPS caps, 30 FPS title/unfocused throttling)
    /// and runtime quality preset switching without disturbing active frame-cap rules.
    /// </summary>
    public class DisplaySettingsService
    {
        public static bool SuppressFrameCapForBenchmark { get; set; }

        public FramePacingMode CurrentFramePacingMode { get; private set; } = FramePacingMode.VSync;
        public string CurrentQualityPreset { get; private set; } = "Medium";
        public bool HasApplicationFocus { get; private set; } = true;

        public static int ResolveMonitorRefreshCap(double refreshRateHz)
        {
            if (double.IsNaN(refreshRateHz) || double.IsInfinity(refreshRateHz) || refreshRateHz < 24.0)
            {
                return 60;
            }
            return Mathf.Clamp((int)Math.Round(refreshRateHz), 30, 144);
        }

        public static FramePacingDecision ResolveFramePacing(
            FramePacingMode mode,
            GameState state,
            bool hasFocus,
            double monitorRefreshHz)
        {
            // Unity ignores Application.targetFrameRate whenever vSyncCount > 0, so vSyncCount MUST be 0 here.
            if (!hasFocus || state == GameState.Title)
            {
                return new FramePacingDecision(0, 30);
            }

            switch (mode)
            {
                case FramePacingMode.Cap60:
                    return new FramePacingDecision(0, 60);
                case FramePacingMode.Cap120:
                    return new FramePacingDecision(0, 120);
                case FramePacingMode.Cap144:
                    return new FramePacingDecision(0, 144);
                case FramePacingMode.VSync:
                default:
                    return new FramePacingDecision(1, ResolveMonitorRefreshCap(monitorRefreshHz));
            }
        }

        public static string FormatFramePacingLabel(FramePacingMode mode)
        {
            switch (mode)
            {
                case FramePacingMode.Cap60: return "60 FPS";
                case FramePacingMode.Cap120: return "120 FPS";
                case FramePacingMode.Cap144: return "144 FPS";
                case FramePacingMode.VSync:
                default: return "VSYNC";
            }
        }

        public static FramePacingMode NextFramePacingMode(FramePacingMode current)
        {
            return (FramePacingMode)(((int)current + 1) % 4);
        }

        public static string NormalizeQualityPreset(string presetName)
        {
            if (string.Equals(presetName, "Low", StringComparison.OrdinalIgnoreCase)) return "Low";
            if (string.Equals(presetName, "High", StringComparison.OrdinalIgnoreCase)) return "High";
            return "Medium";
        }

        public static string NextQualityPresetName(string currentPreset)
        {
            string norm = NormalizeQualityPreset(currentPreset);
            if (norm == "Low") return "Medium";
            if (norm == "Medium") return "High";
            return "Low";
        }

        public static int ResolveQualityLevelIndex(string presetName, string[] availableNames)
        {
            if (availableNames == null || availableNames.Length == 0) return -1;

            string target = string.IsNullOrEmpty(presetName) ? "Medium" : presetName;
            for (int i = 0; i < availableNames.Length; i++)
            {
                if (string.Equals(availableNames[i], target, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            for (int i = 0; i < availableNames.Length; i++)
            {
                if (string.Equals(availableNames[i], "Medium", StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            for (int i = 0; i < availableNames.Length; i++)
            {
                if (string.Equals(availableNames[i], "PC", StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }

            return availableNames.Length - 1;
        }

        public void Initialize(int frameCapMode, string qualityPreset, GameState initialState)
        {
            int clampedMode = Mathf.Clamp(frameCapMode, 0, 3);
            CurrentFramePacingMode = (FramePacingMode)clampedMode;
            CurrentQualityPreset = NormalizeQualityPreset(qualityPreset);
            ApplyQualityPreset(CurrentQualityPreset, initialState);
        }

        public void SetFramePacingMode(FramePacingMode mode, GameState currentState)
        {
            CurrentFramePacingMode = mode;
            ApplyFramePacing(currentState);
        }

        public void SetApplicationFocus(bool hasFocus, GameState currentState)
        {
            HasApplicationFocus = hasFocus;
            ApplyFramePacing(currentState);
        }

        public void ApplyQualityPreset(string presetName, GameState currentState)
        {
            CurrentQualityPreset = NormalizeQualityPreset(presetName);
            string[] names = QualitySettings.names;
            int idx = ResolveQualityLevelIndex(CurrentQualityPreset, names);
            if (idx >= 0 && idx < names.Length && QualitySettings.GetQualityLevel() != idx)
            {
                QualitySettings.SetQualityLevel(idx, true);
            }
            // Re-apply frame pacing because SetQualityLevel resets QualitySettings.vSyncCount to the asset value.
            ApplyFramePacing(currentState);
        }

        public void ApplyFramePacing(GameState currentState)
        {
            Application.runInBackground = true;

            if (SuppressFrameCapForBenchmark)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                return;
            }

            if (Application.platform == RuntimePlatform.WebGLPlayer)
            {
                Application.targetFrameRate = -1;
                return;
            }

            double hz = Screen.currentResolution.refreshRateRatio.value;
            FramePacingDecision decision = ResolveFramePacing(CurrentFramePacingMode, currentState, HasApplicationFocus, hz);
            QualitySettings.vSyncCount = decision.VSyncCount;
            Application.targetFrameRate = decision.TargetFrameRate;
        }
    }
}
