using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AkilliAydinlatma
{
    // LUMA'nın sesi (6 Aralık'tan beri ElevenLabs):
    //  1. Metin önce diskteki önbellekte aranır (persistentDataPath/luma_ses/<sha1>.pcm): karşılama, oyun mesajı gibi
    //     tekrarlanan cümleler kredi harcamadan çalınır.
    //  2. Yoksa canlı sitedeki /api/tts'e gider (ElevenLabs, ses "Alice", 16 bit PCM 22050 Hz); anahtar sunucuda,
    //     Unity'de yok. Gelen ses önbelleğe yazılır ve AudioSource ile çalınır.
    //  3. Hata olursa (istek sınırı, bağlantı, sunucu) bekleyip yeniden dener; olmazsa sessiz kalır. Başka bir sese
    //     (Yelda) hiç geçilmez (9 Aralık).
    // Ücretsiz plan: ayda 10.000 kredi; ticari olmayan kullanım ve atıf (Hakkında ekranında "Ses: ElevenLabs").
    public static class LumaSes
    {
        public const string Adres = "https://akilli-aydinlatma.vercel.app/api/tts";
        const int ZamanAsimiSn = 25;
        const int OrnekHizi = 22050;
        const string AcikAnahtari = "LumaSesAcik";

        static LumaSesKaynagi kaynak; // sahnede gizli nesne: AudioSource + coroutine'ler
        static int istekNo;           // yeni Konus/Sustur önceki isteğin cevabını geçersiz kılar
        static bool istekte;          // /api/tts cevabı bekleniyor
        static readonly float[] olcum = new float[256];

        public static bool Acik
        {
            get => PlayerPrefs.GetInt(AcikAnahtari, 1) == 1;
            set { PlayerPrefs.SetInt(AcikAnahtari, value ? 1 : 0); PlayerPrefs.Save(); if (!value) Sustur(); }
        }

        // Ses düğmesi her platformda (ElevenLabs internetle her yerde çalışır)
        public static bool Destekleniyor => true;

        static bool KaynakCaliyor => kaynak != null && kaynak.Ses != null && kaynak.Ses.isPlaying;

        public static bool Konusuyor => KaynakCaliyor;

        // Konuşuyor ya da sesi sunucudan bekliyor: başka cümle başlatılmasın (senaryo anlatımı)
        public static bool Mesgul => istekte || Konusuyor;

        // Anlık ses şiddeti (0–1): ağız hareketi için
        public static float Seviye
        {
            get
            {
                if (!KaynakCaliyor) return 0f;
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
            metin = TurkceOkunus.Cevir(metin);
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
            if (kaynak != null && kaynak.Ses != null)
            {
                if (kaynak.Ses.isPlaying) kaynak.Ses.Stop();
                if (kaynak.Ses.clip != null)
                {
                    var eski = kaynak.Ses.clip;
                    kaynak.Ses.clip = null;
                    if (Application.isPlaying) UnityEngine.Object.Destroy(eski);
                    else UnityEngine.Object.DestroyImmediate(eski);
                }
            }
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

        // ---- Önceden indirme ve sunum ısıtma ----
        // Verilen cümlelerden önbellekte olmayanları arka planda sırayla indirir (çalmaz). Canlı istek sürerken ya da
        // son bir dakikada sınır kadar istek gitmişken beklenir. Yeni çağrı eskisinin yerini alır.
        // Bir kez inen cümle diskte kalır; sonraki oyunlarda hiç istek gitmez.
        static int onIndirmeNo;
        public const int IsitmaSiniri = 6; // kullanıcı elle ısıtırken dakikada en fazla 6 (sunucu sınırı 8)
        public static bool IndirmeSuruyor { get; private set; }

        public static System.Collections.Generic.List<string> TekilOkunuslar(System.Collections.Generic.IEnumerable<string> cumleler)
        {
            var liste = new System.Collections.Generic.List<string>();
            if (cumleler == null) return liste;
            foreach (var c in cumleler)
            {
                if (string.IsNullOrWhiteSpace(c)) continue;
                string okunus = TurkceOkunus.Cevir(c);
                if (!liste.Contains(okunus)) liste.Add(okunus);
            }
            return liste;
        }

        public static (int hazir, int toplam) OnbellekDurumu(System.Collections.Generic.IEnumerable<string> cumleler)
        {
            var liste = TekilOkunuslar(cumleler);
            int hazir = 0;
            foreach (var m in liste)
                if (File.Exists(OnbellekDosyasi(m))) hazir++;
            return (hazir, liste.Count);
        }

        public static void OnceIndir(System.Collections.Generic.IEnumerable<string> cumleler)
        {
            onIndirmeNo++;
            IndirmeSuruyor = false;
            if (!Acik || cumleler == null) return;
            var liste = TekilOkunuslar(cumleler);
            KaynakHazirla().StartCoroutine(OnceIndirAdimlari(liste, onIndirmeNo, OnIndirmeSiniri, null));
        }

        // Hakkında panelindeki "Eksik sesleri indir" düğmesi: ses kapalı olsa bile önbelleği doldurur ve ilerlemeyi bildirir
        public static void OnbellegiIsit(System.Collections.Generic.IEnumerable<string> cumleler, Action<int, int, bool> ilerleme)
        {
            onIndirmeNo++;
            var liste = TekilOkunuslar(cumleler);
            IndirmeSuruyor = true;
            KaynakHazirla().StartCoroutine(OnceIndirAdimlari(liste, onIndirmeNo, IsitmaSiniri, ilerleme));
        }

        public static void IndirmeyiDurdur()
        {
            onIndirmeNo++;
            IndirmeSuruyor = false;
        }

        static IEnumerator OnceIndirAdimlari(System.Collections.Generic.List<string> liste, int no, int dakikalikSinir,
                                             Action<int, int, bool> ilerleme)
        {
            int toplam = liste.Count;
            int hazir = 0;
            foreach (var m in liste)
                if (File.Exists(OnbellekDosyasi(m))) hazir++;
            ilerleme?.Invoke(hazir, toplam, true);

            foreach (var metin in liste)
            {
                if (no != onIndirmeNo) yield break;
                string dosya = OnbellekDosyasi(metin);
                if (File.Exists(dosya)) continue;

                for (int deneme = 0; deneme < 2; deneme++)
                {
                    yield return new WaitForSecondsRealtime(1.5f);
                    while (istekte || SonDakikadakiIstek >= dakikalikSinir)
                    {
                        if (no != onIndirmeNo) yield break;
                        yield return new WaitForSecondsRealtime(1f);
                    }
                    if (no != onIndirmeNo) yield break;
                    if (File.Exists(dosya)) { hazir++; ilerleme?.Invoke(hazir, toplam, true); break; }

                    IstekKaydet();
                    using var istek = SesIstegi(metin);
                    yield return istek.SendWebRequest();
                    if (SesGeldi(istek))
                    {
                        OnbellegeYaz(dosya, istek.downloadHandler.data);
                        hazir++;
                        if (no == onIndirmeNo) ilerleme?.Invoke(hazir, toplam, true);
                        break;
                    }
                    if (istek.responseCode == 429) yield return new WaitForSecondsRealtime(20f);
                    else break; // ağ kopuksa bu cümleyi atla, sonrakini dene
                }
            }
            if (no == onIndirmeNo)
            {
                IndirmeSuruyor = false;
                ilerleme?.Invoke(hazir, toplam, false);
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
        // Gelen ses, bu arada susturulmuş olsa bile önbelleğe yazılır (istek boşa gitmesin).
        // 9 Aralık: Yelda yedeği kaldırıldı — ses hiçbir durumda başka bir sese dönmez. Hata olursa (istek sınırı 429,
        // bağlantı kopması, zaman aşımı, sunucu hatası) biraz beklenip yeniden denenir; yine olmazsa o cümle sessiz
        // kalır, yazı balonda görünür.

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
                string hata = istek.result == UnityWebRequest.Result.ConnectionError
                    ? $"bağlantı: {istek.error}"
                    : $"HTTP {istek.responseCode}: {istek.downloadHandler?.text}";
                if (deneme < EnFazlaDeneme)
                {
                    Debug.LogWarning($"[LumaSes] Ses alınamadı ({hata}); yeniden deneniyor.");
                    yield return new WaitForSecondsRealtime(istek.responseCode == 429 ? YenidenDenemeSn : 2f);
                    if (no != istekNo) yield break;
                    continue;
                }
                istekte = false;
                Debug.LogWarning($"[LumaSes] Ses alınamadı ({hata}); bu cümle sessiz kaldı (yazı balonda).");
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
