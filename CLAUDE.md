# Akıllı Sokak Aydınlatması – Unity Simülasyonu ve LLM Asistanı Planı

Nov 24, 2026 · @Aydın · Sürüm 2 (Claude Code incelemesiyle güncellendi)

## Bu doküman ne işe yarar

Bu doküman, projenin Unity simülasyonu ve LLM asistanı aşamasını sıfırdan başlayan yeni bir sohbete ya da Claude Code'a devretmek için hazırlandı. Bağlamı, alınan kararları, takvimi ve çalışma tercihlerini tek yerde toplar; yeni oturum buradan okuyarak kaldığı yerden devam edebilir.

**Nasıl kullanılır:**

- **Claude Code (önerilen):** Bu dosyanın bir kopyası Unity reposunun kökünde `CLAUDE.md` olarak duruyor; Claude Code her oturumun başında onu kendiliğinden okur. Plan değişince önce `CLAUDE.md` güncellenir, bu Masaüstü kopyası ondan yenilenir.
- **Yeni claude.ai sohbeti:** Dosyayı sohbete ekle ve "Bu plana göre kaldığımız yerden devam edelim" de.

Claude Code bu aşama için daha uygun: C# dosyalarını doğrudan yazıp düzenler, git, npm ve Unity'yi terminalden (batchmode) kendisi çalıştırır, Unity'nin hata kayıtlarını okur. Kopyala-yapıştır ve çıktı taşıma ihtiyacı ortadan kalkar. Unity editöründe görsel kontrol ve el işi (ör. anahtar kare animasyonu) kullanıcıda kalır.

## Proje özeti ve kontrol kuralları

ESP32 tabanlı, yaya ve araç algılayıp 5 sokak lambasını PWM ile kısarak enerji tasarrufu sağlayan bir sistem. Ekip projesi; kullanıcının görevi web arayüzü ve Unity simülasyonu. ESP32/donanım tarafını kimin yapacağı henüz belli değil.

Hocanın taslağındaki maddeler: LED + LED sürücü (MOSFET), PWM ile dimmerleme, hız algılama ve ortam ışığı (gündüz/gece), hıza göre önden yakılacak lamba sayısı (aralık / hız), görüntü işleme ile yaya/araç ayırımı, anlık hesaplama, arayüz tasarımı.

**Hocanın onayladığı 6 kontrol kuralı:**

1. Gündüz tüm lambalar kapalıdır (%0).
2. Gece yolda nesne yoksa tüm lambalar kapalıdır (%0).
3. Nesnenin bulunduğu lamba %100 yanar.
4. Önündeki lambalar %40 ve %20 olarak kademeli yanar. Araçlarda, aracın `lookaheadSec` saniye içinde ulaşacağı lambalar önceden %100 yakılır: `ceil(hız_m/s × lookaheadSec / lambaAralığı)`, en fazla 4. Yayada bu sayı 0'dır.
5. Hemen arkadaki lamba %20'ye iner, daha gerideki lambalar kapanır.
6. Yaya/araç ayırımı hız eşiğiyle yapılır (7 km/s üstü araç).

