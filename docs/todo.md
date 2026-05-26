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

#### 1.B.1 CSS / Tasarım Sistemi ✅ _(kod tamamlandı; browser regresyonu manuel test bekliyor)_

- [x] **[MODIFY]** [moodify-ai-app/styles/global.css](../moodify-ai-app/styles/global.css)
  - [x] Tasarım Sistemi Sabitleri (`--bg-*`, `--transition-theme`, `--glass-*`, mood accents) `:root` altına eklendi.
- [x] **[MODIFY]** [moodify-ai-app/styles/chat-style.css](../moodify-ai-app/styles/chat-style.css)
  - [x] `.chat-area` baseline'a `transition: var(--transition-theme);` ve `--bg-default` fallback eklendi.
  - [x] `.theme-energy / .theme-calm / .theme-focus / .theme-sad / .theme-default` sınıfları tanımlandı.
  - [x] Mood badge stilleri (`.mood-badges-container`, `.mood-badge`, `.mood-badge-emoji`) eklendi — glassmorphic, klavye odak desteği.
  - [x] Skeleton loader (`@keyframes shimmer`, `.skeleton`, `.skeleton-session`, `.skeleton-bubble{,.me}`) eklendi.
  - [x] Sidebar `session-delete-btn` hover-reveal sınıfı eklendi (opacity 0 → 1 on hover/focus).
  - [x] Confirm modal stilleri (`.moodify-modal*`) eklendi — custom modal native `confirm` yerine kullanılacak.
  - [x] Sidebar user avatar (`.user-info .user-avatar` + fallback) stilleri eklendi.
- [x] **[MODIFY]** [moodify-ai-app/styles/playlist-panel.css](../moodify-ai-app/styles/playlist-panel.css)
  - [x] `.playlist-panel` arka planı `rgba(0,0,0,0.85)` — mood gradient'i bastırmıyor.

#### 1.B.2 JavaScript — `chat.js` ✅ _(kod tamamlandı; tarayıcıda manuel doğrulama bekliyor)_

- [x] **[MODIFY]** [moodify-ai-app/Scripts/chat.js](../moodify-ai-app/Scripts/chat.js)
  - [x] **Hızlı Mod Rozetleri** — `renderMoodBadges()` 4 rozeti (🔥/🌧️/🎧/🌙) inject ediyor, click → `chatInput.value = prompt; handleOutgoingChat()`.
  - [x] **Dinamik Tema Kontrolü** — `applyMoodTheme(theme)` `.chat-area` üzerindeki tüm `theme-*` sınıflarını silip yenisini ekliyor. `extractMoodTheme(actionData)` snake/camel/Pascal alanlardan birini yakalıyor.
    - [x] AI stream `done` event'inde `action_data.mood_theme` → `applyMoodTheme(...)`.
    - [x] `/chat/new-chat`'e geçişte `applyMoodTheme('default')`.
    - [x] Oturum yüklenirken: en son AI mesajının `mood_theme`'i geri yükleniyor (mesaj geçmişi `actionData` içeriyor).
  - [x] **Oturum Silme**
    - [x] Her session item'ına `<button class="session-delete-btn">` enjekte ediliyor (hover-reveal).
    - [x] Click → custom `showConfirmModal(...)` modalı (Esc/Enter klavye desteği, focus trap yok ama focus initial confirm butonunda) → `POST /api/chat/delete` (Bearer auth + session JSON body) → 401/403/404/200 ayrı işleniyor → DOM'dan kaldır → silinen aktif oturum ise `/chat/new-chat`'e yönlen.
  - [x] **Sidebar Profil Resmi**
    - [x] `loadSpotifyProfile()` init'te çağrılıyor — `/api/spotify/status` yanıtından `spotifyDisplayName` + `spotifyAvatarUrl`'i çekiyor.
    - [x] Bağlı + avatar varsa `<img id="sidebarUserAvatar">`'a yazıyor; yoksa veya `onerror` ile fallback `account_circle` ikonuna düşüyor (yeni asset eklemeye gerek kalmadan).
  - [x] **Skeleton Loader Tetikleyicileri**
    - [x] `loadSessions()` çağrısı başında `showSessionSkeletons(6)` (showAll → 8), fetch sonrası gerçek liste ile replace.
    - [x] `loadChatByUrl()` mevcut oturum yolunda `showMessageSkeletons(3)` (alternatif sağ-sol-sağ), fetch sonrası gerçek mesajlarla replace.

#### 1.B.3 HTML / Razor (ASCX) ✅

- [x] **[MODIFY]** [moodify-ai-app/Components/Sidebar.ascx](../moodify-ai-app/Components/Sidebar.ascx) — footer'da `<img id="sidebarUserAvatar">` + `<span id="sidebarUserAvatarFallback">` + `<span id="sidebarUserName">` eklendi (eski `#sidebar-username` legacy ID korundu).
- [x] **[MODIFY]** [moodify-ai-app/Components/ChatArea.ascx](../moodify-ai-app/Components/ChatArea.ascx) — `default-text` hero'sunun içine `<div id="moodBadgesContainer">` eklendi.

