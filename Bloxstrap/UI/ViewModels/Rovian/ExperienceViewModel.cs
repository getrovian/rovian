using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Threading;

using CommunityToolkit.Mvvm.Input;

using Bloxstrap.Services;
using Bloxstrap.UI.Elements.Rovian;
using Bloxstrap.UI.Utility;

namespace Bloxstrap.UI.ViewModels.Rovian
{
    /// <summary>
    /// Shared view model used for every experience card and for the details page.
    /// It is created from a library entry, a discovery result or a Roblox game detail response.
    /// </summary>
    public class ExperienceViewModel : INotifyPropertyChanged
    {
        private const string LOG_IDENT = "ExperienceViewModel";

        private ImageSource? _image;
        private int _imageVersion;
        private bool _imageRequested;

        public event PropertyChangedEventHandler? PropertyChanged;

        public long UniverseId { get; private set; }
        public long PlaceId { get; private set; }
        public string Name { get; private set; } = "";
        public string CreatorName { get; private set; } = "";
        public string Description { get; private set; } = "";
        public string Genre { get; private set; } = "";
        public long PlayerCount { get; private set; }
        public long Visits { get; private set; }
        public int MaxPlayers { get; private set; }
        public long FavoritedCount { get; private set; }
        public long UpVotes { get; private set; }
        public long DownVotes { get; private set; }
        public bool IsSponsored { get; private set; }
        public string IconUrl { get; private set; } = "";
        public string ThumbnailUrl { get; private set; } = "";
        public DateTime? LastPlayedAt { get; private set; }
        public int PlayCount { get; private set; }

        public IRelayCommand PlayCommand { get; }
        public IRelayCommand DetailsCommand { get; }
        public IRelayCommand ToggleFavoriteCommand { get; }
        public IRelayCommand AddToLibraryCommand { get; }
        public IRelayCommand RemoveCommand { get; }
        public IRelayCommand OpenRobloxPageCommand { get; }

        public ExperienceViewModel(LibraryEntry entry)
        {
            UniverseId = entry.UniverseId;
            PlaceId = entry.PlaceId;
            Name = entry.Name;
            CreatorName = entry.CreatorName;
            Description = entry.Description;
            Genre = entry.Genre;
            IconUrl = entry.IconUrl ?? "";
            ThumbnailUrl = entry.ThumbnailUrl ?? "";
            UpVotes = entry.UpVotes;
            DownVotes = entry.DownVotes;
            LastPlayedAt = entry.LastPlayedAt;
            PlayCount = entry.PlayCount;

            PlayCommand = new RelayCommand(Play);
            DetailsCommand = new RelayCommand(() => MainWindow.Current?.OpenDetails(this));
            ToggleFavoriteCommand = new RelayCommand(ToggleFavorite);
            AddToLibraryCommand = new RelayCommand(AddToLibrary);
            RemoveCommand = new RelayCommand(RemoveFromLibrary);
            OpenRobloxPageCommand = new RelayCommand(OpenRobloxPage);
        }

        public ExperienceViewModel(DiscoveryExperience item) : this(new LibraryEntry
        {
            UniverseId = item.UniverseId,
            PlaceId = item.PlaceId,
            Name = item.Name,
            CreatorName = item.CreatorName,
            Description = item.Description,
            Genre = item.Genre ?? ""
        })
        {
            PlayerCount = item.PlayerCount;
            Visits = item.Visits;
            UpVotes = item.UpVotes;
            DownVotes = item.DownVotes;
            IsSponsored = item.IsSponsored;
        }

        public ExperienceViewModel(GameDetailResponse details) : this(new LibraryEntry
        {
            UniverseId = details.Id,
            PlaceId = details.RootPlaceId,
            Name = details.Name ?? "",
            CreatorName = details.Creator?.Name ?? "",
            Description = details.Description ?? "",
            Genre = details.Genre ?? ""
        })
        {
            ApplyDetails(details);
        }

        #region Display properties

        public ImageSource? Image
        {
            get => _image;
            private set
            {
                _image = value;
                OnPropertyChanged(nameof(Image));
                OnPropertyChanged(nameof(HasImage));
            }
        }

        public bool HasImage => _image is not null;

        public bool IsInLibrary => App.Library.Contains(UniverseId);

        public bool IsFavorite => App.Library.IsFavorite(UniverseId);

        public bool HasLastPlayed => !String.IsNullOrEmpty(LastPlayedText);

