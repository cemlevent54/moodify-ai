// Phase 3.B.5 — Moodify Social Card (lazy-loaded html2canvas)
// Exposes window.openMoodifyShareCard({ moodTheme, playlistName, tracks, playlistUrl })
(function () {
    "use strict";

    const HTML2CANVAS_URL = "https://cdnjs.cloudflare.com/ajax/libs/html2canvas/1.4.1/html2canvas.min.js";
    let html2canvasPromise = null;

    function loadHtml2Canvas() {
        // Demo mode makes no external requests, and this library comes from a CDN.
        if (document.documentElement.dataset.demoMode) return Promise.reject(new Error("html2canvas is not loaded in demo mode"));
        if (window.html2canvas) return Promise.resolve(window.html2canvas);
        if (html2canvasPromise) return html2canvasPromise;
        html2canvasPromise = new Promise((resolve, reject) => {
            const s = document.createElement("script");
            s.src = HTML2CANVAS_URL;
            s.async = true;
            s.onload = () => resolve(window.html2canvas);
            s.onerror = () => { html2canvasPromise = null; reject(new Error("html2canvas yüklenemedi")); };
            document.head.appendChild(s);
        });
        return html2canvasPromise;
    }

    const MOOD_PRESETS = {
        energy:  { gradient: "linear-gradient(135deg, #3d1a04 0%, #ff8c42 100%)", accent: "#ffb98c", label: "Enerji" },
        calm:    { gradient: "linear-gradient(135deg, #052622 0%, #2ec4b6 100%)", accent: "#9cf5ea", label: "Sakin" },
        focus:   { gradient: "linear-gradient(135deg, #0b1a30 0%, #4d96ff 100%)", accent: "#a8c8ff", label: "Odak" },
        sad:     { gradient: "linear-gradient(135deg, #1a1a2e 0%, #8a8ad6 100%)", accent: "#c4c4f5", label: "Hüzünlü" },
        default: { gradient: "linear-gradient(135deg, #121212 0%, #282828 100%)", accent: "#b3b3b3", label: "Müzik" }
    };

    function esc(s) {
        return String(s == null ? "" : s)
            .replace(/&/g, "&amp;")
            .replace(/</g, "&lt;")
            .replace(/>/g, "&gt;")
            .replace(/"/g, "&quot;");
    }

    function buildCanvasMarkup(preset, playlistName, tracks) {
        const trackList = (tracks && tracks.length)
            ? tracks.slice(0, 5).map((t, i) => `<div class="card-track"><span class="card-track-num">${i + 1}</span><span class="card-track-name">${esc(t)}</span></div>`).join("")
            : `<div class="card-track-empty">Şarkı listesi bulunamadı</div>`;

        return `
            <div class="moodify-card" data-export-root>
                <div class="card-header">
                    <span class="card-wordmark">Moodify <span class="card-wordmark-ai">AI</span></span>
                    <span class="card-mood-chip">${esc(preset.label)}</span>
                </div>
                <div class="card-body">
                    <div class="card-title">${esc(playlistName)}</div>
                    <div class="card-divider"></div>
                    <div class="card-tracks">${trackList}</div>
                </div>
                <div class="card-footer">
                    <span class="card-footer-text">moodify.ai</span>
                </div>
            </div>
        `;
    }

    function buildModal({ moodTheme, playlistName, tracks, playlistUrl }) {
        const preset = MOOD_PRESETS[moodTheme] || MOOD_PRESETS.default;

        const backdrop = document.createElement("div");
        backdrop.className = "moodify-modal-backdrop share-modal-backdrop";
        backdrop.setAttribute("role", "dialog");
        backdrop.setAttribute("aria-modal", "true");
        backdrop.setAttribute("aria-label", "Paylaşım kartı");

        backdrop.innerHTML = `
            <div class="moodify-modal share-modal">
                <button type="button" class="share-modal-close" aria-label="Kapat">
                    <span class="material-symbols-rounded">close</span>
                </button>
                <h3>Önerini Paylaş</h3>
                <div class="share-preview-wrapper">
                    <div class="share-preview" style="background:${preset.gradient};">
                        ${buildCanvasMarkup(preset, playlistName, tracks)}
                    </div>
                </div>
                <div class="share-actions">
                    <button type="button" class="btn btn-download">
                        <span class="material-symbols-rounded">download</span>
                        PNG olarak indir
                    </button>
                    <button type="button" class="btn btn-copy-link" ${playlistUrl ? "" : "disabled title='Henüz Spotify linki yok'"}>
                        <span class="material-symbols-rounded">link</span>
                        Spotify Linkini Kopyala
                    </button>
                </div>
            </div>
        `;
        document.body.appendChild(backdrop);

        const closeBtn = backdrop.querySelector(".share-modal-close");
        const downloadBtn = backdrop.querySelector(".btn-download");
        const copyBtn = backdrop.querySelector(".btn-copy-link");
        const exportRoot = backdrop.querySelector("[data-export-root]");
        const previewWrapper = backdrop.querySelector(".share-preview");

        function close() {
            backdrop.remove();
            document.removeEventListener("keydown", onKey);
        }
        function onKey(e) { if (e.key === "Escape") close(); }
        document.addEventListener("keydown", onKey);

        closeBtn.addEventListener("click", close);
        backdrop.addEventListener("click", (e) => { if (e.target === backdrop) close(); });

        downloadBtn.addEventListener("click", async () => {
            downloadBtn.disabled = true;
            downloadBtn.innerHTML = '<span class="spinner small"></span> Hazırlanıyor...';
            try {
                const html2canvas = await loadHtml2Canvas();
                const canvas = await html2canvas(previewWrapper, {
                    backgroundColor: null,
                    scale: 2, // Retina/4K crispness (1080x1350 source)
                    useCORS: true,
                    allowTaint: true
                });
                canvas.toBlob((blob) => {
                    if (!blob) {
                        toast("PNG üretilemedi.", "error");
                        downloadBtn.disabled = false;
                        downloadBtn.innerHTML = '<span class="material-symbols-rounded">download</span> PNG olarak indir';
                        return;
                    }
                    const a = document.createElement("a");
                    const url = URL.createObjectURL(blob);
                    a.href = url;
                    const slug = (playlistName || "moodify").toLowerCase().replace(/[^a-z0-9]+/gi, "-").replace(/^-|-$/g, "");
                    a.download = `${slug || "moodify"}-card.png`;
                    document.body.appendChild(a);
                    a.click();
                    document.body.removeChild(a);
                    URL.revokeObjectURL(url);
                    toast("Kart indirildi.", "success");
                    downloadBtn.disabled = false;
                    downloadBtn.innerHTML = '<span class="material-symbols-rounded">download</span> PNG olarak indir';
                }, "image/png");
            } catch (err) {
                console.error("Share card export failed", err);
                toast("İndirme başarısız oldu.", "error");
                downloadBtn.disabled = false;
                downloadBtn.innerHTML = '<span class="material-symbols-rounded">download</span> PNG olarak indir';
            }
        });

        if (copyBtn && playlistUrl) {
            copyBtn.addEventListener("click", async () => {
                try {
                    await navigator.clipboard.writeText(playlistUrl);
                    toast("Spotify linki kopyalandı.", "success");
                } catch (e) {
                    toast("Pano erişimi reddedildi.", "warning");
                }
            });
        }
    }

    function toast(message, type) {
        // Reuse the existing snackbar layout if it's around
        let container = document.querySelector(".snackbar-container");
        if (!container) {
            container = document.createElement("div");
            container.className = "snackbar-container";
            document.body.appendChild(container);
        }
        const el = document.createElement("div");
        el.className = `snackbar-toast ${type || "success"} fade-in`;
        const icon = type === "error" ? "error" : (type === "warning" ? "warning" : "check_circle");
        el.innerHTML = `<span class="material-symbols-rounded snackbar-icon">${icon}</span><span class="snackbar-text">${esc(message)}</span>`;
        container.appendChild(el);
        setTimeout(() => {
            el.classList.remove("fade-in");
            el.classList.add("fade-out");
            el.addEventListener("animationend", () => el.remove());
        }, 3500);
    }

    window.openMoodifyShareCard = function (opts) {
        try {
            buildModal({
                moodTheme:    opts?.moodTheme    || "default",
                playlistName: opts?.playlistName || "Moodify Önerisi",
                tracks:       Array.isArray(opts?.tracks) ? opts.tracks : [],
                playlistUrl:  opts?.playlistUrl  || null
            });
        } catch (e) {
            console.error("openMoodifyShareCard failed", e);
        }
    };
})();
