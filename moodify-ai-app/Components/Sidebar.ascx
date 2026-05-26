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
            <img id="sidebarUserAvatar" class="user-avatar" alt="" style="display:none;" />
            <span id="sidebarUserAvatarFallback" class="user-avatar-fallback">
                <span class="material-symbols-rounded">account_circle</span>
            </span>
            <span id="sidebarUserName">Kullanıcı</span>
            <%-- legacy ID kept for backwards compatibility --%>
            <span id="sidebar-username" style="display:none;"></span>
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
