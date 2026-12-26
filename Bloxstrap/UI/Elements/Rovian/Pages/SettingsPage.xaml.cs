using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Services;
using Bloxstrap.UI.Utility;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class SettingsPage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "SettingsPage";

        private readonly SettingsViewModel _viewModel = new();
        private bool _ready;

        public SettingsPage()
        {
            DataContext = _viewModel;

            InitializeComponent();

            _viewModel.SettingsSaved += (_, _) =>
                MainWindow.Current?.ShowToast("Settings saved", "Your preferences were saved.");

            LoadThemeSelection();
            LoadStartPageSelection();
            LoadLibrarySortSelection();

            _ready = true;
        }

        public Task RefreshAsync()
        {
            _viewModel.Refresh();
            LoadThemeSelection();
            LoadStartPageSelection();
            LoadLibrarySortSelection();

            return Task.CompletedTask;
        }

        private void LoadThemeSelection()
        {
            _ready = false;

            var theme = App.Settings.Prop.Theme;

            ThemeSystem.IsChecked = theme == Enums.Theme.Default;
            ThemeDark.IsChecked = theme == Enums.Theme.Dark;
            ThemeLight.IsChecked = theme == Enums.Theme.Light;

            _ready = true;
        }

        private void LoadStartPageSelection()
        {
            _ready = false;

            string page = App.Settings.Prop.StartPage;

            StartPageHome.IsChecked = page == "home";
            StartPageLibrary.IsChecked = page == "library";
            StartPageDiscovery.IsChecked = page == "discovery";
            StartPageLast.IsChecked = page == "last";

            _ready = true;
        }

        private void StartPage_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string name)
                return;

            if (name is not ("home" or "library" or "discovery" or "last"))
                return;

            App.Settings.Prop.StartPage = name;
            _viewModel.QueueSave();
        }

        private void LoadLibrarySortSelection()
        {
            _ready = false;

            string sort = App.Settings.Prop.LibrarySort;

            LibrarySortAdded.IsChecked = sort == "added" || (sort != "played" && sort != "plays" && sort != "name" && sort != "rating");
            LibrarySortPlayed.IsChecked = sort == "played";
            LibrarySortPlays.IsChecked = sort == "plays";
            LibrarySortName.IsChecked = sort == "name";
            LibrarySortRating.IsChecked = sort == "rating";

            _ready = true;
        }

        private void LibrarySort_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string sort)
                return;

            if (sort is not ("added" or "played" or "plays" or "name" or "rating"))
                return;

            App.Settings.Prop.LibrarySort = sort;
            _viewModel.QueueSave();
        }

        private void Theme_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string name)
                return;

            if (!Enum.TryParse<Enums.Theme>(name, out var theme))
                return;

            App.Settings.Prop.Theme = theme;
            _viewModel.QueueSave();

            try
            {
                MainWindow.Current?.ApplyTheme();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to apply theme: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void ClearImageCache_Click(object sender, RoutedEventArgs e)
        {
            ImageLoader.ClearCache();
            MainWindow.Current?.ShowToast("Image cache cleared", "Game images will load again when needed.");
        }

        private void SelectThumbnailFolder_Click(object sender, RoutedEventArgs e)
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "Choose a folder for Rovian thumbnails",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = true
            };

            string current = _viewModel.ThumbnailCacheFolderDisplay;

            if (Directory.Exists(current))
                dialog.SelectedPath = current;

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                return;

            _viewModel.ThumbnailCacheFolder = dialog.SelectedPath;
            MainWindow.Current?.ShowToast("Thumbnail folder changed", "Click Save to keep this folder.");
        }

        private void ClearThumbnailCache_Click(object sender, RoutedEventArgs e)
        {
            ThumbnailDiskCache.Clear();
            ImageLoader.ClearCache();
            _viewModel.RefreshThumbnailCacheInfo();
            MainWindow.Current?.ShowToast("Thumbnail cache cleared", "Saved game images were removed from this PC.");
        }

        private void OpenAdvancedSettings_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);

            using var interlock = new InterProcessLock("Settings");

            if (!interlock.IsAcquired)
            {
                MainWindow.Current?.ShowToast("Advanced settings are already open");
                return;
            }

            try
            {
                var settingsWindow = new UI.Elements.Settings.MainWindow(false);

                if (window is not null && window.IsVisible)
                {
                    settingsWindow.Owner = window;
                    settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                }

                settingsWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to open advanced settings: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not open advanced settings");
            }

            _viewModel.Refresh();
            LoadThemeSelection();
            LoadStartPageSelection();
            LoadLibrarySortSelection();
        }

        private sealed class SettingsBackup
        {
            public Bloxstrap.Models.Persistable.Settings? Settings { get; set; }
            public Bloxstrap.Models.Persistable.State? State { get; set; }
        }

        private void ExportSettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export Rovian settings",
                Filter = "Rovian settings backup (*.json)|*.json",
                DefaultExt = ".json",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = $"Rovian-Settings-{DateTime.Now:yyyy-MM-dd}.json"
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            try
            {
                var backup = new SettingsBackup
                {
                    Settings = App.Settings.Prop,
                    State = App.State.Prop
                };

                string json = JsonSerializer.Serialize(backup, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(dialog.FileName, json);
                MainWindow.Current?.ShowToast("Settings exported", $"Saved to {Path.GetFileName(dialog.FileName)}.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to export settings: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not export settings", "Choose another folder and try again.");
            }
        }

        private void ImportSettings_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import Rovian settings",
                Filter = "Rovian settings backup (*.json)|*.json|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            try
            {
                var info = new FileInfo(dialog.FileName);

                if (info.Length > 4 * 1024 * 1024)
                    throw new InvalidDataException("File is too large.");

                string json = File.ReadAllText(dialog.FileName);
                var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
                var backup = JsonSerializer.Deserialize<SettingsBackup>(json, options);

                if (backup?.Settings is null)
                    throw new InvalidDataException("Not a Rovian settings backup.");

                App.Settings.Prop = backup.Settings;

                if (backup.State is not null)
                    App.State.Prop = backup.State;

                App.Settings.Save();
                App.State.Save();

                _viewModel.Refresh();
                LoadThemeSelection();
                LoadStartPageSelection();
                LoadLibrarySortSelection();
                _viewModel.SaveNow(false);

                MainWindow.Current?.ApplyTheme();
                MainWindow.Current?.ApplyTraySetting();
                MainWindow.Current?.ApplyUpdateIntervalSetting();
                MainWindow.Current?.RefreshRichPresence();
                MainWindow.Current?.ShowToast("Settings imported", "Your preferences were loaded.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to import settings: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not import settings", "That file is not a valid Rovian settings backup.");
            }
        }

        private void ResetSettings_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                Window.GetWindow(this),
                "Reset all Rovian settings to their default values? Your library is kept.",
                "Rovian",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
                return;

            try
            {
                App.Settings.Prop = new Bloxstrap.Models.Persistable.Settings();
                App.Settings.Save();

                _viewModel.Refresh();
                LoadThemeSelection();
                LoadStartPageSelection();
                LoadLibrarySortSelection();
                _viewModel.SaveNow(false);

                MainWindow.Current?.ApplyTheme();
                MainWindow.Current?.ApplyTraySetting();
                MainWindow.Current?.ApplyUpdateIntervalSetting();
                MainWindow.Current?.RefreshRichPresence();
                MainWindow.Current?.ShowToast("Settings reset", "Default settings restored. Your library was kept.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to reset settings: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not reset settings");
            }
        }
    }
}
