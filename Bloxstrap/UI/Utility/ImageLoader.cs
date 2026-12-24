using System.Windows.Media.Imaging;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Downloads and caches Roblox thumbnail images for the launcher UI.
    /// Only absolute http(s) URLs are accepted. Images are frozen after decoding
    /// so they can be created off the UI thread and bound safely.
    /// The cache is a bounded LRU so scrolling through many experiences on a
    /// low-end device does not keep every decoded bitmap in memory.
    /// </summary>
    public static class ImageLoader
    {
        private const string LOG_IDENT = "ImageLoader";
        private const int MaxBytes = 8 * 1024 * 1024;
        private const long DefaultCacheBudgetBytes = 24L * 1024 * 1024;
        private const int DefaultCacheMaxEntries = 64;
        private const long LowEndCacheBudgetBytes = 8L * 1024 * 1024;
        private const int LowEndCacheMaxEntries = 24;

        private static bool IsLowEndMode
        {
            get
            {
                try
                {
                    return App.Settings.Prop.LowEndMode;
                }
                catch
                {
                    return false;
                }
            }
        }

        private static long CacheBudgetBytes => IsLowEndMode ? LowEndCacheBudgetBytes : DefaultCacheBudgetBytes;
        private static int CacheMaxEntries => IsLowEndMode ? LowEndCacheMaxEntries : DefaultCacheMaxEntries;

        private sealed class CacheEntry
        {
            public CacheEntry(string key, BitmapImage image, long weight)
            {
                Key = key;
                Image = image;
                Weight = weight;
            }

            public string Key { get; }
            public BitmapImage Image { get; }
            public long Weight { get; }
        }

        private static readonly object CacheLock = new();
        private static readonly Dictionary<string, LinkedListNode<CacheEntry>> CacheIndex = new();
        private static readonly LinkedList<CacheEntry> CacheOrder = new();
        private static long _cacheWeight;
        private static readonly SemaphoreSlim Gate = new(4, 4);

        public static async Task<BitmapImage?> LoadAsync(string? url, int decodePixelWidth = 320, CancellationToken token = default)
        {
            if (!Services.RobloxApi.IsTrustedImageUrl(url))
                return null;

            string key = $"{decodePixelWidth}:{url}";

            if (TryGetCached(key, out var cached) && cached is not null)
                return cached;

            try
            {
                await Gate.WaitAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

            try
            {
                if (TryGetCached(key, out cached) && cached is not null)
                    return cached;

                if (token.IsCancellationRequested)
                    return null;

                using var response = await App.HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                    return null;

                string? mediaType = response.Content.Headers.ContentType?.MediaType;

                if (mediaType is null || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return null;

                byte[] bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);

                if (bytes.Length == 0 || bytes.Length > MaxBytes)
                    return null;

                using var stream = new MemoryStream(bytes);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = decodePixelWidth;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();

                if (token.IsCancellationRequested)
                    return null;

                AddToCache(key, bitmap);
                return bitmap;
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to load image: {ex.Message}");
                return null;
            }
            finally
            {
                Gate.Release();
            }
        }

        private static bool TryGetCached(string key, out BitmapImage? bitmap)
        {
            lock (CacheLock)
            {
                if (CacheIndex.TryGetValue(key, out var node))
                {
                    CacheOrder.Remove(node);
                    CacheOrder.AddFirst(node);
                    bitmap = node.Value.Image;
                    return true;
                }
            }

            bitmap = null;
            return false;
        }

        private static void AddToCache(string key, BitmapImage bitmap)
        {
            long weight = Math.Max(1L, (long)bitmap.PixelWidth * bitmap.PixelHeight * 4);

            lock (CacheLock)
            {
                if (CacheIndex.TryGetValue(key, out var existing))
                {
                    _cacheWeight -= existing.Value.Weight;
                    CacheOrder.Remove(existing);
                    CacheIndex.Remove(key);
                }

                var node = new LinkedListNode<CacheEntry>(new CacheEntry(key, bitmap, weight));

                CacheOrder.AddFirst(node);
                CacheIndex[key] = node;
                _cacheWeight += weight;

                while (CacheOrder.Count > CacheMaxEntries || (_cacheWeight > CacheBudgetBytes && CacheOrder.Count > 1))
                {
                    TrimOldest();
                }
            }
        }

        /// <summary>Drops the least recently used images until the cache fits the current limits.</summary>
        public static void TrimCache()
        {
            lock (CacheLock)
            {
                while (CacheOrder.Count > CacheMaxEntries || (_cacheWeight > CacheBudgetBytes && CacheOrder.Count > 1))
                    TrimOldest();
            }
        }

        private static void TrimOldest()
        {
            var last = CacheOrder.Last;

            if (last is null)
                return;

            _cacheWeight -= last.Value.Weight;
            CacheIndex.Remove(last.Value.Key);
            CacheOrder.RemoveLast();
        }

        public static void ClearCache()
        {
            lock (CacheLock)
            {
                CacheIndex.Clear();
                CacheOrder.Clear();
                _cacheWeight = 0;
            }
        }
    }
}
