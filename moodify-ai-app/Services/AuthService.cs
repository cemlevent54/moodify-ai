using System;
using NLog;
using moodify_ai_app.Repositories;
using BCrypt.Net;

namespace moodify_ai_app.Services
{
    // C# 7+ DTO'larımızı bu dosya altında basitçe tanımlayalım (Eskilerini ezmek veya yönetmek yerine)
    public class AuthResultDto
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public Guid UserId { get; set; }
        public string Username { get; set; }
    }

    public class LoginRequestDto
    {
        public string Username { get; set; }
        public string Password { get; set; }
    }

    public class RegisterRequestDto
    {
        public string Username { get; set; }
        public string Email { get; set; }
        public string Password { get; set; }
        public string FullName { get; set; }
    }

    public class RefreshRequestDto
    {
        public string RefreshToken { get; set; }
    }

    public class LogoutRequestDto
    {
        public Guid UserId { get; set; }
    }

    public class ApiResponse<T>
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public T Data { get; set; }

        public static ApiResponse<T> CreateSuccess(T data, string message = "")
        {
            return new ApiResponse<T> { Success = true, Data = data, Message = message };
        }
        
        public static ApiResponse<T> CreateError(string message, T defaultData = default)
        {
            return new ApiResponse<T> { Success = false, Message = message, Data = defaultData };
        }
    }

    public class AuthService
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly UserRepository _userRepository;
        private readonly JwtService _jwtService;

        public AuthService()
        {
            _userRepository = new UserRepository();
            _jwtService = new JwtService();
        }

        public ApiResponse<AuthResultDto> Login(string identifier, string password)
        {
            if (string.IsNullOrWhiteSpace(identifier) || string.IsNullOrWhiteSpace(password))
            {
                return ApiResponse<AuthResultDto>.CreateError("Kullanıcı adı ve şifre gereklidir.");
            }

            _logger.Info($"Login attempt for: {identifier}");

            var userRecord = _userRepository.GetUserByUsernameOrEmail(identifier);

            if (userRecord == null)
            {
                _logger.Warn($"Login failed. User not found: {identifier}");
                return ApiResponse<AuthResultDto>.CreateError("Kullanıcı bulunamadı.");
            }

            // BCrypt Hash Doğrulaması
            bool isPasswordValid = false;
            try
            {
                isPasswordValid = BCrypt.Net.BCrypt.Verify(password, userRecord.Value.PasswordHash);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Şifre doğrulama sırasında bcrypt hatası.");
                return ApiResponse<AuthResultDto>.CreateError("Kimlik doğrulama sistemi hatası.");
            }

            if (!isPasswordValid)
            {
                _logger.Warn($"Login failed. Incorrect password for: {identifier}");
                return ApiResponse<AuthResultDto>.CreateError("Şifre hatalı.");
            }

            // Token Üretimi
            string accessToken = _jwtService.GenerateAccessToken(userRecord.Value.UserId, userRecord.Value.Username, userRecord.Value.Email);
            string refreshToken = _jwtService.GenerateRefreshToken();
            
            // Refresh Token'ı DB'ye kaydet (7 gün geçerli)
            DateTime expiry = DateTime.UtcNow.AddDays(7);
            bool updated = _userRepository.UpdateRefreshToken(userRecord.Value.UserId, refreshToken, expiry);

            if (!updated)
            {
                return ApiResponse<AuthResultDto>.CreateError("Oturum başlatılırken bir hata oluştu.");
            }

            var resultData = new AuthResultDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = userRecord.Value.UserId,
                Username = userRecord.Value.Username
            };
            
            _logger.Info($"Login successful for user: {userRecord.Value.Username}");
            return ApiResponse<AuthResultDto>.CreateSuccess(resultData, "Giriş başarılı.");
        }

        public ApiResponse<bool> Register(string username, string email, string password, string fullName)
        {
            _logger.Info($"Register attempt for: {username} - {email}");
            
            // Basit Validasyonlar
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                return ApiResponse<bool>.CreateError("Tüm alanlar zorunludur.");
            }

            // Normalizasyon (Küçük/Büyük harf ve boşluk duyarlılığı için)
            username = username.Trim();
            email = email.Trim().ToLowerInvariant();

            // Şifreyi Hashle
            string hashedPassword = BCrypt.Net.BCrypt.HashPassword(password);

            try
            {
                bool isCreated = _userRepository.CreateUser(username, email, hashedPassword, fullName);
                if (isCreated)
                {
                    return ApiResponse<bool>.CreateSuccess(true, "Kayıt işlemi başarıyla tamamlandı.");
                }
                return ApiResponse<bool>.CreateError("Kayıt işlemi başarısız oldu.");
            }
            catch (Exception ex)
            {
                return ApiResponse<bool>.CreateError(ex.Message); // "Bu kullanıcı adı veya e-posta zaten kullanılıyor." tarzı mesajlar buraya düşer.
            }
        }

        public ApiResponse<AuthResultDto> RefreshToken(string oldRefreshToken)
        {
            if (string.IsNullOrWhiteSpace(oldRefreshToken))
            {
                return ApiResponse<AuthResultDto>.CreateError("Refresh token bulunamadı.");
            }

            var userRecord = _userRepository.GetUserByRefreshToken(oldRefreshToken);
            if (userRecord == null)
            {
                return ApiResponse<AuthResultDto>.CreateError("Geçersiz veya süresi dolmuş oturum. Lütfen tekrar giriş yapın.");
            }

            // Yeni Token Üretimi
            string newAccessToken = _jwtService.GenerateAccessToken(userRecord.Value.UserId, userRecord.Value.Username, userRecord.Value.Email);
            string newRefreshToken = _jwtService.GenerateRefreshToken();
            
            // Refresh Token'ı DB'de Yenile (Rotasyon - Güvenlik İçin)
            DateTime expiry = DateTime.UtcNow.AddDays(7);
            _userRepository.UpdateRefreshToken(userRecord.Value.UserId, newRefreshToken, expiry);

            var resultData = new AuthResultDto
            {
                AccessToken = newAccessToken,
                RefreshToken = newRefreshToken,
                UserId = userRecord.Value.UserId,
                Username = userRecord.Value.Username
            };

            return ApiResponse<AuthResultDto>.CreateSuccess(resultData, "Oturum yenilendi.");
        }
        
        public ApiResponse<bool> Logout(Guid userId)
        {
            if (userId == Guid.Empty)
            {
                return ApiResponse<bool>.CreateError("Geçersiz kullanıcı ID.");
            }
            bool result = _userRepository.UpdateRefreshToken(userId, null, null);
            return ApiResponse<bool>.CreateSuccess(result, "Çıkış yapıldı.");
        }
    }
}
