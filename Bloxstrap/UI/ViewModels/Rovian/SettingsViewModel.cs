using System.Diagnostics;
using System.Windows.Input;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Services;
using Bloxstrap.UI.Elements.Rovian;
using Bloxstrap.UI.Utility;

namespace Bloxstrap.UI.ViewModels.Rovian
{
    /// <summary>
    /// Binds the Rovian settings page directly to the persisted Corestrap settings object.
    /// Values are written to the in-memory settings and saved when the user clicks Save.
    /// </summary>
    public class SettingsViewModel : NotifyPropertyChangedViewModel
    {
        private const string LOG_IDENT = "SettingsViewModel";

        public const int MinHomeRowCount = 5;
        public const int MaxHomeRowCount = 15;

        public ICommand SaveCommand { get; }
        public ICommand RefreshCommand { get; }
        public ICommand CheckUpdatesCommand { get; }
        public ICommand UpdateCommand { get; }
        public ICommand ShowWhatsNewCommand { get; }
        public ICommand OpenReleasesCommand { get; }

        public EventHandler? SettingsSaved;

        private readonly DispatcherTimer _autoSaveTimer;

        public SettingsViewModel()
        {
            SaveCommand = new RelayCommand(Save);
            RefreshCommand = new RelayCommand(Refresh);
            CheckUpdatesCommand = new AsyncRelayCommand(CheckForUpdatesAsync);
            UpdateCommand = new AsyncRelayCommand(UpdateAsync);
            ShowWhatsNewCommand = new RelayCommand(ShowWhatsNew);
            OpenReleasesCommand = new RelayCommand(OpenReleases);

            // Save changes automatically a moment after the last edit.
            _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _autoSaveTimer.Tick += (_, _) =>
            {
                _autoSaveTimer.Stop();
                SaveNow(false);
            };
        }

        /// <summary>Queues a settings save after the user stops changing values.</summary>
        public void QueueSave()
        {
            _autoSaveTimer.Stop();
            _autoSaveTimer.Start();
        }

