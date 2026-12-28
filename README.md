# Moodify AI

Moodify AI, kullanicilarin ruh haline, dinleme tercihnerine ve anlik duygusal durumlarina gore kisisellestirilmis muzik onerileri sunan yapay zeka destekli bir web platformudur. Buyuk Dil Modelleri (LLM), dogal dil isleme (NLP) tabanli semantik analizler ve Spotify API entegrasyonunu birlestirerek dijital muzik platformlarindaki muzik bulma zorlugunu (bilgi asiri yuklemesi ve secim felci) gidermeyi hedefler.

![Sohbetten Spotify listesine: öneri, eşleştirme ve kayıt](./docs/media/chat-to-playlist.gif)

## Demo

[![Demo videosunu izle](./docs/media/poster.png)](./docs/media/demo.mp4)

Videoyu izlemek için görsele tıkla (61 sn, sessiz). Video ve GIF'ler demo modunda kaydedildi: AI yanıtları hazır metin, Spotify ise simülasyon.

## Demo modu

API anahtarı ve Spotify hesabı olmadan, internete çıkmadan çalışır. Gereken: Windows, Visual Studio (.NET Framework 4.8.1) ve Docker.

1. Veritabanını başlat (tablolar ve örnek sohbetler kendiliğinden yüklenir):

   ```bash
   docker compose -f demo/docker-compose.yml up -d --wait
   ```

2. `demo/.env.demo` dosyasını `moodify-ai-app/.env` olarak kopyala. Kendi `.env` dosyan varsa önce yedekle.
3. `moodify-ai-app/moodify-ai-app.slnx` dosyasını Visual Studio ile aç ve çalıştır.
4. `http://localhost:53372/login` adresinde `demo@example.com` / `demo12345` ile giriş yap.

Örnek verileri ilk haline döndürmek için:

```bash
docker compose -f demo/docker-compose.yml exec db psql -U moodify -d moodify_demo -f /demo/seed.sql
```

