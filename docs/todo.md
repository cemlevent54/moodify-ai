# Moodify AI — Ürünleştirme Yol Haritası & Görev Listesi (TODO)

> **Hazırlayan:** Senior Full-Stack Lead
> **Doküman Sürümü:** 1.0
> **Hedef:** Moodify AI'ı bir prototipten **production-ready, premium tüketici ürününe** dönüştürmek.
> **Yaklaşım:** Backend ve frontend görevleri her aşamada **ayrı modüller** olarak listelenmiştir. Her görev için *Sorumlu Katman, Bağımlılıklar, Kabul Kriterleri (DoD)* ve *Test Adımları* tanımlanmıştır.

---

## 📑 İçindekiler

1. [Genel Bakış ve Stratejik Hedefler](#-genel-bakış-ve-stratejik-hedefler)
2. [Aşama 0: Hazırlık ve Ortak Altyapı (Pre-flight)](#-aşama-0-hazırlık-ve-ortak-altyapı-pre-flight)
3. [Aşama 1: UI/UX Hızlı Kazanımlar](#-aşama-1-uiux-hızlı-kazanımlar)
4. [Aşama 2: Şarkı Düzenleme & Özel Kapak Görseli](#-aşama-2-şarkı-düzenleme--özel-kapak-görseli)
5. [Aşama 3: Uygulama İçi Oynatıcı & Sosyal Paylaşım](#-aşama-3-uygulama-i̇çi-oynatıcı--sosyal-paylaşım)
6. [Çapraz Kesişim Görevleri (Cross-Cutting)](#-çapraz-kesişim-görevleri-cross-cutting)
7. [QA Matrisi ve Kabul Testleri](#-qa-matrisi-ve-kabul-testleri)
8. [Release Checklist](#-release-checklist)

---

## 🎯 Genel Bakış ve Stratejik Hedefler

| Aşama | Kapsam | Tahmini Süre | Risk |
|-------|--------|--------------|------|
| **Aşama 0** | Branching stratejisi, env güncellemeleri, dokümantasyon iskeleti | 0.5 gün | Düşük |
| **Aşama 1** | Dinamik tema, mood badges, skeleton loader, sidebar profil, oturum silme | 3–4 gün | Düşük |
| **Aşama 2** | Şarkı düzenleme/değiştirme, GDI+ ile custom kapak görseli | 3–4 gün | Orta (GDI+ Windows tarafına bağımlı) |
| **Aşama 3** | Web Playback SDK, regenerate, html2canvas social card | 4–5 gün | Yüksek (Premium hesap testi gerektirir) |

### Tasarım Sistemi Sabitleri (`global.css` + `chat-style.css` üst tarafına eklenecek CSS custom property'ler)

```css
:root {
  --bg-default:        #121212;
  --bg-energy:         linear-gradient(180deg, #3d1a04 0%, #121212 60%);
  --bg-calm:           linear-gradient(180deg, #052622 0%, #121212 60%);
  --bg-focus:          linear-gradient(180deg, #0b1a30 0%, #121212 60%);
  --bg-sad:            linear-gradient(180deg, #1a1a2e 0%, #121212 60%);
  --transition-theme:  background 1.2s ease-in-out;
  --glass-bg:          rgba(255, 255, 255, 0.06);
  --glass-border:      rgba(255, 255, 255, 0.12);
  --glass-blur:        20px;
}
```

---

## 🛠️ Aşama 0: Hazırlık ve Ortak Altyapı (Pre-flight)

> Bu aşama yapılmadan diğer aşamalara geçilmemelidir.

### 0.1 Versiyon Kontrolü & Branching

- [x] `main` üzerinden `feat/premium-upgrade` long-lived feature branch oluştur. _(commit `8d40fe8`, origin'e push edildi)_
- [x] Her aşama için alt branch aç: `feat/phase-1-ui`, `feat/phase-2-cover`, `feat/phase-3-player`. _(lokal olarak oluşturuldu; ilgili aşama başlangıcında push edilecek)_
- [x] ~~CI/CD varsa pipeline'a SQL migration validasyon adımı eklendiğinden emin ol.~~ **N/A** — repo'da `.github/workflows`, `azure-pipelines.yml`, `Jenkinsfile` vb. yok. CI/CD eklendiğinde bu madde yeniden açılmalı.

### 0.2 Ortam Değişkenleri (`.env`)

- [x] `.env.example` dosyasını güncelle; aşağıdaki yeni keyleri ekle (değer YOK, sadece şablon):
  - `SPOTIFY_PLAYBACK_SCOPES` (örn: `streaming user-read-email user-read-private user-modify-playback-state ugc-image-upload`)
  - `COVER_ART_FONT_FAMILY` (varsayılan `Segoe UI`)
  - _Not: `moodify-ai-app/.env.example` sıfırdan oluşturuldu; mevcut tüm keyler (DATABASE_URL, JWT_*, GEMINI/OPENROUTER, SPOTIFY_*) + 2 yeni key dahil._
- [x] [docs/install.md](../docs/install.md) içine bu yeni env değişkenleri ile ilgili kısa açıklama satırı ekle. _(Tüm env bloğu modern şekilde yenilendi + v2.0 callout eklendi)_

### 0.3 Dokümantasyon İskeleti

- [x] [docs/architecture.md](architecture.md) (yeni) — Aşama 1-2-3'te değişen mimari diyagramı. _(iskelet eklendi, her aşama PR'ında detay dolacak)_
- [x] [docs/api.md](api.md) (yeni) — Yeni endpoint'lerin OpenAPI benzeri açıklamaları. _(5 yeni endpoint + güncellenen status response dokümante edildi)_
- [x] [docs/release-notes-v2.md](release-notes-v2.md) (yeni) — Sürüm notlarını biriktirmek için. _(re-authorize uyarısı, operatör adımları, aşama günlüğü)_

### 0.4 Spotify App Konsolu Konfigürasyonu

- [ ] ⚠️ **MANUEL ADIM (kullanıcı tarafından yapılacak)** — [developer.spotify.com](https://developer.spotify.com) içinde app scope'larına `streaming`, `user-modify-playback-state`, `user-read-playback-state`, `ugc-image-upload` ekle. Tam adımlar: [docs/release-notes-v2.md § Yönetici Adımları](release-notes-v2.md#1-spotify-developer-dashboard-güncellemesi-aşama-04)
- [x] Yeni scope'lar sonrası tüm kullanıcıların re-authorize olması gerektiğini release notuna ekle. _([docs/release-notes-v2.md § Kritik Kullanıcı Aksiyonları](release-notes-v2.md#-yükseltme-öncesi--kritik-kullanıcı-aksiyonları))_

---

## 🎨 Aşama 1: UI/UX Hızlı Kazanımlar

**Kapsam:** Dinamik mood tema, hızlı seçim rozetleri, skeleton loader, sidebar Spotify profili, oturum silme.

---

### 1.A — BACKEND GÖREVLERİ ✅ _(kod tamamlandı; manuel test bekliyor)_

#### 1.A.1 Veritabanı (Migration)

- [x] **[NEW]** [moodify-ai-app/Migrations/006_add_spotify_profile_fields.sql](../moodify-ai-app/Migrations/006_add_spotify_profile_fields.sql) oluşturuldu (idempotent — `IF NOT EXISTS`).
- [ ] ⏳ **Manuel adım (kullanıcı):** Migration script'i geliştirme veritabanında çalıştır.
- [x] `ON DELETE CASCADE` zincirinin `chat_sessions → messages → playlists → playlist_songs` için tam olduğu doğrulandı (Migration 001 içinde mevcut; ek değişiklik gerekmedi).
- [ ] ⏳ **Kabul Kriteri (test):** Migration iki kez çalıştırıldığında hata vermemeli.

#### 1.A.2 Repository Katmanı

- [x] **[MODIFY]** [moodify-ai-app/Repositories/UserRepository.cs](../moodify-ai-app/Repositories/UserRepository.cs)
  - [x] `SpotifyUserStatus` POCO'suna `SpotifyAvatarUrl` ve `SpotifyDisplayName` alanları eklendi.
  - [x] `GetSpotifyStatus(Guid userId)` SELECT listesi yeni iki kolonu çekecek şekilde güncellendi.
  - [x] `UpdateSpotifyTokens(userId, spotifyUserId, refreshToken, displayName, avatarUrl)` 5 parametreli imzaya genişletildi.
  - [x] SQL UPDATE yeni kolonlarda `COALESCE(@val, current)` kullanıyor (null geçerse eski değer korunur).
- [x] **[MODIFY]** [moodify-ai-app/Repositories/ChatRepository.cs](../moodify-ai-app/Repositories/ChatRepository.cs)
  - [x] `bool DeleteSession(Guid sessionId, Guid userId)` metodu eklendi.
  - [x] **Güvenlik:** `WHERE session_id = @sid AND user_id = @uid` IDOR engeli — yanlış sahiplikte 0 row + `false`.
  - [x] ~~Cascade delete yoksa manuel sıralama~~ — **N/A**: Cascade zaten mevcut, tek `DELETE FROM chat_sessions` yeterli (atomik).

#### 1.A.3 Service Katmanı

- [x] **[MODIFY]** [moodify-ai-app/Services/SpotifyService.cs](../moodify-ai-app/Services/SpotifyService.cs) — `UpdateSpotifyTokens` 5 parametreli imzaya genişletildi; `GetSpotifyStatus` artık full `SpotifyUserStatus` POCO'su döner (eski tuple kaldırıldı, tek tüketici SpotifyController güncellendi).
  > _Not: `AuthService.cs` Spotify token akışına dokunmuyor (akış SpotifyCallbackHandler → SpotifyService üzerinden); değişiklik gerekmedi._
- [x] **[MODIFY]** [moodify-ai-app/Services/ChatService.cs](../moodify-ai-app/Services/ChatService.cs)
  - [x] `bool DeleteChatSession(Guid sessionId, Guid userId)` eklendi. Ownership false → `UnauthorizedAccessException`; 0 row → `Warn` log + `false`.
  - [x] Return değeri controller tarafından 404'e map'leniyor (frontend boş ekran/diğer oturum yönlendirmesi yapabilir).
- [x] **[MODIFY]** [moodify-ai-app/Services/AiService.cs](../moodify-ai-app/Services/AiService.cs)
  - [x] Sistem prompt'una `mood_theme` zorunlu alan kuralı eklendi (`energy/calm/focus/sad/default`, başka değer DÖNDÜRME).
  - [x] ~~`ChatActionPayload` DTO'suna `MoodTheme` alanı ekle~~ — **N/A**: Proje `action_data` için statik DTO kullanmıyor (Newtonsoft `dynamic` üzerinden passthrough yapılıyor). Yeni alan otomatik olarak frontend'e iletiliyor.

#### 1.A.4 Controller (API) Katmanı

- [x] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyCallbackHandler.ashx.cs](../moodify-ai-app/Controllers/SpotifyCallbackHandler.ashx.cs)
  - [x] Spotify `/me` profil yanıtından `DisplayName` ve `Images[0].Url` (yoksa `null`) alınıyor.
  - [x] `UpdateSpotifyTokens(...)` çağrısı yeni 5 parametreli imzaya geçirildi.
- [x] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyController.ashx.cs](../moodify-ai-app/Controllers/SpotifyController.ashx.cs)
  - [x] `/api/spotify/status` yanıtına `spotifyDisplayName` ve `spotifyAvatarUrl` alanları eklendi.
- [x] **[MODIFY]** [moodify-ai-app/Controllers/ChatController.ashx.cs](../moodify-ai-app/Controllers/ChatController.ashx.cs)
  - [x] `POST /api/chat/delete` endpoint'i (`HandleDeleteSession` + `ChatDeleteRequestDto`):
    - 401 (auth yok), 400 (geçersiz body), 403 (başkasının session'ı), 404 (bulunamadı), 200 `{ ok: true }` (başarılı).
  - [x] Rate limit: `chat_delete_{userId}` anahtarıyla 30/60sn.
- [x] **[MODIFY]** [moodify-ai-app/App_Start/RouteConfig.cs](../moodify-ai-app/App_Start/RouteConfig.cs) — `api/chat/delete` route'u ChatController.ashx'e bağlandı.

#### 1.A.5 Backend Kabul Kriterleri (Aşama 1) — ⏳ Manuel test bekliyor

- [ ] Tüm yeni endpoint'ler Postman koleksiyonunda test edilecek.
- [ ] `/api/spotify/status` response içinde `spotifyDisplayName` ve `spotifyAvatarUrl` alanlarının döndüğü doğrulanacak (Spotify re-authorize sonrası).
- [ ] Başka bir kullanıcının oturumunu silme denemesi `403` dönüyor.
- [ ] NLog dosyalarında başarılı silme `Info` logu (`Chat session deleted. userId=..., sessionId=...`) görünüyor.

---

### 1.B — FRONTEND GÖREVLERİ

#### 1.B.1 CSS / Tasarım Sistemi

- [ ] **[MODIFY]** [moodify-ai-app/styles/global.css](../moodify-ai-app/styles/global.css)
  - [ ] Üstte tanımlanan **Tasarım Sistemi Sabitleri** custom property bloğunu ekle.
- [ ] **[MODIFY]** [moodify-ai-app/styles/chat-style.css](../moodify-ai-app/styles/chat-style.css)
  - [ ] `.chat-area` baseline kuralına `transition: var(--transition-theme);` ekle.
  - [ ] `.chat-area.theme-energy { background: var(--bg-energy); }` (calm/focus/sad için tekrar et).
  - [ ] **Mood Badge stili** (glassmorphism):
    ```css
    .mood-badge {
      display: inline-flex; gap: 8px; padding: 12px 18px;
      border-radius: 999px;
      background: var(--glass-bg);
      backdrop-filter: blur(var(--glass-blur)) saturate(160%);
      -webkit-backdrop-filter: blur(var(--glass-blur)) saturate(160%);
      border: 1px solid var(--glass-border);
      cursor: pointer; transition: transform .2s ease, background .2s ease;
    }
    .mood-badge:hover { transform: translateY(-2px); background: rgba(255,255,255,.10); }
    ```
  - [ ] **Skeleton loader** keyframe + sınıfları:
    ```css
    @keyframes shimmer { 0% { background-position: -400px 0; } 100% { background-position: 400px 0; } }
    .skeleton {
      background: linear-gradient(90deg, #1f1f1f 0px, #2a2a2a 200px, #1f1f1f 400px);
      background-size: 800px 100%;
      animation: shimmer 1.4s linear infinite;
      border-radius: 8px;
    }
    .skeleton-session   { height: 44px; margin: 6px 0; }
    .skeleton-bubble    { height: 76px; max-width: 70%; margin: 12px 0; }
    .skeleton-bubble.me { margin-left: auto; }
    ```
  - [ ] **Sidebar oturum silme** hover ikonu: `.session-item .delete-icon { opacity: 0; transition: .15s; }` → `.session-item:hover .delete-icon { opacity: 1; }`.
- [ ] **[MODIFY]** [moodify-ai-app/styles/playlist-panel.css](../moodify-ai-app/styles/playlist-panel.css)
  - [ ] Yeni mood tema değişkenleri için panel arka planının `transparent` ya da `rgba` olduğunu doğrula (degrade'i bastırmamalı).

#### 1.B.2 JavaScript — `chat.js`

- [ ] **[MODIFY]** [moodify-ai-app/Scripts/chat.js](../moodify-ai-app/Scripts/chat.js)
  - [ ] **Hızlı Mod Rozetleri**
    - [ ] DOM'un boş chat ekranına aşağıdaki 4 rozeti render eden `renderMoodBadges()` fonksiyonu ekle:
      - 🔥 Enerji Patlaması → `"Bana enerji veren bir playlist yap"`
      - 🌧️ Yağmurlu Pazar → `"Sakin, melankolik bir liste hazırla"`
      - 🎧 Derin Odaklanma → `"Çalışmak için odaklanma müzikleri öner"`
      - 🌙 Gece Yolculuğu → `"Gece sürüşü için sakin elektronik öner"`
    - [ ] Rozet tıklaması → mesaj kutusunu doldur ve `sendMessage()` çağır.
  - [ ] **Dinamik Tema Kontrolü**
    - [ ] `applyMoodTheme(theme)` fonksiyonu: önce var olan `theme-*` sınıflarını sil, sonra `chat-area` elementine yenisini ekle.
    - [ ] AI yanıtı parse edildikten sonra `action_data.mood_theme` varsa `applyMoodTheme(...)` çağrılır.
    - [ ] Yeni oturuma geçişte `applyMoodTheme('default')` ile sıfırla.
  - [ ] **Oturum Silme**
    - [ ] `renderSessionList` içinde her item'a `<button class="delete-icon" data-id="…">🗑️</button>` enjekte et.
    - [ ] Click handler: confirm modal (özel, native `confirm` değil) → `POST /api/chat/delete` → başarılıysa item'i DOM'dan kaldır → silinen aktif oturumsa ilk oturuma ya da boş ekrana yönlen.
  - [ ] **Sidebar Profil Resmi**
    - [ ] Sayfa init'inde `GET /api/spotify/status` çağır.
    - [ ] Yanıttaki `spotifyAvatarUrl` ve `spotifyDisplayName` ile `.sidebar-footer .user-avatar` ve `.user-name` elementlerini güncelle.
    - [ ] Yoksa default `assets/default-avatar.svg` ile fallback (oluşturulacaksa varlık ekle).
  - [ ] **Skeleton Loader Tetikleyicileri**
    - [ ] `loadSessions()` çağrısından önce sidebar'a 6 adet `.skeleton-session` bas, fetch sonrası kaldır.
    - [ ] `loadMessages(sessionId)` çağrısı sırasında chat area'ya alternatif 3 `.skeleton-bubble` (sağ-sol-sağ) bas.

#### 1.B.3 HTML / Razor (ASCX)

- [ ] **[MODIFY]** [moodify-ai-app/Components/Sidebar.ascx](../moodify-ai-app/Components/Sidebar.ascx)
  - [ ] Footer alanında profil avatar `<img id="sidebarUserAvatar">` ve `<span id="sidebarUserName">` slot'ları olduğundan emin ol.
- [ ] **[MODIFY]** [moodify-ai-app/Components/ChatArea.ascx](../moodify-ai-app/Components/ChatArea.ascx)
  - [ ] Boş chat hero alanına `<div id="moodBadgesContainer"></div>` ekle.

#### 1.B.4 Frontend Kabul Kriterleri (Aşama 1)

- [ ] 3G simulated network'te skeleton loader algılanan performansı artırıyor.
- [ ] Tema geçişi `prefers-reduced-motion: reduce` ayarı açıkken animasyonsuz çalışıyor.
- [ ] Silme aksiyonu modal onayı olmadan tetiklenmiyor (yanlışlıkla tıklama koruması).
- [ ] Chrome, Edge, Firefox son sürümlerinde glassmorphism düzgün render oluyor.

---

## 🎵 Aşama 2: Şarkı Düzenleme & Özel Kapak Görseli

**Kapsam:** Eşleşen şarkıları silme/değiştirme, GDI+ ile AI tema bazlı kapak görseli üretip Spotify'a yükleme.

---

### 2.A — BACKEND GÖREVLERİ

#### 2.A.1 Spotify Service

- [ ] **[MODIFY]** [moodify-ai-app/Services/SpotifyService.cs](../moodify-ai-app/Services/SpotifyService.cs)
  - [ ] `Task<List<SpotifyTrack>> SearchTracksMultiAsync(string accessToken, string query, int limit = 5)`
    - [ ] `GET https://api.spotify.com/v1/search?type=track&limit={limit}&q={query}` çağrısı.
    - [ ] Sonuçlar `SpotifyTrack` POCO'ya map edilir (`uri, name, artist, album, durationMs, albumImage`).
    - [ ] Boş query veya 401 token'da `EmptyList()` döner; loglama NLog `Warn`.
  - [ ] `Task<bool> UploadPlaylistCoverImageAsync(string accessToken, string playlistId, string base64Jpeg)`
    - [ ] `PUT https://api.spotify.com/v1/playlists/{playlistId}/images` (Content-Type: `image/jpeg`, Body: ham Base64 string).
    - [ ] **256 KB sınırı** Spotify zorunlu — `base64Jpeg.Length > 256_000` ise compress fallback veya throw.
  - [ ] `string GenerateAbstractCoverImage(string playlistName, string themeName)`
    - [ ] `System.Drawing` (GDI+) ile **500x500** bitmap oluşturulur:
      - Arka plan: tema renkleri arası `LinearGradientBrush`.
      - 3-5 yarı saydam geometrik şekil (Ellipse + Polygon) rastgele konumda.
      - Alt-orta hizada playlist ismi (max 2 satır, `Bold 28pt`).
      - Sağ üstte küçük "Moodify AI" watermark (`8pt`, `#FFFFFF66`).
    - [ ] JPEG encoder (quality 85) ile `MemoryStream` → Base64 string döner.
    - [ ] `IDisposable` kaynakları `using` ile yönet (`Graphics`, `Bitmap`, `Brush`).

> ⚠️ **GDI+ Notu:** ASP.NET (Web Forms) `System.Drawing` referansı zaten mevcuttur, ancak Azure App Service Linux'ta GDI+ çalışmaz. Production hedefi Linux ise `SkiaSharp` alternatifi düşünülmeli — bu kararı Aşama 2 başlamadan ekiple netleştir.

#### 2.A.2 ChatService — Otomatik Kapak Akışı

- [ ] **[MODIFY]** [moodify-ai-app/Services/ChatService.cs](../moodify-ai-app/Services/ChatService.cs)
  - [ ] `SavePlaylistToSessionAsync` veya `ExecutePlaylistCreationAsync` SONRASI:
    1. `GenerateAbstractCoverImage(playlistName, moodTheme)` çağır.
    2. `UploadPlaylistCoverImageAsync(...)` ile Spotify'a yükle.
    3. Hata olursa **akışı bozma** (kapak opsiyonel) — sadece `Warn` logla.

#### 2.A.3 Controller (API) Katmanı

- [ ] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyController.ashx.cs](../moodify-ai-app/Controllers/SpotifyController.ashx.cs)
  - [ ] `GET /api/spotify/search?q={query}&limit=5`
    - Auth + Spotify bağlantısı zorunlu.
    - `403` Spotify bağlı değilse, `429` rate limit, `200` JSON liste.
    - Rate limit: 30/60sn / kullanıcı.
  - [ ] `RouteConfig.cs` içine route ekle.

#### 2.A.4 DTO Güncellemeleri

- [ ] **[NEW]** `DTOs/Spotify/SpotifyTrack.cs` (yoksa) — `Uri, Name, Artist, Album, DurationMs, AlbumImageUrl` alanları.
- [ ] **[NEW]** `DTOs/Spotify/SpotifySearchResponse.cs` — `IReadOnlyList<SpotifyTrack> Tracks`.

#### 2.A.5 Backend Kabul Kriterleri (Aşama 2)

- [ ] Üretilen kapak Spotify'a yüklendiğinde `Get Playlist` endpoint'i yeni image URL'i döner.
- [ ] `GenerateAbstractCoverImage` belleksizinti yapmıyor (`dotMemory`/`PerfView` ile spot check).
- [ ] 256 KB üstü görseller engelleniyor (manuel test: çok uzun playlist ismi).
- [ ] Sosyal/profesyonel **isim escape** (XSS değil ama Spotify tarafı):
   - playlistName içinde emoji, RTL karakterleri varsa GDI+ doğru çiziyor.

---

### 2.B — FRONTEND GÖREVLERİ

#### 2.B.1 CSS

- [ ] **[MODIFY]** [moodify-ai-app/styles/playlist-panel.css](../moodify-ai-app/styles/playlist-panel.css)
  - [ ] `.track-row.editable` — hover'da `cursor: pointer`, sağ tarafta sil ikonu görünür.
  - [ ] `.track-search-popover` — `.track-row` altına `position: absolute` açılan glassmorphic popover.
  - [ ] `.track-search-popover .result-item` — küçük albüm kapağı + isim + artist tek satır.

#### 2.B.2 JavaScript — `playlist-panel.js` & `chat.js`

- [ ] **[MODIFY]** [moodify-ai-app/Scripts/playlist-panel.js](../moodify-ai-app/Scripts/playlist-panel.js)
  - [ ] Şarkı listesi render'ında her satıra `<button class="remove-track">✕</button>` ekle.
  - [ ] Satır tıklanınca `openSearchPopover(trackRowEl, currentQuery)` çağır.
  - [ ] `openSearchPopover`:
    - [ ] Default sorgu = `currentTrack.name + ' ' + currentTrack.artist`.
    - [ ] 300 ms debounce input.
    - [ ] `GET /api/spotify/search?q=...&limit=5` çağrısı.
    - [ ] Sonuç listesi render et; tıklanan sonuç → `currentTrack.uri/name/artist` güncellenir, popover kapanır, satır yeniden çizilir.
  - [ ] **State Yönetimi:** Draft playlist objesinde URI değişikliği persist edilmeli (`PATCH` endpoint yoksa, `execute-action` çağrısında güncel liste gönderilir).
  - [ ] **Sil Butonu:** Listeyi yerel olarak filtrele, save isteğinde güncel liste gönderilir.

#### 2.B.3 Frontend Kabul Kriterleri (Aşama 2)

- [ ] Popover ekran sağına yakın açıldığında sağa taşmıyor (auto-flip).
- [ ] Klavye navigasyonu: `Esc` popover'i kapatır, ↑↓ ile gezilir, `Enter` seçer.
- [ ] Tüm değişikliklerden sonra "Spotify'a Kaydet" butonu güncel listeyi gönderiyor.

---

## 🚀 Aşama 3: Uygulama İçi Oynatıcı & Sosyal Paylaşım

**Kapsam:** Spotify Web Playback SDK, AI Regenerate, html2canvas Social Card.

---

### 3.A — BACKEND GÖREVLERİ

#### 3.A.1 Token Endpoint

- [ ] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyController.ashx.cs](../moodify-ai-app/Controllers/SpotifyController.ashx.cs)
  - [ ] `GET /api/spotify/token`
    - Auth zorunlu.
    - Kullanıcının refresh_token'ı ile access_token üret (var olan refresh akışını kullan).
    - Yanıt: `{ accessToken: "...", expiresIn: 3600 }`.
    - **GÜVENLİK:** Token'ı **sadece bağlı (connected) kullanıcıya** dön; bağlı değilse `403`.
    - Loglamada **token'ı asla logla**.
  - [ ] Rate limit: 20/60sn / kullanıcı (SDK reconnect spam'ini önle).

#### 3.A.2 Regenerate Akışı

- [ ] **[MODIFY]** [moodify-ai-app/Controllers/ChatController.ashx.cs](../moodify-ai-app/Controllers/ChatController.ashx.cs)
  - [ ] `POST /api/chat/regenerate`
    - Body: `{ messageId: "<last AI message id>" }`.
    - Aksiyon:
      1. AI mesajını + ona bağlı draft playlist'i (varsa) sil.
      2. Son user mesajını al, AI'a tekrar gönder (`/api/chat/send` mantığını çağır).
      3. SSE stream başlat.
    - **Idempotency:** Frontend hızlı çift tıklarsa, 5 saniye içinde aynı `messageId` için ikinci istek `409 Conflict`.

#### 3.A.3 AiService

- [ ] **[MODIFY]** [moodify-ai-app/Services/AiService.cs](../moodify-ai-app/Services/AiService.cs)
  - [ ] Regenerate çağrılarında "lütfen önceki öneriden farklı şarkılar seç" hint'i ekle.

#### 3.A.4 Backend Kabul Kriterleri (Aşama 3)

- [ ] Token endpoint Postman'de auth olmadan çağrıldığında `401` döner.
- [ ] Regenerate sonrası eski AI mesajı DB'de yok, yeni mesaj ID farklı.
- [ ] Aynı oturumda 10 ardışık regenerate stress testi bellek sızdırmıyor.

---

### 3.B — FRONTEND GÖREVLERİ

#### 3.B.1 Web Playback SDK Entegrasyonu

- [ ] **[MODIFY]** [moodify-ai-app/Scripts/playlist-panel.js](../moodify-ai-app/Scripts/playlist-panel.js)
  - [ ] SDK'yı **lazy load** et (kullanıcı playlist paneline ilk kez göz attığında):
    ```js
    function loadSpotifySdk() {
      if (window.Spotify) return Promise.resolve();
      return new Promise((res) => {
        const s = document.createElement('script');
        s.src = 'https://sdk.scdn.co/spotify-player.js';
        s.onload = () => { window.onSpotifyWebPlaybackSDKReady = res; };
        document.head.appendChild(s);
      });
    }
    ```
  - [ ] `GET /api/spotify/token` ile token al, `new Spotify.Player({ ... })` ile başlat.
  - [ ] Event listener'lar:
    - `ready` → `device_id` sakla.
    - `player_state_changed` → progress bar, track info, play/pause ikon güncelle.
    - `authentication_error` → fallback iframe'e dön + kullanıcıya uyarı.
    - `account_error` (Premium değil) → fallback iframe + tooltip "Premium gerekli".
  - [ ] Kontrol butonları: Play/Pause, Next, Prev, Volume slider, Progress bar (drag-to-seek).

#### 3.B.2 Fallback iframe

- [ ] SDK başlatılamazsa eski `<iframe src="https://open.spotify.com/embed/playlist/...">` görünür.
- [ ] Fallback nedeni kullanıcıya küçük bilgi mesajı: "Spotify Premium ile uygulama içinde tam kontrol".

#### 3.B.3 CSS — Oynatıcı

- [ ] **[MODIFY]** [moodify-ai-app/styles/playlist-panel.css](../moodify-ai-app/styles/playlist-panel.css)
  - [ ] `.web-player` — alt sabit panel (bottom: 0), backdrop blur.
  - [ ] `.web-player .progress` — drag handle stilleri.
  - [ ] `.web-player .vol` — yatay slider, küçük ikon.

#### 3.B.4 Regenerate Butonu

- [ ] **[MODIFY]** [moodify-ai-app/Scripts/chat.js](../moodify-ai-app/Scripts/chat.js)
  - [ ] Her AI mesaj balonunun altına `<button class="msg-action regenerate">🔄 Yeniden Dene</button>` ekle.
  - [ ] Click → `POST /api/chat/regenerate` → SSE stream tekrar bağla.
  - [ ] Loading state'i: buton disable, küçük spinner.

#### 3.B.5 Social Card Export

- [ ] **[NEW]** [moodify-ai-app/Scripts/social-card.js](../moodify-ai-app/Scripts/social-card.js)
  - [ ] `html2canvas` CDN'den lazy load (`https://cdnjs.cloudflare.com/ajax/libs/html2canvas/1.4.1/html2canvas.min.js`).
  - [ ] `openShareModal({ moodTheme, playlistName, tracks })` fonksiyonu:
    - [ ] Glassmorphic modal aç.
    - [ ] İçeride 1080×1350 (Instagram Story 4:5) önizleme: arka plan = mood tema gradient, üstte "Moodify AI" wordmark, ortada playlist ismi, alta ilk 5 şarkı listesi.
    - [ ] "PNG olarak indir" butonu → `html2canvas` ile canvas → `canvas.toBlob` → `<a download>` tetikle.
    - [ ] "Spotify Linkini Kopyala" butonu → `navigator.clipboard.writeText(playlistUrl)`.
- [ ] AI mesaj altındaki `📤 Paylaş` butonuna bind et.

#### 3.B.6 Frontend Kabul Kriterleri (Aşama 3)

- [ ] Premium Spotify hesabıyla play/pause/seek sorunsuz çalışıyor.
- [ ] Free hesapta iframe fallback otomatik tetikleniyor, kullanıcıya bilgi notu görünüyor.
- [ ] Regenerate butonu aynı saniye içinde iki kez tıklanırsa ikincisi disable kalıyor.
- [ ] Sosyal kart PNG olarak indirildiğinde mood teması gradient'i ve fontlar Retina/4K ekranda blur olmuyor (2x scale).

---

## 🔁 Çapraz Kesişim Görevleri (Cross-Cutting)

> Tüm aşamalara yayılı, herhangi birinde başlanmalı.

### CC.1 Erişilebilirlik (a11y)

- [ ] Tüm yeni butonlara `aria-label` ekle.
- [ ] Mood rozetleri, oynatıcı kontrolleri, social card modalı klavyeyle tam erişilebilir.
- [ ] Renk kontrast oranları WCAG AA (≥4.5:1).

### CC.2 Performans

- [ ] Lighthouse skoru >90 (Performance + Accessibility).
- [ ] SDK ve html2canvas **lazy** yüklendi.
- [ ] CSS animasyonları `transform`/`opacity` üzerinden (layout thrash yok).

### CC.3 Güvenlik

- [ ] Yeni endpoint'ler için **rate limit** tanımlandı.
- [ ] `/api/spotify/token` access token'ı **client'a açıkça** dönüyor — sadece SDK için, log/cache yok.
- [ ] CSP başlığı SDK + html2canvas CDN'lerini whitelist'e ekle:
  ```
  script-src 'self' https://sdk.scdn.co https://cdnjs.cloudflare.com;
  ```
- [ ] Cover image yüklerken **sadece kendi playlist'lerine** yazma kontrolü (Spotify zaten yapıyor ama loglu doğrula).

### CC.4 Loglama & Gözlemlenebilirlik

- [ ] Her yeni endpoint NLog `Info` (başarı) + `Warn`/`Error` (hata) yazıyor.
- [ ] Spotify API'den dönen 4xx/5xx'leri ayrıca sayım metriği olarak topla (basit counter).
- [ ] Correlation ID'lerini frontend'den `X-Request-Id` ile yolla, backend log'a koy.

### CC.5 Dokümantasyon

- [ ] [docs/api.md](../docs/api.md) → 5 yeni endpoint (request/response örnek payload).
- [ ] [docs/architecture.md](../docs/architecture.md) → SDK + GDI+ + Social Card akış diyagramları.
- [ ] [docs/install.md](../docs/install.md) → yeni Spotify scope ekleme adımları.
- [ ] [docs/release-notes-v2.md](../docs/release-notes-v2.md) → her aşama bitiminde madde ekle.

### CC.6 Testler

- [ ] Manuel QA scripti (her aşama için adımlar).
- [ ] (Opsiyonel) `xUnit` ile `SpotifyService.GenerateAbstractCoverImage` golden file testi.
- [ ] (Opsiyonel) Frontend için Playwright smoke test (login → mood badge → AI yanıtı geldi → tema değişti).

---

## ✅ QA Matrisi ve Kabul Testleri

| # | Senaryo | Aşama | Beklenen Sonuç |
|---|---------|-------|----------------|
| 1 | Sidebar'da bir oturuma hover → 🗑️ ikonu görünür → tıklanıp onaylanır | 1 | Oturum listeden kalkar, DB cascade çalışır, yeni oturum yüklenir |
| 2 | Boş chat'te "🔥 Enerji Patlaması" rozetine tıklanır | 1 | Mesaj otomatik gönderilir, AI yanıtı geldiğinde arka plan turuncu degrade'e geçer |
| 3 | Spotify bağlandıktan sonra sidebar footer | 1 | Gerçek profil resmi + display name görünür |
| 4 | Yavaş ağda yeni oturum açılır | 1 | Skeleton bubble'lar parlar, fetch sonrası gerçek mesajlar yerleşir |
| 5 | Playlist hazırlık ekranında bir şarkıya tıklanır → farklı isim aratılır | 2 | Popover açılır, 5 sonuç gelir, biri seçilince URI ve isim güncellenir |
| 6 | "Spotify'a Kaydet" → playlist Spotify'da açılır | 2 | Üzerinde playlist ismi yazan custom GDI+ kapak görünür |
| 7 | Spotify Premium hesapla play tuşuna basılır | 3 | Şarkı tarayıcıda direkt çalar, progress bar ilerler, seek çalışır |
| 8 | Free hesapla aynı işlem | 3 | iframe fallback yüklenir, "Premium gerekli" tooltipi görünür |
| 9 | AI mesajının altındaki 🔄 butonu tıklanır | 3 | Eski yanıt silinir, yeni stream başlar, alternatif şarkılar gelir |
| 10 | 📤 Paylaş tıklanır | 3 | Mood temasında glassmorphic kart açılır, PNG olarak indirilebilir |

---

## 🚢 Release Checklist

### Pre-Release

- [ ] Tüm aşamaların kabul kriterleri ✅.
- [ ] `.env.example` güncel ve [docs/install.md](../docs/install.md) ile tutarlı.
- [ ] SQL migrations sıralı uygulanabiliyor (clean DB üzerinde test).
- [ ] Spotify scope'ları production app'inde de güncel.
- [ ] CSP başlığı dahil edildi.

### Release

- [ ] `feat/premium-upgrade` → `main` PR açıldı, code review tamamlandı.
- [ ] `git tag v2.0.0` (semver).
- [ ] Release notes [docs/release-notes-v2.md](../docs/release-notes-v2.md) yayınlandı.

### Post-Release

- [ ] 24 saat boyunca NLog hata grafiği izlendi (yeni endpoint'lerde error rate <1%).
- [ ] Spotify API rate-limit uyarısı yok.
- [ ] Kullanıcı geri bildirimleri (mood badge tıklama, social card paylaşımı) basit telemetri ile sayılır.

---

> **Not (Lead'den):** Aşama 2'deki GDI+ kararı kritik. Eğer hedef production platformu Linux ise `SkiaSharp`'a geçişi Aşama 2 başlamadan netleştirmeliyiz. Aşama 3'teki Web Playback SDK testleri **sadece Premium hesapla** mümkün; QA'da bu hesabı önceden hazırlatın.
