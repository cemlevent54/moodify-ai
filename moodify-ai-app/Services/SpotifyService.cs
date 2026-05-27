using System;
using System.Web;
using System.Net.Http;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.DTOs.Spotify;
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

            // v2 scopes: SPOTIFY_PLAYBACK_SCOPES varsa onu kullan, yoksa v1 fallback.
            // Bu sayede Aşama 3 Web Playback SDK ve Aşama 2 cover upload izinleri tek
            // re-authorize ile alınıyor.
            string scopesPlain = EnvReader.SpotifyPlaybackScopes;
            if (string.IsNullOrWhiteSpace(scopesPlain))
            {
                scopesPlain = "playlist-modify-public playlist-modify-private user-read-private user-read-email user-library-modify user-library-read";
            }

            var redirectUri = HttpUtility.UrlEncode(redirectUriValue.Trim());
            var scopes = HttpUtility.UrlEncode(scopesPlain.Trim());

            _logger.Info($"Spotify authorize URL built. redirectUri='{redirectUriValue}', scopes='{scopesPlain}'");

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

        // Phase 3.A.1 — Same as GetValidAccessTokenAsync but also returns Spotify's
        // reported lifetime so the Web Playback SDK can schedule its own refresh.
        public async Task<(string AccessToken, int ExpiresIn)> GetValidAccessTokenWithExpiryAsync(Guid userId)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            var status = userRepo.GetSpotifyStatus(userId);
            if (!status.IsConnected || string.IsNullOrEmpty(status.RefreshToken))
            {
                return (null, 0);
            }
            var tokens = await RefreshAccessTokenAsync(status.RefreshToken);
            return (tokens.AccessToken, tokens.ExpiresIn);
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

        public moodify_ai_app.Repositories.SpotifyUserStatus GetSpotifyStatus(Guid userId)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            return userRepo.GetSpotifyStatus(userId);
        }

        public bool UpdateSpotifyTokens(Guid userId, string spotifyId, string refreshToken, string displayName, string avatarUrl)
        {
            var userRepo = new moodify_ai_app.Repositories.UserRepository();
            return userRepo.UpdateSpotifyTokens(userId, spotifyId, refreshToken, displayName, avatarUrl);
        }

        // ============================================================
        // Phase 2.A.1 — Multi-result track search (used by /api/spotify/search)
        // ============================================================
        public async Task<List<SpotifyTrack>> SearchTracksMultiAsync(string accessToken, string query, int limit = 5)
        {
            var empty = new List<SpotifyTrack>();
            if (string.IsNullOrWhiteSpace(query) || string.IsNullOrEmpty(accessToken))
            {
                return empty;
            }
            if (limit <= 0) limit = 5;
            if (limit > 20) limit = 20; // Spotify caps at 50; we keep popover lean

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var url = $"https://api.spotify.com/v1/search?type=track&limit={limit}&q={Uri.EscapeDataString(query)}";
                HttpResponseMessage response;
                try
                {
                    response = await client.GetAsync(url);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, $"SearchTracksMultiAsync: HTTP request failed for query='{query}'");
                    return empty;
                }

                if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
                {
                    _logger.Warn($"SearchTracksMultiAsync: Spotify returned 401 for query='{query}'");
                    return empty;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var err = await response.Content.ReadAsStringAsync();
                    _logger.Warn($"SearchTracksMultiAsync: non-success status {(int)response.StatusCode} for query='{query}'. Body={err}");
                    return empty;
                }

                var body = await response.Content.ReadAsStringAsync();
                dynamic parsed;
                try
                {
                    parsed = JsonConvert.DeserializeObject<dynamic>(body);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, "SearchTracksMultiAsync: failed to parse Spotify response");
                    return empty;
                }

                var items = parsed?.tracks?.items;
                if (items == null) return empty;

                var results = new List<SpotifyTrack>();
                foreach (var item in items)
                {
                    string trackName  = item.name;
                    string trackUri   = item.uri;
                    string albumName  = item.album?.name;
                    int    durationMs = item.duration_ms ?? 0;

                    string artistName = null;
                    if (item.artists != null && item.artists.Count > 0)
                    {
                        artistName = string.Join(", ", ((IEnumerable<dynamic>)item.artists).Select(a => (string)a.name));
                    }

                    string albumImage = null;
                    if (item.album?.images != null && item.album.images.Count > 0)
                    {
                        // Spotify returns images sorted desc by size; pick the smallest >= 64px or the last one
                        var imgs = (IEnumerable<dynamic>)item.album.images;
                        albumImage = (string)(imgs.LastOrDefault()?.url ?? imgs.First().url);
                    }

                    results.Add(new SpotifyTrack
                    {
                        Uri = trackUri,
                        Name = trackName,
                        Artist = artistName,
                        Album = albumName,
                        DurationMs = durationMs,
                        AlbumImageUrl = albumImage
                    });
                }

                return results;
            }
        }

        public async Task<List<SpotifyTrack>> SearchTracksMultiForUserAsync(Guid userId, string query, int limit = 5)
        {
            var accessToken = await GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken))
            {
                throw new InvalidOperationException("Spotify connection required.");
            }
            return await SearchTracksMultiAsync(accessToken, query, limit);
        }

        // ============================================================
        // Phase 2.A.1 — Upload custom playlist cover
        // ============================================================
        public async Task<bool> UploadPlaylistCoverImageAsync(string accessToken, string playlistId, string base64Jpeg)
        {
            if (string.IsNullOrEmpty(accessToken) || string.IsNullOrEmpty(playlistId) || string.IsNullOrEmpty(base64Jpeg))
            {
                return false;
            }

            // Spotify enforces a 256 KB limit on the Base64 payload size.
            const int MaxBase64Length = 256_000;
            if (base64Jpeg.Length > MaxBase64Length)
            {
                _logger.Warn($"UploadPlaylistCoverImageAsync: Base64 size {base64Jpeg.Length}B exceeds Spotify 256KB limit for playlist {playlistId}");
                return false;
            }

            using (var client = new HttpClient())
            {
                client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", accessToken);

                var content = new StringContent(base64Jpeg, Encoding.UTF8, "image/jpeg");
                // StringContent default Content-Type is text/plain; force image/jpeg:
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");

                HttpResponseMessage response;
                try
                {
                    response = await client.PutAsync($"https://api.spotify.com/v1/playlists/{playlistId}/images", content);
                }
                catch (Exception ex)
                {
                    _logger.Warn(ex, $"UploadPlaylistCoverImageAsync: HTTP request failed for playlist {playlistId}");
                    return false;
                }

                if (!response.IsSuccessStatusCode)
                {
                    var err = await response.Content.ReadAsStringAsync();
                    _logger.Warn($"UploadPlaylistCoverImageAsync: Spotify rejected upload for {playlistId}. Status={(int)response.StatusCode}, Body={err}");
                    return false;
                }

                _logger.Info($"Cover image uploaded for playlist {playlistId} ({base64Jpeg.Length}B base64)");
                return true;
            }
        }

        // ============================================================
        // Phase 2.A.1 — GDI+ procedural cover art (500x500, JPEG q85)
        // Decision: Windows IIS deployment assumed; SkiaSharp deferred.
        // See docs/architecture.md for the platform rationale.
        // ============================================================
        public string GenerateAbstractCoverImage(string playlistName, string themeName)
        {
            const int size = 500;

            // Theme-driven gradient palette. Falls back to a neutral dark scheme.
            (Color start, Color end) palette;
            switch ((themeName ?? "default").ToLowerInvariant())
            {
                case "energy": palette = (Color.FromArgb(255, 0x3d, 0x1a, 0x04), Color.FromArgb(255, 0xff, 0x8c, 0x42)); break;
                case "calm":   palette = (Color.FromArgb(255, 0x05, 0x26, 0x22), Color.FromArgb(255, 0x2e, 0xc4, 0xb6)); break;
                case "focus":  palette = (Color.FromArgb(255, 0x0b, 0x1a, 0x30), Color.FromArgb(255, 0x4d, 0x96, 0xff)); break;
                case "sad":    palette = (Color.FromArgb(255, 0x1a, 0x1a, 0x2e), Color.FromArgb(255, 0x8a, 0x8a, 0xd6)); break;
                default:       palette = (Color.FromArgb(255, 0x12, 0x12, 0x12), Color.FromArgb(255, 0x28, 0x28, 0x28)); break;
            }

            // Deterministic shape layout per name so the same playlist gets the same cover.
            var rng = new Random((playlistName ?? string.Empty).GetHashCode());

            using (var bitmap = new Bitmap(size, size, PixelFormat.Format24bppRgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;

                    // Background gradient (top-left → bottom-right)
                    var rect = new Rectangle(0, 0, size, size);
                    using (var bg = new LinearGradientBrush(rect, palette.start, palette.end, 135f))
                    {
                        g.FillRectangle(bg, rect);
                    }

                    // 3–5 semi-transparent shapes
                    int shapeCount = 3 + rng.Next(0, 3);
                    for (int i = 0; i < shapeCount; i++)
                    {
                        int alpha = 40 + rng.Next(0, 60);
                        var fill = Color.FromArgb(alpha, 255, 255, 255);
                        int w = 120 + rng.Next(0, 240);
                        int h = 120 + rng.Next(0, 240);
                        int x = rng.Next(-60, size - 60);
                        int y = rng.Next(-60, size - 60);

                        using (var brush = new SolidBrush(fill))
                        {
                            if (i % 2 == 0)
                            {
                                g.FillEllipse(brush, x, y, w, h);
                            }
                            else
                            {
                                // Tilted triangle
                                var pts = new[]
                                {
                                    new Point(x, y),
                                    new Point(x + w, y + rng.Next(-40, 40)),
                                    new Point(x + rng.Next(-30, 30), y + h)
                                };
                                g.FillPolygon(brush, pts);
                            }
                        }
                    }

                    // Playlist name (bold, two lines max, centered horizontally near bottom)
                    string fontFamily = EnvReader.CoverArtFontFamily ?? "Segoe UI";
                    string safeName = (playlistName ?? "Moodify").Trim();
                    if (safeName.Length > 60) safeName = safeName.Substring(0, 57) + "…";

                    using (var font = SafeFont(fontFamily, 28f, FontStyle.Bold))
                    using (var watermarkFont = SafeFont(fontFamily, 8f, FontStyle.Regular))
                    using (var textBrush = new SolidBrush(Color.White))
                    using (var watermarkBrush = new SolidBrush(Color.FromArgb(0x66, 0xff, 0xff, 0xff)))
                    {
                        var nameRect = new RectangleF(20, size - 140, size - 40, 110);
                        var nameFmt = new StringFormat
                        {
                            Alignment = StringAlignment.Center,
                            LineAlignment = StringAlignment.Far,
                            Trimming = StringTrimming.EllipsisCharacter,
                            FormatFlags = StringFormatFlags.LineLimit
                        };
                        g.DrawString(safeName, font, textBrush, nameRect, nameFmt);

                        var watermarkRect = new RectangleF(0, 10, size - 16, 20);
                        var watermarkFmt = new StringFormat
                        {
                            Alignment = StringAlignment.Far,
                            LineAlignment = StringAlignment.Near
                        };
                        g.DrawString("Moodify AI", watermarkFont, watermarkBrush, watermarkRect, watermarkFmt);
                    }
                }

                using (var ms = new MemoryStream())
                {
                    var jpegEncoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(c => c.MimeType == "image/jpeg");
                    if (jpegEncoder == null)
                    {
                        // Fallback to default Save (still JPEG-like via image format)
                        bitmap.Save(ms, ImageFormat.Jpeg);
                    }
                    else
                    {
                        using (var encoderParams = new EncoderParameters(1))
                        {
                            encoderParams.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 85L);
                            bitmap.Save(ms, jpegEncoder, encoderParams);
                        }
                    }
                    return Convert.ToBase64String(ms.ToArray());
                }
            }
        }

        private static Font SafeFont(string family, float size, FontStyle style)
        {
            try
            {
                return new Font(family, size, style, GraphicsUnit.Point);
            }
            catch
            {
                // GenericSansSerif is always available; protects against missing fonts on hardened hosts.
                return new Font(FontFamily.GenericSansSerif, size, style, GraphicsUnit.Point);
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
