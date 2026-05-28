# Moodify AI

Moodify AI, kullanıcıların ruh hallerine göre müzik önerileri sunan, JWT tabanlı kimlik doğrulama sistemine sahip modern bir ASP.NET Web Forms uygulamasıdır.

## 🚀 Başlangıç ve Kurulum

Projeyi başka bir bilgisayarda çalıştırmak için aşağıdaki adımları izleyin:

### 1. Ön Gereksinimler
- **Visual Studio 2022** veya üzeri.
- **.NET Framework 4.8.1** çalışma zamanı ve SDK.
- **PostgreSQL** veritabanı (Yerel veya Supabase).

### 2. Projeyi Klonlayın ve Açın
```bash
git clone <repository-url>
cd moodify-ai
```
`moodify-ai.sln` dosyasını Visual Studio ile açın.

### 3. Bağımlılıkları Yükleyin
Visual Studio içerisinde:
- **Tools > NuGet Package Manager > Manage NuGet Packages for Solution** kısmına gidin.
- Eksik paketleri geri yüklemek için **Restore** butonuna tıklayın.

### 4. Çevre Değişkenlerini Ayarlayın (.env)
`moodify-ai-app` dizini içerisinde tam env şablonu olarak [.env.example](../moodify-ai-app/.env.example) bulunur. Bu dosyayı kopyalayıp `.env` olarak yeniden adlandırın ve değerleri doldurun:

```bash
cp moodify-ai-app/.env.example moodify-ai-app/.env
```

Doldurulması gereken anahtarlar (özet):

| Anahtar | Açıklama |
|---------|----------|
| `DATABASE_URL` | PostgreSQL bağlantı URL'i (`postgres://...` veya `postgresql://...`) |
| `JWT_SECRET_KEY` | HS256 imzalama anahtarı (≥32 karakter) |
| `JWT_ISSUER`, `JWT_AUDIENCE` | Token issuer/audience claim'leri |
| `GEMINI_API_KEY` | Google Gemini API anahtarı (birincil AI sağlayıcı) |
| `OPENROUTER_API_KEY` | OpenRouter API anahtarı (AI yedek sağlayıcı) |
| `SPOTIFY_CLIENT_ID`, `SPOTIFY_CLIENT_SECRET` | Spotify Developer Dashboard uygulama bilgileri |
| `SPOTIFY_REDIRECT_URI` | Spotify OAuth callback URI'si (Dashboard ile bire bir aynı) |

> 🆕 **v2.0 (Premium Upgrade) ile eklenenler:**
>
> - **`SPOTIFY_PLAYBACK_SCOPES`** — Web Playback SDK ve özel kapak görseli yüklemek için gereken Spotify scope listesi. Varsayılan: `streaming user-read-email user-read-private user-modify-playback-state user-read-playback-state ugc-image-upload playlist-modify-public playlist-modify-private`. Spotify Dashboard'ta uygulamanın scope ayarlarıyla **birebir uyuşmalı**, aksi halde OAuth `invalid_scope` hatası verir.
> - **`COVER_ART_FONT_FAMILY`** — `SpotifyService.GenerateAbstractCoverImage` (GDI+) playlist kapak görselinde kullandığı yazı tipi. Varsayılan: `Segoe UI`. Linux ortamına geçilirse font dosyasının deploy paketine dahil edilmesi gerekir.


### 5. Veritabanı Migration'larını Çalıştırın

`moodify-ai-app/Migrations/` altındaki SQL dosyalarını sırayla DB'de çalıştırın. Hepsi **idempotent** (tekrar çalıştırılabilir).

```bash
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/001_initial_schema.sql
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/002_add_refresh_token.sql
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/003_upgrade_for_ai_pipeline.sql
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/004_rate_limits_table.sql
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/005_session_spotify_playlist.sql
psql "$DATABASE_URL" -f moodify-ai-app/Migrations/006_add_spotify_profile_fields.sql
```

Supabase kullanıyorsanız: Dashboard → SQL Editor → her dosyanın içeriğini yapıştırıp **Run**.

> 🆕 **v2.0 (Premium Upgrade) için kritik:** `006_add_spotify_profile_fields.sql` `users.spotify_avatar_url` + `users.spotify_display_name` kolonlarını ekler. Bu migration çalıştırılmadan **sidebar avatar gösterimi `null` olur** ve Spotify re-authorize sonrası display name DB'ye yazılamaz.

### 6. Spotify Developer Dashboard Ayarları

