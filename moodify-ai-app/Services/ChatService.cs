using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using System.Text;
using moodify_ai_app.Repositories;

namespace moodify_ai_app.Services
{
    public class ChatResponseDto
    {
        public Guid SessionId { get; set; }
        public string Text { get; set; }
        public bool HasAction { get; set; }
        public object ActionData { get; set; }
        public Guid MessageId { get; set; }
    }

    public class ChatService
    {
        private readonly ChatRepository _chatRepository;
        private readonly AiService _aiService;

        public ChatService()
        {
            _chatRepository = new ChatRepository();
            _aiService = new AiService();
        }

        public Guid EnsureSession(Guid userId, Guid sessionId, string firstMessage)
        {
            if (sessionId == Guid.Empty)
            {
                string title = firstMessage.Length > 30 ? firstMessage.Substring(0, 30) + "..." : firstMessage;
                return _chatRepository.CreateSession(userId, title);
            }
            return sessionId;
        }

        public void SaveUserMessage(Guid sessionId, Guid userId, string content)
        {
            if (!_chatRepository.IsSessionOwnedByUser(sessionId, userId))
            {
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            }
            _chatRepository.SaveMessage(sessionId, 1, content);
        }

        public async Task<(string FinalText, object ActionData, Guid AiMessageId)> HandlePostStreamProcessingAsync(Guid userId, Guid sessionId, string finalFullText)
        {
            var parsed = _aiService.ParseAiResponse(finalFullText);
            bool isActionable = parsed.ActionData != null;
            string aiTextContent = parsed.Text;
            object finalActionData = null;
            Guid aiMessageId = Guid.Empty;

            if (isActionable)
            {
                string intent = parsed.ActionData.intent?.ToString().ToLower();
                if (intent == "create_playlist" || intent == "music_recommendation" || intent == "recommend_songs")
                {
                    List<string> songs = parsed.ActionData.songs?.ToObject<List<string>>();
                    if (songs != null && songs.Count > 0)
                    {
                        string playlistName = parsed.ActionData.playlist_name ?? "Moodify Listesi";
                        bool autoSave = parsed.ActionData.auto_save == true || parsed.ActionData.auto_save?.ToString().ToLower() == "true";
                        string moodTheme = parsed.ActionData.mood_theme?.ToString();

                        // 1. Save message and draft
                        aiMessageId = _chatRepository.SaveMessage(sessionId, 2, aiTextContent, isActionable, (object)parsed.ActionData);
                        Guid draftId = _chatRepository.CreatePendingPlaylist(sessionId, playlistName, songs, aiMessageId);

                        string spotifyUrl = null;

                        // 2. Perform Backend Auto-Save if needed
                        var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);
                        if (autoSave && spotifyStatus.IsConnected)
                        {
                            var saved = await TryPerformAutoSaveAsync(userId, sessionId, playlistName, songs, moodTheme);
                            if (saved.HasValue)
                            {
                                spotifyUrl = saved.Value.Url;
                                _chatRepository.UpdatePlaylistStatusAndUrl(
                                    draftId, "Created", saved.Value.Url, saved.Value.PlaylistId);
                            }
                        }

                        finalActionData = new
                        {
                            draftId = draftId,
                            playlistName = playlistName,
                            songs = songs,
                            auto_save = autoSave,
                            mood_theme = moodTheme,
                            isExecuted = spotifyUrl != null,
                            spotifyUrl = spotifyUrl
                        };
                    }
                    else
                    {
                        aiMessageId = _chatRepository.SaveMessage(sessionId, 2, aiTextContent, isActionable, (object)parsed.ActionData);
                    }
                }
                else
                {
                    aiMessageId = _chatRepository.SaveMessage(sessionId, 2, aiTextContent, isActionable, (object)parsed.ActionData);
                }
            }
            else
            {
                aiMessageId = _chatRepository.SaveMessage(sessionId, 2, aiTextContent);
            }

            return (aiTextContent, finalActionData, aiMessageId);
        }

