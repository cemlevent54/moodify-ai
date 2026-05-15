using NLog;
using moodify_ai_app.Services;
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
                _logger.Error(ex, "An unhandled exception occurred in AuthController.");
                WriteResponse(context, ApiResponse<object>.CreateError("Sunucuda beklenmeyen bir hata oluştu."));
            }
        }

        private void HandleLogin(HttpContext context, string requestBody)
        {
            var dto = JsonConvert.DeserializeObject<LoginRequestDto>(requestBody);
            var result = _authService.Login(dto?.Username, dto?.Password);

            if (result.Success && result.Data != null)
            {
                var authCookie = new HttpCookie("MoodifyAuth", result.Data.AccessToken)
                {
                    HttpOnly = true,
                    Secure = context.Request.IsSecureConnection,
                    Expires = DateTime.UtcNow.AddMinutes(15),
                    Path = "/"
                };
                context.Response.Cookies.Add(authCookie);
            }

            WriteResponse(context, result);
        }

        private void HandleRegister(HttpContext context, string requestBody)
        {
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
            var dto = JsonConvert.DeserializeObject<LogoutRequestDto>(requestBody);
            var result = _authService.Logout(dto?.UserId ?? Guid.Empty);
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
