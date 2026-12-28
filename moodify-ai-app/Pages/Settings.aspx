<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Settings.aspx.cs" Inherits="moodify_ai_app.Pages.Settings" Async="true" %>
<%@ Register Src="~/Components/Sidebar.ascx" TagPrefix="uc" TagName="Sidebar" %>

<!DOCTYPE html>
<html lang="en"<%= moodify_ai_app.Infrastructure.DemoMode.HtmlAttribute %>>
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>Moodify AI - Ayarlar</title>
    <asp:PlaceHolder runat="server"><%= moodify_ai_app.Infrastructure.DemoMode.HeadHtml %></asp:PlaceHolder>
    <link rel="stylesheet" href="/styles/chat-style.css" />
    <link rel="stylesheet" href="/styles/settings.css" />
    <script src="/Scripts/settings.js" defer></script>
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
                            <img id="spotify-avatar" src="/assets/default-avatar.png" alt="Spotify Profil Resmi" style="width: 50px; height: 50px; border-radius: 50%; border: 2px solid #1DB954; object-fit: cover; display: none;" />
                            <div class="status-info">
                                <p style="margin: 0; font-weight: 600;">Spotify Hesabın</p>
                                <p id="spotify-username" style="margin: 5px 0 0 0; font-size: 0.9rem; color: #aaa;">Yükleniyor...</p>
                            </div>
                        </div>
                        <div id="spotify-badge-container"></div>
                    </div>
                    
                    <div id="spotify-reauth-warning-container"></div>

                    <!-- İzin Seçim Kartları -->
                    <div class="spotify-permissions-container" id="spotify-permissions-sec" style="margin-top: 25px;">
                        <p style="font-size: 0.85rem; color: var(--text-muted); margin-bottom: 12px; font-weight: 500;">Bağlanırken verilecek yetkileri seçin:</p>
                        <div class="scopes-grid">
                            <div class="scope-card disabled">
                                <div class="scope-card-header">
                                    <input type="checkbox" id="chk-scope-profile" checked disabled />
                                    <label for="chk-scope-profile">Temel Profil Erişimi (Zorunlu)</label>
                                </div>
                                <span class="scope-desc">Profil adınız ve profil resminizin gösterilmesi için gereklidir.</span>
                            </div>
                            <div class="scope-card">
                                <div class="scope-card-header">
                                    <input type="checkbox" id="chk-scope-playlists" data-feature="playlists" checked />
                                    <label for="chk-scope-playlists">Playlist Yönetimi</label>
                                </div>
                                <span class="scope-desc">AI şarkı önerilerini Spotify hesabınıza kaydetmek için gereklidir.</span>
                            </div>
                            <div class="scope-card">
                                <div class="scope-card-header">
                                    <input type="checkbox" id="chk-scope-player" data-feature="player" checked />
                                    <label for="chk-scope-player">Uygulama İçi Oynatıcı Kontrolü (Premium)</label>
                                </div>
                                <span class="scope-desc">Şarkıları doğrudan arayüz üzerinden dinlemeniz ve kontrol etmeniz için gereklidir.</span>
                            </div>
                            <div class="scope-card">
                                <div class="scope-card-header">
                                    <input type="checkbox" id="chk-scope-cover" data-feature="cover" checked />
                                    <label for="chk-scope-cover">Özel Playlist Kapakları</label>
                                </div>
                                <span class="scope-desc">AI tarafından hazırlanan mod kapak resimlerinin otomatik yüklenmesini sağlar.</span>
                            </div>
                            <div class="scope-card">
                                <div class="scope-card-header">
                                    <input type="checkbox" id="chk-scope-library" data-feature="library" />
                                    <label for="chk-scope-library">Müzik Kitaplığı Erişimi</label>
                                </div>
                                <span class="scope-desc">Şarkıları beğenilen listenize ekleme ve kitaplığı okuma izni.</span>
                            </div>
                        </div>
                    </div>

                    <div style="margin-top: 25px;">
                        <button type="button" id="btn-connect-spotify" class="spotify-btn" style="border: none; cursor: pointer; display: flex; align-items: center; gap: 8px;">
                            <span class="material-symbols-rounded">link</span>
                            <span id="btn-spotify-text">Spotify ile Bağlan</span>
                        </button>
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
