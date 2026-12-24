namespace Bloxstrap.Models.APIs.Roblox
{
    /// <summary>
    /// Response of https://apis.roblox.com/explore-api/v1/get-sorts
    /// </summary>
    public class ExploreSortsResponse
    {
        [JsonPropertyName("sorts")]
        public List<ExploreSort> Sorts { get; set; } = new();
    }

    public class ExploreSort
    {
        [JsonPropertyName("sortId")]
        public string SortId { get; set; } = "";

        [JsonPropertyName("contentType")]
        public string ContentType { get; set; } = "";

        [JsonPropertyName("sortDisplayName")]
        public string SortDisplayName { get; set; } = "";

        [JsonPropertyName("subtitle")]
        public string? Subtitle { get; set; }

        [JsonPropertyName("games")]
        public List<ExploreGame>? Games { get; set; }

        [JsonPropertyName("topicLayoutData")]
        public ExploreTopicLayout? TopicLayoutData { get; set; }
    }

    public class ExploreTopicLayout
    {
        [JsonPropertyName("infoText")]
        public string? InfoText { get; set; }
    }

    /// <summary>
    /// Experience entry returned by the Explore API (get-sorts / get-sort-content).
    /// </summary>
    public class ExploreGame
    {
        [JsonPropertyName("universeId")]
        public long UniverseId { get; set; }

        [JsonPropertyName("rootPlaceId")]
        public long RootPlaceId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("playerCount")]
        public long PlayerCount { get; set; }

        [JsonPropertyName("totalUpVotes")]
        public long TotalUpVotes { get; set; }

        [JsonPropertyName("totalDownVotes")]
        public long TotalDownVotes { get; set; }

        [JsonPropertyName("genreL1")]
        public string? GenreL1 { get; set; }

        [JsonPropertyName("ageRecommendationDisplayName")]
        public string? AgeRecommendationDisplayName { get; set; }

        [JsonPropertyName("isSponsored")]
        public bool IsSponsored { get; set; }
    }

    /// <summary>
    /// Response of https://apis.roblox.com/search-api/omni-search
    /// </summary>
    public class OmniSearchResponse
    {
        [JsonPropertyName("searchResults")]
        public List<OmniSearchGroup> SearchResults { get; set; } = new();

        [JsonPropertyName("nextPageToken")]
        public string? NextPageToken { get; set; }
    }

    public class OmniSearchGroup
    {
        [JsonPropertyName("contentGroupType")]
        public string ContentGroupType { get; set; } = "";

        [JsonPropertyName("contents")]
        public List<OmniSearchContent> Contents { get; set; } = new();
    }

    public class OmniSearchContent
    {
        [JsonPropertyName("universeId")]
        public long UniverseId { get; set; }

        [JsonPropertyName("rootPlaceId")]
        public long RootPlaceId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("description")]
        public string Description { get; set; } = "";

        [JsonPropertyName("playerCount")]
        public long PlayerCount { get; set; }

        [JsonPropertyName("totalUpVotes")]
        public long TotalUpVotes { get; set; }

        [JsonPropertyName("totalDownVotes")]
        public long TotalDownVotes { get; set; }

        [JsonPropertyName("creatorName")]
        public string CreatorName { get; set; } = "";

        [JsonPropertyName("contentType")]
        public string ContentType { get; set; } = "";

        [JsonPropertyName("isSponsored")]
        public bool IsSponsored { get; set; }
    }

    /// <summary>
    /// Response of https://thumbnails.roblox.com/v1/games/multiget/thumbnails
    /// </summary>
    public class GameThumbnailsResponse
    {
        [JsonPropertyName("data")]
        public List<GameThumbnailEntry> Data { get; set; } = new();
    }

    public class GameThumbnailEntry
    {
        [JsonPropertyName("universeId")]
        public long UniverseId { get; set; }

        [JsonPropertyName("error")]
        public string? Error { get; set; }

        [JsonPropertyName("thumbnails")]
        public List<ThumbnailResponse> Thumbnails { get; set; } = new();
    }
}
