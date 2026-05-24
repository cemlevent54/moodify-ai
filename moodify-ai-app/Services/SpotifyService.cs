using System;
using System.Web;
using System.Net.Http;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Services
{
    public class SpotifyService
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public string GetSpotifyAuthUrl(string state)
        {
            var clientId = EnvReader.SpotifyClientId;
            var redirectUriValue = EnvReader.SpotifyRedirectUri;
            if (string.IsNullOrEmpty(redirectUriValue))
            {
                throw new InvalidOperationException("SPOTIFY_REDIRECT_URI is missing in .env file. The application cannot proceed without a valid redirect URI.");
            }

            var redirectUri = HttpUtility.UrlEncode(redirectUriValue.Trim());
            var scopes = HttpUtility.UrlEncode("playlist-modify-public playlist-modify-private user-read-private user-read-email user-library-modify user-library-read");
            
            return $"https://accounts.spotify.com/authorize?response_type=code&client_id={clientId}&scope={scopes}&redirect_uri={redirectUri}&state={state}&show_dialog=true";
        }

        public async Task<SpotifyTokenResponse> ExchangeCodeForTokensAsync(string code)
        {
            var clientId = EnvReader.SpotifyClientId;
            var clientSecret = EnvReader.SpotifyClientSecret;
            var redirectUri = EnvReader.SpotifyRedirectUri;
            if (string.IsNullOrEmpty(redirectUri))
            {
                throw new InvalidOperationException("SPOTIFY_REDIRECT_URI is missing in .env file.");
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

        public async Task<string> GetValidAccessTokenAsync(Guid userId)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            var status = userRepo.GetSpotifyStatus(userId);
            if (!status.IsConnected || string.IsNullOrEmpty(status.RefreshToken)) return null;

            // In a production app, you would check the token's expiry in DB/Session first.
            // Here we refresh to ensure it's valid for this request.
            var tokens = await RefreshAccessTokenAsync(status.RefreshToken);
            return tokens.AccessToken;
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

        public async Task<string> SearchTrackAsync(string accessToken, string query)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                
                var response = await client.GetAsync($"https://api.spotify.com/v1/search?q={Uri.EscapeDataString(query)}&type=track&limit=1");
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode) return null;

                var data = JsonConvert.DeserializeObject<dynamic>(responseContent);
                var items = data.tracks.items;
                if (items.Count > 0)
                {
                    return items[0].uri;
                }
                return null;
            }
        }

        public async Task<string> CreateFullPlaylistAsync(string accessToken, string playlistName, List<string> uris)
        {
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                // 1. Get real User ID from /me
                var profileResponse = await client.GetAsync("https://api.spotify.com/v1/me");
                if (!profileResponse.IsSuccessStatusCode) 
                {
                    var profileError = await profileResponse.Content.ReadAsStringAsync();
                    throw new Exception($"Failed to get Spotify profile: {profileError}");
                }
                var profileData = JsonConvert.DeserializeObject<dynamic>(await profileResponse.Content.ReadAsStringAsync());
                string spotifyUserId = profileData.id;

                _logger.Info($"Creating playlist for Spotify ID: {spotifyUserId}");

                // 2. Create Playlist (Public olarak deniyoruz, 403 hatalarını aşmak için daha esnek)
                var createBody = new Dictionary<string, object>
                {
                    { "name", playlistName },
                    { "description", "Moodify AI tarafından oluşturuldu." },
                    { "public", true }
                };
                
                var createRes = await client.PostAsync("https://api.spotify.com/v1/me/playlists", 
                    new StringContent(JsonConvert.SerializeObject(createBody), System.Text.Encoding.UTF8, "application/json"));
                
                var createContent = await createRes.Content.ReadAsStringAsync();
                if (!createRes.IsSuccessStatusCode) throw new Exception($"Playlist creation failed: {createContent}");

                var playlistData = JsonConvert.DeserializeObject<dynamic>(createContent);
                string playlistId = playlistData.id;

                // 3. Wait a bit (Spotify sync delay)
                await Task.Delay(1000);

                // 4. Add Tracks (if any)
                if (uris != null && uris.Count > 0)
                {
                    _logger.Info($"Adding {uris.Count} tracks to new playlist {playlistId}");
                    
                    var addBody = new { uris = uris };
                    var addRes = await client.PostAsync($"https://api.spotify.com/v1/playlists/{playlistId}/items", 
                        new StringContent(JsonConvert.SerializeObject(addBody), System.Text.Encoding.UTF8, "application/json"));
                    
                    if (!addRes.IsSuccessStatusCode)
                    {
                        var addError = await addRes.Content.ReadAsStringAsync();
                        _logger.Error($"Failed to add tracks: {addError}");
                    }
                }

                return playlistId;
            }
        }

        public async Task<bool> AddTracksToPlaylistAsync(string accessToken, string playlistId, List<string> uris)
        {
            if (uris == null || uris.Count == 0) return true;
            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);
                var body = new { uris = uris };
                var res = await client.PostAsync(
                    $"https://api.spotify.com/v1/playlists/{playlistId}/tracks",
                    new StringContent(JsonConvert.SerializeObject(body), Encoding.UTF8, "application/json"));

                if (!res.IsSuccessStatusCode)
                {
                    var err = await res.Content.ReadAsStringAsync();
                    _logger.Error($"AddTracksToPlaylist failed for {playlistId}: {err}");
                }
                return res.IsSuccessStatusCode;
            }
        }

        public async Task<bool> AddTracksToExistingPlaylistAsync(Guid userId, string playlistId, List<string> uris)
        {
            var accessToken = await GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken)) throw new Exception("Spotify connection required.");
            return await AddTracksToPlaylistAsync(accessToken, playlistId, uris);
        }

        public async Task<List<object>> MatchSongsAsync(Guid userId, List<string> songs)
        {
            var accessToken = await GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken)) throw new Exception("Spotify connection required.");

            var results = new List<object>();
            foreach (var song in songs)
            {
                var uri = await SearchTrackAsync(accessToken, song);
                results.Add(new { originalName = song, uri = uri, found = uri != null });
            }
            return results;
        }

        public async Task<string> CreatePlaylistForUserAsync(Guid userId, string playlistName, List<string> uris)
        {
            var accessToken = await GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken)) throw new Exception("Spotify connection required.");

            return await CreateFullPlaylistAsync(accessToken, playlistName, uris);
        }

        public (bool IsConnected, string SpotifyUsername) GetSpotifyStatus(Guid userId)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            var status = userRepo.GetSpotifyStatus(userId);
            return (status.IsConnected, status.SpotifyUsername);
        }

        public bool UpdateSpotifyTokens(Guid userId, string spotifyId, string refreshToken)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            return userRepo.UpdateSpotifyTokens(userId, spotifyId, refreshToken);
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
