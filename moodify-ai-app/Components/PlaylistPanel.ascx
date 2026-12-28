<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="PlaylistPanel.ascx.cs" Inherits="moodify_ai_app.Components.PlaylistPanel" %>

<aside class="playlist-panel" id="playlist-panel" aria-label="Playlist paneli">
    <div class="playlist-panel-header">
        <div class="playlist-panel-title">
            <img class="spotify-icon" src="/Content/images/spotify-icon-green.png" alt="Spotify" />
            <span>Playlistler</span>
        </div>
        <button type="button" class="panel-close-btn" id="panel-close-btn" title="Paneli Kapat" aria-label="Playlist panelini kapat">
            <span class="material-symbols-rounded" aria-hidden="true">close</span>
        </button>
    </div>
    <div class="playlist-panel-body" id="playlist-panel-body">
        <div class="panel-empty-state">
            <span class="material-symbols-rounded" aria-hidden="true">library_music</span>
            <p>Bir sohbet seçin veya playlist oluşturun.</p>
        </div>
    </div>
</aside>
