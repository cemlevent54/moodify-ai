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

    globalThis.addEventListener('popstate', () => {
        loadChatByUrl();
    });

    async function loadSessions() {
        console.log("Loading sessions...");
        if (!sidebarChatList) {
            console.error("Sidebar list element (#sidebar-chat-list) NOT found!");
            return;
        }
        
        try {
            const response = await fetch('/api/chat/sessions', {
                method: 'GET',
                headers: {
                    'Authorization': `Bearer ${authData.accessToken}`
                }
            });
            const result = await response.json();
            console.log("Sessions API Result:", result);
            
            // Handle both PascalCase and camelCase for safety
            const success = result.success === undefined ? result.Success : result.success;
            const data = result.data === undefined ? result.Data : result.data;

            if (success && data) {
                console.log(`Found ${data.length} sessions.`);
                sidebarChatList.innerHTML = "";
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
            } else {
                console.warn("API was successful but Success/success is false or Data/data is missing.");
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

    function renderMessage(role, text, hasAction = false, actionData = null) {
        const formattedText = text.replaceAll('\n', '<br>');
        const avatar = role === "user" ? "/Content/images/user-avatar.png" : "/Content/images/ai-avatar.png";
        const avatarAlt = role === "user" ? "user" : "ai";
        const avatarFallback = role === "user" ? "User&background=1db954" : "AI&background=282828";

        const html = `<div class="chat-content">
                        <div class="chat-details">
                            <img src="${avatar}" alt="${avatarAlt}" onerror="this.src='https://ui-avatars.com/api/?name=${avatarFallback}&color=fff'">
                            <p>${formattedText}</p>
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

        const actionCard = document.createElement("div");
        actionCard.className = "ai-action-card fade-in";
        // Eğer backend zaten kaydettiyse direkt player'ı göster
        if (actionData.isExecuted && actionData.spotifyUrl) {
            const playlistId = actionData.spotifyUrl.split('/').pop();
            actionCard.innerHTML = `
                <div class="action-card-container fade-in" style="text-align: center; width: 100%;">
                    <i class="fas fa-check-circle" style="color: #1DB954; font-size: 1.5rem; margin-bottom: 10px;"></i>
                    <p style="font-size: 0.8rem; margin-bottom: 10px; color: #b3b3b3;">Spotify'a Otomatik Kaydedildi!</p>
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
                        <button class="btn-action secondary continue-chat-btn" style="width: 100%;">Sohbete Devam Et</button>
                    </div>
                </div>
            `;
        } else {
            actionCard.innerHTML = `
                <div class="playlist-info">
                    <i class="fab fa-spotify" style="color: #1DB954; font-size: 1.2rem;"></i>
                    <div style="display: flex; flex-direction: column;">
                        <span style="font-size: 0.75rem; color: #b3b3b3;">Harika bir önerim var!</span>
                        <span class="playlist-name">${pName}</span>
                    </div>
                </div>
                <div class="action-buttons-row">
                    <button class="btn-action primary spotify-prep-btn">
                        <span class="material-symbols-rounded">library_add</span>
                        Spotify'a Kaydet
                    </button>
                    <button class="btn-action secondary continue-chat-btn">
                        Devam Et
                    </button>
                </div>
            `;
        }
        
        const contentDiv = parentDiv.querySelector(".chat-content");
        if (contentDiv) contentDiv.appendChild(actionCard);

        // Devam et butonu kartı kapatır
        actionCard.querySelector(".continue-chat-btn").addEventListener("click", () => {
            actionCard.style.opacity = "0";
            actionCard.style.transform = "translateY(10px)";
            setTimeout(() => actionCard.remove(), 300);
        });

        // Spotify'a kaydet hazırlık ekranını açar
        actionCard.querySelector(".spotify-prep-btn").addEventListener("click", () => {
            showPlaylistPreparation(actionCard, actionData);
        });
    }

    async function showPlaylistPreparation(cardContainer, actionData) {
        // Kartın içeriğini temizle ve hazırlık ekranını koy
        cardContainer.innerHTML = `
            <div class="playlist-prep-container fade-in">
                <div class="prep-header">
                    <span style="display: block; margin-bottom: 8px; font-size: 0.8rem; color: #b3b3b3;">Liste İsmini Düzenle</span>
                    <input type="text" id="prep-playlist-name" value="${actionData.playlistName || actionData.PlaylistName || "Yeni Listem"}">
                </div>
                <div class="song-preview-list" id="prep-song-list">
                    <div style="text-align: center; padding: 20px;">
                        <div class="spinner" style="margin: 0 auto 10px;"></div>
                        <span style="font-size: 0.8rem; color: #b3b3b3;">Şarkılar Spotify ile eşleştiriliyor...</span>
                    </div>
                </div>
                <div class="action-buttons-row">
                    <button class="btn-action primary" id="final-save-btn" disabled>
                        <i class="fab fa-spotify"></i> Oluştur ve Kaydet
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

        // Şarkıları eşleştir
        try {
            const songs = actionData.songs || actionData.Songs || [];
            const response = await fetch('/api/spotify/match-songs', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ songs: songs })
            });
            const matchedData = await response.json();

            if (matchedData.success) {
                songListContainer.innerHTML = "";
                matchedData.results.forEach(song => {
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
                    const newName = document.getElementById("prep-playlist-name").value;
                    finalSaveBtn.disabled = true;
                    finalSaveBtn.innerHTML = '<div class="spinner"></div> Oluşturuluyor...';
                    
                    const saveRes = await fetch('/api/spotify/save-playlist', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/json' },
                        body: JSON.stringify({
                            draftId: actionData.draftId || actionData.DraftId,
                            customName: newName,
                            matchedUris: matchedData.results.filter(r => r.found).map(r => r.uri)
                        })
                    });
                    const saveResult = await saveRes.json();
                    
                    if (saveResult.success) {
                        const playlistId = saveResult.data.spotifyUrl.split('/').pop();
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
                                    <a href="${saveResult.data.spotifyUrl}" target="_blank" class="btn-action primary" style="width: 100%; text-decoration: none; text-align: center;">
                                        <i class="fab fa-spotify"></i> Playlisti Görüntüle
                                    </a>
                                    <button class="btn-action secondary continue-chat-btn" style="width: 100%;">Sohbete Devam Et</button>
                                </div>
                            </div>
                        `;
                        cardContainer.querySelector(".continue-chat-btn").onclick = () => cardContainer.remove();
                    } else {
                        alert("Hata: " + (saveResult.message || "Liste oluşturulamadı."));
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
            }
        } catch (error) {
            _logger.error("Error in preparePlaylistCard matching", error);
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

        // Show empty incoming message for streaming
        const typingDiv = showTypingAnimation();
        let aiMsgDiv = null;
        let aiContentP = null;
        let fullAiText = "";

        try {
            const isNewChat = !currentChatId || currentChatId === "new-chat";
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
            const decoder = new TextDecoder();
            
            typingDiv.remove();
            
            // Create actual message element
            aiMsgDiv = renderMessage("assistant", "");
            chatContainer.appendChild(aiMsgDiv);
            aiContentP = aiMsgDiv.querySelector("p");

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
                                typingDiv.remove();
                                const errorDiv = renderMessage("assistant", "Hata: " + data.error);
                                chatContainer.appendChild(errorDiv);
                                return; // Stop processing
                            }

                            if (data.text) {
                                fullAiText += data.text;
                                
                                // Clean JSON from display
                                let displayText = fullAiText.replace(/```json[\s\S]*?```/g, "").trim();
                                aiContentP.innerHTML = displayText.replaceAll('\n', '<br>');
                                
                                chatContainer.scrollTo(0, chatContainer.scrollHeight);
                            }

                            if (data.sessionId && isNewChat) {
                                currentChatId = data.sessionId;
                                isNewChat = false; // Prevents multiple re-loads
                                globalThis.history.pushState({}, "", `/chat/${data.sessionId}`);
                                loadSessions(); // Refresh sidebar with new title
                            }

                            if (data.done) {
                                if (data.text) {
                                    aiContentP.innerHTML = data.text.replaceAll('\n', '<br>');
                                }
                                if (data.hasAction && data.actionData) {
                                    renderActionCard(data.actionData, aiMsgDiv);
                                    chatContainer.scrollTo(0, chatContainer.scrollHeight);
                                }
                            }
                        } catch (e) { /* Ignore partial JSON */ }
                    }
                }
            }
        } catch (error) {
            if (typingDiv) typingDiv.remove();
            console.error("Chat Error:", error);
            const errorDiv = renderMessage("assistant", "Bağlantı sırasında bir hata oluştu.");
            chatContainer.appendChild(errorDiv);
        } finally {
            // Re-enable input and button
            chatInput.disabled = false;
            sendButton.disabled = false;
            sendButton.style.opacity = "1";
            sendButton.style.cursor = "pointer";
            chatInput.focus();
        }
    }

    function showTypingAnimation() {
        const html = `<div class="chat-content">
                        <div class="chat-details">
                            <img src="/Content/images/ai-avatar.png" alt="ai" onerror="this.src='https://ui-avatars.com/api/?name=AI&background=282828&color=fff'">
                            <div class="typing-animation">
                                <div class="typing-dot"></div>
                                <div class="typing-dot"></div>
                                <div class="typing-dot"></div>
                            </div>
                        </div>
                    </div>`;
        const incomingChatDiv = createChatElement(html, "incoming");
        chatContainer.appendChild(incomingChatDiv);
        chatContainer.scrollTo(0, chatContainer.scrollHeight);
        return incomingChatDiv;
    }

    // Expose to global for onclick
    globalThis.executeSpotifyAction = async (draftId, btn) => {
        btn.disabled = true;
        const originalContent = btn.innerHTML;
        btn.innerHTML = `<div class="spinner"></div> Oluşturuluyor...`;

        try {
            const response = await fetch('/api/chat/execute-action', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    userId: authData.userId,
                    draftId: draftId
                })
            });

            const result = await response.json();
            if (result.success) {
                // Success: Show Spotify Embed
                const playlistId = result.data.spotifyUrl.split('/').pop();
                const parent = btn.parentElement;
                parent.innerHTML = `
                    <iframe style="border-radius:12px" 
                        src="https://open.spotify.com/embed/playlist/${playlistId}?utm_source=generator&theme=0" 
                        width="100%" height="152" frameBorder="0" allowfullscreen="" 
                        allow="autoplay; clipboard-write; encrypted-media; fullscreen; picture-in-picture" 
                        loading="lazy">
                    </iframe>`;
            } else {
                alert("Hata: " + result.message);
                btn.disabled = false;
                btn.innerHTML = originalContent;
            }
        } catch (error) {
            console.error("Action Error:", error);
            btn.disabled = false;
            btn.innerHTML = originalContent;
        }
    };

    async function loadChatByUrl() {
        if (!chatContainer) return;
        const currentPath = globalThis.location.pathname;
        chatContainer.innerHTML = ""; 

        if (currentPath.includes('/chat/new-chat') || currentPath === '/chat' || currentPath === '/chat/') {
            currentChatId = "new-chat";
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
                
                // Handle both cases
                const success = result.success === undefined ? result.Success : result.success;
                const data = result.data === undefined ? result.Data : result.data;

                if (success && data) {
                    data.forEach((msg, index) => {
                        const mRole = msg.role || msg.Role;
                        const mText = msg.text || msg.Text;
                        const isActionable = msg.isActionable || msg.IsActionable;
                        const hasAction = msg.hasAction || msg.HasAction;
                        const actionData = msg.actionData || msg.ActionData;

                        if (mRole && mText) {
                            const msgDiv = renderMessage(mRole, mText);
                            chatContainer.appendChild(msgDiv);

                            // Auto-show action card for last message if pending
                            if (index === data.length - 1 && isActionable && hasAction) {
                                renderActionCard(actionData, msgDiv);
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

    loadChatByUrl();
});
