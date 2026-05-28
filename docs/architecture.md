# Moodify AI — Mimari Dokümanı

> **Versiyon:** v2.0 (Premium Upgrade)
> **Bu doküman canlıdır.** Aşama 1, 2, 3 tamamlandı; CC.5 cross-cutting kapsamında bu sürüm finalize edildi.

---

## 1. Üst Düzey Mimari

```
┌────────────────────────┐         ┌────────────────────────┐
│   Browser (Client)     │         │   Spotify Web API      │
│  ─ ASPX Pages          │◀───────▶│  ─ OAuth               │
│  ─ Vanilla JS          │         │  ─ Search / Playlists  │
│  ─ Web Playback SDK    │         │  ─ Web Playback SDK    │
│  ─ html2canvas (lazy)  │         └────────────────────────┘
└──────────┬─────────────┘                     ▲
           │ HTTPS                              │
           │ JWT (Bearer + Cookie)              │
           │ X-Request-Id (CC.4)                │
           ▼                                    │
┌────────────────────────────────────────────────┴──────────┐
│        ASP.NET Web Forms (.NET Framework 4.8.1)           │
│                                                            │
│  Controllers (.ashx)   →  Services         →  Repositories│
│  ───────────────────      ─────────────       ────────────│
│  AuthController           AuthService          UserRepo   │
│  ChatController           ChatService          ChatRepo   │
│  SpotifyController        SpotifyService                  │
│  SpotifyCallback          AiService                       │
│                           JwtService                      │
│                                                            │
│  Infrastructure:                                           │
│  ─ AuthHelper        ─ RateLimiter      ─ EnvReader       │
│  ─ DbConnectionHelper ─ AiConfig        ─ RequestContext  │
│                                                            │
│  System.Drawing (GDI+) → Custom playlist cover art         │
└─────────────────────────────────┬─────────────────────────┘
                                  │ Npgsql
                                  ▼
                       ┌─────────────────────┐
                       │   PostgreSQL        │
                       │   (Supabase)        │
                       │   Migrations: 001..006 │
                       └─────────────────────┘
```

---

## 2. v2.0 ile Eklenen Bileşenler

### 2.1 Aşama 1 — UI/UX Hızlı Kazanımlar

- **Migration 006:** `users.spotify_avatar_url`, `users.spotify_display_name` (idempotent).
- **Repositories:** `UserRepository.UpdateSpotifyTokens(...)` 5 parametreli; `ChatRepository.DeleteSession(sessionId, userId)` IDOR guard'lı.
- **Service:** `AiService` system prompt'una `mood_theme` zorunlu alanı eklendi (`energy/calm/focus/sad/default`).
- **Controllers / Routes:** `POST /api/chat/delete` (rate limit 30/60sn); `/api/spotify/status` artık `spotifyDisplayName + spotifyAvatarUrl` döner.
- **Frontend:** `chat.js` → `applyMoodTheme`, `renderMoodBadges`, `showConfirmModal`, `showSessionSkeletons`, `loadSpotifyProfile`. ASCX slot'ları: `#moodBadgesContainer`, `#sidebarUserAvatar`, `#sidebarUserName`.

### 2.2 Aşama 2 — Şarkı Düzenleme & Custom Cover Art

- **DTO'lar:** `DTOs/Spotify/SpotifyTrack`, `DTOs/Spotify/SpotifySearchResponse`.
- **SpotifyService eklemeleri:**
  - `SearchTracksMultiAsync(accessToken, query, limit)` — Spotify `/v1/search` → POCO list, 401/non-success Warn loglu.
  - `UploadPlaylistCoverImageAsync(accessToken, playlistId, base64Jpeg)` — `PUT /v1/playlists/{id}/images`, 256 KB Base64 üst sınır kontrolü.
  - `GenerateAbstractCoverImage(playlistName, themeName)` — GDI+ 500×500 JPEG (q=85), mood gradient + 3-5 deterministik şekil + bold playlist ismi + "Moodify AI" watermark.
- **ChatService:** `TryUploadCustomCoverAsync` — cover oluşturma best-effort; başarısızlık akışı bozmaz.
- **Controllers / Routes:** `GET /api/spotify/search?q=&limit=` (rate limit 30/60sn).
- **Frontend:** `chat.js` → `renderPrepTrackList`, `openSearchPopover` (debounced search, klavye navigasyonu, auto-flip).

### 2.3 Aşama 3 — Web Playback SDK & Sosyal Paylaşım

