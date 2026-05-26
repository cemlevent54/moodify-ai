<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="ChatArea.ascx.cs" Inherits="moodify_ai_app.Components.ChatArea" %>

<div class="chat-area">
    <!-- Topbar: session title + panel toggle -->
    <div class="chat-topbar">
        <div class="chat-title-bar" id="chat-title-bar" style="display:none;">
            <span class="material-symbols-rounded">chat_bubble</span>
            <span id="chat-title-text"></span>
        </div>
        <button type="button" class="panel-toggle-btn" id="panel-toggle-btn" title="Playlistleri Görüntüle">
            <span class="material-symbols-rounded">queue_music</span>
            <span>Playlistler</span>
        </button>
    </div>

    <!-- Chats container -->
    <div class="chat-container">
        <div class="default-text">
            <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 64px;">graphic_eq</span>
            <h1>Moodify AI</h1>
            <p>Müzik modunu anlat, senin için en iyisini bulayım.<br> Ne dinlemek istersin?</p>
            <div id="moodBadgesContainer" class="mood-badges-container"></div>
        </div>
    </div>

    <!-- Typing container -->
    <div class="typing-container">
      <div class="typing-content">
        <div class="typing-textarea">
          <textarea id="chat-input" spellcheck="false" placeholder="Mesajınızı yazın..." required></textarea>
          <span id="send-btn" class="material-symbols-rounded">send</span>
        </div>
      </div>
    </div>
</div>
