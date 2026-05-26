# Moodify AI — API Referansı

> **Versiyon:** v2.0 (Premium Upgrade)
> **Format:** Her endpoint için path, metod, auth, request, response, status kodları ve rate limit listelenir.
> **Base URL:** `https://<host>` (örn: `https://localhost:44321`)
> **Yanıt zarfı:** `ApiResponse<T>` → `{ success: bool, message: string, data: T }` (Newtonsoft camelCase).
> **Correlation:** Tüm endpoint'ler `X-Request-Id` header'ını okur (yoksa üretir) ve yanıtta echo eder. Frontend her fetch'te bu header'ı kendisi yollar (`Scripts/chat.js` → `installMoodifyFetchInterceptor`).

---

## 1. Mevcut Endpoint'ler (v1.x — özet)

| Path | Metod | Auth | Açıklama |
|------|-------|------|----------|
| `/api/auth/login` | POST | — | JWT access + refresh token döner |
| `/api/auth/register` | POST | — | Kullanıcı kaydı |
| `/api/auth/refresh` | POST | Refresh | Token yenileme |
| `/api/auth/logout` | POST | Bearer/Cookie | Refresh token'ı geçersiz kılar |
| `/api/chat/send` | POST | Bearer/Cookie | SSE stream ile AI yanıtı |
| `/api/chat/sessions` | GET | Bearer/Cookie | Kullanıcının chat oturumları (`?limit=5` veya `?limit=all`) |
| `/api/chat/messages` | GET | Bearer/Cookie | Oturum mesajları (max 50) |
| `/api/chat/playlists` | GET | Bearer/Cookie | Oturum playlist taslakları |
| `/api/chat/session-playlist` | GET | Bearer/Cookie | Oturuma bağlı Spotify playlist meta |
| `/api/chat/execute-action` | POST | Bearer/Cookie | Draft playlist'i Spotify'a kaydeder |
| `/api/spotify/authorize` | GET | Bearer/Cookie | OAuth URL üretir |
| `/api/spotify/status` | GET | Bearer/Cookie | Bağlantı durumu (Aşama 1'de yeni alanlar) |
| `/api/spotify/match-songs` | POST | Bearer/Cookie | Spotify'da şarkı arar (toplu) |
| `/api/spotify/save-playlist` | POST | Bearer/Cookie | Draft'ı Spotify'a kaydeder, custom cover yükler |
| `/callback` | GET | (Session state) | Spotify OAuth callback |

---

## 2. v2.0 ile Eklenen / Güncellenen Endpoint'ler

### 🔧 `GET /api/spotify/status` — GÜNCELLENDİ

**Aşama:** 1
**Auth:** Bearer/Cookie

**Response (200):**

```json
{
  "success": true,
  "message": "Başarılı",
  "data": {
    "isConnected": true,
    "spotifyUsername": "moodify_user_42",
    "spotifyDisplayName": "Cem Avcı",
    "spotifyAvatarUrl": "https://i.scdn.co/image/ab6775..."
  }
}
```

Yeni alanlar: `spotifyDisplayName`, `spotifyAvatarUrl`. Spotify bağlı değilse alanlar `null`/boş döner.

---

### 🆕 `POST /api/chat/delete`

**Aşama:** 1
**Auth:** Bearer/Cookie (zorunlu)
**Rate limit:** 30/60 sn / kullanıcı (`chat_delete_{userId}`)

**Request:**

```json
{ "sessionId": "<uuid>" }
```

**Yanıt durumları:**

| Status | Body | Açıklama |
|--------|------|----------|
| 200 | `{ "success": true, "data": { "ok": true } }` | Oturum + cascade mesajlar/playlist'ler silindi |
| 400 | `{ "success": false, "message": "Geçerli bir sessionId gönderilmelidir." }` | Boş body / Guid.Empty |
| 401 | — | Token yok / geçersiz |
| 403 | — | `sessionId` başka kullanıcıya ait (IDOR koruması) |
| 404 | — | Oturum bulunamadı |
| 429 | `Retry-After: 60` | Rate limit aşıldı |

---

### 🆕 `GET /api/spotify/search`

**Aşama:** 2 — Şarkı düzenleme popover'ı
**Auth:** Bearer/Cookie (zorunlu) + Spotify bağlantısı (`isConnected==true`)
**Rate limit:** 30/60 sn / kullanıcı (`spotify_search_{userId}`)

**Query:**

| Param | Tip | Açıklama |
|-------|-----|----------|
| `q`     | string | Arama sorgusu (zorunlu, max 200 char) |
| `limit` | int    | 1–20 arası, default 5 |

**Response (200):**

```json
{
  "success": true,
  "data": {
    "tracks": [
      {
        "uri": "spotify:track:6rqhFgbbKwnb9MLmUQDhG6",
        "name": "Heat Waves",
        "artist": "Glass Animals",
        "album": "Dreamland",
        "durationMs": 238805,
        "albumImageUrl": "https://i.scdn.co/image/ab6775..."
      }
    ]
  }
}
```

| Status | Açıklama |
|--------|----------|
| 400 | `q` boş / 200+ char |
| 401 | Token yok / geçersiz |
| 403 | Spotify bağlı değil |
| 429 | Rate limit aşıldı |
| 500 | Spotify API beklenmeyen hata |

---

### 🆕 `GET /api/spotify/token`

**Aşama:** 3 — Web Playback SDK için
**Auth:** Bearer/Cookie (zorunlu) + Spotify bağlantısı (`isConnected==true`)
**Rate limit:** 20/60 sn / kullanıcı (`spotify_token_{userId}`)
**Güvenlik notu:** Access token **asla loglara yazılmaz**. NLog kayıtları yalnızca `userId` ve `expiresIn` içerir.

**Response (200):**

```json
{
  "success": true,
  "data": {
    "accessToken": "BQDx...redacted",
    "expiresIn": 3600
  }
}
```

| Status | Açıklama |
|--------|----------|
| 401 | Token yok / geçersiz |
| 403 | Spotify bağlı değil ya da refresh başarısız |
| 429 | Rate limit aşıldı (SDK reconnect spam guard) |

---

### 🆕 `POST /api/chat/regenerate`

**Aşama:** 3
**Auth:** Bearer/Cookie (zorunlu)
**Rate limit:** 10/60 sn / kullanıcı (`chat_regenerate_{userId}`)
**Idempotency:** Aynı `messageId` için 5 sn pencere içinde ikinci istek `409 Conflict` ile reddedilir.

**Request:**

```json
{ "messageId": "<son AI mesajı uuid>" }
```

**Davranış:**

1. `messageId` ownership/type kontrolü (sender_type=2 değilse `400`).
2. AI mesajına bağlı draft playlist (varsa) `playlists` tablosundan silinir.
3. AI mesajı `messages` tablosundan silinir.
4. Önceki user mesajı bağlamıyla AI tekrar çağrılır (`regenerateHint=true` ile system prompt'a "farklı şarkılar seç" hint'i eklenir).
5. SSE `text/event-stream` başlatılır. Chunk frame'leri `data: { "text": "..." }`. Final frame: `data: { "done": true, "text": "...", "hasAction": true, "actionData": {...}, "sessionId": "...", "messageId": "<yeni id>" }`.

| Status | Açıklama |
|--------|----------|
| 200 | SSE stream başladı |
| 400 | `messageId` eksik / hatalı; hedef AI mesajı değil; önceki user mesajı bulunamadı |
| 401 | Token yok / geçersiz |
| 403 | `messageId` başka kullanıcıya ait |
| 404 | Mesaj bulunamadı |
| 409 | Idempotency penceresi içinde duplikat istek |
| 429 | Rate limit aşıldı |

---

## 3. SSE Done Frame Şeması (Güncellendi — Aşama 1 & 3)

`POST /api/chat/send` ve `POST /api/chat/regenerate` aynı done frame'i döner:

```json
{
  "done": true,
  "text": "Yağmurlu pazar için sakin bir liste hazırladım...",
  "hasAction": true,
  "actionData": {
    "draftId": "8f3e...",
    "playlistName": "Yağmurlu Pazar",
    "songs": ["Beach House - Space Song", "Cigarettes After Sex - Apocalypse"],
    "auto_save": false,
    "mood_theme": "calm",
    "isExecuted": false,
    "spotifyUrl": null
  },
  "sessionId": "1c0a...",
  "messageId": "5d9b..."
}
```

- `mood_theme` Aşama 1'de eklendi. İzin verilen değerler: `energy`, `calm`, `focus`, `sad`, `default`. Frontend `applyMoodTheme()` ile `.chat-area` üzerine `theme-<value>` sınıfı koyar.
- `messageId` Aşama 3'te eklendi (regenerate butonu hedef olarak kullanır).
- `actionData.isExecuted` `true` ise `spotifyUrl` dolu olur; frontend o zaman embed iframe / SDK gösterir.

### History endpoint güncellemesi

`GET /api/chat/messages?sessionId=...` her mesaj için artık `messageId` alanını döner:

```json
{
  "messages": [
    {
      "messageId": "5d9b...",
      "role": "assistant",
      "text": "...",
      "isActionable": true,
      "hasAction": true,
      "actionData": { "...": "regenerate butonu için tam JSON" }
    }
  ]
}
```

---

## 4. Güvenlik Başlıkları (CC.3)

`Web.config` → `system.webServer/httpProtocol/customHeaders`:

```
Content-Security-Policy: default-src 'self'; script-src 'self' 'unsafe-inline' 'unsafe-eval' https://sdk.scdn.co https://cdnjs.cloudflare.com; ...
Referrer-Policy: strict-origin-when-cross-origin
X-Content-Type-Options: nosniff
X-Frame-Options: SAMEORIGIN
Permissions-Policy: geolocation=(), microphone=(), camera=(), interest-cohort=()
```

`script-src` Spotify SDK için `'unsafe-eval'` ve `https://sdk.scdn.co`, social card için `https://cdnjs.cloudflare.com`.
`connect-src` SDK websocket için `wss://*.spotify.com`.
`frame-src` Spotify embed + SDK iframe için `https://open.spotify.com` ve `https://sdk.scdn.co`.

---

## 5. Genel Hata Sözleşmesi

Tüm hatalı yanıtlar `ApiResponse<T>` zarfında döner:

```json
{
  "success": false,
  "message": "Çok fazla istek gönderdiniz, lütfen biraz sonra tekrar deneyin.",
  "data": null
}
```

Üst seviye exception'larda mesaj sonunda `(Hata Kodu: <X-Request-Id>)` görünür; bu id NLog dosyalarında aynı id ile eşleşir. Destek için bu id paylaşılmalı.

### Rate limit özet tablosu

| Endpoint | Anahtar | Pencere |
|----------|---------|---------|
| `/api/chat/send` | `chat_{userId}` | 10/60sn |
| `/api/chat/delete` | `chat_delete_{userId}` | 30/60sn |
| `/api/chat/regenerate` | `chat_regenerate_{userId}` | 10/60sn |
| `/api/spotify/match-songs` | `spotify_match_{userId}` | 10/60sn |
| `/api/spotify/save-playlist` | `spotify_save_{userId}` | 5/60sn |
| `/api/spotify/search` | `spotify_search_{userId}` | 30/60sn |
| `/api/spotify/token` | `spotify_token_{userId}` | 20/60sn |
| `/api/auth/login` | `login_{ip}` | 5/60sn |
