using System.Security.Cryptography;
using System.Text;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Keeps downloaded thumbnail and icon files on disk so they load faster after
    /// a restart. Files use the .rvthumb extension and live in one folder. Only that
    /// extension is counted, trimmed or deleted, so choosing an existing folder never
    /// touches other files.
    /// </summary>
    public static class ThumbnailDiskCache
    {
        private const string LOG_IDENT = "ThumbnailDiskCache";
        private const string Extension = ".rvthumb";
        private const int MaxStoredBytes = 8 * 1024 * 1024;

        public const int MinSizeGb = 5;
        public const int MaxSizeGb = 50;
        public const int DefaultSizeGb = 10;

        private static readonly object Sync = new();
        private static long _usageBytes = -1;
        private static string _usageFolder = "";

        private static bool IsEnabled
        {
            get
            {
                try
                {
                    return App.Settings.Prop.EnableThumbnailDiskCache;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static int SizeGb
        {
            get
            {
                try
                {
                    return Math.Clamp(App.Settings.Prop.ThumbnailCacheSizeGb, MinSizeGb, MaxSizeGb);
                }
                catch
                {
                    return DefaultSizeGb;
                }
            }
        }

        public static long LimitBytes => (long)SizeGb * 1024L * 1024L * 1024L;

        public static string FolderPath
        {
            get
            {
                try
                {
                    string? custom = App.Settings.Prop.ThumbnailCacheFolder;

                    if (!String.IsNullOrWhiteSpace(custom))
                        return custom;
                }
                catch
                {
                    // fall through to the default folder
                }

                if (Paths.Initialized)
                    return Path.Combine(Paths.Base, "Thumbnails");

                return Path.Combine(Paths.LocalAppData, App.ProjectName, "Thumbnails");
            }
        }

        /// <summary>File name a URL is saved under in the thumbnail folder. Empty for no URL.</summary>
        public static string GetCachedFileName(string? url)
        {
            if (String.IsNullOrWhiteSpace(url))
                return "";

            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(url));
            return Convert.ToHexString(hash) + Extension;
        }

        private static string GetFilePath(string url) => Path.Combine(FolderPath, GetCachedFileName(url));

        /// <summary>Reads a cached file. Returns false on a miss or when the cache is off and Offline mode is off.</summary>
        public static bool TryRead(string url, out byte[]? bytes)
        {
            bytes = null;

            if (!IsEnabled && !Services.OfflineMode.IsEnabled)
                return false;

            try
            {
                string path = GetFilePath(url);

                if (!File.Exists(path))
                    return false;

                var info = new FileInfo(path);

                if (info.Length <= 0 || info.Length > MaxStoredBytes)
                    return false;

                bytes = File.ReadAllBytes(path);

                // Touch the file so the oldest used images are removed first.
                try
                {
                    File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
                }
                catch
                {
                    // not critical
                }

                return bytes.Length > 0;
            }
            catch
            {
                bytes = null;
                return false;
            }
        }

        /// <summary>Saves a downloaded file and trims the folder when it is over the size limit.</summary>
        public static void Write(string url, byte[] bytes)
        {
            if (!IsEnabled || bytes.Length == 0 || bytes.Length > MaxStoredBytes)
                return;

            try
            {
                string folder = FolderPath;
                Directory.CreateDirectory(folder);

                string path = GetFilePath(url);
                string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";

                try
                {
                    File.WriteAllBytes(temp, bytes);
                    File.Move(temp, path, true);
                }
                catch
                {
                    try
                    {
                        if (File.Exists(temp))
                            File.Delete(temp);
                    }
                    catch
                    {
                        // ignore cleanup failure
                    }

                    throw;
                }

                long usage = GetUsageBytes() + bytes.Length;

                lock (Sync)
                {
                    if (String.Equals(_usageFolder, folder, StringComparison.OrdinalIgnoreCase))
                        _usageBytes = usage;
                }

                if (usage > LimitBytes)
                    TrimToLimit();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to save a thumbnail: {ex.Message}");
            }
        }

        /// <summary>Total size of the cache files in the current folder.</summary>
        public static long GetUsageBytes()
        {
            string folder = FolderPath;

            lock (Sync)
            {
                if (String.Equals(_usageFolder, folder, StringComparison.OrdinalIgnoreCase) && _usageBytes >= 0)
                    return _usageBytes;
            }

            long usage = ComputeUsage(folder);

            lock (Sync)
            {
                _usageFolder = folder;
                _usageBytes = usage;
            }

            return usage;
        }

        /// <summary>Forgets the cached usage number, for example after the folder changed.</summary>
        public static void ResetUsage()
        {
            lock (Sync)
            {
                _usageBytes = -1;
            }
        }

        /// <summary>Removes the least recently used files until the folder fits the size limit.</summary>
        public static void TrimToLimit()
        {
            try
            {
                string folder = FolderPath;

                if (!Directory.Exists(folder))
                    return;

                long limit = LimitBytes;
                var files = new DirectoryInfo(folder)
                    .EnumerateFiles("*" + Extension)
                    .OrderBy(x => x.LastWriteTimeUtc)
                    .ToList();

                long total = 0;

                foreach (var file in files)
                {
                    try
                    {
                        total += file.Length;
                    }
                    catch
                    {
                        // file changed while listing it
                    }
                }

                if (total > limit)
                {
                    long target = (long)(limit * 0.9);

                    foreach (var file in files)
                    {
                        if (total <= target)
                            break;

                        long length = 0;

                        try
                        {
                            length = file.Length;
                            file.Delete();
                            total -= length;
                        }
                        catch
                        {
                            // file may be in use by another write
                        }
                    }
                }

                lock (Sync)
                {
                    if (String.Equals(_usageFolder, folder, StringComparison.OrdinalIgnoreCase))
                        _usageBytes = total;
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to trim the thumbnail cache: {ex.Message}");
            }
        }

        /// <summary>Applies a new size limit or folder right after the settings are saved.</summary>
        public static void ApplyLimits()
        {
            ResetUsage();

            if (IsEnabled)
                TrimToLimit();
        }

        /// <summary>Deletes all cached thumbnail files in the current folder.</summary>
        public static void Clear()
        {
            try
            {
                string folder = FolderPath;

                if (Directory.Exists(folder))
                {
                    foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*" + Extension))
                    {
                        try
                        {
                            file.Delete();
                        }
                        catch
                        {
                            // ignore files in use
                        }
                    }
                }

                lock (Sync)
                {
                    _usageFolder = folder;
                    _usageBytes = 0;
                }

                Services.GameMetadataService.OnThumbnailsCleared();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to clear the thumbnail cache: {ex.Message}");
            }
        }

        private static long ComputeUsage(string folder)
        {
            try
            {
                if (!Directory.Exists(folder))
                    return 0;

                long total = 0;

                foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*" + Extension))
                {
                    try
                    {
                        total += file.Length;
                    }
                    catch
                    {
                        // file changed while listing it
                    }
                }

                return total;
            }
            catch
            {
                return 0;
            }
        }
    }
}
