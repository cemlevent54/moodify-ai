using System;
using System.IO;

namespace moodify_ai_app.Infrastructure
{
    public static class EnvReader
    {
        public static string JwtSecret => GetValue("JWT_SECRET_KEY");
        public static string JwtIssuer => GetValue("JWT_ISSUER");
        public static string JwtAudience => GetValue("JWT_AUDIENCE");

        // AI Provider Keys (Values are in .env)
        public static string OpenRouterApiKey => GetValue("OPENROUTER_API_KEY");
        public static string GeminiApiKey => GetValue("GEMINI_API_KEY");

        // Spotify Settings
        public static string SpotifyClientId => GetValue("SPOTIFY_CLIENT_ID");
        public static string SpotifyClientSecret => GetValue("SPOTIFY_CLIENT_SECRET");
        public static string SpotifyRedirectUri => GetValue("SPOTIFY_REDIRECT_URI");
        public static string SpotifyPlaybackScopes => GetValue("SPOTIFY_PLAYBACK_SCOPES");

        // Cover art rendering (Phase 2)
        public static string CoverArtFontFamily => GetValue("COVER_ART_FONT_FAMILY") ?? "Segoe UI";

        private static string GetValue(string key) => Environment.GetEnvironmentVariable(key);

        public static void Load(string filePath)
        {
            if (!File.Exists(filePath))
                return;

            foreach (var line in File.ReadAllLines(filePath))
            {
                var trimmed = line.Trim();
                if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith("#"))
                    continue;

                var parts = trimmed.Split(new[] { '=' }, 2);
                if (parts.Length != 2)
                    continue;

                var key = parts[0].Trim();
                var value = parts[1].Trim();
                
                // Eğer string tırnak içindeyse tırnakları temizle
                if ((value.StartsWith("\"") && value.EndsWith("\"")) || 
                    (value.StartsWith("'") && value.EndsWith("'")))
                {
                    value = value.Substring(1, value.Length - 2);
                }

                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
