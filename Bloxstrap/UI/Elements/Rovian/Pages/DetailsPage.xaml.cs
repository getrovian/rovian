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
