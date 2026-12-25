using System.Collections.Concurrent;

namespace Bloxstrap.Services
{
    /// <summary>
    /// Read-only access to public Roblox web APIs used by Rovian.
    /// All responses are treated as untrusted: invalid or missing data returns null/empty
    /// instead of throwing into the UI.
    /// </summary>
    public static class RobloxApi
    {
        private const string LOG_IDENT = "RobloxApi";

        private const string GamesBase = "https://games.roblox.com";
        private const string ThumbnailsBase = "https://thumbnails.roblox.com";
        private const string ApisBase = "https://apis.roblox.com";

        private const int ChunkSize = 50;

        private static readonly string[] TrustedApiHosts =
        {
            "games.roblox.com",
            "thumbnails.roblox.com",
            "apis.roblox.com"
        };

        private static readonly string[] TrustedImageHosts =
        {
            "rbxcdn.com",
            "roblox.com",
            "robloxcdn.com"
        };

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        // Image URLs do not change for an experience, so they are kept for the whole run
        // and the thumbnail API is not asked again for the same universe.
        private static readonly ConcurrentDictionary<long, string> IconUrlCache = new();
        private static readonly ConcurrentDictionary<long, string> ThumbnailUrlCache = new();
        private const int UrlCacheMaxEntries = 5000;

        internal static async Task<T?> GetJsonAsync<T>(string url, CancellationToken token = default) where T : class
        {
            if (OfflineMode.IsEnabled)
                return null;

            if (!IsTrustedApiUrl(url))
            {
                App.Logger.WriteLine(LOG_IDENT, "Blocked request to an untrusted URL");
                return null;
            }

            try
            {
                using var response = await App.HttpClient.GetAsync(url, token).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Request to {url} failed with {(int)response.StatusCode}");
                    return null;
                }

                string json = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);

                if (String.IsNullOrWhiteSpace(json))
                    return null;

                return JsonSerializer.Deserialize<T>(json, SerializerOptions);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Request to {url} failed: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Resolves a place id to its universe id using the public universes API.
        /// </summary>
        public static async Task<long?> ResolveUniverseIdAsync(long placeId, CancellationToken token = default)
        {
            if (placeId <= 0)
                return null;

            if (OfflineMode.IsEnabled)
                return GameMetadataService.FindUniverseIdByPlaceId(placeId);

            var response = await GetJsonAsync<UniverseIdResponse>($"{ApisBase}/universes/v1/places/{placeId}/universe", token).ConfigureAwait(false);

            if (response is null || response.UniverseId <= 0)
                return null;

            return response.UniverseId;
        }

        public static async Task<GameDetailResponse?> GetGameDetailsAsync(long universeId, CancellationToken token = default)
        {
            var details = await GetGameDetailsBulkAsync(new[] { universeId }, token).ConfigureAwait(false);
            return details.TryGetValue(universeId, out var detail) ? detail : null;
        }

        public static async Task<Dictionary<long, GameDetailResponse>> GetGameDetailsBulkAsync(IEnumerable<long> universeIds, CancellationToken token = default)
        {
            var result = new Dictionary<long, GameDetailResponse>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            if (OfflineMode.IsEnabled)
                return GameMetadataService.GetCachedDetails(ids);

            bool changed = false;

            foreach (var chunk in Chunk(ids, ChunkSize))
            {
                string csv = String.Join(',', chunk);
                var response = await GetJsonAsync<ApiArrayResponse<GameDetailResponse>>($"{GamesBase}/v1/games?universeIds={csv}", token).ConfigureAwait(false);

                if (response?.Data is null)
                    continue;

                foreach (var item in response.Data)
                {
                    if (item.Id > 0 && !String.IsNullOrWhiteSpace(item.Name))
                    {
                        result[item.Id] = item;
                        GameMetadataService.UpdateFromDetails(item, save: false);
                        changed = true;
                    }
                }
            }

            if (changed)
                GameMetadataService.Save();

            return result;
        }

        /// <summary>
        /// Returns likes and dislikes keyed by universe id. Uses the public votes endpoint
        /// and falls back to saved values in Offline mode.
        /// </summary>
        public static async Task<Dictionary<long, GameVoteResponse>> GetGameVotesAsync(IEnumerable<long> universeIds, CancellationToken token = default)
        {
            var result = new Dictionary<long, GameVoteResponse>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            if (OfflineMode.IsEnabled)
                return GameMetadataService.GetCachedVotes(ids);

            bool changed = false;

            foreach (var chunk in Chunk(ids, ChunkSize))
            {
                string csv = String.Join(',', chunk);
                var response = await GetJsonAsync<ApiArrayResponse<GameVoteResponse>>($"{GamesBase}/v1/games/votes?universeIds={csv}", token).ConfigureAwait(false);

                if (response?.Data is null)
                    continue;

                foreach (var item in response.Data)
                {
                    if (item.Id > 0)
                    {
                        result[item.Id] = item;
                        GameMetadataService.UpdateVotes(item.Id, item.UpVotes, item.DownVotes, save: false);
                        changed = true;
                    }
                }
            }

            if (changed)
                GameMetadataService.Save();

            return result;
        }

