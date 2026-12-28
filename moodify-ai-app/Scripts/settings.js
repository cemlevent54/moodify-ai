document.addEventListener("DOMContentLoaded", () => {
    const authDataStr = localStorage.getItem("moodify_auth");
    if (!authDataStr) {
        window.location.href = "/Pages/Auth/Login.aspx";
        return;
    }
    const authData = JSON.parse(authDataStr);
    const token = authData.accessToken || authData.AccessToken;

    const avatarImg = document.getElementById("spotify-avatar");
    const usernameLbl = document.getElementById("spotify-username");
    const badgeContainer = document.getElementById("spotify-badge-container");
    const warningContainer = document.getElementById("spotify-reauth-warning-container");
    const connectBtn = document.getElementById("btn-connect-spotify");
    const btnText = document.getElementById("btn-spotify-text");

    // Checkboxes
    const chkPlaylists = document.getElementById("chk-scope-playlists");
    const chkPlayer = document.getElementById("chk-scope-player");
    const chkCover = document.getElementById("chk-scope-cover");
    const chkLibrary = document.getElementById("chk-scope-library");

    // Fetch and load Spotify Status
    async function loadSpotifyStatus() {
        try {
            const res = await fetch("/api/spotify/status", {
                headers: { "Authorization": `Bearer ${token}` }
            });
            if (res.status === 401) {
                localStorage.removeItem("moodify_auth");
                window.location.href = "/Pages/Auth/Login.aspx";
                return;
            }
            if (!res.ok) {
                usernameLbl.textContent = "Bağlantı kontrolü başarısız.";
                return;
            }

            const result = await res.json();
            const data = result.data === undefined ? result.Data : result.data;
            if (!data) return;

            const isConnected = data.isConnected ?? data.IsConnected;
            const displayName = data.spotifyDisplayName || data.SpotifyDisplayName;
            const avatarUrl   = data.spotifyAvatarUrl   || data.SpotifyAvatarUrl;
            const username    = data.spotifyUsername    || data.SpotifyUsername;
            const needsReauth = data.needsReauthorization || data.NeedsReauthorization || false;
            const currentScopes = data.spotifyScopes || data.SpotifyScopes || "";

            if (isConnected) {
                // Populate profile
                const demoSuffix = document.documentElement.dataset.demoMode ? " (demo)" : "";
                usernameLbl.textContent = (displayName || username || "Bağlı Hesap") + demoSuffix;
                if (avatarUrl) {
                    avatarImg.src = avatarUrl;
                    avatarImg.style.display = "block";
                } else {
                    avatarImg.style.display = "none";
                }

                // Render Badge
                badgeContainer.innerHTML = `<span class="status-badge status-connected">Bağlı</span>`;

                // Render Warning if reauth needed
                if (needsReauth) {
                    badgeContainer.innerHTML += `<span class="status-badge" style="background: rgba(255, 180, 0, 0.15); border: 1px solid rgba(255, 180, 0, 0.3); color: #ffb400; margin-left: 8px; font-weight: 600; padding: 4px 10px; border-radius: 4px;">İzinler Güncel Değil</span>`;
                    warningContainer.innerHTML = `
                        <p class="reauth-warning-text" style="margin: 15px 0 0 0; color: #ffb400; font-size: 0.85rem; display: flex; align-items: center; gap: 6px;">
                            <span class="material-symbols-rounded" style="font-size: 16px;">warning</span>
                            Uygulama içi oynatma ve kapak resmi yükleme gibi yeni özellikleri etkinleştirmek için izinlerinizi güncellemeniz gerekmektedir.
                        </p>
                    `;
                    btnText.textContent = "Spotify İzinlerini Güncelle";
                } else {
                    warningContainer.innerHTML = "";
                    btnText.textContent = "Hesabı Güncelle / Yeniden Bağla";
                }

                // Pre-populate checkboxes based on actual scopes
                if (currentScopes) {
                    chkPlaylists.checked = currentScopes.includes("playlist-modify-public") || currentScopes.includes("playlist-modify-private");
                    chkPlayer.checked = currentScopes.includes("streaming");
                    chkCover.checked = currentScopes.includes("ugc-image-upload");
                    chkLibrary.checked = currentScopes.includes("user-library-read");
                }
            } else {
                // Disconnected state
                avatarImg.style.display = "none";
                usernameLbl.textContent = "Henüz bağlanmadı.";
                badgeContainer.innerHTML = `<span class="status-badge status-disconnected">Bağlı Değil</span>`;
                warningContainer.innerHTML = "";
                btnText.textContent = "Spotify ile Bağlan";

                // Defaults for new users
                chkPlaylists.checked = true;
                chkPlayer.checked = true;
                chkCover.checked = true;
                chkLibrary.checked = false;
            }
        } catch (e) {
            console.error("Spotify status fetch failed", e);
            usernameLbl.textContent = "Bağlantı durumu yüklenemedi.";
        }
    }

    // Handle Custom Auth redirection via POST API
    async function handleSpotifyConnect() {
        // Collect checked features
        const features = [];
        if (chkPlaylists.checked) features.push("playlists");
        if (chkPlayer.checked) features.push("player");
        if (chkCover.checked) features.push("cover");
        if (chkLibrary.checked) features.push("library");

        btnText.textContent = "Yönlendiriliyor...";
        connectBtn.disabled = true;

        try {
            const res = await fetch("/api/spotify/authorize", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "Authorization": `Bearer ${token}`
                },
                body: JSON.stringify({ features })
            });

            if (!res.ok) {
                throw new Error(`Authorize call failed: ${res.status}`);
            }

            const result = await res.json();
            const data = result.data === undefined ? result.Data : result.data;
            if (data && data.url) {
                window.location.href = data.url;
            } else {
                throw new Error("Redirect URL not found in API response");
            }
        } catch (err) {
            console.error("Redirection build failed", err);
            alert("Spotify bağlantısı başlatılamadı. Lütfen sayfayı yenileyip tekrar deneyin.");
            btnText.textContent = "Spotify ile Bağlan";
            connectBtn.disabled = false;
        }
    }

    connectBtn.addEventListener("click", handleSpotifyConnect);

    // Initial load
    loadSpotifyStatus();
});
