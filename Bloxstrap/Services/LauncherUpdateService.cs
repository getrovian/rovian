using System.Security.Cryptography;

namespace Bloxstrap.Services
{
    /// <summary>
    /// Checks, downloads, verifies and starts a new Rovian build for the in-app update button.
    /// </summary>
    public static class LauncherUpdateService
    {
        private const string LOG_IDENT = "LauncherUpdateService";

        public class UpdateResult
        {
            public bool Success { get; set; }
            public bool Started { get; set; }
            public string Message { get; set; } = "";
            public GithubRelease? Release { get; set; }
        }

        public static string NormalizeChannel(string? channel) => App.GetUpdateChannelLabel(channel);

        public static async Task<UpdateResult> UpdateAsync(string? channel, IProgress<string>? progress = null, bool allowSameVersion = false)
        {
            if (OfflineMode.IsEnabled)
                return new UpdateResult { Message = "Offline mode is on. Turn it off to update Rovian." };

            string channelName = NormalizeChannel(channel);
            progress?.Report("Checking for updates...");

            GithubRelease? release;

            try
            {
                release = await App.GetLatestRelease(channelName);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not check for updates: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return new UpdateResult { Message = "Could not get update information from api.kovano.lat or GitHub. Try again later." };
            }

            if (release is null || String.IsNullOrWhiteSpace(release.TagName) || release.Assets is null || release.Assets.Count == 0)
                return new UpdateResult { Message = "Could not get update information from api.kovano.lat or GitHub. Try again later." };

            if (!allowSameVersion && Utilities.CompareVersions(release.TagName, App.Version) != VersionComparison.GreaterThan)
                return new UpdateResult { Success = true, Release = release, Message = $"You have the latest version ({App.Version})." };

            var asset = release.Assets.FirstOrDefault(a => a.Name == "Rovian.exe")
                ?? release.Assets.FirstOrDefault(a => a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));

            if (asset is null)
                return new UpdateResult { Release = release, Message = "The latest release has no .exe file." };

            string assetName = asset.Name ?? "";

            if (String.IsNullOrWhiteSpace(assetName)
                || assetName != Path.GetFileName(assetName)
                || assetName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !assetName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                return new UpdateResult { Release = release, Message = "The update asset has an invalid name." };
            }

            if (!Utilities.IsTrustedGitHubDownloadUrl(asset.BrowserDownloadUrl))
                return new UpdateResult { Release = release, Message = "The update download link is not a trusted GitHub link." };

            try
            {
                Directory.CreateDirectory(Paths.TempUpdates);

                string downloadLocation = Path.Combine(Paths.TempUpdates, assetName);
                string partialLocation = downloadLocation + ".part";

                progress?.Report($"Downloading Rovian {release.TagName}...");

                App.Logger.WriteLine(LOG_IDENT, $"Downloading {release.TagName} from {asset.BrowserDownloadUrl}");

                using (var response = await App.HttpClient.GetAsync(asset.BrowserDownloadUrl, HttpCompletionOption.ResponseHeadersRead))
                {
                    response.EnsureSuccessStatusCode();

                    await using var input = await response.Content.ReadAsStreamAsync();
                    await using var output = new FileStream(partialLocation, FileMode.Create, FileAccess.Write, FileShare.None);

                    byte[] buffer = new byte[81920];
                    long total = 0;
                    long expected = response.Content.Headers.ContentLength ?? asset.Size;
                    int read;

                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length)) > 0)
                    {
                        await output.WriteAsync(buffer, 0, read);
                        total += read;

                        if (expected > 0)
                            progress?.Report($"Downloading Rovian {release.TagName}... {Math.Min(100, (int)(total * 100 / expected))}%");
                    }
                }

                if (File.Exists(downloadLocation))
                    File.Delete(downloadLocation);

                File.Move(partialLocation, downloadLocation);

                progress?.Report("Checking the downloaded file...");

                if (!VerifyUpdateFile(downloadLocation, asset, out string verifyError))
                {
                    try { File.Delete(downloadLocation); } catch { }

                    App.Logger.WriteLine(LOG_IDENT, $"Update file failed verification: {verifyError}");
                    return new UpdateResult { Release = release, Message = "The downloaded update failed the integrity check." };
                }

                progress?.Report($"Starting Rovian {release.TagName}...");

                var startInfo = new ProcessStartInfo
                {
                    FileName = downloadLocation,
                    UseShellExecute = false
                };

                startInfo.ArgumentList.Add("-upgrade");

                Process.Start(startInfo);

                App.Logger.WriteLine(LOG_IDENT, $"Started {downloadLocation} with -upgrade");

                return new UpdateResult
                {
                    Success = true,
                    Started = true,
                    Release = release,
                    Message = $"Rovian {release.TagName} is ready. Restarting..."
                };
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not download update: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                return new UpdateResult { Release = release, Message = "Could not download the update. Check your connection and try again." };
            }
        }

        private static bool VerifyUpdateFile(string path, GithubReleaseAsset asset, out string error)
        {
            error = "";

            var fileInfo = new FileInfo(path);

            if (!fileInfo.Exists || fileInfo.Length <= 0)
            {
                error = "missing or empty file";
                return false;
            }

            if (asset.Size > 0 && fileInfo.Length != asset.Size)
            {
                error = $"size mismatch ({fileInfo.Length} != {asset.Size})";
                return false;
            }

            string? digest = asset.Digest;

            if (String.IsNullOrWhiteSpace(digest))
                return true;

            if (!digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            {
                error = "unsupported digest";
                return false;
            }

            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(path);

            string actual = Convert.ToHexString(sha256.ComputeHash(stream));
            string expected = digest["sha256:".Length..].Trim();

            if (!String.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                error = "SHA-256 mismatch";
                return false;
            }

            return true;
        }
    }
}
