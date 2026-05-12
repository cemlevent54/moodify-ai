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

            RegisterPageRoutes(routes);
            RegisterApiRoutes(routes);
        }

        private static void RegisterPageRoutes(RouteCollection routes)
        {
            // Varsayılan açılış sayfasını yeni klasöre yönlendiriyoruz
            routes.MapPageRoute("Default", "", "~/Pages/Default/Default.aspx");

            // About ve Contact sayfaları için yönlendirmeler
            routes.MapPageRoute("About", "About", "~/Pages/About/About.aspx");
            routes.MapPageRoute("Contact", "Contact", "~/Pages/Contact/Contact.aspx");

            // Login sayfası için yönlendirme
            routes.MapPageRoute("LoginRoute", "login", "~/Pages/Auth/Login.aspx");
            routes.MapPageRoute("RegisterRoute", "register", "~/Pages/Auth/Register.aspx");

            // Chat UI Yönlendirmeleri
            routes.MapPageRoute("ChatMain", "chat", "~/Pages/Chat.aspx");
            routes.MapPageRoute("ChatNew", "chat/new-chat", "~/Pages/Chat.aspx");
            routes.MapPageRoute("ChatDetail", "chat/{chatid}", "~/Pages/Chat.aspx");
        }

        private static void RegisterApiRoutes(RouteCollection routes)
        {
            // API Endpoints: Hepsi AuthController.ashx adlı tek bir handler üzerinden çalışır.
            routes.Add(new Route("api/auth/login", new HttpHandlerRoute("~/Controllers/AuthController.ashx")));
            // POST /api/auth/register
            routes.Add(new Route("api/auth/register", new HttpHandlerRoute("~/Controllers/AuthController.ashx")));
            // POST /api/auth/refresh
            routes.Add(new Route("api/auth/refresh", new HttpHandlerRoute("~/Controllers/AuthController.ashx")));
            // POST /api/auth/logout
            routes.Add(new Route("api/auth/logout", new HttpHandlerRoute("~/Controllers/AuthController.ashx")));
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
