using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Models.Persistable;
using Bloxstrap.Services;
using Bloxstrap.UI.Elements.Dialogs;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class LibraryPage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "LibraryPage";

        // Cards are added a batch at a time. The virtualizing panel unloads
        // images of cards that are off screen, while the cards stay in the list.
        private readonly List<LibraryEntry> _entries = new();
        private readonly List<LibraryEntry> _filtered = new();
        private readonly ObservableCollection<ExperienceViewModel> _visibleItems = new();
        private readonly ExperienceListWindow _window;
        private readonly ScrollViewer? _scroller;

        private string _sort = "added";
        private string _settingsSort = "added";
        private int _loadedVersion = -1;
        private bool _ready;
        private bool _refreshInProgress;

        public LibraryPage()
        {
            InitializeComponent();

            ItemsList.ItemsSource = _visibleItems;

            ItemsList.ApplyTemplate();
            _scroller = ItemsList.Template.FindName("PART_Scroller", ItemsList) as ScrollViewer;

            if (_scroller is not null)
                _scroller.ScrollChanged += ItemsScroller_ScrollChanged;

            _window = new ExperienceListWindow(_visibleItems, _scroller, index => new ExperienceViewModel(_filtered[index]));

            // Optional feature: bring back the last filter before the page first loads.
            if (OptionalFeatures.RememberLibraryFilters)
            {
                FilterBox.Text = OptionalFeatures.LibraryFilterText;
                FavoritesOnlyToggle.IsChecked = OptionalFeatures.LibraryFavoritesOnly;

                if (!String.IsNullOrEmpty(OptionalFeatures.LibrarySort))
                    _sort = NormalizeSort(OptionalFeatures.LibrarySort);
            }

            _ready = true;

            _settingsSort = NormalizeSort(App.Settings.Prop.LibrarySort);
            SelectSort(_sort);

            App.Library.Changed += OnLibraryChanged;
        }

        private static string NormalizeSort(string? sort)
        {
            return sort is "added" or "played" or "plays" or "name" or "rating" ? sort : "added";
        }

        private void SelectSort(string sort)
        {
            SortAdded.IsChecked = sort == "added";
            SortPlayed.IsChecked = sort == "played";
            SortPlays.IsChecked = sort == "plays";
            SortName.IsChecked = sort == "name";
            SortRating.IsChecked = sort == "rating";
        }

        public Task RefreshAsync()
        {
            string settingsSort = NormalizeSort(App.Settings.Prop.LibrarySort);

            if (settingsSort != _settingsSort)
            {
                _settingsSort = settingsSort;
                _sort = settingsSort;

                if (OptionalFeatures.RememberLibraryFilters)
                    OptionalFeatures.LibrarySort = _sort;

                SelectSort(settingsSort);
                ApplyFilter();
            }

            if (_loadedVersion != App.Library.Version)
                Reload();

            return Task.CompletedTask;
        }

        private void OnLibraryChanged()
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action(Reload));
                return;
            }

            Reload();
        }

        private void Reload()
        {
            if (_refreshInProgress)
                return;

            _refreshInProgress = true;

            try
            {
                _loadedVersion = App.Library.Version;

                _entries.Clear();
                _entries.AddRange(App.Library.Entries);

                ApplyFilter();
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

        private static long ParsePositiveLong(string? text)
        {
            return Int64.TryParse((text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) && value > 0
                ? value
                : 0;
        }

        private static double ParseRating(string? text)
        {
            return Double.TryParse((text ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                ? Math.Clamp(value, 0, 100)
                : 0;
        }

        private static double GetRatingPercent(LibraryEntry entry, CachedGameInfo? cached)
        {
            long up = cached is not null && cached.UpVotes > 0 ? cached.UpVotes : entry.UpVotes;
            long down = cached is not null && cached.DownVotes > 0 ? cached.DownVotes : entry.DownVotes;
            long total = up + down;

            return total > 0 ? 100.0 * up / total : 0;
        }

        private static double GetRatingPercent(LibraryEntry entry)
        {
            GameMetadataService.TryGet(entry.UniverseId, out CachedGameInfo? cached);
            return GetRatingPercent(entry, cached);
        }

        private void ApplyFilter()
        {
            string query = FilterBox.Text.Trim();
            string tagQuery = TagBox.Text.Trim();
            long minVisits = ParsePositiveLong(MinVisitsBox.Text);
            double minRating = ParseRating(MinRatingBox.Text);
            long minPlayers = ParsePositiveLong(MinPlayersBox.Text);

            IEnumerable<LibraryEntry> filtered = _entries;

            if (FavoritesOnlyToggle.IsChecked == true)
                filtered = filtered.Where(x => x.IsFavorite);

            if (!String.IsNullOrEmpty(query))
            {
                filtered = filtered.Where(x =>
                    x.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || x.CreatorName.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || x.PlaceId.ToString().Contains(query, StringComparison.Ordinal)
                    || x.UniverseId.ToString().Contains(query, StringComparison.Ordinal)
                    || (x.Tags is not null && x.Tags.Any(tag => tag.Contains(query, StringComparison.OrdinalIgnoreCase)))
                    || (!String.IsNullOrEmpty(x.Notes) && x.Notes.Contains(query, StringComparison.OrdinalIgnoreCase)));
            }

            if (!String.IsNullOrEmpty(tagQuery))
            {
                filtered = filtered.Where(x =>
                    x.Tags is not null && x.Tags.Any(tag => tag.Contains(tagQuery, StringComparison.OrdinalIgnoreCase)));
            }

            if (minVisits > 0 || minRating > 0 || minPlayers > 0)
            {
                filtered = filtered.Where(x =>
                {
                    GameMetadataService.TryGet(x.UniverseId, out CachedGameInfo? cached);

                    if (minVisits > 0 && (cached?.Visits ?? 0) < minVisits)
                        return false;

                    if (minPlayers > 0 && (cached?.MaxPlayers ?? 0) < minPlayers)
                        return false;

                    if (minRating > 0 && GetRatingPercent(x, cached) < minRating)
                        return false;

                    return true;
                });
            }

            filtered = _sort switch
            {
                "played" => filtered.OrderByDescending(x => x.LastPlayedAt ?? DateTime.MinValue),
                "plays" => filtered.OrderByDescending(x => x.PlayCount).ThenByDescending(x => x.LastPlayedAt ?? DateTime.MinValue),
                "name" => filtered.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase),
                "rating" => filtered.OrderByDescending(GetRatingPercent).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase),
                _ => filtered.OrderByDescending(x => x.AddedAt)
            };

            _filtered.Clear();
            _filtered.AddRange(filtered);

            bool hasEntries = _entries.Count > 0;

            EmptyLibraryPanel.Visibility = !hasEntries ? Visibility.Visible : Visibility.Collapsed;
            NoMatchesPanel.Visibility = hasEntries && _filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ItemsList.Visibility = _filtered.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            _window.Reset(_filtered.Count);

            int total = _entries.Count;
            CountText.Text = _filtered.Count == total
                ? $"{total} {(total == 1 ? "experience" : "experiences")}"
                : $"{_filtered.Count} of {total}";
        }

        private void ItemsScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!_ready || _filtered.Count == 0)
                return;

            if (!_window.HasMoreContent)
                return;

            if (e.ExtentHeight <= 0 || e.ViewportHeight <= 0)
                return;

            double remaining = e.ExtentHeight - (e.VerticalOffset + e.ViewportHeight);

            if (remaining <= ExperienceListWindow.LoadMoreThreshold)
                _window.AppendBatch();
        }

        private void FilterBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_ready)
                return;

            ApplyFilter();

            if (OptionalFeatures.RememberLibraryFilters)
                OptionalFeatures.LibraryFilterText = FilterBox.Text;
        }

        private void FavoritesOnly_Changed(object sender, RoutedEventArgs e)
        {
            if (!_ready)
                return;

            ApplyFilter();

            if (OptionalFeatures.RememberLibraryFilters)
                OptionalFeatures.LibraryFavoritesOnly = FavoritesOnlyToggle.IsChecked == true;
        }

        private void Filters_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_ready)
                return;

            ApplyFilter();
        }

        private void ClearFilters_Click(object sender, RoutedEventArgs e)
        {
            if (!_ready)
                return;

            _ready = false;
            FilterBox.Text = "";
            FavoritesOnlyToggle.IsChecked = false;
            MinVisitsBox.Text = "";
            MinRatingBox.Text = "";
            MinPlayersBox.Text = "";
            TagBox.Text = "";
            _ready = true;

            if (OptionalFeatures.RememberLibraryFilters)
            {
                OptionalFeatures.LibraryFilterText = "";
                OptionalFeatures.LibraryFavoritesOnly = false;
            }

            ApplyFilter();
        }

        private void Sort_Checked(object sender, RoutedEventArgs e)
        {
            if (!_ready || sender is not RadioButton button || button.Tag is not string sort)
                return;

            _sort = sort;
            ApplyFilter();

            if (OptionalFeatures.RememberLibraryFilters)
                OptionalFeatures.LibrarySort = _sort;
        }

        private void Refresh_Click(object sender, RoutedEventArgs e)
        {
            Reload();
            MainWindow.Current?.ShowToast("Library refreshed", "Saved experiences are up to date.");
        }

        private void Surprise_Click(object sender, RoutedEventArgs e)
        {
            if (_filtered.Count == 0)
            {
                MainWindow.Current?.ShowToast("Nothing to pick", "Add experiences or clear a filter first.");
                return;
            }

            LibraryEntry entry = _filtered[Random.Shared.Next(_filtered.Count)];
            MainWindow.Current?.OpenDetails(new ExperienceViewModel(entry));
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

        private void ExportLibrary_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Export Rovian library",
                Filter = "Rovian library backup (*.json)|*.json",
                DefaultExt = ".json",
                AddExtension = true,
                OverwritePrompt = true,
                FileName = $"Rovian-Library-{DateTime.Now:yyyy-MM-dd}.json"
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            try
            {
                int count = App.Library.Export(dialog.FileName);
                string what = count == 1 ? "1 experience" : $"{count} experiences";
                MainWindow.Current?.ShowToast("Library exported", $"{what} saved to {Path.GetFileName(dialog.FileName)}.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to export library: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not export library", "Choose another folder and try again.");
            }
        }

        private void ImportLibrary_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Import Rovian library",
                Filter = "Rovian library backup (*.json)|*.json|All files (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            if (dialog.ShowDialog(Window.GetWindow(this)) != true)
                return;

            try
            {
                var result = App.Library.Import(dialog.FileName);

                if (result.Added == 0 && result.Updated == 0)
                {
                    MainWindow.Current?.ShowToast("Nothing to import", "No new experiences were found in that backup.");
                    return;
                }

                var parts = new List<string>();

                if (result.Added > 0)
                    parts.Add(result.Added == 1 ? "1 added" : $"{result.Added} added");

                if (result.Updated > 0)
                    parts.Add(result.Updated == 1 ? "1 updated" : $"{result.Updated} updated");

                if (result.Skipped > 0)
                    parts.Add($"{result.Skipped} skipped");

                MainWindow.Current?.ShowToast("Library imported", String.Join(", ", parts) + ".");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to import library: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not import library", "That file is not a valid Rovian library backup.");
            }
        }
    }
}
