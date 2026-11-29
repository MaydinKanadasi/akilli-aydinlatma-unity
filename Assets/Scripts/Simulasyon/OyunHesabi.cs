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
