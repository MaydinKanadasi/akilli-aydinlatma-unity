using System;
using System.Collections.Generic;

namespace AkilliAydinlatma
{
    // "Sen mi akıllı sistem mi?" oyununun kuralları ve puanı (UnityEngine'e bağlı değil; testler doğrudan kullanır).
    //  - Oyuncu lambaları kısık (%20) ile tam (%100) arasında değiştirir (7 Aralık: sönmez, PWM ile kısılır; ekran
    //    çok kararmasın); aynı trafikte akıllı sistem de (6 kural) ölçülür.
    //  - Güvenlik: yaya, en yakınındaki lamba %40'tan azsa "karanlıkta"dır; araç, bulunduğu ya da önündeki lamba
    //    %40'tan azsa (sürücü önünü göremez; Kural 4'ün gerekçesi). Kısık lamba güvenli sayılmaz. Yalnızca lambaların
    //    aydınlattığı bölgede (1. ile 5. lambanın yarım aralık ötesi) ölçülür. Güvenlik puanı = karanlıkta kalınmayan
    //    nesne-saniye oranı (yüzde). Akıllı sistem bu koşulu her zaman sağlar (bulunduğu ve önden en az 1 lamba %100).
    //  - Tasarruf: normal sisteme (gece hepsi yüzde 100, 500 W) göre harcanmayan enerji (yüzde).
    //  - Puan = yüzde 60 güvenlik + yüzde 40 tasarruf. Hepsini yakmak 60, hepsini söndürmek 40 puan eder.
    public static class OyunHesabi
    {
        public const int KisikYuzde = 20;     // oyuncunun lambasının kısık hâli
        public const int AydinlikEsigi = 40;  // bu yüzdenin altı "karanlık" sayılır
        public const double GecisToleransi = 0.05; // direği bu kadar geçince sonraki lamba açıksa arkadaki kısılabilir
        public const double SonLambaCikis = 0.15;  // 5. lambayı bu kadar geçince yolun sonu sayılır
        public const double GuvenlikAgirligi = 0.6;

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
            // "LUMA ile ortak": ilk LumaLambaSayisi lambayı LUMA (akıllı sistem) yönetir, kalanını oyuncu
            public int LumaLambaSayisi;
            // "Pil bitmeden": oyuncunun lambaları bu kadar enerjiyle (Wh) beslenir; pil biterse görev başarısız.
            // 0 = pil yok. Değer, gerekli lambaları yakan oyuncunun ~1,3 katı, hepsini yakmanın ~0,7 katı (testte).
            public double PilWh;
            // "Eve dönüş": aynı anda yalnızca bir lamba yanabilir (yeni lamba yakılınca öncekiler söner)
            public bool TekLamba;
            // Seviye kartında adın altında görünen tek satırlık görev
            public string Ozet = "";

            public Seviye(int no, string ad, string tanitim, double sureSn, params (double, double)[] trafik)
            {
                No = no; Ad = ad; Tanitim = tanitim; SureSn = sureSn; Trafik = trafik;
            }
        }

