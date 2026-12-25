using Bloxstrap.UI.Utility;

namespace Bloxstrap.Services
{
    /// <summary>
    /// One experience stored in RovianCache.json: the small local cache file that
    /// keeps thumbnail references and details such as name, visits, favorites,
    /// likes, dislikes, CCU (playing) and max players.
    /// </summary>
    public class CachedGameInfo
    {
        public long UniverseId { get; set; }
        public long PlaceId { get; set; }
        public string Name { get; set; } = "";
        public string CreatorName { get; set; } = "";
        public string Description { get; set; } = "";
        public string Genre { get; set; } = "";
        public long Visits { get; set; }
        public long FavoritedCount { get; set; }
        public long UpVotes { get; set; }
        public long DownVotes { get; set; }
        public long Playing { get; set; }
        public int MaxPlayers { get; set; }
        public string IconUrl { get; set; } = "";
        public string ThumbnailUrl { get; set; } = "";
        public string IconFile { get; set; } = "";
        public string ThumbnailFile { get; set; } = "";
        public DateTime UpdatedAt { get; set; }

        public CachedGameInfo Clone() => (CachedGameInfo)MemberwiseClone();
    }

    /// <summary>Saved search page used by Offline mode.</summary>
    public class CachedDiscoverySearch
    {
        public List<DiscoveryExperience> Items { get; set; } = new();
        public string? NextPageToken { get; set; }
    }

    /// <summary>Contents of RovianCache.json.</summary>
    public class RovianCacheState
    {
        public int Version { get; set; } = 1;
        public DateTime LastUpdatedAt { get; set; }
        public Dictionary<long, CachedGameInfo> Games { get; set; } = new();
        public List<DiscoverySort> DiscoverySorts { get; set; } = new();
        public Dictionary<string, List<DiscoveryExperience>> DiscoveryContent { get; set; } = new();
        public Dictionary<string, CachedDiscoverySearch> DiscoverySearches { get; set; } = new();
    }

    /// <summary>
    /// Owns RovianCache.json. The file keeps cached experience details (name, visits,
    /// favorites, likes, dislikes, CCU / playing, max players, genre, URLs), the
    /// thumbnail file names that go with them, and the last discovery pages used by
    /// Offline mode.
    ///
    /// A background loop refreshes the cached details every minute (configurable in
    /// Settings) while the launcher window is open. Turning Offline mode on cancels
    /// that loop and stops all Roblox requests; pages then read this file from disk.
    /// </summary>
    public static class GameMetadataService
    {
        private const string LOG_IDENT = "GameMetadataService";
        private const string FileName = "RovianCache.json";

        public const int MinRefreshMinutes = 1;
        public const int MaxRefreshMinutes = 15;
        public const int DefaultRefreshMinutes = 1;
        public const int MaxTrackedGames = 500;
        public const int GamesPerRefresh = 200;

        private const int ChunkSize = 50;
        private const int MaxCachedSorts = 12;
        private const int MaxCachedSearches = 16;

        private static readonly object Sync = new();
        private static readonly object SaveSync = new();
        private static readonly object LoopSync = new();

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        private static RovianCacheState _state = new();
        private static bool _loaded;
        private static bool _windowActive;
        private static bool _librarySubscribed;
        private static CancellationTokenSource? _loopCts;
        private static int _loopInterval = DefaultRefreshMinutes;

        /// <summary>Full path of the local cache file.</summary>
        public static string FilePath
        {
            get
            {
                if (Paths.Initialized)
                    return Path.Combine(Paths.Base, FileName);

                return Path.Combine(Paths.LocalAppData, App.ProjectName, FileName);
            }
        }

        /// <summary>Short summary shown in Settings.</summary>
        public static string GetStatusText()
        {
            lock (Sync)
            {
                EnsureLoadedLocked();

                int count = _state.Games.Count;

                if (count == 0)
                    return "No saved details yet. Rovian saves them as you browse.";

                int withFiles = _state.Games.Values.Count(x => !String.IsNullOrEmpty(x.ThumbnailFile) || !String.IsNullOrEmpty(x.IconFile));
                string updated = _state.LastUpdatedAt == default
                    ? "not refreshed yet"
                    : $"last updated {_state.LastUpdatedAt.ToLocalTime():HH:mm}";

                return $"{count} experiences saved ({withFiles} with thumbnail files) · {updated}";
            }
        }

