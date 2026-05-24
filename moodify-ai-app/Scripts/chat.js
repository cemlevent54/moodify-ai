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
    const sidebarChatList = document.querySelector("#sidebar-chat-list");
    const newChatBtn = document.querySelector("#new-chat-btn");
    const logoutBtn = document.querySelector("#logout-btn");
    const sidebarUsername = document.querySelector("#sidebar-username");
    
    let currentChatId = null;
    let sessionPlaylist = null; // { name, url, id } — session's Spotify playlist if one exists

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
    }

    if (newChatBtn) {
        newChatBtn.addEventListener("click", (e) => {
            e.preventDefault();
            globalThis.history.pushState({}, "", "/chat/new-chat");
            loadChatByUrl();
        });
    }

    if (sidebarChatList) {
        sidebarChatList.addEventListener("click", (e) => {
            const link = e.target.closest('.history-link');
            if (link) {
                e.preventDefault();
                globalThis.history.pushState({}, "", link.getAttribute('href'));
                loadChatByUrl();
            }
        });
    }

    if (sidebarUsername && authData.user) {
        sidebarUsername.textContent = authData.user.username;
    }

    loadSessions();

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
                const li = document.createElement("li");
                li.innerHTML = `
                    <a href="/chat/${sId}" class="history-link ${currentChatId === sId ? 'active' : ''}">
                        <span class="material-symbols-rounded">chat_bubble</span>
                        <span class="chat-title">${sTitle}</span>
                    </a>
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

    function renderMessage(role, text, hasAction = false, actionData = null) {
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
        
        if (hasAction && actionData) {
            renderActionCard(actionData, chatDiv);
        }

        return chatDiv;
    }

    function renderActionCard(actionData, parentDiv) {
        if (!actionData) return;

        const pName = actionData.playlistName || actionData.PlaylistName || "Müzik Listesi";
        const songs = actionData.songs || actionData.Songs || [];
        const isAlreadySaved = (actionData.isExecuted && actionData.spotifyUrl) ||
                               (actionData.status === 'Created' && actionData.spotifyUrl);

        const actionCard = document.createElement("div");
        actionCard.className = "ai-action-card fade-in";

        if (isAlreadySaved) {
            const playlistId = (actionData.spotifyUrl || '').split('/').pop();
            actionCard.innerHTML = `
                <div class="action-card-container fade-in" style="text-align: center; width: 100%;">
                    <i class="fas fa-check-circle" style="color: #1DB954; font-size: 1.5rem; margin-bottom: 10px;"></i>
                    <p style="font-size: 0.8rem; margin-bottom: 10px; color: #b3b3b3;">Spotify'a Kaydedildi!</p>
                    <iframe style="border-radius:12px"
                        src="https://open.spotify.com/embed/playlist/${playlistId}?utm_source=generator&theme=0"
                        width="100%" height="152" frameBorder="0" allowfullscreen=""
                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture"
                        loading="lazy">
                    </iframe>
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
                        <span class="material-symbols-rounded">library_add</span>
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
                songListContainer.innerHTML = "";
                results.forEach(song => {
                    const item = document.createElement("div");
                    item.className = "song-preview-item";
                    item.innerHTML = `
                        <span>${song.originalName}</span>
                        <span class="status ${song.found ? 'found' : 'not-found'}">
                            ${song.found ? 'Eşleşti' : 'Bulunamadı'}
                        </span>
                    `;
                    songListContainer.appendChild(item);
                });
                finalSaveBtn.disabled = false;
                
                finalSaveBtn.onclick = async () => {
                    const newName = addingToExisting
                        ? null
                        : (document.getElementById("prep-playlist-name")?.value || null);
                    finalSaveBtn.disabled = true;
                    finalSaveBtn.innerHTML = '<div class="spinner"></div> Oluşturuluyor...';
                    
                    try {
                        const saveRes = await fetch('/api/spotify/save-playlist', {
                            method: 'POST',
                            headers: { 'Content-Type': 'application/json' },
                            body: JSON.stringify({
                                    draftId: actionData.draftId || actionData.DraftId,
                                    customName: newName,
                                    matchedUris: results.filter(r => r.found).map(r => r.uri)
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
                                    <iframe style="border-radius:12px" 
                                        src="https://open.spotify.com/embed/playlist/${playlistId}?utm_source=generator&theme=0" 
                                        width="100%" height="152" frameBorder="0" allowfullscreen="" 
                                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture" 
                                        loading="lazy">
                                    </iframe>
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
        chatContainer.innerHTML = "";

        if (currentPath.includes('/chat/new-chat') || currentPath === '/chat' || currentPath === '/chat/') {
            currentChatId = "new-chat";
            sessionPlaylist = null;
            setChatTitle(null);
            document.dispatchEvent(new CustomEvent('sessionChanged', { detail: { sessionId: null } }));
            chatContainer.innerHTML = `<div class="default-text">
                <h1>Moodify AI</h1>
                <p>Müzik modunu anlat, senin için en iyisini bulayım.<br> Ne dinlemek istersin?</p>
            </div>`;
        } else {
            const pathParts = currentPath.split('/');
            const sessionId = pathParts.at(-1);
            currentChatId = sessionId;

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
                    document.dispatchEvent(new CustomEvent('sessionChanged', { detail: { sessionId: sessionId } }));
                    fetchAndCacheSessionPlaylist(sessionId);

                    messages.forEach((msg, index) => {
                        const mRole = msg.role || msg.Role;
                        const mText = msg.text || msg.Text;
                        const isActionable = msg.isActionable || msg.IsActionable;
                        const hasAction = msg.hasAction || msg.HasAction;
                        const actionData = msg.actionData || msg.ActionData;

                        if (mRole && mText) {
                            const msgDiv = renderMessage(mRole, mText);
                            chatContainer.appendChild(msgDiv);

                            // Auto-show action card for last message if pending
                            if (index === messages.length - 1 && isActionable && hasAction) {
                                renderActionCard(actionData, msgDiv);
                                if (actionData && actionData.status !== 'Created') {
                                    prefetchMatchSongs(actionData);
                                }
                            }
                        }
                    });
                    chatContainer.scrollTo(0, chatContainer.scrollHeight);
                }
            } catch (error) {
                console.error("Error loading chat history:", error);
            }
        }
    }

    if (sidebarUsername && authData) {
        sidebarUsername.innerText = authData.username || "Kullanıcı";
    }

    if (logoutBtn) {
        logoutBtn.addEventListener("click", () => {
            const userId = authData ? authData.userId : null;
            fetch('/api/auth/logout', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ userId: userId })
            }).finally(() => {
                localStorage.removeItem("moodify_auth");
                globalThis.location.href = "/login";
            });
        });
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
