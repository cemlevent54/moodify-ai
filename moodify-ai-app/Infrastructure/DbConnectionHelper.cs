using System;
using Npgsql; // Npgsql kütüphanesi gerektirir

namespace moodify_ai_app.Infrastructure
{
    /// <summary>
    /// Veritabanı bağlantı işlemlerini yöneten yardımcı sınıf.
    /// Supabase (PostgreSQL) bağlantısı sağlar.
    /// </summary>
    public static class DbConnectionHelper
    {
        /// <summary>
        /// .env dosyasından okunan DATABASE_URL'i döner.
        /// </summary>
        public static string GetConnectionString()
        {
            string connString = Environment.GetEnvironmentVariable("DATABASE_URL");

            if (string.IsNullOrEmpty(connString))
            {
                throw new InvalidOperationException("DATABASE_URL .env dosyasından okunamadı. Lütfen .env dosyanızı kontrol edin.");
            }

            // Supabase (veya herhangi bir URI) formatındaysa (postgresql://user:pass@host:port/db) 
            // Npgsql 4.x'in anlayacağı standart ADO.NET formatına dönüştürelim
            if (connString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) || 
                connString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                var uri = new Uri(connString);
                var userInfo = uri.UserInfo.Split(':');
                var username = userInfo[0];
                var password = userInfo.Length > 1 ? userInfo[1] : "";
                var host = uri.Host;
                var port = uri.Port > 0 ? uri.Port : 5432;
                var database = uri.AbsolutePath.TrimStart('/');

                connString = $"Host={host};Port={port};Database={database};Username={username};Password={password};Pooling=true;SSL Mode=Require;Trust Server Certificate=true;";
            }

            return connString;
        }

        /// <summary>
        /// Yeni bir NpgsqlConnection (PostgreSQL bağlantısı) nesnesi döner.
        /// </summary>
        public static NpgsqlConnection GetConnection()
        {
            return new NpgsqlConnection(GetConnectionString());
        }

        /// <summary>
        /// Proje başlatıldığında veritabanı bağlantısının çalışıp çalışmadığını test eder ve NLog'a kaydeder.
        /// </summary>
        public static void TestConnection()
        {
            var logger = NLog.LogManager.GetCurrentClassLogger();
            try
            {
                logger.Info("Veritabanı bağlantı testi başlatılıyor...");
                using (var connection = GetConnection())
                {
                    connection.Open();
                    
                    // Kaç tablo olduğunu bul
                    string countQuery = "SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public';";
                    using (var cmd = new NpgsqlCommand(countQuery, connection))
                    {
                        var tableCount = Convert.ToInt32(cmd.ExecuteScalar());
                        logger.Info($"Veritabanına başarıyla bağlanıldı! Sunucu Sürümü: {connection.PostgreSqlVersion} | Mevcut Tablo Sayısı: {tableCount}");
                    }
                }
            }
            catch (Exception ex)
            {
                logger.Fatal(ex, "Veritabanı bağlantı testi BAŞARISIZ oldu! Lütfen .env dosyanızı veya Supabase ayarlarınızı kontrol edin.");
            }
        }
    }
}