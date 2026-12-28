// ===== CC.4 — Frontend correlation id =====
// Attach X-Request-Id to every same-origin fetch so the server can log it.
// Runs immediately at script-load (before any fetch) and is idempotent.
(function installMoodifyFetchInterceptor() {
    if (typeof window === "undefined" || typeof window.fetch !== "function") return;
    if (window.__moodifyFetchPatched) return;
    window.__moodifyFetchPatched = true;

    const HEADER = "X-Request-Id";
    const newRequestId = () => {
        if (window.crypto && typeof window.crypto.randomUUID === "function") {
            return window.crypto.randomUUID().replace(/-/g, "").slice(0, 12).toUpperCase();
        }
        return Math.random().toString(16).slice(2, 14).toUpperCase();
    };
    const isSameOrigin = (url) => {
        try {
            const u = new URL(url, window.location.origin);
            return u.origin === window.location.origin;
        } catch { return true; /* relative paths */ }
    };

    const original = window.fetch.bind(window);
    window.fetch = function (input, init) {
        try {
            const url = typeof input === "string" ? input : (input && input.url) || "";
            if (!isSameOrigin(url)) return original(input, init);

            init = init || {};
            const headers = new Headers(init.headers || (typeof input !== "string" ? input.headers : undefined));
            if (!headers.has(HEADER)) {
                headers.set(HEADER, newRequestId());
            }
            init.headers = headers;
            return original(input, init);
        } catch {
            return original(input, init);
        }
    };
})();

