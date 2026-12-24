using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Services;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class DiscoveryPage : UserControl, IRefreshablePage
    {
        private const string LOG_IDENT = "DiscoveryPage";

        private readonly List<DiscoverySort> _sorts = new();

        private bool _buildingCategories;
        private bool _searchMode;
        private bool _sortsLoaded;
        private string _selectedSortId = "";
        private string _searchQuery = "";
        private string? _nextPageToken;
        private int _version;

        public DiscoveryPage()
        {
            InitializeComponent();
        }

        public async Task RefreshAsync()
        {
            if (!_sortsLoaded)
            {
                await LoadSortsAsync();
                return;
            }

            if (!_searchMode && !String.IsNullOrEmpty(_selectedSortId))
                await LoadSortContentAsync(_selectedSortId);
            else if (_searchMode && !String.IsNullOrEmpty(_searchQuery))
                await RunSearchAsync(true);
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

            var style = (Style)FindResource("RovianPillButton");

            foreach (var sort in _sorts)
            {
                var pill = new RadioButton
                {
                    Content = sort.DisplayName,
                    Tag = sort.Id,
                    GroupName = "DiscoverySorts",
                    Style = style,
                    Margin = new Thickness(0, 0, 8, 8)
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

            ShowLoading("Loading experiences…");

            IReadOnlyList<DiscoveryExperience> items = await App.Discovery.GetSortContentAsync(sortId);

            if (version != _version)
                return;

            if (items.Count == 0)
            {
                ShowEmpty("Nothing is available in this category right now.");
                return;
            }

            var viewModels = items.Take(40).Select(x => new ExperienceViewModel(x)).ToList();

            LoadMoreButton.Visibility = Visibility.Collapsed;
            ShowItems(viewModels);

            await ExperienceViewModel.EnrichImagesAsync(viewModels);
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

            CategoriesPanel.Visibility = Visibility.Collapsed;
            SortSubtitle.Visibility = Visibility.Collapsed;
            SearchHeader.Visibility = Visibility.Visible;
            SearchTitle.Text = $"Results for “{query}”";
            SearchSubtitle.Text = "Search results from Roblox";

            _ = RunSearchAsync(true);
        }

        public void ClearSearch()
        {
            _searchMode = false;
            _searchQuery = "";
            _nextPageToken = null;

            SearchHeader.Visibility = Visibility.Collapsed;
            CategoriesPanel.Visibility = Visibility.Visible;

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

            int version = reset ? ++_version : _version;

            if (reset)
                ShowLoading("Searching…");

            DiscoverySearchPage page;

            try
            {
                page = await App.Discovery.SearchAsync(_searchQuery, reset ? null : _nextPageToken);
            }
            catch (Exception ex)
            {
                if (version != _version)
                    return;

                App.Logger.WriteLine(LOG_IDENT, $"Search failed: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                ShowError("Roblox search is not available right now. Check your connection and try again.");
                return;
            }

            if (version != _version)
                return;

            _nextPageToken = page.NextPageToken;

            var newViewModels = page.Items.Select(x => new ExperienceViewModel(x)).ToList();

            List<ExperienceViewModel> all;

            if (reset)
            {
                all = newViewModels;
            }
            else
            {
                all = (ItemsList.ItemsSource as IEnumerable<ExperienceViewModel>)?.ToList() ?? new List<ExperienceViewModel>();
                var existing = all.Select(x => x.UniverseId).ToHashSet();
                all.AddRange(newViewModels.Where(x => !existing.Contains(x.UniverseId)));
            }

            if (all.Count == 0)
            {
                ShowEmpty("No experiences matched your search. Try different words.");
                return;
            }

            SearchSubtitle.Text = $"{all.Count} {(all.Count == 1 ? "experience" : "experiences")} found";

            LoadMoreButton.Visibility = _nextPageToken is not null ? Visibility.Visible : Visibility.Collapsed;
            ShowItems(all);

            await ExperienceViewModel.EnrichImagesAsync(newViewModels);
        }

        private void ClearSearch_Click(object sender, RoutedEventArgs e)
        {
            ClearSearch();

            if (Window.GetWindow(this) is MainWindow window)
                window.ClearSearchBox();
        }

        private void LoadMore_Click(object sender, RoutedEventArgs e)
        {
            if (_searchMode && _nextPageToken is not null)
            {
                LoadMoreButton.IsEnabled = false;
                _ = RunSearchAsync(false).ContinueWith(_ => Dispatcher.BeginInvoke(new Action(() => LoadMoreButton.IsEnabled = true)));
            }
        }

        #endregion

        #region View states

        private void ShowLoading(string text)
        {
            ErrorPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;
            ItemsScroller.Visibility = Visibility.Collapsed;
            LoadingPanel.Visibility = Visibility.Visible;
        }

        private void ShowError(string message)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;
            ItemsScroller.Visibility = Visibility.Collapsed;

            ErrorText.Text = message;
            ErrorPanel.Visibility = Visibility.Visible;

            CategoriesPanel.Visibility = _searchMode ? Visibility.Collapsed : Visibility.Visible;
            SortSubtitle.Visibility = !_searchMode && !String.IsNullOrEmpty(SortSubtitle.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowEmpty(string message)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;
            ItemsScroller.Visibility = Visibility.Collapsed;

            EmptyText.Text = message;
            EmptyPanel.Visibility = Visibility.Visible;
        }

        private void ShowItems(List<ExperienceViewModel> items)
        {
            LoadingPanel.Visibility = Visibility.Collapsed;
            ErrorPanel.Visibility = Visibility.Collapsed;
            EmptyPanel.Visibility = Visibility.Collapsed;

            ItemsList.ItemsSource = items;
            ItemsScroller.Visibility = Visibility.Visible;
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
