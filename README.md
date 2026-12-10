# Akıllı Sokak Aydınlatması – Unity Simülasyonu

ESP32 tabanlı akıllı sokak aydınlatma sisteminin Unity 6 (URP) ile yapılan 3B simülasyonu. Yoldaki yaya ve araçlara göre 5 sokak lambası PWM ile kısılıp açılır; kontrol kuralları web arayüzüyle birebir aynıdır ve EditMode testleriyle doğrulanır.

- **Web arayüzü:** [akilli-aydinlatma.vercel.app](https://akilli-aydinlatma.vercel.app) · [repo](https://github.com/MaydinKanadasi/akilli-aydinlatma)
- **Unity sürümü:** 6000.6.2f1, Universal Render Pipeline (URP)
- **Dersler:** Karmaşık Mühendislik Tasarımı (MOS2-4701), Bilgisayar Grafiklerinin Temelleri

## Özellikler

- **6 Kontrol Kuralı + Çoklu Nesne:** Gündüz/boş yolda kapalı, nesnenin bulunduğu lamba `%100`, öndeki lambalar kademeli (`%40` / `%20`), araçlar için hıza göre önden `%100` aydınlatma (`ceil(hız × 3 sn / 30 m)`), hemen arkadaki `%20`, `7 km/s` hız eşiği. Birden çok nesnede her lamba en yüksek isteğe göre yanar.
- **Grafik ve Animasyon (URP):** PWM'ye bağlı spot ışık şiddeti, yumuşak gölgeler (4096 gölge atlası), HDR emission + Bloom + ACES tonemapping, 3 sn SmoothStep gece/gündüz geçişi, araç farları, Kenney CC0 çevre/araç modelleri ve elle hazırlanmış anahtar kare animasyonları (yaya yürüyüşü, LUMA drone salınması/pervaneleri, 16 sn kamera turu).
- **LLM Asistanı LUMA:** Doğal dille simülasyonu kontrol eder ve anlık enerji analizi yapar (`/api/chat` → Groq tool calling). Cevaplarını ElevenLabs Türkçe sesi (`/api/tts`), Türkçe sayı/birim okunuş normalleştirici (`TurkceOkunus`) ve disk önbelleğiyle sesli verir.
- **Senaryolar ve Bütün Gece:** 4 hazır trafik senaryosu (*Akşam trafiği*, *Gece yarısı*, *Okul çıkışı*, *Otoyol*) ile 22:00–06:00 arasını hızlandırılmış oynatıp kWh, TL, CO2 ve ilçe ölçeği çıkaran *Bütün Gece* modu.
- **Eğitici Oyunlar ve Puan Tablosu:**
  - **Lamba Ustası:** 3 özgün görev (*Eve dönüş*, *LUMA ile ortak*, *Pil bitmeden*), canlı LUMA koçluğu ve akıllı sistemle karşılaştırma.
  - **Tahmin Et!:** 16 soruluk bankadan 6 sahneli bilgi yarışması.
  - **Puan Tablosu:** İki oyun için yerel en iyi 10 skor kaydı.

## Açma ve Derleme

1. Unity Hub → **Add** → **Add project from disk** → bu klasörü seç.
2. Unity **6000.6.2f1** ile aç (`Assets/Scenes/Sokak.unity`).
3. Menüden **Akıllı Aydınlatma → macOS Derlemesi Al** ile `Builds/AkilliAydinlatma.app` ve `~/Applications/Akıllı Aydınlatma.app` oluşturulur.

## Testler

`Assets/Tests/EditMode/` altında 53 EditMode testi bulunur (`KontrolMantigiTestleri` web'deki `controller.ts` çıktılarıyla 2.877 test vektörünü birebir karşılaştırır).

## Yol Haritası

- [x] Sahne iskeleti ve Kenney CC0 çevresi (`SahneKurucu`, `CevreKurucu`)
- [x] Kontrol mantığı ve 2.877 vektörlü web eşleşmesi (`KontrolMantigi`, EditMode testleri)
- [x] Grafik: gölge, HDR emission, bloom, ACES, gece/gündüz, elle anahtar kare animasyonları
- [x] UI Toolkit arayüzü, senaryolar, Bütün Gece, oyunlar ve LLM asistanı LUMA (sesli)
- [x] macOS derlemesi (`Derleyici`)
- [ ] Unity ↔ web dijital ikiz (WebSocket)

Modeller yalnızca CC0 lisanslı kaynaklardan (Kenney) alınmıştır.

## Ekip

| Görev | Üye |
|---|---|
| Web arayüzü ve Unity simülasyonu | Muhammet Aydın Kanadaşı ([@MaydinKanadasi](https://github.com/MaydinKanadasi)) |
