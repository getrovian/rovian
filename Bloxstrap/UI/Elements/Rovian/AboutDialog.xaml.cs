using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap.UI.Utility;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Shows the Rovian version, links, diagnostics and keyboard shortcuts.
    /// </summary>
    public partial class AboutDialog : Base.WpfUiWindow
    {
        private const string LOG_IDENT = "AboutDialog";

        public AboutDialog()
        {
            InitializeComponent();

            VersionText.Text = $"Version {App.Version}";
            DiagnosticsText.Text = BuildDiagnostics();
            LoadRecentLog();
        }

        private void LoadRecentLog()
        {
            try
            {
                string? path = App.Logger.FileLocation;

                if (String.IsNullOrWhiteSpace(path) || !File.Exists(path))
                {
                    LogText.Text = "No local log file is available for this run.";
                    return;
                }

                string[] lines = File.ReadAllLines(path);
                LogText.Text = String.Join("\n", lines.Skip(Math.Max(0, lines.Length - 120)));
            }
            catch (Exception ex)
            {
                LogText.Text = $"Could not read the log file: {ex.Message}";
            }
        }

        private void RefreshLog_Click(object sender, RoutedEventArgs e) => LoadRecentLog();

        private void CopyLog_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(LogText.Text ?? "");
                MainWindow.Current?.ShowToast("Log copied", "Paste it into a bug report or support message.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to copy log: {ex.Message}");
                MainWindow.Current?.ShowToast("Could not copy log");
            }
        }

        /// <summary>Opens the About window owned by the given window, if any.</summary>
        public static void Show(Window? owner)
        {
            var dialog = new AboutDialog();

            if (owner is not null && owner.IsVisible)
            {
                dialog.Owner = owner;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            dialog.ShowDialog();
        }

        private static string BuildDiagnostics()
        {
            var builder = new StringBuilder();

            builder.AppendLine($"Rovian {App.Version}");
            builder.AppendLine($"OS: {Environment.OSVersion.VersionString} ({RuntimeInformation.OSArchitecture})");
            builder.AppendLine($"Runtime: {RuntimeInformation.FrameworkDescription}");

            if (!String.IsNullOrWhiteSpace(Paths.Base))
                builder.AppendLine($"Install folder: {Paths.Base}");

            string roblox = App.IsPlayerInstalled
                ? (String.IsNullOrWhiteSpace(App.PlayerState.Prop.VersionGuid) ? "installed" : $"installed ({App.PlayerState.Prop.VersionGuid})")
                : "not installed";

            builder.Append($"Roblox Player: {roblox}");
            builder.Append($" | Low-end mode: {(DeviceProfile.EffectiveLowEnd ? "on" : "off")}");

            return builder.ToString();
        }

        private void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to open {url}: {ex.Message}");
            }
        }

        private void OpenFolder(string path)
        {
            try
            {
                Directory.CreateDirectory(path);

                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"")
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to open folder {path}: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void OpenRepository_Click(object sender, RoutedEventArgs e) =>
            OpenUrl($"https://github.com/{App.ProjectRepository}");

        private void OpenReleases_Click(object sender, RoutedEventArgs e) =>
            OpenUrl($"https://github.com/{App.ProjectRepository}/releases/latest");

        private void OpenIssues_Click(object sender, RoutedEventArgs e) =>
            OpenUrl($"https://github.com/{App.ProjectRepository}/issues/new");

        private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(BuildDiagnostics());
                MainWindow.Current?.ShowToast("Diagnostics copied", "Paste them into a bug report or support message.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to copy diagnostics: {ex.Message}");
            }
        }

        private void OpenAppFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!String.IsNullOrWhiteSpace(Paths.Base))
                OpenFolder(Paths.Base);
        }

        private void OpenLogsFolder_Click(object sender, RoutedEventArgs e)
        {
            if (!String.IsNullOrWhiteSpace(Paths.Logs))
                OpenFolder(Paths.Logs);
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }

    /// <summary>
    /// Opens the About dialog when the attached button is clicked.
    /// </summary>
    public static class AboutButtonBehavior
    {
        public static readonly DependencyProperty IsEnabledProperty =
            DependencyProperty.RegisterAttached("IsEnabled", typeof(bool), typeof(AboutButtonBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

        public static bool GetIsEnabled(DependencyObject obj) => (bool)obj.GetValue(IsEnabledProperty);

        public static void SetIsEnabled(DependencyObject obj, bool value) => obj.SetValue(IsEnabledProperty, value);

        private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is not Button button)
                return;

            button.Click -= OnClick;

            if (e.NewValue is true)
                button.Click += OnClick;
        }

        private static void OnClick(object sender, RoutedEventArgs e)
        {
            if (sender is DependencyObject element)
                AboutDialog.Show(Window.GetWindow(element));
        }
    }
}
