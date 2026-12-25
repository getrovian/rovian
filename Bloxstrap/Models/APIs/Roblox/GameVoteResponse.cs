namespace Bloxstrap.Models.APIs.Roblox
{
    /// <summary>
    /// One entry from https://games.roblox.com/v1/games/votes?universeIds=...
    /// </summary>
    public class GameVoteResponse
    {
        [JsonPropertyName("id")]
        public long Id { get; set; }

        [JsonPropertyName("upVotes")]
        public long UpVotes { get; set; }

        [JsonPropertyName("downVotes")]
        public long DownVotes { get; set; }
    }
}
