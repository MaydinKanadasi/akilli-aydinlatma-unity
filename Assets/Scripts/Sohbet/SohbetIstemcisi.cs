using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AkilliAydinlatma
{
    public enum SohbetRolu { Kullanici, Asistan }

    public readonly struct SohbetMesaji
    {
        public readonly SohbetRolu Rol;
        public readonly string Icerik;
        public SohbetMesaji(SohbetRolu rol, string icerik) { Rol = rol; Icerik = icerik; }
    }

    // Sunucunun döndürdüğü komut. Args alanları komuta göre anlamlıdır (spawn_object → speedKmh vb.).
    [Serializable]
    public class SohbetEylemi
    {
        public string name;
        public SohbetEylemArgs args;
    }

    [Serializable]
    public class SohbetEylemArgs
    {
        public double speedKmh;
        public bool isNight;
        public bool paused;
        public int scale;
        public string id; // start_scenario: senaryo kimliği (geceyarisi | cikis | otoyol)
    }

    // LUMA'ya durumla birlikte giden bağlam (yalnızca Unity): hangi modda olunduğu, çalışan senaryo ve
    // kodla hesaplanan senaryo sonuçları. Böylece LUMA soruya özel, her seferinde aynı sayılarla cevap verir.
    public sealed class SohbetBaglami
    {
        public string Mod = "serbest";          // serbest | senaryo
        public Senaryo AktifSenaryo;            // null: çalışan senaryo yok
        public int Gonderilen;                  // senaryoda yola giren nesne sayısı
        public double SenaryoGecenSn;           // senaryonun başından beri simülasyon süresi
        public IReadOnlyList<SenaryoSonucu> Sonuclar;
    }

    [Serializable]
    public class SohbetCevabi
    {
        public string reply;
        public SohbetEylemi[] actions;
        public string model;
        public string error; // hata cevabında yalnızca bu dolu
    }

    // LLM asistanı LUMA'nın Unity istemcisi: web'deki src/logic/chat.ts ile aynı sözleşme (CLAUDE.md, "API sözleşmesi").
    // İstek: POST /api/chat {messages:[{role,content}], state:{...}}; cevap {reply, actions:[{name,args}], model} ya da {error}.
    // API anahtarı Unity'de yok: istek canlı sitedeki sunucu fonksiyonuna gider, Groq'a o bağlanır.
    // İstek gövdesi elle yazılır: JsonUtility null yazamıyor (yolda nesne yokken "object": null gitmeli).
    public static class SohbetIstemcisi
    {
        public const string Adres = "https://akilli-aydinlatma.vercel.app/api/chat";
        public const int EnFazlaMesaj = 10;          // sunucuya giden son mesaj sayısı
        public const int EnFazlaKarakter = 500;      // kullanıcı mesajı sınırı (sunucuyla aynı)
        const int ZamanAsimiSn = 30;

        // ---- İstek gövdesi ----

        public static string IstekGovdesi(IReadOnlyList<SohbetMesaji> mesajlar, SystemState s, double smartWh,
                                          double normalWh, double simTimeSec, int timeScale, bool paused,
                                          SohbetBaglami baglam = null)
        {
            var sb = new StringBuilder(1024);
            sb.Append("{\"messages\":[");
            int bas = Math.Max(0, mesajlar.Count - EnFazlaMesaj);
            for (int i = bas; i < mesajlar.Count; i++)
            {
                if (i > bas) sb.Append(',');
                sb.Append("{\"role\":\"").Append(mesajlar[i].Rol == SohbetRolu.Kullanici ? "user" : "assistant")
                  .Append("\",\"content\":");
                Metin(sb, mesajlar[i].Icerik);
                sb.Append('}');
            }
            sb.Append("],\"state\":{\"source\":\"unity\",\"isNight\":").Append(s.IsNight ? "true" : "false");
            sb.Append(",\"object\":");
            if (s.Object is TrackedObject o) Nesne(sb, o);
            else sb.Append("null");
            // Çoklu nesne (yalnızca Unity): yoldaki tüm nesneler; "object" ilk nesnedir (web ile uyum)
            sb.Append(",\"objects\":[");
            for (int i = 0; i < s.Objects.Length; i++)
            {
                if (i > 0) sb.Append(',');
                Nesne(sb, s.Objects[i]);
            }
            sb.Append(']');
            sb.Append(",\"lamps\":[");
            for (int i = 0; i < s.Lamps.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(s.Lamps[i].ToString(CultureInfo.InvariantCulture));
            }
            sb.Append("],\"powerW\":").Append(Sayi(s.PowerW))
              .Append(",\"normalPowerW\":").Append(Sayi(s.NormalPowerW))
              .Append(",\"smartWh\":").Append(Sayi(smartWh))
              .Append(",\"normalWh\":").Append(Sayi(normalWh))
              .Append(",\"simTimeSec\":").Append(Sayi(simTimeSec))
              .Append(",\"timeScale\":").Append(timeScale.ToString(CultureInfo.InvariantCulture))
              .Append(",\"paused\":").Append(paused ? "true" : "false")
              .Append('}');
            if (baglam != null) Baglam(sb, baglam);
            sb.Append('}');
            return sb.ToString();
        }

        static void Baglam(StringBuilder sb, SohbetBaglami b)
        {
            sb.Append(",\"context\":{\"mode\":");
            Metin(sb, b.Mod);
            sb.Append(",\"scenario\":");
            if (b.AktifSenaryo == null) sb.Append("null");
            else
            {
                sb.Append("{\"id\":");
                Metin(sb, b.AktifSenaryo.Kimlik);
                sb.Append(",\"name\":");
                Metin(sb, b.AktifSenaryo.Ad);
                sb.Append(",\"sent\":").Append(b.Gonderilen.ToString(CultureInfo.InvariantCulture))
                  .Append(",\"total\":").Append(b.AktifSenaryo.Adimlar.Length.ToString(CultureInfo.InvariantCulture))
                  .Append(",\"elapsedSec\":").Append(Sayi(b.SenaryoGecenSn)).Append('}');
            }
            sb.Append(",\"scenarioResults\":[");
            if (b.Sonuclar != null)
                for (int i = 0; i < b.Sonuclar.Count; i++)
                {
                    var r = b.Sonuclar[i];
                    if (i > 0) sb.Append(',');
                    sb.Append("{\"id\":");
                    Metin(sb, r.Kimlik);
                    sb.Append(",\"name\":");
                    Metin(sb, r.Ad);
                    sb.Append(",\"cars\":").Append(r.Arac.ToString(CultureInfo.InvariantCulture))
                      .Append(",\"pedestrians\":").Append(r.Yaya.ToString(CultureInfo.InvariantCulture))
                      .Append(",\"carSpeedMinKmh\":").Append(Sayi(r.AracHizMin))
                      .Append(",\"carSpeedMaxKmh\":").Append(Sayi(r.AracHizMax))
                      .Append(",\"durationSec\":").Append(Sayi(r.SureSn))
                      .Append(",\"timeScale\":").Append(r.Carpan.ToString(CultureInfo.InvariantCulture))
                      .Append(",\"smartWh\":").Append(Sayi(r.AkilliWh))
                      .Append(",\"normalWh\":").Append(Sayi(r.NormalWh)).Append('}');
                }
            sb.Append("]}");
        }

        static void Nesne(StringBuilder sb, TrackedObject o) =>
            sb.Append("{\"type\":\"").Append(o.Type == ObjectType.Car ? "car" : "pedestrian")
              .Append("\",\"speedKmh\":").Append(Sayi(o.SpeedKmh))
              .Append(",\"position\":").Append(Sayi(o.Position)).Append('}');

        static string Sayi(double d) =>
            double.IsFinite(d) ? d.ToString("R", CultureInfo.InvariantCulture) : "0";

        // JSON metni: tırnak, ters bölü ve kontrol karakterleri kaçırılır; Türkçe harfler olduğu gibi (UTF-8)
        static void Metin(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s ?? "")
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
            sb.Append('"');
        }

        // ---- Cevap ----

        // JSON değilse ya da boşsa null
        public static SohbetCevabi CevabiCoz(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var c = JsonUtility.FromJson<SohbetCevabi>(json);
                if (c != null) c.actions ??= Array.Empty<SohbetEylemi>();
                return c;
            }
            catch (ArgumentException) { return null; }
        }

        // Komutları simülasyona uygular (sunucu sırasıyla: gece/gündüz, duraklat, çarpan, sıfırla, gönder).
        // Uygulanan komutların Türkçe açıklamalarını döndürür (sohbette etiket olarak gösterilir).
        public static List<string> EylemleriUygula(IEnumerable<SohbetEylemi> eylemler, SimulasyonYoneticisi sim) =>
            EylemleriUygula(eylemler, sim, out _);

        public static List<string> EylemleriUygula(IEnumerable<SohbetEylemi> eylemler, SimulasyonYoneticisi sim, out bool nesneGonderildi)
        {
            var uygulanan = new List<string>();
            nesneGonderildi = false;
            foreach (var e in eylemler)
            {
                if (e == null) continue;
                var a = e.args ?? new SohbetEylemArgs();
                switch (e.name)
                {
                    case "spawn_object":
                        if (!sim.Spawn(a.speedKmh)) continue; // havuz doluysa uygulanmadı
                        nesneGonderildi = true;
                        break;
                    case "set_night": sim.SetNight(a.isNight); break;
                    case "set_paused": sim.SetPaused(a.paused); break;
                    case "set_time_scale": sim.SetTimeScale(a.scale); break;
                    case "reset_energy": sim.ResetEnergy(); break;
                    case "start_scenario":
                        var senaryo = Senaryolar.Bul(a.id);
                        var kontrol = sim.GetComponent<SenaryoKontrol>();
                        if (senaryo == null || kontrol == null) continue;
                        kontrol.SifirdanBaslat(senaryo);
                        break;
                    default: continue; // bilinmeyen komut yok sayılır
                }
                uygulanan.Add(EylemYaz(e));
            }
            return uygulanan;
        }

        public static string EylemYaz(SohbetEylemi e)
        {
            var a = e.args ?? new SohbetEylemArgs();
            switch (e.name)
            {
                case "spawn_object":
                    double hiz = SimulasyonYoneticisi.HiziSinirla(a.speedKmh);
                    string tur = KontrolMantigi.ClassifyBySpeed(hiz) == ObjectType.Car ? "Araç" : "Yaya";
                    return $"{tur} gönderildi ({ArayuzPaneli.SayiYaz(hiz, "0.#")} km/s)";
                case "set_night": return a.isNight ? "Gece yapıldı" : "Gündüz yapıldı";
                case "set_paused": return a.paused ? "Duraklatıldı" : "Devam ediyor";
                case "set_time_scale": return $"Zaman çarpanı {a.scale}x";
                case "reset_energy": return "Enerji sıfırlandı";
                case "start_scenario": return $"Senaryo başladı: {Senaryolar.Bul(a.id)?.Ad ?? a.id}";
                default: return e.name;
            }
        }

        // ---- Ağ ----

        // Coroutine: isteği gönderir, bitince cevap ya da Türkçe hata mesajıyla geri çağırır
        public static IEnumerator Gonder(string govde, Action<SohbetCevabi> basarili, Action<string> hata)
        {
            using var istek = new UnityWebRequest(Adres, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(govde)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = ZamanAsimiSn,
            };
            istek.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            yield return istek.SendWebRequest();

            if (istek.result == UnityWebRequest.Result.ConnectionError)
            {
                hata("Sunucuya ulaşılamadı. İnternet bağlantını kontrol et.");
                yield break;
            }
            var cevap = CevabiCoz(istek.downloadHandler.text);
            if (istek.result != UnityWebRequest.Result.Success)
            {
                hata(!string.IsNullOrEmpty(cevap?.error) ? cevap.error : $"Sunucu hatası ({istek.responseCode}).");
                yield break;
            }
            if (cevap == null)
            {
                hata("Sunucunun cevabı okunamadı.");
                yield break;
            }
            basarili(cevap);
        }
    }
}
