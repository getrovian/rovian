namespace Bloxstrap
{
    public class StaticContent
    {
        // Rovian website base URL. The site source is in the documentation/ folder
        // and GitHub Pages serves it at this address. Every help, news and
        // download link in the app uses it.
        public const string WebsiteBase = "https://getrovian.github.io/rovian/";

        public const string RobloxGroupURL = "https://www.roblox.com/communities";

        public const string DiscordURL = "https://github.com/getrovian/rovian/discussions";

        public const string DownloadURL = WebsiteBase;

        public const string HelpURL = WebsiteBase;

        public const string NewsfeedURL = "";

        public const string NewsURL = WebsiteBase;

        public static bool HasWebsite => !String.IsNullOrWhiteSpace(WebsiteBase);
    }
}