Demo modunda sohbet balonu ile playlist kartı alt alta durur, gerçek modda yan yanadır. Demo yalnızca `DEMO_MODE=true` iken açılır. Gerçek anahtarlarla kurulum için [Kurulum Talimatları](#kurulum-talimatları) bölümüne bak.

## Nasıl çalışıyor

- Mesajın, sohbetteki önceki mesajlarla birlikte dil modeline gider; yanıt kelime kelime ekrana akar.
- Model yanıtın sonuna bir JSON bloğu ekler: ne yapılacağı, liste adı, şarkılar ve ruh hali. Uygulama bunu karta çevirir.
- Kartı açınca her şarkı Spotify'da aranır; bulunamayanlar işaretlenir ve listeye girmez.
- "Kaydet" ya da "ekle" dersen liste kendiliğinden kaydedilir; aynı sohbetteki yeni şarkılar aynı listeye eklenir.
- Kapak görselini sunucu çizer; kendiliğinden kaydedilen listelerde rengi ruh haline göre değişir.

## İçindekiler

- [Demo](#demo)
- [Demo modu](#demo-modu)
- [Nasıl çalışıyor](#nasıl-çalışıyor)
- [📖 Proje Hakkında ve Giriş](#proje-hakkında-ve-giriş)
- [✨ Özellikler](#özellikler)
- [🔧 Kullanılan Teknolojiler](#kullanılan-teknolojiler)
  - [🖥️ Ön Yüz (Frontend)](#ön-yüz-frontend)
  - [🧠 Arka Yüz ve Servisler (Backend & Services)](#arka-yüz-ve-servisler-backend--services)
  - [🗄️ Veritabanı ve Altyapı (Database & Infrastructure)](#veritabanı-ve-altyapı-database--infrastructure)
- [⬇️ Kurulum Talimatları](#kurulum-talimatları)
  - [🗄️ Veritabanı Kurulumu (Migrations)](#veritabanı-kurulumu-migrations)
  - [🔑 Çevre Değişkenleri Yapılandırması](#çevre-değişkenleri-yapılandırması)
  - [🚀 Uygulamayı Çalıştırma](#uygulamayı-çalıştırma)
- [📁 Klasör Yapısı](#klasör-yapısı)
- [🖼️ Örnek Ekran Görüntüleri](#örnek-ekran-görüntüleri)
- [👥 Katkıda Bulunanlar](#katkıda-bulunanlar)

---

### Proje Hakkında ve Giriş

Moodify AI, klasik muzik dinleme deneyimini pasif bir tuketimden interaktif, akilli ve diyalogsal bir kurasyon surecine donusturur. Kullanici sohbet arayuzune dogal dilde hislerini yazdiginda, sistem kullanicinin duygu durumunu analiz eder, uygun bir oynatma listesi sentezler ve bunu Spotify uzerinde otomatik olarak olusturur. Sunucu tarafında ruh haline gore dinamik olarak üretilen kapak gorselleri ve tarayici tabanli medya oynatici (Spotify Web Playback SDK) ile butuncul ve premium bir muzik deneyimi sunar.

---

### Özellikler

- 💬 **Diyalogsal AI Muzik Onerisi:** LLM (Google Gemini / OpenRouter) destekli, kullanici mesajlarindan anlik duygu analizi ve muzik kurasyonu yapan sohbet arayuzu.
- 🎵 **Spotify OAuth 2.0 Entegrasyonu:** Authorization Code Flow ile kullanici profili baglama, izin yonetimi ve guvenli veri senkronizasyonu.
- 📻 **Tarayici Uzerinden Ses Akisi:** Spotify Web Playback SDK entegrasyonu ile tarayicidan cikmadan parca calmak ve kontrol etmek (oynat/duraklat/atla) icin asenkron medya yonetimi.
- 🎨 **Dinamik GDI+ Kapak Tasarimi:** Yapay zekanin analiz ettigi ruh hali temasina (`mood_theme`) gore sunucu tarafında deterministik (tekrarlanabilir) soyut albüm kapaklari (500x500 JPEG) sentezleme.
- 🔑 **JWT Tabanli Guvenli Oturum:** Kısa omurlu Access Token ve uzun omurlu Refresh Token ile cift katmanli yetkilendirme altyapisi (Refresh Token Rotation - RTR).
- 🛡️ **IDOR ve Güvenlik Duvarı Koruması:** Tum API endpoints uzerinde veri sahipligi kontrolu (`WHERE session_id = @sid AND user_id = @uid`), `Web.config` seviyesinde Content Security Policy (CSP) filtrelemesi.
- 🛑 **Veritabanı Tabanli Rate Limiting:** Cok sunuculu ortamlarda tutarlilik saglayan, kullanıcı/IP bazli dinamik istek sinirlama (Chat icin 10 istek/60sn, Silme icin 30 istek/60sn).
- 🔍 **Izlenebilirlik (Correlation ID):** Gelen her HTTP istegine `X-Request-Id` atayarak, hata loglarinin ve calisma zamanı izlerinin uc uca takibi.

---

### Kullanılan Teknolojiler

#### Ön Yüz (Frontend)

- **HTML5 & Vanilla JavaScript (ES6+):** Asenkron diyalog yonetimi, asenkron AJAX API cagriları ve dinamik UI guncellemeleri.
- **Vanilla CSS3:** HSL temelli renk paleti, koyu mod (dark mode) tasarımı, glassmorphism efektleri ve yumusak gecisli mikro animasyonlar.
- **Spotify Web Playback SDK:** Tarayici tabanli ses akisi (audio streaming) motoru.

#### Arka Yüz ve Servisler (Backend & Services)

- **ASP.NET Web Forms (.NET Framework 4.8):** Uygulama mimarisi ve sunucu tarafı render modulleri (ASPX/ASCX).
- **ASP.NET HTTP Handlers (.ashx):** JSON payload tabanli, sayfa yasam dongusu overhead'i olmayan yuksek performansli hafif API denetleyicileri.
- **System.Drawing (GDI+):** Dinamik grafik cizimi ve soyut kapak resmi sentezleme.
- **Google Gemini API:** Birincil dogal dil isleme ve duygu analizi motoru (`gemini-2.5-flash`).
- **OpenRouter API:** Servis kesintileri icin yedek (fallback) yapay zeka modeli (`google/gemini-2.0-flash-lite-preview-02-05:free`).
- **BCrypt.Net-Next:** Parola tuzlama ve tek yonlu guvenli hashleme.
- **Microsoft.IdentityModel.JsonWebTokens:** Guvenli JWT ureteci ve imza dogrulayicisi.

#### Veritabanı ve Altyapı (Database & Infrastructure)

- **PostgreSQL (Supabase):** Iliskisel veritabani katmani (kullanicilar, diyaloglar, mesajlar, rate limitler ve playlist taslaklari).
- **Npgsql:** PostgreSQL veritabani icin asenkron veri erisim saglayicisi (ADO.NET).

---

### Kurulum Talimatları

#### Veritabanı Kurulumu (Migrations)

Uygulamanın veritabanı yapisini kurmak icin `moodify-ai-app/Migrations` dizinindeki SQL dosyalari sirasiyla PostgreSQL veritabaninizda calistirilmalidir:

1. `001_create_users_table.sql` - Kullanici ve yetki tabloları
2. `002_create_chats_and_messages.sql` - Sohbet ve mesaj tablolari
3. `003_create_playlists_and_songs.sql` - Playlist tablolari
4. `004_create_rate_limits.sql` - Rate limiting tablolari
5. `005_add_is_actionable_to_messages.sql` - AI eylem kontrolu
6. `006_add_spotify_refresh_token_to_users.sql` - Spotify entegrasyonu
7. `007_add_spotify_scopes.sql` - Spotify izin detaylari
8. `008_drop_unused_songs_tables.sql` - Kullanilmayan songs tablolarının drop edilmesi (sarki verisi playlist icindeki JSONB alaninda tutulmaktadir)

#### Çevre Değişkenleri Yapılandırması

`moodify-ai-app` dizini icerisinde `.env` dosyasi olusturun ve `.env.example` dosyasini referans alarak asagidaki degiskenleri kendi anahtarlarinizla doldurun:

```env
DB_CONNECTION_STRING="Host=your_supabase_host;Port=5432;Database=postgres;Username=postgres;Password=your_password"
JWT_SECRET="your_very_long_jwt_secret_key_here"
GEMINI_API_KEY="your_google_gemini_api_key"
OPENROUTER_API_KEY="your_openrouter_api_key"
AI_PROVIDER="GEMINI" # Veya OPENROUTER

SPOTIFY_CLIENT_ID="your_spotify_client_id"
SPOTIFY_CLIENT_SECRET="your_spotify_client_secret"
SPOTIFY_REDIRECT_URI="http://localhost:53372/Controllers/SpotifyCallbackHandler.ashx"
```

#### Uygulamayı Çalıştırma

1. **Gereksinimler:** Windows isletim sistemi, .NET Framework 4.8 Runtime/Developer Pack ve Visual Studio IDE.
2. **Projeyi Acma:** Visual Studio ile `moodify-ai-app` altindaki `.slnx` veya `.csproj` dosyasini acin.
3. **Derleme:** Visual Studio uzerinde NuGet paketlerini otomatik restore edin ve projeyi derleyin (Build).
4. **Calistirma:** Visual Studio uzerinden IIS Express profilini secerek uygulamayi baslatin. Tarayicinizda `http://localhost:53372/Pages/Chat.aspx` (veya belirlenen IIS portunda) uygulama acilacaktir.

---

### Klasör Yapısı

```text
moodify-ai/
├── moodify-ai-app/
│   ├── App_Data/
│   ├── App_Start/
│   ├── Components/            # ASCX Kullanici Kontrolleri (Sidebar vb.)
│   ├── Content/               # CSS dosyalari
│   ├── Controllers/           # ASHX API Handlers (Chat, Spotify, Settings vb.)
│   ├── DTOs/                  # Veri Transfer Nesneleri (Data Transfer Objects)
│   ├── Infrastructure/        # Yardimci mimari siniflar (AuthHelper, AiConfig vb.)
│   ├── Migrations/            # Veritabani SQL Goc Dosyalari
│   ├── Models/                # Domain Modelleri
│   ├── Pages/                 # ASPX Web Forms Sayfalari (Chat, Settings, Login, Register)
│   ├── Repositories/          # Veri Erisim Katmani (Database CRUD)
│   ├── Scripts/               # Vanilla JS Modulleri
│   ├── Services/              # Is Mantigi Servisleri (AiService, SpotifyService vb.)
│   ├── styles/                # Modern CSS Kodlari ve Stil Sistemi
│   ├── Web.config             # Web Uygulamasi Konfigürasyon Dosyasi
│   └── moodify-ai-app.csproj
├── docs/                      # Mimari ve Teknik Dokumanlar
└── README.md                  # Proje Tanıtım Dokumani
```

---

### Örnek Ekran Görüntüleri

Moodify AI platformunun kullanıcı arayüzü akışına ait güncel ekran görüntüleri aşağıda listelenmiştir:

| 🏠 Anasayfa ve Karşılama Ekranı | 🔑 Üye Giriş Arayüzü |
| :---: | :---: |
| ![Anasayfa](./docs/images/001_anasayfa.png) | ![Giriş Yap](./docs/images/002_girisyap.png) |

| 💬 Sohbet Başlangıcı | 🔄 Diyalog ve Bağlam Takibi |
| :---: | :---: |
| ![Sohbet Başlangıcı](./docs/images/003_start.png) | ![Diyalog Akışı](./docs/images/004_continue.png) |

| 🤖 AI Yanıtı ve Müzik Önerileri | 🎵 Spotify Bağlantısı ve Yetkilendirme |
| :---: | :---: |
| ![AI Müzik Önerisi](./docs/images/005_getresponse.png) | ![Spotify Yetkilendirme](./docs/images/006_addspotify.png) |

| 🎶 Çalma Listesi Görünümü ve Medya Oynatıcı | ⚙️ Kullanıcı Ayarları ve İzin Yönetimi |
| :---: | :---: |
| ![Çalma Listesi ve Oynatıcı](./docs/images/007_viewinapp.png) | ![Ayarlar Sayfası](./docs/images/009_settings.png) |

---

### Katkıda Bulunanlar

- [Cem Levent](https://github.com/cemlevent54)

### Lisans

[MIT](./LICENSE). `moodify-ai-app/Content/demo/` altındaki fontlar kendi lisanslarıyla gelir; Spotify adı ve ikonu Spotify'a aittir, MIT kapsamında değildir.
