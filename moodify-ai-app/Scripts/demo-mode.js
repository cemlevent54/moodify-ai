// Demo mode only: the server adds this file to the page when DEMO_MODE=true (Infrastructure/DemoMode.cs).
// It replaces the three things in the browser that need Spotify: the Web Playback SDK, the embedded
// playlist and links to open.spotify.com. It loads before the page scripts.
(function () {
    "use strict";

    const TICK_MS = 250;

    // --- Player: same interface as Spotify.Player, without sound ---

    const trackByUri = new Map(); // filled from /api/spotify/playlist-tracks
    let activePlayer = null;

    class DemoPlayer {
        constructor() {
            this.listeners = {};
            this.queue = [];
            this.index = 0;
            this.position = 0;
            this.paused = true;
            this.lastTick = Date.now();
            activePlayer = this;
        }

        addListener(name, callback) {
            (this.listeners[name] = this.listeners[name] || []).push(callback);
        }

        emit(name, value) {
            (this.listeners[name] || []).forEach((callback) => callback(value));
        }

        async connect() {
            setInterval(() => this.tick(), TICK_MS);
            setTimeout(() => this.emit("ready", { device_id: "demo-player" }), 0);
            return true;
        }

        current() {
            return trackByUri.get(this.queue[this.index]);
        }

        start(uris, index) {
            this.queue = uris;
            this.move(index);
        }

        move(index) {
            this.index = Math.max(0, Math.min(this.queue.length - 1, index));
            this.position = 0;
            this.paused = false;
            this.changed();
        }

        tick() {
            const now = Date.now();
            const track = this.current();
            if (track && !this.paused) {
                this.position += now - this.lastTick;
                if (this.position >= track.durationMs) {
                    if (this.index < this.queue.length - 1) this.move(this.index + 1);
                    else {
                        this.position = 0;
                        this.paused = true;
                        this.changed();
                    }
                }
            }
            this.lastTick = now;
            showTime(track, this.position);
        }

        changed() {
            this.emit("player_state_changed", this.state());
        }

        state() {
            const track = this.current();
            if (!track) return null;
            return {
                paused: this.paused,
                position: this.position,
                duration: track.durationMs,
                track_window: {
                    current_track: { uri: track.uri, name: track.name, artists: [{ name: track.artist }] }
                }
            };
        }

        async getCurrentState() { return this.state(); }
        async pause() { this.paused = true; this.changed(); }
        async resume() { this.paused = false; this.changed(); }
        async nextTrack() { this.move(this.index + 1); }
        async previousTrack() { this.move(this.index - 1); }
        async seek(position) { this.position = position; this.changed(); }
        async setVolume() { }
    }

    window.Spotify = { Player: DemoPlayer };

    function formatTime(ms) {
        const seconds = Math.floor(ms / 1000);
        return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
    }

    function showTime(track, position) {
        const bar = document.querySelector("#playlist-panel [data-progress-bar]");
        if (!bar) return;
        let time = bar.parentElement.querySelector(".demo-player-time");
        if (!time) {
            time = document.createElement("div");
            time.className = "demo-player-time";
            time.innerHTML = "<span></span><span></span>";
            bar.after(time);
        }
        // The panel shows its idle text until a song of this playlist is chosen.
        const active = track && document.querySelector("#playlist-panel [data-track-name]").textContent === track.name;
        time.children[0].textContent = formatTime(active ? position : 0);
        time.children[1].textContent = formatTime(active ? track.durationMs : 0);
    }

    // The panel lists songs and starts playback through our own API; the demo player listens in.
    const originalFetch = window.fetch.bind(window);
    window.fetch = async function (input, init) {
        const response = await originalFetch(input, init);
        const path = new URL(typeof input === "string" ? input : input.url, location.origin).pathname;
        if (response.ok && path === "/api/spotify/playlist-tracks") {
            const body = await response.clone().json();
            const data = body.data || body.Data || {};
            (data.tracks || []).forEach((track) => trackByUri.set(track.uri, track));
        } else if (response.ok && path === "/api/spotify/player/play" && activePlayer) {
            const request = JSON.parse(init.body);
            if (request.uris) activePlayer.start(request.uris, request.offsetIndex || 0);
        }
        return response;
    };

    // --- Links to Spotify ---

    function toast(message) {
        let container = document.querySelector(".snackbar-container");
        if (!container) {
            container = document.createElement("div");
            container.className = "snackbar-container";
            document.body.appendChild(container);
        }
        const element = document.createElement("div");
        element.className = "snackbar-toast fade-in";
        element.innerHTML = '<span class="material-symbols-rounded snackbar-icon">info</span><span class="snackbar-text"></span>';
        element.querySelector(".snackbar-text").textContent = message;
        container.appendChild(element);
        setTimeout(() => element.remove(), 3500);
    }

    document.addEventListener("click", (event) => {
        const link = event.target.closest && event.target.closest('a[href*="open.spotify.com"]');
        if (!link) return;
        event.preventDefault();
        event.stopPropagation();
        toast("Demo modunda Spotify açılmaz");
    }, true);

    // --- Embedded playlist: chat.js shows the generated cover instead ---

    window.MoodifyDemo = {
        coverHtml(playlistId) {
            if (!playlistId) return "";
            const src = `/api/spotify/demo-cover?playlistId=${encodeURIComponent(playlistId)}`;
            return `<img class="demo-cover" src="${src}" alt="Oluşturulan kapak görseli">`;
        }
    };
})();
