using System.Windows;

using Bloxstrap.Services;

namespace Bloxstrap.UI.Elements.Rovian
{
    public partial class WhatsNewDialog : Base.WpfUiWindow
    {
        private const string LOG_IDENT = "WhatsNewDialog";

        private readonly GithubRelease _release;
        private bool _busy;

        public WhatsNewDialog(GithubRelease release)
        {
            _release = release;

            InitializeComponent();

            HeaderText.Text = $"What's new in Rovian {release.TagName}";
            SubText.Text = String.IsNullOrWhiteSpace(release.Name) ? release.TagName : release.Name;
            BodyText.Text = String.IsNullOrWhiteSpace(release.Body)
                ? "No release notes were published for this version."
                : release.Body.Replace("\r\n", "\n");
        }

        public static void Show(Window? owner, GithubRelease release)
        {
            var dialog = new WhatsNewDialog(release);

            if (owner is not null && owner.IsVisible)
            {
                dialog.Owner = owner;
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            }

            dialog.ShowDialog();
        }

        private async void Update_Click(object sender, RoutedEventArgs e)
        {
            if (_busy)
                return;

            _busy = true;
            UpdateButton.IsEnabled = false;
            StatusText.Text = "Checking for updates...";

            try
            {
                var progress = new Progress<string>(message => StatusText.Text = message);
                var result = await LauncherUpdateService.UpdateAsync(App.Settings.Prop.UpdateChannel, progress, allowSameVersion: true);

                if (result.Started)
                {
                    StatusText.Text = result.Message;
                    await Task.Delay(250);
                    MainWindow.Current?.AllowClose();
                    Application.Current.Shutdown();
                    return;
                }

                StatusText.Text = result.Message;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Update failed: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                StatusText.Text = "Could not update Rovian.";
            }
            finally
            {
                _busy = false;
                if (IsLoaded)
                    UpdateButton.IsEnabled = true;
            }
        }

        private void OpenRelease_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string url = $"https://github.com/{App.ProjectRepository}/releases/tag/{_release.TagName}";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to open release page: {ex.Message}");
            }
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Close();
    }
}