        public string SubtitleText
        {
            get
            {
                var parts = new List<string>();

                if (!String.IsNullOrWhiteSpace(CreatorName))
                    parts.Add(CreatorName);

                if (PlayerCount > 0)
                    parts.Add($"{FormatCount(PlayerCount)} playing");

                if (parts.Count == 0 && !String.IsNullOrWhiteSpace(Genre) && Genre != "All")
                    parts.Add(Genre);

                if (parts.Count == 0)
                    parts.Add("Roblox experience");

                return String.Join(" · ", parts);
            }
        }

        public string LastPlayedText
        {
            get
            {
                if (LastPlayedAt is null)
                    return "";

                TimeSpan delta = DateTime.UtcNow - LastPlayedAt.Value;

                if (delta < TimeSpan.Zero)
                    delta = TimeSpan.Zero;

                if (delta.TotalMinutes < 1)
                    return "Played just now";

                if (delta.TotalMinutes < 60)
                    return $"Played {(int)delta.TotalMinutes}m ago";

                if (delta.TotalHours < 24)
                    return $"Played {(int)delta.TotalHours}h ago";

                if (delta.TotalDays < 7)
                    return $"Played {(int)delta.TotalDays}d ago";

                return $"Played {LastPlayedAt.Value.ToLocalTime():MMM d, yyyy}";
            }
        }

        public string PlayingText => PlayerCount > 0 ? FormatCount(PlayerCount) : "—";
        public string VisitsText => Visits > 0 ? FormatCount(Visits) : "—";
        public string GenreText => !String.IsNullOrWhiteSpace(Genre) && Genre != "All" ? Genre : "—";
        public string MaxPlayersText => MaxPlayers > 0 ? MaxPlayers.ToString() : "—";
        public string FavoritedText => FavoritedCount > 0 ? FormatCount(FavoritedCount) : "—";
        public string ExperienceIdText => PlaceId > 0 ? PlaceId.ToString() : UniverseId.ToString();

        public string VotesText
        {
            get
            {
                long total = UpVotes + DownVotes;

                if (total <= 0)
                    return "—";

                int percent = (int)Math.Round(100.0 * UpVotes / total);
                return $"{percent}% ({FormatCount(total)})";
            }
        }

        public string FavoriteButtonText => IsFavorite ? "Remove favorite" : "Add to favorites";
        public string LibraryButtonText => IsInLibrary ? "Remove from library" : "Add to library";
        public string DescriptionText => String.IsNullOrWhiteSpace(Description) ? "No description was provided for this experience." : Description;

