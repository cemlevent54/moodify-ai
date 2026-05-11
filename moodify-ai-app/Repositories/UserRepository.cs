using System;
using NLog;
using moodify_ai_app.Models;

namespace moodify_ai_app.Repositories
{
    public class UserRepository
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();

        public User GetUserByUsername(string username)
        {
            try
            {
                using (var connection = Infrastructure.DbConnectionHelper.GetConnection())
                {
                    connection.Open();
                    
                    string query = "SELECT id, username, password FROM users WHERE username = @username LIMIT 1";
                    
                    using (var command = new Npgsql.NpgsqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@username", username);
                        
                        using (var reader = command.ExecuteReader())
                        {
                            if (reader.Read())
                            {
                                return new User
                                {
                                    Id = Convert.ToInt32(reader["id"]),
                                    Username = reader["username"].ToString(),
                                    Password = reader["password"].ToString()
                                };
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Database error occurred while fetching user: {username}");
                // Yukarıdaki katmanda hata mesajı verilebilmesi için hatayı fırlatabiliriz veya null dönebiliriz.
                // Güvenlik açısından veritabanı detaylarını gizleyerek null dönmek veya genel bir hata fırlatmak daha iyidir.
                throw new Exception("Veritabanı işlemi sırasında bir hata oluştu. Lütfen logları inceleyin.");
            }
            
            return null;
        }
    }
}
