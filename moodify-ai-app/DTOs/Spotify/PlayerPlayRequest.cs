using System.Collections.Generic;
using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.Spotify
{
    public class PlayerPlayRequest
    {
        [JsonProperty("deviceId")]
        public string DeviceId { get; set; }

        [JsonProperty("contextUri")]
        public string ContextUri { get; set; }

        [JsonProperty("trackUri")]
        public string TrackUri { get; set; }

        [JsonProperty("offsetIndex")]
        public int? OffsetIndex { get; set; }

        [JsonProperty("uris")]
        public List<string> Uris { get; set; }
    }
}
