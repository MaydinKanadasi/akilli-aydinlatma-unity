# Revizyon incelemesi (14 Aralık 2026)

İncelenen: `develop` üzerindeki iki commit — `896efc5` (hata düzeltmeleri, devir koçluğu, Türkçe TTS okunuşu, temizlik; PR #32) ve `e368977` (kısayollar, kamera açıları, ses önbelleği, SFX, LUMA göğüs PWM, önbellekleme, Fisher-Yates; PR #34). Çalışma alanı temiz.

**Doğrulama:** EditMode testleri **55/55 geçti**, derleme uyarısı yok. Kaldırılan paketlere (UGUI, Timeline, Visual Scripting…) kodda bağımlılık yok. Dock'taki uygulama (`~/Applications/Akıllı Aydınlatma.app`) 10 Aralık 12:24'te, son commit'le aynı dakikada derlenmiş; son çalışma kayıtlarında hata yok. Önbellekte 97 ses dosyası var. Slayttaki "%84,5" hâlâ doğru (GeceTestleri: akıllı 620 Wh / normal 4000 Wh).

## Ne değişti (özet)

- **Ses:** Yelda kodu tamamen silindi. Yeni `TurkceOkunus` TTS'e giden metni Türkçe okunuşa çeviriyor (rakam, sıra sayısı, ondalık, %, km/s, birimler, CO2, PWM, ESP32). 14 test var. Hakkında ekranında "Eksik sesleri indir" düğmesi eklendi; bütün sabit cümleleri dakikada en fazla 6 istekle önbelleğe indiriyor.
- **Oyunlar:**
  - Lamba Ustası'nda "devir" kuralı geldi: nesne direği geçmiş ve önündeki lamba açıksa geride kalanı kısmak karanlık sayılmıyor. LUMA 0,6 sn ileriyi tahmin ederek uyarıyor; yakılması gereken düğme vurgulanıyor. Tanıtım Boşluk ile geçilebiliyor.
  - Kod ile üretilen ses efektleri (lamba, doğru/yanlış, geri sayım, zafer) eklendi.
  - Pil görevinin trafiği ve pili değişti (3,8 Wh).
  - "Tüm kayıtları temizle" artık yıldızları ve en iyi puanı da siliyor.
- **Simülasyon:**
  - Durum önbelleğe alınıyor (her karede yeniden hesaplanmıyor).
  - Hızlar 1–200 km/s'ye sınırlanıyor.
  - Gece/gündüz anında geçebiliyor; 2x zaman çarpanı geldi.
  - Bütün gece canlı oynatmada ve "Sonuca atla"da aynı adımlarla ilerliyor; senaryo özeti enerji sıfırlansa da doğru çıkıyor.
- **Arayüz:**
  - Serbest modda kısayollar: 1/2/3 gönder, Boşluk duraklat, G gece/gündüz, C kamera açısı, H panel.
  - Kamera açıları: Genel, Sokak, Çapraz.
  - Sohbet balonu serbest modda sağ altta sabit duruyor.
  - Esc çıkış onayını açıyor ve simülasyonu duraklatıyor; oyunlar da bu sırada bekliyor.
- **Görsel:** LUMA'nın göğsünde 5 LED'li PWM göstergesi var; parlaklığı ve boyu lambaların yüzdesine göre değişiyor.
- **Senaryolar:** "Akşam trafiği" kaldırıldı (3 senaryo kaldı). Her senaryonun kendi başlangıç hızı var; menünün arka planında Okul çıkışı dönüyor.
- **Temizlik:** URP örnek dosyaları (TutorialInfo), kullanılmayan malzemeler ve fence-low modeli kaldırıldı, gereksiz paketler çıkarıldı.

## Tartışılacaklar (önem sırasıyla)

### Sunumdan önce karar verilmeli

1. **Pil bitmeden görevi zorlaştı.**
   - Trafik değişince (8. sn'deki yaya yerine saatte 40 km'lik araç) yalnızca gereken lambaları yakan kusursuz oyuncu bile pilin **%82'sini** harcıyor; önceden bu oran %66'ydı. Gerçek bir oyuncu birkaç saniye geç kalırsa pil bitebilir.
   - Test (pay ≥ %15) yine de geçiyor: dikkatli oyuncu 3,10 Wh, hepsi açık 5,28 Wh, pil 3,8 Wh.
   - Öneri: pili **4,2 Wh** yapmak. Dikkatli oyuncu %74 harcar; hepsini açık tutan yine biter (5,28 > 4,2).
2. **Tanıtımdaki ağ zaman aşımı sesleri üst üste bindirebilir.**
   - Lamba Ustası'nda tanıtım sesi 3,5 sn içinde başlamazsa (`agTakildi`) geri sayım başlıyor, ama LUMA susturulmuyor (`OyunModu.cs` ~293. satır; `Sustur()` yalnızca Boşluk'la geçilince çağrılıyor).
   - İnternet yavaşsa tanıtım sesi geri sayımın ya da oyunun ortasında çalar, koçluk cümleleriyle karışabilir.
   - Öneri: zaman aşımıyla geçerken de `LumaSes.Sustur()` çağırmak. Gelen ses yine önbelleğe yazılır, ama çalmaz.