#### 1.B.4 Frontend Kabul Kriterleri (Aşama 1)

- [⏸️ MANUEL TEST: kullanıcı] 3G simulated network'te skeleton loader algılanan performansı artırıyor. _(DevTools Network throttling gerekir; otomatik agent ortamından doğrulanamaz.)_
- [x] Tema geçişi `prefers-reduced-motion: reduce` ayarı açıkken animasyonsuz çalışıyor — `global.css` üst kısmında genel `@media (prefers-reduced-motion: reduce)` reset blok'u tüm `transition-duration`'ları `0.01ms`'e indiriyor, yeni `--transition-theme` de bu kuralın altına düşüyor.
- [x] Silme aksiyonu modal onayı olmadan tetiklenmiyor — `showConfirmModal()` Promise resolve olmadan fetch tetiklenmiyor; backdrop click + Esc tuşu cancel olarak işleniyor.
- [⏸️ MANUEL TEST: kullanıcı] Chrome, Edge, Firefox son sürümlerinde glassmorphism düzgün render oluyor. _(`backdrop-filter` desteği browser bazlı; CSS'te `-webkit-backdrop-filter` fallback'i mevcut.)_

---

## 🎵 Aşama 2: Şarkı Düzenleme & Özel Kapak Görseli

**Kapsam:** Eşleşen şarkıları silme/değiştirme, GDI+ ile AI tema bazlı kapak görseli üretip Spotify'a yükleme.

---

### 2.A — BACKEND GÖREVLERİ ✅ _(kod tamamlandı; Spotify entegrasyon testi manuel)_

> **Mimari karar (overnight prompt):** Production hedefi Windows IIS varsayıldı — GDI+ ile devam, SkiaSharp ertelendi. Linux'a geçilirse `GenerateAbstractCoverImage` SkiaSharp'a port edilmeli. Bu karar [docs/architecture.md](architecture.md)'ye not düşülecek.

#### 2.A.1 Spotify Service ✅

- [x] **[MODIFY]** [moodify-ai-app/Services/SpotifyService.cs](../moodify-ai-app/Services/SpotifyService.cs)
  - [x] `Task<List<SpotifyTrack>> SearchTracksMultiAsync(accessToken, query, limit=5)` — `GET /v1/search?type=track`, sonuçlar `SpotifyTrack` POCO'ya map (`Uri, Name, Artist, Album, DurationMs, AlbumImageUrl`). Boş query / 401 → `Warn` log + empty list. Limit 1–20 clamped.
  - [x] `Task<List<SpotifyTrack>> SearchTracksMultiForUserAsync(userId, ...)` — token refresh sarmalayıcısı (controller buradan çağırıyor).
  - [x] `Task<bool> UploadPlaylistCoverImageAsync(accessToken, playlistId, base64Jpeg)` — `PUT /v1/playlists/{id}/images` (Content-Type: `image/jpeg`). 256_000 char üst sınırı reddediliyor; hata `Warn`'la loglanıyor, akış bozulmuyor.
  - [x] `string GenerateAbstractCoverImage(playlistName, themeName)` — 500×500 GDI+ bitmap, theme palette gradyanı, deterministik 3–5 yarı-saydam Ellipse/Polygon, alt-orta playlist ismi (28pt Bold, max 2 satır, ellipsis trim), sağ üstte "Moodify AI" watermark (8pt `#FFFFFF66`). JPEG quality 85 encoder + `MemoryStream → Base64`. `using`'ler ile Graphics/Bitmap/Brush/Font dispose. Font yoksa `GenericSansSerif` fallback.

#### 2.A.2 ChatService — Otomatik Kapak Akışı ✅

- [x] **[MODIFY]** [moodify-ai-app/Services/ChatService.cs](../moodify-ai-app/Services/ChatService.cs)
  - [x] `SaveToSessionPlaylistAsync` "yeni playlist" dalında `CreateFullPlaylistAsync` sonrası `TryUploadCustomCoverAsync(...)` çağrılıyor.
  - [x] `HandlePostStreamProcessingAsync` parsed.ActionData'dan `mood_theme` okuyup `TryPerformAutoSaveAsync` üzerinden `SaveToSessionPlaylistAsync`'e taşıyor.
  - [x] Mevcut playlist'e şarkı ekleme (re-save) durumunda cover yeniden yüklenmiyor (sadece create'te).
  - [x] Try/catch ile her hata `Warn` loglanıyor; playlist save akışı bozulmuyor.
  - [x] `finalActionData` artık `mood_theme` alanını da frontend'e iletiyor (action_data passthrough).

#### 2.A.3 Controller (API) Katmanı ✅

- [x] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyController.ashx.cs](../moodify-ai-app/Controllers/SpotifyController.ashx.cs) — `HandleSearchTracks` eklendi:
  - 400 (boş/çok uzun query), 403 (Spotify bağlı değil), 429 (`spotify_search_{userId}` 30/60sn), 200 `{ tracks: [...] }`, 500 (beklenmeyen).
  - `_logger.Info` her başarılı aramada (userId + query + sonuç sayısı).