        private static void EnsureLoadedLocked()
        {
            if (_loaded || !Paths.Initialized)
                return;

            _loaded = true;

            try
            {
                string path = FilePath;

                if (File.Exists(path))
                {
                    var info = new FileInfo(path);

                    if (info.Length > 0 && info.Length <= 64 * 1024 * 1024)
                    {
                        string json = File.ReadAllText(path);
                        var state = JsonSerializer.Deserialize<RovianCacheState>(json, JsonOptions);

                        if (state is not null)
                            _state = state;
                    }
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to load cache, starting with an empty cache: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                _state = new RovianCacheState();
            }

            _state.Games ??= new();
            _state.DiscoverySorts ??= new();
            _state.DiscoveryContent ??= new();
            _state.DiscoverySearches ??= new();
        }

        /// <summary>Writes the cache file next to Settings.json in the install folder.</summary>
        public static void Save()
        {
            if (!Paths.Initialized)
                return;

            string path = FilePath;

            lock (SaveSync)
            {
                string json;

                lock (Sync)
                {
                    EnsureLoadedLocked();
                    json = JsonSerializer.Serialize(_state, JsonOptions);
                }

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    string temp = path + ".tmp";
                    File.WriteAllText(temp, json);
                    File.Move(temp, path, true);
                }
                catch (Exception ex)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Failed to save cache: {ex.Message}");
                }
            }
        }

        #region Background updater

        /// <summary>Called once when the launcher window opens.</summary>
        public static void Start()
        {
            lock (LoopSync)
            {
                _windowActive = true;
            }

            if (!_librarySubscribed)
            {
                _librarySubscribed = true;
                App.Library.Changed += OnLibraryChanged;
            }

            try
            {
                SyncLibrary();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not sync library cache: {ex.Message}");
            }

            UpdateLoop(restart: true);
        }

        /// <summary>Called when the launcher window closes; stops the background updater.</summary>
        public static void Stop()
        {
            CancellationTokenSource? cts;

            lock (LoopSync)
            {
                _windowActive = false;
                cts = _loopCts;
                _loopCts = null;
            }

            try
            {
                cts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // already stopped
            }

            if (_librarySubscribed)
            {
                _librarySubscribed = false;
                App.Library.Changed -= OnLibraryChanged;
            }
        }

        /// <summary>Re-reads Offline mode and the refresh interval from Settings.</summary>
        public static void ApplySettings()
        {
            UpdateLoop(restart: false);
        }

        private static void OnLibraryChanged()
        {
            try
            {
                SyncLibrary();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not sync library cache: {ex.Message}");
            }
        }

        private static int GetRefreshMinutes()
        {
            try
            {
                return Math.Clamp(App.Settings.Prop.MetadataRefreshMinutes, MinRefreshMinutes, MaxRefreshMinutes);
            }
            catch
            {
                return DefaultRefreshMinutes;
            }
        }

        private static void UpdateLoop(bool restart)
        {
            CancellationTokenSource? old = null;
            CancellationTokenSource? next = null;
            int interval = GetRefreshMinutes();

            lock (LoopSync)
            {
                bool shouldRun = _windowActive && !OfflineMode.IsEnabled;

                if (!shouldRun)
                {
                    if (_loopCts is not null)
                    {
                        old = _loopCts;
                        _loopCts = null;
                    }

                    _loopInterval = interval;
                }
                else if (_loopCts is null || restart || _loopInterval != interval)
                {
                    old = _loopCts;
                    next = new CancellationTokenSource();
                    _loopCts = next;
                    _loopInterval = interval;
                }
            }

            if (old is not null)
            {
                try
                {
                    old.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // already stopped
                }
            }

            if (next is not null)
            {
                CancellationToken token = next.Token;
                _ = Task.Run(() => RunLoopAsync(token));
            }
        }

