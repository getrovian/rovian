namespace Bloxstrap.Models.Persistable
{
    /// <summary>
    /// A Roblox experience saved in the Rovian library.
    /// This is Rovian's own metadata only. Roblox experiences are never
    /// downloaded or installed locally: the library stores references that
    /// the launcher passes to the Roblox client at launch time.
    /// </summary>
    public class LibraryEntry
    {
        public long UniverseId { get; set; }

        public long PlaceId { get; set; }

        public string Name { get; set; } = "";

        public string CreatorName { get; set; } = "";

        public string Description { get; set; } = "";

        public string IconUrl { get; set; } = "";

        public string ThumbnailUrl { get; set; } = "";

        public string Genre { get; set; } = "";

        public long UpVotes { get; set; }

        public long DownVotes { get; set; }

        public DateTime AddedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastPlayedAt { get; set; }

        public int PlayCount { get; set; }

        public bool IsFavorite { get; set; }

        public List<string> Tags { get; set; } = new();

        public string Notes { get; set; } = "";

        public void CopyMetadataFrom(LibraryEntry other)
        {
            if (!String.IsNullOrWhiteSpace(other.Name))
                Name = other.Name;

            if (!String.IsNullOrWhiteSpace(other.CreatorName))
                CreatorName = other.CreatorName;

            if (!String.IsNullOrWhiteSpace(other.Description))
                Description = other.Description;

            if (!String.IsNullOrWhiteSpace(other.IconUrl))
                IconUrl = other.IconUrl;

            if (!String.IsNullOrWhiteSpace(other.ThumbnailUrl))
                ThumbnailUrl = other.ThumbnailUrl;

            if (!String.IsNullOrWhiteSpace(other.Genre))
                Genre = other.Genre;

            if (other.UpVotes > 0)
                UpVotes = other.UpVotes;

            if (other.DownVotes > 0)
                DownVotes = other.DownVotes;

            if (other.PlaceId > 0)
                PlaceId = other.PlaceId;

            if (other.UniverseId > 0)
                UniverseId = other.UniverseId;

            if (other.Tags is not null && other.Tags.Count > 0)
                Tags = other.Tags.ToList();

            if (!String.IsNullOrWhiteSpace(other.Notes))
                Notes = other.Notes;
        }
    }
}