[developer.spotify.com/dashboard](https://developer.spotify.com/dashboard) üzerinden uygulamanızı oluşturun ve şu ayarları yapın:

**Redirect URIs:**
- `http://127.0.0.1:44365/callback` (varsayılan HTTP — `.env` ile birebir eşleşmeli)
- (HTTPS kullanıyorsanız) `https://127.0.0.1:44365/callback`

**Scope listesi (v2.0+ tam set):**
```
streaming
user-read-email
user-read-private
user-modify-playback-state
user-read-playback-state
ugc-image-upload
playlist-modify-public
playlist-modify-private
playlist-read-private
playlist-read-collaborative
user-library-modify
user-library-read
```

> ⚠️ **v2.0 → v2.1 migration uyarısı:** Eski kullanıcıların refresh token'ı yeni scope'ları içermez. Settings → **Disconnect → Reconnect** ile yeniden yetkilendirilmesi gerekir. Aksi takdirde `/api/spotify/playlist-tracks` 403 döner. Detaylar: [docs/release-notes-v2.md § Yükseltme Öncesi](release-notes-v2.md#-yükseltme-öncesi--kritik-kullanıcı-aksiyonları).

### 7. Projeyi Çalıştırın

- Visual Studio'da `moodify-ai-app` projesini **Set as Startup Project** olarak işaretleyin.
- **F5** tuşuna basarak projeyi Debug modunda başlatın.
- `/App_Data/logs/nlog-all-YYYY-MM-DD.log` dosyasında `INFO|...|Veritabanı bağlantısı BAŞARILI` görünmeli.
- Tarayıcıda `http://127.0.0.1:44365` açılmalı.
- **Smoke test:** `/register` → kullanıcı oluştur → `/login` → giriş yap → `/chat` → mesaj gönder → `/settings` → Spotify Bağla.

### 8. (Opsiyonel) IIS Express HTTPS Yapılandırması

Geliştirme ortamında `https://127.0.0.1:44365` istiyorsanız (varsayılan HTTP yeterlidir):

**(a)** `.env` dosyasında `SPOTIFY_REDIRECT_URI` ve `JWT_ISSUER` URL'lerini `https://...`'e güncelleyin + Spotify Dashboard'a `https://127.0.0.1:44365/callback` ekleyin.

**(b)** IIS Express SSL cert'ini 127.0.0.1 IP'sine bağlayın (**Admin PowerShell**):

```powershell
# IIS Express'i durdur
Get-Process iisexpress -ErrorAction SilentlyContinue | Stop-Process -Force

# localhost cert'ini bul
$cert = Get-ChildItem Cert:\LocalMachine\My |
        Where-Object { $_.Subject -like "*CN=localhost*" } |
        Sort-Object NotBefore -Descending | Select-Object -First 1

# Eski binding'i (varsa) temizleyip yeniden ekle (IIS Express AppID sabit)
netsh http delete sslcert ipport=127.0.0.1:44365 2>$null | Out-Null
netsh http add sslcert ipport=127.0.0.1:44365 certhash=$($cert.Thumbprint) `
      appid="{214124cd-d05b-4309-9af9-9caa44b2b74a}"
```

**(c)** Visual Studio'yu açın → F5. Tarayıcı self-signed cert için "Not Secure" uyarısı verecek (beklenen):
- Chrome/Edge: `Advanced → Proceed to 127.0.0.1 (unsafe)`
- Firefox: `Advanced → Accept the Risk and Continue`

> 🐛 Eğer `ERR_SSL_PROTOCOL_ERROR` görüyorsanız bind edilmemiş demektir; `netsh http show sslcert ipport=127.0.0.1:44365` ile kontrol edin. `ERR_CERT_AUTHORITY_INVALID` ise OK (sadece "Proceed" tıklayın).

## 🛠️ Teknik Mimari
- **Backend:** C#, .NET Framework 4.8.1 (ASP.NET Web Forms)
- **Frontend:** ASPX + ASCX user controls, Vanilla JavaScript (ES6+), Bootstrap 5
- **Veritabanı:** PostgreSQL (Npgsql 4.x) — Supabase'de yönetilebilir
- **Güvenlik:** JWT (HS256) access token + rotating refresh token; BCrypt şifre hashleme; CSP + Referrer-Policy + X-Frame-Options
- **AI:** Google Gemini 2.5-Flash (birincil) / OpenRouter (yedek), streaming SSE
- **Spotify:** Web API (OAuth 2.0) + Web Playback SDK (Premium) + iframe embed (Free fallback)
- **Mimari:** C-S-R (Controller-Service-Repository) pattern + Infrastructure layer
- **Gözlemlenebilirlik:** NLog (rolling file) + correlation id (`X-Request-Id`)

## 📁 Klasör Yapısı
- `/App_Start` — `RouteConfig`, `BundleConfig`
- `/Components` — Sidebar, ChatArea, PlaylistPanel (ASCX user controls)
- `/Controllers` — `*.ashx` API handler'ları (Auth, Chat, Spotify, SpotifyCallback)
- `/DTOs` — Request/response şemaları (Login, Spotify/SpotifyTrack, Spotify/PlayerPlayRequest, …)
- `/Infrastructure` — `AuthHelper`, `RateLimiter`, `EnvReader`, `RequestContext`, `SpotifyPlaylistIdHelper`
- `/Migrations` — Sıralı SQL migration dosyaları (001 → 006)
- `/Pages` — ASPX sayfaları (`Chat.aspx`, `Settings.aspx`, `Auth/Login.aspx`, …)
- `/Repositories` — `UserRepository`, `ChatRepository`
- `/Scripts` — `chat.js`, `playlist-panel.js`, `social-card.js`, `moodify-ui.js`
- `/Services` — `AuthService`, `JwtService`, `AiService`, `ChatService`, `SpotifyService`
- `/styles` — `global.css`, `chat-style.css`, `playlist-panel.css`, `settings.css`

## 📚 Daha Fazla Dokümantasyon

- [docs/api.md](api.md) — Tüm endpoint'lerin request/response şemaları
- [docs/architecture.md](architecture.md) — Mimari diyagramı + akış şemaları + güvenlik matrisi
- [docs/release-notes-v2.md](release-notes-v2.md) — v2.0 sürüm notları + bilinen sorunlar
- [docs/todo.md](todo.md) — Ürünleştirme yol haritası ve tamamlanma durumu