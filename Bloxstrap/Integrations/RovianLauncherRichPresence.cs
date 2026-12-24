using System.Diagnostics;

using DiscordRPC;

namespace Bloxstrap.Integrations
{
    /// <summary>
    /// Shows the Rovian launcher on Discord while the launcher window is open.
    /// When Roblox is running, the game presence from the watcher process takes over.
    /// Needs a Discord application ID in the settings. Without one, the presence is off.
    /// </summary>
    public sealed class RovianLauncherRichPresence : IDisposable
    {
        private const string LOG_IDENT = "RovianLauncherRichPresence";
        private const string STATE_TEXT = "Rovian launcher";
        private const int MaxLength = 128;

        private readonly DiscordRpcClient? _client;
        private readonly CancellationTokenSource _cts = new();
        private readonly object _sync = new();

        private string _details = "Using Rovian";
        private bool _shown;
        private bool _disposed;

        public bool IsActive => _client is not null;

        public RovianLauncherRichPresence()
        {
            string appId = (App.Settings.Prop.DiscordAppId ?? "").Trim();

            if (!App.Settings.Prop.UseDiscordRichPresence || !App.Settings.Prop.UseLauncherPresence)
                return;

            if (String.IsNullOrEmpty(appId) || !ulong.TryParse(appId, out _))
            {
                App.Logger.WriteLine(LOG_IDENT, "Discord application ID is empty or not valid, launcher presence is off");
                return;
            }

            try
            {
                var client = new DiscordRpcClient(appId);

                client.OnReady += (_, e) =>
                    App.Logger.WriteLine(LOG_IDENT, $"Connected to Discord as {e.User} ({e.User.ID})");

                client.OnError += (_, e) =>
                    App.Logger.WriteLine(LOG_IDENT, $"Discord RPC error: {e.Message}");

                client.OnClose += (_, e) =>
                    App.Logger.WriteLine(LOG_IDENT, $"Lost connection to Discord RPC - {e.Reason} ({e.Code})");

                client.Initialize();

                _client = client;

                _ = Task.Run(LoopAsync);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not start launcher presence: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        /// <summary>Sets the first presence line, for example "Browsing Library".</summary>
        public void SetDetails(string details)
        {
            if (String.IsNullOrWhiteSpace(details))
                return;

            if (details.Length > MaxLength)
                details = details[..MaxLength];

            lock (_sync)
                _details = details;

            Update();
        }

        private async Task LoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                Update();

                try
                {
                    await Task.Delay(5000, _cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }

        private static bool IsRobloxRunning()
        {
            try
            {
                return Process.GetProcessesByName("RobloxPlayerBeta").Length > 0;
            }
            catch
            {
                return false;
            }
        }

        private void Update()
        {
            if (_client is null || _disposed)
                return;

            try
            {
                // Do not fight with the game presence from the watcher process.
                if (IsRobloxRunning())
                {
                    if (_shown)
                    {
                        _shown = false;
                        _client.ClearPresence();
                    }

                    return;
                }

                string details;

                lock (_sync)
                    details = _details;

                _client.SetPresence(new DiscordRPC.RichPresence
                {
                    Details = details,
                    State = STATE_TEXT
                });

                _shown = true;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not update launcher presence: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            _cts.Cancel();

            try
            {
                _client?.ClearPresence();
                _client?.Dispose();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not clean up launcher presence: {ex.Message}");
            }

            _cts.Dispose();
        }
    }
}
