namespace moodify_ai_app.Infrastructure
{
    public static class AiConfig
    {
        public static class OpenRouter
        {
            public static int Active = 0; // Pasif yapıldı
            public static string Model = "google/gemini-2.0-flash-lite-preview-02-05:free";
            public static string Url = "https://openrouter.ai/api/v1/chat/completions";
        }

        public static class Gemini
        {
            public static int Active = 1; // Aktif yapıldı!
            public static string Model = "gemini-2.5-flash";
            public static string BaseUrl = "https://generativelanguage.googleapis.com/v1beta/models";
        }

        // Aktif olanın ismini dönen yardımcı metod
        public static string GetActiveProvider()
        {
            if (DemoMode.UseScriptedAi) return "DEMO";
            if (Gemini.Active == 1) return "GEMINI";
            if (OpenRouter.Active == 1) return "OPENROUTER";
            return "GEMINI"; // Varsayılan
        }
    }
}
