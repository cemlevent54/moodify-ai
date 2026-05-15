using System;
using System.IO;
using System.Text;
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

                var chatService = new ChatService();
                var result = await chatService.ProcessStreamingChatAsync(
                    dto.UserId, 
                    dto.SessionId, 
                    dto.Content,
                    async (chunk) => {
                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { text = chunk, sessionId = dto.SessionId })}\n\n");
                        context.Response.Flush();
                        await Task.CompletedTask;
                    }
                );

                // Final response
                context.Response.Write($"data: {JsonConvert.SerializeObject(new { done = true, text = result.FinalText, hasAction = result.FinalActionData != null, actionData = result.FinalActionData })}\n\n");
                context.Response.Flush();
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
