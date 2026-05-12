<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="ChatArea.ascx.cs" Inherits="moodify_ai_app.Components.ChatArea" %>

<div class="chat-area">
    <!-- Chats container -->
    <div class="chat-container">
        <div class="default-text">
            <h1>Moodify AI</h1>
            <p>Start a conversation and explore the power of AI.<br> Your chat history will be displayed here.</p>
        </div>
    </div>
    
    <!-- Typing container -->
    <div class="typing-container">
      <div class="typing-content">
        <div class="typing-textarea">
          <textarea id="chat-input" spellcheck="false" placeholder="Enter a prompt here" required></textarea>
          <span id="send-btn" class="material-symbols-rounded">send</span>
        </div>

      </div>
    </div>
</div>