        private static async Task RunLoopAsync(CancellationToken token)
        {
            try
            {
                // Let the window load first, then refresh immediately and every minute after.
                await Task.Delay(TimeSpan.FromSeconds(2), token).ConfigureAwait(false);

                while (!token.IsCancellationRequested && !OfflineMode.IsEnabled)
                {
                    try
                    {
                        await RefreshAsync(token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        App.Logger.WriteLine(LOG_IDENT, $"Background cache update failed: {ex.Message}");
                        App.Logger.WriteException(LOG_IDENT, ex);
                    }

                    int minutes = GetRefreshMinutes();

                    try
                    {
                        await Task.Delay(TimeSpan.FromMinutes(minutes), token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // stopped by Offline mode or when the window closed
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Background cache loop stopped: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>
        /// Fetches fresh details, votes, icons and thumbnails for the least recently
        /// updated cached experiences. RobloxApi returns empty results in Offline mode.
        /// </summary>
        public static async Task RefreshAsync(CancellationToken token = default)
        {
            if (!Paths.Initialized || OfflineMode.IsEnabled)
                return;

            List<CachedGameInfo> batch;

            lock (Sync)
            {
                EnsureLoadedLocked();

                batch = _state.Games.Values
                    .Where(x => x.UniverseId > 0)
                    .OrderBy(x => x.UpdatedAt)
                    .ThenBy(x => x.UniverseId)
                    .Take(GamesPerRefresh)
                    .Select(x => x.Clone())
                    .ToList();
            }

            if (batch.Count == 0)
                return;

            DateTime now = DateTime.UtcNow;
            bool anyUpdated = false;
            int updated = 0;

            foreach (var chunk in Chunk(batch, ChunkSize))
            {
                token.ThrowIfCancellationRequested();

                if (OfflineMode.IsEnabled)
                    return;

                var ids = chunk.Select(x => x.UniverseId).ToList();

                var details = await RobloxApi.GetGameDetailsBulkAsync(ids, token).ConfigureAwait(false);

                if (OfflineMode.IsEnabled)
                    return;

                var votes = await RobloxApi.GetGameVotesAsync(ids, token).ConfigureAwait(false);

                if (OfflineMode.IsEnabled)
                    return;

                var missingIcons = chunk.Where(x => String.IsNullOrEmpty(x.IconUrl)).Select(x => x.UniverseId).ToList();
                Dictionary<long, string> icons = missingIcons.Count > 0
                    ? await RobloxApi.GetGameIconsAsync(missingIcons, token).ConfigureAwait(false)
                    : new Dictionary<long, string>();

                var missingThumbs = chunk.Where(x => String.IsNullOrEmpty(x.ThumbnailUrl)).Select(x => x.UniverseId).ToList();
                Dictionary<long, string> thumbs = missingThumbs.Count > 0
                    ? await RobloxApi.GetGameThumbnailsAsync(missingThumbs, token).ConfigureAwait(false)
                    : new Dictionary<long, string>();

                if (OfflineMode.IsEnabled)
                    return;

                bool chunkUpdated = false;

                lock (Sync)
                {
                    foreach (var item in chunk)
                    {
                        if (!_state.Games.TryGetValue(item.UniverseId, out var info))
                            continue;

                        bool touched = false;

                        if (details.TryGetValue(item.UniverseId, out var detail))
                        {
                            MergeDetailsLocked(info, detail);
                            touched = true;
                            updated++;
                        }

                        if (votes.TryGetValue(item.UniverseId, out var vote))
                        {
                            info.UpVotes = Math.Max(0, vote.UpVotes);
                            info.DownVotes = Math.Max(0, vote.DownVotes);
                            touched = true;
                        }

                        if (icons.TryGetValue(item.UniverseId, out var icon) && String.IsNullOrEmpty(info.IconUrl))
                        {
                            info.IconUrl = icon;
                            info.IconFile = ThumbnailDiskCache.GetCachedFileName(icon);
                            touched = true;
                        }

                        if (thumbs.TryGetValue(item.UniverseId, out var thumb) && String.IsNullOrEmpty(info.ThumbnailUrl))
                        {
                            info.ThumbnailUrl = thumb;
                            info.ThumbnailFile = ThumbnailDiskCache.GetCachedFileName(thumb);
                            touched = true;
                        }

                        if (touched)
                        {
                            info.UpdatedAt = now;
                            chunkUpdated = true;
                        }
                    }

                    if (chunkUpdated)
                    {
                        _state.LastUpdatedAt = now;
                        anyUpdated = true;
                    }
                }
            }

            if (!anyUpdated)
                return;

            lock (Sync)
            {
                RefreshFileReferencesLocked();
            }

            Save();

            if (updated > 0)
                App.Logger.WriteLine(LOG_IDENT, $"Updated {updated} cached experiences");
        }

        #endregion

        #region Game entries

        /// <summary>
        /// Copies the library entries into the cache and tracks new ones. Called from
        /// the UI thread when the window opens and whenever the library changes.
        /// </summary>
        public static void SyncLibrary()
        {
            if (!Paths.Initialized)
                return;

            List<LibraryEntry> entries = App.Library.Entries.ToList();
            bool changed = false;

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (var entry in entries)
                {
                    if (entry.UniverseId <= 0)
                        continue;

                    if (!_state.Games.TryGetValue(entry.UniverseId, out var info))
                    {
                        info = new CachedGameInfo { UniverseId = entry.UniverseId };
                        _state.Games[entry.UniverseId] = info;
                        changed = true;
                    }

                    if (MergeLibraryEntryLocked(info, entry))
                        changed = true;
                }

                if (TrimTrackedLocked())
                    changed = true;
            }

            if (changed)
                Save();
        }

        /// <summary>Returns a copy of the cached details for an experience, if any.</summary>
        public static bool TryGet(long universeId, out CachedGameInfo? info)
        {
            info = null;

            if (universeId <= 0 || !Paths.Initialized)
                return false;

            lock (Sync)
            {
                EnsureLoadedLocked();

                if (_state.Games.TryGetValue(universeId, out var found))
                {
                    info = found.Clone();
                    return true;
                }
            }

            return false;
        }

        /// <summary>Stores live game details returned by Roblox.</summary>
        public static void UpdateFromDetails(GameDetailResponse details, bool save = true)
        {
            if (details is null || details.Id <= 0 || !Paths.Initialized)
                return;

            lock (Sync)
            {
                EnsureLoadedLocked();

                var info = GetOrCreateLocked(details.Id);
                MergeDetailsLocked(info, details);
                info.UpdatedAt = DateTime.UtcNow;
                _state.LastUpdatedAt = info.UpdatedAt;
                TrimTrackedLocked();
            }

            if (save)
                Save();
        }

        /// <summary>Builds a Roblox detail response from the local cache for Offline mode.</summary>
        public static Dictionary<long, GameDetailResponse> GetCachedDetails(IEnumerable<long> universeIds)
        {
            var result = new Dictionary<long, GameDetailResponse>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (long id in ids)
                {
                    if (!_state.Games.TryGetValue(id, out var info))
                        continue;

                    result[id] = new GameDetailResponse
                    {
                        Id = info.UniverseId,
                        RootPlaceId = info.PlaceId,
                        Name = info.Name,
                        Description = info.Description,
                        Creator = new GameCreator { Name = info.CreatorName },
                        Genre = info.Genre,
                        Playing = info.Playing,
                        Visits = info.Visits,
                        MaxPlayers = info.MaxPlayers,
                        FavoritedCount = (int)Math.Min(info.FavoritedCount, Int32.MaxValue)
                    };
                }
            }

            return result;
        }

        /// <summary>Returns cached likes and dislikes for the given experiences.</summary>
        public static Dictionary<long, GameVoteResponse> GetCachedVotes(IEnumerable<long> universeIds)
        {
            var result = new Dictionary<long, GameVoteResponse>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (long id in ids)
                {
                    if (!_state.Games.TryGetValue(id, out var info))
                        continue;

                    if (info.UpVotes <= 0 && info.DownVotes <= 0)
                        continue;

                    result[id] = new GameVoteResponse
                    {
                        Id = id,
                        UpVotes = info.UpVotes,
                        DownVotes = info.DownVotes
                    };
                }
            }

            return result;
        }

        /// <summary>Returns cached image URLs for the given experiences.</summary>
        public static Dictionary<long, string> GetCachedImageUrls(IEnumerable<long> universeIds, bool icon)
        {
            var result = new Dictionary<long, string>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (long id in ids)
                {
                    if (!_state.Games.TryGetValue(id, out var info))
                        continue;

                    string url = icon ? info.IconUrl : info.ThumbnailUrl;

                    if (!String.IsNullOrWhiteSpace(url))
                        result[id] = url;
                }
            }

            return result;
        }

        /// <summary>Remembers the icon or thumbnail URL of an experience. Returns true if anything changed.</summary>
        public static bool UpdateImageUrls(long universeId, string? iconUrl, string? thumbnailUrl, bool save = true)
        {
            if (universeId <= 0 || !Paths.Initialized)
                return false;

            bool changed = false;

            lock (Sync)
            {
                EnsureLoadedLocked();

                var info = GetOrCreateLocked(universeId);

                if (!String.IsNullOrWhiteSpace(iconUrl) && info.IconUrl != iconUrl)
                {
                    info.IconUrl = iconUrl!;
                    changed = true;
                }

                if (!String.IsNullOrWhiteSpace(thumbnailUrl) && info.ThumbnailUrl != thumbnailUrl)
                {
                    info.ThumbnailUrl = thumbnailUrl!;
                    changed = true;
                }

                if (changed)
                {
                    info.IconFile = ThumbnailDiskCache.GetCachedFileName(info.IconUrl);
                    info.ThumbnailFile = ThumbnailDiskCache.GetCachedFileName(info.ThumbnailUrl);
                }
            }

            if (changed && save)
                Save();

            return changed;
        }

        /// <summary>Finds a cached universe id by its place id, used by Offline mode.</summary>
        public static long? FindUniverseIdByPlaceId(long placeId)
        {
            if (placeId <= 0)
                return null;

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (var info in _state.Games.Values)
                {
                    if (info.PlaceId == placeId || info.UniverseId == placeId)
                        return info.UniverseId;
                }
            }

            return null;
        }

        /// <summary>
        /// Seeds the cache with names, player counts, visits and votes from discovery
        /// results so Offline mode still has details for experiences that were browsed.
        /// </summary>
        public static void MergeDiscoveryItems(IEnumerable<DiscoveryExperience> items, bool save = true)
        {
            if (!Paths.Initialized || items is null)
                return;

            bool changed = false;

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (var item in items)
                {
                    if (item.UniverseId <= 0)
                        continue;

                    var info = GetOrCreateLocked(item.UniverseId);
                    bool touched = false;

                    if (item.PlaceId > 0 && info.PlaceId != item.PlaceId) { info.PlaceId = item.PlaceId; touched = true; }
                    if (!String.IsNullOrWhiteSpace(item.Name) && info.Name != item.Name) { info.Name = item.Name; touched = true; }
                    if (!String.IsNullOrWhiteSpace(item.CreatorName) && info.CreatorName != item.CreatorName) { info.CreatorName = item.CreatorName; touched = true; }
                    if (!String.IsNullOrWhiteSpace(item.Description) && String.IsNullOrEmpty(info.Description)) { info.Description = item.Description; touched = true; }
                    if (!String.IsNullOrWhiteSpace(item.Genre) && info.Genre != item.Genre) { info.Genre = item.Genre!; touched = true; }
                    if (item.PlayerCount > 0 && info.Playing != item.PlayerCount) { info.Playing = item.PlayerCount; touched = true; }
                    if (item.Visits > 0 && info.Visits != item.Visits) { info.Visits = item.Visits; touched = true; }
                    if (item.UpVotes > 0 && info.UpVotes != item.UpVotes) { info.UpVotes = item.UpVotes; touched = true; }
                    if (item.DownVotes > 0 && info.DownVotes != item.DownVotes) { info.DownVotes = item.DownVotes; touched = true; }

                    if (touched)
                    {
                        if (info.UpdatedAt == default)
                            info.UpdatedAt = DateTime.UtcNow;

                        changed = true;
                    }
                }

                if (TrimTrackedLocked())
                    changed = true;
            }

            if (changed && save)
                Save();
        }

