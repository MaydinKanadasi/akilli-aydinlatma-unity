# Bilgisayar Grafiklerinin Temelleri – Sunum Planı (Çarşamba, 16 Aralık 2026)

Süre: 5–10 dk (hedef **8 dk**, sorulara 2 dk pay). Sunum kendi Mac'inden, Unity uygulamasıyla canlı demo + birkaç slayt.
Dersin vurgusu: **anahtar kare animasyonu**, **ışıklandırma ve gölgelendirme**; ayrıca **LLM** entegrasyonu şart.
Hoca yorum soruları soruyor ve kodu **sözde kod** olarak bekliyor → kontrol mantığının sözde kodu bir slaytta.

## Akış (≈ 8 dk)

| Süre | Bölüm | Ne gösterilir / ne söylenir |
| --- | --- | --- |
| 0:00–0:45 | **Giriş** (slayt 1) | Sokak lambaları kimse yokken de tam yanıyor. Proje: yaya/araç algılayıp 5 lambayı PWM ile kısan akıllı aydınlatma. Unity'de sistemin 3B simülasyonu (dijital ikiz); Unity 6, URP. |
| 0:45–1:45 | **Kamera turu** (canlı) | Menü → *Kamera turu*. 16 sn, 5 anahtar kare (yolun başı → alçak yol → LUMA yakın plan → yüksekten genel → ana kamera). "Anahtar kareleri ben girdim, aradaki kareleri Unity interpolasyonla üretiyor." |
| 1:45–3:30 | **Anahtar kare animasyonu** (Unity editörü, Animation penceresi) | 1) **Yaya yürüyüşü**: eklem hiyerarşisi (Kalça → Bacak → Diz, Omuz), 1 sn döngü, 0/30/60. karelerde zıt fazlı bacak/kol açıları, adımda kalçanın inip kalkması (Position.y). 2) **LUMA**: salınma eğrisi *Clamped Auto* (uçlarda yavaşlar, doğal), pervane *Linear* (sabit hız, saniyede 720°) → Curves görünümünde iki eğriyi yan yana göster. |
| 3:30–5:30 | **Işıklandırma ve gölgelendirme** (canlı simülasyon) | Serbest mod, gece. 50 km/s araç gönder: lambalar kademeli yanar (%100 / %40 / %20). Anlat: spot ışık şiddeti = PWM yüzdesi; armatürde **HDR emission** → **bloom** (eşik 1); **ACES tonemapping**, pozlama +1 EV; **gölgeler** (ek ışık gölge atlası 4096, mesafe 200 m); araç farları (spot, gölgesiz). Sonra **Gündüz** düğmesi: 3 sn yumuşak geçiş (yönlü ışık rengi/açısı, ortam ışığı, gökyüzü; SmoothStep). |
| 5:30–6:45 | **LLM: LUMA** (canlı) | Sağ alttaki kutuya yaz: *"Gece yap ve saatte 70 kilometreyle bir araç gönder"* → LUMA sesli cevap verir, komutları uygular, yolun başına uçar. Sonra: *"Şu ana kadar ne kadar tasarruf ettik?"* Mimari: Unity → Vercel `/api/chat` → Groq LLM (araç çağırma) → komut; ses ElevenLabs. |
| 6:45–7:30 | **Oyunlar** (kısa) | Oyunlar → *Tahmin Et!*: 1 soru çöz (sahne donar, lambalar cevaptan sonra yanar). "Animasyon ve ışık sistemi oyunlarda da aynı." |
| 7:30–8:00 | **Kapanış** (slayt: sözde kod + özet) | Sözde kodu göster, bir cümleyle özetle, soruları al. |

> Süre kısalırsa önce **Oyunlar**, sonra **LLM'in ikinci sorusu** düşer. Kamera turu, yaya animasyonu ve ışık bölümleri kalmalı.

## Slaytlar (5 adet, kısa)

1. **Başlık + problem**: proje adı, ders, adın; tek cümle problem, tek cümle çözüm, Unity ekran görüntüsü.
2. **Anahtar kare animasyonu**: yaya eklem hiyerarşisi şeması + anahtar kare tablosu (aşağıda) + Clamped Auto / Linear eğri görüntüsü.
3. **Işık ve gölgelendirme hattı**: Spot ışık (PWM) → URP Lit (PBR) → gölge atlası → HDR emission → bloom → ACES tonemapping. Bloom açık/kapalı karşılaştırma görüntüsü.
4. **LLM mimarisi**: Unity → `/api/chat` (Vercel) → Groq (tek araç: `simulasyonu_ayarla`) → komutlar → simülasyon; ses: `/api/tts` (ElevenLabs).
5. **Sözde kod + özet**.

### Yaya yürüyüşü anahtar kareleri (slayt 2 için)

| Eklem (Rotation.x) | Kare 0 | Kare 30 | Kare 60 |
| --- | --- | --- | --- |
| Bacak_Sol | −25 | 20 | −25 |
| Bacak_Sag | 20 | −25 | 20 |
| Diz_Sol | 5 | 35 | 5 |
| Diz_Sag | 35 | 5 | 35 |
| Omuz_Sol | 20 | −25 | 20 |
| Omuz_Sag | −25 | 20 | −25 |

