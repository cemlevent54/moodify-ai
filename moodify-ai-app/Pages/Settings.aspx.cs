using System;
using System.Web;
using moodify_ai_app.Infrastructure;
using NLog;

namespace moodify_ai_app.Pages
{
    public partial class Settings : System.Web.UI.Page
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        protected void Page_Load(object sender, EventArgs e)
        {
            var authHelper = new AuthHelper(Context);
            var user = authHelper.GetCurrentUser();

            if (user != null)
            {
                lblUsername.InnerText = user.Username;
                _logger.Info($"Settings page loaded for user: {user.Username}");
            }
        }
    }
}
