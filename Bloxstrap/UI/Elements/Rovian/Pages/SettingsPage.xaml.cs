using System.Windows;
using System.Windows.Controls;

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

            _ready = true;
        }

        public Task RefreshAsync()
        {
            _viewModel.Refresh();
            LoadThemeSelection();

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

        private void Theme_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string name)
                return;

            if (!Enum.TryParse<Enums.Theme>(name, out var theme))
                return;

            App.Settings.Prop.Theme = theme;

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
        }
    }
}
