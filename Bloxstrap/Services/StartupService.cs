using Microsoft.Win32;

namespace Bloxstrap.Services
{
    /// <summary>
    /// Manages the optional "start Rovian with Windows" registry entry for the current user.
    /// </summary>
    public static class StartupService
    {
        private const string LOG_IDENT = "StartupService";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "Rovian";

        public static bool IsEnabled()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
                return key?.GetValue(ValueName) is string value && !String.IsNullOrWhiteSpace(value);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not read startup entry: {ex.Message}");
                return false;
            }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);

                if (key is null)
                    return;

                if (enabled)
                {
                    string executable = File.Exists(Paths.Application) ? Paths.Application : Paths.Process;
                    key.SetValue(ValueName, $"\"{executable}\"");
                    App.Logger.WriteLine(LOG_IDENT, $"Registered startup entry for {executable}");
                }
                else
                {
                    key.DeleteValue(ValueName, false);
                    App.Logger.WriteLine(LOG_IDENT, "Removed startup entry");
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Could not update startup entry: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }
    }
}
