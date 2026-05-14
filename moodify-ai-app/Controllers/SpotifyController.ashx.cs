using System;
using System.Web;
using Newtonsoft.Json;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using moodify_ai_app.Repositories;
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
        private readonly UserRepository _userRepository = new UserRepository();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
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
                else
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 404;
                    context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Endpoint bulunamadı.")));
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in SpotifyController");
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 500;
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Bir hata oluştu: " + ex.Message)));
            }
        }

        private void HandleAuthorize(HttpContext context, CurrentUser user)
        {
            if (context.Session != null)
            {
                context.Session["UserId"] = user.UserId;
            }

            string state = Guid.NewGuid().ToString();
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
            var status = _userRepository.GetSpotifyStatus(user.UserId);
            context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateSuccess(new
            {
                isConnected = status.IsConnected,
                spotifyUsername = status.SpotifyUsername
            })));
        }

        private async Task<string> GetValidAccessToken(Guid userId)
        {
            var status = _userRepository.GetSpotifyStatus(userId);
            if (!status.IsConnected) return null;

            // In a real app, we'd store the access token and expiry in DB/Session.
            // For now, we refresh it every time to be safe, or we could optimize later.
            var tokens = await _spotifyService.RefreshAccessTokenAsync(status.RefreshToken);
            return tokens.AccessToken;
        }

        private async Task HandleMatchSongs(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";
            
            var accessToken = await GetValidAccessToken(user.UserId);
            if (string.IsNullOrEmpty(accessToken))
            {
                context.Response.Write(JsonConvert.SerializeObject(new { success = false, message = "Spotify bağlı değil." }));
                return;
            }

            string json;
            using (var reader = new StreamReader(context.Request.InputStream))
            {
                json = await reader.ReadToEndAsync();
            }

            var request = JsonConvert.DeserializeObject<dynamic>(json);
            List<string> songs = request.songs.ToObject<List<string>>();
            
            var results = new List<object>();
            foreach (var song in songs)
            {
                var uri = await _spotifyService.SearchTrackAsync(accessToken, song);
                results.Add(new { originalName = song, uri = uri, found = uri != null });
            }

            context.Response.Write(JsonConvert.SerializeObject(new { success = true, results = results }));
        }

        private async Task HandleSavePlaylist(HttpContext context, CurrentUser user)
        {
            context.Response.ContentType = "application/json";
            
            var accessToken = await GetValidAccessToken(user.UserId);
            var status = _userRepository.GetSpotifyStatus(user.UserId);

            if (string.IsNullOrEmpty(accessToken))
            {
                context.Response.Write(JsonConvert.SerializeObject(new { success = false, message = "Spotify bağlı değil." }));
                return;
            }

            string json;
            using (var reader = new StreamReader(context.Request.InputStream))
            {
                json = await reader.ReadToEndAsync();
            }

            var request = JsonConvert.DeserializeObject<dynamic>(json);
            string customName = request.customName;
            List<string> uris = request.matchedUris.ToObject<List<string>>();

            _logger.Info($"Attempting to create and populate playlist for user {user.UserId}");

            try
            {
                // Tek bir servis çağrısı ile hem oluşturma hem de ekleme yapıyoruz
                var playlistId = await _spotifyService.CreateFullPlaylistAsync(accessToken, customName, uris);

                context.Response.Write(JsonConvert.SerializeObject(new { 
                    success = true, 
                    message = "",
                    data = new { 
                        spotifyUrl = $"https://open.spotify.com/playlist/{playlistId}" 
                    } 
                }));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Failed to create full playlist flow");
                context.Response.Write(JsonConvert.SerializeObject(new { 
                    success = false, 
                    message = $"İşlem başarısız: {ex.Message}" 
                }));
            }
        }
    }
}
