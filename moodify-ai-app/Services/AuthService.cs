using NLog;
using moodify_ai_app.Models;
using moodify_ai_app.DTOs.Login;
using moodify_ai_app.DTOs.ApiResponse;
using moodify_ai_app.Repositories;
using System;

namespace moodify_ai_app.Services
{
    public class AuthService
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly UserRepository _userRepository;

        public AuthService()
        {
            _userRepository = new UserRepository();
        }

        public ApiResponse<AuthResult> Login(string username, string password)
        {
            _logger.Info($"Login attempt for username: {username}");

            var user = _userRepository.GetUserByUsername(username);

            if (user == null)
            {
                _logger.Warn($"Login failed. User not found: {username}");
                return ApiResponse<AuthResult>.CreateError("Kullanıcı bulunamadı.", new AuthResult());
            }

            if (user.Password != password)
            {
                _logger.Warn($"Login failed. Incorrect password for user: {username}");
                return ApiResponse<AuthResult>.CreateError("Şifre hatalı.", new AuthResult());
            }

            string fakeToken = Guid.NewGuid().ToString();
            var authResult = new AuthResult { Token = fakeToken };
            
            _logger.Info($"Login successful for user: {username}");
            return ApiResponse<AuthResult>.CreateSuccess(authResult, "Giriş başarılı.");
        }
    }
}
