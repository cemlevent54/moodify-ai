using System.Collections.Generic;
using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.Spotify
{
    public class SpotifySearchResponse
    {
        [JsonProperty("tracks")]
        public IReadOnlyList<SpotifyTrack> Tracks { get; set; }
    }
}