        public static string FormatCount(long value)
        {
            if (value >= 1_000_000_000)
                return (value / 1_000_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "B";

            if (value >= 1_000_000)
                return (value / 1_000_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "M";

            if (value >= 1_000)
                return (value / 1_000.0).ToString("0.#", CultureInfo.InvariantCulture) + "K";

            return value.ToString(CultureInfo.InvariantCulture);
        }

        #endregion

        #region Updates

        public LibraryEntry ToLibraryEntry() => new()
        {
            UniverseId = UniverseId,
            PlaceId = PlaceId,
            Name = Name,
            CreatorName = CreatorName,
            Description = Description,
            IconUrl = IconUrl,
            ThumbnailUrl = ThumbnailUrl,
            Genre = Genre,
            UpVotes = UpVotes,
            DownVotes = DownVotes,
            LastPlayedAt = LastPlayedAt,
            PlayCount = PlayCount
        };

        public void ApplyDetails(GameDetailResponse details)
        {
            if (details is null)
                return;

            if (details.Id > 0)
                UniverseId = details.Id;

            if (details.RootPlaceId > 0)
                PlaceId = details.RootPlaceId;

            if (!String.IsNullOrWhiteSpace(details.Name))
                Name = details.Name;

            if (!String.IsNullOrWhiteSpace(details.Creator?.Name))
                CreatorName = details.Creator.Name;

            if (details.Description is not null)
                Description = details.Description;

            if (!String.IsNullOrWhiteSpace(details.Genre))
                Genre = details.Genre;

            PlayerCount = details.Playing;
            Visits = details.Visits;
            MaxPlayers = details.MaxPlayers;
            FavoritedCount = details.FavoritedCount;

            OnPropertyChanged(String.Empty);
        }

        public void SetThumbnailUrl(string? url)
        {
            if (!RobloxApi.IsHttpUrl(url) || ThumbnailUrl == url)
                return;

            ThumbnailUrl = url!;
            _imageRequested = false;
        }

        public void SetIconUrl(string? url)
        {
            if (!RobloxApi.IsHttpUrl(url))
                return;

            IconUrl = url!;
            _imageRequested = false;
        }

        #endregion

        #region Images

        /// <summary>
        /// Fetches missing thumbnails/icons for a list of items and starts loading their images.
        /// Never throws; items simply keep the placeholder when data is unavailable.
        /// </summary>
        public static async Task EnrichImagesAsync(IEnumerable<ExperienceViewModel> items, CancellationToken token = default)
        {
            var list = items.ToList();

            if (list.Count == 0)
                return;

            try
            {
                var needThumbnail = list.Where(x => String.IsNullOrEmpty(x.ThumbnailUrl) && x.UniverseId > 0).ToList();

                if (needThumbnail.Count > 0)
                {
                    var thumbnails = await RobloxApi.GetGameThumbnailsAsync(needThumbnail.Select(x => x.UniverseId), token);

                    foreach (var item in needThumbnail)
                    {
                        if (thumbnails.TryGetValue(item.UniverseId, out var url))
                            item.SetThumbnailUrl(url);
                    }
                }

                var needIcon = list.Where(x => String.IsNullOrEmpty(x.IconUrl) && x.UniverseId > 0).ToList();

                if (needIcon.Count > 0)
                {
                    var icons = await RobloxApi.GetGameIconsAsync(needIcon.Select(x => x.UniverseId), token);

                    foreach (var item in needIcon)
                    {
                        if (icons.TryGetValue(item.UniverseId, out var url))
                            item.SetIconUrl(url);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Image enrichment failed: {ex.Message}");
            }

            foreach (var item in list)
                item.BeginLoadImage();
        }

        public void BeginLoadImage()
        {
            if (_imageRequested || Image is not null)
                return;

            string? url = !String.IsNullOrEmpty(ThumbnailUrl) ? ThumbnailUrl : (!String.IsNullOrEmpty(IconUrl) ? IconUrl : null);

            if (!RobloxApi.IsHttpUrl(url))
                return;

            _imageRequested = true;
            int version = ++_imageVersion;
            int decodeWidth = !String.IsNullOrEmpty(ThumbnailUrl) ? 480 : 256;
            Dispatcher? dispatcher = System.Windows.Application.Current?.Dispatcher;

            _ = Task.Run(async () =>
            {
                var bitmap = await ImageLoader.LoadAsync(url, decodeWidth).ConfigureAwait(false);

                if (bitmap is null || dispatcher is null)
                    return;

                _ = dispatcher.BeginInvoke(new Action(() =>
                {
                    if (version != _imageVersion)
                        return;

                    Image = bitmap;
                }));
            });
        }

        #endregion

        #region Commands

        private void Play()
        {
            if (!ExperienceLauncher.Launch(PlaceId, App.Settings.Prop.ShowLaunchProgress, out string? error))
            {
                MainWindow.Current?.ShowToast("Could not launch", error ?? "Roblox could not be started.");
                return;
            }

            try
            {
                LibraryEntry entry = App.Library.RecordPlay(ToLibraryEntry());
                LastPlayedAt = entry.LastPlayedAt;
                PlayCount = entry.PlayCount;
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to record play: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }

            RaiseLibraryState();
            OnPropertyChanged(nameof(LastPlayedText));
            OnPropertyChanged(nameof(HasLastPlayed));

            MainWindow.Current?.ShowToast($"Launching {Name}", App.Settings.Prop.ShowLaunchProgress ? "Roblox is starting." : "");
        }

        private void ToggleFavorite()
        {
            try
            {
                LibraryEntry? entry = App.Library.Find(UniverseId);

                if (entry is null)
                    App.Library.AddOrUpdate(ToLibraryEntry(), markFavorite: true);
                else
                    App.Library.SetFavorite(UniverseId, !entry.IsFavorite);

                RaiseLibraryState();
                MainWindow.Current?.ShowToast(IsFavorite ? "Added to favorites" : "Removed from favorites", Name);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to update favorite: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void AddToLibrary()
        {
            try
            {
                App.Library.AddOrUpdate(ToLibraryEntry());
                RaiseLibraryState();
                MainWindow.Current?.ShowToast("Added to library", Name);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to add to library: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void RemoveFromLibrary()
        {
            try
            {
                if (App.Library.Remove(UniverseId))
                {
                    RaiseLibraryState();
                    MainWindow.Current?.ShowToast("Removed from library", Name);
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to remove from library: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
        }

        private void OpenRobloxPage()
        {
            if (PlaceId > 0)
                Utilities.ShellExecute($"https://www.roblox.com/games/{PlaceId}");
        }

        private void RaiseLibraryState()
        {
            OnPropertyChanged(nameof(IsInLibrary));
            OnPropertyChanged(nameof(IsFavorite));
            OnPropertyChanged(nameof(FavoriteButtonText));
            OnPropertyChanged(nameof(LibraryButtonText));
        }

        #endregion

        private void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
