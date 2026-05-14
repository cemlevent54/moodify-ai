using System;
using System.Web;
using System.Security.Claims;
using moodify_ai_app.Services;

namespace moodify_ai_app.Infrastructure
{
    public class AuthHelper
    {
        private readonly HttpContext _context;
        private readonly JwtService _jwtService;

        public AuthHelper(HttpContext context)
        {
            _context = context;
            _jwtService = new JwtService();
        }

        public CurrentUser GetCurrentUser()
        {
            // 1. Check Authorization Header (Bearer Token)
            string authHeader = _context.Request.Headers["Authorization"];
            if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
            {
                string token = authHeader.Substring(7);
                var principal = _jwtService.ValidateToken(token);
                if (principal != null)
                {
                    return MapPrincipalToUser(principal);
                }
            }

            // 2. Check for a dedicated auth cookie (MoodifyAuth)
            var cookie = _context.Request.Cookies["MoodifyAuth"];
            if (cookie != null && !string.IsNullOrEmpty(cookie.Value))
            {
                var principal = _jwtService.ValidateToken(cookie.Value);
                if (principal != null)
                {
                    return MapPrincipalToUser(principal);
                }
            }

            // 3. Fallback: If we are in the middle of an OAuth flow, 
            // we might have stored it in Session for the redirect
            if (_context.Session != null && _context.Session["UserId"] != null)
            {
                return new CurrentUser
                {
                    UserId = (Guid)_context.Session["UserId"],
                    Username = _context.Session["Username"]?.ToString()
                };
            }

            return null;
        }

        private CurrentUser MapPrincipalToUser(ClaimsPrincipal principal)
        {
            try
            {
                var userIdClaim = principal.FindFirst(ClaimTypes.NameIdentifier) ?? principal.FindFirst("sub");
                var usernameClaim = principal.FindFirst(ClaimTypes.Name) ?? principal.FindFirst("unique_name");

                if (userIdClaim != null)
                {
                    return new CurrentUser
                    {
                        UserId = Guid.Parse(userIdClaim.Value),
                        Username = usernameClaim?.Value
                    };
                }
            }
            catch { }
            return null;
        }
    }

    public class CurrentUser
    {
        public Guid UserId { get; set; }
        public string Username { get; set; }
    }
}