        /// <summary>
        /// Returns 256x256 square icons keyed by universe id.
        /// </summary>
        public static async Task<Dictionary<long, string>> GetGameIconsAsync(IEnumerable<long> universeIds, CancellationToken token = default)
        {
            var result = new Dictionary<long, string>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            if (OfflineMode.IsEnabled)
                return GameMetadataService.GetCachedImageUrls(ids, icon: true);

            bool changed = false;

            foreach (var id in ids)
            {
                if (IconUrlCache.TryGetValue(id, out var cached))
                    result[id] = cached;
            }

            var missing = ids.Where(x => !result.ContainsKey(x)).ToList();

            foreach (var chunk in Chunk(missing, ChunkSize))
            {
                string csv = String.Join(',', chunk);
                string url = $"{ThumbnailsBase}/v1/games/icons?universeIds={csv}&returnPolicy=PlaceHolder&size=256x256&format=Png&isCircular=false";

                var response = await GetJsonAsync<ApiArrayResponse<ThumbnailResponse>>(url, token).ConfigureAwait(false);

                if (response?.Data is null)
                    continue;

                foreach (var item in response.Data)
                {
                    if (item.TargetId > 0 && item.State == "Completed" && IsTrustedImageUrl(item.ImageUrl))
                    {
                        result[item.TargetId] = item.ImageUrl!;
                        IconUrlCache[item.TargetId] = item.ImageUrl!;

                        if (GameMetadataService.UpdateImageUrls(item.TargetId, item.ImageUrl, null, save: false))
                            changed = true;
                    }
                }
            }

            if (changed)
                GameMetadataService.Save();

            if (IconUrlCache.Count > UrlCacheMaxEntries)
                IconUrlCache.Clear();

            return result;
        }

        /// <summary>
        /// Returns 768x432 wide thumbnails keyed by universe id.
        /// </summary>
        public static async Task<Dictionary<long, string>> GetGameThumbnailsAsync(IEnumerable<long> universeIds, CancellationToken token = default)
        {
            var result = new Dictionary<long, string>();
            var ids = universeIds.Where(x => x > 0).Distinct().ToList();

            if (OfflineMode.IsEnabled)
                return GameMetadataService.GetCachedImageUrls(ids, icon: false);

            bool changed = false;

            foreach (var id in ids)
            {
                if (ThumbnailUrlCache.TryGetValue(id, out var cached))
                    result[id] = cached;
            }

            var missing = ids.Where(x => !result.ContainsKey(x)).ToList();

            foreach (var chunk in Chunk(missing, ChunkSize))
            {
                string csv = String.Join(',', chunk);
                string url = $"{ThumbnailsBase}/v1/games/multiget/thumbnails?universeIds={csv}&size=768x432&format=Jpeg&isCircular=false&countPerUniverse=1";

                var response = await GetJsonAsync<GameThumbnailsResponse>(url, token).ConfigureAwait(false);

                if (response?.Data is null)
                    continue;

                foreach (var entry in response.Data)
                {
                    var thumbnail = entry.Thumbnails?.FirstOrDefault(x => x.State == "Completed" && IsTrustedImageUrl(x.ImageUrl));

                    if (entry.UniverseId > 0 && thumbnail is not null)
                    {
                        result[entry.UniverseId] = thumbnail.ImageUrl!;
                        ThumbnailUrlCache[entry.UniverseId] = thumbnail.ImageUrl!;

                        if (GameMetadataService.UpdateImageUrls(entry.UniverseId, null, thumbnail.ImageUrl, save: false))
                            changed = true;
                    }
                }
            }

            if (changed)
                GameMetadataService.Save();

            if (ThumbnailUrlCache.Count > UrlCacheMaxEntries)
                ThumbnailUrlCache.Clear();

            return result;
        }

        /// <summary>True for an absolute HTTPS image URL from a known Roblox image host.</summary>
        public static bool IsTrustedImageUrl(string? url)
        {
            if (String.IsNullOrWhiteSpace(url))
                return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;

            return IsTrustedHost(uri.Host, TrustedImageHosts);
        }

        private static bool IsTrustedApiUrl(string? url)
        {
            if (String.IsNullOrWhiteSpace(url))
                return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;

            return Array.Exists(TrustedApiHosts, host => String.Equals(host, uri.Host, StringComparison.OrdinalIgnoreCase));
        }

        private static bool IsTrustedHost(string host, string[] suffixes)
        {
            host = host.ToLowerInvariant();

            foreach (string suffix in suffixes)
            {
                if (host == suffix || host.EndsWith("." + suffix, StringComparison.Ordinal))
                    return true;
            }

            return false;
        }

        private static IEnumerable<List<T>> Chunk<T>(List<T> source, int size)
        {
            for (int i = 0; i < source.Count; i += size)
                yield return source.GetRange(i, Math.Min(size, source.Count - i));
        }
    }
}
