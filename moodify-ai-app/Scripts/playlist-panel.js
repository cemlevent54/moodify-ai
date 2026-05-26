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
                <div class="panel-player-host" data-playlist-id="${escHtml(id)}" data-playlist-uri="spotify:playlist:${escHtml(id)}">
                    <div class="panel-player-status">Premium oynatıcı hazırlanıyor...</div>
                </div>` : ''}
        `;
        panelBody.appendChild(card);

        // Phase 3.B.1 — Lazy-init the Web Playback SDK when a real playlist exists
        if (id) {
            mountWebPlayer(card.querySelector('.panel-player-host'), id);
        }
    }

    // ============================================================
    // Phase 3.B.1–3 — Spotify Web Playback SDK (Premium-only)
    // - Lazy-loads the SDK script on first need
    // - Boots the Player with a token from /api/spotify/token
    // - Renders custom controls (play/pause/next/prev/progress/volume)
    // - On Premium / SDK error → falls back to the existing iframe embed
    // ============================================================
    let sdkLoadPromise = null;
    let webPlayer = null;          // Spotify.Player instance (singleton across sessions)
    let webDeviceId = null;        // Latest device_id from the 'ready' event
    let activePlayerHost = null;   // Current DOM host displaying controls
    let progressTimer = null;

    function loadSpotifySdk() {
        if (window.Spotify && window.Spotify.Player) return Promise.resolve();
        if (sdkLoadPromise) return sdkLoadPromise;
        sdkLoadPromise = new Promise((resolve, reject) => {
            const existing = document.querySelector('script[src="https://sdk.scdn.co/spotify-player.js"]');
            const onReady = () => resolve();
            window.onSpotifyWebPlaybackSDKReady = onReady;
            if (existing) {
                if (window.Spotify && window.Spotify.Player) resolve();
                return;
            }
            const s = document.createElement('script');
            s.src = 'https://sdk.scdn.co/spotify-player.js';
            s.async = true;
            s.onerror = () => { sdkLoadPromise = null; reject(new Error('SDK script load failed')); };
            document.head.appendChild(s);
        });
        return sdkLoadPromise;
    }

    async function fetchSpotifyToken() {
        const authData = JSON.parse(localStorage.getItem('moodify_auth') || 'null');
        if (!authData?.accessToken) throw new Error('Not logged in');
        const res = await fetch('/api/spotify/token', {
            headers: { 'Authorization': `Bearer ${authData.accessToken}` }
        });
        if (res.status === 403) throw new Error('SPOTIFY_NOT_CONNECTED');
        if (res.status === 429) throw new Error('RATE_LIMITED');
        if (!res.ok) throw new Error(`Token fetch failed: ${res.status}`);
        const json = await res.json();
        const data = json.data ?? json.Data ?? {};
        const token = data.accessToken || data.AccessToken;
        if (!token) throw new Error('Empty token');
        return token;
    }

    function renderFallbackIframe(host, playlistId, reason) {
        if (!host) return;
        host.innerHTML = `
            <div class="panel-player-fallback-note">${escHtml(reason || 'Spotify Premium ile uygulama içinde tam kontrol elde edersiniz.')}</div>
            <div class="panel-embed-wrapper">
                <iframe style="border-radius:10px"
                    src="https://open.spotify.com/embed/playlist/${escHtml(playlistId)}?utm_source=generator&theme=0"
                    width="100%" height="152" frameBorder="0" allowfullscreen=""
                    allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture"
                    loading="lazy">
                </iframe>
            </div>
        `;
    }

    async function mountWebPlayer(host, playlistId) {
        if (!host) return;
        activePlayerHost = host;
        try {
            await loadSpotifySdk();
        } catch (e) {
            renderFallbackIframe(host, playlistId, 'Tam oynatıcı yüklenemedi — Spotify embed kullanılıyor.');
            return;
        }

        let token;
        try {
            token = await fetchSpotifyToken();
        } catch (err) {
            if (err.message === 'SPOTIFY_NOT_CONNECTED') {
                renderFallbackIframe(host, playlistId, 'Tam oynatıcı için Spotify hesabını bağla.');
            } else if (err.message === 'RATE_LIMITED') {
                renderFallbackIframe(host, playlistId, 'Çok hızlı bağlanma denemesi — bir dakika sonra tekrar dene.');
            } else {
                renderFallbackIframe(host, playlistId, 'Spotify token alınamadı — embed kullanılıyor.');
            }
            return;
        }

        try {
            if (!webPlayer) {
                webPlayer = new window.Spotify.Player({
                    name: 'Moodify AI Web Player',
                    getOAuthToken: cb => {
                        // Re-fetch fresh token each time the SDK asks (handles expiry)
                        fetchSpotifyToken().then(cb).catch(() => cb(token));
                    },
                    volume: 0.7
                });

                webPlayer.addListener('ready', ({ device_id }) => {
                    webDeviceId = device_id;
                    if (activePlayerHost) renderPlayerUI(activePlayerHost, playlistId, 'ready');
                });
                webPlayer.addListener('not_ready', () => {
                    webDeviceId = null;
                });
                webPlayer.addListener('player_state_changed', (state) => {
                    if (!state || !activePlayerHost) return;
                    syncStateToUI(activePlayerHost, state);
                });
                webPlayer.addListener('initialization_error', ({ message }) => {
                    renderFallbackIframe(host, playlistId, 'Oynatıcı başlatılamadı (' + (message || 'init') + ').');
                });
                webPlayer.addListener('authentication_error', () => {
                    renderFallbackIframe(host, playlistId, 'Spotify oturumu doğrulanamadı — embed kullanılıyor.');
                });
                webPlayer.addListener('account_error', () => {
                    renderFallbackIframe(host, playlistId, 'Tam oynatıcı sadece Spotify Premium hesaplarda çalışır.');
                });

                const connected = await webPlayer.connect();
                if (!connected) {
                    renderFallbackIframe(host, playlistId, 'Oynatıcı bağlanamadı — embed kullanılıyor.');
                    return;
                }
            } else {
                renderPlayerUI(host, playlistId, webDeviceId ? 'ready' : 'connecting');
            }
        } catch (err) {
            console.error('Spotify SDK boot failed', err);
            renderFallbackIframe(host, playlistId, 'Beklenmeyen oynatıcı hatası — embed kullanılıyor.');
        }
    }

    function renderPlayerUI(host, playlistId, status) {
        if (!host) return;
        host.innerHTML = `
            <div class="web-player">
                <div class="web-player-track">
                    <span class="web-player-track-name" data-track-name>${status === 'ready' ? 'Bir şarkı seçin' : 'Hazırlanıyor...'}</span>
                    <span class="web-player-track-artist" data-track-artist></span>
                </div>
                <div class="web-player-progress" data-progress-bar>
                    <div class="web-player-progress-fill" data-progress-fill style="width:0%"></div>
                </div>
                <div class="web-player-controls">
                    <button type="button" class="web-player-btn" data-action="prev" aria-label="Önceki">
                        <span class="material-symbols-rounded">skip_previous</span>
                    </button>
                    <button type="button" class="web-player-btn web-player-play" data-action="play" aria-label="Oynat / Duraklat">
                        <span class="material-symbols-rounded" data-play-icon>play_arrow</span>
                    </button>
                    <button type="button" class="web-player-btn" data-action="next" aria-label="Sonraki">
                        <span class="material-symbols-rounded">skip_next</span>
                    </button>
                    <div class="web-player-vol">
                        <span class="material-symbols-rounded">volume_up</span>
                        <input type="range" min="0" max="100" value="70" class="vol" aria-label="Ses" />
                    </div>
                </div>
            </div>
        `;
        wirePlayerControls(host, playlistId);
    }

    function wirePlayerControls(host, playlistId) {
        if (!webPlayer) return;
        const playBtn = host.querySelector('[data-action="play"]');
        const prevBtn = host.querySelector('[data-action="prev"]');
        const nextBtn = host.querySelector('[data-action="next"]');
        const progressBar = host.querySelector('[data-progress-bar]');
        const volSlider = host.querySelector('.vol');

        let lastTransferAttempt = 0;

        async function ensurePlaybackOnDevice() {
            if (!webDeviceId) return false;
            // Throttle transfer-play calls (Spotify gets cranky on rapid PUTs)
            const now = Date.now();
            if (now - lastTransferAttempt < 800) return true;
            lastTransferAttempt = now;
            try {
                const token = await fetchSpotifyToken();
                await fetch(`https://api.spotify.com/v1/me/player/play?device_id=${encodeURIComponent(webDeviceId)}`, {
                    method: 'PUT',
                    headers: {
                        'Authorization': `Bearer ${token}`,
                        'Content-Type': 'application/json'
                    },
                    body: JSON.stringify({ context_uri: `spotify:playlist:${playlistId}` })
                });
                return true;
            } catch (e) {
                console.warn('Spotify play transfer failed', e);
                return false;
            }
        }

        playBtn?.addEventListener('click', async () => {
            const state = await webPlayer.getCurrentState();
            if (!state) {
                // No active context yet → start the playlist on our device
                await ensurePlaybackOnDevice();
                return;
            }
            if (state.paused) await webPlayer.resume();
            else await webPlayer.pause();
        });
        prevBtn?.addEventListener('click', () => webPlayer.previousTrack().catch(() => {}));
        nextBtn?.addEventListener('click', () => webPlayer.nextTrack().catch(() => {}));

        progressBar?.addEventListener('click', async (e) => {
            const rect = progressBar.getBoundingClientRect();
            const ratio = Math.max(0, Math.min(1, (e.clientX - rect.left) / rect.width));
            const state = await webPlayer.getCurrentState();
            if (!state || !state.duration) return;
            await webPlayer.seek(Math.round(state.duration * ratio));
        });

        volSlider?.addEventListener('input', () => {
            const v = Math.max(0, Math.min(100, Number(volSlider.value))) / 100;
            webPlayer.setVolume(v).catch(() => {});
        });

        if (progressTimer) clearInterval(progressTimer);
        progressTimer = setInterval(async () => {
            try {
                const state = await webPlayer.getCurrentState();
                if (state) syncStateToUI(host, state);
            } catch {}
        }, 1000);
    }

    function syncStateToUI(host, state) {
        if (!host) return;
        const trackEl = host.querySelector('[data-track-name]');
        const artistEl = host.querySelector('[data-track-artist]');
        const iconEl = host.querySelector('[data-play-icon]');
        const fillEl = host.querySelector('[data-progress-fill]');

        const track = state.track_window?.current_track;
        if (trackEl) trackEl.textContent = track?.name || 'Bir şarkı seçin';
        if (artistEl) artistEl.textContent = (track?.artists || []).map(a => a.name).join(', ');
        if (iconEl) iconEl.textContent = state.paused ? 'play_arrow' : 'pause';
        if (fillEl && state.duration) {
            const ratio = Math.max(0, Math.min(1, state.position / state.duration));
            fillEl.style.width = `${(ratio * 100).toFixed(1)}%`;
        }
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
