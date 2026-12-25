using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;

using Bloxstrap.Services;

namespace Bloxstrap.UI.Elements.Rovian
{
    /// <summary>
    /// "Optional features" section of the Rovian settings page.
    /// Each toggle is saved immediately to OptionalFeatures.json.
    /// </summary>
    public partial class OptionalFeaturesSection : UserControl, INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public OptionalFeaturesSection()
        {
            DataContext = this;
            InitializeComponent();
        }

        public bool RememberLibraryFilters
        {
            get => OptionalFeatures.RememberLibraryFilters;
            set
            {
                if (OptionalFeatures.RememberLibraryFilters == value)
                    return;

                OptionalFeatures.RememberLibraryFilters = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RememberLibraryFilters)));
            }
        }

        public bool DoubleClickToPlay
        {
            get => OptionalFeatures.DoubleClickToPlay;
            set
            {
                if (OptionalFeatures.DoubleClickToPlay == value)
                    return;

                OptionalFeatures.DoubleClickToPlay = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DoubleClickToPlay)));
            }
        }

        public bool RememberRecentSearches
        {
            get => OptionalFeatures.RememberRecentSearches;
            set
            {
                if (OptionalFeatures.RememberRecentSearches == value)
                    return;

                OptionalFeatures.RememberRecentSearches = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(RememberRecentSearches)));
            }
        }

        private void ClearRecentSearches_Click(object sender, RoutedEventArgs e)
        {
            OptionalFeatures.ClearRecentSearches();
            MainWindow.Current?.ShowToast("Recent searches cleared", "Saved searches were removed from this PC.");
        }
    }
}
