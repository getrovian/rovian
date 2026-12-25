namespace Bloxstrap.Services
{
    /// <summary>
    /// Provider-agnostic view of a discoverable experience.
    /// </summary>
    public sealed class DiscoveryExperience
    {
        public long UniverseId { get; init; }
        public long PlaceId { get; init; }
        public string Name { get; init; } = "";
        public string CreatorName { get; init; } = "";
        public string Description { get; init; } = "";
        public long PlayerCount { get; init; }
        public long Visits { get; init; }
        public string? Genre { get; init; }
        public long UpVotes { get; init; }
        public long DownVotes { get; init; }
        public bool IsSponsored { get; init; }
    }

    public sealed class DiscoverySort
    {
        public string Id { get; init; } = "";
        public string DisplayName { get; init; } = "";
        public string? Subtitle { get; init; }
    }

    public sealed class DiscoverySearchPage
    {
        public IReadOnlyList<DiscoveryExperience> Items { get; init; } = Array.Empty<DiscoveryExperience>();
        public string? NextPageToken { get; init; }
    }

    /// <summary>
    /// Contract for a discovery data source. Rovian ships with <see cref="RobloxDiscoveryProvider"/>,
    /// but another provider can be added later without changing any UI code.
    /// </summary>
    public interface IDiscoveryProvider
    {
        string Name { get; }

        Task<IReadOnlyList<DiscoverySort>> GetSortsAsync(CancellationToken token);

        Task<IReadOnlyList<DiscoveryExperience>> GetSortContentAsync(string sortId, CancellationToken token);

        Task<DiscoverySearchPage> SearchAsync(string query, string? pageToken, CancellationToken token);
    }

    /// <summary>
    /// Uses the public Roblox Explore and Search APIs. No private endpoints or embedded secrets are used.
    /// </summary>
    public sealed class RobloxDiscoveryProvider : IDiscoveryProvider
    {
        private const string LOG_IDENT = "RobloxDiscoveryProvider";
        private const string ApisBase = "https://apis.roblox.com";

        private readonly string _sessionId = Guid.NewGuid().ToString("N");

        public string Name => "Roblox";

        public async Task<IReadOnlyList<DiscoverySort>> GetSortsAsync(CancellationToken token)
        {
            string url = $"{ApisBase}/explore-api/v1/get-sorts?sessionId={_sessionId}";
            var response = await RobloxApi.GetJsonAsync<ExploreSortsResponse>(url, token).ConfigureAwait(false);

            if (response?.Sorts is null)
                return Array.Empty<DiscoverySort>();

            return response.Sorts
                .Where(x => x.ContentType == "Games" && !String.IsNullOrWhiteSpace(x.SortId) && !String.IsNullOrWhiteSpace(x.SortDisplayName))
                .Select(x => new DiscoverySort
                {
                    Id = x.SortId,
                    DisplayName = x.SortDisplayName,
                    Subtitle = x.TopicLayoutData?.InfoText
                })
                .ToList();
        }

        public async Task<IReadOnlyList<DiscoveryExperience>> GetSortContentAsync(string sortId, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(sortId))
                return Array.Empty<DiscoveryExperience>();

            string url = $"{ApisBase}/explore-api/v1/get-sort-content?sessionId={_sessionId}&sortId={Uri.EscapeDataString(sortId)}&device=computer";
            var response = await RobloxApi.GetJsonAsync<ExploreSort>(url, token).ConfigureAwait(false);

            if (response?.Games is null)
                return Array.Empty<DiscoveryExperience>();

            return response.Games.Select(ToDiscoveryExperience).Where(x => x.UniverseId > 0 && x.PlaceId > 0 && !String.IsNullOrWhiteSpace(x.Name)).ToList();
        }

        public async Task<DiscoverySearchPage> SearchAsync(string query, string? pageToken, CancellationToken token)
        {
            if (String.IsNullOrWhiteSpace(query))
                return new DiscoverySearchPage();

            string url = $"{ApisBase}/search-api/omni-search?searchQuery={Uri.EscapeDataString(query.Trim())}&pageToken={Uri.EscapeDataString(pageToken ?? "")}&sessionId={_sessionId}&pageType=all";
            var response = await RobloxApi.GetJsonAsync<OmniSearchResponse>(url, token).ConfigureAwait(false);

            if (response?.SearchResults is null)
                return new DiscoverySearchPage();

            var items = new List<DiscoveryExperience>();

            foreach (var group in response.SearchResults)
            {
                foreach (var content in group.Contents ?? new List<OmniSearchContent>())
                {
                    if (content.ContentType != "Game" || content.UniverseId <= 0 || content.RootPlaceId <= 0 || String.IsNullOrWhiteSpace(content.Name))
                        continue;

                    items.Add(new DiscoveryExperience
                    {
                        UniverseId = content.UniverseId,
                        PlaceId = content.RootPlaceId,
                        Name = content.Name,
                        CreatorName = content.CreatorName ?? "",
                        Description = content.Description ?? "",
                        PlayerCount = content.PlayerCount,
                        UpVotes = content.TotalUpVotes,
                        DownVotes = content.TotalDownVotes,
                        IsSponsored = content.IsSponsored
                    });
                }
            }

            return new DiscoverySearchPage
            {
                Items = items,
                NextPageToken = String.IsNullOrWhiteSpace(response.NextPageToken) ? null : response.NextPageToken
            };
        }

        private static DiscoveryExperience ToDiscoveryExperience(ExploreGame game) => new()
        {
            UniverseId = game.UniverseId,
            PlaceId = game.RootPlaceId,
            Name = game.Name ?? "",
            PlayerCount = game.PlayerCount,
            Genre = game.GenreL1,
            UpVotes = game.TotalUpVotes,
            DownVotes = game.TotalDownVotes,
            IsSponsored = game.IsSponsored
        };
    }

    /// <summary>
    /// Session cache in front of an <see cref="IDiscoveryProvider"/>.
    /// </summary>
    public sealed class DiscoveryService
    {
        private const string LOG_IDENT = "DiscoveryService";
        private static readonly TimeSpan ContentTtl = TimeSpan.FromMinutes(15);
        private static readonly TimeSpan SearchTtl = TimeSpan.FromMinutes(10);
        private const int SearchCacheMaxEntries = 48;

        private sealed class SearchEntry
        {
            public DiscoverySearchPage Page { get; init; } = new();
            public DateTime FetchedAt { get; init; }
        }

        private readonly object _lock = new();
        private Task<IReadOnlyList<DiscoverySort>>? _sortsTask;
        private DateTime _sortsFetchedAt = DateTime.MinValue;
        private readonly Dictionary<string, Task<IReadOnlyList<DiscoveryExperience>>> _sortContentTasks = new();
        private readonly Dictionary<string, DateTime> _sortContentFetchedAt = new();
        private readonly Dictionary<string, SearchEntry> _searchCache = new();

        public IDiscoveryProvider Provider { get; }

        public DiscoveryService(IDiscoveryProvider provider)
        {
            Provider = provider;
        }

        public Task<IReadOnlyList<DiscoverySort>> GetSortsAsync(CancellationToken token = default)
        {
            if (OfflineMode.IsEnabled)
                return Task.FromResult(GameMetadataService.GetCachedDiscoverySorts());

            lock (_lock)
            {
                var task = _sortsTask;
                bool stale = task is null || task.IsFaulted || task.IsCanceled || DateTime.UtcNow - _sortsFetchedAt > ContentTtl;

                if (stale)
                {
                    task = SafeSortsAsync(token);
                    _sortsTask = task;
                    _sortsFetchedAt = DateTime.UtcNow;
                }

                return task!;
            }
        }

        public Task<IReadOnlyList<DiscoveryExperience>> GetSortContentAsync(string sortId, CancellationToken token = default)
        {
            if (OfflineMode.IsEnabled)
                return Task.FromResult(GameMetadataService.GetCachedDiscoveryContent(sortId));

            lock (_lock)
            {
                bool hasTask = _sortContentTasks.TryGetValue(sortId, out var task);
                bool stale = !hasTask || task!.IsFaulted || task.IsCanceled ||
                    !_sortContentFetchedAt.TryGetValue(sortId, out var fetchedAt) || DateTime.UtcNow - fetchedAt > ContentTtl;

                if (stale)
                {
                    task = SafeSortContentAsync(sortId, token);
                    _sortContentTasks[sortId] = task;
                    _sortContentFetchedAt[sortId] = DateTime.UtcNow;
                }

                return task!;
            }
        }

        /// <summary>
        /// Content for the Home page discovery strip. Returns an empty list if no provider data is available.
        /// </summary>
        public async Task<IReadOnlyList<DiscoveryExperience>> GetHomeDiscoveryAsync(CancellationToken token = default)
        {
            try
            {
                var sorts = await GetSortsAsync(token).ConfigureAwait(false);

                if (sorts.Count == 0)
                    return Array.Empty<DiscoveryExperience>();

                return await GetSortContentAsync(sorts[0].Id, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Home discovery failed: {ex.Message}");
                return Array.Empty<DiscoveryExperience>();
            }
        }

        public async Task<DiscoverySearchPage> SearchAsync(string query, string? pageToken, CancellationToken token = default)
        {
            if (OfflineMode.IsEnabled)
                return GameMetadataService.GetCachedDiscoverySearch(query ?? "", pageToken) ?? new DiscoverySearchPage();

            string key = $"{(query ?? "").Trim().ToLowerInvariant()}|{pageToken ?? ""}";

            lock (_lock)
            {
                if (_searchCache.TryGetValue(key, out var cached) && DateTime.UtcNow - cached.FetchedAt < SearchTtl)
                    return cached.Page;
            }

            var page = await Provider.SearchAsync(query ?? "", pageToken, token).ConfigureAwait(false);

            GameMetadataService.MergeDiscoveryItems(page.Items);
            GameMetadataService.CacheDiscoverySearch(query ?? "", pageToken, page);

            lock (_lock)
            {
                if (_searchCache.Count >= SearchCacheMaxEntries)
                    _searchCache.Clear();

                _searchCache[key] = new SearchEntry { Page = page, FetchedAt = DateTime.UtcNow };
            }

            return page;
        }

        public void ClearCache()
        {
            lock (_lock)
            {
                _sortsTask = null;
                _sortsFetchedAt = DateTime.MinValue;
                _sortContentTasks.Clear();
                _sortContentFetchedAt.Clear();
                _searchCache.Clear();
            }
        }

        private async Task<IReadOnlyList<DiscoverySort>> SafeSortsAsync(CancellationToken token)
        {
            try
            {
                var sorts = await Provider.GetSortsAsync(token).ConfigureAwait(false);

                if (sorts.Count > 0)
                    GameMetadataService.CacheDiscoverySorts(sorts);

                return sorts;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to fetch discovery sorts: {ex.Message}");

                var cached = GameMetadataService.GetCachedDiscoverySorts();
                return cached.Count > 0 ? cached : Array.Empty<DiscoverySort>();
            }
        }

        private async Task<IReadOnlyList<DiscoveryExperience>> SafeSortContentAsync(string sortId, CancellationToken token)
        {
            try
            {
                var items = await Provider.GetSortContentAsync(sortId, token).ConfigureAwait(false);

                if (items.Count > 0)
                {
                    GameMetadataService.MergeDiscoveryItems(items);
                    GameMetadataService.CacheDiscoveryContent(sortId, items);
                }

                return items;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to fetch sort '{sortId}': {ex.Message}");

                var cached = GameMetadataService.GetCachedDiscoveryContent(sortId);
                return cached.Count > 0 ? cached : Array.Empty<DiscoveryExperience>();
            }
        }
    }
}
