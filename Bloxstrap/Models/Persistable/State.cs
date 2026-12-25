namespace Bloxstrap.Models.Persistable
{
    public class State
    {
        public bool PromptWebView2Install { get; set; } = true;

        public bool ForceReinstall { get; set; } = false;

        public WindowState SettingsWindow { get; set; } = new();

        public WindowState MainWindow { get; set; } = new();

        public string LastPage { get; set; } = "home";

        // User's like (1) or dislike (-1) per experience, keyed by universe id.
        public Dictionary<long, int> Votes { get; set; } = new();

        public DateTime? LastUpdateCheckUtc { get; set; }
    }
}
