using System;
using System.Web;
using Newtonsoft.Json;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using NLog;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace moodify_ai_app.Controllers
{
    public class SpotifyController : HttpTaskAsyncHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly SpotifyService _spotifyService = SpotifyService.Create();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            // CC.4 — issue/echo X-Request-Id for correlation across server + client logs.
            string requestId = RequestContext.EnsureRequestId(context);
            try
            {
                string path = context.Request.Path.ToLower();

                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();

                if (user == null)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 401;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Oturum açmanız gerekiyor.")));
                    return;
                }

                if (path.EndsWith("/api/spotify/authorize"))
                {
                    HandleAuthorize(context, user);
                }
                else if (path.EndsWith("/api/spotify/status"))
                {
                    HandleStatus(context, user);
                }
                else if (path.EndsWith("/api/spotify/match-songs"))
                {
                    await HandleMatchSongs(context, user);
                }
                else if (path.EndsWith("/api/spotify/save-playlist"))
                {
                    await HandleSavePlaylist(context, user);
                }
                else if (path.EndsWith("/api/spotify/search"))
                {
                    await HandleSearchTracks(context, user);
                }
                else if (path.EndsWith("/api/spotify/token"))
                {
                    await HandleGetToken(context, user);
                }
                else if (path.EndsWith("/api/spotify/playlist-tracks/remove"))
                {
                    await HandleRemovePlaylistTracks(context, user);
                }
                else if (path.EndsWith("/api/spotify/playlist-tracks"))
                {
                    await HandleGetPlaylistTracks(context, user);
                }
                else if (path.EndsWith("/api/spotify/player/play"))
                {
                    await HandlePlayerPlay(context, user);
                }
                else if (DemoMode.IsEnabled && path.EndsWith("/api/spotify/demo-cover"))
                {
                    HandleDemoCover(context);
                }
                else
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 404;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Endpoint bulunamadı.")));
                }
            }
            catch (Exception ex)
            {
                string correlationId = requestId ?? Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                context.Response.ContentType = "application/json";
                if (ex is Npgsql.NpgsqlException || ex is TimeoutException)
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Database connection or query failed in SpotifyController.");
                    context.Response.StatusCode = 503;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError($"Veritabanı bağlantısı sağlanamadı. Lütfen daha sonra tekrar deneyiniz. (Hata Kodu: {correlationId})")));
                }
                else if (ex.Message.Contains("Spotify") || ex is System.Net.Http.HttpRequestException)
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] External Spotify API dependency failed in SpotifyController.");
                    context.Response.StatusCode = 502;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError($"Spotify API bağlantısı başarısız oldu. Lütfen daha sonra tekrar deneyiniz. (Hata Kodu: {correlationId})")));
                }
                else
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Unexpected error in SpotifyController.");
                    context.Response.StatusCode = 500;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError($"Spotify işlemleri sırasında beklenmeyen bir hata oluştu. (Hata Kodu: {correlationId})")));
                }
            }
        }

        private void HandleAuthorize(HttpContext context, CurrentUser user)
        {
            string state = Guid.NewGuid().ToString("N");
            bool isLocal = context.Request.IsLocal || context.Request.Url.Host == "localhost" || context.Request.Url.Host == "127.0.0.1" || context.Request.Url.Host == "::1";
            // CSRF Koruması: State değerini güvenli bir HttpOnly Cookie'de sakla
            var stateCookie = new HttpCookie("SpotifyState", state)
            {
                HttpOnly = true,
                Secure = !isLocal || context.Request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Expires = DateTime.UtcNow.AddMinutes(10), // 10 dakika geçerli
                Path = "/"
            };
            context.Response.Cookies.Add(stateCookie);

            string customScopes = null;
            if (context.Request.HttpMethod == "POST")
            {
                using (var reader = new System.IO.StreamReader(context.Request.InputStream, System.Text.Encoding.UTF8))
                {
                    string body = reader.ReadToEnd();
                    if (!string.IsNullOrEmpty(body))
                    {
                        try
                        {
                            var reqObj = JsonConvert.DeserializeObject<SpotifyAuthorizeRequest>(body);
                            if (reqObj != null && reqObj.Features != null && reqObj.Features.Count > 0)
                            {
                                var scopeList = new List<string> { "user-read-private", "user-read-email" }; // baseline
                                foreach (var feature in reqObj.Features)
                                {
                                    if (feature == "playlists")
                                        scopeList.AddRange(new[] { "playlist-modify-public", "playlist-modify-private", "playlist-read-private", "playlist-read-collaborative" });
                                    else if (feature == "player")
                                        scopeList.AddRange(new[] { "streaming", "user-modify-playback-state", "user-read-playback-state" });
                                    else if (feature == "cover")
                                        scopeList.Add("ugc-image-upload");
                                    else if (feature == "library")
                                        scopeList.AddRange(new[] { "user-library-modify", "user-library-read" });
                                }
                                customScopes = string.Join(" ", scopeList);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.Warn(ex, "Error parsing SpotifyAuthorizeRequest body");
                        }
                    }
                }
            }

            string authUrl = _spotifyService is Demo.DemoSpotifyService demo
                ? demo.Connect(user.UserId)
                : _spotifyService.GetSpotifyAuthUrl(state, customScopes);

            if (context.Request.QueryString["redirect"] == "true")
            {
                context.Response.Redirect(authUrl, false);
                context.ApplicationInstance.CompleteRequest();
            }
            else
            {
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new { url = authUrl })));
            }
        }

        // GET /api/spotify/demo-cover?playlistId={id} — demo mode only
        private static void HandleDemoCover(HttpContext context)
        {
            byte[] cover = Demo.DemoSpotifyService.GetCover(context.Request.QueryString["playlistId"]);
            if (cover == null)
            {
                context.Response.StatusCode = 404;
                return;
            }
            context.Response.ContentType = "image/jpeg";
            context.Response.BinaryWrite(cover);
        }

        private void HandleStatus(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";
            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            bool needsReauthorization = false;
            if (status.IsConnected)
            {
                needsReauthorization = _spotifyService.CheckNeedsReauthorization(status.SpotifyScopes);
            }

            context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new
            {
                isConnected        = status.IsConnected,
                spotifyUsername    = status.SpotifyUsername,
                spotifyDisplayName = status.SpotifyDisplayName,
                spotifyAvatarUrl   = status.SpotifyAvatarUrl,
                needsReauthorization = needsReauthorization,
                spotifyScopes      = status.SpotifyScopes
            })));
        }

        private async Task HandleMatchSongs(HttpContext context, CurrentUser user)
        {
            try
            {
                string json;
                using (var reader = new StreamReader(context.Request.InputStream))
                {
                    json = await reader.ReadToEndAsync();
                }

                // Rate Limiting: Abuse ve API maliyet koruması (Kullanıcı başına dakikada max 10 istek)
                if (RateLimiter.IsLimitExceeded($"spotify_match_{user.UserId}", 10, 60))
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 429;
                    context.Response.Headers.Add("Retry-After", "60");
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok hızlı şarkı eşleştirme isteği gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz.")));
                    return;
                }

                var request = JsonConvert.DeserializeObject<dynamic>(json);
                if (request == null || request.songs == null)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Şarkı listesi alanı zorunludur.")));
                    return;
                }

                List<string> songs = request.songs.ToObject<List<string>>();

                // Girdi Sınırları ve Abuse Koruması
                if (songs == null || songs.Count == 0)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Şarkı listesi boş olamaz.")));
                    return;
                }

                if (songs.Count > 50)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Tek seferde en fazla 50 şarkı eşleştirilebilir.")));
                    return;
                }

                var results = await _spotifyService.MatchSongsAsync(user.UserId, songs);
                
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new { results = results })));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Error matching songs for user {user.UserId}");
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Şarkı eşleştirme sırasında beklenmeyen bir hata oluştu.")));
            }
        }

        // Phase 3.A.1 — GET /api/spotify/token
        // Returns a short-lived access token to bootstrap the Web Playback SDK.
        // Token is NEVER logged (only userId).
        private async Task HandleGetToken(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";

            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            if (!status.IsConnected)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify hesabınız bağlı değil.")));
                return;
            }

            // Check if player permissions are missing
            if (_spotifyService.CheckNeedsReauthorization(status.SpotifyScopes) && 
                (string.IsNullOrEmpty(status.SpotifyScopes) || !status.SpotifyScopes.Contains("streaming")))
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("SPOTIFY_PLAYBACK_SCOPES_MISSING")));
                return;
            }

            // SDK reconnect spam guard
            if (RateLimiter.IsLimitExceeded($"spotify_token_{user.UserId}", 20, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok hızlı token isteği. Lütfen biraz bekleyip tekrar deneyiniz.")));
                return;
            }

            try
            {
                var (accessToken, expiresIn) = await _spotifyService.GetValidAccessTokenWithExpiryAsync(user.UserId);
                if (string.IsNullOrEmpty(accessToken))
                {
                    context.Response.StatusCode = 403;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify erişim anahtarı yenilenemedi. Lütfen Spotify bağlantınızı tazeleyin.")));
                    return;
                }

                _logger.Info($"Token issued for user {user.UserId} (expiresIn={expiresIn}s)");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new {
                    accessToken = accessToken,
                    expiresIn   = expiresIn
                })));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Failed to issue Spotify token for user {user.UserId}");
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify token alınamadı.")));
            }
        }

        // POST /api/spotify/player/play — proxy PUT /v1/me/player/play (Web Playback SDK)
        private async Task HandlePlayerPlay(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";

            if (!string.Equals(context.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = 405;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("POST gerekli.")));
                return;
            }

            string body;
            using (var reader = new StreamReader(context.Request.InputStream))
                body = await reader.ReadToEndAsync();

            moodify_ai_app.DTOs.Spotify.PlayerPlayRequest dto;
            try
            {
                dto = JsonConvert.DeserializeObject<moodify_ai_app.DTOs.Spotify.PlayerPlayRequest>(body);
            }
            catch
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Geçersiz JSON.")));
                return;
            }

            if (dto == null)
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Geçersiz JSON.")));
                return;
            }

            string deviceId = dto.DeviceId;
            string contextUri = dto.ContextUri;
            string trackUri = dto.TrackUri;
            int? offsetIndex = dto.OffsetIndex;

            IList<string> trackUris = null;
            if (dto.Uris != null && dto.Uris.Count > 0)
            {
                trackUris = dto.Uris
                    .Where(u => !string.IsNullOrWhiteSpace(u))
                    .Select(u => u.Trim())
                    .ToList();
                if (trackUris.Count == 0) trackUris = null;
            }

            if (string.IsNullOrWhiteSpace(deviceId))
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("deviceId gerekli.")));
                return;
            }

            bool hasPlayTarget = !string.IsNullOrWhiteSpace(contextUri)
                || (trackUris != null && trackUris.Count > 0);
            if (!hasPlayTarget)
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("contextUri veya uris gerekli.")));
                return;
            }

            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            if (!status.IsConnected)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify hesabınız bağlı değil.")));
                return;
            }

            if (RateLimiter.IsLimitExceeded($"spotify_player_play_{user.UserId}", 30, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok fazla oynatma isteği. Lütfen bekleyin.")));
                return;
            }

            try
            {
                var ok = await _spotifyService.StartPlaybackForUserAsync(
                    user.UserId,
                    deviceId.Trim(),
                    string.IsNullOrWhiteSpace(contextUri) ? null : contextUri.Trim(),
                    offsetIndex,
                    string.IsNullOrWhiteSpace(trackUri) ? null : trackUri.Trim(),
                    trackUris);

                if (!ok)
                {
                    context.Response.StatusCode = 502;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify oynatma başlatılamadı.")));
                    return;
                }

                _logger.Info($"Player play ok. userId={user.UserId}, deviceId={deviceId}, contextUri={contextUri}");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new { ok = true })));
            }
            catch (InvalidOperationException ex)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Player play failed user={user.UserId}");
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Oynatma isteği işlenemedi.")));
            }
        }

        // POST /api/spotify/playlist-tracks/remove — body: { playlistId, sessionId, trackUris: [] }
        private async Task HandleRemovePlaylistTracks(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";

            if (!string.Equals(context.Request.HttpMethod, "POST", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = 405;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("POST gerekli.")));
                return;
            }

            string body;
            using (var reader = new StreamReader(context.Request.InputStream))
                body = await reader.ReadToEndAsync();

            moodify_ai_app.DTOs.Spotify.RemovePlaylistTracksRequest dto;
            try
            {
                dto = JsonConvert.DeserializeObject<moodify_ai_app.DTOs.Spotify.RemovePlaylistTracksRequest>(body);
            }
            catch
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Geçersiz JSON.")));
                return;
            }

            if (dto == null)
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Geçersiz JSON.")));
                return;
            }

            string playlistId = dto.PlaylistId;
            string sessionIdStr = dto.SessionId;
            if (string.IsNullOrWhiteSpace(playlistId) || string.IsNullOrWhiteSpace(sessionIdStr))
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("playlistId ve sessionId gerekli.")));
                return;
            }

            if (!Guid.TryParse(sessionIdStr, out Guid sessionId))
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Geçersiz sessionId.")));
                return;
            }

            playlistId = playlistId.Trim().Split('?')[0];

            var chatRepo = new moodify_ai_app.Repositories.ChatRepository();
            if (!chatRepo.IsSessionSpotifyPlaylistForUser(sessionId, user.UserId, playlistId))
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Bu playlist bu sohbete ait değil.")));
                return;
            }

            var trackUris = (dto.TrackUris ?? new List<string>())
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (trackUris.Count == 0)
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("trackUris boş olamaz.")));
                return;
            }

            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            if (!status.IsConnected)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify hesabınız bağlı değil.")));
                return;
            }

            if (RateLimiter.IsLimitExceeded($"spotify_playlist_remove_{user.UserId}", 20, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok fazla silme isteği. Lütfen bekleyin.")));
                return;
            }

            try
            {
                var ok = await _spotifyService.RemoveTracksFromPlaylistForUserAsync(user.UserId, playlistId, trackUris);
                if (!ok)
                {
                    context.Response.StatusCode = 502;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(
                        "Spotify playlist'ten şarkı kaldırılamadı. playlist-modify izinleri için hesabı yeniden bağlayın.")));
                    return;
                }

                if (!string.IsNullOrWhiteSpace(dto.TrackName))
                {
                    chatRepo.RemoveSongFromSessionDrafts(sessionId, dto.TrackName, dto.TrackArtist ?? "");
                }

                _logger.Info($"Playlist track removed. userId={user.UserId}, playlistId={playlistId}, count={trackUris.Count}");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new { removed = trackUris.Count })));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Remove playlist tracks failed user={user.UserId}");
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Şarkı kaldırma işlemi başarısız.")));
            }
        }

        // GET /api/spotify/playlist-tracks?playlistId={id}&limit={n}
        private async Task HandleGetPlaylistTracks(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";

            string playlistId = context.Request.QueryString["playlistId"];
            if (string.IsNullOrWhiteSpace(playlistId))
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("playlistId gerekli.")));
                return;
            }
            playlistId = playlistId.Trim().Split('?')[0];

            int limit = 50;
            int.TryParse(context.Request.QueryString["limit"], out limit);
            if (limit <= 0) limit = 50;
            if (limit > 50) limit = 50;

            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            if (!status.IsConnected)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify hesabınız bağlı değil.")));
                return;
            }

            if (RateLimiter.IsLimitExceeded($"spotify_playlist_tracks_{user.UserId}", 30, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok fazla istek. Lütfen biraz bekleyin.")));
                return;
            }

            string sessionIdStr = context.Request.QueryString["sessionId"];
            Guid sessionId = Guid.Empty;
            Guid.TryParse(sessionIdStr, out sessionId);

            try
            {
                var spotifyResult = await _spotifyService.GetPlaylistTracksForUserAsync(user.UserId, playlistId, limit);
                var tracks = spotifyResult.Tracks ?? new List<moodify_ai_app.DTOs.Spotify.SpotifyTrack>();

                // 403: sohbet DB listesini gösterme — Spotify ile panel listesi karışmasın
                if (spotifyResult.Forbidden)
                {
                    context.Response.StatusCode = 403;
                    var detail = string.IsNullOrWhiteSpace(spotifyResult.ForbiddenHint)
                        ? "Spotify Developer Dashboard → User Management allow list ve playlist sahipliğini kontrol et."
                        : spotifyResult.ForbiddenHint;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(
                        "Spotify playlist okunamadı. " + detail)));
                    return;
                }

                _logger.Info($"Playlist tracks ok. userId={user.UserId}, playlistId={playlistId}, count={tracks.Count}, source=spotify");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new
                {
                    tracks = tracks,
                    source = "spotify",
                    spotifyReconnectRecommended = false
                })));
            }
            catch (InvalidOperationException ex)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Playlist tracks failed user={user.UserId} playlistId={playlistId}");
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Playlist şarkıları yüklenemedi.")));
            }
        }

        // Phase 2.A.3 — GET /api/spotify/search?q={query}&limit={n}
        private async Task HandleSearchTracks(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";

            string query = context.Request.QueryString["q"];
            if (string.IsNullOrWhiteSpace(query))
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Arama sorgusu boş olamaz.")));
                return;
            }
            query = query.Trim();
            if (query.Length > 200)
            {
                context.Response.StatusCode = 400;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Arama sorgusu çok uzun.")));
                return;
            }

            int limit = 5;
            int.TryParse(context.Request.QueryString["limit"], out limit);
            if (limit <= 0) limit = 5;
            if (limit > 20) limit = 20;

            // Verify Spotify is connected before we issue API calls
            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            if (!status.IsConnected)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify hesabınız bağlı değil.")));
                return;
            }

            // Rate limit: 30 / 60s per user
            if (RateLimiter.IsLimitExceeded($"spotify_search_{user.UserId}", 30, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok hızlı arama isteği gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz.")));
                return;
            }

            try
            {
                var tracks = await _spotifyService.SearchTracksMultiForUserAsync(user.UserId, query, limit);
                _logger.Info($"Spotify search ok. userId={user.UserId}, q='{query}', limit={limit}, results={tracks?.Count ?? 0}");
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new { tracks = tracks })));
            }
            catch (InvalidOperationException ex)
            {
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Spotify search failed for user {user.UserId}, q='{query}'");
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Spotify aramaları sırasında beklenmeyen bir hata oluştu.")));
            }
        }

        private async Task HandleSavePlaylist(HttpContext context, CurrentUser user)
        {
            try
            {
                string json;
                using (var reader = new StreamReader(context.Request.InputStream))
                {
                    json = await reader.ReadToEndAsync();
                }

                // Rate Limiting: Abuse ve API maliyet koruması (Kullanıcı başına dakikada max 5 istek)
                if (RateLimiter.IsLimitExceeded($"spotify_save_{user.UserId}", 5, 60))
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 429;
                    context.Response.Headers.Add("Retry-After", "60");
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çok hızlı çalma listesi kaydetme isteği gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz.")));
                    return;
                }

                var request = JsonConvert.DeserializeObject<dynamic>(json);
                if (request == null || request.matchedUris == null)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Şarkı adresleri zorunludur.")));
                    return;
                }

                string customName = request.customName != null ? ((string)request.customName)?.Trim() : null;
                List<string> uris = request.matchedUris.ToObject<List<string>>();
                string draftIdStr = request.draftId != null ? request.draftId.ToString() : null;

                if (uris == null || uris.Count == 0)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Kaydedilecek şarkı bulunamadı.")));
                    return;
                }

                if (uris.Count > 50)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çalma listesine tek seferde en fazla 50 şarkı kaydedilebilir.")));
                    return;
                }

                string spotifyUrl;

                // draftId varsa session'ın ana playlist'ine yönlendir (tekrar playlist oluşturmadan ekle)
                if (Guid.TryParse(draftIdStr, out Guid draftId) && draftId != Guid.Empty)
                {
                    var chatService = new ChatService();
                    spotifyUrl = await chatService.SavePlaylistToSessionAsync(user.UserId, draftId, customName, uris);
                }
                else
                {
                    // draftId yoksa eski davranış (geriye dönük uyumluluk)
                    string playlistName = string.IsNullOrWhiteSpace(customName) ? "Moodify Listesi" : customName;
                    var playlistId = await _spotifyService.CreatePlaylistForUserAsync(user.UserId, playlistName, uris);
                    spotifyUrl = $"https://open.spotify.com/playlist/{playlistId}";
                }

                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new {
                    spotifyUrl = spotifyUrl
                }, "Çalma listeniz başarıyla Spotify hesabınıza kaydedildi!")));
            }
            catch (UnauthorizedAccessException ex)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 403;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (KeyNotFoundException ex)
            {
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (InvalidOperationException ex)
            {
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError(ex.Message)));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Error saving playlist for user {user.UserId}");
                context.Response.ContentType = "application/json";
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Çalma listesi kaydedilirken beklenmeyen bir hata oluştu.")));
            }
        }
    }

    public class SpotifyAuthorizeRequest
    {
        [JsonProperty("features")]
        public List<string> Features { get; set; }
    }
}
