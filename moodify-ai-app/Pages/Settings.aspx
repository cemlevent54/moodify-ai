<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Settings.aspx.cs" Inherits="moodify_ai_app.Pages.Settings" Async="true" %>
<%@ Register Src="~/Components/Sidebar.ascx" TagPrefix="uc" TagName="Sidebar" %>

<!DOCTYPE html>
<html lang="en">
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>Moodify AI - Ayarlar</title>
    <link rel="stylesheet" href="/styles/chat-style.css" />
    <link rel="stylesheet" href="/styles/settings.css" />
</head>
<body>
    <form id="form1" runat="server">
        <div class="chat-layout">
            <uc:Sidebar runat="server" id="SidebarControl" />
            <div class="settings-content">
                <div class="settings-header">
                    <h1>Ayarlar</h1>
                    <p class="text-gray-400">Profilini ve uygulama entegrasyonlarını yönet.</p>
                </div>

                <div class="settings-section">
                    <div class="section-title">
                        <span class="material-symbols-rounded" style="color: #1DB954;">music_note</span>
                        Spotify Entegrasyonu
                    </div>
                    <div class="spotify-status">
                        <div style="display: flex; align-items: center; gap: 15px;">
                            <img id="imgSpotifyAvatar" runat="server" src="/assets/default-avatar.png" alt="Spotify Profil Resmi" style="width: 50px; height: 50px; border-radius: 50%; border: 2px solid #1DB954; object-fit: cover; display: none;" />
                            <div class="status-info">
                                <p style="margin: 0; font-weight: 600;">Spotify Hesabın</p>
                                <p id="lblSpotifyUsername" runat="server" style="margin: 5px 0 0 0; font-size: 0.9rem; color: #aaa;">Henüz bağlanmadı.</p>
                            </div>
                        </div>
                        <asp:Literal ID="litSpotifyBadge" runat="server"></asp:Literal>
                    </div>
                    <div style="margin-top: 20px;">
                        <a href="/api/spotify/authorize?redirect=true" class="spotify-btn">
                            <span class="material-symbols-rounded">link</span>
                            <asp:Literal ID="litBtnText" runat="server">Spotify ile Bağlan</asp:Literal>
                        </a>
                    </div>
                </div>

                <div class="settings-section">
                    <div class="section-title">
                        <span class="material-symbols-rounded">person</span>
                        Profil Bilgileri
                    </div>
                    <p><strong>Kullanıcı Adı:</strong> <span id="lblUsername" runat="server">...</span></p>
                    <p><strong>E-posta:</strong> <span id="lblEmail" runat="server">...</span></p>
                </div>
            </div>
        </div>
    </form>
</body>
</html>
