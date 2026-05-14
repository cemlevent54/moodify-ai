using System;
using System.Web;
using System.Net.Http;
using System.Threading.Tasks;
using System.Collections.Generic;
using Newtonsoft.Json;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Services
{
    public class SpotifyService
    {
        public string GetSpotifyAuthUrl(string state)
        {
            var clientId = EnvReader.SpotifyClientId;
            var redirectUriValue = EnvReader.SpotifyRedirectUri ?? "";
            
            // Güvenlik: Eğer yanlışlıkla http kaldıysa veya boşsa düzeltmeyi deneyelim
            if (string.IsNullOrEmpty(redirectUriValue)) {
                // Spotify artık 'localhost' kelimesini insecure sayıyor, 127.0.0.1 kullanmalıyız.
                redirectUriValue = "https://127.0.0.1:44363/callback";
            }

            var redirectUri = HttpUtility.UrlEncode(redirectUriValue.Trim());
            var scopes = HttpUtility.UrlEncode("playlist-modify-public playlist-modify-private user-read-private user-read-email");
            
            return $"https://accounts.spotify.com/authorize?response_type=code&client_id={clientId}&scope={scopes}&redirect_uri={redirectUri}&state={state}";
        }

        public async Task<SpotifyTokenResponse> ExchangeCodeForTokensAsync(string code)
        {
            var clientId = EnvReader.SpotifyClientId;
            var clientSecret = EnvReader.SpotifyClientSecret;
            var redirectUri = EnvReader.SpotifyRedirectUri;

            if (string.IsNullOrEmpty(redirectUri))
            {
                redirectUri = "https://127.0.0.1:44363/callback";
            }

            using (var client = new HttpClient())
            {
                var requestBody = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("grant_type", "authorization_code"),
                    new KeyValuePair<string, string>("code", code),
                    new KeyValuePair<string, string>("redirect_uri", redirectUri)
                });

                var authHeader = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", authHeader);

                var response = await client.PostAsync("https://accounts.spotify.com/api/token", requestBody);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Spotify token exchange failed: {responseContent}");
                }

                return JsonConvert.DeserializeObject<SpotifyTokenResponse>(responseContent);
            }
        }

        public async Task<SpotifyTokenResponse> RefreshAccessTokenAsync(string refreshToken)
        {
            var clientId = EnvReader.SpotifyClientId;
            var clientSecret = EnvReader.SpotifyClientSecret;

            using (var client = new HttpClient())
            {
                var dict = new Dictionary<string, string>
                {
                    { "grant_type", "refresh_token" },
                    { "refresh_token", refreshToken }
                };

                var authHeader = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", authHeader);

                var response = await client.PostAsync("https://accounts.spotify.com/api/token", new FormUrlEncodedContent(dict));
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Failed to refresh Spotify token: {responseContent}");
                }

                return JsonConvert.DeserializeObject<SpotifyTokenResponse>(responseContent);
            }
        }

        public async Task<SpotifyProfile> GetUserProfileAsync(string accessToken)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await client.GetAsync("https://api.spotify.com/v1/me");
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Failed to fetch Spotify profile: {responseContent}");
                }

                return JsonConvert.DeserializeObject<SpotifyProfile>(responseContent);
            }
        }
    }

    public class SpotifyProfile
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("display_name")]
        public string DisplayName { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; }

        [JsonProperty("images")]
        public List<SpotifyImage> Images { get; set; }
    }

    public class SpotifyImage
    {
        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("height")]
        public int? Height { get; set; }

        [JsonProperty("width")]
        public int? Width { get; set; }
    }

    public class SpotifyTokenResponse
    {
        [JsonProperty("access_token")]
        public string AccessToken { get; set; }

        [JsonProperty("token_type")]
        public string TokenType { get; set; }

        [JsonProperty("expires_in")]
        public int ExpiresIn { get; set; }

        [JsonProperty("refresh_token")]
        public string RefreshToken { get; set; }

        [JsonProperty("scope")]
        public string Scope { get; set; }
    }
}
