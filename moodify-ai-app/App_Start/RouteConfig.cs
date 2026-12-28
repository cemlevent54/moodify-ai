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
            
            // Ayarlar Sayfası
            routes.MapPageRoute("Settings", "settings", "~/Pages/Settings.aspx");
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

            // --- CHAT API ENDPOINTS ---
            // POST /api/chat/send
            routes.Add(new Route("api/chat/send", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // GET /api/chat/sessions
            routes.Add(new Route("api/chat/sessions", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // GET /api/chat/messages
            routes.Add(new Route("api/chat/messages", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // GET /api/chat/playlists
            routes.Add(new Route("api/chat/playlists", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // GET /api/chat/session-playlist
            routes.Add(new Route("api/chat/session-playlist", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // POST /api/chat/execute-action
            routes.Add(new Route("api/chat/execute-action", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // POST /api/chat/delete
            routes.Add(new Route("api/chat/delete", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));
            // POST /api/chat/regenerate (Phase 3.A.2)
            routes.Add(new Route("api/chat/regenerate", new HttpHandlerRoute("~/Controllers/ChatController.ashx")));

            // --- SPOTIFY OAUTH ---
            routes.Add(new Route("api/spotify/authorize", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("api/spotify/status", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("api/spotify/match-songs", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("api/spotify/save-playlist", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            // Phase 2.A.3 — Multi-track search for the in-list edit popover
            routes.Add(new Route("api/spotify/search", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            // Phase 3.A.1 — Web Playback SDK access token
            routes.Add(new Route("api/spotify/token", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("api/spotify/playlist-tracks", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            // POST — IIS/ASP.NET routing often blocks DELETE on .ashx; same body as Spotify DELETE API proxy
            routes.Add(new Route("api/spotify/playlist-tracks/remove", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("api/spotify/player/play", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            if (Infrastructure.DemoMode.IsEnabled)
                routes.Add(new Route("api/spotify/demo-cover", new HttpHandlerRoute("~/Controllers/SpotifyController.ashx")));
            routes.Add(new Route("callback", new HttpHandlerRoute("~/Controllers/SpotifyCallbackHandler.ashx")));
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
