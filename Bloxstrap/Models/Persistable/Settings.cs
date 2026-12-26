using System.Collections.ObjectModel;

namespace Bloxstrap.Models.Persistable
{
    public class Settings
    {
        // bloxstrap configuration
        public BootstrapperStyle BootstrapperStyle { get; set; } = BootstrapperStyle.FluentDialog;
        public BootstrapperIcon BootstrapperIcon { get; set; } = BootstrapperIcon.IconBloxstrap;
        public string BootstrapperTitle { get; set; } = App.ProjectName;
        public string BootstrapperIconCustomLocation { get; set; } = "";
        public Theme Theme { get; set; } = Theme.Default;
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
        public bool DeveloperMode { get; set; } = false;
        public bool CheckForUpdates { get; set; } = true;
        public bool ConfirmLaunches { get; set; } = false;
        public string Locale { get; set; } = "nil";
        public bool UseFastFlagManager { get; set; } = true;
        public bool WPFSoftwareRender { get; set; } = false;
        public bool EnableAnalytics { get; set; } = true;
        public bool BackgroundUpdatesEnabled { get; set; } = false;
        public bool DebugDisableVersionPackageCleanup { get; set; } = false;
        public string? SelectedCustomTheme { get; set; } = null;
        public WebEnvironment WebEnvironment { get; set; } = WebEnvironment.Production;
        public bool ShowNewsfeed { get; set; } = true;

        // rovian launcher configuration
        public bool StartWithWindows { get; set; } = false;
        public bool ShowLaunchProgress { get; set; } = true;
        public bool LowEndMode { get; set; } = false;
        public bool AutoDetectPerformance { get; set; } = true;
        public bool EnableThumbnailDiskCache { get; set; } = true;
        public int ThumbnailCacheSizeGb { get; set; } = 10;
        public string ThumbnailCacheFolder { get; set; } = "";
        public bool OfflineMode { get; set; } = false;
        public int MetadataRefreshMinutes { get; set; } = 1;
        public int HomeRowCount { get; set; } = 10;
        public bool ShowToasts { get; set; } = true;
        public bool AutoCheckLauncherUpdates { get; set; } = true;
        public string UpdateChannel { get; set; } = "stable";
        public int UpdateCheckIntervalMinutes { get; set; } = 60;
        public bool MinimizeToTray { get; set; } = false;
        public string DiscordAppId { get; set; } = "";
        public bool UseLauncherPresence { get; set; } = true;
        public bool ShowHomeDiscovery { get; set; } = true;
        public bool ShowHomeRecent { get; set; } = true;
        public bool ShowHomeFavorites { get; set; } = true;
        public bool ShowHomeMostPlayed { get; set; } = true;
        public bool ShowHomeAdded { get; set; } = true;
        public bool ConfirmRemoveFromLibrary { get; set; } = false;
        public bool DisableAnimations { get; set; } = false;
        public bool RememberWindowSize { get; set; } = true;
        public string LibrarySort { get; set; } = "added";
        public string StartPage { get; set; } = "home";
        public bool AlwaysOnTop { get; set; } = false;

        // integration configuration
        public bool EnableActivityTracking { get; set; } = true;
        public bool UseDiscordRichPresence { get; set; } = true;
        public bool HideRPCButtons { get; set; } = true;
        public bool ShowAccountOnRichPresence { get; set; } = false;
        public bool ShowServerDetails { get; set; } = false;
        public ObservableCollection<CustomIntegration> CustomIntegrations { get; set; } = new();

        // mod preset configuration
        public bool UseDisableAppPatch { get; set; } = false;
    }
}
