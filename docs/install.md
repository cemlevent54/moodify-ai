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


### 6. Projeyi Çalıştırın
- Visual Studio'da `moodify-ai-app` projesini **Set as Startup Project** olarak işaretleyin.
- **F5** tuşuna basarak projeyi Debug modunda başlatın.
- /App_Data/logs altındaki loglarda veritabanına baglandiysa ve tarayicida goruntulenebiliyorsa proje calisiyordur.
- test: /register sayfasına git -> kullanıcı olustur -> /login sayfasına git -> giriş yap -> /chat sayfasına yonel

## 🛠️ Teknik Mimari
- **Backend:** C#, .NET Framework 4.8.1
- **Frontend:** ASPX, Vanilla JS, Bootstrap 5
- **Veritabanı:** PostgreSQL (Npgsql)
- **Güvenlik:** JWT (JSON Web Token), BCrypt Password Hashing
- **Mimari:** C-S-R (Controller-Service-Repository) pattern

## 📁 Klasör Yapısı
- `/Controllers`: API uç noktaları (Ashx).
- `/Services`: İş mantığı ve JWT işlemleri.
- `/Repositories`: Veritabanı erişim katmanı.
- `/Pages`: UI (ASPX) sayfaları.
- `/Scripts`: Frontend logic (JavaScript).