document.addEventListener('DOMContentLoaded', () => {
    // --- AUTH GUARD ---
    const authDataStr = localStorage.getItem("moodify_auth");
    const authData = authDataStr ? JSON.parse(authDataStr) : null;

    function isTokenExpired(token) {
        if (!token) return true;
        try {
            const base64Url = token.split('.')[1];
            const base64 = base64Url.replaceAll('-', '+').replaceAll('_', '/');
            const jsonPayload = decodeURIComponent(atob(base64).split('').map(function(c) {
                return '%' + ('00' + c.codePointAt(0).toString(16)).slice(-2);
            }).join(''));
            const payload = JSON.parse(jsonPayload);
            const now = Math.floor(Date.now() / 1000);
            return payload.exp < now;
        } catch (e) {
            console.warn("Token decoding failed:", e);
            return true;
        }
    }

    function showSnackbar(message, type = "success") {
        let container = document.querySelector(".snackbar-container");
        if (!container) {
            container = document.createElement("div");
            container.className = "snackbar-container";
            document.body.appendChild(container);
        }

        const toast = document.createElement("div");
        toast.className = `snackbar-toast ${type} fade-in`;
        
        let icon = "info";
        if (type === "success") icon = "check_circle";
        else if (type === "error") icon = "error";
        else if (type === "warning") icon = "warning";

        toast.innerHTML = `
            <span class="material-symbols-rounded snackbar-icon">${icon}</span>
            <span class="snackbar-text">${message}</span>
        `;

        container.appendChild(toast);

        // Auto remove
        setTimeout(() => {
            toast.classList.remove("fade-in");
            toast.classList.add("fade-out");
            toast.addEventListener("animationend", () => {
                toast.remove();
                if (container.children.length === 0) {
                    container.remove();
                }
            });
        }, 4000);
    }

    function formatMarkdown(text) {
        if (!text) return "";

        // Normalize line endings
        let formatted = text.replace(/\r\n/g, "\n").replace(/\r/g, "\n");

        // 1. Remove JSON code blocks from display
        formatted = formatted.replace(/```json[\s\S]*?```/g, "").trim();

        // 2. Escape HTML characters to prevent XSS
        formatted = formatted
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;");

        // 3. Bold: **text** -> <strong>text</strong>
        formatted = formatted.replace(/\*\*(.*?)\*\*/g, "<strong>$1</strong>");

        // 4. Italic: *text* -> <em>text</em> (only single *, not ** which is used for bold)
        formatted = formatted.replace(/(?<!\*)\*(?!\*)(.*?)(?<!\*)\*(?!\*)/g, "<em>$1</em>");
        formatted = formatted.replace(/_(.*?)_/g, "<em>$1</em>");

        // 5. Inline code: `code` -> <code>code</code>
        formatted = formatted.replace(/`(.*?)`/g, "<code>$1</code>");

        // 6. Process lines: detect ordered lists, join the rest with <br>
        const lines = formatted.split("\n");
        const parts = [];
        let inList = false;

        for (const line of lines) {
            const listMatch = line.match(/^(\d+)\.\s+(.+)$/);
            if (listMatch) {
                if (!inList) { parts.push("<ol>"); inList = true; }
                parts.push(`<li>${listMatch[2]}</li>`);
            } else {
                if (inList) { parts.push("</ol>"); inList = false; }
                parts.push(line);
            }
        }
        if (inList) parts.push("</ol>");

        let result = "";
        for (let i = 0; i < parts.length; i++) {
            const part = parts[i];
            const isBlock = part === "<ol>" || part === "</ol>" || part.startsWith("<li>");
            const prevIsBlock = i > 0 && (parts[i-1] === "<ol>" || parts[i-1] === "</ol>" || parts[i-1].startsWith("<li>"));
            if (i > 0 && !isBlock && !prevIsBlock) result += "<br>";
            result += part;
        }

        return result;
    }



    // draftId → { status: 'pending'|'done', results, promise }
    const matchCache = new Map();

    async function prefetchMatchSongs(actionData) {
        const draftId = actionData.draftId || actionData.DraftId;
        if (!draftId || matchCache.has(draftId)) return;
        const songs = actionData.songs || actionData.Songs || [];
        if (!songs.length) return;

        const entry = { status: 'pending', results: null, promise: null };
        matchCache.set(draftId, entry);

        entry.promise = fetch('/api/spotify/match-songs', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ songs })
        })
        .then(r => r.json())
        .then(data => {
            const success = data.success ?? data.Success;
            const d = data.data ?? data.Data;
            const results = (d && (d.results || d.Results)) || data.results || data.Results || [];
            if (success && results.length) {
                entry.status = 'done';
                entry.results = results;
                return results;
            }
            matchCache.delete(draftId);
            return null;
        })
        .catch(() => { matchCache.delete(draftId); return null; });
    }

    if (!authData?.accessToken || isTokenExpired(authData.accessToken)) {
        localStorage.removeItem("moodify_auth");
        globalThis.location.href = "/login";
        return;
    }

    const chatInput = document.querySelector("#chat-input");
    const sendButton = document.querySelector("#send-btn");
    const chatContainer = document.querySelector(".chat-container");
    const chatArea = document.querySelector(".chat-area");
    const sidebarChatList = document.querySelector("#sidebar-chat-list");
    const newChatBtn = document.querySelector("#new-chat-btn");
    const logoutBtn = document.querySelector("#logout-btn");
    const sidebarUsername = document.querySelector("#sidebar-username");
    const sidebarUserName = document.querySelector("#sidebarUserName");
    const sidebarUserAvatar = document.querySelector("#sidebarUserAvatar");
    const sidebarUserAvatarFallback = document.querySelector("#sidebarUserAvatarFallback");

    let currentChatId = null;
    let sessionPlaylist = null; // { name, url, id } — session's Spotify playlist if one exists

    // ===== Phase 1.B.2 — Dynamic Mood Theme =====
    const VALID_THEMES = ["energy", "calm", "focus", "sad", "default"];

    function applyMoodTheme(theme) {
        if (!chatArea) return;
        const safe = VALID_THEMES.includes(theme) ? theme : "default";
        VALID_THEMES.forEach(t => chatArea.classList.remove(`theme-${t}`));
        chatArea.classList.add(`theme-${safe}`);
    }

    function extractMoodTheme(actionData) {
        if (!actionData) return null;
        return actionData.mood_theme || actionData.moodTheme || actionData.MoodTheme || null;
    }

    // ===== Phase 1.B.2 — Mood Badges =====
    const MOOD_BADGES = [
        { emoji: "🔥", label: "Enerji Patlaması",  prompt: "Bana enerji veren bir playlist yap" },
        { emoji: "🌧️", label: "Yağmurlu Pazar",    prompt: "Sakin, melankolik bir liste hazırla" },
        { emoji: "🎧", label: "Derin Odaklanma",   prompt: "Çalışmak için odaklanma müzikleri öner" },
        { emoji: "🌙", label: "Gece Yolculuğu",    prompt: "Gece sürüşü için sakin elektronik öner" }
    ];

    function renderMoodBadges() {
        const container = document.querySelector("#moodBadgesContainer");
        if (!container) return;
        container.innerHTML = "";
        MOOD_BADGES.forEach(b => {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "mood-badge";
            btn.setAttribute("aria-label", b.label);
            btn.dataset.prompt = b.prompt;
            btn.innerHTML = `<span class="mood-badge-emoji" aria-hidden="true">${b.emoji}</span><span class="mood-badge-label">${b.label}</span>`;
            btn.addEventListener("click", () => {
                if (!chatInput) return;
                chatInput.value = b.prompt;
                handleOutgoingChat();
            });
            container.appendChild(btn);
        });
    }

    // ===== Phase 1.B.2 — Skeleton Loaders =====
    function showSessionSkeletons(count = 6) {
        if (!sidebarChatList) return;
        sidebarChatList.innerHTML = "";
        for (let i = 0; i < count; i++) {
            const li = document.createElement("li");
            li.className = "skeleton skeleton-session";
            li.setAttribute("aria-hidden", "true");
            sidebarChatList.appendChild(li);
        }
    }

    function showMessageSkeletons(count = 3) {
        if (!chatContainer) return;
        chatContainer.innerHTML = "";
        for (let i = 0; i < count; i++) {
            const div = document.createElement("div");
            div.className = "skeleton skeleton-bubble" + (i % 2 === 1 ? " me" : "");
            div.setAttribute("aria-hidden", "true");
            chatContainer.appendChild(div);
        }
    }

    const showConfirmModal = (opts) =>
        (window.MoodifyUI && window.MoodifyUI.showConfirmModal)
            ? window.MoodifyUI.showConfirmModal(opts)
            : Promise.resolve(false);

    // ===== Phase 2.B — Editable prep track list + Spotify search popover =====
    function escAttr(s) {
        return String(s == null ? "" : s)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");
    }

    function renderPrepTrackList(container, editingTracks) {
        if (!container) return;
        container.innerHTML = "";
        editingTracks.forEach((track, index) => {
            const row = document.createElement("div");
            row.className = "song-preview-item editable";
            row.dataset.index = String(index);
            row.tabIndex = 0;
            row.setAttribute("role", "button");
            row.setAttribute("aria-label", `${track.displayName} — değiştirmek için tıkla`);
            renderPrepTrackRowInner(row, track);

            row.addEventListener("click", (e) => {
                if (e.target.closest(".remove-track")) return;
                if (track.removed) return;
                const query = track.artist
                    ? `${track.displayName} ${track.artist}`
                    : track.displayName;
                openSearchPopover(row, query, (picked) => {
                    track.uri          = picked.uri;
                    track.displayName  = picked.name || track.displayName;
                    track.artist       = picked.artist || null;
                    track.found        = true;
                    track.removed      = false;
                    renderPrepTrackRowInner(row, track);
                });
            });

            row.addEventListener("keydown", (e) => {
                if (e.key === "Enter" || e.key === " ") {
                    e.preventDefault();
                    row.click();
                }
            });

            container.appendChild(row);
        });
    }

    function renderPrepTrackRowInner(row, track) {
        row.classList.toggle("removed", !!track.removed);
        const statusLabel = track.removed
            ? "Kaldırıldı"
            : (track.found ? "Eşleşti" : "Bulunamadı");
        const statusClass = track.removed
            ? "not-found"
            : (track.found ? "found" : "not-found");
        const label = track.artist
            ? `${escAttr(track.displayName)} — ${escAttr(track.artist)}`
            : escAttr(track.displayName);
        row.innerHTML = `
            <span class="track-text" title="${label}">${label}</span>
            <span class="status ${statusClass}">${statusLabel}</span>
            <button type="button" class="remove-track" aria-label="${track.removed ? "Geri al" : "Listeden çıkar"}" title="${track.removed ? "Geri al" : "Listeden çıkar"}">
                <span class="material-symbols-rounded">${track.removed ? "undo" : "close"}</span>
            </button>
        `;
        const removeBtn = row.querySelector(".remove-track");
        removeBtn.addEventListener("click", (e) => {
            e.stopPropagation();
            track.removed = !track.removed;
            renderPrepTrackRowInner(row, track);
        });
    }

    let activeSearchPopover = null;
    function closeActivePopover() {
        if (activeSearchPopover) {
            try { activeSearchPopover.cleanup(); } catch {}
            try { activeSearchPopover.element.remove(); } catch {}
            activeSearchPopover = null;
        }
    }

    function openSearchPopover(anchorEl, initialQuery, onPick) {
        closeActivePopover();
        if (!anchorEl) return;

        const popover = document.createElement("div");
        popover.className = "track-search-popover";
        popover.innerHTML = `
            <input type="text" class="popover-search-input" placeholder="Şarkı / sanatçı ara..." aria-label="Şarkı ara" />
            <div class="popover-results" role="listbox"></div>
        `;
        document.body.appendChild(popover);

        // Position relative to anchor; auto-flip if it overflows right edge
        const rect = anchorEl.getBoundingClientRect();
        const popWidth = 320;
        let left = rect.left + window.scrollX;
        if (left + popWidth > window.innerWidth - 12) {
            left = Math.max(12, window.innerWidth - popWidth - 12);
        }
        popover.style.left = `${left}px`;
        popover.style.top = `${rect.bottom + window.scrollY + 6}px`;
        popover.style.width = `${popWidth}px`;

        const input = popover.querySelector(".popover-search-input");
        const list = popover.querySelector(".popover-results");
        input.value = initialQuery || "";
        let activeIndex = -1;
        let currentResults = [];

        function renderResults(items, message) {
            list.innerHTML = "";
            currentResults = items || [];
            activeIndex = items && items.length ? 0 : -1;
            if (!items || items.length === 0) {
                const empty = document.createElement("div");
                empty.className = "popover-empty";
                empty.textContent = message || "Sonuç yok.";
                list.appendChild(empty);
                return;
            }
            items.forEach((t, i) => {
                const node = document.createElement("div");
                node.className = "result-item" + (i === activeIndex ? " active" : "");
                node.setAttribute("role", "option");
                node.dataset.index = String(i);
                const img = t.albumImageUrl || t.AlbumImageUrl || "";
                node.innerHTML = `
                    ${img ? `<img class="result-art" src="${escAttr(img)}" alt="" loading="lazy" onerror="this.style.display='none'">` : `<span class="result-art" aria-hidden="true"></span>`}
                    <div class="result-meta">
                        <span class="result-name">${escAttr(t.name || t.Name || "")}</span>
                        <span class="result-artist">${escAttr(t.artist || t.Artist || "")}</span>
                    </div>
                `;
                node.addEventListener("click", () => {
                    if (typeof onPick === "function") onPick({
                        uri: t.uri || t.Uri,
                        name: t.name || t.Name,
                        artist: t.artist || t.Artist
                    });
                    closeActivePopover();
                });
                list.appendChild(node);
            });
        }

        function setActive(idx) {
            const items = list.querySelectorAll(".result-item");
            items.forEach((el, i) => el.classList.toggle("active", i === idx));
            if (items[idx]) items[idx].scrollIntoView({ block: "nearest" });
            activeIndex = idx;
        }

        async function runSearch(query) {
            const q = (query || "").trim();
            if (!q) {
                renderResults([], "Aramak için yaz...");
                return;
            }
            list.innerHTML = `<div class="popover-loading">Aranıyor...</div>`;
            try {
                const res = await fetch(`/api/spotify/search?q=${encodeURIComponent(q)}&limit=5`, {
                    headers: { "Authorization": `Bearer ${authData.accessToken}` }
                });
                if (res.status === 403) {
                    renderResults([], "Spotify hesabınız bağlı değil.");
                    return;
                }
                if (res.status === 429) {
                    renderResults([], "Çok hızlı arama. Lütfen bekleyin.");
                    return;
                }
                if (!res.ok) {
                    renderResults([], "Arama başarısız.");
                    return;
                }
                const json = await res.json();
                const data = json.data ?? json.Data;
                const tracks = (data && (data.tracks || data.Tracks)) || [];
                renderResults(tracks);
            } catch (e) {
                renderResults([], "Bağlantı hatası.");
            }
        }

        let debounceTimer = null;
        input.addEventListener("input", () => {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(() => runSearch(input.value), 300);
        });

        function onKeyDown(e) {
            if (e.key === "Escape") {
                e.preventDefault();
                closeActivePopover();
                return;
            }
            if (e.key === "ArrowDown") {
                e.preventDefault();
                if (currentResults.length === 0) return;
                setActive(Math.min(currentResults.length - 1, activeIndex + 1));
                return;
            }
            if (e.key === "ArrowUp") {
                e.preventDefault();
                if (currentResults.length === 0) return;
                setActive(Math.max(0, activeIndex - 1));
                return;
            }
            if (e.key === "Enter") {
                e.preventDefault();
                if (activeIndex >= 0 && currentResults[activeIndex]) {
                    const t = currentResults[activeIndex];
                    if (typeof onPick === "function") onPick({
                        uri: t.uri || t.Uri,
                        name: t.name || t.Name,
                        artist: t.artist || t.Artist
                    });
                    closeActivePopover();
                }
            }
        }

        function onDocClick(e) {
            if (!popover.contains(e.target)) closeActivePopover();
        }

        document.addEventListener("keydown", onKeyDown);
        // setTimeout 0 so the originating click doesn't immediately close us
        setTimeout(() => document.addEventListener("click", onDocClick), 0);

        activeSearchPopover = {
            element: popover,
            cleanup: () => {
                document.removeEventListener("keydown", onKeyDown);
                document.removeEventListener("click", onDocClick);
                clearTimeout(debounceTimer);
            }
        };

        input.focus();
        input.select();
        runSearch(input.value);
    }

    // ===== Phase 1.B.2 — Spotify Profile Sync =====
    async function loadSpotifyProfile() {
        try {
            const res = await fetch("/api/spotify/status", {
                headers: { "Authorization": `Bearer ${authData.accessToken}` }
            });
            if (!res.ok) return;
            const result = await res.json();
            const data = result.data === undefined ? result.Data : result.data;
            if (!data) return;

            const displayName = data.spotifyDisplayName || data.SpotifyDisplayName;
            const avatarUrl   = data.spotifyAvatarUrl   || data.SpotifyAvatarUrl;
            const username    = data.spotifyUsername    || data.SpotifyUsername;
            const isConnected = data.isConnected ?? data.IsConnected;
            const needsReauth = data.needsReauthorization || data.NeedsReauthorization || false;

            if (isConnected && needsReauth) {
                showReauthBanner();
            } else {
                hideReauthBanner();
            }

            if (sidebarUserName) {
                if (isConnected && displayName) {
                    sidebarUserName.textContent = displayName;
                } else if (isConnected && username) {
                    sidebarUserName.textContent = username;
                } else {
                    sidebarUserName.textContent = (authData?.user?.username || authData?.username || "Kullanıcı");
                }
            }

            if (sidebarUserAvatar && sidebarUserAvatarFallback) {
                if (isConnected && avatarUrl) {
                    sidebarUserAvatar.src = avatarUrl;
                    sidebarUserAvatar.alt = displayName || username || "Spotify";
                    sidebarUserAvatar.style.display = "";
                    sidebarUserAvatarFallback.style.display = "none";
                    sidebarUserAvatar.onerror = () => {
                        sidebarUserAvatar.style.display = "none";
                        sidebarUserAvatarFallback.style.display = "";
                    };
                } else {
                    sidebarUserAvatar.style.display = "none";
                    sidebarUserAvatarFallback.style.display = "";
                }
            }
        } catch (e) {
            console.debug("Spotify profile fetch skipped:", e);
        }
    }

    function showReauthBanner() {
        let banner = document.getElementById("spotify-reauth-banner");
        if (!banner) {
            banner = document.createElement("div");
            banner.id = "spotify-reauth-banner";
            banner.className = "spotify-reauth-banner";
            banner.innerHTML = `
                <div class="reauth-content">
                    <span class="material-symbols-rounded reauth-icon">warning</span>
                    <span class="reauth-message">Spotify bağlantınızın izinleri güncel değil. Yeni oynatıcı ve kapak resmi özelliklerini kullanmak için lütfen bağlantıyı güncelleyin.</span>
                </div>
                <a href="/settings" class="reauth-btn">İzinleri Güncelle</a>
            `;
            const chatArea = document.querySelector(".chat-area");
            if (chatArea) {
                const topbar = chatArea.querySelector(".chat-topbar");
                if (topbar) {
                    topbar.after(banner);
                } else {
                    chatArea.prepend(banner);
                }
            }
        }
    }

    function hideReauthBanner() {
        const banner = document.getElementById("spotify-reauth-banner");
        if (banner) {
            banner.remove();
        }
    }

    async function fetchAndCacheSessionPlaylist(sessionId) {
        if (!sessionId || sessionId === 'new-chat') { sessionPlaylist = null; return; }
        try {
            const res = await fetch(`/api/chat/session-playlist?sessionId=${sessionId}`, {
                headers: { 'Authorization': `Bearer ${authData?.accessToken}` }
            });
            const result = await res.json();
            const d = result.data ?? result.Data;
            sessionPlaylist = d?.spotifyPlaylistId
                ? { name: d.playlistName || 'Playlist', url: d.spotifyPlaylistUrl, id: d.spotifyPlaylistId }
                : null;
        } catch { sessionPlaylist = null; }
    }

    // --- EVENT LISTENERS ---
    if (chatInput) {
        const initialInputHeight = chatInput.scrollHeight;
        chatInput.addEventListener("input", () => {   
            chatInput.style.height =  `${initialInputHeight}px`;
            chatInput.style.height = `${chatInput.scrollHeight}px`;
        });

        chatInput.addEventListener("keydown", (e) => {
            if (e.key === "Enter" && !e.shiftKey) {
                e.preventDefault();
                handleOutgoingChat();
            }
        });
    }

    if (sendButton) {
        sendButton.addEventListener("click", handleOutgoingChat);
        // a11y: span#send-btn carries role="button" + tabindex="0"; wire keyboard activation
        sendButton.addEventListener("keydown", (e) => {
            if (e.key === "Enter" || e.key === " ") {
                e.preventDefault();
                handleOutgoingChat();
            }
        });
    }

    if (newChatBtn) {
        newChatBtn.addEventListener("click", (e) => {
            e.preventDefault();
            globalThis.history.pushState({}, "", "/chat/new-chat");
            loadChatByUrl();
        });
    }

    if (sidebarChatList) {
        sidebarChatList.addEventListener("click", async (e) => {
            const deleteBtn = e.target.closest('.session-delete-btn');
            if (deleteBtn) {
                e.preventDefault();
                e.stopPropagation();
                await handleSessionDelete(deleteBtn);
                return;
            }
            const link = e.target.closest('.history-link');
            if (link) {
                e.preventDefault();
                globalThis.history.pushState({}, "", link.getAttribute('href'));
                loadChatByUrl();
            }
        });
    }

    async function handleSessionDelete(btn) {
        const sessionId = btn.getAttribute('data-session-id');
        const sessionTitle = btn.getAttribute('data-session-title') || "Bu sohbet";
        if (!sessionId) return;

        const confirmed = await showConfirmModal({
            title: "Sohbeti silmek istediğine emin misin?",
            message: `"${sessionTitle}" sohbeti ve tüm mesajları kalıcı olarak silinecek. Bu işlem geri alınamaz.`,
            confirmLabel: "Evet, sil",
            cancelLabel: "Vazgeç",
            danger: true
        });
        if (!confirmed) return;

        // Optimistic disable
        btn.disabled = true;

        try {
            const res = await fetch('/api/chat/delete', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Authorization': `Bearer ${authData.accessToken}`
                },
                body: JSON.stringify({ sessionId: sessionId })
            });

            if (res.status === 401) {
                showSnackbar("Oturum süreniz dolmuş. Lütfen tekrar giriş yapın.", "error");
                return;
            }
            if (res.status === 403) {
                showSnackbar("Bu sohbeti silme yetkiniz yok.", "error");
                return;
            }
            if (res.status === 404) {
                showSnackbar("Sohbet zaten silinmiş olabilir.", "warning");
            } else if (!res.ok) {
                showSnackbar("Sohbet silinemedi. Lütfen tekrar deneyin.", "error");
                btn.disabled = false;
                return;
            }

            // Remove from DOM
            const li = btn.closest('li');
            if (li) li.remove();

            // If active session was deleted, navigate away
            if (currentChatId === sessionId) {
                globalThis.history.pushState({}, "", "/chat/new-chat");
                loadChatByUrl();
            }

            showSnackbar("Sohbet silindi.", "success");
        } catch (err) {
            console.error("Session delete failed:", err);
            showSnackbar("Sohbet silinirken bir hata oluştu.", "error");
            btn.disabled = false;
        }
    }

    if (sidebarUsername && authData.user) {
        sidebarUsername.textContent = authData.user.username;
    }
    // Initial sidebar fallback name (overwritten by loadSpotifyProfile() if connected)
    if (sidebarUserName && authData) {
        sidebarUserName.textContent = authData.user?.username || authData.username || "Kullanıcı";
    }

    loadSessions();
    loadSpotifyProfile();

    document.addEventListener('playlistCreated', () => {
        if (currentChatId && currentChatId !== 'new-chat') {
            fetchAndCacheSessionPlaylist(currentChatId);
        }
    });

    globalThis.addEventListener('popstate', () => {
        loadChatByUrl();
    });

    async function loadSessions(showAll = false) {
        if (!sidebarChatList) return;

        // Show shimmer skeletons while we fetch
        showSessionSkeletons(showAll ? 8 : 6);

        try {
            const url = showAll ? '/api/chat/sessions?limit=all' : '/api/chat/sessions?limit=10';
            const response = await fetch(url, {
                method: 'GET',
                headers: { 'Authorization': `Bearer ${authData.accessToken}` }
            });
            const result = await response.json();

            const success = result.success === undefined ? result.Success : result.success;
            const data = result.data === undefined ? result.Data : result.data;

            if (!success) return;

            sidebarChatList.innerHTML = "";

            if (!data || data.length === 0) {
                sidebarChatList.innerHTML = `<li class="no-sessions">Henüz geçmişiniz yok.</li>`;
                return;
            }

            data.forEach(session => {
                const sId = session.sessionId || session.SessionId;
                const sTitle = session.title || session.Title || "Sohbet";
                const escapedTitle = sTitle.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
                const li = document.createElement("li");
                li.className = "session-item";
                li.dataset.sessionId = sId;
                li.innerHTML = `
                    <a href="/chat/${sId}" class="history-link ${currentChatId === sId ? 'active' : ''}">
                        <span class="material-symbols-rounded">chat_bubble</span>
                        <span class="chat-title">${escapedTitle}</span>
                    </a>
                    <button type="button" class="session-delete-btn" aria-label="Sohbeti sil" title="Sohbeti sil" data-session-id="${sId}" data-session-title="${escapedTitle}">
                        <span class="material-symbols-rounded">delete</span>
                    </button>
                `;
                sidebarChatList.appendChild(li);
            });

            // Show "load more" button if we got exactly 10 and haven't loaded all yet
            if (!showAll && data.length === 10) {
                const loadMoreLi = document.createElement("li");
                loadMoreLi.id = "load-more-sessions";
                loadMoreLi.innerHTML = `<button type="button" class="load-more-btn">Daha Fazla Göster +</button>`;
                sidebarChatList.appendChild(loadMoreLi);

                loadMoreLi.querySelector(".load-more-btn").addEventListener("click", async () => {
                    const btn = loadMoreLi.querySelector(".load-more-btn");
                    btn.disabled = true;
                    btn.innerHTML = `<span class="sessions-loading-spinner"></span> Yükleniyor...`;
                    await loadSessions(true);
                });
            }
        } catch (error) {
            console.error("Sessions could not be loaded due to an error:", error);
        }
    }

    function createChatElement(content, className) {
        const chatDiv = document.createElement("div");
        chatDiv.classList.add("chat", className);
        chatDiv.innerHTML = content;
        return chatDiv;
    }

    function showTypingAnimation() {
        const typingDiv = document.createElement("div");
        typingDiv.classList.add("chat", "incoming");
        typingDiv.innerHTML = `<div class="chat-content">
                                <div class="chat-details">
                                    <img src="/Content/images/ai-avatar.png" alt="ai" onerror="this.src='https://ui-avatars.com/api/?name=AI&background=282828&color=fff'">
                                    <div class="typing-animation">
                                        <span class="typing-dot"></span>
                                        <span class="typing-dot"></span>
                                        <span class="typing-dot"></span>
                                    </div>
                                </div>
                               </div>`;
        chatContainer.appendChild(typingDiv);
        chatContainer.scrollTo(0, chatContainer.scrollHeight);
        return typingDiv;
    }

    function renderMessage(role, text, hasAction = false, actionData = null, messageId = null) {
        const formattedText = formatMarkdown(text);
        const avatar = role === "user" ? "/Content/images/user-avatar.png" : "/Content/images/ai-avatar.png";
        const avatarAlt = role === "user" ? "user" : "ai";
        const avatarFallback = role === "user" ? "User&background=1db954" : "AI&background=282828";

        const html = `<div class="chat-content">
                        <div class="chat-details">
                            <img src="${avatar}" alt="${avatarAlt}" onerror="this.src='https://ui-avatars.com/api/?name=${avatarFallback}&color=fff'">
                            <div class="message-text">${formattedText}</div>
                        </div>
                    </div>`;

        const chatDiv = createChatElement(html, role === "user" ? "outgoing" : "incoming");

        if (role === "assistant") {
            if (messageId) chatDiv.dataset.messageId = messageId;
            // Phase 3.B.4 — Regenerate button on AI messages
            attachAiMessageActions(chatDiv);
        }

        if (hasAction && actionData) {
            stashActionDataOnMessage(chatDiv, actionData);
            renderActionCard(actionData, chatDiv);
        }

        return chatDiv;
    }

    function stashActionDataOnMessage(chatDiv, actionData) {
        if (!chatDiv || !actionData) return;
        try {
            chatDiv.dataset.actionData = encodeURIComponent(JSON.stringify(actionData));
        } catch { /* ignore */ }
    }

    function parseActionDataFromMessage(chatDiv) {
        const raw = chatDiv?.dataset?.actionData;
        if (!raw) return null;
        try {
            return JSON.parse(decodeURIComponent(raw));
        } catch {
            return null;
        }
    }

    function formatShareTrackLabel(track) {
        if (typeof track === "string") return track.trim();
        const name = track?.name || track?.Name || track?.title || track?.Title || track?.originalName || track?.OriginalName || "";
        const artist = track?.artist || track?.Artist || "";
        if (name && artist) return `${artist} – ${name}`;
        return String(name || artist || "").trim();
    }

    async function fetchSessionPlaylistTrackLabels() {
        if (!sessionPlaylist?.id || !currentChatId || currentChatId === "new-chat") return [];
        try {
            const url = `/api/spotify/playlist-tracks?playlistId=${encodeURIComponent(sessionPlaylist.id)}&limit=50&sessionId=${encodeURIComponent(currentChatId)}`;
            const res = await fetch(url, {
                headers: { Authorization: `Bearer ${authData.accessToken}` }
            });
            const json = await res.json().catch(() => ({}));
            if (!res.ok) return [];
            const data = json.data ?? json.Data ?? {};
            const list = data.tracks ?? data.Tracks ?? [];
            return list.map(formatShareTrackLabel).filter(Boolean);
        } catch (e) {
            console.debug("Share: session playlist tracks skipped", e);
            return [];
        }
    }

    async function collectSharePayload(chatDiv) {
        const card = chatDiv?.querySelector(".ai-action-card");
        const actionData = parseActionDataFromMessage(chatDiv);

        const playlistName = card?.querySelector(".playlist-name")?.textContent?.trim()
            || actionData?.playlistName || actionData?.PlaylistName
            || sessionPlaylist?.name
            || chatDiv?.querySelector(".message-text")?.textContent?.trim()?.split("\n")[0]?.slice(0, 60)
            || "Moodify Önerisi";

        let playlistUrl = card?.querySelector("a.btn-action.primary")?.getAttribute("href")
            || actionData?.spotifyUrl || actionData?.SpotifyUrl
            || sessionPlaylist?.url
            || null;

        let tracks = [];

        const fromDom = Array.from(card?.querySelectorAll(".action-song-item span:last-child") || [])
            .map((s) => s.textContent.trim())
            .filter(Boolean);
        if (fromDom.length) tracks = fromDom;

        if (!tracks.length && actionData) {
            const songs = actionData.songs || actionData.Songs || [];
            tracks = songs.map(formatShareTrackLabel).filter(Boolean);
        }

        if (!tracks.length && actionData) {
            const draftId = actionData.draftId || actionData.DraftId;
            const entry = draftId ? matchCache.get(draftId) : null;
            if (entry?.results?.length) {
                tracks = entry.results.map(formatShareTrackLabel).filter(Boolean);
            } else if (entry?.promise) {
                try {
                    const results = await entry.promise;
                    if (results?.length) {
                        tracks = results.map(formatShareTrackLabel).filter(Boolean);
                    }
                } catch { /* ignore */ }
            }
        }

        if (!tracks.length) {
            tracks = await fetchSessionPlaylistTrackLabels();
        }

        const moodTheme = extractMoodTheme(actionData)
            || (chatArea?.className.match(/theme-(\w+)/)?.[1])
            || "default";

        return {
            moodTheme,
            playlistName,
            tracks: tracks.slice(0, 5),
            playlistUrl
        };
    }

    // ===== Phase 3.B.4 — Regenerate + (Phase 3.B.5 share) buttons under AI bubbles =====
    function attachAiMessageActions(chatDiv) {
        if (!chatDiv) return;
        const content = chatDiv.querySelector(".chat-content");
        if (!content || content.querySelector(".msg-actions")) return;

        const actions = document.createElement("div");
        actions.className = "msg-actions";
        actions.innerHTML = `
            <button type="button" class="msg-action regenerate" aria-label="Yanıtı yeniden üret" title="Yanıtı yeniden üret">
                <span class="material-symbols-rounded">refresh</span>
                <span class="msg-action-label">Yeniden Dene</span>
            </button>
            <button type="button" class="msg-action share" aria-label="Bu öneriyi paylaş" title="Bu öneriyi paylaş">
                <span class="material-symbols-rounded">share</span>
                <span class="msg-action-label">Paylaş</span>
            </button>
        `;
        content.appendChild(actions);

        actions.querySelector(".regenerate").addEventListener("click", () => handleRegenerateClick(chatDiv));
        actions.querySelector(".share").addEventListener("click", () => handleShareClick(chatDiv));
    }

    async function handleRegenerateClick(chatDiv) {
        const messageId = chatDiv.dataset.messageId;
        if (!messageId) {
            showSnackbar("Bu mesaj için kayıt bulunamadı — sayfayı yenileyip tekrar deneyin.", "warning");
            return;
        }
        const regenBtn = chatDiv.querySelector(".msg-action.regenerate");
        if (regenBtn?.disabled) return;
        if (regenBtn) {
            regenBtn.disabled = true;
            regenBtn.classList.add("is-loading");
            regenBtn.innerHTML = '<span class="spinner small"></span><span class="msg-action-label">Üretiliyor...</span>';
        }

        // Replace the bubble with a typing indicator
        const messageTextEl = chatDiv.querySelector(".message-text");
        const actionCard = chatDiv.querySelector(".ai-action-card");
        if (actionCard) actionCard.remove();
        if (messageTextEl) messageTextEl.innerHTML = '<span class="typing-animation"><span class="typing-dot"></span><span class="typing-dot"></span><span class="typing-dot"></span></span>';

        try {
            const res = await fetch('/api/chat/regenerate', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    'Authorization': `Bearer ${authData.accessToken}`
                },
                body: JSON.stringify({ messageId: messageId })
            });

            if (res.status === 409) {
                showSnackbar("Bu mesaj zaten yeniden üretiliyor.", "warning");
                if (regenBtn) {
                    regenBtn.disabled = false;
                    regenBtn.classList.remove("is-loading");
                    regenBtn.innerHTML = '<span class="material-symbols-rounded">refresh</span><span class="msg-action-label">Yeniden Dene</span>';
                }
                return;
            }
            if (!res.ok) {
                showSnackbar("Yeniden üretme başarısız oldu. Lütfen tekrar deneyin.", "error");
                if (regenBtn) {
                    regenBtn.disabled = false;
                    regenBtn.classList.remove("is-loading");
                    regenBtn.innerHTML = '<span class="material-symbols-rounded">refresh</span><span class="msg-action-label">Yeniden Dene</span>';
                }
                return;
            }

            await processRegenerateStream(res.body.getReader(), chatDiv);
        } catch (err) {
            console.error("Regenerate failed:", err);
            showSnackbar("Yeniden üretme sırasında bir hata oluştu.", "error");
            if (regenBtn) {
                regenBtn.disabled = false;
                regenBtn.classList.remove("is-loading");
                regenBtn.innerHTML = '<span class="material-symbols-rounded">refresh</span><span class="msg-action-label">Yeniden Dene</span>';
            }
        }
    }

    async function processRegenerateStream(reader, chatDiv) {
        const decoder = new TextDecoder();
        const messageTextEl = chatDiv.querySelector(".message-text");
        let fullAiText = "";

        while (true) {
            const { done, value } = await reader.read();
            if (done) break;

            const chunk = decoder.decode(value);
            const lines = chunk.split("\n");

            for (const line of lines) {
                if (!line.startsWith("data: ")) continue;
                const dataStr = line.substring(6);
                try {
                    const data = JSON.parse(dataStr);
                    if (data.error) {
                        if (messageTextEl) messageTextEl.innerText = "Hata: " + data.error;
                        return;
                    }
                    if (data.text) {
                        fullAiText += data.text;
                        const displayText = fullAiText
                            .replace(/```json[\s\S]*?```/g, "")
                            .replace(/```json[\s\S]*/g, "")
                            .trim();
                        if (messageTextEl) messageTextEl.innerHTML = formatMarkdown(displayText);
                        if (chatContainer) chatContainer.scrollTo(0, chatContainer.scrollHeight);
                    }
                    if (data.done) {
                        const finalText = data.text || fullAiText.replace(/```json[\s\S]*?```/g, "").trim();
                        if (messageTextEl) messageTextEl.innerHTML = formatMarkdown(finalText);

                        // Restore actions row
                        const oldActions = chatDiv.querySelector(".msg-actions");
                        if (oldActions) oldActions.remove();
                        attachAiMessageActions(chatDiv);

                        if (data.hasAction && data.actionData) {
                            if (!data.actionData.isExecuted) prefetchMatchSongs(data.actionData);
                            renderActionCard(data.actionData, chatDiv);
                            const moodTheme = extractMoodTheme(data.actionData);
                            if (moodTheme) applyMoodTheme(moodTheme);
                            if (data.actionData.isExecuted && data.actionData.spotifyUrl) {
                                document.dispatchEvent(new CustomEvent('playlistCreated'));
                            }
                        }
                    }
                } catch (e) {
                    console.debug("Partial JSON chunk skipped (regenerate)", e);
                }
            }
        }
    }

    async function handleShareClick(chatDiv) {
        if (typeof window.openMoodifyShareCard !== "function") {
            showSnackbar("Paylaşım modülü yükleniyor, bir saniye sonra tekrar deneyin.", "warning");
            return;
        }

        const shareBtn = chatDiv.querySelector(".msg-action.share");
        const shareBtnHtml = shareBtn?.innerHTML;
        if (shareBtn) {
            shareBtn.disabled = true;
            shareBtn.innerHTML = '<span class="spinner small"></span><span class="msg-action-label">Hazırlanıyor...</span>';
        }

        try {
            const payload = await collectSharePayload(chatDiv);
            window.openMoodifyShareCard(payload);
        } catch (e) {
            console.error("Share payload failed", e);
            showSnackbar("Paylaşım kartı hazırlanamadı.", "error");
        } finally {
            if (shareBtn) {
                shareBtn.disabled = false;
                shareBtn.innerHTML = shareBtnHtml;
            }
        }
    }

    function isActionAlreadySaved(actionData) {
        if (sessionPlaylist?.id || sessionPlaylist?.url) return true;
        if (!actionData) return false;
        const url = actionData.spotifyUrl || actionData.SpotifyUrl;
        const status = actionData.status || actionData.Status;
        const executed = actionData.isExecuted === true || actionData.IsExecuted === true;
        return !!url && (executed || status === 'Created');
    }

    function renderActionCard(actionData, parentDiv, options = {}) {
        if (!actionData) return;
        stashActionDataOnMessage(parentDiv, actionData);

        const pName = actionData.playlistName || actionData.PlaylistName || "Müzik Listesi";
        const songs = actionData.songs || actionData.Songs || [];
        const isAlreadySaved = isActionAlreadySaved(actionData);

        // Geçmiş sohbet yüklemesinde kayıtlı playlist kartını/chip'i tekrar gösterme
        if (options.historyLoad && isAlreadySaved) return;

        const actionCard = document.createElement("div");
        actionCard.className = "ai-action-card fade-in";

        if (isAlreadySaved) {
            const playlistId = (actionData.spotifyUrl || '').split('/').pop();
            actionCard.innerHTML = `
                <div class="action-card-container fade-in" style="text-align: center; width: 100%;">
                    <i class="fas fa-check-circle" style="color: #1DB954; font-size: 1.5rem; margin-bottom: 10px;"></i>
                    <p style="font-size: 0.8rem; margin-bottom: 10px; color: #b3b3b3;">Spotify'a Kaydedildi!</p>
                    ${window.MoodifyDemo ? window.MoodifyDemo.coverHtml(playlistId) : `<iframe style="border-radius:12px"
                        src="https://open.spotify.com/embed/playlist/${playlistId}?utm_source=generator&theme=0"
                        width="100%" height="152" frameBorder="0" allowfullscreen=""
                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture"
                        loading="lazy">
                    </iframe>`}
                    <div style="display: flex; flex-direction: column; gap: 8px; margin-top: 10px;">
                        <a href="${actionData.spotifyUrl}" target="_blank" class="btn-action primary" style="width: 100%; text-decoration: none; text-align: center;">
                            <i class="fab fa-spotify"></i> Playlisti Görüntüle
                        </a>
                        <button class="btn-action secondary continue-chat-btn" style="width: 100%;">Kapat</button>
                    </div>
                </div>
            `;
        } else {
            const songsPreviewHtml = songs.length > 0 ? `
                <div class="action-songs-preview">
                    ${songs.slice(0, 4).map(s => `
                        <div class="action-song-item">
                            <span class="material-symbols-rounded">music_note</span>
                            <span>${s}</span>
                        </div>`).join('')}
                    ${songs.length > 4 ? `<div class="action-songs-more">+${songs.length - 4} şarkı daha</div>` : ''}
                </div>` : '';

            actionCard.innerHTML = `
                <div class="playlist-info">
                    <i class="fab fa-spotify" style="color: #1DB954; font-size: 1.2rem;"></i>
                    <div style="display: flex; flex-direction: column;">
                        <span style="font-size: 0.75rem; color: #b3b3b3;">Harika bir önerim var!</span>
                        <span class="playlist-name">${pName}</span>
                    </div>
                </div>
                ${songsPreviewHtml}
                <div class="action-buttons-row">
                    <button class="btn-action primary spotify-prep-btn">
                        <img class="spotify-icon" src="/Content/images/spotify-icon-black.png" alt="">
                        Spotify'a Kaydet
                    </button>
                    <button class="btn-action secondary continue-chat-btn">
                        Sonra Kaydet
                    </button>
                </div>
            `;
        }

        const contentDiv = parentDiv.querySelector(".chat-content");
        if (contentDiv) contentDiv.appendChild(actionCard);

        actionCard.querySelector(".continue-chat-btn").addEventListener("click", () => {
            actionCard.style.opacity = "0";
            actionCard.style.transform = "translateY(10px)";
            setTimeout(() => actionCard.remove(), 300);
        });

        if (!isAlreadySaved) {
            actionCard.querySelector(".spotify-prep-btn").addEventListener("click", () => {
                showPlaylistPreparation(actionCard, actionData);
            });
        }
    }

    async function showPlaylistPreparation(cardContainer, actionData) {
        const addingToExisting = !!sessionPlaylist;
        const saveLabel = addingToExisting ? 'Playliste Ekle' : 'Oluştur ve Kaydet';

        const headerHtml = addingToExisting ? `
            <span style="display: block; margin-bottom: 6px; font-size: 0.75rem; color: #b3b3b3;">Şarkılar bu playliste eklenecek</span>
            <div class="session-playlist-badge">
                <i class="fab fa-spotify"></i>
                <span>${sessionPlaylist.name}</span>
            </div>
        ` : `
            <span style="display: block; margin-bottom: 8px; font-size: 0.8rem; color: #b3b3b3;">Liste İsmini Düzenle</span>
            <input type="text" id="prep-playlist-name" value="${actionData.playlistName || actionData.PlaylistName || 'Yeni Listem'}">
        `;

        cardContainer.innerHTML = `
            <div class="playlist-prep-container fade-in">
                <div class="prep-header">${headerHtml}</div>
                <div class="song-preview-list" id="prep-song-list">
                    <div style="text-align: center; padding: 20px;">
                        <div class="spinner" style="margin: 0 auto 10px;"></div>
                        <span style="font-size: 0.8rem; color: #b3b3b3;">Şarkılar Spotify ile eşleştiriliyor...</span>
                    </div>
                </div>
                <div class="action-buttons-row">
                    <button class="btn-action primary" id="final-save-btn" disabled>
                        <i class="fab fa-spotify"></i> ${saveLabel}
                    </button>
                    <button class="btn-action secondary" id="cancel-prep-btn">
                        İptal
                    </button>
                </div>
            </div>
        `;

        const songListContainer = document.getElementById("prep-song-list");
        const cancelBtn = document.getElementById("cancel-prep-btn");
        const finalSaveBtn = document.getElementById("final-save-btn");

        cancelBtn.onclick = () => {
            // Basitçe kartı kapat veya ilk haline döndür (Şimdilik kapatıyoruz)
            cardContainer.remove();
        };

        // Şarkıları eşleştir (cache varsa anında, yoksa fetch)
        try {
            const songs = actionData.songs || actionData.Songs || [];
            const draftId = actionData.draftId || actionData.DraftId;
            const cached = matchCache.get(draftId);

            let results;
            if (cached?.status === 'done' && cached.results) {
                results = cached.results;
            } else {
                if (cached?.status === 'pending' && cached.promise) {
                    results = await cached.promise;
                } else {
                    await prefetchMatchSongs(actionData);
                    results = await matchCache.get(draftId)?.promise;
                }
                if (!results) {
                    songListContainer.innerHTML = `<p style="color: #ff4d4d; font-size: 0.8rem; text-align: center;">Şarkı eşleştirme başarısız oldu.</p>`;
                    return;
                }
            }

            if (results.length > 0) {
                // Editable mirror — track removals + URI swaps (Phase 2.B)
                const editingTracks = results.map(r => ({
                    originalName: r.originalName,
                    uri:          r.uri || null,
                    found:        !!r.found,
                    displayName:  r.originalName,
                    artist:       null,
                    removed:      false
                }));

                renderPrepTrackList(songListContainer, editingTracks);

                finalSaveBtn.disabled = false;

                finalSaveBtn.onclick = async () => {
                    const newName = addingToExisting
                        ? null
                        : (document.getElementById("prep-playlist-name")?.value || null);

                    const matchedUris = editingTracks
                        .filter(t => !t.removed && t.found && t.uri)
                        .map(t => t.uri);

                    if (matchedUris.length === 0) {
                        showSnackbar("Kaydedilecek şarkı kalmadı.", "warning");
                        return;
                    }

                    finalSaveBtn.disabled = true;
                    finalSaveBtn.innerHTML = '<div class="spinner"></div> Oluşturuluyor...';

                    try {
                        const saveRes = await fetch('/api/spotify/save-playlist', {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify({
                                    draftId: actionData.draftId || actionData.DraftId,
                                    customName: newName,
                                    matchedUris: matchedUris
                                })
                        });
                        const saveResult = await saveRes.json();
                        const saveSuccess = saveResult.success === undefined ? saveResult.Success : saveResult.success;
                        const saveData = saveResult.data === undefined ? saveResult.Data : saveResult.data;
                        
                        if (saveSuccess) {
                            const spotifyUrl = saveData && saveData.spotifyUrl ? saveData.spotifyUrl : "";
                            const playlistId = spotifyUrl.split('/').pop() || "";

                            const successMsg = saveResult.message || saveResult.Message || "Çalma listeniz başarıyla oluşturuldu!";
                            showSnackbar(successMsg, "success");
                            document.dispatchEvent(new CustomEvent('playlistCreated'));

                            cardContainer.innerHTML = `
                                <div style="text-align: center; padding: 10px;" class="fade-in">
                                    <i class="fas fa-check-circle" style="color: #1DB954; font-size: 1.5rem; margin-bottom: 10px;"></i>
                                    <p style="font-size: 0.9rem; margin-bottom: 10px;">Liste Başarıyla Oluşturuldu!</p>
                                    ${window.MoodifyDemo ? window.MoodifyDemo.coverHtml(playlistId) : `<iframe style="border-radius:12px" 
                                        src="https://open.spotify.com/embed/playlist/${playlistId}?utm_source=generator&theme=0" 
                                        width="100%" height="152" frameBorder="0" allowfullscreen="" 
                                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture" 
                                        loading="lazy">
                                    </iframe>`}
                                    <div style="display: flex; flex-direction: column; gap: 8px;">
                                        <a href="${spotifyUrl}" target="_blank" class="btn-action primary" style="width: 100%; text-decoration: none; text-align: center;">
                                            <i class="fab fa-spotify"></i> Playlisti Görüntüle
                                        </a>
                                        <button class="btn-action secondary continue-chat-btn" style="width: 100%;">Sohbete Devam Et</button>
                                    </div>
                                </div>
                            `;
                            cardContainer.querySelector(".continue-chat-btn").onclick = () => cardContainer.remove();
                        } else {
                            const saveMsg = saveResult.message || saveResult.Message || (saveData && (saveData.message || saveData.Message)) || "Liste oluşturulamadı.";
                            showSnackbar(saveMsg, "error");
                            finalSaveBtn.disabled = false;
                            finalSaveBtn.innerHTML = '<i class="fab fa-spotify"></i> Tekrar Dene';
                        }
                    } catch (err) {
                        console.error("Error creating playlist:", err);
                        showSnackbar("Çalma listesi oluşturulurken bir hata oluştu. Lütfen tekrar deneyiniz.", "error");
                        finalSaveBtn.disabled = false;
                        finalSaveBtn.innerHTML = '<i class="fab fa-spotify"></i> Tekrar Dene';
                    }
                };

                // Otomatik kayıt kontrolü
                console.log("Checking auto_save. Value:", actionData.auto_save);
                if (actionData.auto_save === true || actionData.auto_save === "true") {
                    console.log("Auto-save triggered!");
                    
                    // UI'da bilgi verelim
                    const infoDiv = document.createElement("div");
                    infoDiv.style.cssText = "color: #1DB954; font-size: 0.8rem; text-align: center; margin-bottom: 8px; font-weight: bold;";
                    infoDiv.innerHTML = '<i class="fas fa-magic"></i> Komutun üzerine otomatik kaydediliyor...';
                    songListContainer.prepend(infoDiv);

                    setTimeout(() => {
                        finalSaveBtn.click();
                    }, 1500); 
                }
            } else {
                songListContainer.innerHTML = `<p style="color: #ff4d4d; font-size: 0.8rem; text-align: center;">Hiçbir şarkı eşleştirilemedi.</p>`;
                finalSaveBtn.disabled = true;
            }
        } catch (error) {
            console.error("Error in preparePlaylistCard matching", error);
            songListContainer.innerHTML = `<p style="color: #ff4d4d; font-size: 0.8rem; text-align: center;">Eşleştirme sırasında hata oluştu.</p>`;
        }
    }

    async function handleOutgoingChat() {
        if(!chatInput) return;
        const userText = chatInput.value.trim();
        if(!userText) return;

        // Immediately disable to prevent spam
        chatInput.value = "";
        chatInput.disabled = true;
        sendButton.disabled = true;
        sendButton.style.opacity = "0.5";
        sendButton.style.cursor = "not-allowed";
        
        chatInput.style.height = `55px`; 

        const outgoingChatDiv = renderMessage("user", userText);
        const defaultText = chatContainer.querySelector(".default-text");
        if(defaultText) defaultText.remove();

        chatContainer.appendChild(outgoingChatDiv);
        chatContainer.scrollTo(0, chatContainer.scrollHeight);

        // Disable input and button while sending
        sendButton.disabled = true;
        sendButton.style.opacity = "0.5";
        sendButton.style.cursor = "not-allowed";

        // Show typing animation before try so catch can also access it
        let typingDiv;
        try {
            typingDiv = showTypingAnimation();
        } catch(e) { /* DOM not ready edge case */ }

        try {
            let isNewChat = !currentChatId || currentChatId === "new-chat";
            const sessionId = isNewChat ? "00000000-0000-0000-0000-000000000000" : currentChatId;

            const response = await fetch('/api/chat/send', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    userId: authData.userId,
                    sessionId: sessionId,
                    content: userText
                })
            });

            if (!response.ok) throw new Error("Server error");

            // Handle Stream
            const reader = response.body.getReader();
            await processStream(reader, typingDiv, isNewChat);

        } catch (error) {
            console.error('Error sending chat:', error);
            if (typingDiv && typingDiv.parentElement) try { typingDiv.remove(); } catch (e) {}
        } finally {
            chatInput.disabled = false;
            sendButton.disabled = false;
            sendButton.style.opacity = "";
            sendButton.style.cursor = "";
            chatInput.focus();
        }
    };

    const chatTitleBar  = document.querySelector("#chat-title-bar");
    const chatTitleText = document.querySelector("#chat-title-text");

    function setChatTitle(title) {
        if (!chatTitleBar || !chatTitleText) return;
        if (title) {
            chatTitleText.textContent = title;
            chatTitleBar.style.display = "flex";
        } else {
            chatTitleBar.style.display = "none";
            chatTitleText.textContent = "";
        }
    }

    async function loadChatByUrl() {
        if (!chatContainer) return;
        const currentPath = globalThis.location.pathname;

        if (currentPath.includes('/chat/new-chat') || currentPath === '/chat' || currentPath === '/chat/') {
            currentChatId = "new-chat";
            sessionPlaylist = null;
            setChatTitle(null);
            applyMoodTheme('default');
            document.dispatchEvent(new CustomEvent('sessionChanged', { detail: { sessionId: null } }));
            chatContainer.innerHTML = `<div class="default-text">
                <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 64px;">graphic_eq</span>
                <h1>Moodify AI</h1>
                <p>Müzik modunu anlat, senin için en iyisini bulayım.<br> Ne dinlemek istersin?</p>
                <div id="moodBadgesContainer" class="mood-badges-container"></div>
            </div>`;
            renderMoodBadges();
        } else {
            const pathParts = currentPath.split('/');
            const sessionId = pathParts.at(-1);
            currentChatId = sessionId;

            // Show skeleton bubbles while messages load
            showMessageSkeletons(3);

            try {
                const response = await fetch(`/api/chat/messages?sessionId=${sessionId}`, {
                    headers: { 'Authorization': `Bearer ${authData.accessToken}` }
                });
                const result = await response.json();

                const success = result.success === undefined ? result.Success : result.success;
                const payload = result.data === undefined ? result.Data : result.data;

                if (success && payload) {
                    // API now returns { title, messages }
                    const title    = payload.title    || payload.Title    || null;
                    const messages = payload.messages || payload.Messages || (Array.isArray(payload) ? payload : []);

                    setChatTitle(title);
                    await fetchAndCacheSessionPlaylist(sessionId);
                    document.dispatchEvent(new CustomEvent('sessionChanged', { detail: { sessionId: sessionId } }));

                    // Clear skeletons before rendering real messages
                    chatContainer.innerHTML = "";

                    // Find the most recent AI mood_theme to restore the gradient
                    let lastTheme = null;
                    for (let i = messages.length - 1; i >= 0; i--) {
                        const ad = messages[i].actionData || messages[i].ActionData;
                        const t = extractMoodTheme(ad);
                        if (t) { lastTheme = t; break; }
                    }
                    applyMoodTheme(lastTheme || 'default');

                    messages.forEach((msg, index) => {
                        const mRole = msg.role || msg.Role;
                        const mText = msg.text || msg.Text;
                        const mId = msg.messageId || msg.MessageId;
                        const isActionable = msg.isActionable || msg.IsActionable;
                        const hasAction = msg.hasAction || msg.HasAction;
                        const actionData = msg.actionData || msg.ActionData;

                        if (mRole && mText) {
                            const msgDiv = renderMessage(mRole, mText, false, null, mId);
                            chatContainer.appendChild(msgDiv);

                            if (index === messages.length - 1 && isActionable && hasAction) {
                                renderActionCard(actionData, msgDiv, { historyLoad: true });
                                if (actionData && !isActionAlreadySaved(actionData)) {
                                    prefetchMatchSongs(actionData);
                                }
                            }
                        }
                    });
                    chatContainer.scrollTo(0, chatContainer.scrollHeight);
                } else {
                    // No data — clear skeletons
                    chatContainer.innerHTML = "";
                }
            } catch (error) {
                console.error("Error loading chat history:", error);
                chatContainer.innerHTML = "";
            }
        }
    }

    if (sidebarUsername && authData) {
        sidebarUsername.innerText = authData.username || "Kullanıcı";
    }



    async function processStream(reader, typingDiv, isNewChat) {
        const decoder = new TextDecoder();
        typingDiv.remove();

        const aiMsgDiv = renderMessage("assistant", "");
        chatContainer.appendChild(aiMsgDiv);
        const aiContentP = aiMsgDiv.querySelector(".message-text");
        let fullAiText = "";
        const wasNewChat = isNewChat;

        while (true) {
            const { done, value } = await reader.read();
            if (done) break;

            const chunk = decoder.decode(value);
            const lines = chunk.split("\n");

            for (const line of lines) {
                if (line.startsWith("data: ")) {
                    const dataStr = line.substring(6);
                    try {
                        const data = JSON.parse(dataStr);
                        if (data.error) {
                            aiContentP.innerText = "Hata: " + data.error;
                            return;
                        }

                        if (data.text) {
                            fullAiText += data.text;
                            let displayText = fullAiText
                                .replace(/```json[\s\S]*?```/g, "")
                                .replace(/```json[\s\S]*/g, "")
                                .trim();
                            aiContentP.innerHTML = formatMarkdown(displayText);
                            chatContainer.scrollTo(0, chatContainer.scrollHeight);
                        }

                        if (data.done) {
                            const finalText = data.text || fullAiText.replace(/```json[\s\S]*?```/g, "").trim();
                            aiContentP.innerHTML = formatMarkdown(finalText);

                            // Stash messageId so regenerate/share buttons can target this bubble
                            if (data.messageId) {
                                aiMsgDiv.dataset.messageId = data.messageId;
                            }
                            attachAiMessageActions(aiMsgDiv);

                            // Session ID arrives only on done — move URL / sidebar update here
                            if (data.sessionId && wasNewChat) {
                                currentChatId = data.sessionId;
                                globalThis.history.pushState({}, "", `/chat/${data.sessionId}`);
                                loadSessions();
                                document.dispatchEvent(new CustomEvent('sessionChanged', { detail: { sessionId: data.sessionId } }));
                            } else if (wasNewChat) {
                                setTimeout(() => loadSessions(), 500);
                            }

                            if (data.hasAction && data.actionData) {
                                if (!data.actionData.isExecuted) {
                                    prefetchMatchSongs(data.actionData);
                                }
                                renderActionCard(data.actionData, aiMsgDiv);
                                chatContainer.scrollTo(0, chatContainer.scrollHeight);

                                // Apply dynamic mood theme if AI provided one
                                const moodTheme = extractMoodTheme(data.actionData);
                                if (moodTheme) applyMoodTheme(moodTheme);

                                if (data.actionData.isExecuted && data.actionData.spotifyUrl) {
                                    document.dispatchEvent(new CustomEvent('playlistCreated'));
                                }
                            }
                        }
                    } catch (e) {
                        console.debug("Partial JSON chunk skipped", e);
                    }
                }
            }
        }
    }

    loadChatByUrl();
});
