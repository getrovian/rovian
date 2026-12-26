using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.Utility;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class HomePage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "HomePage";

        private int _discoveryVersion;
        private bool _discoveryLoaded;
        private bool _refreshInProgress;

        public HomePage()
        {
            InitializeComponent();

            App.Library.Changed += OnLibraryChanged;
        }

        private void OnLibraryChanged()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(RefreshLibrary));
                return;
            }

            RefreshLibrary();
        }

        public Task RefreshAsync()
        {
            RefreshLibrary();

            if (App.Settings.Prop.ShowHomeDiscovery)
            {
                DiscoverSection.Visibility = Visibility.Visible;
                _ = LoadDiscoveryAsync(false);
            }
            else
            {
                DiscoverSection.Visibility = Visibility.Collapsed;
            }

            return Task.CompletedTask;
        }

        private void RefreshLibrary()
        {
            if (_refreshInProgress)
                return;

            _refreshInProgress = true;

            try
            {
                var entries = App.Library.Entries.ToList();
                int rowCount = Math.Clamp(App.Settings.Prop.HomeRowCount, SettingsViewModel.MinHomeRowCount, SettingsViewModel.MaxHomeRowCount);

                EmptyLibraryPanel.Visibility = entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                LibrarySections.Visibility = entries.Count == 0 ? Visibility.Collapsed : Visibility.Visible;

                var recent = entries
                    .Where(x => x.LastPlayedAt.HasValue)
                    .OrderByDescending(x => x.LastPlayedAt)
                    .Take(rowCount)
                    .Select(x => new ExperienceViewModel(x))
                    .ToList();

                var favorites = entries
                    .Where(x => x.IsFavorite)
                    .OrderByDescending(x => x.LastPlayedAt ?? x.AddedAt)
                    .Take(rowCount)
                    .Select(x => new ExperienceViewModel(x))
                    .ToList();

                var mostPlayed = entries
                    .Where(x => x.PlayCount > 0)
                    .OrderByDescending(x => x.PlayCount)
                    .ThenByDescending(x => x.LastPlayedAt ?? x.AddedAt)
                    .Take(rowCount)
                    .Select(x => new ExperienceViewModel(x))
                    .ToList();

                var added = entries
                    .OrderByDescending(x => x.AddedAt)
                    .Take(rowCount)
                    .Select(x => new ExperienceViewModel(x))
                    .ToList();

                RecentList.ItemsSource = recent;
                FavoritesList.ItemsSource = favorites;
                MostPlayedList.ItemsSource = mostPlayed;
                AddedList.ItemsSource = added;

                RecentSection.Visibility = App.Settings.Prop.ShowHomeRecent ? Visibility.Visible : Visibility.Collapsed;
                FavoritesSection.Visibility = App.Settings.Prop.ShowHomeFavorites && favorites.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                MostPlayedSection.Visibility = App.Settings.Prop.ShowHomeMostPlayed && mostPlayed.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                AddedSection.Visibility = App.Settings.Prop.ShowHomeAdded && added.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

                RecentHint.Visibility = recent.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                RecentScroller.Visibility = recent.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to refresh home library sections: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
            finally
            {
                _refreshInProgress = false;
            }
        }

        private async Task LoadDiscoveryAsync(bool force)
        {
            if (_discoveryLoaded && !force)
                return;

            int version = ++_discoveryVersion;

            DiscoverLoading.Visibility = Visibility.Visible;
            DiscoverError.Visibility = Visibility.Collapsed;
            DiscoverScroller.Visibility = Visibility.Collapsed;

            try
            {
                var items = await App.Discovery.GetHomeDiscoveryAsync();

                if (version != _discoveryVersion)
                    return;

                var viewModels = items.Take(DeviceProfile.EffectiveLowEnd ? 8 : 12).Select(x => new ExperienceViewModel(x)).ToList();

                DiscoverList.ItemsSource = viewModels;

                if (viewModels.Count == 0)
                {
                    DiscoverErrorText.Text = "Roblox discovery is not available right now. Check your connection and try again.";
                    DiscoverError.Visibility = Visibility.Visible;
                    DiscoverLoading.Visibility = Visibility.Collapsed;
                    return;
                }

                _discoveryLoaded = true;
                DiscoverLoading.Visibility = Visibility.Collapsed;
                DiscoverScroller.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                if (version != _discoveryVersion)
                    return;

                App.Logger.WriteLine(LOG_IDENT, $"Failed to load discovery strip: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);

                DiscoverLoading.Visibility = Visibility.Collapsed;
                DiscoverErrorText.Text = "Roblox discovery is not available right now. Check your connection and try again.";
                DiscoverError.Visibility = Visibility.Visible;
            }
        }

        private void HorizontalScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (sender is not ScrollViewer scroller)
                return;

            scroller.ScrollToHorizontalOffset(scroller.HorizontalOffset - e.Delta);
            e.Handled = true;
        }

        private void BrowseDiscovery_Click(object sender, RoutedEventArgs e) => MainWindow.Current?.Navigate("discovery");

        private void RetryDiscover_Click(object sender, RoutedEventArgs e)
        {
            App.Discovery.ClearCache();
            _ = LoadDiscoveryAsync(true);
        }

        private void AddExperience_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);

            var dialog = new AddExperienceDialog();

            if (window is not null)
                dialog.Owner = window;

            dialog.ShowDialog();
        }
    }
}
