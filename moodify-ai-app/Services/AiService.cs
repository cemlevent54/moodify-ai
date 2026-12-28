using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.Demo;
using moodify_ai_app.Infrastructure;
using System.Text.RegularExpressions;

namespace moodify_ai_app.Services
{
    public class AiService
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private static readonly HttpClient _httpClient = new HttpClient();

        public async Task<HttpResponseMessage> GetAiStreamResponseAsync(List<(string Role, string Content)> history, bool isSpotifyConnected = false, string spotifyName = null, bool regenerateHint = false)
        {
            var provider = AiConfig.GetActiveProvider();

            if (provider == "DEMO")
            {
                return DemoAiProvider.StreamReply(history, spotifyName, regenerateHint);
            }
            if (provider == "GEMINI")
            {
                return await GetGeminiStreamResponse(history, isSpotifyConnected, spotifyName, regenerateHint);
            }
            else // Default to OPENROUTER
            {
                return await GetOpenRouterStreamResponse(history, isSpotifyConnected, spotifyName, regenerateHint);
            }
        }

        private async Task<HttpResponseMessage> GetOpenRouterStreamResponse(List<(string Role, string Content)> history, bool isSpotifyConnected, string spotifyName, bool regenerateHint)
        {
            var apiKey = EnvReader.OpenRouterApiKey;
            var apiUrl = AiConfig.OpenRouter.Url;
            var model = AiConfig.OpenRouter.Model;

            var requestBody = new
            {
                model = model,
                messages = BuildMessages(history, isSpotifyConnected, spotifyName, regenerateHint),
                stream = true
            };

            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            request.Headers.Add("Authorization", $"Bearer {apiKey}");
            request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }

        private async Task<HttpResponseMessage> GetGeminiStreamResponse(List<(string Role, string Content)> history, bool isSpotifyConnected, string spotifyName, bool regenerateHint)
        {
            var apiKey = EnvReader.GeminiApiKey;
            var model = AiConfig.Gemini.Model;
            var apiUrl = $"{AiConfig.Gemini.BaseUrl}/{model}:streamGenerateContent?alt=sse&key={apiKey}";

            var messages = BuildMessages(history, isSpotifyConnected, spotifyName, regenerateHint);
            
            // 1. Extract System Instruction (The first message)
            dynamic systemMsg = messages[0];
            var systemInstruction = new
            {
                parts = new[] { new { text = (string)systemMsg.content } }
            };

            // 2. Map History (Exclude system message)
            var contents = new List<object>();
            for (int i = 1; i < messages.Count; i++)
            {
                dynamic msg = messages[i];
                contents.Add(new
                {
                    role = (string)msg.role == "assistant" ? "model" : "user",
                    parts = new[] { new { text = (string)msg.content } }
                });
            }

            var requestBody = new 
            { 
                systemInstruction = systemInstruction,
                contents = contents 
            };

            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }

