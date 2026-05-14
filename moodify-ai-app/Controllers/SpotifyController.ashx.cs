using System;
using System.Web;
using Newtonsoft.Json;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using moodify_ai_app.Repositories;
using NLog;

namespace moodify_ai_app.Controllers
{
    public class SpotifyController : IHttpHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly SpotifyService _spotifyService = new SpotifyService();
        private readonly UserRepository _userRepository = new UserRepository();

        public void ProcessRequest(HttpContext context)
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
                context.Response.Write(JsonConvert.SerializeObject(ApiResponse<object>.CreateError("Bir hata oluştu.")));
            }
        }

        private void HandleAuthorize(HttpContext context, CurrentUser user)
        {
            // Session'ı doldur (callback'in tanıması için)
            if (context.Session != null)
            {
                context.Session["UserId"] = user.UserId;
                context.Session["Username"] = user.Username;
            }

            string state = Guid.NewGuid().ToString();
            string authUrl = _spotifyService.GetSpotifyAuthUrl(state);

            // Eğer query string'de 'redirect=true' varsa doğrudan yönlendir
            if (context.Request.QueryString["redirect"] == "true")
            {
                context.Response.ContentType = "text/html";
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

        public bool IsReusable => false;
    }
}
