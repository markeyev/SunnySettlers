using System;
using System.Collections.Generic;
using System.IO;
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
        public string PlayerDisplayName => Environment.UserName;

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
                    return _cached;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LocalPlatformService] Could not read settings: {e.Message}");
            }

            _cached = new PersistentUserSettings();
            return _cached;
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
