using System;
using NLog;
using Npgsql;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Repositories
{
    public class UserRepository
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public (Guid UserId, string Username, string Email, string PasswordHash, string FullName, string AppRefreshToken, DateTime? RefreshTokenExpiry)? GetUserByUsernameOrEmail(string identifier)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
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
            catch (Exception ex)
            {
                _logger.Error(ex, $"Error fetching user: {identifier}");
                throw;
            }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public (Guid UserId, string Username, string Email)? GetUserByRefreshToken(string refreshToken)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT user_id, username, email FROM users WHERE app_refresh_token = @token AND refresh_token_expiry > @now LIMIT 1";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@token", refreshToken);
                    command.Parameters.AddWithValue("@now", DateTime.UtcNow);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (UserId: reader.GetGuid(0), Username: reader.GetString(1), Email: reader.GetString(2));
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching user by refresh token"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return null;
        }

        public bool CreateUser(string username, string email, string passwordHash, string fullName)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "INSERT INTO users (username, email, password_hash, full_name) VALUES (@username, @email, @password, @fullname)";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@username", username);
                    command.Parameters.AddWithValue("@email", email);
                    command.Parameters.AddWithValue("@password", passwordHash);
                    command.Parameters.AddWithValue("@fullname", fullName);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (PostgresException pex) { if (pex.SqlState == "23505") throw new Exception("Bu kullanıcı zaten mevcut."); throw; }
            catch (Exception ex) { _logger.Error(ex, "Error creating user"); throw; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool UpdateRefreshToken(Guid userId, string refreshToken, DateTime? expiry)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "UPDATE users SET app_refresh_token = @token, refresh_token_expiry = @expiry WHERE user_id = @userId";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    command.Parameters.AddWithValue("@token", string.IsNullOrEmpty(refreshToken) ? (object)DBNull.Value : refreshToken);
                    command.Parameters.AddWithValue("@expiry", expiry ?? (object)DBNull.Value);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error updating refresh token"); return false; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public SpotifyUserStatus GetSpotifyStatus(Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = @"
                    SELECT spotify_user_id,
                           spotify_refresh_token,
                           username,
                           spotify_display_name,
                           spotify_avatar_url,
                           spotify_scopes
                    FROM users
                    WHERE user_id = @userId";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    using (var reader = command.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return new SpotifyUserStatus {
                                SpotifyUsername    = reader.IsDBNull(0) ? null : reader.GetString(0),
                                RefreshToken       = reader.IsDBNull(1) ? null : reader.GetString(1),
                                Username           = reader.IsDBNull(2) ? null : reader.GetString(2),
                                SpotifyDisplayName = reader.IsDBNull(3) ? null : reader.GetString(3),
                                SpotifyAvatarUrl   = reader.IsDBNull(4) ? null : reader.GetString(4),
                                SpotifyScopes      = reader.IsDBNull(5) ? null : reader.GetString(5)
                            };
                        }
                    }
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error checking Spotify status"); }
            finally { DbConnectionHelper.SafeClose(connection); }
            return new SpotifyUserStatus();
        }
        public string GetRefreshToken(Guid userId)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                string query = "SELECT spotify_refresh_token FROM users WHERE user_id = @userId";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    object result = command.ExecuteScalar();
                    return result as string;
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error fetching refresh token"); return null; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }

        public bool UpdateSpotifyTokens(Guid userId, string spotifyUserId, string refreshToken, string displayName, string avatarUrl, string spotifyScopes)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();
                // COALESCE on profile fields: if the caller passes null we keep the
                // existing value (e.g. user re-authorizes but Spotify omits the avatar).
                string query = @"
                    UPDATE users
                    SET spotify_user_id       = @sid,
                        spotify_refresh_token = COALESCE(NULLIF(@token, ''), spotify_refresh_token),
                        spotify_display_name  = COALESCE(@displayName, spotify_display_name),
                        spotify_avatar_url    = COALESCE(@avatarUrl,   spotify_avatar_url),
                        spotify_scopes        = COALESCE(@scopes,      spotify_scopes)
                    WHERE user_id = @userId";
                using (var command = new NpgsqlCommand(query, connection))
                {
                    command.Parameters.AddWithValue("@userId", userId);
                    command.Parameters.AddWithValue("@sid",   string.IsNullOrEmpty(spotifyUserId) ? (object)DBNull.Value : spotifyUserId);
                    command.Parameters.AddWithValue("@token", string.IsNullOrEmpty(refreshToken) ? (object)DBNull.Value : refreshToken);
                    command.Parameters.AddWithValue("@displayName", string.IsNullOrEmpty(displayName) ? (object)DBNull.Value : displayName);
                    command.Parameters.AddWithValue("@avatarUrl",   string.IsNullOrEmpty(avatarUrl)   ? (object)DBNull.Value : avatarUrl);
                    command.Parameters.AddWithValue("@scopes",      string.IsNullOrEmpty(spotifyScopes) ? (object)DBNull.Value : spotifyScopes);
                    return command.ExecuteNonQuery() > 0;
                }
            }
            catch (Exception ex) { _logger.Error(ex, "Error updating Spotify tokens"); return false; }
            finally { DbConnectionHelper.SafeClose(connection); }
        }
    }

    public class SpotifyUserStatus
    {
        public string SpotifyUsername { get; set; }
        public string RefreshToken { get; set; }
        public bool IsConnected => !string.IsNullOrEmpty(RefreshToken);
        public string AccessToken { get; set; }
        public string Username { get; set; }
        public string SpotifyDisplayName { get; set; }
        public string SpotifyAvatarUrl { get; set; }
        public string SpotifyScopes { get; set; }
    }
}
