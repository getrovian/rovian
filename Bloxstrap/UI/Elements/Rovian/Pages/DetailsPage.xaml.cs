using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Models.APIs.Roblox;
using Bloxstrap.Services;
using Bloxstrap.UI.ViewModels.Rovian;

namespace Bloxstrap.UI.Elements.Rovian.Pages
{
    public partial class DetailsPage : UserControl
    {
        private const string LOG_IDENT = "DetailsPage";

        private readonly ExperienceViewModel _experience;
        private bool _detailsLoaded;
        private bool _viewActive;

        public DetailsPage(ExperienceViewModel experience)
        {
            _experience = experience;

            DataContext = experience;

            InitializeComponent();

            Loaded += DetailsPage_Loaded;
            Unloaded += DetailsPage_Unloaded;
        }

        private async void DetailsPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadTags();
            LoadNotes();

            if (!_viewActive)
            {
                _viewActive = true;
                _experience.OnViewActivated();
            }

            if (_detailsLoaded)
                return;

            _detailsLoaded = true;

            if (_experience.UniverseId <= 0)
                return;

            try
            {
                // Refresh live data from Roblox, then update the saved library copy if present.
                // In Offline mode these calls return the values saved in RovianCache.json.
                GameDetailResponse? details = await RobloxApi.GetGameDetailsAsync(_experience.UniverseId);

                if (details is not null)
                    _experience.ApplyDetails(details);

                var votes = await RobloxApi.GetGameVotesAsync(new[] { _experience.UniverseId });

                if (votes.TryGetValue(_experience.UniverseId, out var vote))
                    _experience.ApplyVotes(vote.UpVotes, vote.DownVotes);

                await ExperienceViewModel.EnrichImagesAsync(new[] { _experience });

                if (App.Library.Contains(_experience.UniverseId))
                    App.Library.AddOrUpdate(_experience.ToLibraryEntry());
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to refresh details: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void DetailsPage_Unloaded(object sender, RoutedEventArgs e)
        {
            if (!_viewActive)
                return;

            _viewActive = false;
            _experience.OnViewDeactivated();
        }

        private void LoadTags()
        {
            var entry = App.Library.Find(_experience.UniverseId);
            _experience.SetTags(entry?.Tags ?? _experience.Tags);
            TagsBox.Text = String.Join(", ", _experience.Tags);
        }

        private void SaveTags_Click(object sender, RoutedEventArgs e)
        {
            if (!App.Library.Contains(_experience.UniverseId))
            {
                MainWindow.Current?.ShowToast("Not in library", "Add this experience to your library first.");
                return;
            }

            try
            {
                string[] parts = (TagsBox.Text ?? "")
                    .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(tag => tag.Trim())
                    .Where(tag => tag.Length > 0)
                    .ToArray();

                bool limited = parts.Length > 8;
                App.Library.SetTags(_experience.UniverseId, parts);

                var entry = App.Library.Find(_experience.UniverseId);
                _experience.SetTags(entry?.Tags ?? new List<string>());
                TagsBox.Text = String.Join(", ", _experience.Tags);

                var saved = entry?.Tags?.Count ?? 0;
                string what = saved == 1 ? "1 tag" : $"{saved} tags";
                MainWindow.Current?.ShowToast("Tags saved", limited ? $"Saved {what}. Up to 8 tags are kept." : $"Saved {what}.");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to save tags: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not save tags");
            }
        }

        private void LoadNotes()
        {
            var entry = App.Library.Find(_experience.UniverseId);
            _experience.SetNotes(entry?.Notes ?? _experience.Notes);
            NotesBox.Text = _experience.Notes;
        }

        private void SaveNotes_Click(object sender, RoutedEventArgs e)
        {
            if (!App.Library.Contains(_experience.UniverseId))
            {
                MainWindow.Current?.ShowToast("Not in library", "Add this experience to your library first.");
                return;
            }

            try
            {
                bool limited = (NotesBox.Text ?? "").Trim().Length > 500;
                App.Library.SetNotes(_experience.UniverseId, NotesBox.Text);

                var entry = App.Library.Find(_experience.UniverseId);
                _experience.SetNotes(entry?.Notes ?? "");
                NotesBox.Text = _experience.Notes;

                MainWindow.Current?.ShowToast("Notes saved", limited ? "Notes are limited to 500 characters." : "");
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to save notes: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
                MainWindow.Current?.ShowToast("Could not save notes");
            }
        }

        private void CopyLink_Click(object sender, RoutedEventArgs e)
        {
            if (_experience.PlaceId <= 0)
            {
                MainWindow.Current?.ShowToast("No link available", "This experience has no place ID yet.");
                return;
            }

            string url = $"https://www.roblox.com/games/{_experience.PlaceId}";

            try
            {
                Clipboard.SetText(url);
                MainWindow.Current?.ShowToast("Link copied", url);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to copy link: {ex.Message}");
                MainWindow.Current?.ShowToast("Could not copy link");
            }
        }

        private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Current?.GoBack();
    }
}
