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
        private readonly SpotifyService _spotifyService = new SpotifyService();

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

            string authUrl = _spotifyService.GetSpotifyAuthUrl(state);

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

        private void HandleStatus(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";
            var status = _spotifyService.GetSpotifyStatus(user.UserId);
            context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new
            {
                isConnected        = status.IsConnected,
                spotifyUsername    = status.SpotifyUsername,
                spotifyDisplayName = status.SpotifyDisplayName,
                spotifyAvatarUrl   = status.SpotifyAvatarUrl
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
}
