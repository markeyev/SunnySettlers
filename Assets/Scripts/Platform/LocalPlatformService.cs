using System;
using System.Collections.Generic;
using System.IO;
using SunnySettlers.Core;
using UnityEngine;

namespace SunnySettlers.Platform
{
    /// <summary>
    /// Local desktop persistence service; ready to wrap or swap with Steam Cloud & Achievements later.
    /// </summary>
    public class LocalPlatformService : IPlatformService
    {
        private const string WebPrefsKey = "SunnySettlers_ProfileJson";
        private readonly string _savePath;
        private PersistentUserSettings _cached;

        public bool IsInitialized { get; } = true;
        public string PlayerId => LoadSettings().PlayerId;
        public string PlayerDisplayName => LoadSettings().DisplayName;

        public LocalPlatformService()
        {
            _savePath = Path.Combine(Application.persistentDataPath, "sunnysettlers_profile.json");
            _cached = LoadSettings();
        }

        public void UnlockAchievement(string achievementId)
        {
            if (string.IsNullOrEmpty(achievementId)) return;
            var set = new HashSet<string>(_cached.UnlockedAchievements ?? Array.Empty<string>());
            if (set.Add(achievementId))
            {
                var arr = new string[set.Count];
                set.CopyTo(arr);
                _cached.UnlockedAchievements = arr;
                SaveSettings(_cached);
            }
        }

        public void RecordMatchResult(bool won)
        {
            _cached.MatchesPlayed++;
            if (won) _cached.MatchesWon++;
            SaveSettings(_cached);
        }

        public PersistentUserSettings LoadSettings()
        {
            if (_cached != null) return _cached;
            try
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                string json = PlayerPrefs.GetString(WebPrefsKey, "");
                if (!string.IsNullOrEmpty(json))
                {
                    _cached = JsonUtility.FromJson<PersistentUserSettings>(json) ?? new PersistentUserSettings();
                    EnsureIdentityDefaults(_cached, saveIfChanged: true);
                    return _cached;
                }
#else
                if (File.Exists(_savePath))
                {
                    string json = File.ReadAllText(_savePath);
                    _cached = JsonUtility.FromJson<PersistentUserSettings>(json) ?? new PersistentUserSettings();
                    EnsureIdentityDefaults(_cached, saveIfChanged: true);
                    return _cached;
                }
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalPlatformService] Could not read settings: {e.Message}");
            }

            _cached = new PersistentUserSettings();
            EnsureIdentityDefaults(_cached, saveIfChanged: true);
            return _cached;
        }

        private void EnsureIdentityDefaults(PersistentUserSettings settings, bool saveIfChanged)
        {
            bool changed = false;
            if (string.IsNullOrWhiteSpace(settings.PlayerId))
            {
                settings.PlayerId = Guid.NewGuid().ToString("N");
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(settings.DisplayName))
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                settings.DisplayName = "Settler";
#else
                settings.DisplayName = MatchmakingRatingUtility.SanitizeDisplayName(Environment.UserName);
#endif
                changed = true;
            }
            string cleanUrl = settings.MatchmakingServerUrl != null ? settings.MatchmakingServerUrl.Trim().TrimEnd('/') : "";
            if (string.IsNullOrEmpty(cleanUrl) ||
                string.Equals(cleanUrl, "http://127.0.0.1:8080", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(cleanUrl, "http://35.238.83.2:8080", StringComparison.OrdinalIgnoreCase))
            {
                settings.MatchmakingServerUrl = DedicatedServerArgsParser.DefaultMatchmakingServerUrl;
                changed = true;
            }
            if (changed && saveIfChanged)
            {
                SaveSettings(settings);
            }
        }

        public void SaveSettings(PersistentUserSettings settings)
        {
            _cached = settings ?? new PersistentUserSettings();
            try
            {
                string json = JsonUtility.ToJson(_cached, true);
#if UNITY_WEBGL && !UNITY_EDITOR
                PlayerPrefs.SetString(WebPrefsKey, json);
                PlayerPrefs.Save();
#else
                string dir = Path.GetDirectoryName(_savePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_savePath, json);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalPlatformService] Could not write settings: {e.Message}");
            }
        }
    }
}
