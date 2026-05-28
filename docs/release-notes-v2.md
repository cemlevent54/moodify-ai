# Moodify AI — v2.0 (Premium Upgrade) Sürüm Notları

> **Durum:** 🟢 Kod tamamlandı (manuel doğrulama + DB migration bekliyor)
> Phase 0 → Phase 3 + Cross-Cutting tüm kod görevleri merge edildi. Sürüm tag'i atılmadan önce kullanıcı manuel testleri yapacak.

---

## 🚨 Yükseltme Öncesi — KRİTİK Kullanıcı Aksiyonları

### Spotify yeniden yetkilendirme (Re-Authorization) ZORUNLU

v2.0 ile birlikte uygulamamız aşağıdaki yeni Spotify scope'larını talep ediyor:

| Scope | Neden Gerekli? |
|-------|----------------|
| `streaming` | Web Playback SDK ile uygulama içi şarkı çalmak için (Premium hesap) |
| `user-modify-playback-state` | Play/Pause/Skip kontrolleri |
| `user-read-playback-state` | Mevcut çalma durumunu okumak |
| `ugc-image-upload` | AI tarafından üretilen özel playlist kapak görselini yüklemek |

**Mevcut tüm kullanıcılar Ayarlar > Spotify Bağlantısı sekmesinden hesabını yeniden bağlamalıdır.** Eski refresh token'lar yeni scope'ları kapsamaz; bağlanmadan kalan kullanıcılar Web Playback SDK ve custom cover art özelliklerini kullanamaz, ancak diğer akışları (öneri alma, playlist kaydetme) eskisi gibi çalışmaya devam eder.

---

## 🛠️ Yönetici / Operatör Adımları

### 1. Spotify Developer Dashboard güncellemesi (Aşama 0.4)

> ⚠️ **Bu adım manuel yapılmalı; Claude veya CI/CD tarafından yapılamaz.**

