<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="Sidebar.ascx.cs" Inherits="moodify_ai_app.Components.Sidebar" %>

<nav class="sidebar" aria-label="Sohbet geçmişi ve kullanıcı menüsü">
    <div class="sidebar-header">
        <a href="/chat/new-chat" class="new-chat-btn" id="new-chat-btn" aria-label="Yeni sohbet başlat">
            <span class="material-symbols-rounded" aria-hidden="true">add</span>
            Yeni Sohbet
        </a>
    </div>
    <div class="sidebar-history">
        <p class="history-title" id="sidebar-history-title">Geçmiş</p>
        <ul class="chat-list" id="sidebar-chat-list" aria-labelledby="sidebar-history-title">
            <!-- Sessions will be loaded dynamically via JS -->
        </ul>
    </div>
    <div class="sidebar-footer">
        <div class="user-info" aria-label="Kullanıcı bilgisi">
            <img id="sidebarUserAvatar" class="user-avatar" alt="" style="display:none;" />
            <span id="sidebarUserAvatarFallback" class="user-avatar-fallback" aria-hidden="true">
                <span class="material-symbols-rounded">account_circle</span>
            </span>
            <span id="sidebarUserName">Kullanıcı</span>
            <%-- legacy ID kept for backwards compatibility --%>
            <span id="sidebar-username" style="display:none;"></span>
        </div>
        <a href="/settings" class="settings-link" style="color: var(--icon-color); text-decoration: none; display: flex; align-items: center; gap: 10px; margin-bottom: 10px; padding: 5px;" aria-label="Ayarlar sayfasını aç">
            <span class="material-symbols-rounded" aria-hidden="true">settings</span>
            Ayarlar
        </a>
        <button type="button" id="logout-btn" class="logout-btn" aria-label="Hesaptan çıkış yap">
            <span class="material-symbols-rounded" aria-hidden="true">logout</span>
            <span>Çıkış Yap</span>
        </button>
    </div>
</nav>

<script>
    document.addEventListener("DOMContentLoaded", () => {
        const sidebarLogoutBtn = document.getElementById("logout-btn");
        if (sidebarLogoutBtn) {
            sidebarLogoutBtn.addEventListener("click", () => {
                const authDataStr = localStorage.getItem("moodify_auth");
                const authData = authDataStr ? JSON.parse(authDataStr) : null;
                const userId = authData ? (authData.userId || authData.UserId) : null;
                
                fetch('/api/auth/logout', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({ userId: userId })
                }).finally(() => {
                    localStorage.removeItem("moodify_auth");
                    window.location.href = "/login";
                });
            });
        }
    });
</script>
