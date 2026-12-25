using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Services;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class DiscoveryPage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "DiscoveryPage";

        private bool _buildingRecent;

        // Items are revealed in small batches as the user scrolls. The cards stay
        // in the list; the virtualizing panel unloads images of cards that scroll
        // off screen.
        private enum SearchErrorDisplay
        {
            None,
            Panel,
            Toast
        }

        private readonly List<DiscoverySort> _sorts = new();
        private readonly List<DiscoveryExperience> _sortPool = new();
        private readonly List<DiscoveryExperience> _searchPool = new();
        private readonly ObservableCollection<ExperienceViewModel> _visibleItems = new();
        private readonly ExperienceListWindow _window;
        private readonly ScrollViewer? _scroller;

        private bool _buildingCategories;
        private bool _searchMode;
        private bool _sortsLoaded;
        private bool _loadingMore;
        private string _selectedSortId = "";
        private string _searchQuery = "";
        private string? _nextPageToken;
        private int _version;

        public DiscoveryPage()
        {
            InitializeComponent();

            ItemsList.ItemsSource = _visibleItems;

            ItemsList.ApplyTemplate();
            _scroller = ItemsList.Template.FindName("PART_Scroller", ItemsList) as ScrollViewer;

            if (_scroller is not null)
                _scroller.ScrollChanged += ItemsScroller_ScrollChanged;

            _window = new ExperienceListWindow(
                _visibleItems,
                _scroller,
                index => new ExperienceViewModel(_searchMode ? _searchPool[index] : _sortPool[index]));

            UpdateRecentSearchesPanel();
        }

        public async Task RefreshAsync()
        {
            UpdateRecentSearchesPanel();

            if (!_sortsLoaded)
            {
                await LoadSortsAsync();
                return;
            }

            // Keep the loaded items and the scroll position when the page is shown again.
            if (!_searchMode && !String.IsNullOrEmpty(_selectedSortId))
            {
                if (_sortPool.Count == 0)
                    await LoadSortContentAsync(_selectedSortId);
            }
            else if (_searchMode && !String.IsNullOrEmpty(_searchQuery))
            {
                if (_searchPool.Count == 0)
                    await RunSearchAsync(true);
            }
        }

        #region Browse

        private async Task LoadSortsAsync()
        {
            int version = ++_version;

            ShowLoading("Loading categories…");

            IReadOnlyList<DiscoverySort> sorts = await App.Discovery.GetSortsAsync();

            if (version != _version)
                return;

            _sorts.Clear();
            _sorts.AddRange(sorts);

            if (_sorts.Count == 0)
            {
                ShowError("Roblox discovery is not available right now. Check your connection and try again.");
                return;
            }

            _sortsLoaded = true;

            BuildCategories();

            if (_searchMode)
                return;

            _selectedSortId = _sorts[0].Id;
            SelectCategory(_selectedSortId);
            UpdateSortSubtitle(_selectedSortId);

            await LoadSortContentAsync(_selectedSortId);
        }

        private void BuildCategories()
        {
            _buildingCategories = true;

            CategoriesPanel.Children.Clear();

            var style = (Style)FindResource("RovianChipButton");

            foreach (var sort in _sorts)
            {
                var pill = new RadioButton
                {
                    Content = sort.DisplayName,
                    Tag = sort.Id,
                    GroupName = "DiscoverySorts",
                    Style = style
                };

                pill.Checked += Category_Checked;
                CategoriesPanel.Children.Add(pill);
            }

            _buildingCategories = false;
        }

        private void SelectCategory(string sortId)
        {
            _buildingCategories = true;

            foreach (RadioButton pill in CategoriesPanel.Children.OfType<RadioButton>())
            {
                if (pill.Tag as string == sortId)
                    pill.IsChecked = true;
            }

            _buildingCategories = false;
        }

        private void Category_Checked(object sender, RoutedEventArgs e)
        {
            if (_buildingCategories || sender is not RadioButton pill || pill.Tag is not string sortId)
                return;

            _searchMode = false;
            _searchQuery = "";
            _nextPageToken = null;
            _selectedSortId = sortId;

            SearchHeader.Visibility = Visibility.Collapsed;
            UpdateRecentSearchesPanel();
            UpdateSortSubtitle(sortId);

            _ = LoadSortContentAsync(sortId);
        }

        private void UpdateSortSubtitle(string sortId)
        {
            var sort = _sorts.FirstOrDefault(x => x.Id == sortId);

            if (sort is null || String.IsNullOrWhiteSpace(sort.Subtitle))
            {
                SortSubtitle.Visibility = Visibility.Collapsed;
                return;
            }

            SortSubtitle.Text = sort.Subtitle;
            SortSubtitle.Visibility = Visibility.Visible;
        }

        private async Task LoadSortContentAsync(string sortId)
        {
            int version = ++_version;

            _sortPool.Clear();
            _window.Reset(0);

            ShowLoading("Loading experiences…");

            IReadOnlyList<DiscoveryExperience> items = await App.Discovery.GetSortContentAsync(sortId);

            if (version != _version)
                return;

            if (items.Count == 0)
            {
                ShowEmpty("Nothing is available in this category right now.");
                return;
            }

            _sortPool.AddRange(items.Take(40));

            _window.Reset(_sortPool.Count);
            ShowItems();
            UpdateLoadMoreState();
        }

        #endregion

        #region Search

        /// <summary>
        /// Called by the shell search box. Shows search results for the given query.
        /// </summary>
        public void Search(string query)
        {
            query = (query ?? "").Trim();

            if (String.IsNullOrEmpty(query))
            {
                ClearSearch();
                return;
            }

            _searchMode = true;
            _searchQuery = query;
            _nextPageToken = null;

            OptionalFeatures.AddRecentSearch(query);

            CategoriesPanel.Visibility = Visibility.Collapsed;
            SortSubtitle.Visibility = Visibility.Collapsed;
            SearchHeader.Visibility = Visibility.Visible;
            SearchTitle.Text = $"Results for “{query}”";
            SearchSubtitle.Text = "Search results from Roblox";
            UpdateRecentSearchesPanel();

            _ = RunSearchAsync(true);
        }

        public void ClearSearch()
        {
            _searchMode = false;
            _searchQuery = "";
            _nextPageToken = null;

            SearchHeader.Visibility = Visibility.Collapsed;
            CategoriesPanel.Visibility = Visibility.Visible;
            UpdateRecentSearchesPanel();

            if (_sorts.Count > 0)
            {
                if (String.IsNullOrEmpty(_selectedSortId))
                    _selectedSortId = _sorts[0].Id;

                SelectCategory(_selectedSortId);
                UpdateSortSubtitle(_selectedSortId);
                _ = LoadSortContentAsync(_selectedSortId);
            }
            else
            {
                _ = LoadSortsAsync();
            }
        }

        private async Task RunSearchAsync(bool reset)
        {
            if (String.IsNullOrEmpty(_searchQuery))
                return;

            if (!reset)
            {
                await LoadMoreAsync();
                return;
            }

            int version = ++_version;

            _nextPageToken = null;
            _searchPool.Clear();
            _window.Reset(0);

            SearchSubtitle.Text = "Search results from Roblox";
            ShowLoading("Searching…");

            bool ok = await FetchSearchPageAsync(version, null, SearchErrorDisplay.Panel);

            if (version != _version || !ok)
                return;

            // If the first page is tiny, pull one or two more pages so the first
            // scrollable batch is still filled without loading everything up front.
            for (int extra = 0; extra < 2 && _searchPool.Count < _window.BatchSize && _nextPageToken is not null; extra++)
            {
                int before = _searchPool.Count;
                bool fetched = await FetchSearchPageAsync(version, _nextPageToken, SearchErrorDisplay.None);

                if (version != _version)
                    return;

                if (!fetched || _searchPool.Count == before)
                    break;
            }

            if (_searchPool.Count == 0)
            {
                ShowEmpty("No experiences matched your search. Try different words.");
                return;
            }

            _window.Reset(_searchPool.Count);
            UpdateSearchSubtitle();
            ShowItems();
            UpdateLoadMoreState();
        }

        private async Task<bool> FetchSearchPageAsync(int version, string? pageToken, SearchErrorDisplay errorDisplay)
        {
            DiscoverySearchPage page;

            try
            {
                page = await App.Discovery.SearchAsync(_searchQuery, pageToken);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Search failed: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);

                if (version == _version)
                {
                    if (errorDisplay == SearchErrorDisplay.Panel)
                        ShowError("Roblox search is not available right now. Check your connection and try again.");
                    else if (errorDisplay == SearchErrorDisplay.Toast)
                        MainWindow.Current?.ShowToast("Could not load more", "Check your connection and try again.");
                }

                return false;
            }

            if (version != _version)
                return false;

            _nextPageToken = page.NextPageToken;

            var existing = _searchPool.Select(x => x.UniverseId).ToHashSet();

            foreach (var item in page.Items)
            {
                if (item.UniverseId > 0 && existing.Add(item.UniverseId))
                    _searchPool.Add(item);
            }

            _window.SetPoolCount(_searchPool.Count);

            return true;
        }

        private void UpdateSearchSubtitle()
        {
            int shown = _visibleItems.Count;
            bool more = HasMoreItems();
            string noun = shown == 1 ? "experience" : "experiences";

            SearchSubtitle.Text = more
                ? $"{shown} {noun} loaded · scroll for more"
                : $"{shown} {noun} found";
        }

        private void UpdateRecentSearchesPanel()
        {
            while (RecentSearchesPanel.Children.Count > 1)
                RecentSearchesPanel.Children.RemoveAt(1);

            if (_searchMode || !OptionalFeatures.RememberRecentSearches || OptionalFeatures.RecentSearches.Count == 0)
            {
                RecentSearchesPanel.Visibility = Visibility.Collapsed;
                return;
            }

            _buildingRecent = true;

            try
            {
                var style = (Style)FindResource("RovianChipButton");

                foreach (string query in OptionalFeatures.RecentSearches)
                {
                    var chip = new RadioButton
                    {
                        Content = query,
                        Tag = query,
                        GroupName = "RecentSearches",
                        Style = style
                    };

                    chip.Checked += RecentSearch_Checked;
                    RecentSearchesPanel.Children.Add(chip);
                }
            }
            finally
            {
                _buildingRecent = false;
            }

            RecentSearchesPanel.Visibility = Visibility.Visible;
        }

        private void RecentSearch_Checked(object sender, RoutedEventArgs e)
        {
            if (_buildingRecent || sender is not RadioButton chip || chip.Tag is not string query)
                return;

            if (Window.GetWindow(this) is MainWindow window && window.FindName("SearchBox") is TextBox searchBox)
            {
                searchBox.Text = query;
            }

            Search(query);
        }

        private void ClearSearch_Click(object sender, RoutedEventArgs e)
        {
            ClearSearch();

            if (Window.GetWindow(this) is MainWindow window)
                window.ClearSearchBox();
        }

        #endregion

        #region Incremental loading

        private bool HasMoreItems()
        {
            return _window.HasMoreContent || (_searchMode && _nextPageToken is not null);
        }

        private async Task LoadMoreAsync()
        {
            if (_loadingMore)
                return;

            if (_searchMode && String.IsNullOrEmpty(_searchQuery))
                return;

            if (!HasMoreItems())
            {
                UpdateLoadMoreState();
                return;
            }

            _loadingMore = true;
            LoadMoreButton.IsEnabled = false;

            try
            {
                if (_searchMode)
                {
                    int version = _version;
                    int added = _window.AppendBatch();

                    if (added < _window.BatchSize && _window.EndIndex >= _searchPool.Count && _nextPageToken is not null)
                    {
                        bool fetched = await FetchSearchPageAsync(version, _nextPageToken, SearchErrorDisplay.Toast);

                        if (version != _version)
                            return;

                        if (fetched)
                            _window.AppendBatch();
                    }

                    if (version == _version)
                        UpdateSearchSubtitle();
                }
                else
                {
                    _window.AppendBatch();
                }
            }
            finally
            {
                _loadingMore = false;
                LoadMoreButton.IsEnabled = true;
                UpdateLoadMoreState();
            }
        }

        private void LoadMore_Click(object sender, RoutedEventArgs e)
        {
            _ = LoadMoreAsync();
        }

        private void ItemsScroller_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_loadingMore)
                return;

            if (e.ExtentHeight <= 0 || e.ViewportHeight <= 0)
                return;

            double remaining = e.ExtentHeight - (e.VerticalOffset + e.ViewportHeight);

            if (remaining <= ExperienceListWindow.LoadMoreThreshold)
                _ = LoadMoreAsync();
        }

        private void UpdateLoadMoreState()
        {
            LoadMoreButton.Visibility = HasMoreItems() ? Visibility.Visible : Visibility.Collapsed;
        }

        #endregion

        #region View states

        private void ShowLoading(string text)
        {
            ErrorPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Collapsed;
            LoadMoreButton.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
        }

        private void ShowError(string message)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Collapsed;
            LoadMoreButton.Visibility = Visibility.Collapsed;

            ErrorText.Text = message;
            ErrorPanel.Visibility = Visibility.Visible;

            CategoriesPanel.Visibility = _searchMode ? Visibility.Collapsed : Visibility.Visible;
            SortSubtitle.Visibility = !_searchMode && !String.IsNullOrEmpty(SortSubtitle.Text) ? Visibility.Visible : Visibility.Collapsed;
            UpdateRecentSearchesPanel();
        }

        private void ShowEmpty(string message)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;
            ItemsList.Visibility = Visibility.Collapsed;
            LoadMoreButton.Visibility = Visibility.Collapsed;

            EmptyText.Text = message;
            EmptyPanel.Visibility = Visibility.Visible;
            UpdateRecentSearchesPanel();
        }

        private void ShowItems()
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;

            ItemsList.Visibility = Visibility.Visible;
        }

        private void Retry_Click(object sender, RoutedEventArgs e)
        {
            App.Discovery.ClearCache();
            _sortsLoaded = false;

            if (_searchMode && !String.IsNullOrEmpty(_searchQuery))
                _ = RunSearchAsync(true);
            else
                _ = LoadSortsAsync();
        }

        #endregion
    }
}
