namespace Bloxstrap.Services
{
    /// <summary>
    /// Launches Roblox experiences through Rovian's own Corestrap-derived bootstrapper.
    /// Rovian never downloads or installs individual experiences. It only asks the
    /// Roblox client to join a place using the standard roblox:// protocol URI.
    /// </summary>
    public static class ExperienceLauncher
    {
        private const string LOG_IDENT = "ExperienceLauncher";

        public static string BuildLaunchUri(long placeId) => $"roblox://experiences/start?placeId={placeId}";

        /// <summary>
        /// Starts a new Rovian process with the Roblox player launch flags. That process runs the
        /// existing bootstrapper (update, fast flags, mods) and then starts the Roblox client.
        /// Returns false with an error message if the process could not be started.
        /// </summary>
        public static bool Launch(long placeId, bool showBootstrapper, out string? error)
        {
            error = null;

            if (placeId <= 0)
            {
                error = "This experience has no valid place id.";
                return false;
            }

            string uri = BuildLaunchUri(placeId);

            string executable = File.Exists(Paths.Application) ? Paths.Application : Paths.Process;

            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = $"-player \"{uri}\"" + (showBootstrapper ? "" : " -quiet"),
                    WorkingDirectory = Path.GetDirectoryName(executable) ?? "",
                    UseShellExecute = false
                };

                using var process = Process.Start(startInfo);

                if (process is null)
                    throw new InvalidOperationException("The launch process did not start.");

                App.Logger.WriteLine(LOG_IDENT, $"Launched place {placeId} via {executable}");
                return true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to start launch process: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);

                // Fall back to the system protocol handler.
                try
                {
                    Utilities.ShellExecute(uri);
                    App.Logger.WriteLine(LOG_IDENT, $"Launched place {placeId} via protocol handler");
                    return true;
                }
                catch (Exception shellEx)
                {
                    App.Logger.WriteLine(LOG_IDENT, $"Protocol handler fallback failed: {shellEx.Message}");
                    error = "Rovian could not start Roblox. Check that Roblox is installed and try again.";
                    return false;
                }
            }
        }
    }
}
