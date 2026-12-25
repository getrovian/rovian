namespace Bloxstrap
{
    public class StaticContent
    {
        // Rovian website base URL. The site source is in the documentation/ folder
        // and GitHub Pages serves it at this address. Every help, news and
        // download link in the app uses it.
        public const string WebsiteBase = "https://getrovian.github.io/rovian/";

        // Rovian API. Launcher update checks ask api.kovano.lat first and use the
        // GitHub releases API as a fallback. The site source is in api-website/
        // (gitignored, deployed separately).
        public const string ApiBase = "https://api.kovano.lat";
        public const string VersionApiURL = ApiBase + "/version.json";
        public const string StatusApiURL = ApiBase + "/status.json";
        public const string AnnouncementsApiURL = ApiBase + "/announcements.json";

        public const string RobloxGroupURL = "https://www.roblox.com/communities";

        public const string DiscordURL = "https://github.com/getrovian/rovian/discussions";

        public const string DownloadURL = WebsiteBase;

        public const string HelpURL = WebsiteBase;

        public const string NewsfeedURL = "";

        public const string NewsURL = WebsiteBase;

        public static bool HasWebsite => !String.IsNullOrWhiteSpace(WebsiteBase);
    }
}