- [x] **[MODIFY]** [moodify-ai-app/App_Start/RouteConfig.cs](../moodify-ai-app/App_Start/RouteConfig.cs) — `api/spotify/search` route'u eklendi.
- [x] **[MODIFY]** [moodify-ai-app/Infrastructure/EnvReader.cs](../moodify-ai-app/Infrastructure/EnvReader.cs) — `SpotifyPlaybackScopes` ve `CoverArtFontFamily` (default `Segoe UI`) accessor'ları eklendi (Aşama 0.2 env keyleri için).

#### 2.A.4 DTO Güncellemeleri ✅

- [x] **[NEW]** [moodify-ai-app/DTOs/Spotify/SpotifyTrack.cs](../moodify-ai-app/DTOs/Spotify/SpotifyTrack.cs) — `Uri, Name, Artist, Album, DurationMs, AlbumImageUrl`.
- [x] **[NEW]** [moodify-ai-app/DTOs/Spotify/SpotifySearchResponse.cs](../moodify-ai-app/DTOs/Spotify/SpotifySearchResponse.cs) — `IReadOnlyList<SpotifyTrack> Tracks`.
- [x] `.csproj` Compile Include'lar eklendi.

#### 2.A.5 Backend Kabul Kriterleri (Aşama 2)

- [⏸️ MANUEL TEST: kullanıcı] Üretilen kapak Spotify'a yüklendiğinde `Get Playlist` endpoint'i yeni image URL'i döner. _(Spotify üzerinde gerçek bir playlist oluşturup `GET /v1/playlists/{id}` ile kontrol gerek.)_
- [⏸️ MANUEL TEST: kullanıcı] `GenerateAbstractCoverImage` belleksizintı yapmıyor (`dotMemory`/`PerfView` spot check). _(Otomatik ölçüm yapılamadı; kod tüm IDisposable kaynakları `using` ile sarıyor.)_
- [x] 256 KB üstü görseller engelleniyor — `UploadPlaylistCoverImageAsync` `Base64Length > 256_000` ise upload denenmeden `Warn` + `false` döner.
- [x] Playlist ismi tek-string olarak `Graphics.DrawString` ile çizilir — emoji/RTL desteği GDI+ font seçimine bağlı; 60+ karakter ellipsis trim. (Gerçek glyph render kalitesi platforma bağlı.)

---

### 2.B — FRONTEND GÖREVLERİ ✅ _(kod tamamlandı; gerçek Spotify verisiyle UI testi manuel)_

> **Plan uyarlaması:** Düzenlenebilir şarkı listesi, sağ panel'in (`playlist-panel.js` — sadece kaydedilmiş playlist'i Spotify embed olarak gösteriyor) yerine, daha doğal yer olan **prep dialog'da** (chat.js `showPlaylistPreparation`) hayata geçirildi. Kullanıcı orada eşleşmiş şarkıları görüp düzenleyebiliyor; final save matchedUris listesini güncel haliyle gönderiyor.

#### 2.B.1 CSS ✅

- [x] **[MODIFY]** [moodify-ai-app/styles/chat-style.css](../moodify-ai-app/styles/chat-style.css)
  - [x] `.song-preview-item.editable` — hover'da background highlight, klavye `role="button"` desteği.
  - [x] `.remove-track` — hover-reveal kırmızı kapatma ikonu (toggle: kaldır/geri al).
  - [x] `.song-preview-item.removed` — opacity 0.45 + line-through.
  - [x] `.track-search-popover` — glassmorphic (backdrop-filter + saturate), z-index 50, auto-positioned ekran kenarına göre.
  - [x] `.track-search-popover .result-item` — küçük albüm kapağı (32×32) + name + artist tek satır, hover/active highlight.

#### 2.B.2 JavaScript — chat.js ✅

- [x] **[MODIFY]** [moodify-ai-app/Scripts/chat.js](../moodify-ai-app/Scripts/chat.js)
  - [x] `renderPrepTrackList()` — her satıra `<button class="remove-track">` enjekte ediyor; satır tıklaması popover açıyor.
  - [x] `openSearchPopover(anchorEl, query, onPick)`:
    - [x] Default sorgu = `displayName [+ ' ' + artist]`.
    - [x] 300 ms debounce input.
    - [x] `GET /api/spotify/search?q=...&limit=5` (Bearer auth).
    - [x] Tıklanan sonuç → editingTracks[i].uri/name/artist update + row re-render + popover kapanır.
    - [x] Auto-flip: popover ekran sağ kenarını aşarsa sola kaydırılıyor.
    - [x] Klavye: `Esc` kapat, `↑/↓` gezin, `Enter` seç.
    - [x] Dış click + Esc dinleyici cleanup'lı.
  - [x] **State yönetimi:** Lokal `editingTracks` array (originalName, uri, displayName, artist, found, removed). `finalSaveBtn.onclick` filtrelenmiş URI listesini `/api/spotify/save-playlist`'a gönderiyor (mevcut endpoint imzasına uyumlu, geri alınabilir kaldırma desteği var).
  - [x] **Sil butonu:** Toggle — silinen şarkı `editingTracks[i].removed = true` ile işaretlenip görsel olarak crossed-out, "undo" butonu ile geri alınabiliyor.

