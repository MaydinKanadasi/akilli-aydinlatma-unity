using System;
using System.Collections.Generic;

namespace AkilliAydinlatma
{
    // "Sen mi akıllı sistem mi?" oyununun kuralları ve puanı (UnityEngine'e bağlı değil; testler doğrudan kullanır).
    //  - Oyuncu 5 lambayı yakıp söndürür (%0 / %100); aynı trafikte akıllı sistem de (6 kural) ölçülür.
    //  - Güvenlik: yaya, en yakınındaki lamba kapalıysa "karanlıkta"dır; araç, bulunduğu lamba ya da önündeki
    //    lamba kapalıysa (sürücü önünü göremez; Kural 4'ün gerekçesi). Güvenlik puanı = karanlıkta kalınmayan
    //    nesne-saniye oranı (yüzde). Akıllı sistem bu koşulu her zaman sağlar (araçta önden en az 1 lamba %100).
    //  - Tasarruf: normal sisteme (gece hepsi yüzde 100, 500 W) göre harcanmayan enerji (yüzde).
    //  - Puan = yüzde 60 güvenlik + yüzde 40 tasarruf. Hepsini yakmak 60, hepsini söndürmek 40 puan eder.
    public static class OyunHesabi
    {
        public const double SureSn = 60;
        public const double GuvenlikAgirligi = 0.6;

        // Sabit trafik (oyun başından itibaren sn, km/s): herkes aynı koşulda oynar. ≤ 7 km/s yaya.
        public static readonly (double Zaman, double HizKmh)[] Trafik =
        {
            (1, 45), (5, 60), (9, 5), (13, 40), (18, 50), (22, 70),
            (27, 35), (32, 55), (36, 4.5), (40, 65), (45, 45), (50, 90),
        };

        // ---- Lamba Ustası seviyeleri (6 Aralık) ----
        // Her seviye: ad, LUMA'nın tanıtım cümlesi (sabit; ses önbelleğinde kalır), süre ve trafik (sn, km/s).
        public sealed class Seviye
        {
            public readonly int No;
            public readonly string Ad, Tanitim;
            public readonly double SureSn;
            public readonly (double Zaman, double HizKmh)[] Trafik;
            // Simülasyon hız çarpanı (SimulasyonYoneticisi.DisCarpan). Yayalar gerçek yürüme hızında çok yavaş: yaya seviyesi
            // 3,5x oynar (5x kullanıcıya çok hızlı geldi). Süre ve trafik zamanları simülasyon saniyesidir (3,5x'te 105 sn ≈ 30 sn).
            public double ZamanCarpani = 1;

            public Seviye(int no, string ad, string tanitim, double sureSn, params (double, double)[] trafik)
            {
                No = no; Ad = ad; Tanitim = tanitim; SureSn = sureSn; Trafik = trafik;
            }
        }

        public static readonly Seviye[] Seviyeler =
        {
            new Seviye(1, "İlk yaya", "Birinci seviye. Kaldırımdan yayalar geçecek; zaman hızlandırılmış akıyor. Yalnızca yayanın yanındaki lambayı yakmanız yeterli.",
                105, (1, 6), (35, 5.5), (70, 6)) { ZamanCarpani = 3.5 },
            new Seviye(2, "Tek araç", "İkinci seviye. Araçlar saatte elli kilometreyle geliyor. Aracın bulunduğu lambayla birlikte önündeki lamba da yanmalı.",
                40, (1, 50), (14, 50), (27, 50)),
            new Seviye(3, "Hızlı araç", "Üçüncü seviye. Araçlar çok hızlı; lambaları önceden yakmanız gerekecek. Geç kalmayın.",
                40, (1, 90), (10, 110), (20, 100), (30, 120)),
            new Seviye(4, "Yoğun trafik", "Dördüncü seviye. Yolda aynı anda birden çok araç olacak. Hem güvenliği hem enerjiyi düşünün.",
                60, Trafik),
            new Seviye(5, "Karışık gece", "Son seviye. Yayalar, yavaş ve hızlı araçlar karışık geliyor. Bakalım beni geçebilecek misiniz?",
                60, (1, 40), (3, 5), (8, 70), (12, 5.5), (16, 100), (21, 45), (25, 4.5), (29, 60), (34, 110), (38, 50), (43, 5), (47, 80), (52, 40)),
        };

        // Yıldız: 3 = akıllı sistemi geçti ya da yakaladı, 2 = akıllı sistemin 5 puan yakınında,
        // 1 = hepsini yakmaktan (60 puan) iyi ya da eşit, 0 = daha kötü
        public static int Yildiz(double oyuncuPuan, double akilliPuan) =>
            oyuncuPuan >= akilliPuan - 1e-9 ? 3 : oyuncuPuan >= akilliPuan - 5 ? 2 : oyuncuPuan >= 60 - 1e-9 ? 1 : 0;

        // Nesnenin en yakın olduğu lambanın sırası (0–4). Yol girişinde 1., sonunda 5. lamba sayılır.
        public static int IlgiliLamba(double konum) =>
            Math.Min(Math.Max(KontrolMantigi.JsRound(konum), 1), KontrolMantigi.LampCount) - 1;

        // Yolda sayılan nesneler (giriş öncesi eksi konumdakiler henüz yolda değil)
        public static bool Yolda(double konum) => konum >= 0 && konum <= KontrolMantigi.ExitPosition;

        public static int YoldakiNesne(IReadOnlyList<TrackedObject> nesneler)
        {
            int n = 0;
            foreach (var o in nesneler) if (Yolda(o.Position)) n++;
            return n;
        }

        public static int KaranliktakiNesne(IReadOnlyList<TrackedObject> nesneler, int[] lambalar)
        {
            int n = 0;
            foreach (var o in nesneler)
                if (Yolda(o.Position) && Karanlikta(o, lambalar)) n++;
            return n;
        }

        public static bool Karanlikta(TrackedObject o, int[] lambalar)
        {
            int i = IlgiliLamba(o.Position);
            if (lambalar[i] == 0) return true;
            // Araç: önündeki lamba da yanmalı (son lambadaysa önü yolun sonu)
            return o.Type == ObjectType.Car && i + 1 < lambalar.Length && lambalar[i + 1] == 0;
        }

        public static double Guc(int[] lambalar)
        {
            double w = 0;
            foreach (int l in lambalar) w += l / 100.0 * ControllerConfig.Default.LampPowerW;
            return w;
        }

        // Bir oyuncunun (ya da akıllı sistemin) birikmiş ölçümleri ve puanı
        public sealed class Sonuc
        {
            public double KaranlikSn;   // nesne-saniye: karanlıkta geçen
            public double NesneSn;      // nesne-saniye: yolda geçen toplam
            public double EnerjiWh;
            public double NormalWh;

            public void Ekle(double dt, int yoldaki, int karanliktaki, double gucW, double normalGucW)
            {
                NesneSn += yoldaki * dt;
                KaranlikSn += karanliktaki * dt;
                EnerjiWh += gucW * dt / 3600;
                NormalWh += normalGucW * dt / 3600;
            }

            public double GuvenlikPuani => NesneSn > 0 ? 100 * (1 - KaranlikSn / NesneSn) : 100;
            public double TasarrufYuzde => NormalWh > 0 ? 100 * (1 - EnerjiWh / NormalWh) : 0;
            public double Puan => GuvenlikAgirligi * GuvenlikPuani + (1 - GuvenlikAgirligi) * TasarrufYuzde;
        }
    }
}