1. [developer.spotify.com/dashboard](https://developer.spotify.com/dashboard) → Moodify AI uygulamasını aç.
2. **Edit Settings** → uygulamanın scope listesine aşağıdakileri ekle:
   - `streaming`
   - `user-modify-playback-state`
   - `user-read-playback-state`
   - `ugc-image-upload`
3. **Redirect URI** listesinin production ortamı ile eşleştiğini doğrula.
4. Kaydet.

### 2. Ortam Değişkenleri (Aşama 0.2)

`.env` dosyasına aşağıdaki yeni anahtarları ekleyin (şablon: [.env.example](../moodify-ai-app/.env.example)):

- `SPOTIFY_PLAYBACK_SCOPES`
- `COVER_ART_FONT_FAMILY`

Detaylar: [docs/install.md](install.md)

### 3. Veritabanı Migration'ları (Aşama 1+)

Sürüm tagi atılmadan önce çalıştırılacak migration'lar:

- `006_add_spotify_profile_fields.sql` — `users.spotify_avatar_url`, `users.spotify_display_name`

---

## 📦 Değişiklik Günlüğü (Bu sürüm tamamlandıkça doldurulur)

### Aşama 0 — Hazırlık ✅

- `feat/premium-upgrade` ana branch + 3 phase branch oluşturuldu.
- `.env.example` şablonu eklendi; yeni `SPOTIFY_PLAYBACK_SCOPES` ve `COVER_ART_FONT_FAMILY` değişkenleri tanıtıldı.
- `docs/architecture.md`, `docs/api.md`, `docs/release-notes-v2.md` iskeletleri eklendi.
- `docs/install.md` v2.0 env değişkenleri için güncellendi.

### Aşama 1 — UI/UX Hızlı Kazanımlar ✅

**Backend** _(`80d05fe feat(phase-1-backend)`)_

- Migration `006_add_spotify_profile_fields.sql` — `users.spotify_avatar_url`, `users.spotify_display_name` (idempotent).
- `UserRepository.UpdateSpotifyTokens(...)` 5 parametreli imzaya genişledi; `GetSpotifyStatus` yeni alanları döner; `COALESCE(@val, current)` sayesinde null geçerse mevcut değer korunuyor.
- `ChatRepository.DeleteSession(sessionId, userId)` — IDOR guard'lı (`WHERE session_id=@sid AND user_id=@uid`); cascade Migration 001'de mevcut.
- `ChatService.DeleteChatSession` — ownership false → `UnauthorizedAccessException`, 0 row → Warn log.
- `AiService` system prompt'una **`mood_theme`** zorunlu alan eklendi (`energy / calm / focus / sad / default`).
- `POST /api/chat/delete` endpoint'i (rate limit 30/60sn) + route.
- `/api/spotify/status` yanıtına `spotifyDisplayName + spotifyAvatarUrl` eklendi.

**Frontend** _(`50083f4`, `7d67d02 feat(phase-1-frontend)`)_

- Tasarım sistemi sabitleri `global.css` `:root`'a eklendi (mood backgrounds, glassmorphism tokens, `--transition-theme`).
- `chat-style.css` mood theme sınıfları, mood badge chip'leri, shimmer skeleton, hover-reveal session delete, custom confirm modal.
- `chat.js`:
  - `applyMoodTheme(theme)` + `extractMoodTheme(actionData)`.
  - `renderMoodBadges()` — 4 quick-mode chip (🔥 Enerji / 🌧️ Yağmurlu / 🎧 Odak / 🌙 Gece).
  - Sidebar avatar/display name senkronizasyonu (`loadSpotifyProfile`).
  - Session delete custom confirm modal + `POST /api/chat/delete`.
  - `loadSessions` ve `loadChatByUrl` skeleton tetikleyicileri.
- ASCX güncellemeleri: `Sidebar.ascx` avatar slot'ları, `ChatArea.ascx` `#moodBadgesContainer`.

### Aşama 2 — Şarkı Düzenleme & Custom Cover Art ✅

**Backend** _(`9abfb8b feat(phase-2-backend)`)_

- Yeni DTO'lar: `DTOs/Spotify/SpotifyTrack`, `DTOs/Spotify/SpotifySearchResponse`.
- `SpotifyService`:
  - `SearchTracksMultiAsync(accessToken, q, limit)` — Spotify `/v1/search` → POCO list, 401/non-success Warn loglu, limit 1–20 clamped.
  - `SearchTracksMultiForUserAsync(userId, ...)` — token refresh sarmalayıcısı.
  - `UploadPlaylistCoverImageAsync(...)` — `PUT /v1/playlists/{id}/images`, 256 KB Base64 üst sınırı.
  - `GenerateAbstractCoverImage(playlistName, themeName)` — GDI+ 500×500 JPEG q=85, deterministik şekiller + ellipsis-trim'li bold playlist ismi + watermark.
- `ChatService.TryUploadCustomCoverAsync` — best-effort; hatalar `Warn` loglu, save akışını bozmaz; sadece **yeni** playlist'lerde çalışır.
- `GET /api/spotify/search` endpoint'i (rate limit 30/60sn) + route.
- `EnvReader.CoverArtFontFamily` (default `Segoe UI`) ve `SpotifyPlaybackScopes` eklendi.

**Frontend** _(`2bfe332 feat(phase-2-frontend)`)_

- Prep dialog'da düzenlenebilir matched-track liste:
  - Her satıra hover-reveal `.remove-track` butonu (toggle remove/undo).
  - Satır click → `openSearchPopover()` (glassmorphic, 300ms debounce, klavye nav, auto-flip).
  - `editingTracks` modeli final URI listesini `/api/spotify/save-playlist`'a gönderiyor.

### Aşama 3 — Web Playback SDK & Sosyal Paylaşım ✅

**Backend** _(`bbad39c feat(phase-3-backend)`)_

- `SpotifyService.GetValidAccessTokenWithExpiryAsync` — refresh flow'unu sarmalayıp `(token, expiresIn)` döner.
- `GET /api/spotify/token` endpoint'i — auth + connected check + 20/60sn rate limit, **token loglanmaz** (yalnızca `userId + expiresIn`).
- `POST /api/chat/regenerate` endpoint'i — SSE pipeline, 5sn idempotency (`ConcurrentDictionary<Guid, DateTime>` → 409), 10/60sn rate limit.
- `ChatService.RegenerateAiMessageAsync` — ownership + sender_type check → drafts delete → message delete → `AiService.GetAiStreamResponseAsync(..., regenerateHint:true)` → post-stream processing.
- `ChatRepository` yeni metodları: `GetMessageInfo`, `GetLastUserMessageBefore`, `DeleteMessage`, `DeleteDraftsForMessage`. `GetSessionMessagesFull` artık `message_id` döner.
- `AiService` — `regenerateHint` bayrağı system prompt'a "önceki öneriden farklı şarkılar seç" hint'i ekler.
- `HandlePostStreamProcessingAsync` tüm dallarda `aiMessageId` döner; `/send` + `/regenerate` done frame'leri `messageId`'i client'a iletir.

**Frontend** _(`c3e9275 feat(phase-3-frontend)`)_

- `playlist-panel.js`:
  - `loadSpotifySdk()` lazy load (kayıtlı playlist render edildiğinde).
  - `fetchSpotifyToken()` her `getOAuthToken` çağrısında re-fetch.
  - `mountWebPlayer()` — `new Spotify.Player({...})`, ready / not_ready / state_changed / authentication_error / initialization_error / account_error listener'ları.
  - Custom controls: Play/Pause, Next, Prev, click-to-seek progress, volume slider, 1s state poll.
  - İlk Play tıklamasında `PUT /me/player/play?device_id=` ile playlist transfer (800ms throttled).
  - Fallback iframe: SDK script load fail, token 403/429, account_error, authentication_error, init error.
- `chat.js`:
  - `attachAiMessageActions(bubble)` — her AI mesajına 🔄 Regenerate + 📤 Paylaş butonları.
  - `handleRegenerateClick` + `processRegenerateStream` — SSE stream re-bind, 409 handling, chain regenerate destekli.
  - Bubble `data-messageId` attribute history endpoint + send done frame ile dolduruluyor.
- Yeni script `Scripts/social-card.js` → `window.openMoodifyShareCard({moodTheme, playlistName, tracks, playlistUrl})`:
  - Lazy html2canvas yüklemesi.
  - 1080×1350 (4:5) sanal canvas, mood gradient + "Moodify AI" wordmark + ilk 5 şarkı.
  - `html2canvas({ scale: 2 })` ile 2160×2700 Retina export.
  - PNG download + `navigator.clipboard.writeText(playlistUrl)`.
- CSS: `chat-style.css` msg-actions, share modal/preview, web player + fallback note.

### Cross-Cutting (CC.1, 3, 4, 5) ✅

**Erişilebilirlik (CC.1)**

- Tüm yeni butonlar `aria-label`'lı (mood badges, session delete, web player kontrolleri, regenerate, share, remove-track, share modal close, search popover).
- `ChatArea.ascx` → `<main aria-label="...">`, `Sidebar.ascx` → `<nav aria-label="...">`, `PlaylistPanel.ascx` → `<aside aria-label="...">`.
- Chat container `role="log"` + `aria-live="polite"` — yeni mesajlar screen reader'a iletilir.
- `#send-btn` span `role="button" tabindex="0"` + keyboard handler (Enter/Space).
- Mood badges container `role="group" aria-label="Hızlı mod önerileri"`.

**Güvenlik (CC.3)**

- `Web.config` → `system.webServer/httpProtocol/customHeaders`:
  - `Content-Security-Policy` (Spotify CDN + cdnjs allowlist, SDK için `'unsafe-eval'`, websocket için `wss://*.spotify.com`).
  - `Referrer-Policy: strict-origin-when-cross-origin`.
  - `X-Content-Type-Options: nosniff`.
  - `X-Frame-Options: SAMEORIGIN`.
  - `Permissions-Policy: geolocation=(), microphone=(), camera=(), interest-cohort=()`.
- Token logging audit: `_logger.Info($"Token issued for user {userId} (expiresIn={expiresIn}s)")` — token string hiçbir log'da yer almıyor.
- Yeni endpoint'lerin tamamı rate-limit'li (CC.3 özet tablosu için bkz. [api.md § 5](api.md#5-genel-hata-sözleşmesi)).

**Loglama & Correlation (CC.4)**

- Yeni infrastructure: `Infrastructure/RequestContext.cs` — `EnsureRequestId(context)` her ASHX `ProcessRequestAsync` başında çağrılıyor; `X-Request-Id` header'ını okur (yoksa 12-char hex üretir), response'a echo eder, `HttpContext.Items`'a saklar.
- Exception handler'lar `correlationId` olarak bu id'yi kullanıyor — client'a dönen "(Hata Kodu: ...)" ile NLog satırı birebir eşleşiyor.
- Frontend `installMoodifyFetchInterceptor` — her same-origin fetch'e `X-Request-Id` ekler (crypto.randomUUID fallback'li).
- Tüm yeni endpoint'lerde `NLog.Info` (başarı) + `Warn`/`Error` (hata) zaten mevcuttu; CC.4 ile correlation id eklendi.

**Dokümantasyon (CC.5)**

- [docs/api.md](api.md) — Aşama 2/3 endpoint'leri gerçek payload + response şemasıyla; SSE done frame şeması; rate limit özet tablosu; CSP başlığı.
- [docs/architecture.md](architecture.md) — 4 ASCII akış diyagramı (mood theme yayılımı, custom cover, SDK token rotation, regenerate); v2.0 bileşen listesi finalize.
- Bu sürüm notu — her aşamadan commit-bazlı özet.

---

### v2.1 — Plan-Dışı Eklemeler (Roadmap Sonrası)

Roadmap kapatıldıktan sonra in-app player kontrolü, playlist yönetimi ve form ergonomi için ek özellikler eklendi.

**Spotify Scope Genişletmesi** _(`58df2fa feat: fix spotify sync scopes`)_

- `SPOTIFY_PLAYBACK_SCOPES` listesine eklendi: `playlist-read-private`, `playlist-read-collaborative`, `user-library-modify`, `user-library-read`.
- `SpotifyCallbackHandler` + `SpotifyService` küçük scope tutarlılık düzeltmeleri.
- ⚠️ **Etkisi:** Mevcut kullanıcıların eski token'ı yeni scope'ları içermez → **yeniden bağlanma zorunlu** (yukarıdaki "Kritik Kullanıcı Aksiyonları" bölümüne bkz.).

**In-app Player & Track Yönetimi** _(`aebdb9c feat: update Spotify integration and enhance playlist management`, +1799 satır)_

- 🆕 `Infrastructure/SpotifyPlaylistIdHelper.cs` — playlist ID'sini URI/URL/raw formatlardan normalize eder.
- 🆕 `DTOs/Spotify/PlayerPlayRequest.cs` — `deviceId + contextUri + trackUri + offsetIndex + uris[]` (3 play modu).
- 🆕 `DTOs/Spotify/RemovePlaylistTracksRequest.cs` — `playlistId + sessionId + trackUris[] + trackName + trackArtist` (IDOR guard'lı).
- 🆕 `Scripts/moodify-ui.js` — paylaşılan `MoodifyUI.showConfirmModal(...)` helper (chat.js ve playlist-panel.js artık tek modal kullanıyor).
- 🆕 Endpoint'ler:
  - `GET /api/spotify/playlist-tracks?playlistId=…` (rate limit 30/60sn) — kaydedilmiş playlist'in track listesi.
  - `POST /api/spotify/playlist-tracks/remove` (rate limit 20/60sn) — playlist'ten track sil.
  - `POST /api/spotify/player/play` (rate limit 30/60sn) — Web Playback SDK device'ında play.
- `SpotifyController` +321 satır, `SpotifyService` +356 satır, `ChatRepository` +122 satır, `playlist-panel.js` +602 satır.

**Form Ergonomi** _(`4657945 fix: enhance login and registration forms, improve chat functionality`)_

- `Login.aspx` + `Register.aspx` — nested form submission önleme + Enter handler (native submit).
- `chat.js` +163 / `playlist-panel.js` +135 — action data ve share payload iyileştirmeleri.
- `Site.Master` + `Chat.aspx` — script reference güncellemeleri.

---

## 🐛 Bilinen Sorunlar (v2.0 + v2.1 — PR öncesi çözülmesi önerilen)

### Aktif Runtime Sorunları (NLog 28 May)

| # | Sorun | Tekrar | Olası Sebep | Çözüm |
|---|-------|--------|-------------|-------|
| 1 | `GetPlaylistTracksAsync: 403 Forbidden` (playlistId=`4O1AIqei9Vn3RX1XDKVt43`) | Çok sayıda | Kullanıcının token'ı eski scope listesiyle alınmış; `playlist-read-private` yok | **Settings → Disconnect → Reconnect** (re-authorize) |
| 2 | `StartPlaybackAsync: status=400` (3 farklı deviceId) | Çok sayıda | SDK `ready` event'inden önce play; başka cihazda aktif context; `context_uri` formatı | Play öncesi Transfer Playback (`PUT /v1/me/player`) garanti et |
| 3 | TODO: `fix delete permission for spotify playlist api` (commit `aebdb9c`) | — | Playlist `public:true` oluşturulmuş ama `playlist-modify-public` scope eksik olabilir | Playlist'i `public:false` oluşturup `playlist-modify-private` scope'una bağla, ya da hibrit kontrol ekle |

### Genel Sınırlamalar (planlanan, v2.0 ile beraber kalıyor)

- **GDI+ (System.Drawing) Linux'ta çalışmaz.** Linux production hedeflenirse `SkiaSharp`'a geçilecek.
- **Web Playback SDK sadece Spotify Premium** hesaplarında çalışır; Free kullanıcılar için iframe embed player fallback'i kullanılır.
- Tarayıcı `backdrop-filter` desteklemiyorsa (örn. eski Firefox), glassmorphism efektleri yarı saydam fallback'e düşer.

### IIS Express HTTPS Notu

Geliştirme ortamında `https://127.0.0.1:44365` üzerinden çalıştırmak için **`netsh` ile SSL cert bind** gerekiyor (default localhost cert IP için kurulu değil). Adımlar: [docs/install.md § IIS Express HTTPS Yapılandırması](install.md). Mevcut `.env` HTTP redirect URI ile çalışıyor; HTTPS'e geçmek isteyenler için talimat var.

---

## 📝 Notlar

- Bu doküman her PR ile güncellenmeli; "Aşama X" başlığı altında merge edilen değişiklikler listelenmeli.
- Sürüm tag'i atılırken bu dosya `docs/release-notes-v2.0.0.md` olarak kopyalanıp kilitlenir; gelecekteki v2.1 çalışmaları için aynı şablonla yeni dosya açılır.
