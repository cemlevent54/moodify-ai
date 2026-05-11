using moodify_ai_app.Models;

namespace moodify_ai_app.Repositories
{
    public class UserRepository
    {
        // Mock veritabanı simülasyonu
        public User GetUserByUsername(string username)
        {
            if (username == "admin")
            {
                return new User { Id = 1, Username = "admin", Password = "password" };
            }
            return null;
        }
    }
}
