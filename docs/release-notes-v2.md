# Moodify AI — v2.0 (Premium Upgrade) Sürüm Notları

> **Durum:** 🟡 Geliştirme aşamasında (iskelet)
> Bu doküman, v2.0 sürümüne giden yolda biriken değişiklikleri takip eder.
> Her aşama (Phase 1/2/3) tamamlandığında ilgili bölüm güncellenir, sürüm
> taglendiğinde "Yayınlandı" durumuna geçer.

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

### Aşama 1 — UI/UX Hızlı Kazanımlar ⏳

> _Henüz başlanmadı._

### Aşama 2 — Şarkı Düzenleme & Custom Cover Art ⏳

> _Henüz başlanmadı._

### Aşama 3 — Web Playback SDK & Sosyal Paylaşım ⏳

> _Henüz başlanmadı._

---

## 🐛 Bilinen Sınırlamalar (planlanan)

- **GDI+ (System.Drawing) Linux'ta çalışmaz.** Aşama 2'de Linux production hedeflenirse `SkiaSharp`'a geçilecek.
- **Web Playback SDK sadece Spotify Premium** hesaplarında çalışır; Free kullanıcılar için iframe embed player fallback'i kullanılır.
- Tarayıcı `backdrop-filter` desteklemiyorsa (örn. eski Firefox), glassmorphism efektleri yarı saydam fallback'e düşer.

---

## 📝 Notlar

- Bu doküman her PR ile güncellenmeli; "Aşama X" başlığı altında merge edilen değişiklikler listelenmeli.
- Sürüm tag'i atılırken bu dosya `docs/release-notes-v2.0.0.md` olarak kopyalanıp kilitlenir; gelecekteki v2.1 çalışmaları için aynı şablonla yeni dosya açılır.