Kalça Position.y: kare 0 → 0,87 · 15 → 0,93 · 30 → 0,87 · 45 → 0,93 · 60 → 0,87 (her adımda bir iniş-çıkış).
Animasyon hızı simülasyona bağlı: `oynatma hızı = yürüme hızı (m/s) / 1,4 m × zaman çarpanı`.

## Sözde kod (slayt 5)

```
// Her karede: lamba parlaklıkları (6 kural)
FONKSİYON LambalariHesapla(gece, nesne):
    lambalar ← [0, 0, 0, 0, 0]
    EĞER gece DEĞİL VEYA nesne YOK: DÖN lambalar          // Kural 1, 2
    bulunduğu ← YUVARLA(nesne.konum)
    öndenTam ← EĞER nesne.hız > 7 km/s                      // Kural 6: yaya/araç ayrımı
                 İSE TAVAN(hız_m/s × 3 sn / 30 m), en fazla 4
                 DEĞİLSE 0
    HER i İÇİN 1..5:
        d ← i − bulunduğu
        EĞER d = 0: lambalar[i] ← 100                       // Kural 3
        EĞER d = −1: lambalar[i] ← 20                       // Kural 5 (arkadaki)
        EĞER 1 ≤ d ≤ öndenTam: lambalar[i] ← 100            // Kural 4 (araç: önceden tam)
        EĞER d = öndenTam + 1: lambalar[i] ← 40             // Kural 4 (kademeli)
        EĞER d = öndenTam + 2: lambalar[i] ← 20
    DÖN lambalar

// Grafik tarafı: ışık şiddeti ve gece/gündüz geçişi
spotIşık.şiddet ← tamŞiddet × lamba% / 100                  // PWM ile doğrusal
armatür.emission ← HDR_parlaklık × lamba% / 100             // eşiği aşan kısım bloom olur
t ← SMOOTHSTEP(0, 1, geçenSüre / 3 sn)                      // 3t² − 2t³
ışıkRengi ← LERP(geceRengi, gündüzRengi, t)
```

## Olası sorular ve kısa cevaplar

- **Anahtar kare ile prosedürel animasyon farkı?** Anahtar karede pozları biz veririz, ara kareleri motor interpolasyonla üretir. Lambaların parlaklığı ise prosedürel: her kare koddan hesaplanıyor.
- **Clamped Auto neden?** Uçlarda eğim sıfıra yaklaşır: salınım uçta yavaşlayıp döner, doğal görünür; aşırı taşma (overshoot) yapmaz. Pervanede sabit hız istediğimiz için Linear.
- **Bloom nasıl çalışır?** HDR görüntüde eşiğin (1) üstündeki parlak pikseller ayrılır, bulanıklaştırılıp görüntüye eklenir → lambanın etrafında hale.
- **Tonemapping neden gerekli?** HDR değerler ekranın 0–1 aralığına sığmaz; ACES eğrisi parlakları sıkıştırıp doğal kontrast verir.
- **Gölgeler nasıl?** Her spot ışık sahneyi kendi bakışından derinlik haritasına (gölge haritası) çizer; 4096'lık atlas bu haritaların toplandığı doku. Bir piksel, ışığa ondan daha yakın bir yüzey varsa gölgededir.
- **Işık modeli?** URP Lit, fiziksel tabanlı (PBR) gölgelendirme; spot ışık mesafeyle (ters kare) ve koni kenarına doğru yumuşakça azalır (iç koni oranı 0,85).
- **Gece/gündüz geçişi?** Tek parametre t (0 gece, 1 gündüz) 3 sn'de SmoothStep ile ilerler; ışık rengi, şiddeti, açısı ve ortam ışığı bu t ile ara değerlenir.
- **LLM ne yapıyor, nerede çalışıyor?** Kullanıcının cümlesini anlayıp ya cevap yazıyor ya da araç çağrısıyla komut döndürüyor; Unity komutu uyguluyor. Anahtar sunucuda, Unity'de değil.

## Sunumdan önce yapılacaklar

- [x] **macOS derlemesi**: Dock'taki *Akıllı Aydınlatma* uygulaması (14 Aralık'ta yeniden derlendi). Sunumdan önce bir kez baştan sona deneme.
- [ ] **Yedek video**: kamera turu + ışık demosu + LUMA'nın komut uyguladığı an (QuickTime ekran kaydı). İnternet yoksa LUMA cevap veremez.
- [ ] **LUMA ses önbelleği**: Hakkında → *Eksik sesleri indir* (bütün sabit cümleler, Tahmin Et! sonuçları ve puan tablosu tebrikleri dahil; dakikada en fazla 6, bitene kadar bekle). Sohbet cevapları ve senaryo/Bütün gece sesli özetleri internet ister.
- [ ] **Puan tablosunu temizle** (Oyunlar → Puan tablosu → Tabloyu temizle).
- [ ] Unity editöründe Animation penceresini önceden aç: Yaya ve LUMA klipleri hazır dursun (menü: *Akıllı Aydınlatma → Animation Penceresini Alta Yerleştir*).
- [x] Slaytlar (5 adet): `Sunum/AkilliAydinlatma-GrafikSunumu.pptx`.
- [ ] Bir prova (süre tut).
