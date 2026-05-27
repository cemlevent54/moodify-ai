using System.Collections.Generic;
using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.Spotify
{
    public class RemovePlaylistTracksRequest
    {
        [JsonProperty("playlistId")]
        public string PlaylistId { get; set; }

        [JsonProperty("sessionId")]
        public string SessionId { get; set; }

        [JsonProperty("trackUris")]
        public List<string> TrackUris { get; set; }

        [JsonProperty("trackName")]
        public string TrackName { get; set; }

        [JsonProperty("trackArtist")]
        public string TrackArtist { get; set; }
    }
}