- **Controllers / Routes:**
  - `GET /api/spotify/token` — Web Playback SDK için access token (rate limit 20/60sn, **token loglara yazılmaz**).
  - `POST /api/chat/regenerate` — son AI mesajını siler, yeni stream başlatır (rate limit 10/60sn, idempotency 5sn).
- **SpotifyService.GetValidAccessTokenWithExpiryAsync** refresh flow'unu sarmalayıp `(token, expiresIn)` döner.
- **ChatService.RegenerateAiMessageAsync** — ownership + sender_type check → drafts delete → message delete → `GetAiStreamResponseAsync(..., regenerateHint:true)`.
- **ChatRepository:** `GetMessageInfo`, `GetLastUserMessageBefore`, `DeleteMessage`, `DeleteDraftsForMessage`. `GetSessionMessagesFull` artık `message_id` döner.
- **Frontend:**
  - `playlist-panel.js` → `loadSpotifySdk`, `fetchSpotifyToken`, `mountWebPlayer`, custom controls + fallback iframe.
  - `chat.js` → `attachAiMessageActions` (regenerate + share butonları), `processRegenerateStream`.
  - **Yeni script:** `Scripts/social-card.js` (`window.openMoodifyShareCard`) — lazy html2canvas, 1080×1350 (4:5) canvas, mood gradient + ilk 5 şarkı, PNG download + Spotify link kopyalama.

### 2.4 Cross-Cutting (CC.1, 3, 4, 5)

- **a11y:** Tüm yeni butonlarda `aria-label`. ChatArea/Sidebar/PlaylistPanel ASCX'leri semantik element (`<main>`, `<nav>`, `<aside>`). Send butonu role/tabindex + klavye handler.
- **CSP & güvenlik başlıkları:** `Web.config` → `Content-Security-Policy` (Spotify CDN + cdnjs whitelist), `Referrer-Policy`, `X-Content-Type-Options`, `X-Frame-Options`, `Permissions-Policy`.
- **Correlation:** `Infrastructure/RequestContext.cs` her ASHX entry point'inde `X-Request-Id`'i okur, üretir, response header'a yazar; exception handler aynı id'yi error mesajına/loga koyar. Frontend `installMoodifyFetchInterceptor` her same-origin fetch'e header ekler.

---

## 3. Veri Akışları (ASCII)

### 3.1 Mood Theme Yayılımı

```
User                Frontend                Backend                AI
 │ "rainy day"        │                       │                     │
 │ ─POST /chat/send──▶│ SSE stream            │                     │
 │                    │ ───────────────────▶  │ ─generate(stream)──▶│
 │                    │                       │                     │
 │                    │                       │ ◀──json (mood_theme="calm")─┤
 │                    │                       │                     │
 │                    │ ◀─done frame (actionData.mood_theme)──────  │
 │                    │  ─applyMoodTheme(calm)                      │
 │                    │  .chat-area + ".theme-calm"                 │
 │                    │  background:linear-gradient(180deg,         │
 │                    │     #052622 0%, #121212 60%)                │
 ▼                                                                  ▼
```

### 3.2 Custom Cover Akışı (Aşama 2)

```
ChatService.SaveToSessionPlaylistAsync()
       │
       ├─▶ SpotifyService.CreateFullPlaylistAsync()  ── POST /me/playlists ──▶ Spotify
       │                                                                          │
       │   ◀──── new playlistId ─────────────────────────────────────────────────┤
       │
       ├─▶ TryUploadCustomCoverAsync()  [best-effort, try/catch → Warn log]
       │       │
       │       ├─▶ SpotifyService.GenerateAbstractCoverImage(name, mood_theme)
       │       │       │
       │       │       └─▶ GDI+ 500×500 Bitmap
       │       │           ├─ LinearGradientBrush (theme palette)
       │       │           ├─ 3-5 yarı saydam Ellipse/Polygon (deterministik)
       │       │           ├─ Bold 28pt playlist ismi (alt-orta, ellipsis trim)
       │       │           └─ "Moodify AI" watermark (8pt, #FFFFFF66)
       │       │       JPEG q=85 → MemoryStream → Base64
       │       │
       │       └─▶ SpotifyService.UploadPlaylistCoverImageAsync()
       │              ├─ Base64.Length > 256_000 ? Warn + false
       │              └─ PUT /v1/playlists/{id}/images (Content-Type: image/jpeg)
       │
       ▼
   spotifyUrl döner — kapak hatası akışı bozmaz
```

### 3.3 Web Playback SDK Token Rotation (Aşama 3)

