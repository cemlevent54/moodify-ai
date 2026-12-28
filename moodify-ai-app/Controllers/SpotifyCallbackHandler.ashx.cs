using System;
using System.Web;
using System.Threading.Tasks;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using NLog;

namespace moodify_ai_app.Controllers
{
    public class SpotifyCallbackHandler : HttpTaskAsyncHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly SpotifyService _spotifyService = SpotifyService.Create();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            if (DemoMode.IsEnabled)
            {
                context.Response.Redirect("/settings"); // OAuth never runs in demo mode
                return;
            }

            var code = context.Request.QueryString["code"];
            var state = context.Request.QueryString["state"];
            var error = context.Request.QueryString["error"];
            var errorDescription = context.Request.QueryString["error_description"];

            // Tanı için tüm query string'i dump et (token/code dışı)
            var queryDump = new System.Text.StringBuilder();
            foreach (string key in context.Request.QueryString.AllKeys)
            {
                if (key == null) continue;
                // code parametresi tek kullanımlık ama yine de loglamayalım
                string val = key.Equals("code", StringComparison.OrdinalIgnoreCase)
                    ? $"<{(context.Request.QueryString[key] ?? "").Length} chars>"
                    : context.Request.QueryString[key];
                queryDump.Append($"{key}={val}; ");
            }
            _logger.Info($"Spotify callback received. Host={context.Request.Url.Host}:{context.Request.Url.Port} Scheme={context.Request.Url.Scheme} Query=[ {queryDump} ]");

            if (!string.IsNullOrEmpty(error))
            {
                _logger.Error(
                    $"Spotify callback returned error. error='{error}', error_description='{errorDescription}'. " +
                    $"This came directly from Spotify's authorize endpoint. " +
                    $"Olası sebepler: (1) app development modunda ve kullanıcı whitelist'te değil, " +
                    $"(2) scope listesinde dashboard'ta tanımsız bir scope istendi, " +
                    $"(3) Spotify tarafı geçici sorunu (15 dk sonra tekrar dene), " +
                    $"(4) redirect_uri dashboard ile birebir uyuşmuyor.");
                context.Response.Redirect($"/settings?error=spotify_denied&detail={Uri.EscapeDataString(errorDescription ?? error)}");
                return;
            }

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(state))
            {
                _logger.Warn($"Spotify callback missing code or state. code_present={!string.IsNullOrEmpty(code)}, state_present={!string.IsNullOrEmpty(state)}");
                context.Response.Redirect("/settings?error=invalid_callback");
                return;
            }

            // CSRF Koruması: State doğrulaması
            var stateCookie = context.Request.Cookies["SpotifyState"];
            if (stateCookie == null || string.IsNullOrEmpty(stateCookie.Value) || stateCookie.Value != state)
            {
                _logger.Error("Spotify callback rejected: State mismatch or state cookie expired.");
                context.Response.Redirect("/settings?error=state_mismatch");
                return;
            }

            // Kullanılmış state cookie'sini temizle
            bool isLocal = context.Request.IsLocal || context.Request.Url.Host == "localhost" || context.Request.Url.Host == "127.0.0.1" || context.Request.Url.Host == "::1";
            var clearCookie = new HttpCookie("SpotifyState")
            {
                HttpOnly = true,
                Secure = !isLocal || context.Request.IsSecureConnection,
                SameSite = SameSiteMode.Lax,
                Expires = DateTime.UtcNow.AddDays(-1),
                Path = "/"
            };
            context.Response.Cookies.Add(clearCookie);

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

                // Profil görselini al (mevcutsa ilk resmi kullan — Spotify yüksek çözünürlüğü
                // genelde liste başında döndürür). Repository COALESCE kullandığı için null'a
                // izin verilir: kullanıcı sonradan resmini kaldırırsa eski değer korunur.
                string avatarUrl = (spotifyProfile.Images != null && spotifyProfile.Images.Count > 0)
                    ? spotifyProfile.Images[0].Url
                    : null;

                // Veritabanına kaydet (Kritik: Spotify ID'sini kaydetmeliyiz, DisplayName ise
                // sadece UI gösterimi için cache'leniyor — kimlik olarak kullanılamaz).
                // C-S-R standardı gereği repository yerine servisi çağırıyoruz.
                bool success = _spotifyService.UpdateSpotifyTokens(
                    currentUser.UserId,
                    spotifyProfile.Id,
                    tokens.RefreshToken,
                    spotifyProfile.DisplayName,
                    avatarUrl,
                    tokens.Scope);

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
                string correlationId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Error processing Spotify callback.");
                context.Response.Redirect($"/settings?error=processing_failed&code={correlationId}", false);
                context.ApplicationInstance.CompleteRequest();
            }
        }
    }
}
