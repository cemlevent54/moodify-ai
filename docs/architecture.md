# Moodify AI — Mimari Dokümanı

> **Versiyon:** v2.0 (Premium Upgrade) — iskelet
> **Bu doküman canlıdır.** Aşama 1, 2, 3 ilerledikçe her bölüm ilgili PR'da güncellenir.

---

## 1. Üst Düzey Mimari (Mevcut Durum — v1.x)

```
┌────────────────────────┐         ┌────────────────────────┐
│   Browser (Client)     │         │   Spotify Web API      │
│  ─ ASPX Pages          │◀───────▶│  ─ OAuth               │
│  ─ Vanilla JS          │         │  ─ Search / Playlists  │
│  ─ Bootstrap 5         │         └────────────────────────┘
└──────────┬─────────────┘                     ▲
           │ HTTPS                              │
           │ JWT (Bearer + Cookie)              │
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
│  ─ AuthHelper   ─ RateLimiter   ─ EnvReader   ─ DbHelper  │
└─────────────────────────────────┬─────────────────────────┘
                                  │ Npgsql
                                  ▼
                       ┌─────────────────────┐
                       │   PostgreSQL        │
                       │   (Supabase)        │
                       └─────────────────────┘
```

---

## 2. v2.0 ile Eklenen Bileşenler

> Her aşama tamamlandıkça bu bölümde diyagramlar ve akış açıklamaları güncellenir.

### 2.1 Aşama 1 — UI/UX Hızlı Kazanımlar

- **Yeni tablolar/kolonlar:** `users.spotify_avatar_url`, `users.spotify_display_name` (Migration 006)
- **Yeni endpoint'ler:** `POST /api/chat/delete`
- **Etkilenen client modülleri:** `chat.js` (mood badges, theme switcher, skeleton loader, session delete)

> _Diyagram bu aşama tamamlandığında eklenecek._

### 2.2 Aşama 2 — Şarkı Düzenleme & Custom Cover Art

- **Yeni servis metotları:** `SpotifyService.SearchTracksMultiAsync`, `GenerateAbstractCoverImage`, `UploadPlaylistCoverImageAsync`
- **Yeni endpoint:** `GET /api/spotify/search`
- **Bağımlılık:** `System.Drawing` (GDI+) — Windows hedefi varsayar. Linux için `SkiaSharp` alternatifi değerlendirilecek.

> _Diyagram bu aşama tamamlandığında eklenecek._

### 2.3 Aşama 3 — Web Playback SDK & Sosyal Paylaşım

- **Yeni endpoint'ler:** `GET /api/spotify/token`, `POST /api/chat/regenerate`
- **Client tarafı yeni script:** `social-card.js` (html2canvas)
- **CDN bağımlılıkları:** `sdk.scdn.co/spotify-player.js`, `cdnjs.cloudflare.com/ajax/libs/html2canvas/1.4.1/html2canvas.min.js`
- **CSP güncellemesi:** `script-src` whitelist'ine yukarıdaki iki host eklenir.

> _Diyagram bu aşama tamamlandığında eklenecek._

---

## 3. Veri Akışları (Sequence Diagrams)

> Bu bölüm aşamalar tamamlandıkça doldurulacaktır. Planlanan diyagramlar:
>
> - Spotify OAuth callback → profil bilgileri (avatar, display name) DB yazımı
> - AI yanıtı → `mood_theme` → frontend tema geçişi
> - Playlist kaydetme → GDI+ kapak üretimi → Spotify cover upload
> - Web Playback SDK token rotation
> - Regenerate akışı (eski AI mesajı sil → yeni stream)

---

## 4. Güvenlik Mimarisi (v2.0 Eklemeleri)

| Tehdit Yüzeyi | Önlem |
|--------------|-------|
| `GET /api/spotify/token` access token sızıntısı | Sadece auth + Spotify-connected kullanıcıya döner; loglara yazılmaz; rate limit 20/60sn |
| Cover image upload (yetkisiz playlist) | Sadece kullanıcının kendi playlist'i (Spotify tarafı zorlar; backend de session sahipliği doğrular) |
| Regenerate spam / race condition | Aynı `messageId` için 5sn içinde 2. istek `409 Conflict` |
| SDK ve html2canvas CDN'leri | CSP `script-src` whitelist (yalnızca bilinen iki host) |

---

## 5. Açık Kararlar / TODO

- [ ] **Production hedefi**: Windows (IIS) mi, Linux (Docker + dotnet) mi? GDI+ kararı buna bağlı.
- [ ] **Telemetri**: Mood badge tıklamaları, social card paylaşımı gibi davranışsal metrikleri toplamak için basit bir counter servisi gerek mi?
- [ ] **CSP'nin gerçek değeri**: Mevcut `Web.config` headers ile çakışma olup olmadığı incelenecek.
