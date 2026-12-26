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
        private CancellationTokenSource? _imageCts;
        private int _activeViewCount;
        private bool _enrichmentQueued;

        private static readonly object EnrichmentLock = new();
        private static readonly List<ExperienceViewModel> EnrichmentQueue = new();
        private static bool _enrichmentWorkerRunning;

        public event PropertyChangedEventHandler? PropertyChanged;

        public long UniverseId { get; private set; }
        public long PlaceId { get; private set; }
        public string Name { get; private set; } = "";
        public string CreatorName { get; private set; } = "";
        public string Description { get; private set; } = "";
        public string Genre { get; private set; } = "";
        public List<string> Tags { get; private set; } = new();
        public string Notes { get; private set; } = "";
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
        public IRelayCommand LikeCommand { get; }
        public IRelayCommand DislikeCommand { get; }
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
            Tags = entry.Tags is null ? new List<string>() : entry.Tags.ToList();
            Notes = entry.Notes ?? "";

            FillFromCache(preferCache: true);

            PlayCommand = new RelayCommand(Play);
            DetailsCommand = new RelayCommand(() => MainWindow.Current?.OpenDetails(this));
            LikeCommand = new RelayCommand(() => ToggleVote(1));
            DislikeCommand = new RelayCommand(() => ToggleVote(-1));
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

            FillFromCache(preferCache: false);
        }

        /// <summary>
        /// Fills name, stats, votes and image URLs saved in RovianCache.json. Library
        /// entries take the cached values (fresher); discovery items only fill gaps.
        /// </summary>
        private void FillFromCache(bool preferCache)
        {
            if (UniverseId <= 0 || !GameMetadataService.TryGet(UniverseId, out var cached) || cached is null)
                return;

            if (PlaceId <= 0 && cached.PlaceId > 0)
                PlaceId = cached.PlaceId;

            if (!String.IsNullOrWhiteSpace(cached.Name) && (preferCache || String.IsNullOrWhiteSpace(Name)))
                Name = cached.Name;

            if (!String.IsNullOrWhiteSpace(cached.CreatorName) && (preferCache || String.IsNullOrWhiteSpace(CreatorName)))
                CreatorName = cached.CreatorName;

            if (!String.IsNullOrWhiteSpace(cached.Description) && (preferCache || String.IsNullOrWhiteSpace(Description)))
                Description = cached.Description;

            if (!String.IsNullOrWhiteSpace(cached.Genre) && (preferCache || String.IsNullOrWhiteSpace(Genre)))
                Genre = cached.Genre;

            if (cached.Playing > 0 && (preferCache || PlayerCount == 0))
                PlayerCount = cached.Playing;

            if (cached.Visits > 0 && (preferCache || Visits == 0))
                Visits = cached.Visits;

            if (cached.FavoritedCount > 0 && preferCache)
                FavoritedCount = cached.FavoritedCount;

            if (cached.MaxPlayers > 0 && preferCache)
                MaxPlayers = cached.MaxPlayers;

            if (cached.UpVotes > 0 && (preferCache || UpVotes == 0))
                UpVotes = cached.UpVotes;

            if (cached.DownVotes > 0 && (preferCache || DownVotes == 0))
                DownVotes = cached.DownVotes;

            if (String.IsNullOrEmpty(IconUrl) && !String.IsNullOrEmpty(cached.IconUrl))
                IconUrl = cached.IconUrl;

            if (String.IsNullOrEmpty(ThumbnailUrl) && !String.IsNullOrEmpty(cached.ThumbnailUrl))
                ThumbnailUrl = cached.ThumbnailUrl;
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

        /// <summary>1 = liked, -1 = disliked, 0 = no vote.</summary>
        public int UserVote
        {
            get
            {
                var votes = App.State.Prop.Votes;

                if (UniverseId <= 0 || votes is null)
                    return 0;

                return votes.TryGetValue(UniverseId, out int vote) ? vote : 0;
            }
        }

        public bool IsLiked => UserVote == 1;
        public bool IsDisliked => UserVote == -1;
        public string LikeButtonText => IsLiked ? "Remove like" : "Like";
        public string DislikeButtonText => IsDisliked ? "Remove dislike" : "Dislike";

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
                long up = UpVotes + (IsLiked ? 1 : 0);
                long down = DownVotes + (IsDisliked ? 1 : 0);
                long total = up + down;

                if (total <= 0)
                    return "—";

                int percent = (int)Math.Round(100.0 * up / total);
                return $"{percent}% ({FormatCount(total)})";
            }
        }

        public string PlayCountText => PlayCount > 0 ? PlayCount.ToString(CultureInfo.InvariantCulture) : "—";
        public string PlayHistoryText => HasLastPlayed ? LastPlayedText : "—";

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
            PlayCount = PlayCount,
            Tags = Tags.ToList(),
            Notes = Notes
        };

        public void SetTags(IEnumerable<string>? tags)
        {
            Tags = (tags ?? Enumerable.Empty<string>()).ToList();
            OnPropertyChanged(nameof(Tags));
        }

        public void SetNotes(string? notes)
        {
            Notes = notes ?? "";
            OnPropertyChanged(nameof(Notes));
        }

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

            GameMetadataService.UpdateFromDetails(details);

            OnPropertyChanged(String.Empty);
        }

        /// <summary>Applies likes and dislikes from the votes endpoint and saves them to the cache.</summary>
        public void ApplyVotes(long upVotes, long downVotes)
        {
            UpVotes = Math.Max(0, upVotes);
            DownVotes = Math.Max(0, downVotes);

            GameMetadataService.UpdateVotes(UniverseId, UpVotes, DownVotes);

            OnPropertyChanged(String.Empty);
        }

        public void SetThumbnailUrl(string? url)
        {
            if (!RobloxApi.IsTrustedImageUrl(url) || ThumbnailUrl == url)
                return;

            ThumbnailUrl = url!;
            _imageRequested = false;

            GameMetadataService.UpdateImageUrls(UniverseId, null, url, save: true);
        }

        public void SetIconUrl(string? url)
        {
            if (!RobloxApi.IsTrustedImageUrl(url))
                return;

            IconUrl = url!;
            _imageRequested = false;

            GameMetadataService.UpdateImageUrls(UniverseId, url, null, save: true);
        }

        #endregion

        /// <summary>
        /// True while at least one visible card or the details page is showing this experience.
        /// Off-screen items release their image so low-end devices only keep what is on screen.
        /// </summary>
        public bool HasActiveView => _activeViewCount > 0;

        #region Images

        /// <summary>
        /// Called when a card or the details page becomes visible for this experience.
        /// Images are only requested while a view is active.
        /// </summary>
        public void OnViewActivated()
        {
            _activeViewCount++;

            if (_activeViewCount != 1)
                return;

            if (_image is not null || _imageRequested)
                return;

            if (String.IsNullOrEmpty(ThumbnailUrl) && String.IsNullOrEmpty(IconUrl))
                QueueEnrichment(this);
            else
                BeginLoadImage();
        }

        /// <summary>
        /// Called when a card is recycled/unloaded or the details page is closed.
        /// Releases the decoded image and cancels any download still in flight.
        /// </summary>
        public void OnViewDeactivated()
        {
            if (_activeViewCount <= 0)
                return;

            _activeViewCount--;

            if (_activeViewCount == 0)
                ReleaseImage();
        }

        private void ReleaseImage()
        {
            _imageVersion++;
            _imageCts?.Cancel();
            _imageCts = null;
            _imageRequested = false;

            if (_image is not null)
                Image = null;
        }

        /// <summary>
        /// Fetches missing thumbnails/icons for a list of items and starts loading their images
        /// when they are currently visible.
        /// Never throws; items simply keep the placeholder when data is unavailable.
        /// </summary>
        public static async Task EnrichImagesAsync(IEnumerable<ExperienceViewModel> items, CancellationToken token = default)
        {
            var list = items.ToList();

            if (list.Count == 0)
                return;

            await FetchImageUrlsAsync(list, token);

            foreach (var item in list)
            {
                if (item.HasActiveView)
                    item.BeginLoadImage();
            }
        }

        private static void QueueEnrichment(ExperienceViewModel item)
        {
            bool startWorker = false;

            lock (EnrichmentLock)
            {
                if (item._enrichmentQueued)
                    return;

                item._enrichmentQueued = true;
                EnrichmentQueue.Add(item);

                if (!_enrichmentWorkerRunning)
                {
                    _enrichmentWorkerRunning = true;
                    startWorker = true;
                }
            }

            if (startWorker)
                _ = RunEnrichmentWorkerAsync();
        }

        /// <summary>
        /// Collects visible cards that are missing image URLs and fetches them in batches,
        /// instead of enriching every item in a page at once.
        /// </summary>
        private static async Task RunEnrichmentWorkerAsync()
        {
            try
            {
                while (true)
                {
                    // Let the visible window settle so one batch covers all cards on screen.
                    await Task.Delay(DeviceProfile.EffectiveLowEnd ? 100 : 60).ConfigureAwait(false);

                    List<ExperienceViewModel> batch;

                    lock (EnrichmentLock)
                    {
                        if (EnrichmentQueue.Count == 0)
                        {
                            _enrichmentWorkerRunning = false;
                            return;
                        }

                        int count = Math.Min(DeviceProfile.EffectiveLowEnd ? 10 : 20, EnrichmentQueue.Count);
                        batch = EnrichmentQueue.GetRange(0, count);
                        EnrichmentQueue.RemoveRange(0, count);

                        foreach (var item in batch)
                            item._enrichmentQueued = false;
                    }

                    var wanted = batch.Where(x => x.HasActiveView && x.UniverseId > 0).ToList();

                    if (wanted.Count == 0)
                        continue;

                    await FetchImageUrlsAsync(wanted, CancellationToken.None).ConfigureAwait(false);

                    var dispatcher = System.Windows.Application.Current?.Dispatcher;

                    if (dispatcher is null)
                        continue;

                    _ = dispatcher.BeginInvoke(new Action(() =>
                    {
                        foreach (var item in wanted)
                        {
                            if (item.HasActiveView)
                                item.BeginLoadImage();
                        }
                    }));
                }
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Image enrichment worker failed: {ex.Message}");

                lock (EnrichmentLock)
                {
                    foreach (var item in EnrichmentQueue)
                        item._enrichmentQueued = false;

                    EnrichmentQueue.Clear();
                    _enrichmentWorkerRunning = false;
                }
            }
        }

        private static async Task FetchImageUrlsAsync(IReadOnlyList<ExperienceViewModel> items, CancellationToken token)
        {
            if (items.Count == 0)
                return;

            try
            {
                var needThumbnail = items.Where(x => String.IsNullOrEmpty(x.ThumbnailUrl) && x.UniverseId > 0).ToList();

                if (needThumbnail.Count > 0)
                {
                    var thumbnails = await RobloxApi.GetGameThumbnailsAsync(needThumbnail.Select(x => x.UniverseId), token);

                    foreach (var item in needThumbnail)
                    {
                        if (thumbnails.TryGetValue(item.UniverseId, out var url))
                            item.SetThumbnailUrl(url);
                    }
                }

                var needIcon = items.Where(x => String.IsNullOrEmpty(x.IconUrl) && x.UniverseId > 0).ToList();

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
        }

        public void BeginLoadImage()
        {
            if (_imageRequested || Image is not null)
                return;

            string? url = !String.IsNullOrEmpty(ThumbnailUrl) ? ThumbnailUrl : (!String.IsNullOrEmpty(IconUrl) ? IconUrl : null);

            if (!RobloxApi.IsTrustedImageUrl(url))
                return;

            Dispatcher? dispatcher = System.Windows.Application.Current?.Dispatcher;

            if (dispatcher is null)
                return;

            _imageRequested = true;
            int version = ++_imageVersion;
            int decodeWidth = DeviceProfile.GetDecodeWidth(!String.IsNullOrEmpty(ThumbnailUrl));

            _imageCts?.Cancel();
            _imageCts = null;

            var cts = new CancellationTokenSource();
            _imageCts = cts;

            _ = Task.Run(async () =>
            {
                var bitmap = await ImageLoader.LoadAsync(url, decodeWidth, cts.Token).ConfigureAwait(false);

                if (cts.IsCancellationRequested)
                    return;

                _ = dispatcher.BeginInvoke(new Action(() =>
                {
                    if (version != _imageVersion)
                        return;

                    _imageRequested = false;

                    if (bitmap is not null)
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
            OnPropertyChanged(nameof(PlayCountText));
            OnPropertyChanged(nameof(PlayHistoryText));

            MainWindow.Current?.ShowToast($"Launching {Name}", App.Settings.Prop.ShowLaunchProgress ? "Roblox is starting." : "");
        }

        private void ToggleVote(int vote)
        {
            if (UniverseId <= 0 || vote == 0)
                return;

            try
            {
                var votes = App.State.Prop.Votes;

                if (votes is null)
                {
                    votes = new Dictionary<long, int>();
                    App.State.Prop.Votes = votes;
                }

                int next = UserVote == vote ? 0 : vote;

                if (next == 0)
                    votes.Remove(UniverseId);
                else
                    votes[UniverseId] = next;

                App.State.Save();

                OnPropertyChanged(nameof(UserVote));
                OnPropertyChanged(nameof(IsLiked));
                OnPropertyChanged(nameof(IsDisliked));
                OnPropertyChanged(nameof(LikeButtonText));
                OnPropertyChanged(nameof(DislikeButtonText));
                OnPropertyChanged(nameof(VotesText));

                string message = next == 1 ? "Liked" : next == -1 ? "Disliked" : "Vote removed";
                MainWindow.Current?.ShowToast(message, Name);
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Failed to save vote: {ex.Message}");
                App.Logger.WriteException(LOG_IDENT, ex);
            }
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
                if (App.Settings.Prop.ConfirmRemoveFromLibrary)
                {
                    string message = $"Remove \"{Name}\" from your library?";
                    var result = MainWindow.Current is not null
                        ? System.Windows.MessageBox.Show(MainWindow.Current, message, "Rovian", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question)
                        : System.Windows.MessageBox.Show(message, "Rovian", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question);

                    if (result != System.Windows.MessageBoxResult.Yes)
                        return;
                }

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