3. **İnternetsiz sunumda sessiz kalacak anlar.** Şu cümleler önbelleğe alınamıyor, çünkü içlerinde değişen sayılar var:
   - Tahmin Et! sonuç cümlesi (doğru sayısına göre) ve "Yeni rekor!",
   - "Tebrikler! Puan tablosunda N. sıradasınız",
   - Lamba Ustası'nın son görevdeki "Tüm seviyeleri bitirdiniz!" eki,
   - senaryo sonu ve Bütün gece sesli özetleri,
   - LUMA'nın sohbet cevapları (bunlar zaten internetsiz olmaz).
   Yazı yine görünür, yalnızca ses gelmez. Öneri: Tahmin Et! sonuç cümlelerinin (doğru sayısı 0–6, rekorlu/rekorsuz) ve puan tablosu tebriklerinin (1–10) hepsini `SabitCumleler`'e eklemek. Sonlu bir küme, eklemesi kolay.

### Düşük öncelik / ileride dikkat

4. **`SimulasyonYoneticisi.Nesneler` artık her seferinde yeni bir liste değil, paylaşılan bir tampon döndürüyor.**
   - Listeyi saklayan biri, sonraki `Spawn`/`Advance`'ten sonra değişmiş içerik görür.
   - Bir `foreach (… in sim.Nesneler)` içinde `Spawn` yapılıp sonra `State`/`Nesneler` okunursa "Collection was modified" hatası olur.
   - Bugün böyle bir kullanım yok (kontrol edildi). Bir yorumla uyarmak ya da gerekli yerde kopya almak yeterli.
5. **`TurkceOkunus` noktalı saat aralıklarını bozuk okur.** "22.00–06.00" gibi bir metin "yirmi iki.sıfır ile altı.sıfır" olur. Şu an sesli metinlerde böyle bir yazım yok (kontrol edildi); yeni cümle yazılırken "22:00" biçimi kullanılmalı.
6. **`SetObjectSpeed` artık hiçbir yerde kullanılmıyor.** Hız kaydırıcısı yalnızca sıradaki gönderimi ayarlıyor. Silinebilir ya da bırakılabilir; CLAUDE.md'deki eski açıklama güncellendi.
7. **`ZamaniSifirla` geçiş bildirimini etkileyebilir.** Serbest mod ya da senaryo başlarken simülasyon süresi sıfırlanıyor. Tek nesne geçiş bildirimi ("… geçti · 13 sn") sürerken sıfırlanırsa süre eksi görünebilir. Pratikte menüden geçerken yol temizlendiği için çok nadir.

### Sunum için fırsatlar (grafik dersi)

- **LUMA'nın göğsündeki PWM göstergesi** tam bir grafik dersi konusu: emission yoğunluğu ve ölçek, `MaterialPropertyBlock` ile nesne başına malzeme değişikliği. Slayt 3'e (ışık ve gölgelendirme) ya da canlı demoya bir cümle olarak eklenebilir.
- **Kamera açıları (C):** "Sokak" alçak açısı spot ışık havuzlarını ve gölgeleri yakından gösteriyor; ışık bölümünde kullanmak etkili olur.
- **Senaryo başlangıç hızları** (Gece yarısı 2x, Okul çıkışı 2x, Otoyol 1x) sunum temposuna uygun.
- **Sunum öncesi:** Hakkında → "Eksik sesleri indir" ile bütün sabit seslerin hazır olduğunu görmek (internet yoksa da çalarlar).

## Kararlar (14 Aralık, `feature/sunum-oncesi-duzeltmeler`)

- **1. Pil:** kabul → `PilWh` 4,2 Wh.
- **2. Tanıtım zaman aşımında `Sustur()`:** kullanıcı istemedi, dokunulmadı.
- **3. Çevrimdışı cümleler:** kabul → `TahminModu.SonucMetni` (0–6 doğru × rekorlu/rekorsuz) ve `PuanTablosu.TebrikMetni` (1–10. sıra) `TumSabitSesCumleleri` listesinde; testi `TahminTestleri.SonucVeTebrikCumleleri_SesOnbellegiListesinde`. Lamba Ustası'nın "Tüm seviyeleri bitirdiniz!" eki, senaryo ve Bütün gece özetleri hâlâ internet ister.
- **4–7 (düşük öncelik):** kullanıcı seçmedi, dokunulmadı.
- **Sunum:** yalnızca sunum planındaki tarih (16 Aralık) ve kontrol listesi güncellendi; göğüs PWM ve Sokak kamera açısı eklenmedi.