```
Browser                  Backend                       Spotify
   │ Panel ilk açılış      │                              │
   │ ─lazy load SDK──────▶ │                              │
   │ ◀─script loaded──────                                │
   │                       │                              │
   │ Player.connect()                                     │
   │ ┌─ SDK calls getOAuthToken(cb) ─┐                    │
   │ │  fetch /api/spotify/token ──▶│ refresh + return ──▶│
   │ │                                ◀── access_token ──┤
   │ │  cb(access_token)             │                    │
   │ └────────────────────────────────                    │
   │                       │                              │
   │ event 'ready' → device_id saklı                      │
   │                       │                              │
   │ İlk Play tıklaması:                                  │
   │   PUT /me/player/play?device_id= ─────────────────▶ │
   │                       │                              │
   │ event 'player_state_changed' → UI senkron            │
   │                       │                              │
   │ ~50 dk sonra token TTL dolar:                        │
   │   SDK tekrar getOAuthToken çağırır → fresh token     │
   │                       │                              │
   │ Hata yolu:                                           │
   │   'account_error'        → renderFallbackIframe('Premium gerekli')
   │   'authentication_error' → renderFallbackIframe(...)
   │   SDK script load fail   → renderFallbackIframe(...)
   ▼                                                      ▼
```

### 3.4 Regenerate Akışı (Aşama 3)

```
Browser                                  Backend
  │  Click 🔄 Yeniden Dene                  │
  │ ─POST /api/chat/regenerate { messageId } ─▶│
  │                                          │
  │                       _regenerateInFlight check
  │                       (aynı messageId 5sn'de tekrar → 409)
  │                                          │
  │                       GetMessageInfo(messageId)
  │                       IsSessionOwnedByUser(...) → 403 olabilir
  │                       senderType != 2 → 400
  │                                          │
  │                       GetLastUserMessageBefore(sessionId, sentAt)
  │                                          │
  │                       DeleteDraftsForMessage(messageId)
  │                       DeleteMessage(messageId, sessionId)
  │                                          │
  │                       GetSessionMessages(10) → historyForAi
  │                       AiService.GetAiStreamResponseAsync(
  │                          historyForAi, isConnected, username,
  │                          regenerateHint: true)
  │                                          │
  │  ◀── SSE chunk frames (data: { text }) ───
  │  ◀── done frame ─── (data: { done, text, hasAction,
  │                              actionData, sessionId,
  │                              messageId: yeni })
  │                                          │
  │  attachAiMessageActions(bubble)          │
  │  applyMoodTheme(extractMoodTheme(actionData))
  ▼
```

---

## 4. Güvenlik Mimarisi (v2.0 Eklemeleri)

| Tehdit Yüzeyi | Önlem |
|--------------|-------|
| `GET /api/spotify/token` access token sızıntısı | Sadece auth + Spotify-connected kullanıcıya döner; loglara **yazılmaz** (yalnızca `userId + expiresIn`); rate limit 20/60sn. |
| Cover image upload (yetkisiz playlist) | Spotify tarafı playlist ownership zorlar; backend ek olarak `IsSessionOwnedByUser` ile session sahipliğini kontrol eder. |
| Regenerate spam / race condition | `_regenerateInFlight` ConcurrentDictionary ile aynı `messageId` için 5sn pencere → 409; ek rate limit 10/60sn. |
| Oturum silme IDOR | `DELETE FROM chat_sessions WHERE session_id = @sid AND user_id = @uid` → yanlış sahipte 0 row + 403/404. |
| CDN script injection | CSP `script-src` allowlist (`'self' + sdk.scdn.co + cdnjs.cloudflare.com`); `connect-src` SDK websocket için `wss://*.spotify.com`. |
| Clickjacking | `X-Frame-Options: SAMEORIGIN`. |
| MIME sniffing | `X-Content-Type-Options: nosniff`. |
| Referrer sızıntısı | `Referrer-Policy: strict-origin-when-cross-origin`. |
| Browser feature kötüye kullanım | `Permissions-Policy: geolocation=(), microphone=(), camera=(), interest-cohort=()`. |

---

## 5. v2.1 — Plan-Dışı Eklemeler (commit'ler `58df2fa`, `aebdb9c`, `4657945`)

Roadmap kapatıldıktan sonra **in-app player kontrolü, playlist track yönetimi ve form ergonomi** için ek bileşenler eklendi. Bu bölüm o eklemelerin haritasıdır.

### 5.1 Yeni Bileşenler

