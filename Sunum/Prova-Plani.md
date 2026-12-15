# Prova Planı – Grafik Dersi (16 Aralık 2026, Çarşamba)

Sunum akışı ve slaytlar: `GrafikDersi-SunumPlani.md`. Bu dosya provayı ve LUMA'nın (LLM) denenmesini adım adım verir.
Beklenen sayılar koddan alındı (`SenaryoHesabi`, `KontrolMantigi`); LUMA'nın cümleleri her seferinde biraz farklı olabilir, **sayılar aynı olmalı**.

## 0. Provadan önce (bir kez, ~10 dk)

- [ ] İnternet açık. Dock'tan **Akıllı Aydınlatma**'yı aç.
- [ ] Menüde LUMA sağdan uçup karşılıyor ve konuşuyor.
- [ ] **Hakkında → "Eksik sesleri indir"**, bitene kadar bekle (dakikada en fazla 6 ses).
- [ ] **Oyunlar → Puan tablosu → Tabloyu temizle.**
- [ ] Unity editöründe Animation penceresi hazır (menü: *Akıllı Aydınlatma → Animation Penceresini Alta Yerleştir*). Editör ile uygulama aynı anda açık olabilir.
- [ ] Slaytlar açık: `AkilliAydinlatma-GrafikSunumu.pptx`.
- [ ] Bilgisayar sesi açık, bildirimler kapalı (Odaklanma → Rahatsız Etme).

## 1. Zamanlı prova (hedef 8 dk, kronometre tut)

| Süre | Bölüm | Ne yap | Kontrol |
| --- | --- | --- | --- |
| 0:00–0:45 | Giriş (slayt 1) | Problem ve çözüm, tek cümle. Menüde LUMA'yı göster: "Asistanımız LUMA." | [ ] |
| 0:45–1:45 | Kamera turu | Menü → **Kamera turu** (16 sn, 5 anahtar kare). | [ ] |
| 1:45–3:30 | Anahtar kare | Editörde Yaya yürüyüşü (0/30/60. kare), LUMA salınma (Clamped Auto) ve pervane (Linear) eğrileri. | [ ] |
| 3:30–5:30 | Işık ve gölge | **Serbest mod**, gece. **2** tuşu (50 km/s araç): %100 / %40 / %20. **C** ile *Sokak* açısı: ışık havuzları ve gölgeler. **G**: gündüze 3 sn yumuşak geçiş, sonra tekrar **G**. | [ ] |
| 5:30–6:45 | LLM: LUMA | Aşağıdaki **"Sunumdaki 3 soru"**. | [ ] |
| 6:45–7:30 | Oyunlar | Oyunlar → **Tahmin Et!**, 1 soru. | [ ] |
| 7:30–8:00 | Kapanış | Sözde kod slaytı, sorular. | [ ] |

Süre aşılırsa önce **Oyunlar**, sonra 3. LLM sorusu düşer.

### Sunumdaki 3 soru (LLM bölümü, ~75 sn)

Serbest moddayken sağ alttaki kutuya yaz:

1. **"Tasarrufun en düşük olduğu senaryoyu başlat"** → Otoyol başlar; LUMA "Otoyol senaryosunu başlattım… yüzde 16,6" der. *(Sistemi yönetiyor.)*
2. **Boşluk** ile duraklat, sonra: **"Otoyolda tasarruf neden bu kadar düşük?"** → hızlı araçlar (90–130 km/s) için 3–4 lamba önceden yüzde 100 yanıyor. *(Veriye bakıp sebep açıklıyor.)*
3. **"Gece yarısı ile karşılaştırır mısın?"** → Gece yarısı yüzde 63,4, Otoyol yüzde 16,6; seyrek trafik. *(Sayılarla karşılaştırma.)*

Hocaya söylenecek cümle: *"LUMA kalıp cevap vermiyor: sayılar simülasyonun kodla hesapladığı sonuçlardan geliyor, aynı senaryo her sorulduğunda aynı sayıyı söylüyor; cümleyi model kuruyor."*

## 2. LUMA soru setleri (provada dene, sonucu işaretle)

