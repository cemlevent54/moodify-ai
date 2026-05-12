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
        // Geçersiz veya süresi dolmuş token -> Giriş sayfasına postala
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

    // --- MOCK DATABASE ---
    const mockDatabase = {
        "12345": [
            { role: "user", text: "Bana 80'ler rock listesi önerir misin?" },
            { role: "ai", text: "Harika bir seçim! 80'ler rock müziği enerjisiyle efsanedir. İşte sana özel bazı öneriler:\n\n1. AC/DC - Back In Black\n2. Guns N' Roses - Sweet Child O' Mine\n3. Bon Jovi - Livin' On A Prayer\n4. Queen - Another One Bites the Dust\n\nBu şarkılardan oluşan bir Spotify çalma listesi oluşturmamı ister misin?" }
        ],
        "67890": [
            { role: "user", text: "Çalışırken dinlemek için sakin bir şeyler arıyorum." },
            { role: "ai", text: "Odaklanmana yardımcı olacak sakin ve sözsüz parçalar harika olabilir. Lo-Fi Hip Hop veya Ambient müzikler dinlemeyi deneyebilirsin." },
            { role: "user", text: "Lo-Fi güzel olabilir." },
            { role: "ai", text: "Mükemmel! Lo-Fi müzikler, tekrar eden ritimleri ve yumuşak sesleriyle zihni yormadan arka planda akar. Arka planda çalması için harika bir Lo-Fi odaklanma listesi ayarlıyorum..." }
        ]
    };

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

    // New Chat Button Click (SPA Routing)
    if (newChatBtn) {
        newChatBtn.addEventListener("click", (e) => {
            e.preventDefault();
            globalThis.history.pushState({}, "", "/chat/new-chat");
            loadChatByUrl();
        });
    }

    // History Item Click (SPA Routing)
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

    // Handle browser back/forward buttons
    globalThis.addEventListener('popstate', () => {
        loadChatByUrl();
    });

    // --- FUNCTIONS ---
    function createChatElement(content, className) {
        const chatDiv = document.createElement("div");
        chatDiv.classList.add("chat", className);
        chatDiv.innerHTML = content;
        return chatDiv;
    }

    function renderMessage(role, text) {
        // Replace newlines with <br> for HTML rendering
        const formattedText = text.replaceAll('\n', '<br>');

        if (role === "user") {
            const html = `<div class="chat-content">
                            <div class="chat-details">
                                <p>${formattedText}</p>
                                <img src="/Content/images/user-avatar.png" alt="user" onerror="this.src='https://ui-avatars.com/api/?name=User&background=1db954&color=fff'">
                            </div>
                        </div>`;
            return createChatElement(html, "outgoing");
        } else {
            const html = `<div class="chat-content">
                            <div class="chat-details">
                                <img src="/Content/images/ai-avatar.png" alt="ai" onerror="this.src='https://ui-avatars.com/api/?name=AI&background=282828&color=fff'">
                                <p>${formattedText}</p>
                            </div>
                        </div>`;
            return createChatElement(html, "incoming");
        }
    }

    function simulateStreamingResponse(incomingChatDiv) {
        const pElement = document.createElement("p");
        
        const typingAnim = incomingChatDiv.querySelector(".typing-animation");
        if(typingAnim) {
            typingAnim.remove();
        }
        
        incomingChatDiv.querySelector(".chat-details").appendChild(pElement);

        const mockResponse = "Harika! Dinleme geçmişin ve modun dikkate alınarak sana özel yepyeni bir liste hazırlıyorum. Başka eklemek istediğin bir tür var mı?";
        let index = 0;

        const interval = setInterval(() => {
            if (index < mockResponse.length) {
                pElement.textContent += mockResponse.charAt(index);
                index++;
                chatContainer.scrollTo(0, chatContainer.scrollHeight);
            } else {
                clearInterval(interval);
                // Save to mock DB
                if (currentChatId && mockDatabase[currentChatId]) {
                    mockDatabase[currentChatId].push({ role: "ai", text: mockResponse });
                }
            }
        }, 30);
    }

    function showTypingAnimation() {
        const html = `<div class="chat-content">
                        <div class="chat-details">
                            <img src="/Content/images/ai-avatar.png" alt="ai" onerror="this.src='https://ui-avatars.com/api/?name=AI&background=282828&color=fff'">
                            <div class="typing-animation">
                                <div class="typing-dot" style="--delay: 0.2s"></div>
                                <div class="typing-dot" style="--delay: 0.3s"></div>
                                <div class="typing-dot" style="--delay: 0.4s"></div>
                            </div>
                        </div>
                    </div>`;
        const incomingChatDiv = createChatElement(html, "incoming");
        chatContainer.appendChild(incomingChatDiv);
        chatContainer.scrollTo(0, chatContainer.scrollHeight);
        
        setTimeout(() => {
            simulateStreamingResponse(incomingChatDiv);
        }, 1500);
    }

    function handleOutgoingChat() {
        if(!chatInput) return;
        const userText = chatInput.value.trim();
        if(!userText) return;

        chatInput.value = "";
        chatInput.style.height = `55px`; 

        // IF NEW CHAT -> Create ID, append to sidebar, update URL
        if (!currentChatId || currentChatId === "new-chat") {
            const newId = Date.now().toString();
            currentChatId = newId;
            mockDatabase[newId] = [];
            
            // Add to sidebar dynamically
            const li = document.createElement("li");
            const shortTitle = userText.length > 20 ? userText.substring(0, 20) + "..." : userText;
            li.innerHTML = `<a href="/chat/${newId}" class="history-link" data-id="${newId}"><span class="material-symbols-rounded">chat_bubble</span> ${shortTitle}</a>`;
            if(sidebarChatList) sidebarChatList.prepend(li);
            
            // Update URL without reloading
            globalThis.history.pushState({}, "", `/chat/${newId}`);
        }

        // Save to DB
        mockDatabase[currentChatId].push({ role: "user", text: userText });

        const outgoingChatDiv = renderMessage("user", userText);
        
        const defaultText = chatContainer.querySelector(".default-text");
        if(defaultText) defaultText.remove();

        chatContainer.appendChild(outgoingChatDiv);
        chatContainer.scrollTo(0, chatContainer.scrollHeight);
        
        setTimeout(showTypingAnimation, 500);
    }

    // --- MOCK ROUTING / LOADING LOGIC ---
    function loadChatByUrl() {
        if (!chatContainer) return;
        
        const currentPath = globalThis.location.pathname;
        chatContainer.innerHTML = ""; // clear current chat

        if (currentPath.includes('/chat/new-chat') || currentPath === '/chat' || currentPath === '/chat/') {
            currentChatId = "new-chat";
            chatContainer.innerHTML = `<div class="default-text">
                <h1>Moodify AI</h1>
                <p>Yeni bir sohbete başladınız.<br> Ne dinlemek istersiniz?</p>
            </div>`;
        } else {
            const match = new RegExp(/\/chat\/(\d+)/).exec(currentPath);
            if (match) {
                const chatId = match[1];
                currentChatId = chatId;
                
                const history = mockDatabase[chatId];
                if (history && history.length > 0) {
                    history.forEach(msg => {
                        chatContainer.appendChild(renderMessage(msg.role, msg.text));
                    });
                    chatContainer.scrollTo(0, chatContainer.scrollHeight);
                } else {
                    chatContainer.innerHTML = `<div class="default-text">
                        <h1>Moodify AI</h1>
                        <p>Geçmiş sohbete bakıyorsunuz.<br> (Bu sohbet henüz boş)</p>
                    </div>`;
                }
            }
        }
    }

    // --- LOGOUT LOGIC ---
    if (sidebarUsername && authData) {
        sidebarUsername.innerText = authData.username || "Kullanıcı";
    }

    if (logoutBtn) {
        logoutBtn.addEventListener("click", () => {
            const userId = authData ? authData.userId : null;
            
            // Call logout API
            fetch('/api/auth/logout', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ userId: userId })
            }).finally(() => {
                // Temizlik yap ve yönlendir
                localStorage.removeItem("moodify_auth");
                globalThis.location.href = "/login";
            });
        });
    }

    // INITIAL LOAD
    loadChatByUrl();
});
