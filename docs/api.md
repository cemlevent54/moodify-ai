# Moodify AI — API Referansı

> **Versiyon:** v2.0 (Premium Upgrade) — iskelet
> **Format:** Her endpoint için path, metod, auth, request, response, status kodları ve rate limit listelenir.
> **Base URL:** `https://<host>` (örn: `https://localhost:44321`)

---

## 1. Mevcut Endpoint'ler (v1.x — özet)

| Path | Metod | Auth | Açıklama |
|------|-------|------|----------|
| `/api/auth/login` | POST | — | JWT access + refresh token döner |
| `/api/auth/register` | POST | — | Kullanıcı kaydı |
| `/api/auth/refresh` | POST | Refresh | Token yenileme |
| `/api/auth/logout` | POST | Bearer/Cookie | Refresh token'ı geçersiz kılar |
| `/api/chat/send` | POST | Bearer/Cookie | SSE stream ile AI yanıtı |
| `/api/chat/sessions` | GET | Bearer/Cookie | Kullanıcının chat oturumları |
| `/api/chat/messages` | GET | Bearer/Cookie | Oturum mesajları (max 50) |
| `/api/chat/playlists` | GET | Bearer/Cookie | Oturum playlist taslakları |
| `/api/chat/execute-action` | POST | Bearer/Cookie | Draft playlist'i Spotify'a kaydeder |
| `/api/spotify/authorize` | GET | Bearer/Cookie | OAuth URL üretir |
| `/api/spotify/status` | GET | Bearer/Cookie | Bağlantı durumu |
| `/api/spotify/match-songs` | POST | Bearer/Cookie | Spotify'da şarkı arar |
| `/api/spotify/save-playlist` | POST | Bearer/Cookie | Draft'ı Spotify'a kaydeder |
| `/callback` | GET | (Session state) | Spotify OAuth callback |

---

## 2. v2.0 ile Eklenecek / Güncellenecek Endpoint'ler

### 🔧 `/api/spotify/status` — GÜNCELLENDİ

**Aşama:** 1

**Response (200):**

```json
{
  "connected": true,
  "spotifyUserId": "...",
  "spotifyDisplayName": "Cem Avcı",
  "spotifyAvatarUrl": "https://i.scdn.co/image/..."
}
```

Yeni alanlar: `spotifyDisplayName`, `spotifyAvatarUrl` (Spotify bağlı değilse `null`).

---

### 🆕 `POST /api/chat/delete`

**Aşama:** 1

**Auth:** Bearer/Cookie (zorunlu)
**Rate limit:** 30/60sn / kullanıcı

**Request:**

```json
{ "sessionId": "<uuid>" }
```

**Response:**

| Status | Açıklama |
|--------|----------|
| 200    | `{ "ok": true }` — oturum + bağlı mesajlar + playlist'ler silindi |
| 401    | Token yok / geçersiz |
| 403    | `sessionId` başka kullanıcıya ait (IDOR koruması) |
| 404    | Oturum bulunamadı |
| 429    | Rate limit aşıldı |

---

### 🆕 `GET /api/spotify/search`

**Aşama:** 2

**Auth:** Bearer/Cookie (zorunlu)
**Rate limit:** 30/60sn / kullanıcı

**Query:**

| Param | Tip | Açıklama |
|-------|-----|----------|
| `q`     | string | Arama sorgusu (zorunlu) |
| `limit` | int    | 1–10 arası, default 5 |

**Response (200):**

```json
{
  "tracks": [
    {
      "uri": "spotify:track:...",
      "name": "...",
      "artist": "...",
      "album": "...",
      "durationMs": 215000,
      "albumImageUrl": "https://i.scdn.co/image/..."
    }
  ]
}
```

| Status | Açıklama |
|--------|----------|
| 403    | Spotify bağlı değil |
| 401    | Token yok / geçersiz |
| 429    | Rate limit aşıldı |

---

### 🆕 `GET /api/spotify/token`

**Aşama:** 3 — Web Playback SDK için

**Auth:** Bearer/Cookie (zorunlu)
**Rate limit:** 20/60sn / kullanıcı
**Güvenlik notu:** Yanıt **asla loglara yazılmaz**.

**Response (200):**

```json
{
  "accessToken": "BQ...",
  "expiresIn": 3600
}
```

| Status | Açıklama |
|--------|----------|
| 403    | Spotify bağlı değil |
| 401    | Token yok / geçersiz |

---

### 🆕 `POST /api/chat/regenerate`

**Aşama:** 3

**Auth:** Bearer/Cookie (zorunlu)

**Request:**

```json
{ "messageId": "<son AI mesaj id>" }
```

**Davranış:** Belirtilen AI mesajını ve bağlı draft playlist'i siler, son user mesajını AI'a tekrar gönderir ve SSE stream başlatır.

| Status | Açıklama |
|--------|----------|
| 200    | SSE stream başladı |
| 401    | Token yok / geçersiz |
| 403    | `messageId` başka kullanıcıya ait |
| 404    | Mesaj bulunamadı |
| 409    | 5 saniye içinde aynı `messageId` için ikinci istek (idempotency) |

---

## 3. AI Yanıt Şeması (Güncellendi — Aşama 1)

`POST /api/chat/send` ile dönen SSE stream içindeki **actionable** mesajlar artık `action_data` JSONB içinde `mood_theme` alanı taşır:

```json
{
  "isActionable": true,
  "actionData": {
    "type": "create_playlist",
    "proposed_name": "Yağmurlu Pazar",
    "mood_theme": "calm",
    "tracks": [
      { "name": "...", "artist": "..." }
    ]
  }
}
```

**İzin verilen `mood_theme` değerleri:** `energy`, `calm`, `focus`, `sad`, `default`

---

## 4. Genel Hata Sözleşmesi

Tüm hatalı yanıtlar `ApiResponse` zarfında döner:

```json
{
  "success": false,
  "errorCode": "RATE_LIMITED",
  "message": "Çok fazla istek gönderdiniz, lütfen biraz sonra tekrar deneyin.",
  "correlationId": "..."
}
```

`correlationId` NLog dosyalarında aynı id ile eşleşir; destek için bu id paylaşılmalı.
