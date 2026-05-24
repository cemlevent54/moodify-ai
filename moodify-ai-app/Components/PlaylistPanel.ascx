<%@ Control Language="C#" AutoEventWireup="true" CodeBehind="PlaylistPanel.ascx.cs" Inherits="moodify_ai_app.Components.PlaylistPanel" %>

<div class="playlist-panel" id="playlist-panel">
    <div class="playlist-panel-header">
        <div class="playlist-panel-title">
            <span class="material-symbols-rounded">queue_music</span>
            <span>Playlistler</span>
        </div>
        <button type="button" class="panel-close-btn" id="panel-close-btn" title="Paneli Kapat">
            <span class="material-symbols-rounded">close</span>
        </button>
    </div>
    <div class="playlist-panel-body" id="playlist-panel-body">
        <div class="panel-empty-state">
            <span class="material-symbols-rounded">library_music</span>
            <p>Bir sohbet seçin veya playlist oluşturun.</p>
        </div>
    </div>
</div>
