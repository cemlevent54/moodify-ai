using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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

        public async Task<ChatResponseDto> ProcessUserMessageAsync(Guid userId, Guid sessionId, string userContent)
        {
            // 1. Eğer sessionId boşsa (new chat), yeni bir session oluştur
            if (sessionId == Guid.Empty)
            {
                string title = userContent.Length > 30 ? userContent.Substring(0, 30) + "..." : userContent;
                sessionId = _chatRepository.CreateSession(userId, title);
            }

            // 2. Kullanıcı mesajını kaydet
            _chatRepository.SaveMessage(sessionId, 1, userContent);

            // 2. Geçmişi çek (Context Assembly)
            var historyRecords = _chatRepository.GetSessionMessages(sessionId, 10);
            var historyForAi = historyRecords.Select(r => (
                Role: r.Role == 1 ? "user" : (r.Role == 2 ? "assistant" : "system"),
                Content: r.Content
            )).ToList();

            // 3. Spotify durumunu kontrol et
            var spotifyStatus = new UserRepository().GetSpotifyStatus(userId);
            
            // 4. AI'dan cevap al
            string rawAiResponse = await _aiService.GetAiResponseAsync(historyForAi, spotifyStatus.IsConnected, spotifyStatus.SpotifyUsername);

            // 4. Cevabı ayrıştır (Text vs JSON Action)
            var parsed = _aiService.ParseAiResponse(rawAiResponse);
            
            bool isActionable = parsed.ActionData != null;
            
            // 5. AI mesajını kaydet
            Guid aiMessageId = _chatRepository.SaveMessage(sessionId, 2, parsed.Text, isActionable, (object)parsed.ActionData);

            // 6. Eğer playlist önerisi varsa taslak olarak kaydet
            object finalActionData = null;
            if (isActionable && parsed.ActionData.intent == "create_playlist")
            {
                var songs = parsed.ActionData.songs.ToObject<List<string>>();
                string playlistName = parsed.ActionData.playlist_name;

                Guid draftId = _chatRepository.CreatePendingPlaylist(sessionId, playlistName, songs, aiMessageId);
                
                finalActionData = new
                {
                    draftId = draftId,
                    playlistName = playlistName
                };
            }

            return new ChatResponseDto
            {
                SessionId = sessionId,
                Text = parsed.Text,
                HasAction = isActionable,
                ActionData = finalActionData,
                MessageId = aiMessageId
            };
        }
    }
}