        /// <summary>Stores likes and dislikes from the public votes endpoint.</summary>
        public static void UpdateVotes(long universeId, long upVotes, long downVotes, bool save = true)
        {
            if (universeId <= 0 || !Paths.Initialized)
                return;

            lock (Sync)
            {
                EnsureLoadedLocked();

                var info = GetOrCreateLocked(universeId);
                info.UpVotes = Math.Max(0, upVotes);
                info.DownVotes = Math.Max(0, downVotes);

                if (info.UpdatedAt == default)
                    info.UpdatedAt = DateTime.UtcNow;
            }

            if (save)
                Save();
        }

        /// <summary>Clears the thumbnail file references after the thumbnail cache was cleared.</summary>
        public static void OnThumbnailsCleared()
        {
            if (!Paths.Initialized)
                return;

            lock (Sync)
            {
                EnsureLoadedLocked();

                foreach (var info in _state.Games.Values)
                {
                    info.IconFile = "";
                    info.ThumbnailFile = "";
                }
            }

            Save();
        }

        private static CachedGameInfo GetOrCreateLocked(long universeId)
        {
            if (!_state.Games.TryGetValue(universeId, out var info))
            {
                info = new CachedGameInfo { UniverseId = universeId };
                _state.Games[universeId] = info;
            }

            return info;
        }

