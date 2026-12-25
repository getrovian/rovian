using Bloxstrap.AppData;
using System.ComponentModel;

namespace Bloxstrap
{
    static class Utilities
    {
        public static void ShellExecute(string website)
        {
            if (String.IsNullOrWhiteSpace(website))
                return;

            try
            {
                Process.Start(new ProcessStartInfo 
                { 
                    FileName = website, 
                    UseShellExecute = true 
                });
            }
            catch (Win32Exception ex)
            {
                // lmfao

                if (ex.NativeErrorCode != (int)ErrorCode.CO_E_APPNOTFOUND)
                    throw;

                Process.Start(new ProcessStartInfo
                {
                    FileName = "rundll32.exe",
                    Arguments = $"shell32,OpenAs_RunDLL {website}"
                });
            }
        }

        private static readonly string[] TrustedGitHubDownloadHosts =
        {
            "github.com",
            "api.github.com",
            "objects.githubusercontent.com",
            "release-assets.githubusercontent.com"
        };

        /// <summary>True for an HTTPS download link on a GitHub host.</summary>
        public static bool IsTrustedGitHubDownloadUrl(string? url)
        {
            if (String.IsNullOrWhiteSpace(url))
                return false;

            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps)
                return false;

            return TrustedGitHubDownloadHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);
        }

        public static Version GetVersionFromString(string version)
        {
            version = version.Trim();

            if (version.StartsWith('v') || version.StartsWith('V'))
                version = version[1..];

            int idx = version.IndexOf('+'); // commit info
            if (idx != -1)
                version = version[..idx];

            int dashIdx = version.IndexOf('-'); // prerelease label, e.g. 2.14.0-alpha
            if (dashIdx != -1)
                version = version[..dashIdx];

            return new Version(version);
        }

        private static string GetPrereleaseFromString(string version)
        {
            version = version.Trim();

            if (version.StartsWith('v') || version.StartsWith('V'))
                version = version[1..];

            int plusIdx = version.IndexOf('+');
            if (plusIdx != -1)
                version = version[..plusIdx];

            int dashIdx = version.IndexOf('-');
            return dashIdx == -1 ? "" : version[(dashIdx + 1)..];
        }

        // SemVer 2.0 precedence for prerelease labels: alpha < alpha.1 < alpha.beta < beta < rc < release.
        private static VersionComparison ComparePrerelease(string pre1, string pre2)
        {
            if (pre1.Length == 0 && pre2.Length == 0)
                return VersionComparison.Equal;

            if (pre1.Length == 0)
                return VersionComparison.GreaterThan;

            if (pre2.Length == 0)
                return VersionComparison.LessThan;

            string[] ids1 = pre1.Split('.');
            string[] ids2 = pre2.Split('.');
            int count = Math.Max(ids1.Length, ids2.Length);

            for (int i = 0; i < count; i++)
            {
                if (i >= ids1.Length)
                    return VersionComparison.LessThan;

                if (i >= ids2.Length)
                    return VersionComparison.GreaterThan;

                bool num1 = Int64.TryParse(ids1[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long val1);
                bool num2 = Int64.TryParse(ids2[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long val2);

                if (num1 && num2)
                {
                    if (val1 != val2)
                        return val1 < val2 ? VersionComparison.LessThan : VersionComparison.GreaterThan;
                }
                else if (num1)
                {
                    return VersionComparison.LessThan;
                }
                else if (num2)
                {
                    return VersionComparison.GreaterThan;
                }
                else
                {
                    int cmp = StringComparer.Ordinal.Compare(ids1[i], ids2[i]);
                    if (cmp != 0)
                        return cmp < 0 ? VersionComparison.LessThan : VersionComparison.GreaterThan;
                }
            }

            return VersionComparison.Equal;
        }

        /// <summary>
        /// Compares two version strings, supporting prerelease labels like 2.14.0-alpha.
        /// </summary>
        /// <param name="versionStr1"></param>
        /// <param name="versionStr2"></param>
        /// <returns>
        /// Result of System.Version.CompareTo, with SemVer prerelease precedence when the numeric parts are equal <br />
        /// -1: version1 &lt; version2 <br />
        ///  0: version1 == version2 <br />
        ///  1: version1 &gt; version2
        /// </returns>
        public static VersionComparison CompareVersions(string versionStr1, string versionStr2)
        {
            try
            {
                var version1 = GetVersionFromString(versionStr1);
                var version2 = GetVersionFromString(versionStr2);

                var comparison = (VersionComparison)version1.CompareTo(version2);

                if (comparison != VersionComparison.Equal)
                    return comparison;

                return ComparePrerelease(GetPrereleaseFromString(versionStr1), GetPrereleaseFromString(versionStr2));
            }
            catch (Exception)
            {
                // temporary diagnostic log for the issue described here:
                // https://github.com/bloxstraplabs/bloxstrap/issues/3193
                // the problem is that this happens only on upgrade, so my only hope of catching this is bug reports following the next release

                App.Logger.WriteLine("Utilities::CompareVersions", "An exception occurred when comparing versions");
                App.Logger.WriteLine("Utilities::CompareVersions", $"versionStr1={versionStr1} versionStr2={versionStr2}");

                throw;
            }
        }

        /// <summary>
        /// Parses the input version string and prints if fails
        /// </summary>
        public static Version? ParseVersionSafe(string versionStr)
        {
            const string LOG_IDENT = "Utilities::ParseVersionSafe";

            if (!Version.TryParse(versionStr, out Version? version))
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to convert {versionStr} to a valid Version type.");
                return version;
            }

            return version;
        }

        public static string GetRobloxVersionStr(IAppData data)
        {
            string playerLocation = data.ExecutablePath;

            if (!File.Exists(playerLocation))
                return "";

            FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(playerLocation);

            if (versionInfo.ProductVersion is null)
                return "";

            return versionInfo.ProductVersion.Replace(", ", ".");
        }

        public static string GetRobloxVersionStr(bool studio)
        {
            IAppData data = studio ? new RobloxStudioData() : new RobloxPlayerData();

            return GetRobloxVersionStr(data);
        }

        public static Version? GetRobloxVersion(IAppData data)
        {
            string str = GetRobloxVersionStr(data);
            return ParseVersionSafe(str);
        }

        public static Process[] GetProcessesSafe()
        {
            const string LOG_IDENT = "Utilities::GetProcessesSafe";

            try
            {
                return Process.GetProcesses();
            }
            catch (ArithmeticException ex) // thanks microsoft
            {
                App.Logger.WriteLine(LOG_IDENT, $"Unable to fetch processes!");
                App.Logger.WriteException(LOG_IDENT, ex);
                return Array.Empty<Process>(); // can we retry?
            }
        }

        public static bool DoesMutexExist(string name)
        {
            try
            {
                Mutex.OpenExisting(name).Close();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void KillBackgroundUpdater()
        {
            using EventWaitHandle handle = new EventWaitHandle(false, EventResetMode.AutoReset, "Bloxstrap-BackgroundUpdaterKillEvent");
            handle.Set();
        }
    }
}
