using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace AkilliAydinlatma
{
    // LUMA'nın sesi (6 Aralık'tan beri ElevenLabs):
    //  1. Metin önce diskteki önbellekte aranır (persistentDataPath/luma_ses/<sha1>.pcm): karşılama, oyun mesajı gibi
    //     tekrarlanan cümleler kredi harcamadan çalınır.
    //  2. Yoksa canlı sitedeki /api/tts'e gider (ElevenLabs, ses "Alice", 16 bit PCM 22050 Hz); anahtar sunucuda,
    //     Unity'de yok. Gelen ses önbelleğe yazılır ve AudioSource ile çalınır.
    //  3. İstek sınırında (429) bekleyip yeniden dener, Yelda'ya geçmez; internet yoksa ya da başka bir sunucu hatasında
    //     macOS'un Türkçe sesine (say -v Yelda) döner.
    // Ücretsiz plan: ayda 10.000 kredi; ticari olmayan kullanım ve atıf (Hakkında ekranında "Ses: ElevenLabs").
    public static class LumaSes
    {
        public const string Adres = "https://akilli-aydinlatma.vercel.app/api/tts";
        const int ZamanAsimiSn = 25;
        const int OrnekHizi = 22050;
        const string AcikAnahtari = "LumaSesAcik";

        // Yedek: macOS konuşma motoru
        public const string YedekSes = "Yelda";
        const int YedekHiz = 190;

        static LumaSesKaynagi kaynak; // sahnede gizli nesne: AudioSource + coroutine'ler
        static Process surec;         // yedek ses süreci
        static int istekNo;           // yeni Konus/Sustur önceki isteğin cevabını geçersiz kılar
        static bool istekte;          // /api/tts cevabı bekleniyor
        static readonly float[] olcum = new float[256];

        public static bool Acik
        {
            get => PlayerPrefs.GetInt(AcikAnahtari, 1) == 1;
            set { PlayerPrefs.SetInt(AcikAnahtari, value ? 1 : 0); if (!value) Sustur(); }
        }

        static bool YedekVar =>
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            File.Exists("/usr/bin/say");
#else
            false;
#endif

        // Ses düğmesi her platformda (ElevenLabs internetle her yerde çalışır)
        public static bool Destekleniyor => true;

        static bool KaynakCaliyor => kaynak != null && kaynak.Ses != null && kaynak.Ses.isPlaying;

        public static bool Konusuyor
        {
            get
            {
                if (KaynakCaliyor) return true;
                try { return surec != null && !surec.HasExited; }
                catch (InvalidOperationException) { return false; }
            }
        }

        // Konuşuyor ya da sesi sunucudan bekliyor: başka cümle başlatılmasın (senaryo anlatımı)
        public static bool Mesgul => istekte || Konusuyor;

        // Anlık ses şiddeti (0–1): ağız hareketi için. Yedek seste ölçülemez: -1 (sabit ritimle oynatılır).
        public static float Seviye
        {
            get
            {
                if (!KaynakCaliyor) return Konusuyor ? -1f : 0f;
                kaynak.Ses.GetOutputData(olcum, 0);
                float toplam = 0f;
                foreach (float o in olcum) toplam += o * o;
                return Mathf.Clamp01(Mathf.Sqrt(toplam / olcum.Length) * 4f);
            }
        }

        public static void Konus(string metin)
        {
            Sustur();
            if (!Acik || string.IsNullOrWhiteSpace(metin)) return;
            metin = metin.Trim();
            int no = istekNo;
            var k = KaynakHazirla();

            string dosya = OnbellekDosyasi(metin);
            if (File.Exists(dosya))
            {
                try
                {
                    Cal(File.ReadAllBytes(dosya));
                    return;
                }
                catch (IOException) { /* bozuk önbellek: yeniden iste */ }
            }
            istekte = true;
            k.StartCoroutine(Iste(metin, dosya, no));
        }

        public static void Sustur()
        {
            istekNo++;
            istekte = false;
            if (KaynakCaliyor) kaynak.Ses.Stop();
            try
            {
                if (surec != null && !surec.HasExited) surec.Kill();
            }
            catch (InvalidOperationException) { /* süreç zaten bitmiş */ }
            surec?.Dispose();
            surec = null;
        }

        // ---- İstek sınırı ----
        // Sunucu (/api/tts) IP başına dakikada 8 ses isteğine izin verir; aşılırsa 429 döner. Son bir dakikadaki
        // istekler burada sayılır: arka plandaki önceden indirme en fazla OnIndirmeSiniri kadarını kullanır,
        // kalan pay canlı konuşmaya kalır.
        public const int OnIndirmeSiniri = 4;
        const float YenidenDenemeSn = 8f;   // 429 gelirse canlı istek bu kadar bekleyip yeniden dener
        const int EnFazlaDeneme = 2;
        static readonly System.Collections.Generic.Queue<float> istekZamanlari = new System.Collections.Generic.Queue<float>();

        static void IstekKaydet() => istekZamanlari.Enqueue(Time.realtimeSinceStartup);

        public static int SonDakikadakiIstek
        {
            get
            {
                float simdi = Time.realtimeSinceStartup;
                while (istekZamanlari.Count > 0 && simdi - istekZamanlari.Peek() > 60f) istekZamanlari.Dequeue();
                return istekZamanlari.Count;
            }
        }

        static bool SesGeldi(UnityWebRequest istek) =>
            istek.result == UnityWebRequest.Result.Success && istek.GetResponseHeader("x-sample-rate") == OrnekHizi.ToString();

        static void OnbellegeYaz(string dosya, byte[] pcm)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dosya));
                File.WriteAllBytes(dosya, pcm);
            }
            catch (IOException e) { Debug.LogWarning($"[LumaSes] Önbelleğe yazılamadı: {e.Message}"); }
        }

        // ---- Önceden indirme ----
        // Verilen cümlelerden önbellekte olmayanları arka planda sırayla indirir (çalmaz). Canlı istek sürerken ya da
        // son bir dakikada OnIndirmeSiniri kadar istek gitmişken beklenir. Yeni çağrı eskisinin yerini alır.
        // Bir kez inen cümle diskte kalır; sonraki oyunlarda hiç istek gitmez.
        static int onIndirmeNo;

        public static void OnceIndir(System.Collections.Generic.IEnumerable<string> cumleler)
        {
            onIndirmeNo++;
            if (!Acik || cumleler == null) return;
            var liste = new System.Collections.Generic.List<string>();
            foreach (var c in cumleler)
                if (!string.IsNullOrWhiteSpace(c) && !liste.Contains(c.Trim())) liste.Add(c.Trim());
            KaynakHazirla().StartCoroutine(OnceIndirAdimlari(liste, onIndirmeNo));
        }

        static IEnumerator OnceIndirAdimlari(System.Collections.Generic.List<string> liste, int no)
        {
            foreach (var metin in liste)
            {
                string dosya = OnbellekDosyasi(metin);
                if (File.Exists(dosya)) continue;
                yield return new WaitForSecondsRealtime(2f);
                while (istekte || SonDakikadakiIstek >= OnIndirmeSiniri) yield return new WaitForSecondsRealtime(1f);
                if (no != onIndirmeNo) yield break;
                if (File.Exists(dosya)) continue;
                IstekKaydet();
                using var istek = SesIstegi(metin);
                yield return istek.SendWebRequest();
                if (SesGeldi(istek)) OnbellegeYaz(dosya, istek.downloadHandler.data);
                else if (istek.responseCode == 429) yield return new WaitForSecondsRealtime(30f); // sınır doldu: biraz bekle
            }
        }

        static UnityWebRequest SesIstegi(string metin)
        {
            string govde = "{\"text\":" + JsonMetni(metin) + "}";
            var istek = new UnityWebRequest(Adres, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(govde)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = ZamanAsimiSn,
            };
            istek.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            return istek;
        }

        // ---- ElevenLabs (/api/tts) ----
        // Gelen ses, bu arada susturulmuş olsa bile önbelleğe yazılır (istek boşa gitmesin). 429'da (istek sınırı)
        // Yelda'ya geçilmez: biraz beklenip yeniden denenir, yine olmazsa o cümle sessiz kalır (yazı balonda).
        // Yelda yalnızca bağlantı yokken ya da sunucu başka bir hata verince kullanılır.

        static IEnumerator Iste(string metin, string dosya, int no)
        {
            for (int deneme = 0; ; deneme++)
            {
                IstekKaydet();
                using var istek = SesIstegi(metin);
                yield return istek.SendWebRequest();
                bool geldi = SesGeldi(istek);
                byte[] pcm = geldi ? istek.downloadHandler.data : null;
                if (geldi) OnbellegeYaz(dosya, pcm);
                if (no != istekNo) yield break; // bu arada susturuldu ya da başka cümleye geçildi
                if (geldi)
                {
                    istekte = false;
                    Cal(pcm);
                    yield break;
                }
                if (istek.responseCode == 429)
                {
                    if (deneme < EnFazlaDeneme)
                    {
                        yield return new WaitForSecondsRealtime(YenidenDenemeSn);
                        if (no != istekNo) yield break;
                        continue;
                    }
                    istekte = false;
                    Debug.LogWarning("[LumaSes] Ses isteği sınırı doldu (HTTP 429); bu cümle sessiz kaldı.");
                    yield break;
                }
                istekte = false;
                string hata = istek.result == UnityWebRequest.Result.ConnectionError
                    ? "bağlantı yok"
                    : $"HTTP {istek.responseCode}: {istek.downloadHandler?.text}";
                Debug.LogWarning($"[LumaSes] ElevenLabs sesi alınamadı ({hata}); yedek ses ({YedekSes}) kullanılıyor.");
                YedekKonus(metin);
                yield break;
            }
        }

        // 16 bit, tek kanal, little-endian PCM → AudioClip
        static void Cal(byte[] pcm)
        {
            int ornek = pcm.Length / 2;
            if (ornek == 0) return;
            var veri = new float[ornek];
            for (int i = 0; i < ornek; i++) veri[i] = (short)(pcm[2 * i] | (pcm[2 * i + 1] << 8)) / 32768f;
            var klip = AudioClip.Create("LumaSes", ornek, 1, OrnekHizi, false);
            klip.SetData(veri, 0);
            var k = KaynakHazirla();
            if (k.Ses.clip != null) UnityEngine.Object.Destroy(k.Ses.clip);
            k.Ses.clip = klip;
            k.Ses.Play();
        }

        public static string OnbellekDosyasi(string metin)
        {
            using var sha = SHA1.Create();
            byte[] ozet = sha.ComputeHash(Encoding.UTF8.GetBytes("alice|flash_v2_5|" + metin));
            var sb = new StringBuilder();
            foreach (byte b in ozet) sb.Append(b.ToString("x2"));
            return Path.Combine(Application.persistentDataPath, "luma_ses", sb + ".pcm");
        }

        static string JsonMetni(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        // ---- Yedek: macOS say ----

        static void YedekKonus(string metin)
        {
            if (!YedekVar) return;
            try
            {
                string dosya = Path.Combine(Application.temporaryCachePath, "luma_ses.txt");
                File.WriteAllText(dosya, metin, new UTF8Encoding(false));
                surec = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/say",
                    Arguments = $"-v {YedekSes} -r {YedekHiz} -f \"{dosya}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LumaSes] Yedek ses başlatılamadı: {e.Message}");
                surec = null;
            }
        }

        // ---- Sahnedeki gizli nesne ----

        static LumaSesKaynagi KaynakHazirla()
        {
            if (kaynak != null) return kaynak;
            var go = new GameObject("LumaSes") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
            kaynak = go.AddComponent<LumaSesKaynagi>();
            kaynak.Ses = go.AddComponent<AudioSource>();
            kaynak.Ses.playOnAwake = false;
            kaynak.Ses.spatialBlend = 0f; // 2B: her kamera açısında aynı yükseklikte
            return kaynak;
        }
    }
}