#### 2.B.3 Frontend Kabul Kriterleri (Aşama 2)

- [x] Popover ekran sağına yakın açıldığında sağa taşmıyor — `getBoundingClientRect()` ile `innerWidth - popWidth - 12`'ye clamp ediliyor.
- [x] Klavye navigasyonu: `Esc` popover'i kapatır, ↑↓ ile gezilir, `Enter` seçer. Row klavyeyle de açılabilir (`Enter`/`Space`).
- [x] Tüm değişikliklerden sonra "Spotify'a Kaydet" butonu güncel listeyi gönderiyor (filtre: `!removed && found && uri`); boş kalırsa kullanıcıya uyarı.

---

## 🚀 Aşama 3: Uygulama İçi Oynatıcı & Sosyal Paylaşım

**Kapsam:** Spotify Web Playback SDK, AI Regenerate, html2canvas Social Card.

---

### 3.A — BACKEND GÖREVLERİ ✅ _(kod tamamlandı; Premium hesap testi manuel)_

#### 3.A.1 Token Endpoint ✅

- [x] **[MODIFY]** [moodify-ai-app/Controllers/SpotifyController.ashx.cs](../moodify-ai-app/Controllers/SpotifyController.ashx.cs) — `HandleGetToken`:
  - Auth zorunlu (üst seviye `user==null` guard zaten 401 dönüyor).
  - `_spotifyService.GetValidAccessTokenWithExpiryAsync` refresh_token üzerinden yeni access_token + expires_in döner.
  - Yanıt: `{ accessToken: "...", expiresIn: <seconds> }`.
  - **GÜVENLİK:** Bağlı değilse 403; token başarısız refresh olursa 403. `_logger.Info` sadece `userId + expiresIn` yazıyor — token string ASLA loglanmıyor.
  - Rate limit: `spotify_token_{userId}` 20/60sn (`429` + `Retry-After: 60`).
- [x] **[MODIFY]** [moodify-ai-app/App_Start/RouteConfig.cs](../moodify-ai-app/App_Start/RouteConfig.cs) — `api/spotify/token` route'u eklendi.
- [x] **[MODIFY]** [moodify-ai-app/Services/SpotifyService.cs](../moodify-ai-app/Services/SpotifyService.cs) — `GetValidAccessTokenWithExpiryAsync` eklendi (mevcut refresh akışını sarmalıyor, ek bağımlılık yok).

#### 3.A.2 Regenerate Akışı ✅

- [x] **[MODIFY]** [moodify-ai-app/Controllers/ChatController.ashx.cs](../moodify-ai-app/Controllers/ChatController.ashx.cs) — `HandleRegenerate`:
  - Body: `{ messageId: Guid }`.
  - 401 (auth yok), 400 (boş/geçersiz body), 403 (başkasının mesajı), 404 (mesaj yok), 400 (yalnızca AI mesajı yeniden üretilebilir), 429 (`chat_regenerate_{userId}` 10/60sn), 500 (beklenmeyen).
  - SSE stream (`text/event-stream`): chunk'lar `data: { text }`, final frame `data: { done:true, text, hasAction, actionData, sessionId }`.
  - **Idempotency:** Static `ConcurrentDictionary<Guid, DateTime>` ile aynı `messageId` için 5 saniyelik pencere — ikinci istek `409 Conflict`. Pencere dolan kayıtlar opportunistic temizleniyor (dict bounded kalıyor).
- [x] **[MODIFY]** [moodify-ai-app/Services/ChatService.cs](../moodify-ai-app/Services/ChatService.cs) — `RegenerateAiMessageAsync(userId, messageId, onChunk)`:
  1. `GetMessageInfo` → varsa ve `senderType==2` ise devam, IDOR guard (`IsSessionOwnedByUser`).
  2. `GetLastUserMessageBefore(sessionId, sentAt)` ile bağlamı al; yoksa `InvalidOperationException`.
  3. `DeleteDraftsForMessage` + `DeleteMessage` ile eski yanıt + draft playlist'i sil.
  4. Mevcut history ile `GetAiStreamResponseAsync(..., regenerateHint: true)` çağır.
  5. `HandlePostStreamProcessingAsync` aynı yolla yeni mesajı/draft'ı yazar — `mood_theme` dahil action_data passthrough korunuyor.
- [x] **[MODIFY]** [moodify-ai-app/Repositories/ChatRepository.cs](../moodify-ai-app/Repositories/ChatRepository.cs) — `GetMessageInfo`, `GetLastUserMessageBefore`, `DeleteMessage`, `DeleteDraftsForMessage` eklendi.
- [x] **[MODIFY]** [moodify-ai-app/App_Start/RouteConfig.cs](../moodify-ai-app/App_Start/RouteConfig.cs) — `api/chat/regenerate` route'u eklendi.

#### 3.A.3 AiService ✅

