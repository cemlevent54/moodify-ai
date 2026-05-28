<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="ChatArea.ascx.cs" Inherits="moodify_ai_app.Components.ChatArea" %>

<main class="chat-area" aria-label="Sohbet alanı">
    <!-- Topbar: session title + panel toggle -->
    <div class="chat-topbar">
        <div class="chat-title-bar" id="chat-title-bar" style="display:none;">
            <span class="material-symbols-rounded" aria-hidden="true">chat_bubble</span>
            <span id="chat-title-text"></span>
        </div>
        <button type="button" class="panel-toggle-btn" id="panel-toggle-btn" title="Playlistleri Görüntüle" aria-label="Playlist panelini aç">
            <span class="material-symbols-rounded" aria-hidden="true">queue_music</span>
            <span>Playlistler</span>
        </button>
    </div>

    <!-- Chats container -->
    <div class="chat-container" role="log" aria-live="polite" aria-relevant="additions">
        <div class="default-text">
            <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 64px;" aria-hidden="true">graphic_eq</span>
            <h1>Moodify AI</h1>
            <p>Müzik modunu anlat, senin için en iyisini bulayım.<br> Ne dinlemek istersin?</p>
            <div id="moodBadgesContainer" class="mood-badges-container" role="group" aria-label="Hızlı mod önerileri"></div>
        </div>
    </div>

    <!-- Typing container -->
    <div class="typing-container">
      <div class="typing-content">
        <div class="typing-textarea">
          <textarea id="chat-input" spellcheck="false" placeholder="Mesajınızı yazın..." aria-label="Mesajınızı yazın" required></textarea>
          <span id="send-btn" class="material-symbols-rounded" role="button" tabindex="0" aria-label="Gönder">send</span>
        </div>
      </div>
    </div>
</main>
