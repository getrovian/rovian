namespace Bloxstrap.Services
{
    /// <summary>
    /// Owns the user's Rovian library: saved experiences, favorites and recent activity.
    /// Data is persisted to Library.json in the Rovian install directory.
    /// </summary>
    public class LibraryService
    {
        private const string LOG_IDENT = "LibraryService";

        private readonly JsonManager<LibraryState> _manager = new("Library");
        private bool _loaded;

        /// <summary>Increases on every library change. Pages use it to skip needless rebuilds.</summary>
        public int Version { get; private set; }

        /// <summary>
        /// Raised after any change to the library (add, remove, favorite, play).
        /// </summary>
        public event Action? Changed;

        public LibraryService()
        {
            // Ensure the file exists on first use even if nothing is added yet.
        }

        private void EnsureLoaded()
        {
            if (_loaded || !Paths.Initialized)
                return;

            _loaded = true;

            try
            {
                _manager.Load(false);

                if (_manager.Prop.Entries is null)
                    _manager.Prop.Entries = new();
            }
            catch (Exception ex)
            {
                App.Logger.WriteLine(LOG_IDENT, "Failed to load library, starting with an empty library");
                App.Logger.WriteException(LOG_IDENT, ex);
                _manager.Prop = new LibraryState();
            }
        }

        public IReadOnlyList<LibraryEntry> Entries
        {
            get
            {
                EnsureLoaded();
                return _manager.Prop.Entries;
            }
        }

        public LibraryEntry? Find(long universeId)
        {
            if (universeId <= 0)
                return null;

            EnsureLoaded();

            return _manager.Prop.Entries.FirstOrDefault(x => x.UniverseId == universeId);
        }

        public bool Contains(long universeId) => Find(universeId) is not null;

        public bool IsFavorite(long universeId) => Find(universeId)?.IsFavorite ?? false;

        /// <summary>
        /// Adds a new entry, or updates the metadata of an existing one.
        /// </summary>
        public LibraryEntry AddOrUpdate(LibraryEntry entry, bool markFavorite = false)
        {
            EnsureLoaded();

            if (entry.UniverseId <= 0)
                throw new ArgumentException("Cannot add a library entry without a universe id", nameof(entry));

            LibraryEntry? existing = Find(entry.UniverseId);

            if (existing is null)
            {
                entry.AddedAt = DateTime.UtcNow;

                if (markFavorite)
                    entry.IsFavorite = true;

                _manager.Prop.Entries.Insert(0, entry);
                existing = entry;
            }
            else
            {
                existing.CopyMetadataFrom(entry);

                if (markFavorite)
                    existing.IsFavorite = true;
            }

            App.Logger.WriteLine(LOG_IDENT, $"Saved '{existing.Name}' ({existing.UniverseId}) to library");
            Save();
            RaiseChanged();

            return existing;
        }

        public bool Remove(long universeId)
        {
            EnsureLoaded();

            LibraryEntry? entry = Find(universeId);
            if (entry is null)
                return false;

            _manager.Prop.Entries.Remove(entry);

            App.Logger.WriteLine(LOG_IDENT, $"Removed '{entry.Name}' ({universeId}) from library");
            Save();
            RaiseChanged();

            return true;
        }

        public void SetFavorite(long universeId, bool value)
        {
            EnsureLoaded();

            LibraryEntry? entry = Find(universeId);
            if (entry is null || entry.IsFavorite == value)
                return;

            entry.IsFavorite = value;
            Save();
            RaiseChanged();
        }

        public void ToggleFavorite(long universeId)
        {
            LibraryEntry? entry = Find(universeId);
            if (entry is not null)
                SetFavorite(universeId, !entry.IsFavorite);
        }

        /// <summary>
        /// Records a play. If the experience is not yet in the library, it is added.
        /// </summary>
        public LibraryEntry RecordPlay(LibraryEntry snapshot)
        {
            EnsureLoaded();

            if (snapshot.UniverseId <= 0)
                throw new ArgumentException("Cannot record a play without a universe id", nameof(snapshot));

            LibraryEntry? entry = Find(snapshot.UniverseId);

            if (entry is null)
            {
                snapshot.AddedAt = DateTime.UtcNow;
                _manager.Prop.Entries.Insert(0, snapshot);
                entry = snapshot;
            }
            else
            {
                entry.CopyMetadataFrom(snapshot);
            }

            entry.LastPlayedAt = DateTime.UtcNow;
            entry.PlayCount++;

            Save();
            RaiseChanged();

            return entry;
        }

        public void Save()
        {
            if (!Paths.Initialized)
                return;

            _manager.Save();
        }

        private void RaiseChanged()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
