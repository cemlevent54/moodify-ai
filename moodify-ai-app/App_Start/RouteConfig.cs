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
            
            // Login sayfası için yönlendirme
            routes.MapPageRoute("Login", "login", "~/Pages/Auth/Login.aspx");

            // API Endpoint'i için ASHX Handler'a Route
            routes.Add(new Route("api/auth/login", new HttpHandlerRoute("~/Controllers/AuthController.ashx")));
        }
    }

    // Generic HTTP Handler'ları Route etmek için yardımcı sınıf
    public class HttpHandlerRoute : IRouteHandler
    {
        private string _virtualPath;
        public HttpHandlerRoute(string virtualPath)
        {
            _virtualPath = virtualPath;
        }

        public IHttpHandler GetHttpHandler(RequestContext requestContext)
        {
            return (IHttpHandler)System.Web.Compilation.BuildManager.CreateInstanceFromVirtualPath(_virtualPath, typeof(IHttpHandler));
        }
    }
}