        public async Task<(string FinalText, object FinalActionData, Guid SessionId, Guid AiMessageId)> ProcessStreamingChatAsync(
            Guid userId,
            Guid sessionId,
            string userContent,
            Func<string, Task> onChunkReceived)
        {
            // 1. Ensure Session & Verify Ownership
            if (sessionId != Guid.Empty && !_chatRepository.IsSessionOwnedByUser(sessionId, userId))
            {
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            }
            bool isNewSession = sessionId == Guid.Empty;
            sessionId = EnsureSession(userId, sessionId, userContent);

            // 2. Save User Message
            SaveUserMessage(sessionId, userId, userContent);

            // 3. Prepare AI Request
            var chatRepository = new ChatRepository();
            var historyRecords = chatRepository.GetSessionMessages(sessionId, 10);
            var historyForAi = historyRecords.Select(r => (
                Role: r.Role == 1 ? "user" : (r.Role == 2 ? "assistant" : "system"),
                Content: r.Content
            )).ToList();

            var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);

            // 4. Start AI Stream
            using (var aiResponse = await _aiService.GetAiStreamResponseAsync(historyForAi, spotifyStatus.IsConnected, spotifyStatus.Username))
            {
                if (!aiResponse.IsSuccessStatusCode)
                {
                    throw new Exception("AI Provider Error: " + aiResponse.StatusCode);
                }

                using (var stream = await aiResponse.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream))
                {
                    var fullResponseBuilder = new StringBuilder();

                    while (!reader.EndOfStream)
                    {
                        var line = await reader.ReadLineAsync();
                        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ")) continue;

                        var dataPart = line.Substring(6);
                        if (dataPart == "[DONE]") break;

                        string content = _aiService.ParseStreamChunk(dataPart);
                        if (!string.IsNullOrEmpty(content))
                        {
                            fullResponseBuilder.Append(content);
                            await onChunkReceived(content);
                        }
                    }

                    // 5. Post-Stream Processing
                    string finalFullText = fullResponseBuilder.ToString();
                    var postResult = await HandlePostStreamProcessingAsync(userId, sessionId, finalFullText);

                    // 6. Generate and set AI title if new session
                    if (isNewSession)
                    {
                        await GenerateAndSetSessionTitleAsync(sessionId, userContent);
                    }

                    return (postResult.FinalText, postResult.ActionData, sessionId, postResult.AiMessageId);
                }
            }
        }

        private async Task<(string Url, string PlaylistId)?> TryPerformAutoSaveAsync(
            Guid userId, Guid sessionId, string playlistName, List<string> songs, string moodTheme = null)
        {
            try
            {
                var spotifyService = SpotifyService.Create();
                var accessToken = await spotifyService.GetValidAccessTokenAsync(userId);
                if (string.IsNullOrEmpty(accessToken)) return null;

                List<string> matchedUris = new List<string>();
                foreach (var s in songs)
                {
                    var uri = await spotifyService.SearchTrackAsync(accessToken, s);
                    if (!string.IsNullOrEmpty(uri)) matchedUris.Add(uri);
                }

                if (matchedUris.Count == 0) return null;

                return await SaveToSessionPlaylistAsync(
                    userId, sessionId, playlistName, matchedUris, accessToken, spotifyService, moodTheme);
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Service-level auto-save failed");
            }
            return null;
        }

        // Core logic: create session playlist on first save, add tracks on subsequent saves
        private async Task<(string Url, string PlaylistId)> SaveToSessionPlaylistAsync(Guid userId, Guid sessionId, string playlistName, List<string> matchedUris, string accessToken, SpotifyService spotifyService, string moodTheme = null)
        {
            var existing = _chatRepository.GetSessionSpotifyPlaylist(sessionId);

            string spotifyPlaylistId;
            string spotifyUrl;

            if (existing.HasValue)
            {
                spotifyPlaylistId = Infrastructure.SpotifyPlaylistIdHelper.Normalize(existing.Value.PlaylistId)
                    ?? existing.Value.PlaylistId;
                spotifyUrl = existing.Value.PlaylistUrl ?? $"https://open.spotify.com/playlist/{spotifyPlaylistId}";
                await spotifyService.AddTracksToPlaylistAsync(accessToken, spotifyPlaylistId, matchedUris);
            }
            else
            {
                spotifyPlaylistId = await spotifyService.CreateFullPlaylistAsync(accessToken, playlistName, matchedUris);
                spotifyPlaylistId = Infrastructure.SpotifyPlaylistIdHelper.Normalize(spotifyPlaylistId) ?? spotifyPlaylistId;
                spotifyUrl = $"https://open.spotify.com/playlist/{spotifyPlaylistId}";

                if (!_chatRepository.SetSessionSpotifyPlaylist(sessionId, spotifyPlaylistId, spotifyUrl, playlistName))
                {
                    NLog.LogManager.GetCurrentClassLogger().Warn(
                        $"chat_sessions.spotify_playlist_id not saved. sessionId={sessionId}, playlistId={spotifyPlaylistId}");
                }

                await TryUploadCustomCoverAsync(spotifyService, accessToken, spotifyPlaylistId, playlistName, moodTheme);
            }

            return (spotifyUrl, spotifyPlaylistId);
        }

        private async Task TryUploadCustomCoverAsync(SpotifyService spotifyService, string accessToken, string spotifyPlaylistId, string playlistName, string moodTheme)
        {
            try
            {
                string base64Jpeg = spotifyService.GenerateAbstractCoverImage(playlistName, moodTheme);
                if (string.IsNullOrEmpty(base64Jpeg)) return;
                bool ok = await spotifyService.UploadPlaylistCoverImageAsync(accessToken, spotifyPlaylistId, base64Jpeg);
                if (!ok)
                {
                    NLog.LogManager.GetCurrentClassLogger().Warn($"Custom cover upload returned false. playlist={spotifyPlaylistId}, theme={moodTheme ?? "(default)"}");
                }
            }
            catch (Exception ex)
            {
                // Cover is optional — never abort the save flow.
                NLog.LogManager.GetCurrentClassLogger().Warn(ex, $"Custom cover upload threw. playlist={spotifyPlaylistId}, theme={moodTheme ?? "(default)"}");
            }
        }

        public async Task<string> SavePlaylistToSessionAsync(Guid userId, Guid draftId, string customName, List<string> matchedUris)
        {
            if (!_chatRepository.IsPlaylistOwnedByUser(draftId, userId))
                throw new UnauthorizedAccessException("Bu çalma listesini kaydetmek için yetkiniz bulunmamaktadır.");

            var draft = _chatRepository.GetPlaylistById(draftId);
            if (draft == null)
                throw new KeyNotFoundException("Taslak çalma listesi bulunamadı.");

            if (draft.Value.Status == "Created")
            {
                var already = _chatRepository.GetSessionSpotifyPlaylist(draft.Value.SessionId);
                if (already.HasValue)
                    return already.Value.PlaylistUrl ?? $"https://open.spotify.com/playlist/{already.Value.PlaylistId}";
            }

            if (matchedUris == null || matchedUris.Count == 0)
                throw new InvalidOperationException("Kaydedilecek eşleşmiş şarkı bulunamadı.");

            var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);
            if (!spotifyStatus.IsConnected)
                throw new InvalidOperationException("Spotify hesabınız bağlı değil. Lütfen önce profil ayarlarından Spotify hesabınızı bağlayın.");

            var spotifyService = SpotifyService.Create();
            var accessToken = await spotifyService.GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken))
                throw new InvalidOperationException("Spotify erişim anahtarı yenilenemedi. Lütfen Spotify bağlantınızı tazeleyin.");

            string playlistName = string.IsNullOrWhiteSpace(customName) ? draft.Value.ProposedName : customName;
            var saved = await SaveToSessionPlaylistAsync(
                userId, draft.Value.SessionId, playlistName, matchedUris, accessToken, spotifyService);

            _chatRepository.UpdatePlaylistStatusAndUrl(draftId, "Created", saved.Url, saved.PlaylistId);
            return saved.Url;
        }

        public List<moodify_ai_app.Repositories.PlaylistSummary> GetSessionPlaylists(Guid sessionId, Guid userId)
        {
            if (!_chatRepository.IsSessionOwnedByUser(sessionId, userId))
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            return _chatRepository.GetSessionPlaylists(sessionId);
        }

        public List<ChatSession> GetUserSessions(Guid userId, int limit = 0)
        {
            return _chatRepository.GetUserSessions(userId, limit);
        }

        public bool IsSessionOwnedByUser(Guid sessionId, Guid userId)
        {
            return _chatRepository.IsSessionOwnedByUser(sessionId, userId);
        }

        public bool IsPlaylistOwnedByUser(Guid playlistId, Guid userId)
        {
            return _chatRepository.IsPlaylistOwnedByUser(playlistId, userId);
        }

        public List<object> GetSessionMessages(Guid sessionId, Guid userId)
        {
            if (!_chatRepository.IsSessionOwnedByUser(sessionId, userId))
            {
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            }
            var messages = _chatRepository.GetSessionMessagesFull(sessionId);
            return messages.Select(m => {
                // mood_theme bubble'a yansıtmak için tam action_data'yı geri döndür
                dynamic ad = m.ActionData;
                string moodTheme = null;
                try { moodTheme = (string)ad?.mood_theme; } catch { }
                return (object)new {
                    messageId = (Guid)m.MessageId,
                    role = (int)m.Role == 1 ? "user" : "assistant",
                    text = (string)m.Content,
                    isActionable = (bool)m.IsActionable,
                    hasAction = (Guid?)m.DraftId != null,
                    actionData = (Guid?)m.DraftId != null ? (object)new {
                        draftId = m.DraftId,
                        playlistName = m.PlaylistName,
                        songs = m.Songs,
                        status = m.PlaylistStatus,
                        spotifyUrl = m.PlaylistSpotifyUrl,
                        isExecuted = string.Equals(m.PlaylistStatus, "Created", StringComparison.OrdinalIgnoreCase)
                            && !string.IsNullOrEmpty(m.PlaylistSpotifyUrl),
                        mood_theme = moodTheme
                    } : null
                };
            }).ToList();
        }

        public async Task<string> ExecutePlaylistCreationAsync(Guid draftId, Guid userId)
        {
            // 1. Sahiplik Kontrolü
            if (!_chatRepository.IsPlaylistOwnedByUser(draftId, userId))
            {
                throw new UnauthorizedAccessException("Bu çalma listesini oluşturmak için yetkiniz bulunmamaktadır.");
            }

            // 2. Taslak Detayları
            var playlistDraft = _chatRepository.GetPlaylistById(draftId);
            if (playlistDraft == null)
            {
                throw new KeyNotFoundException("Taslak çalma listesi bulunamadı.");
            }

            // 3. Spotify Durum Kontrolü
            var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);
            if (!spotifyStatus.IsConnected)
            {
                throw new InvalidOperationException("Spotify hesabınız bağlı değil. Lütfen önce profil ayarlarından Spotify hesabınızı bağlayın.");
            }

            var spotifyService = SpotifyService.Create();
            var accessToken = await spotifyService.GetValidAccessTokenAsync(userId);
            if (string.IsNullOrEmpty(accessToken))
            {
                throw new InvalidOperationException("Spotify erişim anahtarı yenilenemedi. Lütfen Spotify bağlantınızı tazeleyin.");
            }

            // 4. Şarkıları Spotify üzerinde ara ve eşleştir
            List<string> matchedUris = new List<string>();
            foreach (var songName in playlistDraft.Value.Songs)
            {
                var uri = await spotifyService.SearchTrackAsync(accessToken, songName);
                if (!string.IsNullOrEmpty(uri))
                    matchedUris.Add(uri);
            }

            if (matchedUris.Count == 0)
            {
                throw new InvalidOperationException("Spotify üzerinde eşleşen hiçbir şarkı bulunamadı.");
            }

            // 5. Session'ın ana playlist'ine ekle (varsa) veya yeni oluştur
            var saved = await SaveToSessionPlaylistAsync(
                userId,
                playlistDraft.Value.SessionId,
                playlistDraft.Value.ProposedName,
                matchedUris,
                accessToken,
                spotifyService);

            // 6. Durumu, URL ve Spotify playlist id güncelle
            _chatRepository.UpdatePlaylistStatusAndUrl(draftId, "Created", saved.Url, saved.PlaylistId);

            return saved.Url;
        }

        // Wrapper for the regenerate flow's return type — same shape as ProcessStreamingChatAsync
        // Phase 3.A.2 — Regenerate an AI message
        // - Validates ownership (raises UnauthorizedAccessException if not the caller's session)
        // - Verifies the target is an AI message (senderType=2)
        // - Looks up the user message that triggered the AI reply
        // - Deletes the AI message and any draft playlist linked to it
        // - Streams a fresh AI reply with the regenerate hint enabled
        public async Task<(string FinalText, object FinalActionData, Guid SessionId, Guid AiMessageId)> RegenerateAiMessageAsync(
            Guid userId,
            Guid messageId,
            Func<string, Task> onChunkReceived)
        {
            var info = _chatRepository.GetMessageInfo(messageId);
            if (!info.HasValue)
            {
                throw new KeyNotFoundException("Yeniden üretilecek mesaj bulunamadı.");
            }
            if (info.Value.SenderType != 2)
            {
                throw new InvalidOperationException("Yalnızca AI mesajları yeniden üretilebilir.");
            }
            var sessionId = info.Value.SessionId;
            if (!_chatRepository.IsSessionOwnedByUser(sessionId, userId))
            {
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            }

            string lastUserContent = _chatRepository.GetLastUserMessageBefore(sessionId, info.Value.SentAt);
            if (string.IsNullOrWhiteSpace(lastUserContent))
            {
                throw new InvalidOperationException("Yeniden üretmek için bağlam (kullanıcı mesajı) bulunamadı.");
            }

            // Wipe the old AI message + any draft tied to it. DeleteDraftsForMessage runs first
            // in case the schema doesn't cascade trigger_message_id -> playlists.
            _chatRepository.DeleteDraftsForMessage(messageId);
            _chatRepository.DeleteMessage(messageId, sessionId);

            var historyRecords = _chatRepository.GetSessionMessages(sessionId, 10);
            var historyForAi = historyRecords.Select(r => (
                Role: r.Role == 1 ? "user" : (r.Role == 2 ? "assistant" : "system"),
                Content: r.Content
            )).ToList();

            var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);

            using (var aiResponse = await _aiService.GetAiStreamResponseAsync(
                historyForAi,
                spotifyStatus.IsConnected,
                spotifyStatus.Username,
                regenerateHint: true))
            {
                if (!aiResponse.IsSuccessStatusCode)
                {
                    throw new Exception("AI Provider Error: " + aiResponse.StatusCode);
                }

                using (var stream = await aiResponse.Content.ReadAsStreamAsync())
                using (var reader = new StreamReader(stream))
                {
                    var fullResponseBuilder = new StringBuilder();

                    while (!reader.EndOfStream)
                    {
                        var line = await reader.ReadLineAsync();
                        if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data: ")) continue;

                        var dataPart = line.Substring(6);
                        if (dataPart == "[DONE]") break;

                        string content = _aiService.ParseStreamChunk(dataPart);
                        if (!string.IsNullOrEmpty(content))
                        {
                            fullResponseBuilder.Append(content);
                            await onChunkReceived(content);
                        }
                    }

                    string finalFullText = fullResponseBuilder.ToString();
                    var postResult = await HandlePostStreamProcessingAsync(userId, sessionId, finalFullText);
                    return (postResult.FinalText, postResult.ActionData, sessionId, postResult.AiMessageId);
                }
            }
        }

        public bool DeleteChatSession(Guid sessionId, Guid userId)
        {
            // Ownership check is intentionally separate from DELETE so that
            // the controller can distinguish 403 (someone else's session) from
            // 404 (session never existed for this user / already deleted).
            if (!_chatRepository.IsSessionOwnedByUser(sessionId, userId))
            {
                throw new UnauthorizedAccessException("Bu sohbet oturumuna erişim yetkiniz bulunmamaktadır.");
            }

            bool deleted = _chatRepository.DeleteSession(sessionId, userId);
            if (!deleted)
            {
                NLog.LogManager.GetCurrentClassLogger().Warn(
                    $"DeleteChatSession affected 0 rows. userId={userId}, sessionId={sessionId} (race condition or already deleted)");
            }
            return deleted;
        }

        private async Task GenerateAndSetSessionTitleAsync(Guid sessionId, string userContent)
        {
            try
            {
                string aiTitle = await _aiService.GenerateChatTitleAsync(userContent);
                if (!string.IsNullOrEmpty(aiTitle))
                {
                    _chatRepository.UpdateSessionTitle(sessionId, aiTitle);
                }
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Failed to generate or update session title");
            }
        }
    }
}