        public async Task<string> GetAiResponseAsync(List<(string Role, string Content)> history, bool isSpotifyConnected = false, string spotifyName = null)
        {
            try
            {
                var provider = AiConfig.GetActiveProvider();
                if (provider == "DEMO")
                {
                    return DemoAiProvider.Reply(history, spotifyName);
                }
                if (provider == "GEMINI")
                {
                    return await GetGeminiResponse(history, isSpotifyConnected, spotifyName);
                }
                else
                {
                    return await GetOpenRouterResponse(history, isSpotifyConnected, spotifyName);
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in GetAiResponseAsync");
                return "Üzgünüm, şu an yanıt veremiyorum.";
            }
        }

        private async Task<string> GetOpenRouterResponse(List<(string Role, string Content)> history, bool isSpotifyConnected, string spotifyName)
        {
            var apiKey = EnvReader.OpenRouterApiKey;
            var apiUrl = AiConfig.OpenRouter.Url;
            var model = AiConfig.OpenRouter.Model;

            var requestBody = new
            {
                model = model,
                messages = BuildMessages(history, isSpotifyConnected, spotifyName)
            };

            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            request.Headers.Add("Authorization", $"Bearer {apiKey}");
            request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var jsonResponse = await response.Content.ReadAsStringAsync();
            var data = JsonConvert.DeserializeObject<dynamic>(jsonResponse);
            return data.choices[0].message.content;
        }

        private async Task<string> GetGeminiResponse(List<(string Role, string Content)> history, bool isSpotifyConnected, string spotifyName)
        {
            var apiKey = EnvReader.GeminiApiKey;
            var model = AiConfig.Gemini.Model;
            var apiUrl = $"{AiConfig.Gemini.BaseUrl}/{model}:generateContent?key={apiKey}";

            var messages = BuildMessages(history, isSpotifyConnected, spotifyName);
            
            // 1. Extract System Instruction
            dynamic systemMsg = messages[0];
            var systemInstruction = new
            {
                parts = new[] { new { text = (string)systemMsg.content } }
            };

            // 2. Map History
            var contents = new List<object>();
            for (int i = 1; i < messages.Count; i++)
            {
                dynamic msg = messages[i];
                contents.Add(new
                {
                    role = (string)msg.role == "assistant" ? "model" : "user",
                    parts = new[] { new { text = (string)msg.content } }
                });
            }

            var requestBody = new 
            { 
                systemInstruction = systemInstruction,
                contents = contents 
            };

            var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
            request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

            var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();
            var jsonResponse = await response.Content.ReadAsStringAsync();
            var data = JsonConvert.DeserializeObject<dynamic>(jsonResponse);
            return data.candidates[0].content.parts[0].text;
        }

        private List<object> BuildMessages(List<(string Role, string Content)> history, bool isSpotifyConnected, string username, bool regenerateHint = false)
        {
            var messages = new List<object>();

            string userGreeting = !string.IsNullOrEmpty(username)
                ? $"Kullanıcının adı: {username}. Kullanıcıya ismiyle hitap edebilirsin."
                : "";

            string spotifyContext = isSpotifyConnected
                ? "Kullanıcı Spotify'a bağlı. Şarkı önerilerini Spotify'a kaydedebilirsin."
                : "Kullanıcı henüz Spotify'ını bağlamadı. Eğer şarkı listesini Spotify'a kaydetmek isterse, önce Ayarlar sayfasından Spotify'ını bağlaması gerektiğini hatırlat.";

            // 1. System Prompt (The Brain)
            messages.Add(new
            {
                role = "system",
                content = $@"Sen Moodify AI adında uzman bir müzik küratörüsün.
ÖNEMLİ KURALLAR:
1. Kullanıcının hangi dilde yazdığını algıla ve HER ZAMAN kullanıcının kullandığı dilde cevap ver.
2. {userGreeting}
3. {spotifyContext}
4. Kullanıcının moduna ve tercihlerine göre kişiselleştirilmiş müzik önerileri yap.
5. Eğer bir müzik önerisi yapıyorsan, cevabının en sonuna MUTLAKA aşağıdaki JSON formatını ekle.
6. JSON bloğunu mutlaka ```json [JSON_KODU] ``` etiketleri arasına al.

JSON FORMATI:
```json
{{
  ""intent"": ""create_playlist"",
  ""playlist_name"": ""Liste Adı"",
  ""songs"": [""Sanatçı - Şarkı 1"", ""Sanatçı - Şarkı 2""],
  ""auto_save"": false,
  ""mood_theme"": ""calm""
}}
```
KONTROL KURALI:
* Kullanıcı 'kaydet', 'oluştur', 'spotify'a at', 'listeye ekle' gibi aksiyon belirten bir kelime kullanırsa `auto_save` değerini MUTLAKA `true` yap.
* Sadece 'öneri yap', 'şarkı söyle' gibi durumlarda `false` kalsın.

MOOD THEME KURALI:
* `mood_theme` alanını MUTLAKA doldur. İzin verilen değerler SADECE şunlardır: `energy`, `calm`, `focus`, `sad`, `default`. BAŞKA değer DÖNDÜRME.
* Enerjik, hareketli, motivasyon verici listeler → `energy`.
* Sakin, dinlendirici, huzurlu, melankolik-yumuşak listeler → `calm`.
* Çalışma, ders, derin odaklanma, konsantrasyon listeleri → `focus`.
* Hüzünlü, kırgın, ağır duygusal listeler → `sad`.
* Hiçbiri net değilse → `default`." +
                (regenerateHint
                    ? "\n\nREGENERATE: Kullanıcı önceki öneriden memnun kalmadı. Lütfen önceki öneriden FARKLI şarkılar seç; aynı sanatçı/şarkıları tekrar etme."
                    : "")
            });

            // 2. Add History
            foreach (var msg in history)
            {
                messages.Add(new { role = msg.Role, content = msg.Content });
            }

            return messages;
        }

        public string ParseStreamChunk(string dataPart)
        {
            if (string.IsNullOrEmpty(dataPart) || dataPart == "[DONE]") return null;

            try
            {
                var json = JsonConvert.DeserializeObject<dynamic>(dataPart);
                string provider = AiConfig.GetActiveProvider();

                if (provider == "GEMINI" || provider == "DEMO")
                {
                    var candidates = json.candidates;
                    if (candidates != null)
                    {
                        var text = new StringBuilder();
                        foreach (var cand in candidates)
                        {
                            if (cand.content?.parts != null)
                            {
                                foreach (var part in cand.content.parts)
                                {
                                    text.Append((string)part.text ?? "");
                                }
                            }
                        }
                        return text.ToString();
                    }
                }
                else // OpenRouter / OpenAI
                {
                    return json.choices?[0]?.delta?.content ?? "";
                }
            }
            catch { /* Ignore malformed chunks */ }

            return null;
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

        public async Task<string> GenerateChatTitleAsync(string userMessage)
        {
            try
            {
                // Doğrudan provider'a git — BuildMessages'ı KULLANMA.
                // BuildMessages her zaman başa Moodify AI sistem promptunu ekler;
                // bu da title generator'ın küratör gibi davranmasına yol açar.
                string title = await GetRawTitleFromProviderAsync(userMessage);
                title = title?.Trim().Trim('"', '\'', '`', ' ', '!', '.');
                if (string.IsNullOrEmpty(title)) return null;

                // En fazla 5 kelime
                var words = title.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 5)
                    title = string.Join(" ", words, 0, 5);

                // Başlık 50 karakteri geçmesin
                if (title.Length > 50)
                    title = title.Substring(0, 47) + "...";

                return title;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Error generating chat title with AI");
                return null;
            }
        }

        private async Task<string> GetRawTitleFromProviderAsync(string userMessage)
        {
            const string systemPrompt =
                "Sen bir sohbet başlığı oluşturucusun. " +
                "Kullanıcının isteğini konu olarak özetleyen, en fazla 5 kelimelik, " +
                "tırnak işareti ve noktalama içermeyen, sade bir Türkçe başlık oluştur. " +
                "Başlık yalnızca konuyu tanımlamalı; selamlama, yorum veya heyecan ifadesi içermemelidir. " +
                "Sadece başlığı yaz.";

            var messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user",   content = userMessage  }
            };

            var provider = AiConfig.GetActiveProvider();

            if (provider == "DEMO")
            {
                return DemoAiProvider.Title(userMessage);
            }
            if (provider == "GEMINI")
            {
                var apiKey = EnvReader.GeminiApiKey;
                var model  = AiConfig.Gemini.Model;
                var apiUrl = $"{AiConfig.Gemini.BaseUrl}/{model}:generateContent?key={apiKey}";

                var requestBody = new
                {
                    systemInstruction = new { parts = new[] { new { text = systemPrompt } } },
                    contents = new[]
                    {
                        new { role = "user", parts = new[] { new { text = userMessage } } }
                    }
                };

                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var json = JsonConvert.DeserializeObject<dynamic>(await response.Content.ReadAsStringAsync());
                return (string)json.candidates[0].content.parts[0].text;
            }
            else
            {
                var apiKey = EnvReader.OpenRouterApiKey;
                var apiUrl = AiConfig.OpenRouter.Url;
                var model  = AiConfig.OpenRouter.Model;

                var requestBody = new { model = model, messages = messages };
                var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Headers.Add("Authorization", $"Bearer {apiKey}");
                request.Content = new StringContent(JsonConvert.SerializeObject(requestBody), Encoding.UTF8, "application/json");

                var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();
                var json = JsonConvert.DeserializeObject<dynamic>(await response.Content.ReadAsStringAsync());
                return (string)json.choices[0].message.content;
            }
        }
    }
}

