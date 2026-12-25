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

        /// <summary>
        /// Extracts every valid place id from text that may contain several links or ids.
        /// Several links can be separated by new lines, spaces, commas or semicolons.
        /// </summary>
        public static List<long> ParsePlaceIds(string? input)
        {
            var ids = new List<long>();

            if (String.IsNullOrWhiteSpace(input))
                return ids;

            foreach (string token in Regex.Split(input, @"[\s,;]+"))
            {
                string part = token.Trim().Trim('"', '\'', '<', '>', '(', ')', '[', ']');

                if (part.Length == 0)
                    continue;

                long? placeId = ParsePlaceId(part);

                if (placeId is long value && value > 0 && !ids.Contains(value))
                    ids.Add(value);
            }

            return ids;
        }

        private async void Add_Click(object sender, RoutedEventArgs e)
        {
            await SubmitAsync();
        }

        private async Task SubmitAsync()
        {
            if (_busy)
                return;

            List<long> placeIds = ParsePlaceIds(InputBox.Text);

            if (placeIds.Count == 0)
            {
                ShowStatus("Enter one or more Roblox experience links (roblox.com/games/…) or numeric place IDs.", true);
                return;
            }

            SetBusy(true);

            int added = 0;
            int updated = 0;
            int failed = 0;

            try
            {
                for (int i = 0; i < placeIds.Count; i++)
                {
                    long placeId = placeIds[i];

                    ShowStatus(placeIds.Count > 1 ? $"Adding {i + 1} of {placeIds.Count}…" : "Looking up experience…", false);

                    try
                    {
                        long? universeId = await RobloxApi.ResolveUniverseIdAsync(placeId);

                        if (universeId is null or <= 0)
                        {
                            failed++;
                            continue;
                        }

                        GameDetailResponse? details = await RobloxApi.GetGameDetailsAsync(universeId.Value);

                        if (details is null || String.IsNullOrWhiteSpace(details.Name))
                        {
                            failed++;
                            continue;
                        }

                        bool existed = App.Library.Contains(universeId.Value);

                        var experience = new ExperienceViewModel(details);

                        // Prefer the canonical place id returned by Roblox.
                        if (experience.PlaceId <= 0)
                        {
                            experience = new ExperienceViewModel(new LibraryEntry
                            {
                                UniverseId = universeId.Value,
                                PlaceId = placeId,
                                Name = details.Name,
                                CreatorName = details.Creator?.Name ?? "",
                                Description = details.Description ?? "",
                                Genre = details.Genre ?? ""
                            });
                        }

                        App.Library.AddOrUpdate(experience.ToLibraryEntry());

                        if (existed)
                            updated++;
                        else
                            added++;

                        App.Logger.WriteLine(LOG_IDENT, $"Added '{details.Name}' ({universeId.Value}) to library");
                    }
                    catch (Exception ex)
                    {
                        failed++;
                        App.Logger.WriteLine(LOG_IDENT, $"Failed to add experience for place {placeId}: {ex.Message}");
                        App.Logger.WriteException(LOG_IDENT, ex);
                    }
                }
            }
            finally
            {
                SetBusy(false);
            }

            if (added == 0 && updated == 0)
            {
                ShowStatus("Could not add any experiences. Check the links or IDs and your connection, then try again.", true);
                return;
            }

            var parts = new List<string>();

            if (added > 0)
                parts.Add(added == 1 ? "1 added" : $"{added} added");

            if (updated > 0)
                parts.Add(updated == 1 ? "1 updated" : $"{updated} updated");

            if (failed > 0)
                parts.Add(failed == 1 ? "1 failed" : $"{failed} failed");

            MainWindow.Current?.ShowToast("Library updated", String.Join(", ", parts) + ".");

            DialogResult = true;
            Close();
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