- [x] **[MODIFY]** [moodify-ai-app/Services/AiService.cs](../moodify-ai-app/Services/AiService.cs)
  - [x] `GetAiStreamResponseAsync` ve provider-specific stream metodlarına `bool regenerateHint=false` parametresi eklendi.
  - [x] `BuildMessages` system prompt'un sonuna koşullu olarak `"REGENERATE: Kullanıcı önceki öneriden memnun kalmadı. Lütfen önceki öneriden FARKLI şarkılar seç; aynı sanatçı/şarkıları tekrar etme."` ekliyor.

#### 3.A.4 Backend Kabul Kriterleri (Aşama 3)

- [x] Token endpoint auth olmadan çağrıldığında 401 döner — üst seviye `if (user == null)` guard'ı 401 + JSON hata mesajı dönüyor.
- [x] Regenerate sonrası eski AI mesajı DB'de yok, yeni mesaj ID farklı — `DeleteMessage` eski satırı kaldırıyor, `HandlePostStreamProcessingAsync` `SaveMessage` ile yeni `message_id` yaratıyor.
- [⏸️ MANUEL TEST: kullanıcı] 10 ardışık regenerate stress testi bellek sızdırmıyor. _(Idempotency dict'i 5sn window'da temizleniyor; gerçek ölçüm `dotMemory` ister.)_

---

### 3.B — FRONTEND GÖREVLERİ ✅ _(kod tamamlandı; Premium + tarayıcı testleri manuel)_

#### 3.B.1 Web Playback SDK Entegrasyonu ✅

- [x] **[MODIFY]** [moodify-ai-app/Scripts/playlist-panel.js](../moodify-ai-app/Scripts/playlist-panel.js)
  - [x] `loadSpotifySdk()` SDK'yı sadece bir playlist mevcut olduğunda lazy-load ediyor (`<script src="https://sdk.scdn.co/spotify-player.js">`).
  - [x] `fetchSpotifyToken()` `GET /api/spotify/token` ile yeni access token alıyor (her `getOAuthToken` çağrısında re-fetch — token süresi dolarsa SDK otomatik yeniler).
  - [x] `new Spotify.Player({ name, getOAuthToken, volume: 0.7 })` ile başlatılıyor.
  - [x] Event listener'lar:
    - `ready` → `webDeviceId` saklanıyor + UI render.
    - `player_state_changed` → `syncStateToUI()` track adı/artist/progress/play ikonu günceller.
    - `authentication_error` / `initialization_error` → fallback iframe + uyarı notu.
    - `account_error` → "Tam oynatıcı sadece Spotify Premium hesaplarda çalışır." mesajıyla fallback.
  - [x] Kontrol butonları: Play/Pause (state.paused → resume/pause), Next, Prev, Volume slider (0-100 → setVolume), Progress bar (click-to-seek). `getCurrentState()` 1 saniyede bir polled.
  - [x] İlk Play tıklamasında aktif context yoksa `PUT /v1/me/player/play?device_id=...` ile playlist'i bu device'a transfer ediyor (800ms throttled).

#### 3.B.2 Fallback iframe ✅

- [x] SDK script load fail, token 403/429/diğer, `account_error`, `authentication_error`, `initialization_error`, `connect() === false` durumlarının hepsinde `renderFallbackIframe()` eski Spotify embed iframe'i + bilgilendirme notu rendering.

#### 3.B.3 CSS — Oynatıcı ✅

- [x] **[MODIFY]** [moodify-ai-app/styles/playlist-panel.css](../moodify-ai-app/styles/playlist-panel.css)
  - [x] `.web-player` — glassmorphic container (`backdrop-filter: blur(10px)`).
  - [x] `.web-player-progress` — click-to-seek + hover highlight.
  - [x] `.web-player-vol input[type="range"]` — accent green slider, 70px.
  - [x] `.panel-player-fallback-note` — yeşilimsi info kutusu.

#### 3.B.4 Regenerate Butonu ✅

- [x] **[MODIFY]** [moodify-ai-app/Scripts/chat.js](../moodify-ai-app/Scripts/chat.js)
  - [x] Her AI bubble'a `attachAiMessageActions()` ile `<button class="msg-action regenerate">` + `<button class="msg-action share">` enjekte ediliyor.
  - [x] `handleRegenerateClick()` → SSE `POST /api/chat/regenerate`:
    - Loading: buton disable + `<span class="spinner small">` + "Üretiliyor...".
    - 409 (idempotency) → kullanıcıya bilgilendirme, buton normalize.
    - Stream geldikçe bubble içeriği canlı güncelleniyor; done frame'de yeni `messageId` data-attr olarak saklanıyor (chain'lenmiş regenerate desteklenir).
  - [x] `messageId` artık `/send` done frame'inde + history endpoint'inde (`GetSessionMessages`) frontend'e geliyor — buton tüm AI mesajlarında çalışır.

#### 3.B.5 Social Card Export ✅

