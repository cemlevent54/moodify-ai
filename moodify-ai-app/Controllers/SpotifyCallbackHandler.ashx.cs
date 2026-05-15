using System;
using System.Web;
using System.Threading.Tasks;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using moodify_ai_app.Repositories;
using NLog;

namespace moodify_ai_app.Controllers
{
    public class SpotifyCallbackHandler : HttpTaskAsyncHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly SpotifyService _spotifyService = new SpotifyService();
        private readonly UserRepository _userRepository = new UserRepository();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            var code = context.Request.QueryString["code"];
            var state = context.Request.QueryString["state"];
            var error = context.Request.QueryString["error"];

            if (!string.IsNullOrEmpty(error))
            {
                _logger.Error($"Spotify callback error: {error}");
                context.Response.Redirect("/settings?error=spotify_denied");
                return;
            }

            if (string.IsNullOrEmpty(code))
            {
                context.Response.Redirect("/settings?error=no_code");
                return;
            }

            try
            {
                // Mevcut kullanıcıyı bul
                var authHelper = new AuthHelper(context);
                var currentUser = authHelper.GetCurrentUser();

                if (currentUser == null)
                {
                    _logger.Warn("Spotify callback received but no user is logged in.");
                    context.Response.Redirect("/login");
                    return;
                }

                // Kodu token ile takas et
                var tokens = await _spotifyService.ExchangeCodeForTokensAsync(code);

                // Spotify kullanıcı bilgisini al
                var spotifyProfile = await _spotifyService.GetUserProfileAsync(tokens.AccessToken);
                
                string spotifyDisplayName = !string.IsNullOrEmpty(spotifyProfile.DisplayName) 
                    ? spotifyProfile.DisplayName 
                    : spotifyProfile.Id;

                // Veritabanına kaydet (Kritik: Spotify ID'sini kaydetmeliyiz, DisplayName değil)
                bool success = _userRepository.UpdateSpotifyTokens(currentUser.UserId, spotifyProfile.Id, tokens.RefreshToken);

                if (success)
                {
                    context.Response.Redirect("/settings?status=spotify_connected", false);
                }
                else
                {
                    context.Response.Redirect("/settings?error=db_update_failed", false);
                }
                context.ApplicationInstance.CompleteRequest();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error processing Spotify callback");
                context.Response.Redirect("/settings?error=processing_failed", false);
                context.ApplicationInstance.CompleteRequest();
            }
        }
    }
}
