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

        public DetailsPage(ExperienceViewModel experience)
        {
            _experience = experience;

            DataContext = experience;

            InitializeComponent();

            Loaded += DetailsPage_Loaded;
        }

        private async void DetailsPage_Loaded(object sender, RoutedEventArgs e)
        {
            if (_detailsLoaded)
                return;

            _detailsLoaded = true;

            _experience.BeginLoadImage();

            if (_experience.UniverseId <= 0)
                return;

            try
            {
                // Refresh live data from Roblox, then update the saved library copy if present.
                GameDetailResponse? details = await RobloxApi.GetGameDetailsAsync(_experience.UniverseId);

                if (details is not null)
                    _experience.ApplyDetails(details);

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

        private void Back_Click(object sender, RoutedEventArgs e) => MainWindow.Current?.GoBack();
    }
}