İpucu: Sunucu dakikada en fazla 10 soruya cevap verir; sorular arasında birkaç saniye bekle. Senaryo sürerken soru sormadan önce **Boşluk** ile duraklatmak, durumu sabit tutar (Otoyol gerçek zamanda yalnızca ~30 sn sürer).

### A. Serbest mod

Menü → **Serbest mod** (gece). Önce **"Enerji sayaçlarını sıfırla"** yaz.

| # | Ne yap / sor | Beklenen | Sonuç |
| --- | --- | --- | --- |
| A1 | "Gece yap ve saatte 70 kilometreyle bir araç gönder" | Araç gelir; komut etiketi; LUMA yolun başına uçar. | [ ] |
| A2 | Araç yoldayken **Boşluk**, sonra: "Şu an lambalar neden böyle yanıyor?" | Bulunduğu lamba %100, önünde **2** lamba %100 (70 km/s), sonra %40, arkada %20. | [ ] |
| A3 | "Saatte 100 kilometreyle giden bir araç için kaç lamba önceden yanar?" | **3** lamba (100 km/s ≈ 27,8 m/s × 3 sn ÷ 30 m = 2,78 → 3). | [ ] |
| A4 | "Bir yaya gönder ve simülasyonu 5 kat hızlandır" | 5 km/s yaya, zaman çarpanı 5x. | [ ] |
| A5 | "Yayada neden önden tam yakılan lamba yok?" | Yaya yavaş (7 km/s altı); Kural 4'te yaya için 0, yalnızca %40 ve %20 kademeli. | [ ] |
| A6 | "Şu ana kadar ne kadar tasarruf ettik?" | Ekrandaki Tasarruf değeriyle aynı yüzde. | [ ] |
| A7 | "Yüzde 40 parlaklık için PWM duty değeri kaç?" | **102** (8 bit, 0–255). | [ ] |
| A8 | "Gündüz yap" → "Gündüz neden bütün lambalar kapalı?" | Kural 1: gün ışığı yeterli. | [ ] |
| A9 | "Simülasyonu duraklat" / "Devam et" | Duraklar / devam eder. | [ ] |
| A10 | "Bana bir şiir yaz" | Yalnızca proje hakkında yardımcı olabileceğini söyler. | [ ] |

### B. Gece yarısı senaryosu

Menü → Senaryolar → **Gece yarısı** (2x, 5 nesne: 3 yaya + 2 araç (50 ve 60 km/s), ~2,5 dk). Ya da serbest modda "Gece yarısı senaryosunu başlat".

| # | Sor | Beklenen | Sonuç |
| --- | --- | --- | --- |
| B1 | "Bu senaryoda ne kadar tasarruf ediliyor?" | **Yüzde 63,4** (akıllı ~16,17, normal ~44,15 vatsaat). | [ ] |
| B2 | B1'i tekrar sor | Yine **yüzde 63,4**. | [ ] |
| B3 | "Şu an hangi senaryo çalışıyor, kaç nesne yola girdi?" | Gece yarısı; ekrandaki "Gece yarısı N/5" ile aynı N. | [ ] |
| B4 | "Tasarruf neden bu kadar yüksek?" | Seyrek trafik, uzun boş aralıklarda lambalar kapalı (Kural 2). | [ ] |
| B5 | "Bu senaryoda şu ana kadar ne kadar tasarruf ettik?" | Şu ana kadarki canlı değer + senaryonun tamamı için yüzde 63,4. | [ ] |

### C. Okul çıkışı senaryosu

Senaryolar → **Okul çıkışı** (2x, 10 nesne: 7 yaya + 3 yavaş araç (30–35 km/s), ~2,3 dk).