"Bulunduğu lamba" = `Math.round(konum)`; JavaScript'te `Math.round(1.5) = 2`. C# port'unda aynı davranış için `Math.Floor(konum + 0.5)` kullanılmalı (`Mathf.Round` ve `Math.Round` 0.5'i çift sayıya yuvarlar).

| Parametre | Değer |
| --- | --- |
| Lamba sayısı | 5 |
| Lamba aralığı | 30 m |
| Araç için önden aydınlatma süresi | 3 sn |
| Yaya/araç hız eşiği | 7 km/s |
| Lamba gücü (%100) | 100 W |
| PWM (ESP32 LEDC) | 5 kHz, periyot 200 µs, 8 bit (0–255) |

Enerji: LED gücü duty ile doğrusal kabul edilir; akıllı güç = Σ (parlaklık/100 × 100 W). "Normal sistem" gece tüm lambaları %100 yakar (500 W), gündüz 0 W.

## Mevcut durum: web arayüzü

Web arayüzü `v0.8-demo` sürümüyle yayında (15 Aralık: LUMA grafik sorularını cevaplar, kota dolunca yedek modele geçer; `v0.7.1-demo` Türkçe ek düzeltmesi; `v0.7-demo` 14 Aralık: Unity senaryo bağlamı ve senaryo başlatma komutu; `v0.6-demo` 6 Aralık): LLM asistanı LUMA, yenilenen sistem istemi ve Unity'deki LUMA için ses uç noktası (`/api/tts`, ElevenLabs) dahil. Hocaya `v0.2-demo` inceleme için gönderilmişti; `v0.3` iki sütunlu düzeni, `v0.4` LUMA'yı ekledi.

|  |  |
| --- | --- |
| Canlı site | [akilli-aydinlatma.vercel.app](https://akilli-aydinlatma.vercel.app) (Vercel, `main`'den otomatik yayın) |
| Repo | [MaydinKanadasi/akilli-aydinlatma](https://github.com/MaydinKanadasi/akilli-aydinlatma) (açık), yerelde `~/Projects/akilli-aydinlatma` |
| Teknoloji | React 19 + Vite 8 + TypeScript 6, düz CSS, grafikler kendi SVG kodumuz (kütüphane yok) |
| Sürümler | `v0.1-demo` (temel demo), `v0.2-demo` (görsel revizyon), `v0.3-demo` (iki sütunlu düzen), `v0.4-demo` (LLM asistanı LUMA), `v0.5-demo` (LUMA'nın yeni sistem istemi) |
| Son PR'lar | #14 test vektörü betiği, #15 LLM asistanı LUMA, #16 README, #17 develop → main (v0.4), #18 LUMA sistem istemi, #19 develop → main (v0.5) |

**Özellikler:** gerçekçi yol sahnesi (gece/gündüz, kaldırım, ışık konisi ve halkası, yürüyen yaya, farlı araç), hız kaydırıcısı ve hazır butonlar, duraklat / tek adım / 1x-5x-10x, yola tıklayıp sürükleme, enerji paneli, son ~30 sn'lik zaman grafikleri, osiloskop görünümlü PWM paneli, geniş ekranda iki sütunlu düzen.

**Dosya yapısı (`src/`):** `logic/types.ts` (ortak tipler, `HistorySample`), `logic/controller.ts` (kurallar, enerji, `PWM_FREQ_HZ`, `PWM_BITS`), `hooks/useMockSimulation.ts` (simülasyon, `advance()` fonksiyonu, geçmiş kaydı; `spawn`, `setNight`, `setPaused`, `setTimeScale`, `resetEnergy`), `components/` (`RoadView`, `EnergyPanel`, `ChartsPanel`, `LineChart`, `PwmPanel`), `App.tsx`.

**Ortak veri formatı** (Unity ve ESP32 de aynısını gönderecek). Örnek: gece, 40 km/s araç, konum 2.3:

```json
{
  "source": "mock",
  "isNight": true,
  "object": { "type": "car", "speedKmh": 40, "position": 2.3 },
  "lamps": [20, 100, 100, 100, 40],
  "powerW": 360,
  "normalPowerW": 500
}
```

Hesap: bulunduğu lamba `round(2.3) = 2`; 40 km/s = 11,1 m/s, `ceil(11,1 × 3 / 30) = 2` lamba önden %100 (3. ve 4.), sonra 5. lamba %40; 1. lamba hemen arkada %20. Güç 20 + 100 + 100 + 100 + 40 = 360 W. *Dokümandaki örnek değerler her zaman koddan hesaplanarak yazılır.*

`source`: `mock` | `unity` | `esp32`. `type`: `pedestrian` | `car`. `position`: lamba cinsinden konum (1 = 1. lambanın hizası, 0 = yola giriş, 6'yı geçince nesne yoldan çıkar; yol 0–180 m). Aynı anda yolda tek nesne var.

## Hedefler ve gereksinimler

Unity simülasyonu iki derste sunulacak ve en geç 15 Aralık 2026'da hazır olacak; finaller Ocak başında. Karmaşık Mühendislik proje teslimi Ocak 2027'nin ilk haftası. Sunum kullanıcının kendi Mac'inde yapılır (yalnızca macOS derlemesi gerekir).

|  | Karmaşık Mühendislik Tasarımı (MOS2-4701) | Bilgisayar Grafiklerinin Temelleri |
| --- | --- | --- |
| Hoca | Dr. Öğr. Üyesi Arzu Türksoy (Elektrik-Elektronik) | — |
| Vurgu | Sistem davranışı: 6 kural, sensörler, enerji tasarrufu, Unity ↔ web canlı veri (dijital ikiz) | Anahtar kare (keyframe) animasyonu, ışıklandırma ve gölgelendirme |
| LLM | Şart | Şart |

Grafik hocası sınavlarda yorum ağırlıklı sorular soruyor ve kod cevaplarını sözde kod (pseudocode) olarak bekliyor; sunumda kontrol mantığının sözde kodunu göstermek faydalı olur.

**LLM şartı:** İki hoca da projeye bir LLM entegre edilmesini istiyor; ne yapacağı bize bırakıldı. Seçilen: **doğal dille kontrol + enerji analizi** yapan tek bir sohbet asistanı. Koşullar: ücretli API yok; Mac'i yoracak ağır yerel model (Ollama) yok.

Aynı çalışmanın iki derste sunulacağı iki hocaya da bildirilmeli (yapıldı mı, açık konu).

### 15 Aralık önceliği

| Zorunlu (15 Aralık) | İsteğe bağlı (zaman kalırsa) |
| --- | --- |
| Sahne, 5 lamba, 6 kural birebir | LUMA'nın tam tasarımı: eklemli kollar, işaret etme, göğüs PWM göstergesi |
| Gölge, emission, bloom, gece/gündüz geçişi | Hazır (CC0) yaya ve araç modelleri |
| Elle anahtar kareli yaya yürüyüşü, kamera turu | LUMA'nın yüz ifadeleri |
| LLM sohbeti (web + Unity), en az basit LUMA (basit şekillerden drone, salınma ve pervane anahtar kareleri) | |
| macOS derlemesi, yedek video | |

## Alınan kararlar

**Unity**

- **Ayrı repo:** [MaydinKanadasi/akilli-aydinlatma-unity](https://github.com/MaydinKanadasi/akilli-aydinlatma-unity) (açık), yerelde `~/Projects/akilli-aydinlatma-unity`, Unity `.gitignore` ile; aynı `main` / `develop` / `feature/*` + PR akışı.
- **Proje tipi:** Unity **6000.6.2f1**, Universal 3D (URP) boş şablonu (`com.unity.template.urp-blank`). URP; gölge, emission ve bloom gibi grafik dersi konularını göstermek için gerekli. Kurulu modüller: Mac ve WebGL derleme desteği.
- **Lisans:** Personal lisans etkin. Batchmode komutları çalışırken Unity Hub'da oturum açık olmalı; değilse Unity çıkış kodu 198 ile kapanır ("Access token is unavailable"). Çözüm: Hub'ı açıp profil simgesinden oturum açmak.
- **Sahne koddan kurulur:** Bir editör betiği Unity menüsüne "Akıllı Aydınlatma → Sahneyi Kur" komutu ekler; yol, kaldırımlar, 5 lamba, ışıklar ve kamera tek tıkla oluşur. Aynı metot Claude Code tarafından batchmode'da da çalıştırılır. Sahne bozulursa yeniden kurulur.
- **Kontrol mantığı:** `controller.ts`'in birebir C# karşılığı; aynı kurallar, parametreler ve veri formatı. Hesaplar `double` ve `System.Math` ile yapılır (JS sayılarıyla aynı sonuç için; `float` sınır değerlerde farklı yuvarlayabilir).
- **Birebir doğrulama:** Web reposunda küçük bir betik `controller.ts`'ten test vektörleri (konum × hız × gece/gündüz → lambalar, güç) üretip JSON'a yazar; Unity'de EditMode testi (Unity Test Framework) C# sonuçlarını bu JSON ile karşılaştırır. Aşama 2'nin kabul kriteri bu testin geçmesidir.
- **Unity otomasyonu (batchmode):** Claude Code Unity'yi terminalden çalıştırır: sahne kurulumu `-executeMethod`, testler `-runTests -testPlatform EditMode`, derleme `-buildTarget OSXUniversal`. Bu komutlar çalışırken proje Unity editöründe **açık olmamalı** (proje kilitlenir). Kayıtlar `-logFile` ile alınır; editör kaydı `~/Library/Logs/Unity/Editor.log`.
- **Unity arayüzü:** UI Toolkit (UXML/USS metin dosyaları, Claude doğrudan yazar). Türkçe karakterler (ğ, ş, ı, İ, ö, ü, ç) varsayılan çalışma zamanı temasının fontuyla doğru görünüyor (27 Kasım, kullanıcı Play'de doğruladı); ayrı font gerekmedi.
- **Modeller:** Önce basit şekillerle (küp, silindir) mantık kurulur, sonra **CC0 lisanslı** ücretsiz modellerle (Kenney, Quaternius) değiştirilir. Asset Store kullanılmaz: lisansı modellerin açık bir repoda paylaşılmasına izin vermiyor. Git LFS kullanılmaz; tek bir dosya 50 MB'ı geçerse yeniden düşünülür.
- **Grafik dersi vurguları:** Yaya yürüyüşü Animation penceresinde anahtar karelerle elle yapılır (hazır animasyon değil). Sunum açılışı için anahtar karelerle bir kamera turu hazırlanır. Lamba spot ışığının şiddeti PWM yüzdesine bağlanır; gölgeler, emission, bloom ve gece/gündüz renk geçişi eklenir.
- **Dijital ikiz (yalnızca Karmaşık dersi için, 15 Aralık sonrası):** Unity → Node.js WebSocket sunucusu → web arayüzü (`source: "unity"`). Vercel kalıcı WebSocket sunucusu barındıramaz; ikiz demosu yerelde çalışır (web `npm run dev` + yerel Node sunucusu, Unity aynı Mac'te).

**LLM asistanı**

- **Tek asistan, iki arayüz:** Web arayüzünde sağ altta sohbet paneli; Unity'de kendi sohbet paneli. İkisi de aynı sunucu fonksiyonuna istek atar.
- **Sunucu:** Web reposunda Vercel sunucu fonksiyonu `/api/chat` (`api/chat.ts`). API anahtarı yalnızca Vercel ortam değişkeninde (`GROQ_API_KEY`) ve yerelde git'e girmeyen `.env.local`'de durur (`*.local` zaten `.gitignore`'da); repo açık olduğu için asla koda yazılmaz. Kötüye kullanıma karşı basit istek sınırı (IP başına dakikalık) ve mesaj uzunluğu / geçmiş uzunluğu sınırı eklenir.
- **Yerel test:** `npm run dev` (Vite) `/api` fonksiyonlarını çalıştırmaz; yerelde `npx vercel dev` kullanılır (`npx vercel link` ve `npx vercel env pull .env.local` ile). Anahtar Vercel'de Secret türünde; `env pull` Secret değeri getirmezse kullanıcı Groq'ta yerel test için ikinci bir anahtar oluşturup `.env.local`'e kendisi yazar (Claude anahtarı görmez). `api/` klasörü mevcut `tsc -b` kapsamında değil; ayrı bir `tsconfig` ile tip kontrolüne eklenir.
- **İşleyiş:** Arayüz kullanıcının mesajıyla birlikte o anki durumu gönderir: ortak veri formatındaki anlık durum + geçmiş özeti (`smartWh`, `normalWh`, tasarruf %, simülasyon süresi sn, zaman çarpanı, duraklatma). LLM ya cevap yazar ya da tool calling ile komut döndürür; arayüz komutu uygular. Cevaplar Türkçe.
- **Komutlar:** İstemciye dönen komutlar `spawn_object(speedKmh)`, `set_night(isNight)`, `set_paused(paused)`, `set_time_scale(scale: 1|5|10)`, `reset_energy()`. Web'deki karşılıkları `useMockSimulation`'da (`spawn`, `setNight`, `setPaused`, `setTimeScale`, `resetEnergy`), Unity'dekiler `SimulasyonYoneticisi`'nde (`Spawn`, `SetNight`, `SetPaused`, `SetTimeScale`, `ResetEnergy`).
- **LLM'e verilen araç:** Tek araç `simulasyonu_ayarla` (isteğe bağlı alanlar: `isNight`, `paused`, `timeScale`, `resetEnergy`, `spawnSpeedKmh`); sunucu bunu yukarıdaki komutlara sabit sırayla çevirir. Sebep: yedek modeller (GPT-OSS) paralel araç çağrısını desteklemiyor; tek araçla "gece yap ve araç gönder" her modelde tek çağrıda olur.
- **API sözleşmesi (Unity istemcisi de aynısını kullanır):** `POST https://akilli-aydinlatma.vercel.app/api/chat`, gövde `{messages:[{role:"user"|"assistant", content}], state:{source, isNight, object, lamps, powerW, normalPowerW, smartWh, normalWh, simTimeSec, timeScale, paused}}` (son 10 mesaj, kullanıcı mesajı en fazla 500 karakter); cevap `{reply, actions:[{name, args}], model}`, hata durumunda `{error}` (Türkçe, HTTP 400/413/429/500/502). İstek sınırı: IP başına 10/dk, genel 25/dk (sunucu örneği başına).
- **Unity istemcisi:** `UnityWebRequest` ile canlı siteye (`https://akilli-aydinlatma.vercel.app/api/chat`) istek atar; masaüstü derlemesinde CORS gerekmez. Anahtar Unity'de de tutulmaz.
- **Model:** Ücretsiz katman. Birincil: Groq; kayıtta kredi kartı istemiyor, kullanım dakika/gün başına sınırlarla kısıtlı, ödeme bilgisi girilmedikçe ücret yok ([kaynak](https://community.groq.com/t/is-there-a-free-tier-and-what-are-its-limits/790)). OpenAI uyumlu API. Yedek: Google Gemini'nin uygun ülkelerde ücretsiz katmanı ([kaynak](https://ai.google.dev/gemini-api/docs/rate-limits)). Servis tek ayarla (`LLM_PROVIDER`) değiştirilebilir yazılır. Model adı, tool calling desteği ve güncel sınırlar uygulama anında kontrol edilir; ücretsiz katman koşulları değişebilir.
- **Model seçimi (26 Kasım):** Varsayılan `llama-3.3-70b-versatile` bu Groq hesabında yok (`model_not_found`). Sunucu bu durumda `GET /openai/v1/models` ile hesabın listesini alıp `openai/gpt-oss-120b` → `openai/gpt-oss-20b` → `llama-3.1-8b-instant` sırasıyla ilk uygun olana geçer ve sunucu örneği boyunca hatırlar. Kalıcı seçim için Vercel'e `GROQ_MODEL` (Config türünde) eklenebilir. Cevaptaki `model` alanı kullanılan modeli gösterir.
- **Sistem istemi (29 Kasım, web PR #18, `v0.5-demo`):** "Sen LUMA'sın" kalıbı modelin "Ben Sen LUMA" demesine yol açıyordu; kimlik üçüncü şahısla tanımlanır. İstemde LUMA'nın kimliği (adı lümenden, Unity'deki robot, yapabildikleri), proje, tasarımdaki donanım, iki ders ve 6 kuralın gerekçeleri var; ekip/hoca adlarını bilmez, uydurmaz. Üslup kullanıcı seçimiyle resmi ve öğretici ("siz"), en fazla 3 cümle, sesli okunduğu için kısaltma yerine kelime ("saatte 70 kilometre", "yüzde 87", "10 kat"); proje dışı isteklerde içerik üretmez. Durum özetinde sunucu `enYakinLamba` ve `ondenYuzde100LambaSayisi`'nı hesaplar (model lambaları yanlış eşleştiriyordu). `max_tokens` 1200 ve gpt-oss için `reasoning_effort: low` (400'de düşünme token'ları yüzünden cevaplar yarıda kesiliyor/boş geliyordu).
- **İstem değerlendirmesi:** web reposunda `npm run -s luma-degerlendirme -- <cikti.md>` 17 soruluk seti (kimlik, proje, kurallar, durum, komut, konu dışı) gerçek modelle `/api/chat` kodu üzerinden sorar (~3,5 dk; Groq dakikalık token sınırı için sorular arası 9 sn). Anahtar yerelde `.env.local`'de (`akilli-aydinlatma-yerel`, kullanıcı 29 Kasım'da `read -rs` ile yazdı; Claude değerini görmez, yalnızca biçimini denetler). İstem değişince önce/sonra çalıştırılıp karşılaştırılır.
- **LUMA'nın sesi (6 Aralık, web PR #20, `v0.6-demo`):** kullanıcı macOS Yelda sesini beğenmedi; ElevenLabs'e geçildi. Web reposunda `api/tts.ts`: `POST {text}` → ElevenLabs `eleven_flash_v2_5` (Türkçe, yarım kredi), `language_code: "tr"`, ham 16 bit PCM 22050 Hz (başlıkta `x-sample-rate`; Unity'de kod çözücü gerekmez). Ses **Alice** (`Xb7hH8MSUJpSbSDYk0k2`, kullanıcı River/Daniel/Alice/Brian örnekleri arasından seçti); Türkçe "professional" ses Ayça ücretsiz planda API'de 402 `payment_required`. Anahtar `ELEVENLABS_API_KEY`: Vercel'de Secret (üç ortam) ve yerelde `.env.local` (`akilli-aydinlatma` adlı kısıtlı anahtar: yalnızca Text to Speech + Voices Read, kredi sınırı 10000). Dikkat: ElevenLabs listesindeki kısa değer anahtar **kimliği**dir; asıl anahtar `sk_` ile başlar ve yalnızca oluşturulurken bir kez gösterilir. IP başına 8/dk, genel 20/dk, metin ≤ 700 karakter. `npm run -s tts-deneme` (sahte servis, 5 deneme), `npm run -s ses-sec -- listele | ornek <klasör> <sesKimliği>...` (örnek WAV). Ücretsiz plan: ayda 10.000 kredi (~40–80 LUMA cevabı), ticari olmayan kullanım + atıf (Unity Hakkında ekranında). Unity `LumaSes.cs`: önce disk önbelleği (`persistentDataPath/luma_ses/<sha1>.pcm`, tekrar eden cümleler kredi harcamaz), yoksa `/api/tts`; hata olursa iki kez yeniden dener, olmazsa o cümle sessiz kalır (9 Aralık: Yelda yedeği tamamen kaldırıldı, ses hiç değişmez); TTS'e giden metin `TurkceOkunus` ile Türkçe okunuşa çevrilir (rakam, sıra sayısı, %, km/s, birimler); Hakkında → "Eksik sesleri indir" bütün sabit cümleleri önbelleğe indirir (dakikada ≤ 6); `LumaSesKaynagi` (gizli AudioSource nesnesi); `LumaSes.Seviye` ile LUMA'nın ağzı sesin şiddetine göre açılır. Kullanıcı Play'de denedi: "ses iyi".
- **Veriye dayalı LUMA (14 Aralık, `feature/luma-senaryo-verisi`, iki repoda):** hoca diğer sunumlarda LLM'in her soruya aynı kalıp cevabı vermesini eleştirdi; istenen: soruya özel cevap, aynı senaryoda aynı tasarruf. Ölçüm: aynı senaryo 30/60/120 FPS ve düzensiz kare hızında en fazla 0,04 puan farklı → sabit adıma gerek yok. Unity `SenaryoHesabi` (kapalı, görünmez `SimulasyonYoneticisi`; adım = çarpan / 60 sn) 3 senaryonun ve Bütün gece'nin referans sonucunu hesaplar: Gece yarısı %63,4, Okul çıkışı %52,8, Otoyol %16,6, Bütün gece %84,5. İstekte isteğe bağlı `context` {mode, scenario{id,name,sent,total,elapsedSec}, scenarioResults[{id,name,cars,pedestrians,carSpeedMinKmh,carSpeedMaxKmh,durationSec,timeScale,smartWh,normalWh}]} (yalnızca Unity; web göndermez). Sunucu tasarruf yüzdesini kendisi hesaplar, istemde "SENARYOLAR" bölümü, `objects` artık okunur (`yoldakiNesneler`). Komut: araçta `startScenario` (yalnızca bağlam varsa; Bütün gece hariç) → `start_scenario {id}`, sırada ilk; Unity'de `SenaryoKontrol.SifirdanBaslat` (menü kartı da bunu kullanır). Komutla başlayan senaryonun tanıtımı LUMA'nın cevabından sonra okunur (`SohbetPaneli.CevapUygulaniyor`). Havuz dolu uyarısı her dolulukta bir kez yazılır. Değerlendirme: `npm run -s luma-degerlendirme -- <cikti.md> senaryo` (11 soru), `chat-deneme` 15/15, Unity 59/59.
- **Türkçe ek düzeltmesi (14 Aralık, web PR #24, `v0.7.1-demo`):** gpt-oss Türkçe eklerde kökü bozuyordu ("tasarrıfa", "senaryısı", "senaryalar"). `api/chat.ts` `turkceDuzelt`: bozuk kök düzeltilir, ekteki "ı" kökün yuvarlak ünlüsüne uydurulur; istemde ekli hâller örneklendi.
- **Grafik soruları ve kota (15 Aralık, web PR #26, `v0.8-demo`):** hoca tarzı 14 soru gerçek modelle denendi; grafik soruları konu dışı sayılıyordu. İstemde "UNITY SAHNESİ VE GRAFİK" bölümü (spot ışık = PWM, sıcak beyaz ışık, URP Lit/PBR, gölge haritası 4096 / 200 m, bloom + ACES, SmoothStep geçiş, elle anahtar kareler; animasyonları "projeyi hazırlayan öğrenci" yaptı), LUMA'nın dil modeli olduğu (düşünmez), "hızlı araç" 100 / "çok hızlı" 130 / "yavaş" 30 km/s, lambalar doğrudan yakılamaz, Unity bağlamında çarpan 1/2/5/10 (web 1/5/10), çoklu nesnede en yüksek istek. **Groq ücretsiz kotası model başına:** `gpt-oss-120b` günde 100 istek (kayan 24 saat), dakikada 8000 token; Unity'den gelen bir istek ~4500 token (istem ~3900). 14 Aralık'taki denemeler kotayı bitirdi ve canlı LUMA bir süre 429 verdi. Sunucu artık 429'da aynı soruyu bir kez, kendi kotası olan `gpt-oss-20b`'ye sorar (kalıcı değil; yedek model biraz zayıf, bir denemede yüzdeyi yanlış söyledi). Gerçek modelle toplu değerlendirme kota harcar: sunumdan önce çalıştırma. Kota kontrolü: tek küçük istekle `x-ratelimit-remaining-requests` ve `x-ratelimit-reset-requests` başlıkları okunur (anahtar yazdırılmaz). `chat-deneme` 19/19.
- **Sunum güvencesi:** İnternet ya da servis sorunu ihtimaline karşı asistanın çalıştığı anları gösteren yedek video kaydedilir.

**Robot karakteri – LUMA:** Asistan yalnızca Unity'de, yolun üstünde uçan insansı bir robot olarak görünür (adı ışık birimi lümenden). Web'deki sohbet paneli sade kalır, robot görseli yoktur.

- **Kafa:** Fener başlığı biçiminde; tepesinde ampul gibi parlayan bir anten.
- **Yüz:** Ekranda iki amber LED göz ve bir ağız. İfade emission ile değişir: düşünürken kısık, komutu uygularken gülen.
- **Göğüs:** 5 lambanın anlık parlaklığını gösteren küçük bir PWM göstergesi.
- **Kollar:** Eklemli iki kol; el sallama ve ilgili lambayı işaret etme hareketleri anahtar karelerle.
- **Uçuş:** Kafanın iki yanında pervaneler (dönüş ve havada salınma anahtar karelerle); altından yola düşen bir ışık konisi.
- **Davranış:** Asistana komut verilince ilgili noktaya uçar; örneğin araç gönderilince yolun başına gider.
- **Renkler:** Lacivert gövde, amber ışıklar. Özgün bir tasarım; başka markaların maskotlarına benzetilmez.

*Not: Bu tasarım bir başlangıç konseptidir. 15 Aralık için minimum sürüm basit şekillerden yapılmış uçan bir drone'dur (salınma, pervane, ışık konisi); kalan ayrıntılar zaman kaldıkça ve hocaların geri bildirimine göre eklenir.*

## Takvim

| Tarih | İş |
| --- | --- |
| 24–29 Kasım | Aşama 0 (kurulum) + Aşama 1 (sahne iskeleti) |
| 30 Kasım – 6 Aralık | Aşama 2 (Unity kontrol mantığı) ‖ Aşama 2b (web LLM asistanı), paralel |
| 7–12 Aralık | Aşama 3 (grafik, anahtar kareler) + Aşama 4 başlangıcı (Unity arayüzü, LUMA sohbeti) |
| 13–15 Aralık | macOS derlemesi, yedek video, iki ders için sunum provası — **15 Aralık hedef** |
| 16 Aralık – 3 Ocak | Aşama 5 dijital ikiz (Karmaşık dersi) + tampon |

Kullanıcının müsaitliği değişken olduğu için ikizden sonra tampon bırakıldı. Bir hafta kayarsa önce "İsteğe bağlı" sütunundaki işler düşer.

## Aşamalar ve kabul kriterleri

Her aşama bir ya da birkaç `feature/*` dalı ile yapılır ve PR ile `develop`'a birleştirilir. Bir aşama, kabul kriteri sağlanınca biter.

**Aşama 0 – Kurulum**

- [x] Unity Hub ve Unity 6 kurulumunu kontrol et → 6000.6.2f1, Mac + WebGL modülleri
- [x] Unity Hub'da oturum aç (Personal lisans zaten etkindi, 23 Eylül 2026)
- [x] `~/Projects/akilli-aydinlatma-unity` konumunda Universal 3D (URP) projesi oluştur (batchmode; URP 17.6.0, Input System, Test Framework hazır)
- [x] Unity `.gitignore` ile git'i başlat, GitHub'da `akilli-aydinlatma-unity` reposunu aç (açık), `develop` dalını varsayılan yap
- [x] Groq hesabı aç, API anahtarı al (kullanıcı yaptı, 24 Kasım; anahtar adı `akilli-aydinlatma`, doğrudan Vercel'e `GROQ_API_KEY` olarak Production + Preview + Development ortamlarına **Secret** türünde kaydedildi; hiçbir dosyada ya da sohbette yok)

Kabul: Boş URP projesi açılıyor, repo GitHub'da.

**Aşama 1 – Sahne iskeleti**

- [x] Editör betiği: "Akıllı Aydınlatma → Sahneyi Kur" menü komutu (batchmode'da da çalışır) → `Assets/Editor/SahneKurucu.cs`
- [x] Ölçek 1 birim = 1 m; 5 lamba 30 m arayla (30, 60, 90, 120, 150 m), yol 0–180 m, iki yanda kaldırım
- [x] Her lambada direk, armatür ve bir Spot Light; yönlü ışık (güneş/ay) ve yola bakan kamera

Kabul: Boş sahnede menüden tek tıkla yol ve lambalar oluşuyor; tekrar çalıştırınca eskisini silip yeniden kuruyor. **Sağlandı** (24 Kasım; menüden ve batchmode'dan denendi, tekrar kurulumda nesne sayısı aynı: 67).

Notlar:
- Sahne `Assets/Scenes/Sokak.unity` olarak kaydedilir ve derleme listesindeki tek sahnedir. Malzemeler `Assets/Materials/Sahne/` altındadır. Yol X ekseni boyunca uzanır: dünya X = konum × 30 m. Direkler +Z kaldırımında.
- Sahne her kurulumda sıfırdan oluşturulur: bu sahnede elle yapılan değişiklikler kalıcı olmaz, kalıcı olması gerekenler `SahneKurucu.cs`'e yazılır. Her kurulumda sahne dosyasındaki iç kimlikler değiştiği için git'te büyük ama anlamsız bir fark görünür; normaldir.

**Aşama 2 – Kontrol mantığı**

- [x] `controller.ts`'in C# karşılığı (kurallar, `ClassifyBySpeed`, enerji hesabı; `double` ile) → `Assets/Scripts/Mantik/KontrolMantigi.cs` (`AkilliAydinlatma` assembly'si, UnityEngine'e bağlı değil)
- [x] Web reposunda test vektörü betiği (`npm run -s test-vektorleri`, 2877 durum), Unity'de EditMode testi (`Assets/Tests/EditMode/`) → 5/5 geçti, 24 Kasım. Kontrol mantığı değişirse iki taraf birlikte güncellenir ve JSON yeniden üretilir.
- [x] Simülasyon yöneticisi: nesne gönderme, hız, duraklatma, zaman çarpanı → `Assets/Scripts/Simulasyon/SimulasyonYoneticisi.cs` (web'deki `useMockSimulation` ile aynı adım; komut adları LLM araçlarıyla aynı)
- [x] Sensör alanları; yaya (turuncu kapsül, karşı kaldırımda) ve araç (kırmızı kutu, sağ şeritte) basit şekillerle hareket ediyor → `SensorAlani.cs`. Sensörler yol girişinde ve her lambanın hizasında; geçilince yeşil yanar, iki sensör arası süreden hız ölçülür. **Fizik tetikleyicisi (trigger) yerine süpürme kontrolü** kullanıldı: 10x'te hızlı araç bir karede sensörü atlayabiliyor; iki kare arasındaki aralık kontrolü atlamaz (testle doğrulandı).
- [x] Spot ışık şiddeti ve armatür parlaması = PWM yüzdesi → `LambaKontrol.cs`
- [x] Geçici geliştirici paneli (IMGUI, `GelistiriciPaneli.cs`); 27 Kasım'da UI Toolkit arayüzüyle (`ArayuzPaneli`) değiştirildi ve silindi.

Kabul: EditMode testi geçiyor: aynı konum ve hızda lamba yüzdeleri ve güç web arayüzüyle birebir aynı. **Sağlandı** (24 Kasım; 12/12 test, Play modunda 50 km/s araç için `0 0 20 100 100`, 220 W ve ölçülen hız 50,0 km/s görüldü).

**Aşama 2b – LLM asistanı (web)**

- [x] `api/chat.ts` Vercel fonksiyonu, Groq bağlantısı, araç tanımı, istek sınırı, `tsconfig.api.json` ile tip kontrolü
- [x] Web'de sohbet paneli (`src/components/ChatPanel.tsx`, istemci `src/logic/chat.ts`); komutlar simülasyona uygulanır ve etiket olarak gösterilir
- [x] Test: yerel `vercel dev` yerine sahte LLM'e karşı `npm run -s chat-deneme` (13 deneme) + Vercel önizlemesinde (dal adresi, Vercel girişi ister) gerçek Groq ile kullanıcı denemesi. `GROQ_API_KEY` Vercel'de (kullanıcı girdi).
- [x] `develop` → `main` ile canlı siteye yayın: `v0.4-demo` (26 Kasım, PR #17). Canlı `/api/chat` doğrulandı; kullanılan model `openai/gpt-oss-120b`.

Kabul: "Gece yap ve 70 km/s hızla bir araç gönder" komutu uygulanıyor; "Şu ana kadar ne kadar tasarruf ettik?" sorusuna güncel veriyle cevap geliyor. **Sağlandı** (26 Kasım, Vercel önizlemesinde; PR #15).

Önizlemede bulunan ve çözülenler: hesapta varsayılan model yok → otomatik yedek model; paralel araç çağrısı → tek araç tasarımı; cevapta Markdown (`**`) → istemde düz metin kuralı ve sunucuda temizleme; sayılarda nokta → Türkçe ondalık virgül kuralı. Hata mesajları Groq'un HTTP ve hata kodunu içerir (teşhis için).

**Aşama 3 – Grafik**

- [x] Gölgeler, armatürde HDR emission, URP Global Volume ile bloom + ACES tonemapping + pozlama +1 EV (26 Kasım; kullanıcı editörde Bloom açık/kapalı karşılaştırdı)
- [x] `PC_RPAsset` içinde ek ışık gölge alanı (Additional Lights Shadow Atlas) 4096, gölge mesafesi 50 → 200 m (kamera yola ~70 m uzakta; 50 m'de gölgeler çizilmiyordu). Uyarı kalktı (26 Kasım).
- [x] Spot ışık şiddeti 80 → 150; kamera yukarıdan yan bakış (90, 55, -48), FOV 60 (26 Kasım, önizlemelerle seçildi). Bloom/tonemapping sonrası şiddet yeniden gözden geçirilir.
- [x] Gece/gündüz geçişi: `OrtamGecisi.cs`, 3 sn yumuşak geçiş (SmoothStep): yönlü ışık rengi/şiddeti/açısı, ortam ışığı, Skybox/Procedural gökyüzü (`Gokyuzu.mat`). Kurallar anında, görünüm yumuşak (26 Kasım, Play'de denendi)
- [x] Eklemli yaya prefabı: `Assets/Prefabs/Yaya.prefab`, basit şekillerden, boş Animator (`Assets/Animations/Yaya.controller`) → `Assets/Editor/YayaKurucu.cs`; sahnede eski kapsülün yerinde (26 Kasım; kullanıcı prefab modunda Bacak_Sol'u döndürüp eklemin kalçadan döndüğünü doğruladı)
- [x] Yaya yürüyüşü: `Assets/Animations/YayaYuru.anim` (1 sn, döngü), kullanıcı Animation penceresinde elle girdi (26 Kasım). Anahtarlar: Bacak_Sol 0:-25, 30:20, 60:-25; Bacak_Sag 0:20, 30:-25, 60:20; Diz_Sol 0:5, 30:35, 60:5; Diz_Sag 0:35, 30:5, 60:35; Omuz_Sol 0:20, 30:-25, 60:20; Omuz_Sag 0:-25, 30:20, 60:-25; Kalca Position.y 0:0,87, 15:0,93, 30:0,87, 45:0,93, 60:0,87. Klip kontrolü: Save Project sonrası `.anim` dosyasındaki `m_EditorCurves` okunur.
- [x] LUMA drone'u: `Assets/Prefabs/Luma.prefab` basit şekillerden (`Assets/Editor/LumaKurucu.cs`; lacivert gövde, fener başlığı kafa, amber LED gözler/ağız/anten ampulü, iki pervane, altında amber spot ışık), sahnede (75, 12, -10), ölçek 3. Salınma/pervane klibi `Assets/Animations/LumaSalinma.anim` (2 sn, 120 kare, döngü) kullanıcı tarafından elle girildi (27 Kasım). Anahtarlar: Govde Position.y 0:0, 60:0,08, 120:0; Govde Rotation.z 0:-3, 60:3, 120:-3 (Clamped Auto: uçlarda yavaşlar); Pervane_Sol Rotation.y 0:0, 120:1440; Pervane_Sag Rotation.y 0:0, 120:-1440 (Both Tangents → Linear: sabit hız, saniyede 720°). Sunumda interpolasyon örneği: salınmada Clamped Auto, pervanede Linear. Tangent kontrolü: `.anim` `m_EditorCurves`'te `tangentMode` 136 = Clamped Auto, 69 = Linear.
- [x] Animator hızı simülasyona bağlı: `SimulasyonYoneticisi.YayaAnimasyonHizi` = hız (m/s) / 1,4 m (`YayaDonguBoyuM`, klipte bir döngünün ilerleyişi) × zaman çarpanı, duraklatınca 0 (26 Kasım; kullanıcı Play'de denedi, 13/13 test)
- [x] Araç farları (27 Kasım): araç basit şekillerden kasa + kabin + 4 teker (`SahneKurucu.AracKur`; kök boş nesne, yol seviyesinde, ölçeklenmez). Önde iki Spot Light (`FarSiddeti` 250, `FarMenzili` 40 m, `FarAcisi` 50°, `FarEgimi` 2,5° aşağı, gölgesiz) ve parlayan far camları, arkada kırmızı stop camları (yalnızca emission). `AracFarlari.cs` gece yakar, gündüz söndürür (anında; ortam geçişini beklemez); `SimulasyonYoneticisi.OrtamiUygula` çağırır. Kullanıcı Play'de denedi; 14/14 test.
- [x] Kenney CC0 araçlar ve yol çevresi (6 Aralık, kullanıcı Play'de denedi): kenney.nl'den Car Kit 3.1 (4,6 MB) ve City Kit Suburban (2,9 MB) indirildi (kullanıcı onayıyla); projeye yalnızca kullanılanlar kopyalandı (`Assets/Models/Kenney/Araclar`: sedan, suv, taxi, hatchback-sports, van, police; `Assets/Models/Kenney/Banliyo`: building-type-a…h, k, l, tree-large, tree-small, planter, fence-low, fence-1x4; her klasörde `Textures/colormap.png` ve `License.txt`; toplam 1,5 MB). Unity FBX'leri URP Lit ile doğrudan içe aktarıyor. `Assets/Editor/CevreKurucu.cs`: `AracGovdesiEkle` (model boyu 4,4 m'ye ölçeklenir, önü "front" adlı alt nesnelerden bulunup +X'e döndürülür, tekerlekler y=0; far/stop camları ve far ışıkları sınır kutusuna göre yerleşir), `CevreKur` (sabit tohum 2026: iki yanda 15–19 m arayla ön bahçeli evler (ölçek 7,5, ön bahçe 9 m, %50 çit), lamba tarafında lambaların arasında büyük ağaçlar, yaya tarafında küçük ve daha geride ağaçlar (ana kameradan yayaları örtmesin), kaldırım kenarında çiçeklikler), `KomutSatirindanOlc` (model ölçüleri). Yaya prefabı (elle anahtar kare) değişmedi. Bank/durak bu setlerde yok. Durdur düzeltmesi: `SenaryoKontrol.Durdur` çalışan senaryoda yolu temizler ve LUMA'yı susturur (önce yalnızca yeni gönderimi kesiyordu, 5x'te çalışmıyor gibi görünüyordu).
- [ ] Bank, otobüs durağı gibi sokak eşyaları (isteğe bağlı; başka bir Kenney seti gerekir)

Kabul: Grafik dersinin anahtar kare ve ışıklandırma konuları sahnede tek tek gösterilebiliyor.

Başlangıç notları (Aşama 3 için, 26 Kasım):
- Işık ayarları: spot ışığın %100 şiddeti, menzili ve açısı `Assets/Editor/SahneKurucu.cs`'teki `IsikSiddeti` (250), `IsikMenzili` (45 m), `IsikAcisi` (165°), `IsikIcOrani` (0,85) sabitlerinde (26 Kasım: 150 / 25 m / 110°'de yaya iki lamba arasında koninin dışında kalıp kararıyordu; önizlemede M = 220 / 40 / 150° / 0,7 ve D karşılaştırıldı, kullanıcı Play'de D'yi seçti); armatür parlaması `ArmaturIsimasi` (HDR, %100'de 5; 20 denendi, haleler ışık havuzlarını örtüyordu). Çalışma anında yüzdeye göre ölçekleme `LambaKontrol.YuzdeUygula`'da.
- Gece/gündüz: `OrtamGecisi` (Simulasyon nesnesinde) gece ve gündüz anahtar değerleri arasında tek bir t (0 gece, 1 gündüz) ile ara değerler; geçiş gerçek zamanla ilerler (zaman çarpanı ve duraklatma etkilemez). Gökyüzü malzemesinin çalışırken kopyası değişir, varlık dosyası değişmez. Varsayılan kamera 48° aşağı baktığı için gökyüzü kadraja girmez (kamera turunda görünür); zemin 600 × 600 m, kenarı kadrajda görünmesin diye. Önizleme aracında `-gunduz` seçeneği var.
- Gölge alanı: `Assets/Settings/PC_RPAsset.asset` (kalite seviyesi PC, `m_CurrentQuality: 1`). Ek ışık gölgeleri açık; atlas 4096, gölge mesafesi 200 m.
- Son işlem: `SahneKurucu.GorselEfektleriKur` sahneye `GlobalVolume` ekler; profil `Assets/Settings/SokakVolumeProfili.asset` (Bloom eşik 1, şiddet 0,8, yayılım 0,65; Tonemapping ACES; Color Adjustments pozlama +1 EV). Değerler `SahneKurucu`'daki sabitlerde, her kurulumda profile yeniden yazılır. Kamerada post-processing ve SMAA açık. Projenin varsayılan profilinde bloom 0 ve tonemapping yok (değiştirilmedi). Editörde Inspector'dan profili değiştirmek varlık dosyasını değiştirir; sahne kurulumu geri alır.
- Kamera: `SahneKurucu.KameraKur` (90, 55, -48) → (90, 0, 2), FOV 60: 5 lamba eşit aralıklı, kısılma düzeni yan yana okunur. Çapraz (sinematik) açı denendi, uzak lambalar çok küçüldüğü için varsayılan yapılmadı; sinematik açılar Aşama 4'teki kamera turunda.
- Anahtar kare animasyonları (yaya yürüyüşü, LUMA salınma/pervane) ders gereği kullanıcı tarafından Animation penceresinde **elle** yapılır; Claude adım adım yönlendirir, animasyonu koddan üretmez. Animasyonlu nesneler sahne her kurulduğunda kaybolmaması için prefab olarak tutulur ve `SahneKurucu` prefabı sahneye yerleştirir (araç hâlâ kodla oluşturulan kutu).
- Yaya prefabı (`YayaKurucu`): kök `Yaya` (Animator, applyRootMotion kapalı, ayak tabanı y=0, yüzü +Z; sahnede Y 90° döndürülüp +X'e bakar). Eklemler boş nesneler: `Kalca` (y 0,95) → `Govde` → `Bas`, `Omuz_Sol/Sag` → `Dirsek_Sol/Sag`; `Kalca` → `Bacak_Sol/Sag` (kalça eklemi) → `Diz_Sol/Sag`. Görünen şekiller `*_Sekil` (döndürülmez). Yürüyüşte salınım = eklemin Rotation.x'i (eksi = öne; dizde artı = geriye bükülme); adım açıldıkça ayaklar yerden kalktığı için `Kalca` Position.y hafifçe alçaltılır. Kökün konumu animasyonlanmaz (simülasyon ilerletir). **Eklem adları klipteki yollardır, değiştirilmez.** Sahne kurulumu prefab varsa yeniden oluşturmaz; "Akıllı Aydınlatma → Yaya Prefabını Yeniden Oluştur" onay sorup baştan kurar (controller ve klipler korunur). Malzemeler `Yaya` (turuncu ceket), `YayaPantolon`, `YayaTen`, `YayaAyakkabi`.
- Editörde prefab modu: Project'te `Prefabs/Yaya`'ya çift tıkla (Scene sekmesinde açılır). Prefab modunda sağ üstteki **Auto Save** kapalı tutulur (denemeler prefaba yazılmasın); çıkarken "Don't Save". Kullanıcının düzeni bozulursa **Layout ▾ → Default** (Hierarchy solda, Inspector sağda). Inspector yalnızca seçili nesneyi gösterir. Kullanıcı Rotation yerine Position'a yazabiliyor: satır adını açıkça belirt.
- Arayüz (Aşama 4'ten beri `ArayuzPaneli`, UI Toolkit) ekranın üstünde yatay şerit (kontroller | durum | enerji); "Gizle" ile küçük düğmeye iner.
- Önizleme aracı: `Assets/Editor/SahneOnizleme.cs`, Play gerekmeden kameradan PNG çeker (gece, araç konum 3,43, lambalar 0 20 100 100 100; panel görüntüde yok). `$U -batchmode -quit -projectPath . -executeMethod SahneOnizleme.KomutSatirindanCek -onizleme <cikti.png> [-kameralar "ad=x,y,z,bakX,bakY,bakZ,fov;..."] -logFile <kayıt>`; `-yaya <konum>` araç yerine yayayı gösterir, lambaları kurallardan (5 km/s yaya) hesaplar, `-isik "siddet,menzil,aci,icOran"` sahneyi değiştirmeden spot ayarı dener, `-adimpozu` eklemleri bir adım pozuna çevirir (eklem noktalarını kontrol için; yakın plan için `-kameralar "yan=90,1.3,-11,90,1,-5,22"`). Görsel değişiklikleri kullanıcıya göstermeden önce kontrol etmek ve seçenekleri karşılaştırmak için. HDR (half float) dokuya çizer: 8 bitlik hedefte URP HDR'yi kapatıyor, bloom görünmüyordu. Çekmeden önce `DynamicGI.UpdateEnvironment` ve bir ısınma karesi: yoksa ilk kare soluk/mavimsi çıkıyor.
- Her görsel değişiklikten sonra: batchmode ile sahneyi kur + EditMode testlerini çalıştır (34 test), sonra kullanıcıdan editörde Play ile ekran görüntüsü iste.

**Aşama 4 – Unity arayüzü ve sunum**

- [x] Enerji paneli ve kontroller (27 Kasım): `Assets/UI/Arayuz.uxml` (düzen), `Arayuz.uss` (renkler web ile aynı), `Tema.tss` (`unity-theme://default`), `ArayuzPanelAyarlari.asset` (PanelSettings; `SahneKurucu.ArayuzKur` her kurulumda yeniden yazar: ScaleWithScreenSize, referans 1600 × 900, genişliğe göre; 1920'de yazılar küçük kalıyordu). `Assets/Scripts/Arayuz/ArayuzPaneli.cs` Simulasyon nesnesinde: hazır düğmeler (5/50/90 km/s), hız kaydırıcısı + Gönder, gece/gündüz, duraklat, 1x/5x/10x, enerji sıfırlama; durumda nesne, sensör hızı, 5 lamba çubuğu (% ve PWM duty), enerjide anlık güç, tasarruf ve Wh çubukları. Değerler her kare simülasyondan okunur. Sayılar ondalık virgülle (`ArayuzPaneli.SayiYaz`). 15/15 test.
  - USS'te `:last-child` desteklenmiyor (içe aktarmada "Unknown pseudo class" uyarısı); sınıflarla çözüldü.
  - Retina Mac'te Game sekmesi varsayılan olarak düşük çözünürlükte çizip 2x büyütüyor ve arayüz bulanık görünüyor: menüde "Akıllı Aydınlatma → Game Görünümünü Keskinleştir" (Low Resolution Aspect Ratios kapanır, Scale 1x). Derlemeyi etkilemez.
  - Kullanıcı tam ekran uygulamadayken Unity penceresi başka bir Space'te kalıyor: arka plan ekran görüntüsünde Game sekmesi güncellenmiyor ve pencere bu Space'e taşınamıyor. Görsel kontrolü kullanıcı ekran görüntüsüyle yapar; menü komutları (`app_menu`) yine çalışır.
  - Editör açıkken sahne kurulumu ve derleme: `app_menu` ile Assets → Refresh, "Akıllı Aydınlatma → Sahneyi Kur", Edit → Play Mode → Play (aynı öğe durdurur); hatalar proje içindeki `Logs/Editor.log`'da.
- [x] LUMA sohbet paneli (29 Kasım): cevabı LUMA'nın kendisi verir. `SohbetIstemcisi.cs` (`Assets/Scripts/Sohbet/`): `UnityWebRequest` ile canlı `/api/chat`, istek gövdesi elle yazılır (JsonUtility `"object": null` yazamıyor; `"source":"unity"`), cevap JsonUtility ile çözülür, komutlar `EylemleriUygula` ile `SimulasyonYoneticisi`'ne. `SohbetPaneli.cs`: sağ altta küçük yazma alanı (Enter ile gönder; Ses / Geçmiş / Temizle / Küçült), cevap LUMA'nın başının üstündeki konuşma balonunda harf harf (30 harf/sn) ve komut etiketleriyle; balon her kare dünya → ekran → panel koordinatıyla LUMA'yı izler. `LumaSes.cs`: macOS `/usr/bin/say -v Yelda -r 190 -f <geçici dosya>` (ücretsiz, internetsiz; yalnızca Mac'te, tercih PlayerPrefs'te). `LumaKontrol.cs` (sahnedeki LUMA örneğinde, `SahneKurucu.LumaKur` ekler): düşünürken amber ışıklar nabız gibi kısılır, komutta 3 sn parlar ve ağız genişler, konuşurken ağız açılıp kapanır, araç/yaya gönderilince yolun başına (x 15 m) uçup 6 sn sonra döner. Temizle geçmişi siler (sunucuya giden geçmiş de). 20/20 test (`SohbetTestleri`: gövde, kaçış, son 10 mesaj, cevap/hata çözme, komut uygulama). Kullanıcı Play'de denedi: komutlar uygulanıyor, ses geliyor.
- [x] Anahtar karelerle kamera turu (29 Kasım): `Assets/Prefabs/KameraTuru.prefab` (Camera + Animator, ana kamerayla aynı görüntü ayarları; `Assets/Editor/KameraTuruKurucu.cs`), klip `Assets/Animations/KameraTuru.anim` (16 sn, 960 kare, döngü yok) kullanıcı tarafından elle girildi. Anahtarlar (kökün Position / Rotation x, y): 0: (-15, 12, -28) / (7,6, 68,2) yolun başından geniş açılış; 240: (25, 2,5, -9) / (-0,6, 78,7) yola yakın alçak; 480: (68, 12,5, -24) / (5, 35,5) LUMA yakın planı; 720: (150, 30, -40) / (27,9, -45) yüksekten genel; 960: (90, 55, -48) / (47,73, 0) = ana kamera (geçiş görünmez). Açılar önizleme aracıyla (`-kameralar`) seçildi; rotasyon LookAt'ten hesaplandı (x = atan2(-dy, yatay), y = atan2(dx, dz)). `KameraTuru.cs` (sahnedeki örnekte): Play başında kendiliğinden ve üst paneldeki "Kamera turu" düğmesiyle başlar; turda gece, 1x, 50 km/s araç, ana kamera kapalı, arayüz gizli (`tur-modu` sınıfı, yalnızca "Turu atla"); bitince önceki zaman çarpanına döner. Klip boşsa tur başlamaz. Prefabın varsayılan duruşu (0, 0, 0): kayıtta yazılan her değer anahtar oluşturur. Menüde "Kamera Turuna Hazırla". Kullanıcı Play'de izledi ("tur güzel oldu"); 20/20 test.
- [x] Çoklu nesne (29 Kasım, yalnızca Unity): `KontrolMantigi.ComputeLampLevelsForAll` / `ComputeStateForAll` (her nesneye 6 kural ayrı, her lamba en yüksek istek; tek nesnede eskisiyle birebir aynı, testle doğrulandı), `SystemState.Objects`. `SimulasyonYoneticisi`: nesne listesi, `Spawn` yeni nesne ekler (havuz doluysa false), `Nesne` = en son gönderilen, `Nesneler`, `NesneSayisi`, `YoluTemizle`; aynı türde takip mesafesi (araç 9 m, yaya 1,5 m; sollama yok), giriş doluysa eksi konumdan başlar; sensör hızı nesne başına. Sahnede 6 araç (`Arac`, `Arac_2`… kırmızı/mavi/beyaz/sarı/yeşil/gri) ve 6 yaya (`Yaya`, `Yaya_2`…, farklı ceket malzemeleri). Arayüzde "2 araç, 1 yaya · en önde: …". LUMA'ya giden durumda `objects` listesi (web sunucusu henüz yalnızca `object`'i okuyor; `stateSummary` güncellenecek). Web arayüzü tek nesne. Hocaya bildirilecek.
- [x] Senaryolar (29 Kasım): `Senaryolar.cs`, nesneler senaryonun başından itibaren belirli zamanlarda girer (aynı anda birden çok): Akşam trafiği (12 nesne, aynı anda 3–4 araç), Gece yarısı (5, seyrek), Okul çıkışı (10, yayalar + yavaş araçlar), Otoyol (10, 90–130 km/s). Başlarken yol temizlenir ve gece olur; hepsi geçince biter. `SenaryoKontrol` (Simulasyon nesnesinde), arayüzde Senaryo satırı ve başlıkta "Senaryo: Akşam trafiği 5/12". Kamera turu senaryoyu durdurur. 28/28 test. Kullanıcı Play'de denedi.
- [x] Giriş menüsü (29 Kasım): `GirisMenusu.cs` (Simulasyon nesnesinde, `DefaultExecutionOrder(100)`), Arayuz.uxml'deki `giris` bölümü. Uygulama menüyle açılır: arkada tur kamerası yolun önünde süzülür (merkez (90, 3, 0), yarıçap 80, yükseklik 26, ±35°), yolda Akşam trafiği döner (1x, bitince yeniden). LUMA ilk açılışta sesli karşılar. Serbest mod (yol + enerji sıfır, 5x), Senaryolar (kartlar: ad, açıklama, araç/yaya sayısı), Kamera turu (menüden başlarsa bitince menüye döner; üst paneldeki düğmeyle başlarsa simülasyonda kalır), Oyun (yakında, soluk), Hakkında (proje, 6 kural, çoklu nesne kuralı, dersler, LUMA), Çıkış (`Application.Quit`). Kökte `menu-modu` sınıfı simülasyon arayüzünü gizler. Simülasyonda üst panelin solunda "‹ Menü" (panel gizliyken de); senaryodan dönünce kartlar açık gelir. Kamera turu artık kendiliğinden başlamıyor (`otomatikBasla` false, `KameraTuru.Bitti` olayı). Kullanıcı Play'de denedi.
- [x] Bütün gece (30 Kasım): menüde "Bütün gece (8 saat, yaklaşık 2 dakika)". `GeceHesabi.cs` (UnityEngine'siz): 22:00–06:00 saatlik profil (araç 120/80/40/20/12/10/20/60, yaya 30/15/6/3/2/2/3/15), sabit tohumlu (2026) varışlar (araç 35–70, yaya 3,5–6 km/s), özet hesabı (kWh, %, TL, CO2, yıllık 365 gece, 1000 lambalık ilçe ölçeği). Varsayımlar: **1 kWh = 4 TL** (kullanıcı onayladı, ekranda "varsayım"), 0,44 kg CO2/kWh. `ButunGece.cs`: 240 kat hız (`SimulasyonYoneticisi.DisCarpan`, adımlar 1 sn'ye bölünür), üstte saat + ilerleme + canlı tasarruf, "Sonuca atla" (kalanı tek karede), özet ekranı (satırlar + saat saat tasarruf sütunları) ve LUMA'nın sesli özeti; kökte `gece-modu`. Tam gece testi: akıllı 620 Wh / normal 4000 Wh, tasarruf %84,5. 32/32 test. Kullanıcı Play'de denedi. Not: varsayılan fontta "₂" ve "≈" olmayabilir; arayüzde "CO2" ve "yaklaşık" yazılır.
- [x] "Sen mi akıllı sistem mi?" oyunu (30 Kasım): menüden açılır. `OyunHesabi.cs` (UnityEngine'siz): 60 sn, sabit trafik (10 araç, 2 yaya), oyuncu 5 lambayı %0/%100 yakar; yaya bulunduğu lamba kapalıysa, araç bulunduğu ya da önündeki lamba kapalıysa "karanlıkta" (Kural 4'ün gerekçesi; akıllı sistem hep sağlar). Puan = %60 güvenlik (karanlıkta kalınmayan nesne-saniye) + %40 tasarruf. Hepsi açık 60, hepsi kapalı 40, akıllı sistem 67,3 (%18,3 tasarruf). İlk taslakta araçta yalnızca bulunduğu lamba aranıyordu ve yoğun trafikte akıllı sistem yalnızca %11,7 tasarrufla kolay geçiliyordu (oyun önden aydınlatmayı israf gibi gösteriyordu); düzeltildi. `OyunModu.cs`: giriş kartı, 1–5 tuşları (Input System; runtime asmdef'e `Unity.InputSystem` eklendi) ve ekran düğmeleri, `SimulasyonYoneticisi.ElKontrolLambalari` ile lambalar oyuncuyu gösterir, akıllı sistem arka planda aynı trafikle ölçülür, sonuç tablosu ve LUMA'nın sesli kararı; kökte `oyun-modu`. 34/34 test. Kullanıcı Play'de denedi.
- [x] Sade arayüz ve senaryo anlatımı (6 Aralık, kullanıcı Play'de denedi): üstteki üç sütunlu panel yerine ince şerit (‹ Menü, gece/gündüz rozeti, 5 lamba % ve PWM duty, yoldaki nesneler, Akıllı/Normal güç, Tasarruf/Toplam, Kontroller, Kamera turu, Gizle); kontroller (gönderme, hız, gece/gündüz, duraklat, 1x/5x/10x, enerjiyi sıfırla, sensör hızı, senaryolar) "Kontroller" düğmesiyle açılan `cekmece`'de; Wh çubukları kaldırıldı. Senaryo dışında yol dolup boşalınca alt ortada 5 sn'lik sessiz bildirim (`ArayuzPaneli.GecisBildirimi`: "Araç (50 km/s) geçti · 13 sn · tasarruf %58" ya da "3 nesne geçti…"). `SenaryoAnlatici.cs`: senaryo başında LUMA tanıtımı, olay anlarında hazır cümleler (ilk ≥60 km/s araç: önden tam yakma; ilk yaya: kademeli %40/%20; yolda ≥3 nesne: en yüksek istek), LUMA meşgulse bir cümle bekletilir (`LumaSes.Mesgul` = istek bekliyor ya da konuşuyor); senaryo kendiliğinden bitince `senaryo-ozet` kartı (araç/yaya, süre, normal/akıllı Wh, tasarruf %) ve sesli özet; Tekrar / Başka senaryo (`GirisMenusu.SenaryolariAc`) / Serbest mod. Menüdeki arka plan trafiğinde anlatım ve özet yok. `SenaryoOynatici.Basladi` olayı, `SohbetPaneli.LumaSoylesin`. 34/34 test.
- [x] Oyun merkezi (7 Aralık, PR #32; menüde tek "Oyunlar" düğmesi, kartlar iki sütunda; Bütün gece Senaryolar panelinde): **Lamba Ustası** 3 görev (`OyunHesabi.Seviyeler`: Eve dönüş = tek lamba; LUMA ile ortak = ilk 2 lamba LUMA'da; Pil bitmeden = pil çubuğu, `PilWh`), lambalar sönmez: kısık %20 / tam %100, güvenlik eşiği %40, yıldız 60/70/80 (yoğun seviyede akıllı sistemin biraz altı), kilit yok, ilerleme anahtarları `OyunV3…`; **Tahmin Et!** (`TahminHesabi`/`TahminModu`) çocuklara uygun 16 yorum sorusundan karışık 6'sı, puan 100 üzerinden (yalnızca doğru sayısı), sorular arası "Soru N / 6" geçişi; **Puan tablosu** (`PuanTablosu`, PlayerPrefs JSON, oyun başına en iyi 10, sonuç kartında ad girişi). "Gece Yürüyüşü" (oyuncunun yürüttüğü Çağla) denendi, kullanıcı beğenmedi ve kaldırıldı.
- [x] macOS derlemesi (7–9 Aralık): `Assets/Editor/Derleyici.cs` (`-executeMethod Derleyici.KomutSatirindanDerle` ya da menü "macOS Derlemesi Al") → `Builds/AkilliAydinlatma.app` (git dışı) ve `~/Applications/Akıllı Aydınlatma.app` (Dock'ta, kullanıcı ekledi). Simge LUMA (`Assets/UI/LumaIkon.png`). `productName` değiştirilmez (persistentDataPath: ses önbelleği ve kayıtlar). Her ekranda sol altta Çıkış + Esc (onaylı; açıkken simülasyon ve oyunlar duraklar). Özet/sonuç kartı açıkken LUMA balonu gizli.
- [x] Kullanıcı revizyonları (10 Aralık, PR #32 son commit + PR #34): Türkçe okunuş, ses ısıtma, oyun SFX (`OyunEfektleri`, prosedürel), Lamba Ustası devir koçluğu (`OyunHesabi.UyariLambasi`), LUMA göğüs PWM göstergesi (`LumaKontrol.PwmGoster`), serbest mod kısayolları (1/2/3 gönder, Boşluk, G, C kamera açısı Genel/Sokak/Çapraz, H panel), 2x çarpan, senaryo başına başlangıç çarpanı, "Akşam trafiği" kaldırıldı (3 senaryo; menü arka planı Okul çıkışı), hız kaydırıcısı yalnızca sıradaki gönderimi ayarlar (`SetObjectSpeed` kullanılmıyor), durum önbelleği (`SimulasyonYoneticisi.Nesneler` paylaşılan tampon döndürür), paket ve örnek dosya temizliği. 55/55 test. İnceleme: `Sunum/Revizyon-Incelemesi.md`.
- [x] Menüde LUMA karşılar (14 Aralık): giriş menüsü açıkken LUMA evinden uçup tur kamerasının önüne gelir (`LumaKontrol.MenudeKarsila`, viewport `MenuEkranKonumu` (0,7; 0,5; 12 m): menü panelinin sağında, büyük), yüzü kameraya döner, alt ışığı kapalı, karşılama sesinde ağzı sese bağlı; menü kapanınca ya da kamera turu oynarken evine döner. `GirisMenusu.LateUpdate` her kare çağırır. Boyut önizlemeyle seçildi: `SahneOnizleme ... -menu "0.7,0.5,12"` (12 / 16 / 22 m karşılaştırıldı, kullanıcı 12'yi seçti).
- [x] Grafik dersi sunum hazırlığı: `Sunum/GrafikDersi-SunumPlani.md` (8 dk akış, sözde kod, olası sorular) ve `Sunum/AkilliAydinlatma-GrafikSunumu.pptx` (5 slayt, konuşma notlu; pptxgenjs ile üretildi).
- [ ] Yedek video (QuickTime ekran kaydı; kullanıcı yapar), Karmaşık dersi için ayrı sunum akışı

Kabul: Simülasyon editör açmadan kendi başına sunulabiliyor.

**Aşama 5 – Dijital ikiz (Karmaşık dersi)**

- [ ] Node.js WebSocket sunucusu (yerel), Unity istemcisi, web'de kaynak seçimi (`mock` / `unity`)

Kabul: Unity'de giden araç, yerelde çalışan web panelinde canlı görünüyor.

## Çalışma şekli ve tercihler

Kullanıcının Unity bilgisi yok; iş büyük ölçüde "vibecoding" ile ilerler. Kodu asistan yazar ve terminalden çalıştırır; kullanıcı editörde görsel kontrol yapıp sonucu bildirir.

**Tercihler (her ortamda)**

- Her seferinde tek adım ver; sonucu gelmeden sonrakine geçme.
- Kullanıcıdan bir şey istendiğinde açıkça belirt: hangi uygulama (Unity editörü, Unity Hub, tarayıcı, Mac Terminal), nereye tıklanacak, ne görülmesi beklenir.
- Emin olmadığın her konuda varsayma, sor.
- Kontroller zincirle çalıştırılır: web'de `npx tsc -b && npx eslint src && npm run dev`.
- Git: `main` = sunulabilir sürümler (etiketli: `v0.x-demo`), `develop` = günlük geliştirme ve GitHub'da varsayılan dal, her özellik `feature/<ad>` dalında. Birleştirme `gh pr create` + `gh pr merge --merge --delete-branch`; `develop` → `main` PR'ında `--delete-branch` kullanılmaz. Repoda `fetch.prune` açık.
- Kullanıcı bazen soruyu cevaplamadan çıktı gönderir; açık kalan soruyu kısaca yeniden sor (seçmeli sorular iyi çalışıyor).

**Yalnızca Claude Code'da**

- Dosyaları Claude kendisi yazar ve düzenler; komutları kendisi çalıştırır.
- Unity batchmode komutlarından önce projenin editörde kapalı olduğu kontrol edilir: `ps -axo comm | grep -c "Unity.app/Contents/MacOS/Unity"` 0 olmalı ve `Temp/UnityLockfile` bulunmamalı. Açıksa kullanıcıdan kapatması istenir (Unity → Quit, "Save changes?" sorusuna Don't Save).

**Pratik notlar (24 Kasım oturumundan)**

- Plan dokümanının asıl kaynağı bu `CLAUDE.md`'dir (Masaüstündeki eski kopya artık yok).
- Unity yolu: `U=/Applications/Unity/Hub/Editor/6000.6.2f1/Unity.app/Contents/MacOS/Unity`. Proje kökünden:
  - Sahne: `$U -batchmode -quit -projectPath . -executeMethod SahneKurucu.KomutSatirindanKur -logFile <kayıt>`
  - Testler: `$U -batchmode -projectPath . -runTests -testPlatform EditMode -testResults <sonuç.xml> -logFile <kayıt>` (`-quit` verilmez; sonuç XML'indeki `<test-run ... result= total= passed= failed=>` okunur)
  - Kayıt dosyası scratchpad'e yazdırılır; derleme hataları `grep 'error CS'` ile bulunur. Çıkış kodu 0 ise "Curl error 42" ve "Access token is unavailable" satırları zararsızdır.
- Editör açıkken kayıt `~/Library/Logs/Unity/Editor.log`'a değil, proje içindeki `Logs/Editor.log`'a yazılır.
- Unity Hub'da oturum kapalıysa batchmode çıkış kodu 198 ile kapanır; kullanıcı Hub'ı açıp profil simgesinden oturum açar.
- Şablonla gelen `com.unity.purchasing` desteklenmediği için kaldırıldı (PR #1); tekrar eklenmez.
- Editör malzemeleri ilk açılışta `_Color` alanını eşitleyerek küçük farklar yaratabilir; zararsızdır, commit'lenir.
- Bu makinede bir GateGuard hook'u, ilk Bash komutundan ve her yeni dosya oluşturma/düzenlemeden önce kısa bir açıklama (kullanıcının isteği, dosyayı kim kullanıyor, veri şeması, kullanıcının talimatı) istiyor; açıklamayı yazıp aynı işlemi tekrar denemek yeterli. Engellenen bir düzenlemeye bağlı komutlar aynı mesajda gönderilmez.
- Vercel'in yeni arayüzü: proje sayfasında sol menüde **Environment Variables**; değişken türü **Secret** (kaydedildikten sonra görünmez) ya da **Config**. "Create Environment" ve "Upgrade" ücretli Pro plana ait.
- Kullanıcı ekran görüntüsüyle ilerliyor; her adımda nereye tıklanacağı ve ne görüleceği yazılır.
- Kullanıcı Unity'deki el işinden çabuk sıkılıyor (26 Kasım). Ders gereği elle yapılması gerekenler (anahtar kareler) dışındaki editör işlerini Claude kendisi yapar: dosya taşıma terminalden (`.meta` ile birlikte), pencere düzeni ve menü komutları computer-use ile (Unity bundle id `com.unity3d.UnityEditor5.x`, arka plan `app_*` araçları; `app_menu` ile menü komutları çalışıyor, pencereler arası sürükleme çalışmıyor). Animation penceresini yerleştirmek için menüde "Akıllı Aydınlatma → Animation Penceresini Alta Yerleştir" (`Assets/Editor/PencereDuzeni.cs`); prefabı açıp kaydı başlatan "Yaya Yürüyüşüne Hazırla" ve "LUMA Animasyonuna Hazırla" komutları da orada. Dopesheet'te kutu seçimi başka satırların ◆'lerini de alabiliyor: tangent değişikliğinden sonra `.anim` dosyası kontrol edilir. Kullanıcıya düşen adımları kısa tut, aynı mesajda birkaç anahtar kareyi birlikte ver.

**Yalnızca claude.ai sohbetinde**

- Dosyalar editörde kopyala-yapıştır yerine terminalden yazılır (`cat > dosya << 'EOF'`). Değişikliklerde dosyanın tam hali yeniden yazdırılır. İçinde kod bloğu olan içerik gönderilirken dış blok dört ters tırnakla (````) açılır, yoksa sohbet ekranı bloğu böler.
- Her adımda hangi klasör ve hangi terminal (VS Code terminali / Mac Terminal) olduğu ve beklenen çıktı yazılır.
- Bir adımın commit'i, hız için bir sonraki adımın komut bloğunun başına konabilir.

**Makine ve araçlar**

|  |  |
| --- | --- |
| Bilgisayar | MacBook Air M4, 16 GB RAM, yaklaşık 59 GB boş alan |
| Araçlar | Node.js v24, VS Code (`code` komutu tanımlı), GitHub CLI (`gh`, MaydinKanadasi hesabıyla oturum açık), Vercel hesabı (Vercel CLI kurulu değil, `npx vercel` ile kullanılır), Git LFS yok |
| Tarayıcı | Safari (SVG favicon'u önbellekte tutuyor), Chrome |
| Unity | Unity Hub + Unity 6000.6.2f1 (`/Applications/Unity/Hub/Editor/6000.6.2f1`), Mac + WebGL derleme modülleri |

## Açık konular ve sıradaki adım

**Açık konular**

- [x] ~~Mac'teki Unity sürümü doğrulanacak~~ → 6000.6.2f1
- [ ] İki hocaya aynı çalışmanın iki derste sunulacağı bildirildi mi?
- [ ] Arzu Hoca'nın web arayüzü demosuna geri bildirimi bekleniyor; gelen düzeltmeler web reposunda ayrı `feature/*` dallarında yapılır.
- [ ] ESP32/donanım tarafını kimin yapacağı belli değil; kullanıcı gerekirse devralabilir.
- [ ] README'deki ekip tablosuna diğer üyeler eklenecek.

**Sıradaki adım:** (14 Aralık) **16 Aralık Çarşamba grafik dersi sunumu.** Kullanıcının 10 Aralık revizyonları incelendi (`Sunum/Revizyon-Incelemesi.md`, sonunda kararlar). Kabul edilenler uygulandı (`feature/sunum-oncesi-duzeltmeler`): Pil görevi 4,2 Wh; Tahmin Et! sonuç cümleleri ve puan tablosu tebrikleri ses önbelleği listesinde. Tanıtım zaman aşımında `Sustur()` ve düşük öncelikli maddeler (Nesneler tamponu, `SetObjectSpeed`, eksi süre, saat okunuşu) kullanıcı seçmediği için yapılmadı. 56/56 test, uygulama 14 Aralık'ta yeniden derlendi (Dock güncel). Sunum öncesi (kullanıcı): Hakkında → "Eksik sesleri indir" (bitene kadar bekle), Oyunlar → Puan tablosu → temizle, bir prova (süre tut). Ardından: yedek video, Karmaşık dersi sunumu, Aşama 5 dijital ikiz. Küçük bekleyenler: web sunucusunda `objects` desteği, hocaya çoklu nesne notu.
