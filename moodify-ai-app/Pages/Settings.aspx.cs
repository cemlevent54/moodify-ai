using System;
using System.Web;
using moodify_ai_app.Repositories;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using NLog;

namespace moodify_ai_app.Pages
{
    public partial class Settings : System.Web.UI.Page
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly UserRepository _userRepository = new UserRepository();
        private readonly SpotifyService _spotifyService = new SpotifyService();

        protected void Page_Load(object sender, EventArgs e)
        {
            var authHelper = new AuthHelper(Context);
            var user = authHelper.GetCurrentUser();

            if (user != null)
            {
                lblUsername.InnerText = user.Username;
                _logger.Info($"Settings page loaded for user: {user.Username}");

                // Spotify durumunu kontrol et
                var status = _userRepository.GetSpotifyStatus(user.UserId);
                if (status.IsConnected)
                {
                    litSpotifyBadge.Text = "<span class='status-badge status-connected'>Bağlı</span>";
                    litBtnText.Text = "Hesabı Güncelle";

                    // DİNAMİK ÇEKİM: Refresh token varsa profil bilgilerini çek
                    RegisterAsyncTask(new System.Web.UI.PageAsyncTask(async () => {
                        try {
                            var rt = _userRepository.GetRefreshToken(user.UserId);
                            if (!string.IsNullOrEmpty(rt)) {
                                var tokens = await _spotifyService.RefreshAccessTokenAsync(rt);
                                var profile = await _spotifyService.GetUserProfileAsync(tokens.AccessToken);
                                
                                lblSpotifyUsername.InnerText = profile.DisplayName ?? profile.Id;
                                if (profile.Images != null && profile.Images.Count > 0) {
                                    imgSpotifyAvatar.Src = profile.Images[0].Url;
                                    imgSpotifyAvatar.Style["display"] = "block";
                                }
                            }
                        } catch (Exception ex) {
                            _logger.Error(ex, "Error fetching dynamic Spotify profile");
                            lblSpotifyUsername.InnerText = status.SpotifyUsername ?? "Bağlı";
                        }
                    }));
                }
                else
                {
                    litSpotifyBadge.Text = "<span class='status-badge status-disconnected'>Bağlı Değil</span>";
                    imgSpotifyAvatar.Style["display"] = "none";
                }
            }
        }

        protected void btnConnectSpotify_Click(object sender, EventArgs e)
        {
            var authHelper = new AuthHelper(Context);
            var user = authHelper.GetCurrentUser();

            if (user != null)
            {
                // Store in session for the callback handler to find
                Session["UserId"] = user.UserId;
                Session["Username"] = user.Username;
            }

            // Generate State
            string state = Guid.NewGuid().ToString();
            
            // Redirect to Spotify Auth
            string authUrl = _spotifyService.GetSpotifyAuthUrl(state);
            Response.Redirect(authUrl);
        }
    }
}
