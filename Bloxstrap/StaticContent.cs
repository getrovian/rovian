namespace Bloxstrap
{
    public class StaticContent
    {
        // Rovian website base URL. It is blank until a Rovian website exists.
        // Set it here (for example "https://rovian.example") and every help and
        // download link in the app will use it.
        public const string WebsiteBase = "";

        public const string RobloxGroupURL = "https://www.roblox.com/communities";

        public const string DiscordURL = "https://github.com/getrovian/rovian/discussions";

        public const string DownloadURL = WebsiteBase;

        public const string HelpURL = WebsiteBase;

        public const string NewsfeedURL = "";

        public const string NewsURL = WebsiteBase;

        public static bool HasWebsite => !String.IsNullOrWhiteSpace(WebsiteBase);
    }
}
