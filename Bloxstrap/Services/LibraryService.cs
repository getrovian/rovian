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

        /// <summary>Replaces the tags of a library entry. Tags are trimmed, de-duplicated and limited to 8.</summary>
        public bool SetTags(long universeId, IEnumerable<string> tags)
        {
            EnsureLoaded();

            LibraryEntry? entry = Find(universeId);
            if (entry is null)
                return false;

            var cleaned = new List<string>();

            foreach (string? raw in tags ?? Enumerable.Empty<string>())
            {
                string tag = (raw ?? "").Trim();

                if (tag.Length == 0 || tag.Length > 24)
                    continue;

                if (cleaned.Any(x => String.Equals(x, tag, StringComparison.OrdinalIgnoreCase)))
                    continue;

                cleaned.Add(tag);

                if (cleaned.Count >= 8)
                    break;
            }

            entry.Tags ??= new List<string>();

            if (entry.Tags.Count == cleaned.Count && entry.Tags.SequenceEqual(cleaned))
                return false;

            entry.Tags = cleaned;
            Save();
            RaiseChanged();

            return true;
        }

        /// <summary>Sets the private notes of a library entry. Notes are trimmed and limited to 500 characters.</summary>
        public bool SetNotes(long universeId, string? notes)
        {
            EnsureLoaded();

            LibraryEntry? entry = Find(universeId);
            if (entry is null)
                return false;

            string cleaned = (notes ?? "").Trim();

            if (cleaned.Length > 500)
                cleaned = cleaned[..500];

            entry.Notes ??= "";

            if (entry.Notes == cleaned)
                return false;

            entry.Notes = cleaned;
            Save();
            RaiseChanged();

            return true;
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

        /// <summary>Result of merging a library backup file into the current library.</summary>
        public class ImportResult
        {
            public int Added { get; set; }
            public int Updated { get; set; }
            public int Skipped { get; set; }
        }

        private static readonly JsonSerializerOptions BackupJsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true
        };

        private const long MaxBackupFileBytes = 16 * 1024 * 1024;

        /// <summary>
        /// Writes the library to a JSON backup file and returns the number of saved experiences.
        /// Roblox is never contacted; only the metadata stored in Library.json is written.
        /// </summary>
        public int Export(string path)
        {
            EnsureLoaded();

            string json = JsonSerializer.Serialize(_manager.Prop, BackupJsonOptions);
            File.WriteAllText(path, json);

            App.Logger.WriteLine(LOG_IDENT, $"Exported {_manager.Prop.Entries.Count} experiences to {path}");

            return _manager.Prop.Entries.Count;
        }

        /// <summary>
        /// Merges experiences from a JSON backup file into the library. New experiences are
        /// added; existing ones keep their local play history and favorites and receive any
        /// newer metadata. Entries with invalid IDs or no name are skipped.
        /// </summary>
        public ImportResult Import(string path)
        {
            EnsureLoaded();

            var info = new FileInfo(path);

            if (info.Length > MaxBackupFileBytes)
                throw new InvalidDataException("The backup file is too large to be a Rovian library backup.");

            string json = File.ReadAllText(path);
            LibraryState? imported = JsonSerializer.Deserialize<LibraryState>(json, BackupJsonOptions);

            if (imported?.Entries is null)
                throw new InvalidDataException("The file does not contain a Rovian library.");

            var result = new ImportResult();

            foreach (LibraryEntry? incoming in imported.Entries)
            {
                if (incoming is null || incoming.UniverseId <= 0 || incoming.PlaceId <= 0 || String.IsNullOrWhiteSpace(incoming.Name))
                {
                    result.Skipped++;
                    continue;
                }

                LibraryEntry? existing = Find(incoming.UniverseId);

                if (existing is null)
                {
                    if (incoming.AddedAt == default)
                        incoming.AddedAt = DateTime.UtcNow;

                    if (incoming.PlayCount < 0)
                        incoming.PlayCount = 0;

                    _manager.Prop.Entries.Add(incoming);
                    result.Added++;
                }
                else
                {
                    existing.CopyMetadataFrom(incoming);

                    if (incoming.IsFavorite)
                        existing.IsFavorite = true;

                    if (incoming.PlayCount > existing.PlayCount)
                        existing.PlayCount = incoming.PlayCount;

                    if (incoming.LastPlayedAt is not null && (existing.LastPlayedAt is null || incoming.LastPlayedAt > existing.LastPlayedAt))
                        existing.LastPlayedAt = incoming.LastPlayedAt;

                    result.Updated++;
                }
            }

            if (result.Added > 0 || result.Updated > 0)
            {
                App.Logger.WriteLine(LOG_IDENT, $"Imported library from {path}: {result.Added} added, {result.Updated} updated, {result.Skipped} skipped");
                Save();
                RaiseChanged();
            }

            return result;
        }

        private void RaiseChanged()
        {
            Version++;
            Changed?.Invoke();
        }
    }
}
