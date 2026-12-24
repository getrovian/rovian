using System.Windows.Input;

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
        public ICommand SaveCommand { get; }
        public ICommand RefreshCommand { get; }

        public EventHandler? SettingsSaved;

        public SettingsViewModel()
        {
            SaveCommand = new RelayCommand(Save);
            RefreshCommand = new RelayCommand(Refresh);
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
        }

        private void Save()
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

            SettingsSaved?.Invoke(this, EventArgs.Empty);
        }
    }
}
