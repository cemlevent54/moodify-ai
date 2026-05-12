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
`moodify-ai-app` dizini içerisinde `.env` isimli bir dosya oluşturun ve aşağıdaki değerleri kendi sisteminize göre düzenleyin:

```env
# Veritabanı Bağlantısı
DB_CONNECTION_STRING=
SUPABASE_URL=
SUPABASE_ANON_KEY=
SUPABASE_SERVICE_ROLE_KEY=

# JWT Güvenlik Ayarları
JWT_SECRET_KEY=
JWT_ISSUER=
JWT_AUDIENCE=
```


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