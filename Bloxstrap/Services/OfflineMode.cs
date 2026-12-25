namespace Bloxstrap.Services
{
    /// <summary>
    /// Offline mode switch. When it is on Rovian does not contact Roblox or GitHub:
    /// pages use the saved cache and cached thumbnail files instead, and the
    /// background metadata updater stops.
    /// </summary>
    public static class OfflineMode
    {
        public static bool IsEnabled
        {
            get
            {
                try
                {
                    return App.Settings.Prop.OfflineMode;
                }
                catch
                {
                    return false;
                }
            }
        }
    }
}
