using NLog;
using moodify_ai_app.Services;
using moodify_ai_app.Infrastructure;
using Newtonsoft.Json;
using System;
using System.IO;
using System.Web;

namespace moodify_ai_app.Controllers
{
    // DTOs moved to AuthService.cs

    public class AuthController : IHttpHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly AuthService _authService = new AuthService();

        public void ProcessRequest(HttpContext context)
        {
            // CC.4 — issue/echo X-Request-Id for correlation across server + client logs.
            string requestId = RequestContext.EnsureRequestId(context);
            try
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentEncoding = System.Text.Encoding.UTF8;

                if (context.Request.HttpMethod != "POST")
                {
                    _logger.Warn($"Invalid HTTP Method used for AuthController: {context.Request.HttpMethod}");
                    WriteResponse(context, ApiResponse<object>.CreateError("Sadece POST metodu desteklenir."));
                    return;
                }

                string requestBody;
                using (var reader = new StreamReader(context.Request.InputStream))
                {
                    requestBody = reader.ReadToEnd();
                }

                string path = context.Request.Path.ToLower();

                if (path.EndsWith("/api/auth/login"))
                {
                    HandleLogin(context, requestBody);
                }
                else if (path.EndsWith("/api/auth/register"))
                {
                    HandleRegister(context, requestBody);
                }
                else if (path.EndsWith("/api/auth/refresh"))
                {
                    HandleRefresh(context, requestBody);
                }
                else if (path.EndsWith("/api/auth/logout"))
                {
                    HandleLogout(context, requestBody);
                }
                else
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Bilinmeyen Auth endpointi."));
                }
            }
            catch (Exception ex)
            {
                string correlationId = requestId ?? Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                if (ex is Npgsql.NpgsqlException || ex is TimeoutException)
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Database connection or query failed in AuthController.");
                    context.Response.StatusCode = 503;
                    WriteResponse(context, ApiResponse<object>.CreateError($"Veritabanı bağlantısı sağlanamadı. Lütfen daha sonra tekrar deneyiniz. (Hata Kodu: {correlationId})"));
                }
                else
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Unexpected exception in AuthController.");
                    context.Response.StatusCode = 500;
                    WriteResponse(context, ApiResponse<object>.CreateError($"Sunucuda beklenmeyen bir hata oluştu. (Hata Kodu: {correlationId})"));
                }
            }
        }

        private void HandleLogin(HttpContext context, string requestBody)
        {
            string ip = RateLimiter.GetClientIp(context);
            if (RateLimiter.IsLimitExceeded($"login_{ip}", 5, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                WriteResponse(context, ApiResponse<object>.CreateError("Giriş deneme limitini aştınız. Lütfen 1 dakika sonra tekrar deneyiniz."));
                return;
            }

            var dto = JsonConvert.DeserializeObject<LoginRequestDto>(requestBody);
            var result = _authService.Login(dto?.Username, dto?.Password);

            if (result.Success && result.Data != null)
            {
                bool isLocal = context.Request.IsLocal || context.Request.Url.Host == "localhost" || context.Request.Url.Host == "127.0.0.1" || context.Request.Url.Host == "::1";
                var authCookie = new HttpCookie("MoodifyAuth", result.Data.AccessToken)
                {
                    HttpOnly = true,
                    Secure = !isLocal || context.Request.IsSecureConnection,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTime.UtcNow.AddMinutes(15),
                    Path = "/"
                };
                context.Response.Cookies.Add(authCookie);
            }

            WriteResponse(context, result);
        }

        private void HandleRegister(HttpContext context, string requestBody)
        {
            string ip = RateLimiter.GetClientIp(context);
            if (RateLimiter.IsLimitExceeded($"register_{ip}", 3, 60))
            {
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                WriteResponse(context, ApiResponse<object>.CreateError("Kayıt oluşturma limitini aştınız. Lütfen 1 dakika sonra tekrar deneyiniz."));
                return;
            }

            var dto = JsonConvert.DeserializeObject<RegisterRequestDto>(requestBody);
            var result = _authService.Register(dto?.Username, dto?.Email, dto?.Password, dto?.FullName);
            WriteResponse(context, result);
        }

        private void HandleRefresh(HttpContext context, string requestBody)
        {
            var dto = JsonConvert.DeserializeObject<RefreshRequestDto>(requestBody);
            var result = _authService.RefreshToken(dto?.RefreshToken);
            WriteResponse(context, result);
        }

        private void HandleLogout(HttpContext context, string requestBody)
        {
            var authHelper = new AuthHelper(context);
            var currentUser = authHelper.GetCurrentUser();
            if (currentUser == null)
            {
                context.Response.StatusCode = 401;
                WriteResponse(context, ApiResponse<object>.CreateError("Oturum bulunamadı veya yetkisiz istek."));
                return;
            }

            var result = _authService.Logout(currentUser.UserId);

            // Çıkış yapıldığında tarayıcıdaki cookie'yi temizle
            if (context.Request.Cookies["MoodifyAuth"] != null)
            {
                bool isLocal = context.Request.IsLocal || context.Request.Url.Host == "localhost" || context.Request.Url.Host == "127.0.0.1" || context.Request.Url.Host == "::1";
                var authCookie = new HttpCookie("MoodifyAuth")
                {
                    HttpOnly = true,
                    Secure = !isLocal || context.Request.IsSecureConnection,
                    SameSite = SameSiteMode.Lax,
                    Expires = DateTime.UtcNow.AddDays(-1),
                    Path = "/"
                };
                context.Response.Cookies.Add(authCookie);
            }

            WriteResponse(context, result);
        }

        private void WriteResponse(HttpContext context, object responseObj)
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
                Formatting = Formatting.Indented
            };
            context.Response.Write(JsonConvert.SerializeObject(responseObj, settings));
        }

        public bool IsReusable => false;
    }
}
