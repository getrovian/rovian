using System.Windows;
using System.Windows.Media;

using Bloxstrap.Services;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// Lets the user add a Roblox experience to the library by link or place ID.
    /// Existing library entries are updated instead of duplicated.
    /// </summary>
    public partial class AddExperienceDialog : Base.WpfUiWindow
    {
        private const string LOG_IDENT = "AddExperienceDialog";

        private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(0xE0, 0x5A, 0x5A));
        private static readonly Brush InfoBrush = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x8A));

        private bool _busy;

        public AddExperienceDialog()
        {
            InitializeComponent();

            Loaded += (_, _) => InputBox.Focus();
        }

        /// <summary>
        /// Extracts a Roblox place id from a numeric ID, a roblox.com games link or a roblox:// URI.
        /// Returns null when no valid id is found.
        /// </summary>
        public static long? ParsePlaceId(string? input)
        {
            if (String.IsNullOrWhiteSpace(input))
                return null;

            input = input.Trim();

            if (!input.Contains("://", StringComparison.Ordinal) && input.Contains("roblox.com", StringComparison.OrdinalIgnoreCase))
                input = "https://" + input;

            string? candidate = null;

            if (Regex.IsMatch(input, @"^\d{1,19}$"))
            {
                candidate = input;
            }
            else if (Uri.TryCreate(input, UriKind.Absolute, out Uri? uri))
            {
                if (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
                {
                    // Only accept links on roblox.com and its subdomains.
                    string host = uri.Host.ToLowerInvariant();

                    if (host == "roblox.com" || host.EndsWith(".roblox.com", StringComparison.Ordinal))
                    {
                        Match match = Regex.Match(uri.AbsolutePath, @"^/games/(\d+)", RegexOptions.IgnoreCase);

                        if (!match.Success)
                            match = Regex.Match(uri.PathAndQuery, @"[?&]placeId=(\d+)", RegexOptions.IgnoreCase);

                        if (match.Success)
                            candidate = match.Groups[1].Value;
                    }
                }
                else if (uri.Scheme == "roblox")
                {
                    Match match = Regex.Match(uri.OriginalString, @"[?&]?placeId=(\d+)", RegexOptions.IgnoreCase);

                    if (match.Success)
                        candidate = match.Groups[1].Value;
                }
            }

            if (candidate is null || !long.TryParse(candidate, NumberStyles.None, CultureInfo.InvariantCulture, out long placeId) || placeId <= 0)
                return null;

            return placeId;
        }

        private async void Add_Click(object sender, RoutedEventArgs e)
        {
            await SubmitAsync();
        }

        private async Task SubmitAsync()
        {
            if (_busy)
                return;

            long? placeId = ParsePlaceId(InputBox.Text);

            if (placeId is null or <= 0)
            {
                ShowStatus("Enter a Roblox experience link (roblox.com/games/…) or a numeric place ID.", true);
                return;
            }

            SetBusy(true);

            try
            {
                ShowStatus("Looking up experience…", false);

                long? universeId = await RobloxApi.ResolveUniverseIdAsync(placeId.Value);

                if (universeId is null or <= 0)
                {
                    ShowStatus("Roblox did not recognise that ID. Check the link or place ID and try again.", true);
                    return;
                }

                GameDetailResponse? details = await RobloxApi.GetGameDetailsAsync(universeId.Value);

                if (details is null || String.IsNullOrWhiteSpace(details.Name))
                {
                    ShowStatus("Could not load that experience from Roblox. Check your connection and try again.", true);
                    return;
                }

                var experience = new ExperienceViewModel(details);

                // Prefer the canonical place id returned by Roblox.
                if (experience.PlaceId <= 0)
                    experience = new ExperienceViewModel(new LibraryEntry
                    {
                        UniverseId = universeId.Value,
                        PlaceId = placeId.Value,
                        Name = details.Name,
                        CreatorName = details.Creator?.Name ?? "",
                        Description = details.Description ?? "",
                        Genre = details.Genre ?? ""
                    });

                App.Library.AddOrUpdate(experience.ToLibraryEntry());

                App.Logger.WriteLine(LOG_IDENT, $"Added '{details.Name}' ({universeId.Value}) to library");

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to add experience: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                ShowStatus("Something went wrong while adding the experience. Try again.", true);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void ShowStatus(string text, bool isError)
        {
            StatusText.Text = text;
            StatusText.Foreground = isError ? ErrorBrush : InfoBrush;
            StatusText.Visibility = Visibility.Visible;
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            AddButton.IsEnabled = !busy;
            InputBox.IsEnabled = !busy;
            AddButton.Content = busy ? "Adding…" : "Add to library";
        }

        private void Cancel_Click(object sender, RoutedEventArgs e) => Close();
    }
}
