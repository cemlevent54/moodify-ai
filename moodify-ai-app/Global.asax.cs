using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Web.Optimization;
using System.Web.Routing;
using System.Web.Security;
using System.Web.SessionState;

namespace moodify_ai_app
{
    public class Global : HttpApplication
    {
        void Application_Start(object sender, EventArgs e)
        {
            // Load .env variables
            string envPath = Server.MapPath("~/.env");
            Infrastructure.EnvReader.Load(envPath);

            // Veritabanı bağlantısını test et ve logla
            Infrastructure.DbConnectionHelper.TestConnection();

            // Code that runs on application startup
            RouteConfig.RegisterRoutes(RouteTable.Routes);
            BundleConfig.RegisterBundles(BundleTable.Bundles);
        }
    }
}