using System;
using System.Collections.Generic;

namespace AkilliAydinlatma
{
    // "Bütün gece" modunun hesapları (UnityEngine'e bağlı değil; testler doğrudan kullanır):
    //  - Trafik planı: 22:00–06:00 arası saat saat araç ve yaya sayısı (akşam yoğun, gece seyrek, sabaha doğru artar);
    //    varışlar sabit tohumlu rastgele zamanlarda (her seferinde aynı gece, sonuç tekrarlanabilir).
    //  - Özet: enerji, tasarruf, TL ve CO₂ karşılığı, yıllık ve şehir ölçeğinde tahmin.
    public static class GeceHesabi
    {
        public const int BaslangicSaati = 22;        // 22:00
        public const int SaatSayisi = 8;             // 06:00'ya kadar
        public const double GeceSuresiSn = SaatSayisi * 3600.0;
        public const int Tohum = 2026;               // rastgele varışlar için sabit tohum

        // Saat başına (22, 23, 00, 01, 02, 03, 04, 05) araç ve yaya sayısı. Tahmini bir mahalle yolu profili.
        public static readonly int[] AracSaatlik = { 120, 80, 40, 20, 12, 10, 20, 60 };
        public static readonly int[] YayaSaatlik = { 30, 15, 6, 3, 2, 2, 3, 15 };

        // Varsayımlar (ekranda belirtilir): elektrik fiyatı ve Türkiye şebekesinin yaklaşık emisyon faktörü
        public const double TLkWh = 4.0;             // VARSAYIM: 1 kWh = 4 TL (gerçek tarife kullanıcıdan alınacak)
        public const double KgCO2kWh = 0.44;         // yaklaşık, Türkiye elektrik şebekesi
        public const int GeceSayisiYil = 365;
        public const int SehirLambaSayisi = 1000;    // ölçek örneği: 1000 lambalık bir ilçe

        public readonly struct Varis
        {
            public readonly double ZamanSn;  // gecenin başından itibaren
            public readonly double HizKmh;
            public Varis(double zamanSn, double hizKmh) { ZamanSn = zamanSn; HizKmh = hizKmh; }
        }

        // Zamana göre sıralı varış listesi. Araç 35–70 km/s, yaya 3,5–6 km/s.
        public static List<Varis> TrafikPlani(int tohum = Tohum)
        {
            var r = new Random(tohum);
            var liste = new List<Varis>();
            for (int h = 0; h < SaatSayisi; h++)
            {
                for (int i = 0; i < AracSaatlik[h]; i++)
                    liste.Add(new Varis((h + r.NextDouble()) * 3600, Math.Round(35 + r.NextDouble() * 35)));
                for (int i = 0; i < YayaSaatlik[h]; i++)
                    liste.Add(new Varis((h + r.NextDouble()) * 3600, Math.Round((3.5 + r.NextDouble() * 2.5) * 10) / 10));
            }
            liste.Sort((a, b) => a.ZamanSn.CompareTo(b.ZamanSn));
            return liste;
        }

        // Saat metni: gecenin başından geçen süreye göre "02:35"
        public static string Saat(double gecenSn)
        {
            int dk = (int)(gecenSn / 60);
            int saat = (BaslangicSaati + dk / 60) % 24;
            return $"{saat:00}:{dk % 60:00}";
        }

        public readonly struct Ozet
        {
            public readonly double NormalKWh, AkilliKWh, TasarrufKWh, TasarrufYuzde, TasarrufTL, TasarrufKgCO2;
            public readonly double YillikKWh, YillikTL, SehirYillikKWh, SehirYillikTL, SehirYillikTonCO2;

            public Ozet(double normalWh, double akilliWh, int lambaSayisi)
            {
                NormalKWh = normalWh / 1000;
                AkilliKWh = akilliWh / 1000;
                TasarrufKWh = NormalKWh - AkilliKWh;
                TasarrufYuzde = NormalKWh > 0 ? TasarrufKWh / NormalKWh * 100 : 0;
                TasarrufTL = TasarrufKWh * TLkWh;
                TasarrufKgCO2 = TasarrufKWh * KgCO2kWh;
                YillikKWh = TasarrufKWh * GeceSayisiYil;
                YillikTL = YillikKWh * TLkWh;
                double olcek = (double)SehirLambaSayisi / lambaSayisi;
                SehirYillikKWh = YillikKWh * olcek;
                SehirYillikTL = SehirYillikKWh * TLkWh;
                SehirYillikTonCO2 = SehirYillikKWh * KgCO2kWh / 1000;
            }
        }
    }
}
