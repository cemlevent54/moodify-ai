<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="Sidebar.ascx.cs" Inherits="moodify_ai_app.Components.Sidebar" %>

<div class="sidebar">
    <div class="sidebar-header">
        <a href="/chat/new-chat" class="new-chat-btn" id="new-chat-btn">
            <span class="material-symbols-rounded">add</span>
            New Chat
        </a>
    </div>
    <div class="sidebar-history">
        <p class="history-title">Recent</p>
        <ul class="chat-list" id="sidebar-chat-list">
            <!-- Mocked history items -->
            <li><a href="/chat/12345" class="history-link" data-id="12345"><span class="material-symbols-rounded">chat_bubble</span> Test Chat 1</a></li>
            <li><a href="/chat/67890" class="history-link" data-id="67890"><span class="material-symbols-rounded">chat_bubble</span> Test Chat 2</a></li>
        </ul>
    </div>
</div>
