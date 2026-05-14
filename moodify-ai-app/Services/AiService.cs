using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.Infrastructure;
using System.Text.RegularExpressions;

namespace moodify_ai_app.Services
{
    public class AiService
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private static readonly HttpClient _httpClient = new HttpClient();

        public async Task<HttpResponseMessage> GetAiStreamResponseAsync(List<(string Role, string Content)> history, bool isSpotifyConnected = false, string spotifyName = null)
        {
            var apiKey = EnvReader.AiProviderApiKey;
            var apiUrl = EnvReader.AiProviderUrl;

            var requestBody = new
            {
                model = "google/gemini-2.0-flash-exp:free",
                messages = BuildMessages(history, isSpotifyConnected, spotifyName),
                stream = true
            };

            var request = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions");
            request.Headers.Add("Authorization", $"Bearer {apiKey}");
            request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }

        public async Task<string> GetAiResponseAsync(List<(string Role, string Content)> history, bool isSpotifyConnected = false, string spotifyName = null)
        {
            try
            {
                var apiKey = EnvReader.AiProviderApiKey;
                var apiUrl = EnvReader.AiProviderUrl;
                var model = "google/gemma-7b-it:free"; // Ücretsiz model

                if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(apiUrl))
                {
                    throw new Exception("AI Provider settings (URL or API Key) are missing in .env file.");
                }

                var requestBody = new
                {
                    model = "openrouter/auto", 
                    messages = BuildMessages(history, isSpotifyConnected, spotifyName)
                };

                var request = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/chat/completions");
                request.Headers.Add("Authorization", $"Bearer {apiKey}");
                request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                var responseContent = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    _logger.Error($"OpenRouter API Error: {response.StatusCode} - {responseContent}");
                    return "Üzgünüm, şu an sana yardımcı olamıyorum. Lütfen daha sonra tekrar dene.";
                }

                var jsonResponse = JsonConvert.DeserializeObject<dynamic>(responseContent);
                string aiText = jsonResponse.choices[0].message.content;

                return aiText;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error calling AI provider");
                return "Bağlantı sırasında bir hata oluştu.";
            }
        }

        private List<object> BuildMessages(List<(string Role, string Content)> history, bool isSpotifyConnected, string spotifyName)
        {
            var messages = new List<object>();

            string spotifyContext = isSpotifyConnected 
                ? $"Kullanıcı Spotify'a bağlı. Spotify adı: {spotifyName}. Kullanıcıya ismiyle hitap edebilirsin." 
                : "Kullanıcı henüz Spotify'ını bağlamadı. Eğer şarkı listesini Spotify'a kaydetmek isterse, önce Ayarlar sayfasından Spotify'ını bağlaması gerektiğini hatırlat.";

            // 1. System Prompt (The Brain)
            messages.Add(new
            {
                role = "system",
                content = $@"Sen Moodify AI adında uzman bir müzik küratörüsün. 
ÖNEMLİ KURALLAR:
1. Kullanıcının hangi dilde yazdığını algıla ve HER ZAMAN kullanıcının kullandığı dilde cevap ver.
2. {spotifyContext}
3. Kullanıcının moduna ve tercihlerine göre kişiselleştirilmiş müzik önerileri yap.
4. Eğer bir müzik önerisi yapıyorsan, cevabının en sonuna MUTLAKA aşağıdaki JSON formatını ekle.
5. JSON bloğunu mutlaka ```json [JSON_KODU] ``` etiketleri arasına al.

JSON FORMATI:
```json
{{
  ""intent"": ""create_playlist"",
  ""playlist_name"": ""Liste Adı"",
  ""songs"": [""Sanatçı - Şarkı 1"", ""Sanatçı - Şarkı 2""]
}}
```"
            });

            // 2. Add History
            foreach (var msg in history)
            {
                messages.Add(new { role = msg.Role, content = msg.Content });
            }

            return messages;
        }

        public (string Text, dynamic ActionData) ParseAiResponse(string fullResponse)
        {
            try
            {
                // Regex to find ```json ... ``` block
                var regex = new Regex(@"```json\s*([\s\S]*?)\s*```", RegexOptions.IgnoreCase);
                var match = regex.Match(fullResponse);

                if (match.Success)
                {
                    string jsonPart = match.Groups[1].Value.Trim();
                    string textPart = fullResponse.Replace(match.Value, "").Trim();

                    var actionData = JsonConvert.DeserializeObject<dynamic>(jsonPart);
                    return (textPart, actionData);
                }
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Failed to parse JSON from AI response");
            }

            return (fullResponse, null);
        }
    }
}
