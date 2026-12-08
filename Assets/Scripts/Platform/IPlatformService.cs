using System;

namespace SunnySettlers.Platform
{
    [Serializable]
    public class PersistentUserSettings
    {
        public float MusicVolume = 0.65f;
        public float SfxVolume = 0.85f;
        public int FrameCapMode = 0;
        public string QualityPreset = "Medium";
        public int MatchesWon;
        public int MatchesPlayed;
        public string[] UnlockedAchievements = Array.Empty<string>();
        public string PlayerId = "";
        public string DisplayName = "";
        public string MatchmakingServerUrl = "https://sunnysettlers.markeyev.ru";
    }

    /// <summary>
    /// Platform service boundary so Steamworks.NET / Facepunch.Steamworks can replace LocalPlatformService cleanly.
    /// </summary>
    public interface IPlatformService
    {
        bool IsInitialized { get; }
        string PlayerId { get; }
        string PlayerDisplayName { get; }
        void UnlockAchievement(string achievementId);
        void RecordMatchResult(bool won);
        PersistentUserSettings LoadSettings();
        void SaveSettings(PersistentUserSettings settings);
    }
}