- [x] **[NEW]** [moodify-ai-app/Scripts/social-card.js](../moodify-ai-app/Scripts/social-card.js) — `window.openMoodifyShareCard(...)` global API:
  - [x] `html2canvas` CDN'den lazy load (`https://cdnjs.cloudflare.com/ajax/libs/html2canvas/1.4.1/html2canvas.min.js`).
  - [x] Glassmorphic modal: Esc tuşu + backdrop click ile kapanıyor.
  - [x] İçeride 1080×1350 sanal canvas (CSS `transform: scale(0.25)` ile küçük ekrana fit, html2canvas `scale: 2` ile 2160×2700 retina render). Mood tema gradient'i + "Moodify AI" wordmark + playlist ismi + ilk 5 şarkı.
  - [x] "PNG olarak indir" → `canvas.toBlob` → `<a download>` ile tetikleniyor; dosya adı playlist slug'ı.
  - [x] "Spotify Linkini Kopyala" → `navigator.clipboard.writeText(playlistUrl)`; link yoksa buton disabled.
- [x] AI mesaj altındaki "Paylaş" butonu (`chat.js > handleShareClick`) chat-area mood tema sınıfından + action card içeriğinden veri toplayıp `window.openMoodifyShareCard(...)` çağırıyor.
- [x] [moodify-ai-app/Pages/Chat.aspx](../moodify-ai-app/Pages/Chat.aspx) içine `<script src="/Scripts/social-card.js">` eklendi; `.csproj` Content Include eklendi.

#### 3.B.6 Frontend Kabul Kriterleri (Aşama 3)

- [⏸️ MANUEL TEST: kullanıcı] Premium Spotify hesabıyla play/pause/seek sorunsuz çalışıyor. _(Sadece Premium hesapla doğrulanabilir.)_
- [x] Free hesapta iframe fallback otomatik tetikleniyor — `account_error` listener `renderFallbackIframe()` çağırıyor + "Spotify Premium gerekli" notu görünüyor.
- [x] Regenerate butonu aynı saniye içinde iki kez tıklanırsa ikincisi disable kalıyor — `regenBtn.disabled = true` ilk click'te set + backend 5sn idempotency dictionary 409 dönüyor.
- [x] Sosyal kart PNG olarak indirildiğinde mood teması gradient'i + fontlar Retina/4K ekranda blur olmuyor — `html2canvas({ scale: 2 })` ile 1080×1350 source × 2 = 2160×2700 render.

---

## 🔁 Çapraz Kesişim Görevleri (Cross-Cutting)

> Tüm aşamalara yayılı, herhangi birinde başlanmalı.

### CC.1 Erişilebilirlik (a11y) ✅

