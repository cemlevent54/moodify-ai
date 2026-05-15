using System;
using System.Configuration;
using Npgsql;
using NLog;
using System.Data;

namespace moodify_ai_app.Infrastructure
{
    public static class DbConnectionHelper
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        private static string GetConnectionString()
        {
            // 1. Öncelik .env dosyasındaki DATABASE_URL değişkeninde
            string envConn = Environment.GetEnvironmentVariable("DATABASE_URL");
            if (!string.IsNullOrEmpty(envConn))
            {
                _logger.Trace("Bağlantı dizesi .env dosyasından (DATABASE_URL) alındı.");
                return ParseDatabaseUrl(envConn.Trim());
            }

            // 2. Eğer .env'de yoksa Web.config'e bak
            string configConn = ConfigurationManager.ConnectionStrings["MoodifyDb"]?.ConnectionString;
            if (!string.IsNullOrEmpty(configConn))
            {
                _logger.Trace("Bağlantı dizesi Web.config dosyasından alındı.");
                return configConn.Trim();
            }

            _logger.Error("BAĞLANTI HATASI: Hiçbir veritabanı bağlantı dizesi bulunamadı!");
            return null;
        }

        /// <summary>
        /// postgres://user:pass@host:port/db formatındaki URL'i Npgsql formatına çevirir.
        /// </summary>
        private static string ParseDatabaseUrl(string url)
        {
            if (!url.StartsWith("postgres://") && !url.StartsWith("postgresql://"))
                return url; // Zaten standart formatta olabilir.

            try
            {
                var uri = new Uri(url);
                var userInfo = uri.UserInfo.Split(':');
                
                var builder = new NpgsqlConnectionStringBuilder
                {
                    Host = uri.Host,
                    Port = uri.Port > 0 ? uri.Port : 5432,
                    Database = uri.AbsolutePath.Trim('/'),
                    Username = userInfo[0],
                    Password = userInfo.Length > 1 ? userInfo[1] : "",
                    SslMode = SslMode.Require, // Supabase/Heroku genellikle SSL ister
                    TrustServerCertificate = true // Self-signed sertifikalar için
                };

                return builder.ToString();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "DATABASE_URL parse edilirken hata oluştu. Standart format denenecek.");
                return url;
            }
        }

        public static NpgsqlConnection GetConnection()
        {
            string connString = GetConnectionString();
            if (string.IsNullOrEmpty(connString))
            {
                throw new InvalidOperationException("Bağlantı dizesi bulunamadı.");
            }
            return new NpgsqlConnection(connString);
        }

        public static NpgsqlConnection OpenConnection()
        {
            NpgsqlConnection conn = null;
            try
            {
                conn = GetConnection();
                if (conn.State != ConnectionState.Open)
                {
                    conn.Open();
                }
                return conn;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Bağlantı açılırken hata.");
                conn?.Dispose();
                throw;
            }
        }

        public static void SafeClose(NpgsqlConnection conn)
        {
            if (conn == null) return;
            try
            {
                if (conn.State != ConnectionState.Closed) conn.Close();
                conn.Dispose();
            }
            catch { }
        }

        public static void TestConnection()
        {
            NpgsqlConnection conn = null;
            try
            {
                conn = OpenConnection();
                _logger.Info("Veritabanı bağlantısı BAŞARILI.");
            }
            catch (Exception ex)
            {
                _logger.Fatal(ex, "BAĞLANTI KURULAMADI!");
            }
            finally { SafeClose(conn); }
        }
    }
}