        private static void MergeDetailsLocked(CachedGameInfo info, GameDetailResponse details)
        {
            if (details.RootPlaceId > 0)
                info.PlaceId = details.RootPlaceId;

            if (!String.IsNullOrWhiteSpace(details.Name))
                info.Name = details.Name;

            if (!String.IsNullOrWhiteSpace(details.Creator?.Name))
                info.CreatorName = details.Creator.Name;

            if (details.Description is not null)
                info.Description = details.Description;

            if (!String.IsNullOrWhiteSpace(details.Genre))
                info.Genre = details.Genre;

            info.Playing = Math.Max(0, details.Playing);
            info.Visits = Math.Max(0, details.Visits);
            info.FavoritedCount = Math.Max(0, details.FavoritedCount);

            if (details.MaxPlayers > 0)
                info.MaxPlayers = details.MaxPlayers;
        }

        private static bool MergeLibraryEntryLocked(CachedGameInfo info, LibraryEntry entry)
        {
            bool changed = false;
            bool fresh = info.UpdatedAt == default;

            if (entry.PlaceId > 0 && (info.PlaceId <= 0 || fresh) && info.PlaceId != entry.PlaceId)
            {
                info.PlaceId = entry.PlaceId;
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.Name) && (String.IsNullOrEmpty(info.Name) || fresh) && info.Name != entry.Name)
            {
                info.Name = entry.Name;
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.CreatorName) && (String.IsNullOrEmpty(info.CreatorName) || fresh) && info.CreatorName != entry.CreatorName)
            {
                info.CreatorName = entry.CreatorName;
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.Description) && String.IsNullOrEmpty(info.Description))
            {
                info.Description = entry.Description;
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.Genre) && String.IsNullOrEmpty(info.Genre))
            {
                info.Genre = entry.Genre;
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.IconUrl) && String.IsNullOrEmpty(info.IconUrl))
            {
                info.IconUrl = entry.IconUrl;
                info.IconFile = ThumbnailDiskCache.GetCachedFileName(entry.IconUrl);
                changed = true;
            }

            if (!String.IsNullOrWhiteSpace(entry.ThumbnailUrl) && String.IsNullOrEmpty(info.ThumbnailUrl))
            {
                info.ThumbnailUrl = entry.ThumbnailUrl;
                info.ThumbnailFile = ThumbnailDiskCache.GetCachedFileName(entry.ThumbnailUrl);
                changed = true;
            }

            if (entry.UpVotes > 0 && info.UpVotes == 0)
            {
                info.UpVotes = entry.UpVotes;
                changed = true;
            }

            if (entry.DownVotes > 0 && info.DownVotes == 0)
            {
                info.DownVotes = entry.DownVotes;
                changed = true;
            }

            return changed;
        }

        private static void RefreshFileReferencesLocked()
        {
            string folder = ThumbnailDiskCache.FolderPath;

            foreach (var info in _state.Games.Values)
            {
                info.IconFile = GetExistingFile(folder, info.IconUrl);
                info.ThumbnailFile = GetExistingFile(folder, info.ThumbnailUrl);
            }
        }

        private static string GetExistingFile(string folder, string? url)
        {
            string name = ThumbnailDiskCache.GetCachedFileName(url);

            if (name.Length == 0)
                return "";

            try
            {
                return File.Exists(Path.Combine(folder, name)) ? name : "";
            }
            catch
            {
                return "";
            }
        }

        private static bool TrimTrackedLocked()
        {
            if (_state.Games.Count <= MaxTrackedGames)
                return false;

            int remove = _state.Games.Count - MaxTrackedGames;

            // Drop refreshed entries first, oldest update first, so new library entries
            // that still need their first refresh stay in the cache.
            var candidates = _state.Games.Values
                .OrderBy(x => x.UpdatedAt == default ? 1 : 0)
                .ThenBy(x => x.UpdatedAt)
                .ThenBy(x => x.UniverseId)
                .Take(remove)
                .Select(x => x.UniverseId)
                .ToList();

            foreach (long id in candidates)
                _state.Games.Remove(id);

            return candidates.Count > 0;
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> source, int size)
        {
            for (int i = 0; i < source.Count; i += size)
                yield return source.GetRange(i, Math.Min(size, source.Count - i));
        }

        #endregion

        #region Discovery cache (for Offline mode)

        public static IReadOnlyList<DiscoverySort> GetCachedDiscoverySorts()
        {
            lock (Sync)
            {
                EnsureLoadedLocked();

                return _state.DiscoverySorts
                    .Where(x => !String.IsNullOrWhiteSpace(x.Id))
                    .Select(CloneSort)
                    .ToList();
            }
        }

        public static void CacheDiscoverySorts(IReadOnlyList<DiscoverySort> sorts)
        {
            if (!Paths.Initialized || sorts.Count == 0)
                return;

            lock (Sync)
            {
                EnsureLoadedLocked();
                _state.DiscoverySorts = sorts
                    .Where(x => !String.IsNullOrWhiteSpace(x.Id) && !String.IsNullOrWhiteSpace(x.DisplayName))
                    .Select(CloneSort)
                    .ToList();
            }

            Save();
        }

        public static IReadOnlyList<DiscoveryExperience> GetCachedDiscoveryContent(string sortId)
        {
            if (String.IsNullOrWhiteSpace(sortId))
                return Array.Empty<DiscoveryExperience>();

            lock (Sync)
            {
                EnsureLoadedLocked();

                if (_state.DiscoveryContent.TryGetValue(sortId, out var items) && items is not null)
                    return items.Select(CloneExperience).ToList();
            }

            return Array.Empty<DiscoveryExperience>();
        }

        public static void CacheDiscoveryContent(string sortId, IReadOnlyList<DiscoveryExperience> items)
        {
            if (!Paths.Initialized || String.IsNullOrWhiteSpace(sortId) || items.Count == 0)
                return;

            lock (Sync)
            {
                EnsureLoadedLocked();

                if (!_state.DiscoveryContent.ContainsKey(sortId) && _state.DiscoveryContent.Count >= MaxCachedSorts)
                {
                    string? oldest = _state.DiscoveryContent.Keys.FirstOrDefault();

                    if (oldest is not null)
                        _state.DiscoveryContent.Remove(oldest);
                }

                _state.DiscoveryContent[sortId] = items.Select(CloneExperience).ToList();
            }

            Save();
        }

        public static DiscoverySearchPage? GetCachedDiscoverySearch(string query, string? pageToken)
        {
            string key = SearchKey(query, pageToken);

            lock (Sync)
            {
                EnsureLoadedLocked();

                if (_state.DiscoverySearches.TryGetValue(key, out var cached) && cached is not null)
                {
                    return new DiscoverySearchPage
                    {
                        Items = (cached.Items ?? new()).Select(CloneExperience).ToList(),
                        NextPageToken = cached.NextPageToken
                    };
                }
            }

            return null;
        }

        public static void CacheDiscoverySearch(string query, string? pageToken, DiscoverySearchPage page)
        {
            if (!Paths.Initialized || page is null)
                return;

            if (page.Items.Count == 0 && page.NextPageToken is null)
                return;

            string key = SearchKey(query, pageToken);

            lock (Sync)
            {
                EnsureLoadedLocked();

                if (!_state.DiscoverySearches.ContainsKey(key) && _state.DiscoverySearches.Count >= MaxCachedSearches)
                {
                    string? oldest = _state.DiscoverySearches.Keys.FirstOrDefault();

                    if (oldest is not null)
                        _state.DiscoverySearches.Remove(oldest);
                }

                _state.DiscoverySearches[key] = new CachedDiscoverySearch
                {
                    Items = page.Items.Select(CloneExperience).ToList(),
                    NextPageToken = page.NextPageToken
                };
            }

            Save();
        }

        private static string SearchKey(string? query, string? pageToken) =>
            $"{(query ?? "").Trim().ToLowerInvariant()}|{pageToken ?? ""}";

        private static DiscoverySort CloneSort(DiscoverySort sort) => new()
        {
            Id = sort.Id,
            DisplayName = sort.DisplayName,
            Subtitle = sort.Subtitle
        };

        private static DiscoveryExperience CloneExperience(DiscoveryExperience item) => new()
        {
            UniverseId = item.UniverseId,
            PlaceId = item.PlaceId,
            Name = item.Name,
            CreatorName = item.CreatorName,
            Description = item.Description,
            Genre = item.Genre,
            PlayerCount = item.PlayerCount,
            Visits = item.Visits,
            UpVotes = item.UpVotes,
            DownVotes = item.DownVotes,
            IsSponsored = item.IsSponsored
        };

        #endregion
    }
}