        public bool StartWithWindows
        {
            get => App.Settings.Prop.StartWithWindows;
            set
            {
                if (App.Settings.Prop.StartWithWindows == value)
                    return;

                App.Settings.Prop.StartWithWindows = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowLaunchProgress
        {
            get => App.Settings.Prop.ShowLaunchProgress;
            set
            {
                if (App.Settings.Prop.ShowLaunchProgress == value)
                    return;

                App.Settings.Prop.ShowLaunchProgress = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool LowEndMode
        {
            get => App.Settings.Prop.LowEndMode;
            set
            {
                if (App.Settings.Prop.LowEndMode == value)
                    return;

                App.Settings.Prop.LowEndMode = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool AutoDetectPerformance
        {
            get => App.Settings.Prop.AutoDetectPerformance;
            set
            {
                if (App.Settings.Prop.AutoDetectPerformance == value)
                    return;

                App.Settings.Prop.AutoDetectPerformance = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public string DetectedDeviceText => $"{DeviceProfile.SummaryText}\n{DeviceProfile.TierText}";

        private long _cacheUsageBytes;
        private bool _cacheUsageLoaded;
        private bool _cacheUsageBusy;

        public bool EnableThumbnailDiskCache
        {
            get => App.Settings.Prop.EnableThumbnailDiskCache;
            set
            {
                if (App.Settings.Prop.EnableThumbnailDiskCache == value)
                    return;

                App.Settings.Prop.EnableThumbnailDiskCache = value;
                OnPropertyChanged(String.Empty);
                RefreshThumbnailCacheInfo();
            }
        }

        public double ThumbnailCacheSizeGb
        {
            get => ThumbnailDiskCache.SizeGb;
            set
            {
                int gb = (int)Math.Round(Math.Clamp(value, ThumbnailDiskCache.MinSizeGb, ThumbnailDiskCache.MaxSizeGb));

                if (App.Settings.Prop.ThumbnailCacheSizeGb == gb)
                    return;

                App.Settings.Prop.ThumbnailCacheSizeGb = gb;
                OnPropertyChanged(nameof(ThumbnailCacheSizeGb));
                OnPropertyChanged(nameof(ThumbnailCacheSizeText));
                OnPropertyChanged(nameof(ThumbnailCacheUsageText));
                OnPropertyChanged(nameof(ThumbnailCacheUsagePercent));
                QueueSave();
            }
        }

        public string ThumbnailCacheSizeText => $"{ThumbnailDiskCache.SizeGb} GB";

        public string ThumbnailCacheFolder
        {
            get => App.Settings.Prop.ThumbnailCacheFolder ?? "";
            set
            {
                string folder = (value ?? "").Trim();

                if (App.Settings.Prop.ThumbnailCacheFolder == folder)
                    return;

                App.Settings.Prop.ThumbnailCacheFolder = folder;
                ThumbnailDiskCache.ResetUsage();
                _cacheUsageLoaded = false;
                OnPropertyChanged(String.Empty);
                QueueSave();
                RefreshThumbnailCacheInfo();
            }
        }

        public string ThumbnailCacheFolderDisplay => ThumbnailDiskCache.FolderPath;

        public bool OfflineMode
        {
            get => App.Settings.Prop.OfflineMode;
            set
            {
                if (App.Settings.Prop.OfflineMode == value)
                    return;

                App.Settings.Prop.OfflineMode = value;

                // Stop or restart the background updater right away.
                GameMetadataService.ApplySettings();

                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public double MetadataRefreshMinutes
        {
            get => Math.Clamp(App.Settings.Prop.MetadataRefreshMinutes, GameMetadataService.MinRefreshMinutes, GameMetadataService.MaxRefreshMinutes);
            set
            {
                int minutes = (int)Math.Round(Math.Clamp(value, GameMetadataService.MinRefreshMinutes, GameMetadataService.MaxRefreshMinutes));

                if (App.Settings.Prop.MetadataRefreshMinutes == minutes)
                    return;

                App.Settings.Prop.MetadataRefreshMinutes = minutes;
                OnPropertyChanged(nameof(MetadataRefreshMinutes));
                OnPropertyChanged(nameof(MetadataRefreshMinutesText));
                QueueSave();
            }
        }

        public string MetadataRefreshMinutesText => $"every {Math.Clamp(App.Settings.Prop.MetadataRefreshMinutes, GameMetadataService.MinRefreshMinutes, GameMetadataService.MaxRefreshMinutes)} min";

        public string MetadataCacheStatusText => GameMetadataService.GetStatusText();

        public string MetadataCachePath => GameMetadataService.FilePath;

        public double HomeRowCount
        {
            get => Math.Clamp(App.Settings.Prop.HomeRowCount, MinHomeRowCount, MaxHomeRowCount);
            set
            {
                int count = (int)Math.Round(Math.Clamp(value, MinHomeRowCount, MaxHomeRowCount));

                if (App.Settings.Prop.HomeRowCount == count)
                    return;

                App.Settings.Prop.HomeRowCount = count;
                OnPropertyChanged(nameof(HomeRowCount));
                OnPropertyChanged(nameof(HomeRowCountText));
                QueueSave();
            }
        }

        public string HomeRowCountText => $"{Math.Clamp(App.Settings.Prop.HomeRowCount, MinHomeRowCount, MaxHomeRowCount)} cards";

        public bool ShowToasts
        {
            get => App.Settings.Prop.ShowToasts;
            set
            {
                if (App.Settings.Prop.ShowToasts == value)
                    return;

                App.Settings.Prop.ShowToasts = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool AutoCheckLauncherUpdates
        {
            get => App.Settings.Prop.AutoCheckLauncherUpdates;
            set
            {
                if (App.Settings.Prop.AutoCheckLauncherUpdates == value)
                    return;

                App.Settings.Prop.AutoCheckLauncherUpdates = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        private bool _updateBusy;
        private bool _updateChecked;
        private bool _downloadBusy;
        private string? _latestVersion;
        private string _updateStatusText = "";
        private GithubRelease? _latestRelease;

        public string RovianVersionText => $"Rovian version {App.Version}";

        public bool HasUpdateAvailable => !String.IsNullOrEmpty(_latestVersion);

        public string UpdateStatusText => String.IsNullOrEmpty(_updateStatusText)
            ? "Click Check now to look for a new Rovian version."
            : _updateStatusText;

        public string LastCheckedText
        {
            get
            {
                DateTime? last = App.State.Prop.LastUpdateCheckUtc;
                return last is null
                    ? "Last checked: never"
                    : $"Last checked: {last.Value.ToLocalTime():yyyy-MM-dd HH:mm}";
            }
        }

        public bool StableChannel
        {
            get => App.GetUpdateChannelLabel(App.Settings.Prop.UpdateChannel) == "stable";
            set { if (value) SetUpdateChannel("stable"); }
        }

        public bool AlphaChannel
        {
            get => App.GetUpdateChannelLabel(App.Settings.Prop.UpdateChannel) == "alpha";
            set { if (value) SetUpdateChannel("alpha"); }
        }

        private void SetUpdateChannel(string channel)
        {
            if (App.GetUpdateChannelLabel(App.Settings.Prop.UpdateChannel) == channel)
                return;

            App.Settings.Prop.UpdateChannel = channel;
            _updateChecked = false;
            _latestRelease = null;
            _latestVersion = null;
            _updateStatusText = $"Update channel set to {channel}.";
            OnPropertyChanged(nameof(StableChannel));
            OnPropertyChanged(nameof(AlphaChannel));
            OnPropertyChanged(nameof(UpdateStatusText));
            OnPropertyChanged(nameof(HasUpdateAvailable));
            QueueSave();
        }

        public double UpdateCheckIntervalMinutes
        {
            get => Math.Clamp(App.Settings.Prop.UpdateCheckIntervalMinutes, 5, 1440);
            set
            {
                int minutes = (int)Math.Round(Math.Clamp(value, 5, 1440));

                if (App.Settings.Prop.UpdateCheckIntervalMinutes == minutes)
                    return;

                App.Settings.Prop.UpdateCheckIntervalMinutes = minutes;
                MainWindow.Current?.ApplyUpdateIntervalSetting();
                OnPropertyChanged(nameof(UpdateCheckIntervalMinutes));
                OnPropertyChanged(nameof(UpdateCheckIntervalText));
                QueueSave();
            }
        }

        public string UpdateCheckIntervalText => $"every {Math.Clamp(App.Settings.Prop.UpdateCheckIntervalMinutes, 5, 1440)} min";

        public bool MinimizeToTray
        {
            get => App.Settings.Prop.MinimizeToTray;
            set
            {
                if (App.Settings.Prop.MinimizeToTray == value)
                    return;

                App.Settings.Prop.MinimizeToTray = value;
                OnPropertyChanged(nameof(MinimizeToTray));
                MainWindow.Current?.ApplyTraySetting();
                QueueSave();
            }
        }

        public async Task CheckForUpdatesAsync()
        {
            if (_updateBusy || _downloadBusy)
                return;

            if (Bloxstrap.Services.OfflineMode.IsEnabled)
            {
                _latestVersion = null;
                _latestRelease = null;
                _updateStatusText = "Offline mode is on. Turn it off to check for Rovian updates.";
                OnPropertyChanged(nameof(UpdateStatusText));
                OnPropertyChanged(nameof(HasUpdateAvailable));
                OnPropertyChanged(nameof(LastCheckedText));
                return;
            }

            _updateBusy = true;
            _updateStatusText = "Checking for updates…";
            OnPropertyChanged(nameof(UpdateStatusText));
            OnPropertyChanged(nameof(HasUpdateAvailable));

            try
            {
                string channel = App.GetUpdateChannelLabel(App.Settings.Prop.UpdateChannel);
                var release = await App.GetLatestRelease(channel);

                if (release is null || String.IsNullOrWhiteSpace(release.TagName))
                {
                    _latestVersion = null;
                    _latestRelease = null;
                    _updateStatusText = App.HasNoPublishedReleases
                        ? "No Rovian release is published yet."
                        : "Could not get update information from api.kovano.lat or GitHub. Try again later.";
                }
                else if (Utilities.CompareVersions(release.TagName, App.Version) == VersionComparison.GreaterThan)
                {
                    _latestVersion = release.TagName;
                    _latestRelease = release;
                    _updateStatusText = $"Version {release.TagName} is available. You have {App.Version}.";
                }
                else
                {
                    _latestVersion = null;
                    _latestRelease = release;
                    _updateStatusText = $"You have the latest version ({App.Version}) on the {channel} channel.";
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to check for updates: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                _latestVersion = null;
                _latestRelease = null;
                _updateStatusText = "Could not get update information from api.kovano.lat or GitHub. Try again later.";
            }
            finally
            {
                _updateBusy = false;
                _updateChecked = true;
                App.State.Prop.LastUpdateCheckUtc = DateTime.UtcNow;
                App.State.Save();
                OnPropertyChanged(nameof(UpdateStatusText));
                OnPropertyChanged(nameof(HasUpdateAvailable));
                OnPropertyChanged(nameof(LastCheckedText));
            }
        }

        private void ShowWhatsNew()
        {
            if (_latestRelease is not null)
            {
                WhatsNewDialog.Show(MainWindow.Current, _latestRelease);
                return;
            }

            _ = CheckForUpdatesThenShowDialogAsync();
        }

        private async Task CheckForUpdatesThenShowDialogAsync()
        {
            await CheckForUpdatesAsync();

            if (_latestRelease is not null)
                WhatsNewDialog.Show(MainWindow.Current, _latestRelease);
        }

        private void OpenReleases()
        {
            try
            {
                Process.Start(new ProcessStartInfo($"https://github.com/{App.ProjectRepository}/releases/latest")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to open releases page: {ex.Message}");
            }
        }

        private async Task UpdateAsync()
        {
            if (_downloadBusy || _updateBusy)
                return;

            _downloadBusy = true;
            _updateStatusText = "Checking for updates…";
            OnPropertyChanged(nameof(UpdateStatusText));
            OnPropertyChanged(nameof(HasUpdateAvailable));

            try
            {
                var progress = new Progress<string>(message =>
                {
                    _updateStatusText = message;
                    OnPropertyChanged(nameof(UpdateStatusText));
                });

                string channel = App.GetUpdateChannelLabel(App.Settings.Prop.UpdateChannel);
                var result = await LauncherUpdateService.UpdateAsync(channel, progress, allowSameVersion: true);

                _updateStatusText = result.Message;
                OnPropertyChanged(nameof(UpdateStatusText));
                OnPropertyChanged(nameof(LastCheckedText));

                if (result.Started)
                {
                    await Task.Delay(250);
                    MainWindow.Current?.AllowClose();
                    System.Windows.Application.Current.Shutdown();
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to update Rovian: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                _updateStatusText = "Could not update Rovian. Check your connection and try again.";
                OnPropertyChanged(nameof(UpdateStatusText));
            }
            finally
            {
                _downloadBusy = false;
                OnPropertyChanged(nameof(UpdateStatusText));
                OnPropertyChanged(nameof(HasUpdateAvailable));
            }
        }

        public string ThumbnailCacheUsageText
        {
            get
            {
                if (!_cacheUsageLoaded)
                    return "Calculating…";

                return $"{FormatBytes(_cacheUsageBytes)} of {ThumbnailDiskCache.SizeGb} GB used";
            }
        }

        public double ThumbnailCacheUsagePercent
        {
            get
            {
                if (!_cacheUsageLoaded)
                    return 0;

                long limit = ThumbnailDiskCache.LimitBytes;

                return limit > 0 ? Math.Min(100.0, 100.0 * _cacheUsageBytes / limit) : 0;
            }
        }

        public bool ConfirmLaunches
        {
            get => App.Settings.Prop.ConfirmLaunches;
            set
            {
                if (App.Settings.Prop.ConfirmLaunches == value)
                    return;

                App.Settings.Prop.ConfirmLaunches = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool UseDiscordRichPresence
        {
            get => App.Settings.Prop.UseDiscordRichPresence;
            set
            {
                if (App.Settings.Prop.UseDiscordRichPresence == value)
                    return;

                App.Settings.Prop.UseDiscordRichPresence = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public string DiscordAppId
        {
            get => App.Settings.Prop.DiscordAppId;
            set
            {
                string appId = (value ?? "").Trim();

                if (App.Settings.Prop.DiscordAppId == appId)
                    return;

                App.Settings.Prop.DiscordAppId = appId;
                QueueSave();
            }
        }

        public bool UseLauncherPresence
        {
            get => App.Settings.Prop.UseLauncherPresence;
            set
            {
                if (App.Settings.Prop.UseLauncherPresence == value)
                    return;

                App.Settings.Prop.UseLauncherPresence = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowHomeDiscovery
        {
            get => App.Settings.Prop.ShowHomeDiscovery;
            set
            {
                if (App.Settings.Prop.ShowHomeDiscovery == value)
                    return;

                App.Settings.Prop.ShowHomeDiscovery = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowHomeRecent
        {
            get => App.Settings.Prop.ShowHomeRecent;
            set
            {
                if (App.Settings.Prop.ShowHomeRecent == value)
                    return;

                App.Settings.Prop.ShowHomeRecent = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowHomeFavorites
        {
            get => App.Settings.Prop.ShowHomeFavorites;
            set
            {
                if (App.Settings.Prop.ShowHomeFavorites == value)
                    return;

                App.Settings.Prop.ShowHomeFavorites = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowHomeMostPlayed
        {
            get => App.Settings.Prop.ShowHomeMostPlayed;
            set
            {
                if (App.Settings.Prop.ShowHomeMostPlayed == value)
                    return;

                App.Settings.Prop.ShowHomeMostPlayed = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowHomeAdded
        {
            get => App.Settings.Prop.ShowHomeAdded;
            set
            {
                if (App.Settings.Prop.ShowHomeAdded == value)
                    return;

                App.Settings.Prop.ShowHomeAdded = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ConfirmRemoveFromLibrary
        {
            get => App.Settings.Prop.ConfirmRemoveFromLibrary;
            set
            {
                if (App.Settings.Prop.ConfirmRemoveFromLibrary == value)
                    return;

                App.Settings.Prop.ConfirmRemoveFromLibrary = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool DisableAnimations
        {
            get => App.Settings.Prop.DisableAnimations;
            set
            {
                if (App.Settings.Prop.DisableAnimations == value)
                    return;

                App.Settings.Prop.DisableAnimations = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool RememberWindowSize
        {
            get => App.Settings.Prop.RememberWindowSize;
            set
            {
                if (App.Settings.Prop.RememberWindowSize == value)
                    return;

                App.Settings.Prop.RememberWindowSize = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool UseSoftwareRendering
        {
            get => App.Settings.Prop.WPFSoftwareRender;
            set
            {
                if (App.Settings.Prop.WPFSoftwareRender == value)
                    return;

                App.Settings.Prop.WPFSoftwareRender = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowDiscordButtons
        {
            get => !App.Settings.Prop.HideRPCButtons;
            set
            {
                if (App.Settings.Prop.HideRPCButtons == !value)
                    return;

                App.Settings.Prop.HideRPCButtons = !value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowAccountOnDiscord
        {
            get => App.Settings.Prop.ShowAccountOnRichPresence;
            set
            {
                if (App.Settings.Prop.ShowAccountOnRichPresence == value)
                    return;

                App.Settings.Prop.ShowAccountOnRichPresence = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool ShowServerDetails
        {
            get => App.Settings.Prop.ShowServerDetails;
            set
            {
                if (App.Settings.Prop.ShowServerDetails == value)
                    return;

                App.Settings.Prop.ShowServerDetails = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool AlwaysOnTop
        {
            get => App.Settings.Prop.AlwaysOnTop;
            set
            {
                if (App.Settings.Prop.AlwaysOnTop == value)
                    return;

                App.Settings.Prop.AlwaysOnTop = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool CheckForUpdates
        {
            get => App.Settings.Prop.CheckForUpdates;
            set
            {
                if (App.Settings.Prop.CheckForUpdates == value)
                    return;

                App.Settings.Prop.CheckForUpdates = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool BackgroundUpdatesEnabled
        {
            get => App.Settings.Prop.BackgroundUpdatesEnabled;
            set
            {
                if (App.Settings.Prop.BackgroundUpdatesEnabled == value)
                    return;

                App.Settings.Prop.BackgroundUpdatesEnabled = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool EnableActivityTracking
        {
            get => App.Settings.Prop.EnableActivityTracking;
            set
            {
                if (App.Settings.Prop.EnableActivityTracking == value)
                    return;

                App.Settings.Prop.EnableActivityTracking = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public bool DeveloperMode
        {
            get => App.Settings.Prop.DeveloperMode;
            set
            {
                if (App.Settings.Prop.DeveloperMode == value)
                    return;

                App.Settings.Prop.DeveloperMode = value;
                OnPropertyChanged(String.Empty);
                QueueSave();
            }
        }

        public string RobloxStatusText
        {
            get
            {
                if (!App.IsPlayerInstalled)
                    return "Rovian has not installed Roblox Player yet. It downloads and installs it on the first launch.";

                string version = String.IsNullOrWhiteSpace(App.PlayerState.Prop.VersionGuid)
                    ? "unknown version"
                    : App.PlayerState.Prop.VersionGuid;

                return $"Roblox Player is managed by Rovian. Version: {version}";
            }
        }

        public string RobloxPathText
        {
            get
            {
                string versionDir = App.IsPlayerInstalled && !String.IsNullOrWhiteSpace(App.PlayerState.Prop.VersionGuid)
                    ? Path.Combine(Paths.Versions, App.PlayerState.Prop.VersionGuid)
                    : Paths.Versions;

                return $"Install location: {versionDir}";
            }
        }

        public void Refresh()
        {
            OnPropertyChanged(String.Empty);
            RefreshThumbnailCacheInfo();

            if (!_updateChecked && !_updateBusy)
                _ = CheckForUpdatesAsync();
        }

        public void RefreshThumbnailCacheInfo()
        {
            OnPropertyChanged(nameof(ThumbnailCacheFolderDisplay));
            OnPropertyChanged(nameof(ThumbnailCacheUsageText));
            OnPropertyChanged(nameof(ThumbnailCacheUsagePercent));
            OnPropertyChanged(nameof(MetadataCacheStatusText));
            OnPropertyChanged(nameof(MetadataCachePath));
            _ = UpdateThumbnailCacheUsageAsync();
        }

        public async Task UpdateThumbnailCacheUsageAsync()
        {
            if (_cacheUsageBusy)
                return;

            _cacheUsageBusy = true;

            try
            {
                _cacheUsageBytes = await Task.Run(() => ThumbnailDiskCache.GetUsageBytes());
                _cacheUsageLoaded = true;

                OnPropertyChanged(nameof(ThumbnailCacheUsageText));
                OnPropertyChanged(nameof(ThumbnailCacheUsagePercent));
            }
            finally
            {
                _cacheUsageBusy = false;
            }
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes >= 1024L * 1024 * 1024)
                return $"{bytes / (1024.0 * 1024 * 1024):0.##} GB";

            if (bytes >= 1024L * 1024)
                return $"{bytes / (1024.0 * 1024):0.#} MB";

            if (bytes >= 1024L)
                return $"{bytes / 1024.0:0.#} KB";

            return $"{bytes} B";
        }

        private void Save()
        {
            _autoSaveTimer.Stop();
            SaveNow(true);
        }

        /// <summary>Writes the current settings to Settings.json.</summary>
        public void SaveNow(bool showToast)
        {
            App.Settings.Save();
            App.State.Save();

            ImageLoader.TrimCache();

            StartupService.SetEnabled(App.Settings.Prop.StartWithWindows);

            if (MainWindow.Current is not null)
            {
                MainWindow.Current.Topmost = App.Settings.Prop.AlwaysOnTop;
                MainWindow.Current.RefreshRichPresence();
            }

            _ = ApplyThumbnailCacheLimitsAsync();

            // Starts or stops the 1-minute background cache updater right away.
            GameMetadataService.ApplySettings();

            if (showToast)
                SettingsSaved?.Invoke(this, EventArgs.Empty);
        }

        private async Task ApplyThumbnailCacheLimitsAsync()
        {
            await Task.Run(() => ThumbnailDiskCache.ApplyLimits());
            await UpdateThumbnailCacheUsageAsync();
        }
    }
}
