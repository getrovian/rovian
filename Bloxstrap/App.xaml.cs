using System.Reflection;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Shell;
using System.Windows.Threading;

using Microsoft.Win32;

namespace Bloxstrap
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        // TODO: move the rest of these to StaticContent.cs at some point
#if QA_BUILD
        public const string ProjectName = "Rovian";
#else
        public const string ProjectName = "Rovian";
#endif
        public const string ProjectOwner = "Rovian";
        public const string ProjectRepository = "getrovian/rovian";

        public const string RobloxPlayerAppName = "RobloxPlayerBeta";
        public const string RobloxStudioAppName = "RobloxStudioBeta";

        // simple shorthand for extremely frequently used and long string - this goes under HKCU
        // old subkey name is kept for compatibility purposes
        public const string UninstallKey = $@"Software\Microsoft\Windows\CurrentVersion\Uninstall\Rovian";

        public static LaunchSettings LaunchSettings { get; private set; } = null!;

        public static BuildMetadataAttribute BuildMetadata = Assembly.GetExecutingAssembly().GetCustomAttribute<BuildMetadataAttribute>()!;

        public static string Version = GetAppVersion();

        private static string GetAppVersion()
        {
            var assembly = Assembly.GetExecutingAssembly();

            // Keep prerelease labels like 2.14.0-alpha instead of the numeric assembly version.
            string? informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            if (!String.IsNullOrWhiteSpace(informationalVersion))
            {
                int plusIdx = informationalVersion.IndexOf('+');
                if (plusIdx != -1)
                    informationalVersion = informationalVersion[..plusIdx];

                if (!String.IsNullOrWhiteSpace(informationalVersion))
                    return informationalVersion;
            }

            return assembly.GetName().Version!.ToString()[..^2];
        }

        public static Bootstrapper? Bootstrapper { get; set; } = null!;

        public static bool IsActionBuild => !String.IsNullOrEmpty(BuildMetadata.CommitRef);

        public static bool IsProductionBuild => IsActionBuild && BuildMetadata.CommitRef.StartsWith("tag", StringComparison.Ordinal);

        public static bool IsPlayerInstalled => App.PlayerState.IsSaved && !String.IsNullOrEmpty(App.PlayerState.Prop.VersionGuid);

        public static bool IsStudioInstalled => App.StudioState.IsSaved && !String.IsNullOrEmpty(App.StudioState.Prop.VersionGuid);

        public static readonly MD5 MD5Provider = MD5.Create();

        public static readonly Logger Logger = new();

        public static readonly Dictionary<string, BaseTask> PendingSettingTasks = new();

        public static readonly JsonManager<Settings> Settings = new();

        public static readonly Services.LibraryService Library = new();

        public static readonly Services.DiscoveryService Discovery = new(new Services.RobloxDiscoveryProvider());

        /// <summary>
        /// Snapshot of the Rovian window used for cross-thread notifications. May be null before the window is created.
        /// </summary>
        public static UI.Elements.Rovian.MainWindow? RovianWindow { get; set; }

        public static readonly JsonManager<State> State = new();

        public static readonly LazyJsonManager<DistributionState> PlayerState = new(nameof(PlayerState));

        public static readonly LazyJsonManager<DistributionState> StudioState = new(nameof(StudioState));

        public static readonly FastFlagManager FastFlags = new();

        public static readonly HttpClient HttpClient = new(
            new HttpClientLoggingHandler(
                new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All }
            )
        );

        private static bool _showingExceptionDialog = false;

        private static string? _webUrl = null;
        public static string WebUrl
        {
            get {
                if (_webUrl != null)
                    return _webUrl;

                string url = ConstructBloxstrapWebUrl();
                if (Settings.Loaded) // only cache if settings are done loading
                    _webUrl = url;
                return url;
            }
        }
        
        public static void Terminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
        {
            int exitCodeNum = (int)exitCode;

            Logger.WriteLine("App::Terminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

            Environment.Exit(exitCodeNum);
        }

        public static void SoftTerminate(ErrorCode exitCode = ErrorCode.ERROR_SUCCESS)
        {
            int exitCodeNum = (int)exitCode;

            Logger.WriteLine("App::SoftTerminate", $"Terminating with exit code {exitCodeNum} ({exitCode})");

            Current.Dispatcher.Invoke(() => Current.Shutdown(exitCodeNum));
        }

        void GlobalExceptionHandler(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;

            Logger.WriteLine("App::GlobalExceptionHandler", "An exception occurred");

            FinalizeExceptionHandling(e.Exception);
        }

        public static void FinalizeExceptionHandling(AggregateException ex)
        {
            foreach (var innerEx in ex.InnerExceptions)
                Logger.WriteException("App::FinalizeExceptionHandling", innerEx);

            FinalizeExceptionHandling(ex.GetBaseException(), false);
        }

        public static void FinalizeExceptionHandling(Exception ex, bool log = true)
        {
            if (log)
                Logger.WriteException("App::FinalizeExceptionHandling", ex);

            if (_showingExceptionDialog)
                return;

            _showingExceptionDialog = true;

            SendLog();

            if (Bootstrapper?.Dialog != null)
            {
                if (Bootstrapper.Dialog.TaskbarProgressValue == 0)
                    Bootstrapper.Dialog.TaskbarProgressValue = 1; // make sure it's visible

                Bootstrapper.Dialog.TaskbarProgressState = TaskbarItemProgressState.Error;
            }

            Frontend.ShowExceptionDialog(ex);

            Terminate(ErrorCode.ERROR_INSTALL_FAILURE);
        }

        public static string ConstructBloxstrapWebUrl()
        {
            // Rovian does not run any hosted telemetry or web service.
            return "";
        }

        public static bool CanSendLogs()
        {
            // Rovian never uploads logs anywhere. They stay on this machine.
            return false;

        }

        public static bool HasNoPublishedReleases { get; private set; }

        public static string GetUpdateChannelLabel(string? channel) =>
            String.Equals(channel, "alpha", StringComparison.OrdinalIgnoreCase) ? "alpha" : "stable";

        public static Task<GithubRelease?> GetLatestRelease() =>
            GetLatestRelease(null, StaticContent.VersionApiURL, TimeSpan.FromSeconds(8));

        public static Task<GithubRelease?> GetLatestRelease(string? channel) =>
            GetLatestRelease(channel is null ? null : GetUpdateChannelLabel(channel), StaticContent.VersionApiURL, TimeSpan.FromSeconds(8));

        internal static Task<GithubRelease?> GetLatestRelease(string apiUrl, TimeSpan apiTimeout) =>
            GetLatestRelease(null, apiUrl, apiTimeout);

        internal static async Task<GithubRelease?> GetLatestRelease(string? channel, string apiUrl, TimeSpan apiTimeout)
        {
            const string LOG_IDENT = "App::GetLatestRelease";

            HasNoPublishedReleases = false;

            // Offline mode turns off launcher network requests, including update checks.
            if (Services.OfflineMode.IsEnabled)
            {
                Logger.WriteLine(LOG_IDENT, "Offline mode is on, skipping update check");
                return null;
            }

            // Ask the Rovian API first; fall back to the GitHub releases API if it is unavailable.
            // Keep this request short so a hanging api.kovano.lat does not stall the GitHub fallback.
            try
            {
                // Cache-bust so a CDN in front of the API does not hand back an old release.
                string requestUrl = apiUrl + (apiUrl.Contains('?') ? "&" : "?") + "t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();

                using var apiTimeoutToken = new CancellationTokenSource(apiTimeout);
                var apiRelease = await Http.GetJson<GithubRelease>(requestUrl, apiTimeoutToken.Token);

                if (apiRelease is not null && channel is not null && apiRelease.Channels is not null
                    && apiRelease.Channels.TryGetValue(channel, out GithubRelease? channelRelease)
                    && channelRelease is not null
                    && !String.IsNullOrWhiteSpace(channelRelease.TagName)
                    && channelRelease.Assets is not null
                    && channelRelease.Assets.Count > 0)
                {
                    Logger.WriteLine(LOG_IDENT, $"Latest {channel} version from {apiUrl}: {channelRelease.TagName}");
                    return channelRelease;
                }

                if (apiRelease is not null
                    && !String.IsNullOrWhiteSpace(apiRelease.TagName)
                    && apiRelease.Assets is not null
                    && apiRelease.Assets.Count > 0)
                {
                    Logger.WriteLine(LOG_IDENT, $"Latest version from {apiUrl}: {apiRelease.TagName}");
                    return apiRelease;
                }

                Logger.WriteLine(LOG_IDENT, $"{apiUrl} returned no usable release data, falling back to GitHub");
            }
            catch (Exception ex)
            {
                Logger.WriteLine(LOG_IDENT, $"Could not reach {apiUrl}, falling back to GitHub: {ex.Message}");
            }

            try
            {
                GithubRelease? releaseInfo;

                if (String.Equals(channel, "alpha", StringComparison.OrdinalIgnoreCase))
                {
                    var releases = await Http.GetJson<List<GithubRelease>>($"https://api.github.com/repos/{ProjectRepository}/releases?per_page=10");
                    releaseInfo = releases?.FirstOrDefault(x => !x.Draft && !String.IsNullOrWhiteSpace(x.TagName) && x.Assets is not null && x.Assets.Count > 0);
                }
                else
                {
                    releaseInfo = await Http.GetJson<GithubRelease>($"https://api.github.com/repos/{ProjectRepository}/releases/latest");
                }

                if (releaseInfo is null || releaseInfo.Assets is null)
                {
                    Logger.WriteLine(LOG_IDENT, "Encountered invalid data");
                    return null;
                }

                return releaseInfo;
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                HasNoPublishedReleases = true;
                Logger.WriteLine(LOG_IDENT, "No releases are published for this repository");
            }
            catch (Exception ex)
            {
                Logger.WriteException(LOG_IDENT, ex);
            }

            return null;
        }

        public static void SendStat(string key, string value)
        {
            // Rovian does not collect or upload usage statistics.
        }

        public static void SendLog()
        {
            // Rovian does not upload logs. They stay on this machine.
        }

        public static void AssertWindowsOSVersion()
        {
            const string LOG_IDENT = "App::AssertWindowsOSVersion";

            int major = Environment.OSVersion.Version.Major;
            if (major < 10) // Windows 10 and newer only
            {
                Logger.WriteLine(LOG_IDENT, $"Detected unsupported Windows version ({Environment.OSVersion.Version}).");

                if (!LaunchSettings.QuietFlag.Active)
                    Frontend.ShowMessageBox(Strings.App_OSDeprecation_Win7_81, MessageBoxImage.Error);

                Terminate(ErrorCode.ERROR_INVALID_FUNCTION);
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            const string LOG_IDENT = "App::OnStartup";

            Locale.Initialize();

            base.OnStartup(e);

            Logger.WriteLine(LOG_IDENT, $"Starting {ProjectName} v{Version}");

            string userAgent = $"{ProjectName}/{Version}";

            if (IsActionBuild)
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from commit {BuildMetadata.CommitHash} ({BuildMetadata.CommitRef})");

                if (IsProductionBuild)
                    userAgent += $" (Production)";
                else
                    userAgent += $" (Artifact {BuildMetadata.CommitHash}, {BuildMetadata.CommitRef})";
            }
            else
            {
                Logger.WriteLine(LOG_IDENT, $"Compiled {BuildMetadata.Timestamp.ToFriendlyString()} from {BuildMetadata.Machine}");

#if QA_BUILD
                userAgent += " (QA)";
#else
                userAgent += $" (Build {Convert.ToBase64String(Encoding.UTF8.GetBytes(BuildMetadata.Machine))})";
#endif
            }

            Logger.WriteLine(LOG_IDENT, $"OSVersion: {Environment.OSVersion}");

            Logger.WriteLine(LOG_IDENT, $"Loaded from {Paths.Process}");
            Logger.WriteLine(LOG_IDENT, $"Temp path is {Paths.Temp}");
            Logger.WriteLine(LOG_IDENT, $"WindowsStartMenu path is {Paths.WindowsStartMenu}");

            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            HttpClient.Timeout = TimeSpan.FromSeconds(30);
            HttpClient.DefaultRequestHeaders.Add("User-Agent", userAgent);

            LaunchSettings = new LaunchSettings(e.Args);

            // installation check begins here
            using var uninstallKey = Registry.CurrentUser.OpenSubKey(UninstallKey);
            string? installLocation = null;
            bool fixInstallLocation = false;
            
            if (uninstallKey?.GetValue("InstallLocation") is string value)
            {
                if (Directory.Exists(value))
                {
                    installLocation = value;
                }
                else
                {
                    // check if user profile folder has been renamed
                    var match = Regex.Match(value, @"^[a-zA-Z]:\\Users\\([^\\]+)", RegexOptions.IgnoreCase);

                    if (match.Success)
                    {
                        string newLocation = value.Replace(match.Value, Paths.UserProfile, StringComparison.InvariantCultureIgnoreCase);

                        if (Directory.Exists(newLocation))
                        {
                            installLocation = newLocation;
                            fixInstallLocation = true;
                        }
                    }
                }
            }

            // silently change install location if we detect a portable run
            if (installLocation is null && Directory.GetParent(Paths.Process)?.FullName is string processDir)
            {
                var files = Directory.GetFiles(processDir).Select(x => Path.GetFileName(x)).ToArray();

                // check if settings.json and state.json are the only files in the folder
                if (files.Length <= 3 && files.Contains("Settings.json") && files.Contains("State.json"))
                {
                    installLocation = processDir;
                    fixInstallLocation = true;
                }
            }

            if (fixInstallLocation && installLocation is not null)
            {
                var installer = new Installer
                {
                    InstallLocation = installLocation,
                    IsImplicitInstall = true
                };

                if (installer.CheckInstallLocation())
                {
                    Logger.WriteLine(LOG_IDENT, $"Changing install location to '{installLocation}'");
                    installer.DoInstall();
                }
                else
                {
                    // force reinstall
                    installLocation = null;
                }
            }

            if (installLocation is null)
            {
                Logger.Initialize(true);
                Logger.WriteLine(LOG_IDENT, "Not installed, launching the installer");
                AssertWindowsOSVersion(); // prevent new installs from unsupported operating systems
                LaunchHandler.LaunchInstaller();
            }
            else
            {
                Paths.Initialize(installLocation);

                Logger.WriteLine(LOG_IDENT, "Entering main logic");
                
                // v2.12.0 --- this is immensely dumb and i'm sorry
                // the auto updater will expect the old version to already be present at the path
                // but the old version is at Bloxstrap.exe and the new version will look for Corestrap.exe
                // so we need to trick it by coping the old version over
                if (File.Exists(Paths.ApplicationOld) && !File.Exists(Paths.Application))
                    File.Copy(Paths.ApplicationOld, Paths.Application);

                // ensure executable is in the install directory
                if (Paths.Process != Paths.Application && !File.Exists(Paths.Application))
                {
                    Logger.WriteLine(LOG_IDENT, "Copying to install directory");
                    File.Copy(Paths.Process, Paths.Application);
                }

                Logger.Initialize(LaunchSettings.UninstallFlag.Active);

                if (!Logger.Initialized && !Logger.NoWriteMode)
                {
                    Logger.WriteLine(LOG_IDENT, "Possible duplicate launch detected, terminating.");
                    Terminate();
                }

                Settings.Load();
                State.Load();
                FastFlags.Load();

                if (!Locale.SupportedLocales.ContainsKey(Settings.Prop.Locale))
                {
                    Settings.Prop.Locale = "nil";
                    Settings.Save();
                }

                Logger.WriteLine(LOG_IDENT, $"Developer mode: {Settings.Prop.DeveloperMode}");
                Logger.WriteLine(LOG_IDENT, $"Web environment: {Settings.Prop.WebEnvironment}");

                Locale.Set(Settings.Prop.Locale);

                if (!LaunchSettings.BypassUpdateCheck)
                    Installer.HandleUpgrade();

                LaunchHandler.ProcessLaunchArgs();
            }

            // you must *explicitly* call terminate when everything is done, it won't be called implicitly
            Logger.WriteLine(LOG_IDENT, "Startup finished");
        }
    }
}
