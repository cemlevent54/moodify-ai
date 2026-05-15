using System;
using System.IO;
using System.Web;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.Services;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using moodify_ai_app.Repositories;
using moodify_ai_app.Infrastructure;

namespace moodify_ai_app.Controllers
{
    public class ChatMessageRequestDto
    {
        public Guid SessionId { get; set; }
        public string Content { get; set; }
        public Guid UserId { get; set; }
    }

    public class ChatActionRequestDto
    {
        public Guid DraftId { get; set; }
        public Guid UserId { get; set; }
    }

    public class ChatController : HttpTaskAsyncHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        private readonly ChatService _chatService = new ChatService();
        private readonly AiService _aiService = new AiService();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            try
            {
                context.Response.ContentType = "application/json; charset=utf-8";
                context.Response.ContentEncoding = System.Text.Encoding.UTF8;

                string method = context.Request.HttpMethod.ToUpper();
                string path = context.Request.Path.ToLower();

                if (method == "GET")
                {
                    if (path.EndsWith("/api/chat/sessions"))
                    {
                        await HandleGetSessions(context);
                    }
                    else if (path.EndsWith("/api/chat/messages"))
                    {
                        await HandleGetMessages(context);
                    }
                    else
                    {
                        WriteResponse(context, ApiResponse<object>.CreateError("Endpoint not found."));
                    }
                    return;
                }

                if (method != "POST")
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Only POST and GET are supported."));
                    return;
                }

                string requestBody;
                using (var reader = new StreamReader(context.Request.InputStream))
                {
                    requestBody = await reader.ReadToEndAsync();
                }

