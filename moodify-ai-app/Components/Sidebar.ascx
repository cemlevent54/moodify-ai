<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="Sidebar.ascx.cs" Inherits="moodify_ai_app.Components.Sidebar" %>

<div class="sidebar">
    <div class="sidebar-header">
        <a href="/chat/new-chat" class="new-chat-btn" id="new-chat-btn">
            <span class="material-symbols-rounded">add</span>
            Yeni Sohbet
        </a>
    </div>
    <div class="sidebar-history">
        <p class="history-title">Geçmiş</p>
        <ul class="chat-list" id="sidebar-chat-list">
            <!-- Sessions will be loaded dynamically via JS -->
        </ul>
    </div>
    <div class="sidebar-footer">
        <div class="user-info">
            <span class="material-symbols-rounded">account_circle</span>
            <span id="sidebar-username">Kullanıcı</span>
        </div>
        <a href="/settings" class="settings-link" style="color: var(--icon-color); text-decoration: none; display: flex; align-items: center; gap: 10px; margin-bottom: 10px; padding: 5px;">
            <span class="material-symbols-rounded">settings</span>
            Ayarlar
        </a>
        <button type="button" id="logout-btn" class="logout-btn">
            <span class="material-symbols-rounded">logout</span>
            Çıkış Yap
        </button>
    </div>
</div>
