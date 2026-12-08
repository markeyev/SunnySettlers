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
                if (File.Exists(_savePath))
                {
                    string json = File.ReadAllText(_savePath);
                    _cached = JsonUtility.FromJson<PersistentUserSettings>(json) ?? new PersistentUserSettings();
                    EnsureIdentityDefaults(_cached, saveIfChanged: true);
                    return _cached;
                }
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
                settings.DisplayName = MatchmakingRatingUtility.SanitizeDisplayName(Environment.UserName);
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(settings.MatchmakingServerUrl) ||
                string.Equals(settings.MatchmakingServerUrl.Trim().TrimEnd('/'), "http://127.0.0.1:8080", StringComparison.OrdinalIgnoreCase))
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
                string dir = Path.GetDirectoryName(_savePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }
                File.WriteAllText(_savePath, JsonUtility.ToJson(_cached, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalPlatformService] Could not write settings: {e.Message}");
            }
        }
    }
}
