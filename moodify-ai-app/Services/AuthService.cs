using moodify_ai_app.Models;
using moodify_ai_app.DTOs.Login;
using moodify_ai_app.DTOs.ApiResponse;
using moodify_ai_app.Repositories;
using System;

namespace moodify_ai_app.Services
{
    public class AuthService
    {
        private readonly UserRepository _userRepository;

        public AuthService()
        {
            _userRepository = new UserRepository();
        }

        public ApiResponse<AuthResult> Login(string username, string password)
        {
            var user = _userRepository.GetUserByUsername(username);

            if (user == null)
            {
                return ApiResponse<AuthResult>.CreateError("Kullanıcı bulunamadı.", new AuthResult());
            }

            if (user.Password != password)
            {
                return ApiResponse<AuthResult>.CreateError("Şifre hatalı.", new AuthResult());
            }

            string fakeToken = Guid.NewGuid().ToString();
            var authResult = new AuthResult { Token = fakeToken };
            
            return ApiResponse<AuthResult>.CreateSuccess(authResult, "Giriş başarılı.");
        }
    }
}