                if (path.EndsWith("/api/chat/send"))
                {
                    await HandleSendMessage(context, requestBody);
                }
                else if (path.EndsWith("/api/chat/execute-action"))
                {
                    await HandleExecuteAction(context, requestBody);
                }
                else
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Endpoint not found."));
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in ChatController");
                WriteResponse(context, ApiResponse<object>.CreateError("Internal server error."));
            }
        }

        private async Task HandleGetMessages(HttpContext context)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Unauthorized."));
                    return;
                }

                string sessionIdStr = context.Request.QueryString["sessionId"];
                if (!Guid.TryParse(sessionIdStr, out Guid sessionId))
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Geçersiz sessionId."));
                    return;
                }

                var messages = new ChatRepository().GetSessionMessagesFull(sessionId);
                var result = messages.Select(m => new {
                    role = (int)m.Role == 1 ? "user" : "assistant",
                    text = (string)m.Content,
                    isActionable = (bool)m.IsActionable,
                    hasAction = (Guid?)m.DraftId != null,
                    actionData = (Guid?)m.DraftId != null ? new { 
                        draftId = m.DraftId, 
                        playlistName = m.PlaylistName,
                        songs = m.Songs 
                    } : null
                }).ToList();

                WriteResponse(context, ApiResponse<object>.CreateSuccess(result));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error getting messages");
                WriteResponse(context, ApiResponse<object>.CreateError("Mesajlar yüklenirken bir hata oluştu."));
            }
        }

        private async Task HandleGetSessions(HttpContext context)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                
                if (user == null)
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Unauthorized."));
                    return;
                }

                var sessions = new ChatRepository().GetUserSessions(user.UserId);
                WriteResponse(context, ApiResponse<List<ChatSession>>.CreateSuccess(sessions));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error getting user sessions");
                WriteResponse(context, ApiResponse<object>.CreateError("Oturumlar yüklenirken bir hata oluştu."));
            }
        }

        private async Task HandleSendMessage(HttpContext context, string requestBody)
        {
            try
            {
                var dto = JsonConvert.DeserializeObject<ChatMessageRequestDto>(requestBody);
                if (dto == null || string.IsNullOrWhiteSpace(dto.Content))
                {
                    context.Response.ContentType = "application/json";
                    WriteResponse(context, ApiResponse<object>.CreateError("SessionId and Content are required."));
                    return;
                }

                // 1. SSE Setup
                context.Response.ContentType = "text/event-stream";
                context.Response.Buffer = false;
                context.Response.CacheControl = "no-cache";

                var chatRepository = new ChatRepository();
                var sessionId = dto.SessionId;

                // 2. Session check/create
                if (sessionId == Guid.Empty)
                {
                    string title = dto.Content.Length > 30 ? dto.Content.Substring(0, 30) + "..." : dto.Content;
                    sessionId = chatRepository.CreateSession(dto.UserId, title);
                }

                // 3. Save user message
                _logger.Info($"Saving user message for session {sessionId}");
                chatRepository.SaveMessage(sessionId, 1, dto.Content);

                // 4. Get history and Spotify status
                var historyRecords = chatRepository.GetSessionMessages(sessionId, 10);
                var historyForAi = historyRecords.Select(r => (
                    Role: r.Role == 1 ? "user" : (r.Role == 2 ? "assistant" : "system"),
                    Content: r.Content
                )).ToList();

                var spotifyStatus = new UserRepository().GetSpotifyStatus(dto.UserId);

                // 5. Start Streaming from AI
                _logger.Info($"Starting AI stream for user {dto.UserId}");
                using (var aiResponse = await _aiService.GetAiStreamResponseAsync(historyForAi, spotifyStatus.IsConnected, spotifyStatus.SpotifyUsername))
                {
                    if (!aiResponse.IsSuccessStatusCode)
                    {
                        var errorMsg = await aiResponse.Content.ReadAsStringAsync();
                        _logger.Error($"AI Provider returned error: {aiResponse.StatusCode} - {errorMsg}");
                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { error = "AI sağlayıcısı hata döndürdü." })}\n\n");
                        context.Response.Flush();
                        return;
                    }

                    using (var stream = await aiResponse.Content.ReadAsStreamAsync())
                    using (var reader = new StreamReader(stream))
                    {
                        var fullResponseBuilder = new System.Text.StringBuilder();

                        while (!reader.EndOfStream)
                        {
                            var line = await reader.ReadLineAsync();
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            if (line.StartsWith("data: "))
                            {
                                var dataPart = line.Substring(6);
                                _logger.Debug($"AI Stream Raw Data: {dataPart}");
                                if (dataPart == "[DONE]") break;

                                try
                                {
                                    var json = JsonConvert.DeserializeObject<dynamic>(dataPart);
                                    string content = "";
                                    
                                    string provider = AiConfig.GetActiveProvider();
                                    if (provider == "GEMINI")
                                    {
                                        var candidates = json.candidates;
                                        if (candidates != null)
                                        {
                                            foreach (var cand in candidates)
                                            {
                                                if (cand.content?.parts != null)
                                                {
                                                    foreach (var part in cand.content.parts)
                                                    {
                                                        content += (string)part.text ?? "";
                                                    }
                                                }
                                            }
                                        }
                                    }
                                    else // OpenRouter / OpenAI
                                    {
                                        content = json.choices?[0]?.delta?.content ?? "";
                                    }

                                    if (!string.IsNullOrEmpty(content))
                                    {
                                        fullResponseBuilder.Append(content);
                                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { text = content, sessionId = sessionId })}\n\n");
                                        context.Response.Flush();
                                    }
                                }
                                catch { /* Skip malformed chunks */ }
                            }
                        }

                        // 6. Finalize: Save AI message and handle actions
                        string finalFullText = fullResponseBuilder.ToString();
                        _logger.Info($"Final text gathered: {finalFullText.Length} chars. Parsing...");
                        var parsed = new AiService().ParseAiResponse(finalFullText);
                        bool isActionable = parsed.ActionData != null;

                        string aiTextContent = parsed.Text;
                        object finalActionData = null;

                        if (isActionable)
                        {
                            string intent = parsed.ActionData.intent?.ToString().ToLower();
                            if (intent == "create_playlist" || intent == "music_recommendation" || intent == "recommend_songs")
                            {
                                var songs = parsed.ActionData.songs?.ToObject<List<string>>();
                                if (songs != null && songs.Count > 0)
                                {
                                    string playlistName = parsed.ActionData.playlist_name ?? "Moodify Listesi";
                                    bool autoSave = parsed.ActionData.auto_save == true || parsed.ActionData.auto_save?.ToString().ToLower() == "true";

                                    // Create draft anyway
                                    Guid aiMessageId = chatRepository.SaveMessage(sessionId, 2, aiTextContent, isActionable, (object)parsed.ActionData);
                                    Guid draftId = chatRepository.CreatePendingPlaylist(sessionId, playlistName, songs, aiMessageId);

                                    string spotifyUrl = null;

                                    // BACKEND AUTO-SAVE LOGIC
                                    if (autoSave && spotifyStatus.IsConnected)
                                    {
                                        try {
                                            _logger.Info("Starting Backend Auto-Save...");
                                            var spotifyService = new SpotifyService();
                                            var accessToken = await spotifyService.GetValidAccessTokenAsync(dto.UserId);
                                            
                                            List<string> matchedUris = new List<string>();
                                            foreach (var s in songs) {
                                                var uri = await spotifyService.SearchTrackAsync(accessToken, s);
                                                if (!string.IsNullOrEmpty(uri)) matchedUris.Add(uri);
                                            }

                                            if (matchedUris.Count > 0) {
                                                var playlistId = await spotifyService.CreateFullPlaylistAsync(accessToken, playlistName, matchedUris);
                                                spotifyUrl = $"https://open.spotify.com/playlist/{playlistId}";
                                                
                                                _logger.Info($"Backend Auto-Save successful: {spotifyUrl}");
                                            }
                                        } catch (Exception ex) {
                                            _logger.Error(ex, "Backend Auto-Save failed");
                                        }
                                    }

                                    finalActionData = new { 
                                        draftId = draftId, 
                                        playlistName = playlistName,
                                        songs = songs,
                                        auto_save = autoSave,
                                        isExecuted = spotifyUrl != null,
                                        spotifyUrl = spotifyUrl
                                    };
                                }
                            }
                        }
                        else 
                        {
                            chatRepository.SaveMessage(sessionId, 2, aiTextContent);
                        }

                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { done = true, text = aiTextContent, hasAction = finalActionData != null, actionData = finalActionData })}\n\n");
                        context.Response.Flush();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in HandleSendMessage streaming");
                try {
                    context.Response.Write($"data: {JsonConvert.SerializeObject(new { error = "İşlem sırasında bir hata oluştu." })}\n\n");
                    context.Response.Flush();
                } catch { /* Response might be closed */ }
            }
        }

        private async Task HandleExecuteAction(HttpContext context, string requestBody)
        {
            var dto = JsonConvert.DeserializeObject<ChatActionRequestDto>(requestBody);
            if (dto == null || dto.DraftId == Guid.Empty)
            {
                WriteResponse(context, ApiResponse<object>.CreateError("DraftId is required."));
                return;
            }

            // Spotify execution logic will come here
            // result = await _spotifyService.ExecutePlaylistCreation(dto.DraftId, dto.UserId);
            
            _logger.Info($"Mocking Spotify Execution for DraftId: {dto.DraftId}");
            
            WriteResponse(context, ApiResponse<object>.CreateSuccess(new { 
                spotifyUrl = "https://open.spotify.com/playlist/mock_id" 
            }, "Liste başarıyla oluşturuldu!"));
        }

        private void WriteResponse(HttpContext context, object responseObj)
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver(),
                Formatting = Formatting.Indented
            };
            context.Response.Write(JsonConvert.SerializeObject(responseObj, settings));
        }
    }
}
