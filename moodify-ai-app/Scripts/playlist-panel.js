document.addEventListener('DOMContentLoaded', () => {
    const chatLayout     = document.querySelector('.chat-layout');
    const panel          = document.getElementById('playlist-panel');
    const panelBody      = document.getElementById('playlist-panel-body');
    const panelCloseBtn  = document.getElementById('panel-close-btn');
    const panelToggleBtn = document.getElementById('panel-toggle-btn');

    if (!panel || !chatLayout) return;

    let currentSessionId = null;

    // --- Toggle ---
    function setPanelOpen(open) {
        chatLayout.classList.toggle('panel-open', open);
        if (panelToggleBtn) panelToggleBtn.classList.toggle('active', open);
    }

    if (panelToggleBtn) {
        panelToggleBtn.addEventListener('click', () => {
            const willOpen = !chatLayout.classList.contains('panel-open');
            setPanelOpen(willOpen);
            if (willOpen && currentSessionId) loadSessionPlaylist(currentSessionId);
        });
    }

    if (panelCloseBtn) {
        panelCloseBtn.addEventListener('click', () => setPanelOpen(false));
    }

    // --- Session events from chat.js ---
    document.addEventListener('sessionChanged', (e) => {
        const sessionId = e.detail?.sessionId || null;
        currentSessionId = sessionId;

        if (!chatLayout.classList.contains('panel-open')) return;

        if (sessionId) {
            loadSessionPlaylist(sessionId);
        } else {
            renderState('empty-session');
        }
    });

    // Refresh panel after a new playlist save — auto-open if closed
    document.addEventListener('playlistCreated', () => {
        if (!currentSessionId) return;
        setPanelOpen(true);
        loadSessionPlaylist(currentSessionId);
    });

    // --- Data ---
    async function loadSessionPlaylist(sessionId) {
        renderState('loading');
        try {
            const authData = JSON.parse(localStorage.getItem('moodify_auth') || 'null');
            const res = await fetch(`/api/chat/session-playlist?sessionId=${sessionId}`, {
                headers: { 'Authorization': `Bearer ${authData?.accessToken}` }
            });
            const result = await res.json();

            const success = result.success !== undefined ? result.success : result.Success;
            const data    = result.data    !== undefined ? result.data    : result.Data;

            if (!success) { renderState('error'); return; }

            if (!data || !data.spotifyPlaylistId) {
                renderState('empty-playlist');
            } else {
                renderMainPlaylist(data);
            }
        } catch {
            renderState('error');
        }
    }

    // --- Render ---
    function renderMainPlaylist(pl) {
        const name = pl.playlistName || pl.PlaylistName || 'Chat Playlist\'i';
        const url  = pl.spotifyPlaylistUrl || pl.SpotifyPlaylistUrl || '';
        const id   = pl.spotifyPlaylistId  || pl.SpotifyPlaylistId  || '';

        panelBody.innerHTML = '';

        // Main playlist card
        const card = document.createElement('div');
        card.className = 'panel-main-playlist-card';
        card.innerHTML = `
            <div class="panel-main-header">
                <span class="material-symbols-rounded panel-main-icon">playlist_play</span>
                <div class="panel-main-meta">
                    <span class="panel-main-label">Chat'in Ana Playlist'i</span>
                    <span class="panel-main-name" title="${escHtml(name)}">${escHtml(name)}</span>
                </div>
            </div>
            <p class="panel-main-hint">Bu sohbetteki tüm şarkı kayıtları bu playlist'e eklenir.</p>
            ${url ? `
                <a href="${url}" target="_blank" rel="noopener noreferrer" class="panel-spotify-link">
                    <span class="material-symbols-rounded">open_in_new</span>
                    Spotify'da Aç
                </a>
                <div class="panel-embed-wrapper">
                    <iframe style="border-radius:10px"
                        src="https://open.spotify.com/embed/playlist/${escHtml(id)}?utm_source=generator&theme=0"
                        width="100%" height="152" frameBorder="0" allowfullscreen=""
                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture"
                        loading="lazy">
                    </iframe>
                </div>` : ''}
        `;
        panelBody.appendChild(card);
    }

    function renderState(type) {
        const states = {
            loading: `
                <div class="panel-loading">
                    <span class="panel-loading-spinner"></span>
                    Yükleniyor...
                </div>`,
            'empty-playlist': `
                <div class="panel-empty-state">
                    <span class="material-symbols-rounded">queue_music</span>
                    <p>Bu sohbette henüz Spotify'a kaydedilmiş bir playlist yok.</p>
                    <span class="panel-empty-hint">Şarkı önerisi al ve "Spotify'a Kaydet"e tıkla — tüm kayıtlar tek bir playlist'te birikir.</span>
                </div>`,
            'empty-session': `
                <div class="panel-empty-state">
                    <span class="material-symbols-rounded">library_music</span>
                    <p>Bir sohbet seç, playlist burada görünecek.</p>
                </div>`,
            error: `
                <div class="panel-empty-state">
                    <span class="material-symbols-rounded">error</span>
                    <p>Yüklenemedi. Lütfen tekrar deneyin.</p>
                </div>`
        };
        panelBody.innerHTML = states[type] || states.error;
    }

    function escHtml(str) {
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }
});
