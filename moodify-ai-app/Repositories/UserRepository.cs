using System;
using NLog;
using Npgsql;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Repositories
{
    public class UserRepository
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        // C# ValueTuple ile Models katmanını (Domain Entity) bypass ederek veriyi doğrudan taşıyoruz
        public (Guid UserId, string Username, string Email, string PasswordHash, string FullName, string AppRefreshToken, DateTime? RefreshTokenExpiry)? GetUserByUsernameOrEmail(string identifier)
        {
            try
            {
                using (var connection = DbConnectionHelper.GetConnection())
                {
                    connection.Open();
                    
                    string query = @"
                        SELECT user_id, username, email, password_hash, full_name, app_refresh_token, refresh_token_expiry 
                        FROM users 
                        WHERE LOWER(username) = LOWER(@identifier) OR LOWER(email) = LOWER(@identifier) 
                        LIMIT 1";
                    
                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@identifier", identifier);
                        
                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                return (
                                    UserId: reader.GetGuid(reader.GetOrdinal("user_id")),
                                    Username: reader.GetString(reader.GetOrdinal("username")),
                                    Email: reader.GetString(reader.GetOrdinal("email")),
                                    PasswordHash: reader.GetString(reader.GetOrdinal("password_hash")),
                                    FullName: reader.GetString(reader.GetOrdinal("full_name")),
                                    AppRefreshToken: reader.IsDBNull(reader.GetOrdinal("app_refresh_token")) ? null : reader.GetString(reader.GetOrdinal("app_refresh_token")),
                                    RefreshTokenExpiry: reader.IsDBNull(reader.GetOrdinal("refresh_token_expiry")) ? (DateTime?)null : reader.GetDateTime(reader.GetOrdinal("refresh_token_expiry"))
                                );
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Database error occurred while fetching user: {identifier}");
                throw new Exception("Veritabanı işlemi sırasında bir hata oluştu.");
            }
            
            return null;
        }

        public (Guid UserId, string Username, string Email)? GetUserByRefreshToken(string refreshToken)
        {
            try
            {
                using (var connection = DbConnectionHelper.GetConnection())
                {
                    connection.Open();
                    
                    string query = @"
                        SELECT user_id, username, email 
                        FROM users 
                        WHERE app_refresh_token = @token AND refresh_token_expiry > @now
                        LIMIT 1";
                    
                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@token", refreshToken);
                        command.Parameters.AddWithValue("@now", DateTime.UtcNow);
                        
                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                return (
                                    UserId: reader.GetGuid(reader.GetOrdinal("user_id")),
                                    Username: reader.GetString(reader.GetOrdinal("username")),
                                    Email: reader.GetString(reader.GetOrdinal("email"))
                                );
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Database error occurred while fetching user by refresh token.");
            }
            
            return null;
        }

        public bool CreateUser(string username, string email, string passwordHash, string fullName)
        {
            try
            {
                using (var connection = DbConnectionHelper.GetConnection())
                {
                    connection.Open();
                    
                    string query = @"
                        INSERT INTO users (username, email, password_hash, full_name) 
                        VALUES (@username, @email, @password, @fullname)";
                    
                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@username", username);
                        command.Parameters.AddWithValue("@email", email);
                        command.Parameters.AddWithValue("@password", passwordHash);
                        command.Parameters.AddWithValue("@fullname", fullName);
                        
                        int rowsAffected = command.ExecuteNonQuery();
                        return rowsAffected > 0;
                    }
                }
            }
            catch (PostgresException pex)
            {
                _logger.Error(pex, $"Postgres error occurred while creating user: {username}. Code: {pex.SqlState}");
                if (pex.SqlState == "23505") // Unique violation (unique constraint failed)
                {
                    throw new Exception("Bu kullanıcı adı veya e-posta zaten kullanılıyor.");
                }
                throw new Exception("Kullanıcı oluşturulurken veritabanı hatası oluştu.");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"General error occurred while creating user: {username}");
                throw new Exception("Kayıt işlemi sırasında beklenmeyen bir hata oluştu.");
            }
        }

        public bool UpdateRefreshToken(Guid userId, string refreshToken, DateTime? expiry)
        {
            try
            {
                using (var connection = DbConnectionHelper.GetConnection())
                {
                    connection.Open();
                    
                    string query = @"
                        UPDATE users 
                        SET app_refresh_token = @token, refresh_token_expiry = @expiry 
                        WHERE user_id = @userId";
                    
                    using (var command = new NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@userId", userId);
                        command.Parameters.AddWithValue("@token", string.IsNullOrEmpty(refreshToken) ? (object)DBNull.Value : refreshToken);
                        command.Parameters.AddWithValue("@expiry", expiry ?? (object)DBNull.Value);
                        
                        int rowsAffected = command.ExecuteNonQuery();
                        return rowsAffected > 0;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Database error occurred while updating refresh token for user: {userId}");
                return false;
            }
        }
    }
}
