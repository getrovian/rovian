using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Models.Persistable;
using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class LibraryPage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "LibraryPage";

        private readonly List<LibraryEntry> _entries = new();
        private string _sort = "added";
        private bool _ready;
        private bool _refreshInProgress;

        public LibraryPage()
        {
            InitializeComponent();

            _ready = true;

            App.Library.Changed += OnLibraryChanged;
        }

        public async Task RefreshAsync()
        {
            await ReloadAsync();
        }

        private void OnLibraryChanged()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(() => _ = ReloadAsync()));
                return;
            }

            _ = ReloadAsync();
        }

        private async Task ReloadAsync()
        {
            if (_refreshInProgress)
                return;

            _refreshInProgress = true;

            try
            {
                _entries.Clear();
                _entries.AddRange(App.Library.Entries);

                var viewModels = ApplyFilter();

                if (viewModels.Count > 0)
                    await ExperienceViewModel.EnrichImagesAsync(viewModels);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to reload library: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
            finally
            {
                _refreshInProgress = false;
            }
        }

        private List<ExperienceViewModel> ApplyFilter()
        {
            string query = FilterBox.Text.Trim();

            IEnumerable<LibraryEntry> filtered = _entries;

            if (FavoritesOnlyToggle.IsChecked == true)
                filtered = filtered.Where(x => x.IsFavorite);

            if (!String.IsNullOrEmpty(query))
            {
                filtered = filtered.Where(x =>
                    x.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || x.CreatorName.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || x.PlaceId.ToString().Contains(query, StringComparison.Ordinal)
                    || x.UniverseId.ToString().Contains(query, StringComparison.Ordinal));
            }

            filtered = _sort switch
            {
                "played" => filtered.OrderByDescending(x => x.LastPlayedAt ?? DateTime.MinValue),
                "name" => filtered.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase),
                _ => filtered.OrderByDescending(x => x.AddedAt)
            };

            var viewModels = filtered.Select(x => new ExperienceViewModel(x)).ToList();

            bool hasEntries = _entries.Count > 0;

            EmptyLibraryPanel.Visibility = !hasEntries ? Visibility.Visible : Visibility.Collapsed;
            NoMatchesPanel.Visibility = hasEntries && viewModels.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ItemsScroller.Visibility = viewModels.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            ItemsList.ItemsSource = viewModels;

            int total = _entries.Count;
            CountText.Text = viewModels.Count == total
                ? $"{total} {(total == 1 ? "experience" : "experiences")}"
                : $"{viewModels.Count} of {total}";

            return viewModels;
        }

        private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_ready)
                return;

            _ = ExperienceViewModel.EnrichImagesAsync(ApplyFilter());
        }

        private void FavoritesOnly_Changed(object sender, RoutedEventArgs e)
        {
            if (!_ready)
                return;

            _ = ExperienceViewModel.EnrichImagesAsync(ApplyFilter());
        }

        private void Sort_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string sort)
                return;

            _sort = sort;
            _ = ExperienceViewModel.EnrichImagesAsync(ApplyFilter());
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            _ = ReloadAsync();
            MainWindow.Current?.ShowToast("Library refreshed", "Saved experiences are up to date.");

            // Re-apply filters so any externally changed entries show immediately.
            _ = ExperienceViewModel.EnrichImagesAsync(ApplyFilter());
        }

        private void AddExperience_Click(object sender, RoutedEventArgs e)
        {
            var window = Window.GetWindow(this);

            var dialog = new AddExperienceDialog();

            if (window is not null)
                dialog.Owner = window;

            dialog.ShowDialog();
        }

        private void BrowseDiscovery_Click(object sender, RoutedEventArgs e) => MainWindow.Current?.Navigate("discovery");
    }
}
