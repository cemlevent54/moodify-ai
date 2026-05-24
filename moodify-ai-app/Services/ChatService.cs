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

        public async Task<(string FinalText, object ActionData)> HandlePostStreamProcessingAsync(Guid userId, Guid sessionId, string finalFullText)
        {
            var parsed = _aiService.ParseAiResponse(finalFullText);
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

                        // 1. Save message and draft
                        Guid aiMessageId = _chatRepository.SaveMessage(sessionId, 2, aiTextContent, isActionable, (object)parsed.ActionData);
                        Guid draftId = _chatRepository.CreatePendingPlaylist(sessionId, playlistName, songs, aiMessageId);

                        string spotifyUrl = null;

                        // 2. Perform Backend Auto-Save if needed
                        var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);
                        if (autoSave && spotifyStatus.IsConnected)
                        {
                            spotifyUrl = await TryPerformAutoSaveAsync(userId, playlistName, songs);
                        }

                        finalActionData = new
                        {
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
                _chatRepository.SaveMessage(sessionId, 2, aiTextContent);
            }

            return (aiTextContent, finalActionData);
        }

        public async Task<(string FinalText, object FinalActionData)> ProcessStreamingChatAsync(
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

                    return postResult;
                }
            }
        }

        private async Task<string> TryPerformAutoSaveAsync(Guid userId, string playlistName, List<string> songs)
        {
            try
            {
                var spotifyService = new SpotifyService();
                var accessToken = await spotifyService.GetValidAccessTokenAsync(userId);
                if (string.IsNullOrEmpty(accessToken)) return null;

                List<string> matchedUris = new List<string>();
                foreach (var s in songs)
                {
                    var uri = await spotifyService.SearchTrackAsync(accessToken, s);
                    if (!string.IsNullOrEmpty(uri)) matchedUris.Add(uri);
                }

                if (matchedUris.Count > 0)
                {
                    var playlistId = await spotifyService.CreateFullPlaylistAsync(accessToken, playlistName, matchedUris);
                    return $"https://open.spotify.com/playlist/{playlistId}";
                }
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Service-level auto-save failed");
            }
            return null;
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
            return messages.Select(m => new {
                role = (int)m.Role == 1 ? "user" : "assistant",
                text = (string)m.Content,
                isActionable = (bool)m.IsActionable,
                hasAction = (Guid?)m.DraftId != null,
                actionData = (Guid?)m.DraftId != null ? new { 
                    draftId = m.DraftId, 
                    playlistName = m.PlaylistName,
                    songs = m.Songs 
                } : null
            }).Cast<object>().ToList();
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

            var spotifyService = new SpotifyService();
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
                {
                    matchedUris.Add(uri);
                }
            }

            if (matchedUris.Count == 0)
            {
                throw new InvalidOperationException("Spotify üzerinde eşleşen hiçbir şarkı bulunamadı.");
            }

            // 5. Çalma listesini oluştur ve şarkıları ekle
            string playlistId = await spotifyService.CreatePlaylistForUserAsync(userId, playlistDraft.Value.ProposedName, matchedUris);
            string spotifyUrl = $"https://open.spotify.com/playlist/{playlistId}";

            // 6. Durumu Güncelle
            _chatRepository.UpdatePlaylistStatus(draftId, "Created");

            return spotifyUrl;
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

