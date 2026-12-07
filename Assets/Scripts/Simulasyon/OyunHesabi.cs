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

        // ---- Lamba Ustası seviyeleri (6 Aralık; 7 Aralık'ta çocuklara göre yavaşlatıldı ve kısaltıldı) ----
        // Araç seviyeleri ağır çekimde oynar (ZamanCarpani < 1): çocuk lambayı araç gelmeden yakabilsin. Her seviye
        // gerçek zamanla yaklaşık 30–50 sn sürer (SureSn / ZamanCarpani).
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
            new Seviye(2, "Tek araba", "İkinci seviye. İki araba geçecek. Arabanın yanındaki lambayı ve önündeki lambayı yakın, sürücü yolu görsün.",
                26, (1, 50), (12, 50)) { ZamanCarpani = 0.6 },
            new Seviye(3, "Hızlı araba", "Üçüncü seviye. Arabalar hızlı ama zamanı biraz yavaşlattım. Lambaları araba gelmeden önce yakın.",
                23, (1, 90), (8, 100), (15, 90)) { ZamanCarpani = 0.5 },
            new Seviye(4, "Kalabalık yol", "Dördüncü seviye. Yolda aynı anda birkaç araba olacak. Hepsinin önünü aydınlatın.",
                40, (1, 40), (5, 50), (10, 45), (16, 60), (22, 40), (27, 50)) { ZamanCarpani = 0.8 },
            new Seviye(5, "Karışık gece", "Son seviye. Yayalar ve arabalar karışık geliyor. Kimseyi karanlıkta bırakmayın!",
                42, (1, 40), (3, 5), (9, 70), (15, 45), (21, 5.5), (26, 80), (32, 40)) { ZamanCarpani = 0.8 },
        };

        // Yıldız (7 Aralık, çocuklara göre): sabit eşikler 60 / 70 / 80 puan. 60 = hepsini yakmak kadar (herkes
        // aydınlıkta). Akıllı sistem lambaları kademeli kısabildiği hâlde oyuncu yalnızca aç/kapa yapabildiği için,
        // trafiğin yoğun olduğu seviyelerde (akıllı sistemin bile 80'e ulaşamadığı) 2 ve 3 yıldız eşikleri akıllı
        // sistemin puanının biraz altına çekilir; böylece her seviyede üç yıldız alınabilir.
        public const double BirYildiz = 60, IkiYildiz = 70, UcYildiz = 80;

        public static (double bir, double iki, double uc) YildizEsikleri(double akilliPuan)
        {
            double uc = Math.Min(UcYildiz, akilliPuan - 3);
            double iki = Math.Min(IkiYildiz, akilliPuan - 10);
            iki = Math.Max(iki, BirYildiz + 2);
            uc = Math.Max(uc, iki + 2);
            return (BirYildiz, iki, uc);
        }

        public static int Yildiz(double oyuncuPuan, double akilliPuan)
        {
            var (bir, iki, uc) = YildizEsikleri(akilliPuan);
            const double e = 1e-9;
            return oyuncuPuan >= uc - e ? 3 : oyuncuPuan >= iki - e ? 2 : oyuncuPuan >= bir - e ? 1 : 0;
        }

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
