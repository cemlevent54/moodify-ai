using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.Spotify
{
    public class SpotifyTrack
    {
        [JsonProperty("uri")]
        public string Uri { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("artist")]
        public string Artist { get; set; }

        [JsonProperty("album")]
        public string Album { get; set; }

        [JsonProperty("durationMs")]
        public int DurationMs { get; set; }

        [JsonProperty("albumImageUrl")]
        public string AlbumImageUrl { get; set; }
    }
}
