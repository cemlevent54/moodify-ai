using System;
using System.IO;
using System.Text;
using System.Web;
using Newtonsoft.Json;
using NLog;
using moodify_ai_app.Services;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Linq;
using moodify_ai_app.Infrastructure;
using moodify_ai_app.Repositories;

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

    public class ChatDeleteRequestDto
    {
        public Guid SessionId { get; set; }
    }

    public class ChatRegenerateRequestDto
    {
        public Guid MessageId { get; set; }
    }

    public class ChatController : HttpTaskAsyncHandler
    {
        private static readonly Logger _logger = LogManager.GetCurrentClassLogger();
        // 5-second idempotency window for /api/chat/regenerate — guards rapid double-clicks.
        private static readonly ConcurrentDictionary<Guid, DateTime> _regenerateInFlight = new ConcurrentDictionary<Guid, DateTime>();
        private const int RegenerateIdempotencyWindowSeconds = 5;
        private readonly ChatService _chatService = new ChatService();
        private readonly AiService _aiService = new AiService();

        public override async Task ProcessRequestAsync(HttpContext context)
        {
            // CC.4 — issue/echo X-Request-Id so frontend, server logs, and downstream
            // services share a single correlation id per request.
            string requestId = RequestContext.EnsureRequestId(context);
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
                    else if (path.EndsWith("/api/chat/playlists"))
                    {
                        await HandleGetPlaylists(context);
                    }
                    else if (path.EndsWith("/api/chat/session-playlist"))
                    {
                        await HandleGetSessionPlaylist(context);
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
                else if (path.EndsWith("/api/chat/delete"))
                {
                    await HandleDeleteSession(context, requestBody);
                }
                else if (path.EndsWith("/api/chat/regenerate"))
                {
                    await HandleRegenerate(context, requestBody);
                }
                else
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Endpoint not found."));
                }
            }
            catch (Exception ex)
            {
                // Prefer the per-request id so logs + client error codes match
                string correlationId = requestId ?? Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                if (ex is Npgsql.NpgsqlException || ex is TimeoutException)
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Database connection or query failed in ChatController.");
                    context.Response.StatusCode = 503;
                    WriteResponse(context, ApiResponse<object>.CreateError($"Veritabanı bağlantısı sağlanamadı. Lütfen daha sonra tekrar deneyiniz. (Hata Kodu: {correlationId})"));
                }
                else if (ex.Message.Contains("Spotify") || ex.Message.Contains("AI Provider") || ex is System.Net.Http.HttpRequestException)
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] External API dependency failed in ChatController.");
                    context.Response.StatusCode = 502;
                    WriteResponse(context, ApiResponse<object>.CreateError($"Harici servis bağlantısı başarısız oldu. Lütfen daha sonra tekrar deneyiniz. (Hata Kodu: {correlationId})"));
                }
                else
                {
                    _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Unexpected error in ChatController.");
                    context.Response.StatusCode = 500;
                    WriteResponse(context, ApiResponse<object>.CreateError($"İşlem sırasında beklenmeyen bir hata oluştu. (Hata Kodu: {correlationId})"));
                }
            }
        }

        private async Task HandleGetSessionPlaylist(HttpContext context)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                string sessionIdStr = context.Request.QueryString["sessionId"];
                if (!Guid.TryParse(sessionIdStr, out Guid sessionId))
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Geçersiz sessionId."));
                    return;
                }

                var chatService = new ChatService();
                if (!chatService.IsSessionOwnedByUser(sessionId, user.UserId))
                {
                    context.Response.StatusCode = 403;
                    WriteResponse(context, ApiResponse<object>.CreateError("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır."));
                    return;
                }

                var playlist = new ChatRepository().GetSessionSpotifyPlaylist(sessionId);
                if (playlist == null)
                {
                    WriteResponse(context, ApiResponse<object>.CreateSuccess((object)null));
                    return;
                }

                WriteResponse(context, ApiResponse<object>.CreateSuccess(new {
                    spotifyPlaylistId  = playlist.Value.PlaylistId,
                    spotifyPlaylistUrl = playlist.Value.PlaylistUrl,
                    playlistName       = playlist.Value.PlaylistName
                }));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error getting session playlist");
                WriteResponse(context, ApiResponse<object>.CreateError("Session playlist yüklenirken bir hata oluştu."));
            }
        }

        private async Task HandleGetPlaylists(HttpContext context)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                string sessionIdStr = context.Request.QueryString["sessionId"];
                if (!Guid.TryParse(sessionIdStr, out Guid sessionId))
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Geçersiz sessionId."));
                    return;
                }

                var chatService = new ChatService();
                var playlists = chatService.GetSessionPlaylists(sessionId, user.UserId);
                WriteResponse(context, ApiResponse<object>.CreateSuccess(playlists));
            }
            catch (UnauthorizedAccessException ex)
            {
                context.Response.StatusCode = 403;
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error getting session playlists");
                WriteResponse(context, ApiResponse<object>.CreateError("Playlistler yüklenirken bir hata oluştu."));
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
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                string sessionIdStr = context.Request.QueryString["sessionId"];
                if (!Guid.TryParse(sessionIdStr, out Guid sessionId))
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("Geçersiz sessionId."));
                    return;
                }

                var chatService = new ChatService();
                if (!chatService.IsSessionOwnedByUser(sessionId, user.UserId))
                {
                    context.Response.StatusCode = 403;
                    WriteResponse(context, ApiResponse<object>.CreateError("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır."));
                    return;
                }

                var messages = chatService.GetSessionMessages(sessionId, user.UserId);
                var sessions = new ChatService().GetUserSessions(user.UserId, 0);
                var session = sessions.FirstOrDefault(s => s.SessionId == sessionId);
                var result = new { title = session?.Title ?? "Sohbet", messages = messages };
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
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                int limit = 5;
                string limitParam = context.Request.QueryString["limit"];
                if (limitParam == "all") limit = 0;
                else if (int.TryParse(limitParam, out int parsed) && parsed > 0) limit = parsed;

                var sessions = new ChatService().GetUserSessions(user.UserId, limit);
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
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                var dto = JsonConvert.DeserializeObject<ChatMessageRequestDto>(requestBody);
                if (dto == null || string.IsNullOrWhiteSpace(dto.Content))
                {
                    context.Response.ContentType = "application/json";
                    WriteResponse(context, ApiResponse<object>.CreateError("Gövde ve İçerik alanları zorunludur."));
                    return;
                }

                string content = dto.Content.Trim();
                if (string.IsNullOrEmpty(content))
                {
                    context.Response.ContentType = "application/json";
                    WriteResponse(context, ApiResponse<object>.CreateError("Mesaj içeriği boş olamaz."));
                    return;
                }

                if (content.Length > 8000)
                {
                    context.Response.ContentType = "application/json";
                    WriteResponse(context, ApiResponse<object>.CreateError("Mesaj içeriği en fazla 8000 karakter olabilir."));
                    return;
                }

                // Rate Limiting: LLM maliyet ve kötüye kullanım koruması (Kullanıcı başına dakikada max 10 mesaj)
                if (RateLimiter.IsLimitExceeded($"chat_{user.UserId}", 10, 60))
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 429;
                    context.Response.Headers.Add("Retry-After", "60");
                    WriteResponse(context, ApiResponse<object>.CreateError("Çok hızlı mesaj gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz."));
                    return;
                }

                var chatService = new ChatService();
                if (dto.SessionId != Guid.Empty && !chatService.IsSessionOwnedByUser(dto.SessionId, user.UserId))
                {
                    context.Response.ContentType = "application/json";
                    context.Response.StatusCode = 403;
                    WriteResponse(context, ApiResponse<object>.CreateError("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır."));
                    return;
                }

                // 1. SSE Setup
                context.Response.ContentType = "text/event-stream";
                context.Response.Buffer = false;
                context.Response.CacheControl = "no-cache";

                var result = await chatService.ProcessStreamingChatAsync(
                    user.UserId,
                    dto.SessionId,
                    content,
                    async (chunk) => {
                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { text = chunk })}\n\n");
                        context.Response.Flush();
                        await Task.CompletedTask;
                    }
                );

                // Final response — include real sessionId + messageId so frontend can navigate / wire regenerate
                var sendDonePayload = new
                {
                    done = true,
                    text = result.FinalText,
                    hasAction = result.FinalActionData != null,
                    actionData = result.FinalActionData,
                    sessionId = result.SessionId,
                    messageId = result.AiMessageId
                };
                context.Response.Write($"data: {JsonConvert.SerializeObject(sendDonePayload)}\n\n");
                context.Response.Flush();
            }
            catch (Exception ex)
            {
                string correlationId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Error in HandleSendMessage streaming.");
                try {
                    context.Response.Write($"data: {JsonConvert.SerializeObject(new { error = $"İşlem sırasında beklenmeyen bir hata oluştu. (Hata Kodu: {correlationId})" })}\n\n");
                    context.Response.Flush();
                } catch { /* Response might be closed */ }
            }
        }

        private async Task HandleExecuteAction(HttpContext context, string requestBody)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                var dto = JsonConvert.DeserializeObject<ChatActionRequestDto>(requestBody);
                if (dto == null || dto.DraftId == Guid.Empty)
                {
                    WriteResponse(context, ApiResponse<object>.CreateError("DraftId alanı zorunludur."));
                    return;
                }

                var chatService = new ChatService();
                string spotifyUrl = await chatService.ExecutePlaylistCreationAsync(dto.DraftId, user.UserId);

                WriteResponse(context, ApiResponse<object>.CreateSuccess(new { 
                    spotifyUrl = spotifyUrl 
                }, "Çalma listeniz Spotify hesabınızda başarıyla oluşturuldu!"));
            }
            catch (UnauthorizedAccessException ex)
            {
                context.Response.StatusCode = 403;
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (KeyNotFoundException ex)
            {
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error executing Spotify action");
                WriteResponse(context, ApiResponse<object>.CreateError("Çalma listesi oluşturulurken beklenmeyen bir hata oluştu."));
            }
        }

        private async Task HandleDeleteSession(HttpContext context, string requestBody)
        {
            try
            {
                var authHelper = new AuthHelper(context);
                var user = authHelper.GetCurrentUser();
                if (user == null)
                {
                    context.Response.StatusCode = 401;
                    WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                    return;
                }

                // Rate limit: 30 silme / 60sn — UI'dan toplu silme spam'ini engeller,
                // normal kullanıcı için fazlasıyla yeterli.
                if (RateLimiter.IsLimitExceeded($"chat_delete_{user.UserId}", 30, 60))
                {
                    context.Response.StatusCode = 429;
                    context.Response.Headers.Add("Retry-After", "60");
                    WriteResponse(context, ApiResponse<object>.CreateError("Çok hızlı silme isteği gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz."));
                    return;
                }

                ChatDeleteRequestDto dto;
                try { dto = JsonConvert.DeserializeObject<ChatDeleteRequestDto>(requestBody ?? ""); }
                catch { dto = null; }

                if (dto == null || dto.SessionId == Guid.Empty)
                {
                    context.Response.StatusCode = 400;
                    WriteResponse(context, ApiResponse<object>.CreateError("Geçerli bir sessionId gönderilmelidir."));
                    return;
                }

                var chatService = new ChatService();
                bool deleted;
                try
                {
                    deleted = chatService.DeleteChatSession(dto.SessionId, user.UserId);
                }
                catch (UnauthorizedAccessException ex)
                {
                    context.Response.StatusCode = 403;
                    WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
                    return;
                }

                if (!deleted)
                {
                    context.Response.StatusCode = 404;
                    WriteResponse(context, ApiResponse<object>.CreateError("Sohbet oturumu bulunamadı."));
                    return;
                }

                _logger.Info($"Chat session deleted. userId={user.UserId}, sessionId={dto.SessionId}");
                WriteResponse(context, ApiResponse<object>.CreateSuccess(new { ok = true }, "Sohbet oturumu silindi."));
                await Task.CompletedTask;
            }
            catch (Exception ex)
            {
                string correlationId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Unexpected error while deleting chat session.");
                context.Response.StatusCode = 500;
                WriteResponse(context, ApiResponse<object>.CreateError($"Sohbet silinirken beklenmeyen bir hata oluştu. (Hata Kodu: {correlationId})"));
            }
        }

        // Phase 3.A.2 — POST /api/chat/regenerate
        private async Task HandleRegenerate(HttpContext context, string requestBody)
        {
            var authHelper = new AuthHelper(context);
            var user = authHelper.GetCurrentUser();
            if (user == null)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 401;
                WriteResponse(context, ApiResponse<object>.CreateError("Kimlik doğrulama başarısız. Lütfen tekrar giriş yapın."));
                return;
            }

            ChatRegenerateRequestDto dto;
            try { dto = JsonConvert.DeserializeObject<ChatRegenerateRequestDto>(requestBody ?? ""); }
            catch { dto = null; }

            if (dto == null || dto.MessageId == Guid.Empty)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 400;
                WriteResponse(context, ApiResponse<object>.CreateError("Geçerli bir messageId gönderilmelidir."));
                return;
            }

            // Idempotency: reject duplicate within RegenerateIdempotencyWindowSeconds
            var now = DateTime.UtcNow;
            // Opportunistic prune of expired entries (keeps the dictionary bounded)
            foreach (var kvp in _regenerateInFlight)
            {
                if ((now - kvp.Value).TotalSeconds > RegenerateIdempotencyWindowSeconds)
                {
                    _regenerateInFlight.TryRemove(kvp.Key, out _);
                }
            }
            if (_regenerateInFlight.TryGetValue(dto.MessageId, out DateTime startedAt) &&
                (now - startedAt).TotalSeconds < RegenerateIdempotencyWindowSeconds)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 409;
                WriteResponse(context, ApiResponse<object>.CreateError("Bu mesaj zaten yeniden üretiliyor."));
                return;
            }
            _regenerateInFlight[dto.MessageId] = now;

            // Rate limit (cheap defense in depth alongside idempotency)
            if (RateLimiter.IsLimitExceeded($"chat_regenerate_{user.UserId}", 10, 60))
            {
                _regenerateInFlight.TryRemove(dto.MessageId, out _);
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 429;
                context.Response.Headers.Add("Retry-After", "60");
                WriteResponse(context, ApiResponse<object>.CreateError("Çok hızlı yeniden üretme isteği gönderiyorsunuz. Lütfen biraz bekleyip tekrar deneyiniz."));
                return;
            }

            try
            {
                context.Response.ContentType = "text/event-stream";
                context.Response.Buffer = false;
                context.Response.CacheControl = "no-cache";

                var result = await _chatService.RegenerateAiMessageAsync(
                    user.UserId,
                    dto.MessageId,
                    async (chunk) =>
                    {
                        context.Response.Write($"data: {JsonConvert.SerializeObject(new { text = chunk })}\n\n");
                        context.Response.Flush();
                        await Task.CompletedTask;
                    });

                var donePayload = new
                {
                    done = true,
                    text = result.FinalText,
                    hasAction = result.FinalActionData != null,
                    actionData = result.FinalActionData,
                    sessionId = result.SessionId,
                    messageId = result.AiMessageId
                };
                context.Response.Write($"data: {JsonConvert.SerializeObject(donePayload)}\n\n");
                context.Response.Flush();
                _logger.Info($"Regenerated AI message. userId={user.UserId}, replacedMessageId={dto.MessageId}");
            }
            catch (UnauthorizedAccessException)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 403;
                WriteResponse(context, ApiResponse<object>.CreateError("Bu mesaja erişim yetkiniz bulunmamaktadır."));
            }
            catch (KeyNotFoundException ex)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 404;
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (InvalidOperationException ex)
            {
                context.Response.ContentType = "application/json";
                context.Response.StatusCode = 400;
                WriteResponse(context, ApiResponse<object>.CreateError(ex.Message));
            }
            catch (Exception ex)
            {
                string correlationId = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpper();
                _logger.Error(ex, $"[CORRELATION_ID: {correlationId}] Error in HandleRegenerate.");
                try
                {
                    context.Response.Write($"data: {JsonConvert.SerializeObject(new { error = $"Yeniden üretme başarısız oldu. (Hata Kodu: {correlationId})" })}\n\n");
                    context.Response.Flush();
                }
                catch { /* response already closed */ }
            }
            finally
            {
                _regenerateInFlight.TryRemove(dto.MessageId, out _);
            }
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
