using System.Collections.Generic;
using UnityEngine;

namespace AkilliAydinlatma
{
    // Bir senaryonun (ya da Bütün gece'nin) kodla hesaplanan sonucu: LUMA'ya "referans" olarak gider.
    // Aynı senaryo her sorulduğunda aynı sayılar söylensin diye canlı oynatmadan değil, sabit adımlı
    // görünmez bir simülasyondan hesaplanır (canlı oynatmayla farkı ölçüldü: en fazla 0,04 puan).
    public readonly struct SenaryoSonucu
    {
        public readonly string Kimlik, Ad;
        public readonly int Arac, Yaya, Carpan;
        public readonly double SureSn, AkilliWh, NormalWh;
        public readonly double AracHizMin, AracHizMax; // km/s (araç yoksa 0); tasarrufun sebebini açıklamak için

        public SenaryoSonucu(string kimlik, string ad, int arac, int yaya, int carpan, double sureSn, double akilliWh,
                             double normalWh, double aracHizMin, double aracHizMax)
        {
            Kimlik = kimlik; Ad = ad; Arac = arac; Yaya = yaya; Carpan = carpan;
            SureSn = sureSn; AkilliWh = akilliWh; NormalWh = normalWh;
            AracHizMin = aracHizMin; AracHizMax = aracHizMax;
        }

        public double TasarrufWh => NormalWh - AkilliWh;
        public double TasarrufYuzde => NormalWh > 0 ? TasarrufWh / NormalWh * 100 : 0;
    }

    public static class SenaryoHesabi
    {
        public const double KareHizi = 60; // canlı oynatmadaki gibi: adım = senaryonun çarpanı / 60 sn
        public const string ButunGeceKimlik = "butungece";

        static List<SenaryoSonucu> onbellek;

        // 3 senaryo + Bütün gece; ilk çağrıda bir kez hesaplanır (Bütün gece 28 800 adım, kısa bir an sürer)
        public static IReadOnlyList<SenaryoSonucu> Hepsi()
        {
            if (onbellek != null) return onbellek;
            var l = new List<SenaryoSonucu>();
            foreach (var s in Senaryolar.Hepsi) l.Add(Hesapla(s));
            l.Add(ButunGece());
            onbellek = l;
            return onbellek;
        }

        public static SenaryoSonucu Hesapla(Senaryo s)
        {
            return GorunmezSimulasyonla(sim =>
            {
                var o = new SenaryoOynatici();
                bool bitti = false;
                o.Bitti += _ => bitti = true;
                o.Baslat(s, sim);
                double t0 = sim.SimTimeSec;
                for (int i = 0; i < 1_000_000 && !bitti; i++)
                {
                    o.Ilerle(sim);
                    if (!bitti) sim.Advance(s.VarsayilanCarpan / KareHizi);
                }
                int arac = 0;
                double min = 0, max = 0;
                foreach (var a in s.Adimlar) AracSay(a.HizKmh, ref arac, ref min, ref max);
                return new SenaryoSonucu(s.Kimlik, s.Ad, arac, s.Adimlar.Length - arac, s.VarsayilanCarpan,
                                         sim.SimTimeSec - t0, sim.SmartWh, sim.NormalWh, min, max);
            });
        }

        // ButunGece.cs ile aynı plan ve 1 sn'lik adımlar (GeceTestleri'ndeki tam gece hesabı)
        public static SenaryoSonucu ButunGece()
        {
            return GorunmezSimulasyonla(sim =>
            {
                sim.SetNight(true, aninda: true);
                var plan = GeceHesabi.TrafikPlani();
                int sira = 0, arac = 0;
                double min = 0, max = 0;
                double t0 = sim.SimTimeSec;
                while (sim.SimTimeSec - t0 < GeceHesabi.GeceSuresiSn - 1e-6)
                {
                    double gecen = sim.SimTimeSec - t0;
                    while (sira < plan.Count && plan[sira].ZamanSn <= gecen && sim.Spawn(plan[sira].HizKmh))
                    {
                        AracSay(plan[sira].HizKmh, ref arac, ref min, ref max);
                        sira++;
                    }
                    sim.Advance(System.Math.Min(1.0, GeceHesabi.GeceSuresiSn - gecen));
                }
                return new SenaryoSonucu(ButunGeceKimlik, "Bütün gece", arac, sira - arac, 240,
                                         GeceHesabi.GeceSuresiSn, sim.SmartWh, sim.NormalWh, min, max);
            });
        }

        static void AracSay(double hiz, ref int arac, ref double min, ref double max)
        {
            if (KontrolMantigi.ClassifyBySpeed(hiz) != ObjectType.Car) return;
            min = arac == 0 ? hiz : System.Math.Min(min, hiz);
            max = arac == 0 ? hiz : System.Math.Max(max, hiz);
            arac++;
        }

        // Kapalı (inactive) nesnede: Awake/Start/Update çalışmaz, sahnedeki lambalara ve araçlara dokunmaz
        static SenaryoSonucu GorunmezSimulasyonla(System.Func<SimulasyonYoneticisi, SenaryoSonucu> hesap)
        {
            var go = new GameObject("SenaryoHesabi") { hideFlags = HideFlags.HideAndDontSave };
            go.SetActive(false);
            try { return hesap(go.AddComponent<SimulasyonYoneticisi>()); }
            finally
            {
                if (Application.isPlaying) Object.Destroy(go);
                else Object.DestroyImmediate(go);
            }
        }
    }
}