| Bileşen | Konum | Görev |
|---------|-------|-------|
| `SpotifyPlaylistIdHelper` | `Infrastructure/` | Playlist kimliğini URI (`spotify:playlist:…`), URL (`open.spotify.com/playlist/…`) veya raw ID formatlarından normalize eder; query/path suffix'i ayıklar. |
| `PlayerPlayRequest` DTO | `DTOs/Spotify/` | `/api/spotify/player/play` body şeması — 3 kullanım modu (context, single track, uris[]) destekler. |
| `RemovePlaylistTracksRequest` DTO | `DTOs/Spotify/` | `/api/spotify/playlist-tracks/remove` body şeması — IDOR guard için `sessionId` zorunlu. |
| `Scripts/moodify-ui.js` | Frontend | Paylaşılan `MoodifyUI.showConfirmModal({title, message, confirmLabel, cancelLabel, danger})` helper'ı. `chat.js` ve `playlist-panel.js` artık tek modal implementasyonu kullanıyor (DRY). Esc/Enter + backdrop click destekli, focus initial confirm butonunda. |

### 5.2 Yeni Endpoint'ler

| Method + Path | Amaç | Rate limit |
|---------------|------|------------|
| `GET /api/spotify/playlist-tracks?playlistId=…` | Kaydedilmiş playlist'in track listesini Spotify'dan çek (sidebar/embed render için) | 30/60sn |
| `POST /api/spotify/playlist-tracks/remove` | Playlist'ten 1+ track sil; session ownership guard'lı | 20/60sn |
| `POST /api/spotify/player/play` | Web Playback SDK device'ında Spotify play başlat | 30/60sn |

Tam request/response şeması: [docs/api.md § 2](api.md#2-v20-ile-eklenen--güncellenen-endpointler).

### 5.3 Genişletilmiş Spotify Scope Listesi (`.env`)

`SPOTIFY_PLAYBACK_SCOPES`'a şu scope'lar eklendi:

- `playlist-read-private` — kaydedilmiş playlist'in detaylarını okumak (`/v1/playlists/{id}/tracks`)
- `playlist-read-collaborative` — kolaboratif playlist'ler için
- `user-library-modify`, `user-library-read` — gelecek beğeni / kaydet özellikleri için

**Migration etkisi:** Mevcut kullanıcıların refresh token'ı eski scope listesiyle alınmış olduğundan **Settings → Spotify bağlantısını kes → tekrar bağlan** adımı zorunlu (`docs/release-notes-v2.md § Yükseltme Öncesi`).

### 5.4 Form Ergonomi (`4657945`)

- `Login.aspx` ve `Register.aspx` — `<form>` nested submit önleme + input'larda `Enter` tuşu native submit'i tetikliyor.
- `Site.Master` — script reference güncellemeleri (lazy script'lere yer açıldı).

---

## 6. Açık Kararlar / TODO

- **Production hedefi (GDI+ vs SkiaSharp):** `overnight-prompt.md` Windows IIS varsaydığı için GDI+ ile ilerlendi. Linux/Docker'a geçilirse `SpotifyService.GenerateAbstractCoverImage` SkiaSharp'a port edilmeli.
- **Telemetri:** Mood badge tıklamaları, social card paylaşımı, regenerate sıklığı gibi davranışsal metrikler şu an toplanmıyor — basit bir `Counter` tablosu eklemek için ileri faz işi.
- **CSP gerçek-dünya doğrulaması:** `unsafe-inline` ve `unsafe-eval` Spotify SDK gerektirdiği için kaldı; üretimde browser console "blocked" raporlarına bakıp daraltılabilir.
- **Migration 006:** Frontend canlıya gitmeden önce DB'de manuel uygulanmalı. Otomatize edilecekse `001..006` migration runner script'i eklenmeli.
- 🐛 **`POST /api/spotify/playlist-tracks/remove` izin sorunu** (commit `aebdb9c` notu): _"fix delete permission for spotify playlist api"_. Bazı kullanıcılarda `DELETE /v1/playlists/{id}/tracks` 403 dönüyor; muhtemelen playlist `public:true` oluşturulup `playlist-modify-public` scope'unun aktif olmaması. Çözüm: ya playlist'i `public:false` oluştur, ya da kullanıcıyı re-authorize'a yönlendir.
- 🐛 **`POST /api/spotify/player/play` 400 hataları** (NLog 28 May): Tipik sebepler — SDK `ready` event'inden önce play çağrısı, başka cihazda aktif context, `context_uri` formatı. Olası çözüm: play'den önce `PUT /v1/me/player` (Transfer Playback) çağrısı garanti et.
