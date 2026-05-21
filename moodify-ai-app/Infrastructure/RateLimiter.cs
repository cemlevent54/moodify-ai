using System;
using System.Web;
using Npgsql;

namespace moodify_ai_app.Infrastructure
{
    public static class RateLimiter
    {
        /// <summary>
        /// Checks if the request exceeds the rate limit.
        /// Stored persistently in PostgreSQL to support multi-server setups and persist pool recycles.
        /// </summary>
        /// <param name="key">Unique key for the rate limit (e.g. IP + route or userId + route)</param>
        /// <param name="limit">Max allowed requests</param>
        /// <param name="timeWindowSeconds">Time window in seconds</param>
        /// <returns>True if rate limit is exceeded (blocked), False otherwise</returns>
        public static bool IsLimitExceeded(string key, int limit, int timeWindowSeconds)
        {
            NpgsqlConnection connection = null;
            try
            {
                connection = DbConnectionHelper.OpenConnection();

                // 1. Süresi geçmiş kayıtları bu anahtar için temizle
                string deleteQuery = "DELETE FROM rate_limits WHERE key = @key AND expires_at < NOW()";
                using (var deleteCmd = new NpgsqlCommand(deleteQuery, connection))
                {
                    deleteCmd.Parameters.AddWithValue("@key", key);
                    deleteCmd.ExecuteNonQuery();
                }

                // 2. Atomik olarak ekle veya arttır, güncel sayıyı al
                string upsertQuery = @"
                    INSERT INTO rate_limits (key, count, expires_at)
                    VALUES (@key, 1, @expiresAt)
                    ON CONFLICT (key)
                    DO UPDATE SET count = rate_limits.count + 1
                    RETURNING count";

                using (var upsertCmd = new NpgsqlCommand(upsertQuery, connection))
                {
                    upsertCmd.Parameters.AddWithValue("@key", key);
                    upsertCmd.Parameters.AddWithValue("@expiresAt", DateTime.UtcNow.AddSeconds(timeWindowSeconds));

                    object result = upsertCmd.ExecuteScalar();
                    if (result != null)
                    {
                        int currentCount = Convert.ToInt32(result);
                        return currentCount > limit;
                    }
                }
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, $"Error checking rate limit in DB for key: {key}");
                // DB'de bir hata olursa hizmetin tamamen durmaması için "fail-open" davranarak geçişe izin ver
                return false;
            }
            finally
            {
                DbConnectionHelper.SafeClose(connection);
            }

            return false;
        }

        /// <summary>
        /// Resolves the client IP address from request headers or UserHostAddress.
        /// </summary>
        public static string GetClientIp(HttpContext context)
        {
            string ip = context.Request.Headers["CF-Connecting-IP"];
            if (string.IsNullOrEmpty(ip))
            {
                ip = context.Request.Headers["X-Forwarded-For"];
            }
            if (string.IsNullOrEmpty(ip))
            {
                ip = context.Request.UserHostAddress;
            }

            if (!string.IsNullOrEmpty(ip) && ip.Contains(","))
            {
                ip = ip.Split(',')[0].Trim();
            }

            if (ip == "::1")
            {
                ip = "127.0.0.1";
            }

            return ip ?? "127.0.0.1";
        }
    }
}