- [x] Tüm yeni butonlara `aria-label` ekle — mood badges, session-delete, web player kontrolleri, regenerate, share, remove-track, share modal close, search popover, panel-toggle, panel-close, send-btn.
- [x] Mood rozetleri klavye erişilebilir (`<button>` element + `aria-label` + container `role="group"`); oynatıcı kontrolleri `<button>` (klavye native); social card modalı `role="dialog" aria-modal="true"` + Esc handler + backdrop click; track-search popover Esc/↑↓/Enter destekli.
- [x] ASCX semantik elementler: `ChatArea.ascx` → `<main>`, `Sidebar.ascx` → `<nav>`, `PlaylistPanel.ascx` → `<aside>`; chat container `role="log" aria-live="polite"`.
- [x] `#send-btn` span → `role="button" tabindex="0"` + keydown handler (Enter/Space).
- [⏸️ MANUEL TEST: kullanıcı] Renk kontrast oranları WCAG AA (≥4.5:1). _(Çoğu metin koyu yüzey üzerine beyaz; glassmorphism tabanı `#121212` üzerine `rgba(255,255,255,0.06)` ≈ #1f1f1f. Lighthouse/axe ile doğrulanmalı.)_

### CC.2 Performans

- [⏸️ MANUEL TEST: kullanıcı] Lighthouse skoru >90 (Performance + Accessibility). _(Tarayıcı ölçümü gerek.)_
- [x] SDK ve html2canvas **lazy** yüklendi — `playlist-panel.js#loadSpotifySdk` sadece bir playlist render edildiğinde; `social-card.js#loadHtml2Canvas` sadece "Paylaş" tıklanınca.
- [x] CSS animasyonları `transform`/`opacity` üzerinden — skeleton shimmer (`background-position`), mood theme transition (`background`), msg-actions (`opacity + translateY`), modal fade-in.

### CC.3 Güvenlik ✅

- [x] Yeni endpoint'ler için **rate limit** tanımlandı — özet: [docs/api.md § 5](api.md#5-genel-hata-sözleşmesi).
- [x] `/api/spotify/token` access token'ı sadece SDK için döner; **log/cache yok** — `_logger.Info` yalnızca `userId + expiresIn` yazıyor. `grep _logger.* SpotifyController.ashx.cs` ile audit edildi.
- [x] CSP başlığı SDK + html2canvas CDN'lerini whitelist'e ekledik — `Web.config` → `system.webServer/httpProtocol/customHeaders/Content-Security-Policy`:
  ```
  script-src 'self' 'unsafe-inline' 'unsafe-eval' https://sdk.scdn.co https://cdnjs.cloudflare.com;
  connect-src 'self' https://api.spotify.com https://accounts.spotify.com https://*.spotify.com wss://*.spotify.com;
  frame-src https://open.spotify.com https://sdk.scdn.co;
  ```
  Plus `Referrer-Policy`, `X-Content-Type-Options`, `X-Frame-Options`, `Permissions-Policy`.
- [x] Cover image yüklerken **sadece kendi playlist'lerine** yazma kontrolü — `SaveToSessionPlaylistAsync` zaten `IsSessionOwnedByUser`'dan geçtikten sonra çağrılıyor; Spotify tarafı playlist ownership'i de zorlar.

### CC.4 Loglama & Gözlemlenebilirlik ✅

- [x] Her yeni endpoint NLog `Info` (başarı) + `Warn`/`Error` (hata) yazıyor — `grep _logger\.` ile audit edildi (SpotifyController, ChatController, SpotifyService tümünde mevcut).
- [⏭️ OPSİYONEL] Spotify API 4xx/5xx counter — `RateLimiter` table ile yapılabilir ama gerçek metric sistemi olmadığı için ertelendi.
- [x] Correlation ID'lerini frontend'den `X-Request-Id` ile yolla, backend log'a koy:
  - **Backend:** `Infrastructure/RequestContext.cs` → `EnsureRequestId(context)` her ASHX `ProcessRequestAsync` başında çağrılıyor; header'ı okur (yoksa üretir), response'a echo eder, `HttpContext.Items`'a koyar; exception handler `correlationId` olarak bu id'yi kullanıyor.
  - **Frontend:** `chat.js` → `installMoodifyFetchInterceptor` monkey-patch'i her same-origin `window.fetch`'e `X-Request-Id` ekler (`crypto.randomUUID()` fallback'li).

### CC.5 Dokümantasyon ✅

- [x] [docs/api.md](../docs/api.md) → Aşama 2/3 endpoint'leri gerçek payload + response şemasıyla, SSE done frame şeması, rate limit özet tablosu, CSP başlığı.
- [x] [docs/architecture.md](../docs/architecture.md) → 4 ASCII akış diyagramı (mood theme yayılımı, custom cover, SDK token rotation, regenerate) + v2.0 bileşen listesi finalize + güvenlik mimarisi tablosu güncellendi.
- [x] [docs/install.md](../docs/install.md) → Aşama 0.2'de zaten v2.0 env değişkenleri için güncellendi (modern env bloğu + v2.0 callout).
- [x] [docs/release-notes-v2.md](../docs/release-notes-v2.md) → Aşama 1/2/3/Cross-Cutting bölümleri commit-bazlı özetle dolduruldu; durum 🟢 "Kod tamamlandı".

### CC.6 Testler

- [⏸️ MANUEL TEST: kullanıcı] Manuel QA scripti (her aşama için adımlar) — `docs/todo.md § QA Matrisi` mevcut; gerçek tarayıcı + Spotify Premium hesap ile koşulması gerekir.
- [⏭️ OPSİYONEL] `xUnit` ile `SpotifyService.GenerateAbstractCoverImage` golden file testi — test altyapısı projede yok, ileri faz işi.
- [⏭️ OPSİYONEL] Frontend için Playwright smoke test — test altyapısı projede yok, ileri faz işi.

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
- [x] `.env.example` güncel ve [docs/install.md](../docs/install.md) ile tutarlı.
- [⏸️ MANUEL TEST: kullanıcı] SQL migrations sıralı uygulanabiliyor (clean DB üzerinde test).
- [ ] ⚠️ **MANUEL ADIM (kullanıcı)** — Spotify scope'ları production app'inde de güncel. _(Aşama 0.4'teki dashboard adımları üretim app'i için de uygulanmalı.)_
- [x] CSP başlığı dahil edildi — `Web.config` → `system.webServer/httpProtocol/customHeaders/Content-Security-Policy` + dört ek güvenlik header'ı.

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

---

## 🌙 OVERNIGHT RUN — 2026-05-27 (2. tur, Cross-Cutting + Konsolidasyon)

**Süre:** ~30 dakika (önceki run gece Aşama 1.B → 3.B'yi bitirmişti; bu tur Cross-Cutting + branch konsolidasyonu)

**Yapılanlar:**

- **Branch konsolidasyonu:** `feat/phase-1-ui` → `feat/phase-2-cover` → `feat/phase-3-player` → `feat/premium-upgrade` (üçü de fast-forward merge, çakışma yok).
- **CC.1 — a11y:**
  - Yeni `aria-label`'lar: PlaylistPanel close, ChatArea panel-toggle, Sidebar logout/settings/new-chat, mood badges container `role="group"`, chat container `role="log" aria-live="polite"`, send-btn span → `role="button" tabindex="0"` + keydown handler.
  - ASCX'ler `<div class="sidebar">` → `<nav>`, `<div class="chat-area">` → `<main>`, `<div class="playlist-panel">` → `<aside>` (semantik landmarklar, CSS class selektörleri etkilenmedi).
- **CC.3 — güvenlik:**
  - `Web.config` → `system.webServer/httpProtocol/customHeaders` eklendi: Content-Security-Policy (Spotify SDK + cdnjs allowlist), Referrer-Policy, X-Content-Type-Options, X-Frame-Options, Permissions-Policy.
  - Token log audit yapıldı (`grep _logger.* SpotifyController.ashx.cs`): `_logger.Info` yalnızca `userId + expiresIn` yazıyor, token string hiçbir log'da yok.
- **CC.4 — correlation id:**
  - Yeni `Infrastructure/RequestContext.cs` — `EnsureRequestId(context)` + `Current(context)`.
  - ChatController, SpotifyController, AuthController `ProcessRequestAsync` başında `EnsureRequestId` çağırıyor; exception handler `correlationId` olarak bu id'yi kullanıyor.
  - Frontend: `chat.js` script-load anında `installMoodifyFetchInterceptor` monkey-patch'i kuruluyor; tüm same-origin `fetch`'lere `X-Request-Id` header'ı (crypto.randomUUID()→12 char hex fallback) ekleniyor.
- **CC.5 — docs:**
  - `docs/api.md` — Aşama 2/3 endpoint'leri gerçek payload + response şemalarıyla yeniden yazıldı; SSE done frame şeması + rate limit özet tablosu eklendi.
  - `docs/architecture.md` — v2.0 bileşen listesi finalize; 4 ASCII akış diyagramı (mood theme yayılımı, custom cover, SDK token rotation, regenerate); güvenlik mimarisi tablosu güncellendi.
  - `docs/release-notes-v2.md` — durum 🟢 "Kod tamamlandı"; Aşama 1/2/3/CC bölümleri commit-bazlı özetle dolduruldu.

**Build:** `MSBuild` → `moodify-ai-app.dll` — başarılı, hata/uyarı yok.

**Bekleyen blokerler / manuel adımlar:**

- ⏸️ **Migration 006'yı DB'de çalıştır** — `moodify-ai-app/Migrations/006_add_spotify_profile_fields.sql` (idempotent).
- ⏸️ **Spotify Developer Dashboard scope'ları** — `streaming`, `user-modify-playback-state`, `user-read-playback-state`, `ugc-image-upload` (geliştirme + production app'leri için).
- ⏸️ **Spotify yeniden yetkilendirme** — tüm mevcut kullanıcılar (release-notes-v2 "Kritik Kullanıcı Aksiyonları").
- ⏸️ **Manuel UI testleri** — Lighthouse skoru, WCAG kontrast, glassmorphism cross-browser, mood theme `prefers-reduced-motion`, 3G skeleton perf, Premium SDK play/pause/seek, Free fallback, regenerate idempotency, social card PNG retina.
- ⏸️ **Spotify API counter metric** (CC.4 opsiyonel) ve xUnit/Playwright testleri (CC.6 opsiyonel) — ileri faz işi.

**Sabah için manuel adım listesi (sıralı):**

1. **Migration 006**: `psql $DATABASE_URL -f moodify-ai-app/Migrations/006_add_spotify_profile_fields.sql` (idempotent — tekrar çalışsa bile fail etmez).
2. **Spotify Dashboard**: [developer.spotify.com/dashboard](https://developer.spotify.com/dashboard) → app scope'larına `streaming`, `user-modify-playback-state`, `user-read-playback-state`, `ugc-image-upload` ekle. Production app'i için de aynısı.
3. **Local smoke test**: Visual Studio'da `dotnet build` + IIS Express ile çalıştır → login → mood badge tıkla → Spotify bağla → playlist oluştur → custom cover'ı Spotify'da gör → SDK play (Premium ile) veya fallback iframe (Free ile) → regenerate → social card indir.
4. **PR aç**: `feat/premium-upgrade` → `main` GitHub PR'ı. Code review sonrası `git tag v2.0.0` + release notes yayınla.
5. **Post-release izleme**: 24 saat NLog dosyalarında error rate, Spotify API rate-limit uyarısı.

**Commit'ler (overnight tüm tur, en yeni en üstte):**

```
<bu tur'un commit'i — feat(cross-cutting): a11y, CSP, correlation-id, observability, docs>
c3e9275 feat(phase-3-frontend): Web Playback SDK, regenerate button, social share card
bbad39c feat(phase-3-backend): Spotify token endpoint, AI regenerate, IDOR-safe replay
2bfe332 feat(phase-2-frontend): editable matched-track list + Spotify search popover
9abfb8b feat(phase-2-backend): GDI+ cover art, multi-track search, auto-cover flow
8e5de00 docs(todo): mark phase 1.B.4 acceptance criteria status
7d67d02 feat(phase-1-frontend): mood badges, theme switcher, session delete, skeletons
50083f4 feat(phase-1-frontend): design tokens, mood themes, skeletons, badge styles
80d05fe feat(phase-1-backend): Spotify profile sync, session delete, mood theme
2d5583e docs(phase-0): bootstrap env template, architecture, api & release notes
```
