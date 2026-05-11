using moodify_ai_app.Models;
using moodify_ai_app.DTOs.Login;
using moodify_ai_app.DTOs.ApiResponse;
using moodify_ai_app.Services;
using Newtonsoft.Json;
using System.IO;
using System.Web;

namespace moodify_ai_app.Controllers
{
    public class AuthController : IHttpHandler
    {
        private readonly AuthService _authService = new AuthService();

        public void ProcessRequest(HttpContext context)
        {
            context.Response.ContentType = "application/json; charset=utf-8";
            context.Response.ContentEncoding = System.Text.Encoding.UTF8;

            if (context.Request.HttpMethod != "POST")
            {
                var errorResponse = ApiResponse<AuthResult>.CreateError("Sadece POST metodu desteklenir.", new AuthResult());
                context.Response.Write(JsonConvert.SerializeObject(errorResponse));
                return;
            }

            string requestBody;
            using (var reader = new StreamReader(context.Request.InputStream))
            {
                requestBody = reader.ReadToEnd();
            }

            var loginDto = JsonConvert.DeserializeObject<LoginRequest>(requestBody);

            if (loginDto == null || string.IsNullOrEmpty(loginDto.Username) || string.IsNullOrEmpty(loginDto.Password))
            {
                var errorResponse = ApiResponse<AuthResult>.CreateError("Kullanıcı adı ve şifre gereklidir.", new AuthResult());
                context.Response.Write(JsonConvert.SerializeObject(errorResponse));
                return;
            }

            var result = _authService.Login(loginDto.Username, loginDto.Password);
            context.Response.Write(JsonConvert.SerializeObject(result));
        }

        public bool IsReusable => false;
    }
}
