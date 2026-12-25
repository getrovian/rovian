using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

using Bloxstrap.Integrations;
using Bloxstrap.UI.Elements.Rovian.Pages;
using Bloxstrap.UI.Utility;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Rovian's main launcher window. Hosts the sidebar navigation and the page content.
    /// </summary>
    public partial class MainWindow : Base.WpfUiWindow
    {
        private const string LOG_IDENT = "MainWindow";

        public static MainWindow? Current { get; private set; }

        private readonly Stack<(string Key, UserControl Page)> _history = new();

        private UserControl? _currentPage;
        private string _currentKey = "";

        private HomePage? _homePage;
        private LibraryPage? _libraryPage;
        private DiscoveryPage? _discoveryPage;
        private SettingsPage? _settingsPage;

        private RovianLauncherRichPresence? _richPresence;
        private string _presenceDetails = "Using Rovian";

        private bool _ready;
        private bool _launcherUpdateNotified;

        public MainWindow(string initialPage = "home")
        {
            InitializeComponent();

            Current = this;
            App.RovianWindow = this;

            LoadWindowState();

            Topmost = App.Settings.Prop.AlwaysOnTop;

            _ready = true;

            Navigate(String.IsNullOrWhiteSpace(initialPage) ? "home" : initialPage, addToHistory: false);

            // Keeps RovianCache.json up to date in the background (every minute by default).
            Services.GameMetadataService.Start();

            RefreshRichPresence();

            _ = CheckLauncherUpdateAsync();
        }

        /// <summary>Starts, stops or restarts the launcher Discord presence from the settings.</summary>
        public void RefreshRichPresence()
        {
            _richPresence?.Dispose();
            _richPresence = null;

            try
            {
                _richPresence = new RovianLauncherRichPresence();
                _richPresence.SetDetails(_presenceDetails);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not refresh launcher presence: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        #region Window state

        private void LoadWindowState()
        {
            try
            {
                // Read the screen size so the window always fits, including the first run
                // where no size was saved yet and after the screen resolution changed.
                double workWidth = SystemParameters.WorkArea.Width;
                double workHeight = SystemParameters.WorkArea.Height;
                bool widthRestored = false;
                bool heightRestored = false;

                if (App.Settings.Prop.RememberWindowSize)
                {
                    var state = App.State.Prop.MainWindow;

                    if (state.Width >= MinWidth)
                    {
                        Width = state.Width;
                        widthRestored = true;
                    }

                    if (state.Height >= MinHeight)
                    {
                        Height = state.Height;
                        heightRestored = true;
                    }

                    if (state.Left > 0 && state.Top > 0 && state.Left < SystemParameters.VirtualScreenWidth && state.Top < SystemParameters.VirtualScreenHeight)
                    {
                        WindowStartupLocation = WindowStartupLocation.Manual;
                        Left = state.Left;
                        Top = state.Top;
                    }
                }

                if (workWidth > 0 && (!widthRestored || Width > workWidth))
                    Width = Math.Min(Width, Math.Max(MinWidth, workWidth - 32));

                if (workHeight > 0 && (!heightRestored || Height > workHeight))
                    Height = Math.Min(Height, Math.Max(MinHeight, workHeight - 32));
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not load window state: {ex.Message}");
            }
        }

        private void SaveWindowState()
        {
            try
            {
                if (!String.IsNullOrEmpty(_currentKey))
                    App.State.Prop.LastPage = _currentKey;

                if (App.Settings.Prop.RememberWindowSize)
                {
                    var state = App.State.Prop.MainWindow;

                    state.Width = ActualWidth;
                    state.Height = ActualHeight;

                    if (WindowState == System.Windows.WindowState.Normal)
                    {
                        state.Left = Left;
                        state.Top = Top;
                    }
                }

                App.State.Save();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not save window state: {ex.Message}");
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            SaveWindowState();

            Services.GameMetadataService.Stop();
            Services.GameMetadataService.Save();

            try
            {
                if (App.Settings.Loaded)
                    App.Settings.Save();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not save settings: {ex.Message}");
            }

            _richPresence?.Dispose();
            _richPresence = null;

            if (ReferenceEquals(Current, this))
                Current = null;

            if (ReferenceEquals(App.RovianWindow, this))
                App.RovianWindow = null;
        }

        #endregion

        #region Navigation

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string key)
                return;

            Navigate(key);
        }

        public void Navigate(string key, bool addToHistory = true)
        {
            key = key.ToLowerInvariant();

            UserControl page = key switch
            {
                "library" => _libraryPage ??= new LibraryPage(),
                "discovery" => _discoveryPage ??= new DiscoveryPage(),
                "settings" => _settingsPage ??= new SettingsPage(),
                _ => _homePage ??= new HomePage()
            };

            key = key switch
            {
                "library" or "discovery" or "settings" => key,
                _ => "home"
            };

            if (addToHistory && _currentPage is not null && _currentKey != key)
                _history.Push((_currentKey, _currentPage));

            ShowPage(key, page);
        }

        public void OpenDetails(ExperienceViewModel experience)
        {
            if (experience is null)
                return;

            if (_currentPage is not null)
                _history.Push((_currentKey, _currentPage));

            _presenceDetails = String.IsNullOrWhiteSpace(experience.Name)
                ? "Viewing an experience"
                : $"Viewing {experience.Name}";

            var page = new DetailsPage(experience);
            ShowPage("", page);
        }

        public void GoBack()
        {
            if (_history.Count == 0)
            {
                Navigate("home", addToHistory: false);
                return;
            }

            var (key, page) = _history.Pop();
            ShowPage(key, page);
        }

        private void ShowPage(string key, UserControl page)
        {
            _currentPage = page;
            _currentKey = key;

            PageHost.Content = page;

            PlayPageTransition(page);

            string title = key switch
            {
                "" => "",
                "home" => "Home",
                "library" => "Library",
                "discovery" => "Discovery",
                "settings" => "Settings",
                _ => "Rovian"
            };

            PageTitle.Text = title;

            PlayTitleTransition();

            SearchBox.Visibility = key is "home" or "library" or "discovery" ? Visibility.Visible : Visibility.Collapsed;

            SetNavSelection(key);

            _presenceDetails = key switch
            {
                "home" => "Browsing Home",
                "library" => "Browsing Library",
                "discovery" => "Browsing Discovery",
                "settings" => "In Settings",
                _ => _presenceDetails
            };

            _richPresence?.SetDetails(_presenceDetails);

            if (page is Pages.IRefreshablePage refreshable)
                _ = refreshable.RefreshAsync();
        }

        #region Transitions

        private static readonly Duration PageFadeDuration = new(TimeSpan.FromMilliseconds(200));
        private static readonly Duration PageSlideDuration = new(TimeSpan.FromMilliseconds(260));
        private static readonly Duration TitleFadeDuration = new(TimeSpan.FromMilliseconds(160));

        private static CubicEase TransitionEase => new() { EasingMode = EasingMode.EaseOut };

        /// <summary>
        /// Fades the new page in while it slides up a little, so tab changes do not snap into place.
        /// </summary>
        private void PlayPageTransition(UserControl page)
        {
            if (DeviceProfile.EffectiveLowEnd || App.Settings.Prop.DisableAnimations)
            {
                page.Opacity = 1;
                page.RenderTransform = Transform.Identity;
                return;
            }

            try
            {
                var offset = new TranslateTransform(0, 16);

                page.RenderTransform = offset;
                page.Opacity = 0;

                var fade = new DoubleAnimation(0, 1, PageFadeDuration)
                {
                    EasingFunction = TransitionEase
                };

                var slide = new DoubleAnimation(16, 0, PageSlideDuration)
                {
                    EasingFunction = TransitionEase
                };

                page.BeginAnimation(UIElement.OpacityProperty, fade);
                offset.BeginAnimation(TranslateTransform.YProperty, slide);
            }
            catch (Exception ex)
            {
                page.Opacity = 1;
                page.RenderTransform = Transform.Identity;
                App.Logger.WriteLine(LOG_IDENT, $"Could not play page transition: {ex.Message}");
            }
        }

        /// <summary>
        /// Fades the page title in with the page.
        /// </summary>
        private void PlayTitleTransition()
        {
            if (DeviceProfile.EffectiveLowEnd || App.Settings.Prop.DisableAnimations)
            {
                PageTitle.Opacity = 1;
                PageTitle.RenderTransform = Transform.Identity;
                return;
            }

            try
            {
                var offset = new TranslateTransform(0, 6);

                PageTitle.RenderTransform = offset;
                PageTitle.Opacity = 0;

                var fade = new DoubleAnimation(0, 1, TitleFadeDuration)
                {
                    EasingFunction = TransitionEase
                };

                var slide = new DoubleAnimation(6, 0, PageFadeDuration)
                {
                    EasingFunction = TransitionEase
                };

                PageTitle.BeginAnimation(UIElement.OpacityProperty, fade);
                offset.BeginAnimation(TranslateTransform.YProperty, slide);
            }
            catch (Exception ex)
            {
                PageTitle.Opacity = 1;
                PageTitle.RenderTransform = Transform.Identity;
                App.Logger.WriteLine(LOG_IDENT, $"Could not play title transition: {ex.Message}");
            }
        }

        #endregion

        private void SetNavSelection(string key)
        {
            RadioButton? target = key switch
            {
                "home" => NavHome,
                "library" => NavLibrary,
                "discovery" => NavDiscovery,
                "settings" => NavSettings,
                _ => null
            };

            if (target is null)
            {
                // Details page: clear checked state without triggering navigation.
                _ready = false;

                foreach (var button in new[] { NavHome, NavLibrary, NavDiscovery, NavSettings })
                    button.IsChecked = false;

                _ready = true;
                return;
            }

            if (target.IsChecked != true)
            {
                _ready = false;
                target.IsChecked = true;
                _ready = true;
            }
        }

        #endregion

        #region Search and notifications

        private void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                string query = SearchBox.Text.Trim();

                if (String.IsNullOrEmpty(query))
                    return;

                Navigate("discovery");
                _discoveryPage?.Search(query);

                e.Handled = true;
            }
            else if (e.Key == Key.Escape)
            {
                SearchBox.Text = "";
                e.Handled = true;
            }
        }

        private async Task CheckLauncherUpdateAsync()
        {
            if (!App.Settings.Prop.AutoCheckLauncherUpdates || Services.OfflineMode.IsEnabled)
                return;

            try
            {
                var release = await App.GetLatestRelease();

                if (release is null || String.IsNullOrWhiteSpace(release.TagName))
                    return;

                if (Utilities.CompareVersions(release.TagName, App.Version) != VersionComparison.GreaterThan)
                    return;

                if (_launcherUpdateNotified)
                    return;

                _launcherUpdateNotified = true;
                ShowToast("Update available", $"Rovian {release.TagName} is available. Open Settings to update.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not check for a launcher update: {ex.Message}");
            }
        }

        public void ShowToast(string title, string message = "")
        {
            if (!App.Settings.Prop.ShowToasts)
                return;

            Toast.Title = title;
            Toast.Message = message;
            Toast.Show();
        }

        public void ClearSearchBox()
        {
            SearchBox.Text = "";
        }

        #endregion
    }
}
