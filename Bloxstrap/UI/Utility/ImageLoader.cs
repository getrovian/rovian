using System.Collections.Concurrent;
using System.Windows.Media.Imaging;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Downloads and caches Roblox thumbnail images for the launcher UI.
    /// Only absolute http(s) URLs are accepted. Images are frozen after decoding
    /// so they can be created off the UI thread and bound safely.
    /// </summary>
    public static class ImageLoader
    {
        private const string LOG_IDENT = "ImageLoader";
        private const int MaxBytes = 8 * 1024 * 1024;

        private static readonly ConcurrentDictionary<string, BitmapImage> Cache = new();
        private static readonly SemaphoreSlim Gate = new(4, 4);

        public static async Task<BitmapImage?> LoadAsync(string? url, int decodePixelWidth = 320)
        {
            if (!Services.RobloxApi.IsHttpUrl(url))
                return null;

            string key = $"{decodePixelWidth}:{url}";

            if (Cache.TryGetValue(key, out var cached))
                return cached;

            await Gate.WaitAsync().ConfigureAwait(false);

            try
            {
                if (Cache.TryGetValue(key, out cached))
                    return cached;

                using var response = await App.HttpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);

                if (!response.IsSuccessStatusCode)
                    return null;

                string? mediaType = response.Content.Headers.ContentType?.MediaType;

                if (mediaType is null || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
                    return null;

                byte[] bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);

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

                Cache[key] = bitmap;
                return bitmap;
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

        public static void ClearCache()
        {
            Cache.Clear();
        }
    }
}
