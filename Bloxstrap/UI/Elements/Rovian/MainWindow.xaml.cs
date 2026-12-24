using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Bloxstrap.UI.Elements.Rovian.Pages;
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

        private bool _ready;

        public MainWindow(string initialPage = "home")
        {
            InitializeComponent();

            Current = this;
            App.RovianWindow = this;

            LoadWindowState();

            _ready = true;

            Navigate(String.IsNullOrWhiteSpace(initialPage) ? "home" : initialPage, addToHistory: false);
        }

        #region Window state

        private void LoadWindowState()
        {
            try
            {
                var state = App.State.Prop.MainWindow;

                if (state.Width >= MinWidth)
                    Width = state.Width;

                if (state.Height >= MinHeight)
                    Height = state.Height;

                if (state.Left > 0 && state.Top > 0 && state.Left < SystemParameters.VirtualScreenWidth && state.Top < SystemParameters.VirtualScreenHeight)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = state.Left;
                    Top = state.Top;
                }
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
                var state = App.State.Prop.MainWindow;

                state.Width = ActualWidth;
                state.Height = ActualHeight;

                if (WindowState == System.Windows.WindowState.Normal)
                {
                    state.Left = Left;
                    state.Top = Top;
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

            SetNavSelection(key);

            if (page is Pages.IRefreshablePage refreshable)
                _ = refreshable.RefreshAsync();
        }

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

        public void ShowToast(string title, string message = "")
        {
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
