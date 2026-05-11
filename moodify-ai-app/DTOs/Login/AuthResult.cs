using Newtonsoft.Json;

namespace moodify_ai_app.DTOs.Login
{
    public class AuthResult
    {
        [JsonProperty("token")]
        public string Token { get; set; } = string.Empty;
    }
}
