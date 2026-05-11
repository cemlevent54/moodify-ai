using System;
using System.Collections.Generic;
using System.Web;
using System.Web.Routing;
using Microsoft.AspNet.FriendlyUrls;

namespace moodify_ai_app
{
    public static class RouteConfig
    {
        public static void RegisterRoutes(RouteCollection routes)
        {
            var settings = new FriendlyUrlSettings();
            settings.AutoRedirectMode = RedirectMode.Permanent;
            routes.EnableFriendlyUrls(settings);

            // Varsayılan açılış sayfasını yeni klasöre yönlendiriyoruz
            routes.MapPageRoute("Default", "", "~/Pages/Default/Default.aspx");
            
            // About ve Contact sayfaları için yönlendirmeler
            routes.MapPageRoute("About", "About", "~/Pages/About/About.aspx");
            routes.MapPageRoute("Contact", "Contact", "~/Pages/Contact/Contact.aspx");
        }
    }
}
