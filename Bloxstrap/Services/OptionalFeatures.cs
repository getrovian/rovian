namespace Bloxstrap.Services
{
    /// <summary>
    /// Stored state for the optional features shown in Settings.
    /// Kept in OptionalFeatures.json inside the Rovian install folder.
    /// </summary>
    public class OptionalFeatureSettings
    {
        public bool RememberLibraryFilters { get; set; } = false;

        public bool DoubleClickToPlay { get; set; } = false;

        public bool RememberRecentSearches { get; set; } = true;

        public string LibraryFilterText { get; set; } = "";

        public bool LibraryFavoritesOnly { get; set; } = false;

        public string LibrarySort { get; set; } = "";

        public List<string> RecentSearches { get; set; } = new();
    }

    /// <summary>
    /// Local store for the optional features. Every change is written immediately
    /// so the settings page does not need its own Save button.
    /// </summary>
    public static class OptionalFeatures
    {
        private const string LOG_IDENT = "OptionalFeatures";
        private const int MaxRecentSearches = 8;

        private static readonly JsonManager<OptionalFeatureSettings> Manager = new("OptionalFeatures");
        private static bool _loaded;

        private static OptionalFeatureSettings Settings
        {
            get
            {
                EnsureLoaded();
                return Manager.Prop;
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded || !Paths.Initialized)
                return;

            _loaded = true;

            try
            {
                Manager.Load(false);

                if (Manager.Prop.RecentSearches is null)
                    Manager.Prop.RecentSearches = new();

                if (Manager.Prop.LibraryFilterText is null)
                    Manager.Prop.LibraryFilterText = "";

                if (Manager.Prop.LibrarySort is null)
                    Manager.Prop.LibrarySort = "";
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to load optional features, using defaults");
                App.Logger.WriteException(LOG_IDENT, ex);
                Manager.Prop = new OptionalFeatureSettings();
            }
        }

        public static void Save()
        {
            if (Paths.Initialized)
                Manager.Save();
        }

        public static bool RememberLibraryFilters
        {
            get => Settings.RememberLibraryFilters;
            set
            {
                if (Settings.RememberLibraryFilters == value)
                    return;

                Settings.RememberLibraryFilters = value;
                Save();
            }
        }

        public static bool DoubleClickToPlay
        {
            get => Settings.DoubleClickToPlay;
            set
            {
                if (Settings.DoubleClickToPlay == value)
                    return;

                Settings.DoubleClickToPlay = value;
                Save();
            }
        }

        public static bool RememberRecentSearches
        {
            get => Settings.RememberRecentSearches;
            set
            {
                if (Settings.RememberRecentSearches == value)
                    return;

                Settings.RememberRecentSearches = value;
                Save();
            }
        }

        public static string LibraryFilterText
        {
            get => Settings.LibraryFilterText;
            set
            {
                value ??= "";

                if (Settings.LibraryFilterText == value)
                    return;

                Settings.LibraryFilterText = value;
                Save();
            }
        }

        public static bool LibraryFavoritesOnly
        {
            get => Settings.LibraryFavoritesOnly;
            set
            {
                if (Settings.LibraryFavoritesOnly == value)
                    return;

                Settings.LibraryFavoritesOnly = value;
                Save();
            }
        }

        public static string LibrarySort
        {
            get => Settings.LibrarySort;
            set
            {
                value ??= "";

                if (Settings.LibrarySort == value)
                    return;

                Settings.LibrarySort = value;
                Save();
            }
        }

        public static IReadOnlyList<string> RecentSearches => Settings.RecentSearches;

        /// <summary>Adds a search to the front of the recent list, removing duplicates and old entries.</summary>
        public static void AddRecentSearch(string query)
        {
            if (!Settings.RememberRecentSearches)
                return;

            query = (query ?? "").Trim();

            if (query.Length == 0)
                return;

            var list = Settings.RecentSearches;

            list.RemoveAll(x => String.Equals(x, query, StringComparison.OrdinalIgnoreCase));
            list.Insert(0, query);

            while (list.Count > MaxRecentSearches)
                list.RemoveAt(list.Count - 1);

            Save();
        }

        public static void ClearRecentSearches()
        {
            if (Settings.RecentSearches.Count == 0)
                return;

            Settings.RecentSearches.Clear();
            Save();
            App.Logger.WriteLine(LOG_IDENT, "Cleared recent searches");
        }
    }
}