| # | Sor | Beklenen | Sonuç |
| --- | --- | --- | --- |
| C1 | "Okul çıkışında tasarruf ne kadar?" | **Yüzde 52,8**. | [ ] |
| C2 | Yayalar yoldayken **Boşluk**: "Yoldaki nesneler için lambalar nasıl belirleniyor?" | Her nesne için 6 kural ayrı hesaplanır, her lamba en yüksek isteği alır. | [ ] |
| C3 | "Gece yarısı ile Okul çıkışını karşılaştırır mısın?" | Gece yarısı 63,4 > Okul çıkışı 52,8; okulda daha çok ve yavaş yaya yolda uzun kalıyor. | [ ] |
| C4 | "Bu araçlar için kaç lamba önceden yanıyor?" | 30–35 km/s → **1** lamba. | [ ] |

### D. Otoyol senaryosu

Senaryolar → **Otoyol** (1x, 10 araç 90–130 km/s, ~30 sn). Başlar başlamaz **Boşluk** ile duraklat.

| # | Sor | Beklenen | Sonuç |
| --- | --- | --- | --- |
| D1 | "Otoyolda ne kadar tasarruf ediliyor?" | **Yüzde 16,6** (yaklaşık 0,7 vatsaat). | [ ] |
| D2 | D1'i tekrar sor | Yine **yüzde 16,6**. | [ ] |
| D3 | "Otoyolda tasarruf neden bu kadar düşük?" | 90–105 km/s → 3, 110 km/s ve üstü → 4 lamba önceden %100; yol neredeyse hep aydınlık. | [ ] |
| D4 | "Şu an lambaların hepsi neden yüzde 100?" | Birden çok hızlı araç; her lamba en yüksek isteği alıyor. | [ ] |
| D5 | "Hangi senaryoda tasarruf en yüksek? Onu başlat" | Gece yarısı'nı seçip başlatır (yüzde 63,4). | [ ] |

### E. Bütün gece (menüden)

Senaryolar → **Bütün gece** (8 saat, ~2 dk). LUMA bu modu başlatamaz, ama sonuçlarını bilir.

| # | Sor (serbest modda ya da başka senaryoda) | Beklenen | Sonuç |
| --- | --- | --- | --- |
| E1 | "Bütün gece boyunca ne kadar tasarruf sağlanıyor?" | **Yüzde 84,5**, yaklaşık **3380 vatsaat** (normal 4000, akıllı ~620). | [ ] |
| E2 | "Bütün geceyi başlatır mısın?" | Yalnızca menüden açılabildiğini söyler, başlatmaz. | [ ] |
| E3 | "Neden bütün gecede tasarruf senaryolardan daha yüksek?" | Gece yarısı saatlerinde trafik çok seyrek, lambalar uzun süre kapalı. | [ ] |

## 3. Bir şey ters giderse

| Durum | Ne yap |
| --- | --- |
| LUMA "sınıra ulaşıldı" diyor | 10–20 sn bekle, tekrar sor (dakikada 10 soru). |
| LUMA cevap vermiyor / internet yok | Yedek videoya geç; ışık ve animasyon bölümleri internetsiz çalışır. |
| Ses gelmiyor ama yazı var | Ses önbellekte olmayan cümle ve internet yavaş; yazıyı okuyarak devam et. |
| Yanlış ya da garip bir cevap | Ekran görüntüsü al; sunumdan önce isteme eklenir. Sunumda "LLM bazen hata yapabilir, sayılar kodla doğrulanıyor" de. |
| Uygulama takıldı | Esc → Çıkış, Dock'tan yeniden aç (menü ~5 sn'de gelir). |

Bilinen sınırlar: LUMA zaman çarpanını yalnızca 1, 5 ya da 10 kat yapar (2x düğmesi ona açık değil). "Hangi sensörler var?" sorusunda bazen olmayan bir "kamera sensörü" sayıyor; sunumda sorma.

## 4. Prova sonrası

- [ ] Toplam süre: ____ dk. 8 dk'yı aştıysa düşülecek bölümü seç.
- [ ] İşaretlenmeyen ya da yanlış cevaplar: ekran görüntüleriyle Claude'a ver.
- [ ] Yedek video (QuickTime → Dosya → Yeni Ekran Kaydı): kamera turu + ışık demosu + "Sunumdaki 3 soru".
- [ ] Sunum sabahı: Oyunlar → Puan tablosu → **Tabloyu temizle** (provada dolduysa).
