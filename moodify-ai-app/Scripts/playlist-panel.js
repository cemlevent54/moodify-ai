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
        onSessionChanged(sessionId);
    });

    // Refresh panel after a new playlist save — auto-open if closed
    document.addEventListener('playlistCreated', () => {
        if (!currentSessionId) return;
        setPanelOpen(true);
        resetPanelState();
        loadSessionPlaylist(currentSessionId);
    });

    let panelLoadGeneration = 0;
    /** Sohbet değişince SDK'daki eski parçayı UI'a yansıtma; kullanıcı play'e basana kadar. */
    let suppressForeignSdkSync = false;

    function resetPlayerUiIdle(host) {
        if (!host) return;
        const trackEl = host.querySelector('[data-track-name]');
        const artistEl = host.querySelector('[data-track-artist]');
        const iconEl = host.querySelector('[data-play-icon]');
        const fillEl = host.querySelector('[data-progress-fill]');
        const artImg = host.querySelector('[data-track-art]');
        const artFallback = host.querySelector('[data-track-art-fallback]');
        if (trackEl) trackEl.textContent = 'Play\'e basın veya listeden bir şarkı seçin';
        if (artistEl) artistEl.textContent = '';
        if (iconEl) iconEl.textContent = 'play_arrow';
        if (fillEl) fillEl.style.width = '0%';
        updateTrackArt(artImg, artFallback, '');
        highlightActiveTrack(host, null);
        currentTrackIndex = -1;
        panelUriQueueActive = false;
    }

    async function pausePanelPlayback() {
        if (webPlayer) {
            try { await webPlayer.pause(); } catch { /* ignore */ }
        }
    }

    function resetPanelState() {
        panelLoadGeneration++;
        suppressForeignSdkSync = true;
        cachedPlaylistTracks = [];
        currentTrackIndex = -1;
        panelUriQueueActive = false;
        playRequestSeq = 0;
        activePlaylistId = null;

        if (progressTimer) {
            clearInterval(progressTimer);
            progressTimer = null;
        }

        pausePanelPlayback();
        activePlayerHost = null;
    }

    /** Sohbet değişince panel içeriğini sıfırla (panel açık/kapalı fark etmez). */
    function onSessionChanged(sessionId) {
        resetPanelState();

        if (!chatLayout.classList.contains('panel-open')) return;

        if (sessionId) {
            loadSessionPlaylist(sessionId);
        } else {
            renderState('empty-session');
        }
    }

    // --- Data ---
    async function loadSessionPlaylist(sessionId) {
        const loadGen = panelLoadGeneration;
        renderState('loading');
        try {
            const authData = JSON.parse(localStorage.getItem('moodify_auth') || 'null');
            const res = await fetch(`/api/chat/session-playlist?sessionId=${sessionId}`, {
                headers: { 'Authorization': `Bearer ${authData?.accessToken}` }
            });
            if (loadGen !== panelLoadGeneration) return;

            const result = await res.json();
            if (loadGen !== panelLoadGeneration) return;

            const success = result.success !== undefined ? result.success : result.Success;
            const data    = result.data    !== undefined ? result.data    : result.Data;

            if (!success) { renderState('error'); return; }

            if (!data || !data.spotifyPlaylistId) {
                renderState('empty-playlist');
            } else {
                renderMainPlaylist(data, loadGen);
            }
        } catch {
            if (loadGen === panelLoadGeneration) renderState('error');
        }
    }

    // --- Render ---
    function normalizePlaylistId(id) {
        if (!id) return '';
        return String(id).trim().split('?')[0];
    }

    function renderMainPlaylist(pl, loadGen) {
        if (loadGen != null && loadGen !== panelLoadGeneration) return;

        cachedPlaylistTracks = [];
        currentTrackIndex = -1;
        playRequestSeq = 0;
        panelUriQueueActive = false;

        const name = pl.playlistName || pl.PlaylistName || 'Chat Playlist\'i';
        const url  = pl.spotifyPlaylistUrl || pl.SpotifyPlaylistUrl || '';
        const id   = normalizePlaylistId(pl.spotifyPlaylistId || pl.SpotifyPlaylistId || '');

        panelBody.innerHTML = '';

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
                <div class="panel-tracklist-root" data-panel-tracklist>
                    <div class="web-player-tracklist-title">Şarkılar</div>
                    <ul class="web-player-tracklist-items" data-panel-tracklist-items>
                        <li class="web-player-tracklist-loading">Şarkılar yükleniyor...</li>
                    </ul>
                </div>
                <div class="panel-player-host" data-playlist-id="${escHtml(id)}" data-playlist-uri="spotify:playlist:${escHtml(id)}">
                    <div class="panel-player-status">Oynatıcı hazırlanıyor...</div>
                </div>` : ''}
        `;
        panelBody.appendChild(card);

        if (id) {
            const trackListRoot = card.querySelector('[data-panel-tracklist]');
            const gen = loadGen ?? panelLoadGeneration;
            loadPanelTrackList(trackListRoot, id, card.querySelector('.panel-player-host'), gen);
            mountWebPlayer(card.querySelector('.panel-player-host'), id, gen);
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
    let activePlaylistId = null;
    let progressTimer = null;
    let cachedPlaylistTracks = []; // { uri, name, artist, imageUrl }
    let currentTrackIndex = -1;
    let lastPlayRequestMs = 0;
    let playRequestSeq = 0;
    /** Panel listesi sırasıyla URI kuyruğu aktifken next/prev SDK ile akıcı geçer */
    let panelUriQueueActive = false;

    function norm(s) {
        return String(s || '').toLowerCase().trim().replace(/\s+/g, ' ');
    }

    function songLineForMatch(track) {
        if (!track) return '';
        const artist = (track.artist || '').trim();
        const name = (track.name || '').trim();
        return artist ? `${artist} - ${name}` : name;
    }

    /** SDK'daki çalan şarkıyı panel listesindeki index ile eşleştir (uri → isim/sanatçı). */
    function findTrackIndexForSdkTrack(sdkTrack) {
        if (!sdkTrack || !cachedPlaylistTracks.length) return -1;
        if (sdkTrack.uri) {
            const byUri = cachedPlaylistTracks.findIndex((t) => t.uri === sdkTrack.uri);
            if (byUri >= 0) return byUri;
        }
        const sdkName = norm(sdkTrack.name);
        const sdkArtist = norm((sdkTrack.artists || []).map((a) => a.name).join(', '));
        for (let i = 0; i < cachedPlaylistTracks.length; i++) {
            const t = cachedPlaylistTracks[i];
            if (norm(t.name) !== sdkName) continue;
            const ta = norm(t.artist);
            if (!sdkArtist || !ta || ta.includes(sdkArtist) || sdkArtist.includes(ta)) return i;
        }
        return -1;
    }

    async function resolvePanelTrackUris(tracks) {
        const missing = tracks.some((t) => !t.uri);
        if (!missing) return tracks;
        const lines = tracks.map(songLineForMatch);
        try {
            const res = await fetch('/api/spotify/match-songs', {
                method: 'POST',
                headers: {
                    ...moodifyAuthHeaders(),
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({ songs: lines })
            });
            if (!res.ok) return tracks;
            const json = await res.json();
            const data = json.data ?? json.Data ?? {};
            const results = data.results ?? data.Results ?? [];
            return tracks.map((t, i) => {
                const m = results[i];
                if (m && (m.found === true || m.Found === true) && (m.uri || m.Uri)) {
                    return { ...t, uri: m.uri || m.Uri };
                }
                return t;
            });
        } catch (e) {
            console.warn('URI resolve failed', e);
            return tracks;
        }
    }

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

    function getMoodifyAuth() {
        return JSON.parse(localStorage.getItem('moodify_auth') || 'null');
    }

    function moodifyAuthHeaders() {
        const authData = getMoodifyAuth();
        if (!authData?.accessToken) throw new Error('Not logged in');
        return { 'Authorization': `Bearer ${authData.accessToken}` };
    }

    async function fetchSpotifyToken() {
        const res = await fetch('/api/spotify/token', {
            headers: moodifyAuthHeaders()
        });
        if (res.status === 403) {
            const errJson = await res.json().catch(() => ({}));
            const errMsg = errJson?.message ?? errJson?.Message ?? '';
            if (errMsg === 'SPOTIFY_PLAYBACK_SCOPES_MISSING') {
                throw new Error('SPOTIFY_PLAYBACK_SCOPES_MISSING');
            }
            throw new Error('SPOTIFY_NOT_CONNECTED');
        }
        if (res.status === 429) throw new Error('RATE_LIMITED');
        if (!res.ok) throw new Error(`Token fetch failed: ${res.status}`);
        const json = await res.json();
        const data = json.data ?? json.Data ?? {};
        const token = data.accessToken || data.AccessToken;
        if (!token) throw new Error('Empty token');
        return token;
    }

    async function ensureDeviceReady(maxMs = 8000) {
        if (webDeviceId) return true;
        const steps = Math.ceil(maxMs / 200);
        for (let i = 0; i < steps; i++) {
            await new Promise((r) => setTimeout(r, 200));
            if (webDeviceId) return true;
        }
        return false;
    }

    /** Oynatmayı backend üzerinden başlatır (Spotify REST API'ye frontend gitmez). */
    async function startPlaybackViaApi(deviceId, playlistId, options = {}) {
        const body = { deviceId };
        const cleanId = playlistId ? normalizePlaylistId(playlistId) : '';
        const { trackIndex, trackUri, uris } = options;

        if (uris && uris.length) {
            body.uris = uris;
            if (trackIndex != null) body.offsetIndex = trackIndex;
        } else if (trackUri && cleanId) {
            body.contextUri = `spotify:playlist:${cleanId}`;
            body.trackUri = trackUri;
        } else if (trackIndex != null && cleanId) {
            body.contextUri = `spotify:playlist:${cleanId}`;
            body.offsetIndex = trackIndex;
        } else if (cleanId) {
            body.contextUri = `spotify:playlist:${cleanId}`;
        } else {
            throw new Error('No play target');
        }

        const res = await fetch('/api/spotify/player/play', {
            method: 'POST',
            headers: {
                ...moodifyAuthHeaders(),
                'Content-Type': 'application/json'
            },
            body: JSON.stringify(body)
        });
        if (res.status === 403) throw new Error('SPOTIFY_NOT_CONNECTED');
        if (!res.ok) throw new Error(`Play failed: ${res.status}`);
        return true;
    }

    async function syncPlayerStateSoon(host, attempts = 6) {
        if (!webPlayer || !host) return;
        for (let i = 0; i < attempts; i++) {
            await new Promise((r) => setTimeout(r, 280));
            try {
                const state = await webPlayer.getCurrentState();
                if (state?.track_window?.current_track) {
                    syncStateToUI(host, state);
                    return;
                }
            } catch {}
        }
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

    async function fetchPlaylistTracks(playlistId, sessionId) {
        const cleanId = normalizePlaylistId(playlistId);
        let url = `/api/spotify/playlist-tracks?playlistId=${encodeURIComponent(cleanId)}&limit=50`;
        if (sessionId) url += `&sessionId=${encodeURIComponent(sessionId)}`;
        const res = await fetch(url, { headers: moodifyAuthHeaders() });
        const json = await res.json().catch(() => ({}));
        if (res.status === 403) {
            const msg = json.message || json.Message || 'Spotify playlist okuma izni yok — hesabı yeniden bağlayın.';
            throw new Error(msg);
        }
        if (!res.ok) throw new Error(`Playlist tracks failed: ${res.status}`);
        const data = json.data ?? json.Data ?? {};
        const tracks = data.tracks ?? data.Tracks ?? [];
        return {
            tracks: tracks.map((t) => ({
                uri: t.uri || t.Uri || null,
                name: t.name || t.Name || 'Bilinmeyen şarkı',
                artist: t.artist || t.Artist || 'Bilinmeyen sanatçı',
                imageUrl: t.albumImageUrl || t.AlbumImageUrl || ''
            })).filter((t) => t.name),
            source: data.source || data.Source || 'spotify',
            reconnectRecommended: !!(data.spotifyReconnectRecommended ?? data.SpotifyReconnectRecommended)
        };
    }

    function renderTrackListItems(listEl, tracks, handlers) {
        if (!listEl) return;
        const onSelect = handlers?.onSelect;
        const onRemove = handlers?.onRemove;
        if (!tracks.length) {
            listEl.innerHTML = '<li class="web-player-tracklist-empty">Playlist\'te henüz şarkı yok.</li>';
            return;
        }
        listEl.innerHTML = '';
        tracks.forEach((track, index) => {
            const li = document.createElement('li');
            li.className = 'web-player-tracklist-item';
            if (track.uri) li.dataset.trackUri = track.uri;
            li.dataset.trackIndex = String(index);
            li.innerHTML = `
                <span class="web-player-tracklist-index">${index + 1}</span>
                <span class="web-player-tracklist-name">${escHtml(track.name)}</span>
                <button type="button" class="web-player-tracklist-remove" title="Playlist'ten kaldır" aria-label="Kaldır">
                    <span class="material-symbols-rounded">delete</span>
                </button>
            `;
            const removeBtn = li.querySelector('.web-player-tracklist-remove');
            removeBtn?.addEventListener('click', (e) => {
                e.stopPropagation();
                if (onRemove) onRemove(index, track);
            });
            if (onSelect) {
                li.addEventListener('click', (e) => {
                    if (e.target.closest('.web-player-tracklist-remove')) return;
                    onSelect(index, track);
                });
            }
            listEl.appendChild(li);
        });
    }

    async function removeTrackFromPlaylist(playlistId, index, track, trackListRoot, playerHost) {
        if (!currentSessionId) return;

        const artistPart = track.artist ? ` (${track.artist})` : '';
        const confirmed = await (window.MoodifyUI?.showConfirmModal
            ? window.MoodifyUI.showConfirmModal({
                title: 'Şarkıyı playlist\'ten kaldır?',
                message: `"${track.name}"${artistPart} bu sohbet playlist'inden ve Spotify'dan silinecek. Bu işlem geri alınamaz.`,
                confirmLabel: 'Evet, kaldır',
                cancelLabel: 'İptal',
                danger: true
            })
            : Promise.resolve(confirm(`"${track.name}" bu playlist'ten kaldırılsın mı?`)));
        if (!confirmed) return;

        let uri = track.uri;
        if (!uri) {
            const resolved = await resolvePanelTrackUris([track]);
            uri = resolved[0]?.uri;
            if (!uri) {
                alert('Şarkı Spotify\'da bulunamadı; kaldırılamadı.');
                return;
            }
        }

        const removeBtn = trackListRoot?.querySelector(
            `.web-player-tracklist-item[data-track-index="${index}"] .web-player-tracklist-remove`
        );
        if (removeBtn) removeBtn.disabled = true;

        try {
            const res = await fetch('/api/spotify/playlist-tracks/remove', {
                method: 'POST',
                headers: {
                    ...moodifyAuthHeaders(),
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({
                    playlistId: normalizePlaylistId(playlistId),
                    sessionId: currentSessionId,
                    trackUris: [uri],
                    trackName: track.name,
                    trackArtist: track.artist || ''
                })
            });
            const json = await res.json().catch(() => ({}));
            const ok = json.success ?? json.Success;
            if (!res.ok || !ok) {
                const msg = json.message || json.Message || 'Şarkı kaldırılamadı.';
                alert(msg);
                return;
            }

            const wasPlaying = index === currentTrackIndex;
            cachedPlaylistTracks.splice(index, 1);
            panelUriQueueActive = false;
            if (currentTrackIndex > index) currentTrackIndex--;
            else if (currentTrackIndex === index) currentTrackIndex = -1;

            const listEl = trackListRoot?.querySelector('[data-panel-tracklist-items]');
            if (listEl) {
                renderTrackListItems(listEl, cachedPlaylistTracks, {
                    onSelect: (i, t) => {
                        if (playerHost) playTrackAt(playerHost, playlistId, i, t);
                    },
                    onRemove: (i, t) => removeTrackFromPlaylist(playlistId, i, t, trackListRoot, playerHost)
                });
            }

            if (!cachedPlaylistTracks.length && playerHost) {
                const trackEl = playerHost.querySelector('[data-track-name]');
                const artistEl = playerHost.querySelector('[data-track-artist]');
                if (trackEl) trackEl.textContent = 'Playlist boş';
                if (artistEl) artistEl.textContent = '';
                highlightActiveTrack(playerHost, null);
                return;
            }

            if (wasPlaying && playerHost && cachedPlaylistTracks.length) {
                const newIdx = Math.min(index, cachedPlaylistTracks.length - 1);
                await playTrackAt(playerHost, playlistId, newIdx, cachedPlaylistTracks[newIdx]);
            }
        } catch (e) {
            console.warn('Remove track failed', e);
            alert('Şarkı kaldırılırken bir hata oluştu.');
        } finally {
            if (removeBtn) removeBtn.disabled = false;
        }
    }

    async function loadPanelTrackList(trackListRoot, playlistId, playerHost, loadGen) {
        const listEl = trackListRoot?.querySelector('[data-panel-tracklist-items]');
        if (!listEl) return;
        const gen = loadGen ?? panelLoadGeneration;
        try {
            const fetched = await fetchPlaylistTracks(playlistId, currentSessionId);
            if (gen !== panelLoadGeneration) return;

            cachedPlaylistTracks = await resolvePanelTrackUris(fetched.tracks);
            if (gen !== panelLoadGeneration) return;
            currentTrackIndex = -1;
            panelUriQueueActive = false;
            renderTrackListItems(listEl, cachedPlaylistTracks, {
                onSelect: (index, track) => {
                    if (playerHost) playTrackAt(playerHost, playlistId, index, track);
                },
                onRemove: (index, track) => removeTrackFromPlaylist(playlistId, index, track, trackListRoot, playerHost)
            });
            if (playerHost && gen === panelLoadGeneration) {
                if (suppressForeignSdkSync) {
                    resetPlayerUiIdle(playerHost);
                    pausePanelPlayback();
                } else {
                    syncPlayerStateSoon(playerHost, 3).catch(() => {});
                }
            }
        } catch (e) {
            if (gen !== panelLoadGeneration) return;
            console.warn('Panel track list failed', e);
            const msg = e?.message || 'Şarkı listesi yüklenemedi.';
            listEl.innerHTML = `<li class="web-player-tracklist-empty panel-tracklist-error">${escHtml(msg)} <a href="/settings">Ayarlar</a></li>`;
        }
    }

    async function mountWebPlayer(host, playlistId, loadGen) {
        if (!host) return;
        const gen = loadGen ?? panelLoadGeneration;
        activePlayerHost = host;
        activePlaylistId = playlistId;
        try {
            await loadSpotifySdk();
            if (gen !== panelLoadGeneration) return;
        } catch (e) {
            if (gen !== panelLoadGeneration) return;
            renderFallbackIframe(host, playlistId, 'Tam oynatıcı yüklenemedi — Spotify embed kullanılıyor.');
            return;
        }

        let token;
        try {
            token = await fetchSpotifyToken();
            if (gen !== panelLoadGeneration) return;
        } catch (err) {
            if (gen !== panelLoadGeneration) return;
            if (err.message === 'SPOTIFY_NOT_CONNECTED') {
                renderFallbackIframe(host, playlistId, 'Tam oynatıcı için Spotify hesabını bağla.');
            } else if (err.message === 'SPOTIFY_PLAYBACK_SCOPES_MISSING') {
                renderFallbackIframe(host, playlistId, 'Oynatıcı izni eksik. Ayarlar sayfasından Oynatıcı iznini verip hesabınızı güncelleyin.');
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
                    if (gen !== panelLoadGeneration) return;
                    if (activePlayerHost) renderPlayerUI(activePlayerHost, playlistId, 'ready');
                });
                webPlayer.addListener('not_ready', () => {
                    webDeviceId = null;
                });
                webPlayer.addListener('player_state_changed', (state) => {
                    if (!state || !activePlayerHost) return;
                    if (activePlayerHost.closest('#playlist-panel-body') == null) return;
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
                if (gen === panelLoadGeneration) {
                    renderPlayerUI(host, playlistId, webDeviceId ? 'ready' : 'connecting');
                }
            }
        } catch (err) {
            if (gen !== panelLoadGeneration) return;
            console.error('Spotify SDK boot failed', err);
            renderFallbackIframe(host, playlistId, 'Beklenmeyen oynatıcı hatası — embed kullanılıyor.');
        }
    }

    function renderPlayerUI(host, playlistId, status) {
        if (!host) return;
        const idleHint = status === 'ready'
            ? 'Play\'e basın veya listeden bir şarkı seçin'
            : 'Hazırlanıyor...';
        host.innerHTML = `
            <div class="web-player">
                <div class="web-player-now-playing">
                    <div class="web-player-art-wrap">
                        <img class="web-player-art" data-track-art src="" alt="" hidden />
                        <span class="web-player-art-fallback material-symbols-rounded" data-track-art-fallback aria-hidden="true">music_note</span>
                    </div>
                    <div class="web-player-track">
                        <span class="web-player-track-name" data-track-name>${escHtml(idleHint)}</span>
                        <span class="web-player-track-artist" data-track-artist></span>
                    </div>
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
        if (suppressForeignSdkSync) {
            resetPlayerUiIdle(host);
            pausePanelPlayback();
        } else {
            syncPlayerStateSoon(host, 4).catch(() => {});
        }
    }

    function setNowPlayingPreview(host, track, subtitle) {
        if (!host || !track) return;
        const trackEl = host.querySelector('[data-track-name]');
        const artistEl = host.querySelector('[data-track-artist]');
        const artImg = host.querySelector('[data-track-art]');
        const artFallback = host.querySelector('[data-track-art-fallback]');
        if (trackEl) trackEl.textContent = track.name;
        if (artistEl) artistEl.textContent = subtitle ? `${track.artist} · ${subtitle}` : track.artist;
        updateTrackArt(artImg, artFallback, track.imageUrl);
    }

    function updateTrackArt(artImg, artFallback, imageUrl) {
        if (!artImg || !artFallback) return;
        if (imageUrl) {
            artImg.src = imageUrl;
            artImg.alt = '';
            artImg.hidden = false;
            artFallback.hidden = true;
            artImg.onerror = () => {
                artImg.hidden = true;
                artFallback.hidden = false;
            };
        } else {
            artImg.removeAttribute('src');
            artImg.hidden = true;
            artFallback.hidden = false;
        }
    }

    function getPanelTrackUris() {
        return cachedPlaylistTracks
            .map((t) => t.uri)
            .filter((u) => typeof u === 'string' && u.startsWith('spotify:track:'));
    }

    function hasFullPanelUriQueue() {
        const uris = getPanelTrackUris();
        return uris.length > 0 && uris.length === cachedPlaylistTracks.length;
    }

    function applyPanelTrackUi(host, index, playing) {
        const t = cachedPlaylistTracks[index];
        if (!t || !host) return;
        currentTrackIndex = index;
        highlightActiveTrack(host, index);
        const trackEl = host.querySelector('[data-track-name]');
        const artistEl = host.querySelector('[data-track-artist]');
        if (trackEl) trackEl.textContent = t.name;
        if (artistEl) artistEl.textContent = t.artist || '';
        const iconEl = host.querySelector('[data-play-icon]');
        if (iconEl) iconEl.textContent = playing ? 'pause' : 'play_arrow';
    }

    async function playTrackAt(host, playlistId, index, track, options = {}) {
        suppressForeignSdkSync = false;
        playlistId = normalizePlaylistId(playlistId);
        const isSkip = !!options.isSkip;
        const now = Date.now();
        if (!isSkip && now - lastPlayRequestMs < 400 && index === currentTrackIndex) return;
        lastPlayRequestMs = now;

        if (!(await ensureDeviceReady())) {
            console.warn('Web player device not ready');
            return;
        }

        const reqId = ++playRequestSeq;
        let t = track || cachedPlaylistTracks[index];
        if (!t) return;

        if (!t.uri) {
            const resolved = await resolvePanelTrackUris([t]);
            if (resolved[0]?.uri) {
                t = { ...t, uri: resolved[0].uri };
                cachedPlaylistTracks[index] = t;
                patchListItemUri(index, t.uri);
            }
        }

        if (!isSkip) {
            const trackEl = host.querySelector('[data-track-name]');
            const artistEl = host.querySelector('[data-track-artist]');
            if (trackEl) trackEl.textContent = t.name;
            if (artistEl) artistEl.textContent = 'yükleniyor…';
        } else {
            applyPanelTrackUi(host, index, true);
        }

        const playOpts = {};
        const queueUris = getPanelTrackUris();
        if (queueUris.length === cachedPlaylistTracks.length) {
            playOpts.uris = queueUris;
            playOpts.trackIndex = index;
            panelUriQueueActive = true;
        } else if (t.uri) {
            playOpts.trackUri = t.uri;
            panelUriQueueActive = false;
        } else {
            playOpts.trackIndex = index;
            panelUriQueueActive = false;
        }

        try {
            await startPlaybackViaApi(webDeviceId, playlistId, playOpts);
            if (webPlayer) {
                try { await webPlayer.resume(); } catch {}
            }
            await syncPlayerStateSoon(host, isSkip ? 5 : 10);
            if (reqId !== playRequestSeq) return;
        } catch (e) {
            console.warn('Play track failed', e);
        }
    }

    /** Panel listesindeki sıraya göre önceki/sonraki */
    async function resolveCurrentPanelIndex() {
        if (webPlayer) {
            try {
                const state = await webPlayer.getCurrentState();
                const sdkTrack = state?.track_window?.current_track;
                if (sdkTrack) {
                    const found = findTrackIndexForSdkTrack(sdkTrack);
                    if (found >= 0) return found;
                }
            } catch {}
        }
        return currentTrackIndex >= 0 ? currentTrackIndex : 0;
    }

    async function skipToTrack(host, playlistId, delta) {
        if (!cachedPlaylistTracks.length) return;

        const idx = await resolveCurrentPanelIndex();
        const next = idx + delta;
        if (next < 0 || next >= cachedPlaylistTracks.length) return;

        if (panelUriQueueActive && hasFullPanelUriQueue() && webPlayer) {
            try {
                const state = await webPlayer.getCurrentState();
                const sdkTrack = state?.track_window?.current_track;
                if (sdkTrack && findTrackIndexForSdkTrack(sdkTrack) >= 0) {
                    if (delta > 0) await webPlayer.nextTrack();
                    else await webPlayer.previousTrack();
                    applyPanelTrackUi(host, next, true);
                    syncPlayerStateSoon(host, 4).catch(() => {});
                    return;
                }
            } catch (e) {
                console.warn('SDK skip failed, using API', e);
            }
        }

        await playTrackAt(host, playlistId, next, cachedPlaylistTracks[next], { isSkip: true });
    }

    function highlightActiveTrack(host, activeIndex) {
        const scope = host?.closest('.panel-main-playlist-card') || document.getElementById('playlist-panel');
        if (!scope) return;
        scope.querySelectorAll('.web-player-tracklist-item').forEach((el) => {
            const on = activeIndex != null && el.dataset.trackIndex === String(activeIndex);
            el.classList.toggle('is-active', on);
        });
    }

    function patchListItemUri(index, uri) {
        if (!uri) return;
        const scope = document.getElementById('playlist-panel');
        const el = scope?.querySelector(`.web-player-tracklist-item[data-track-index="${index}"]`);
        if (el) el.dataset.trackUri = uri;
    }

    function wirePlayerControls(host, playlistId) {
        if (!webPlayer) return;
        const playBtn = host.querySelector('[data-action="play"]');
        const prevBtn = host.querySelector('[data-action="prev"]');
        const nextBtn = host.querySelector('[data-action="next"]');
        const progressBar = host.querySelector('[data-progress-bar]');
        const volSlider = host.querySelector('.vol');

        playBtn?.addEventListener('click', async () => {
            if (!(await ensureDeviceReady())) return;
            suppressForeignSdkSync = false;
            const state = await webPlayer.getCurrentState().catch(() => null);
            if (!state || !state.track_window?.current_track) {
                const startIdx = currentTrackIndex >= 0 ? currentTrackIndex : 0;
                const track = cachedPlaylistTracks[startIdx];
                if (track) {
                    await playTrackAt(host, playlistId, startIdx, track);
                } else {
                    try {
                        await startPlaybackViaApi(webDeviceId, playlistId, {});
                        await syncPlayerStateSoon(host);
                    } catch (e) {
                        console.warn('Start playlist failed', e);
                    }
                }
                return;
            }
            if (state.paused) await webPlayer.resume();
            else await webPlayer.pause();
            const after = await webPlayer.getCurrentState().catch(() => null);
            if (after) syncStateToUI(host, after);
        });

        prevBtn?.addEventListener('click', () => skipToTrack(host, playlistId, -1));
        nextBtn?.addEventListener('click', () => skipToTrack(host, playlistId, 1));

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
        const artImg = host.querySelector('[data-track-art]');
        const artFallback = host.querySelector('[data-track-art-fallback]');

        const track = state.track_window?.current_track;
        if (track) {
            const idx = findTrackIndexForSdkTrack(track);
            const foreignTrack = cachedPlaylistTracks.length > 0 && idx < 0;
            if (foreignTrack || (suppressForeignSdkSync && idx < 0)) {
                resetPlayerUiIdle(host);
                if (!state.paused) pausePanelPlayback();
                return;
            }

            const artist = (track.artists || []).map((a) => a.name).join(', ');
            if (idx >= 0) currentTrackIndex = idx;

            const cached = idx >= 0 ? cachedPlaylistTracks[idx] : null;
            const imageUrl = track.album?.images?.[0]?.url || cached?.imageUrl || '';

            if (trackEl) trackEl.textContent = track.name;
            if (artistEl) artistEl.textContent = artist;
            updateTrackArt(artImg, artFallback, imageUrl);
            highlightActiveTrack(host, idx >= 0 ? idx : null);
        } else if (!state.paused && state.duration > 0) {
            // Bağlam var ama track meta henüz yok — kısa süre sonra tekrar gelir
        } else {
            highlightActiveTrack(host, null);
            if (trackEl) trackEl.textContent = 'Play\'e basın veya listeden bir şarkı seçin';
            if (artistEl) artistEl.textContent = '';
            updateTrackArt(artImg, artFallback, '');
        }
        if (iconEl) iconEl.textContent = state.paused ? 'play_arrow' : 'pause';
        if (fillEl && state.duration > 0) {
            const ratio = Math.max(0, Math.min(1, state.position / state.duration));
            fillEl.style.width = `${(ratio * 100).toFixed(1)}%`;
        } else if (fillEl) {
            fillEl.style.width = '0%';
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
