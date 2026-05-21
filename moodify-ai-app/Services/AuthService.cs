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
                return ApiResponse<AuthResultDto>.CreateError("Kullanıcı adı veya şifre hatalı.");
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
                return ApiResponse<AuthResultDto>.CreateError("Kullanıcı adı veya şifre hatalı.");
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
            if (fullName != null) fullName = fullName.Trim();

            // 1. Kullanıcı adı doğrulamaları
            if (username.Length < 3 || username.Length > 30)
            {
                return ApiResponse<bool>.CreateError("Kullanıcı adı en az 3, en fazla 30 karakter uzunluğunda olmalıdır.");
            }
            if (!System.Text.RegularExpressions.Regex.IsMatch(username, "^[a-zA-Z0-9_]+$"))
            {
                return ApiResponse<bool>.CreateError("Kullanıcı adı sadece harf, rakam ve alt çizgi (_) içerebilir.");
            }

            // 2. E-posta adresi doğrulamaları
            if (email.Length > 100)
            {
                return ApiResponse<bool>.CreateError("E-posta adresi en fazla 100 karakter olabilir.");
            }
            string emailPattern = @"^[^@\s]+@[^@\s]+\.[^@\s]+$";
            if (!System.Text.RegularExpressions.Regex.IsMatch(email, emailPattern))
            {
                return ApiResponse<bool>.CreateError("Geçersiz e-posta adresi formatı.");
            }

            // 3. Şifre karmaşıklık doğrulamaları
            if (password.Length < 8 || password.Length > 100)
            {
                return ApiResponse<bool>.CreateError("Şifre en az 8, en fazla 100 karakter uzunluğunda olmalıdır.");
            }
            bool hasUpper = false, hasLower = false, hasDigit = false;
            foreach (char c in password)
            {
                if (char.IsUpper(c)) hasUpper = true;
                else if (char.IsLower(c)) hasLower = true;
                else if (char.IsDigit(c)) hasDigit = true;
            }
            if (!hasUpper || !hasLower || !hasDigit)
            {
                return ApiResponse<bool>.CreateError("Şifre en az bir büyük harf, bir küçük harf ve bir rakam içermelidir.");
            }

            // 4. Ad Soyad uzunluk doğrulaması
            if (!string.IsNullOrEmpty(fullName) && fullName.Length > 100)
            {
                return ApiResponse<bool>.CreateError("Ad soyad en fazla 100 karakter olabilir.");
            }

            try
            {
                // Şifreyi Hashle
                string hashedPassword = BCrypt.Net.BCrypt.HashPassword(password);

                bool isCreated = _userRepository.CreateUser(username, email, hashedPassword, fullName);
                if (isCreated)
                {
                    return ApiResponse<bool>.CreateSuccess(true, "Kayıt işlemi başarıyla tamamlandı.");
                }
                return ApiResponse<bool>.CreateError("Kayıt işlemi başarısız oldu.");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Kayıt işlemi sırasında hata oluştu.");
                if (ex.Message == "Bu kullanıcı zaten mevcut.")
                {
                    return ApiResponse<bool>.CreateError("Bu kullanıcı adı veya e-posta zaten kullanılıyor.");
                }
                return ApiResponse<bool>.CreateError("Kayıt işlemi sırasında beklenmeyen bir hata oluştu.");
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