        // 7 Aralık: üç özgün görev (her biri farklı bir kural öğretir)
        //  1. Eve dönüş: aynı anda tek lamba; ışığı yürüyen yayayla birlikte taşı (en az lambayla güvenlik)
        //  2. LUMA ile ortak: ilk iki lambayı LUMA (akıllı sistem) yönetir, oyuncu onu örnek alır
        //  3. Pil bitmeden: sınırlı enerji; boşa yanan lamba pili bitirir (tasarruf)
        public static readonly Seviye[] Seviyeler =
        {
            new Seviye(1, "Eve dönüş", "Birinci görev: Eve dönüş. Çağla okuldan eve yürüyor. Aynı anda yalnızca bir lamba yakabilirsiniz; Çağla yürüdükçe ışığı onunla birlikte taşıyın!",
                105, (1, 6)) { ZamanCarpani = 3.5, TekLamba = true, Ozet = "Tek lamba yakabilirsiniz: ışığı Çağla'yla birlikte taşıyın." },
            new Seviye(2, "LUMA ile ortak", "İkinci görev: birlikte oynuyoruz! İlk iki lambayı ben yöneteceğim, son üç lamba sizde. Benim nasıl yaktığıma bakın, siz de aynısını yapın.",
                38, (1, 50), (10, 60), (19, 45), (27, 55)) { ZamanCarpani = 0.75, LumaLambaSayisi = 2, Ozet = "İlk iki lambayı LUMA yönetir; siz son üçünü." },
            new Seviye(3, "Pil bitmeden", "Son görev. Lambalar bir pilden çalışıyor. Boşa yanan lamba pili çabuk bitirir; pil bitmeden herkesi karşıya geçirin!",
                38, (1, 50), (8, 40), (15, 60), (22, 45)) { ZamanCarpani = 0.8, PilWh = 3.8, Ozet = "Pil sınırlı: boşa yanan lamba pili bitirir." },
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
            // Lambaların aydınlattığı bölgenin dışında (yola giriş öncesi, son lambayı geçtikten sonra) ölçülmez
            if (o.Position < 0.5 || o.Position > KontrolMantigi.LampCount + SonLambaCikis) return false;
            int i = IlgiliLamba(o.Position);
            bool sonrakiVar = i + 1 < lambalar.Length;
            bool sonrakiAydinlik = sonrakiVar && lambalar[i + 1] >= AydinlikEsigi;
            // Nesne direği geçip sonraki lambaya doğru ilerliyorsa ve önündeki lamba zaten açıksa,
            // geride kalan lambayı erken kısmak karanlık sayılmaz (doğal devir refleksi).
            bool gectiVeOnuAcik = sonrakiAydinlik && o.Position > (i + 1) + GecisToleransi;
            if (!gectiVeOnuAcik && lambalar[i] < AydinlikEsigi) return true;
            // Araç: önündeki lamba da aydınlık olmalı (son lambadaysa önü yolun sonu)
            return o.Type == ObjectType.Car && sonrakiVar && !sonrakiAydinlik;
        }

        // Karanlıkta kalan nesne için oyuncunun yakması gereken lambayı (0–4) ve bunun "önündeki lamba" uyarısı
        // olup olmadığını döndürür; yoksa -1. Direği zaten geçmiş ya da ileriKonum'da geçecek nesne için
        // geride kalan lambayı istemez, bir sonraki lambayı önerir (LUMA gecikmeli yanlış uyarı vermesin).
        public static (int lambaNo, bool onundeki) UyariLambasi(TrackedObject o, int[] lambalar, double ileriKonum, int lumaLambaSayisi = 0)
        {
            if (!Yolda(o.Position) || !Karanlikta(o, lambalar)) return (-1, false);
            int i = IlgiliLamba(o.Position);
            int ileri = IlgiliLamba(ileriKonum);
            bool diregiGecti = o.Position > (i + 1) + GecisToleransi || ileri > i;

            // Direği geçtiyse ya da az sonra geçecekse artık gerideki lambayı değil önündeki lambayı iste
            if (diregiGecti)
            {
                int sonraki = i + 1;
                if (sonraki < lambalar.Length && sonraki >= lumaLambaSayisi && lambalar[sonraki] < AydinlikEsigi)
                    return (sonraki, o.Type == ObjectType.Car);
                return (-1, false);
            }

            if (lambalar[i] < AydinlikEsigi)
                return i >= lumaLambaSayisi ? (i, false) : (-1, false);

            if (o.Type == ObjectType.Car && i + 1 < lambalar.Length && lambalar[i + 1] < AydinlikEsigi)
                return i + 1 >= lumaLambaSayisi ? (i + 1, true) : (-1, false);

            return (-1, false);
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
