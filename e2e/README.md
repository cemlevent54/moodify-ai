# Smoke test ve demo kaydı

İkisi de çalışan bir uygulama ister ve yalnızca demo modunda çalışır. Önce ana [README](../README.md#demo-modu) içindeki adımlarla uygulamayı aç.

```bash
cd e2e
npm ci
npx playwright install chromium
```

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `E2E_BASE_URL` | `http://localhost:53372` | Uygulamanın adresi |
| `PLAYWRIGHT_CHROMIUM_PATH` | yok | Kurulu bir Chromium kullanmak için yolu |

## Smoke test

```bash
npm run smoke
```

Girişten başlayıp tüm demo akışını dener: öneri, eşleştirme, kayıt, takip mesajı, oynatıcı, şarkı silme, Yeniden Dene ve Ayarlar. Başka bir adrese istek giderse, bir çağrı hata dönerse ya da sayfada script hatası olursa test kalır. Testin açtığı sohbetler sonunda silinir.

Uygulama dakikada 5 giriş ve 10 mesaja izin verir. Üst üste çalıştırınca hata alırsan bir dakika bekle.

## Demo kaydı

```bash
npm run record
```

`docs/media/` altındaki `demo.mp4`, `poster.png`, `chat-to-playlist.gif` ve `follow-up.gif` dosyalarını yeniden üretir; süre (60-90 sn), codec ve boyut sınırlarını denetler. ffmpeg `npm ci` ile gelir.

- Senaryo `demo.spec.ts`, metin ve süreler `demo/constants.ts`, montaj `demo/build.mts` içinde.
- `npm run record -- -g retry` yalnızca son sahneyi ve kapak karesini yeniden kaydeder, sonra montajı yeniler. `-g chat` kalan sahneleri kaydeder.
- İmleç, tıklama halkası ve JSON kutusu yalnızca kayıtta eklenir; uygulamada yoktur.
