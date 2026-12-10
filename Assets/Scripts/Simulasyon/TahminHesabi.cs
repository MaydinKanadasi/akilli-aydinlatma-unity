using System;
using System.Linq;

namespace AkilliAydinlatma
{
    // "Tahmin Et!" bilgi oyununun soru bankası ve puanı (UnityEngine'e bağlı değil; testler doğrudan kullanır).
    //  - Çocuklara uygun (7 Aralık): hesap ve sayı yok; "ne olur, neden?" türünde kısa yorum soruları, 2–3 şık.
    //  - Her soru bir sahne kurar (gece/gündüz, yoldaki yaya/araba); cevaptan sonra lambalar kurallara göre yanar,
    //    yani sahne cevabı gösterir. Sahneye dayalı soruların doğru şıkkı testlerde kontrol mantığıyla doğrulanır.
    //  - Puan 100 üzerinden ve yalnızca doğru sayısına bağlı (7 Aralık: hız bonusu kaldırıldı; hepsini bilen 100 alır).
    public static class TahminHesabi
    {
        public const int SoruSayisi = 6; // 7 Aralık: 10'dan 6'ya (oyun kısa, ses isteği az)
        public const int EnYuksekPuan = 100;

        public readonly struct Nesne
        {
            public readonly double HizKmh, Konum;
            public Nesne(double hizKmh, double konum) { HizKmh = hizKmh; Konum = konum; }
            public TrackedObject Durum => new TrackedObject(KontrolMantigi.ClassifyBySpeed(HizKmh), HizKmh, Konum);
        }

        public sealed class Soru
        {
            public string Kimlik;        // testler soruyu bununla bulur
            public bool Gece = true;
            public Nesne[] Nesneler = Array.Empty<Nesne>();
            public int Lamba;            // soruda adı geçen lamba (1–5; ekranda çerçevelenir), yoksa 0
            public string Metin;         // ekranda yazan ve LUMA'nın okuduğu soru
            public string[] Secenekler;  // 2 ya da 3 şık
            public int Dogru;            // doğru şıkkın sırası
            public string Aciklama;      // cevaptan sonra gösterilir ve okunur
            public bool NesneGizli;      // nesne cevaba kadar görünmez (görünüşü cevabı ele vermesin)
            public int[] Lambalar;       // kurallara göre lamba yüzdeleri (cevaptan sonra sahnede yanar)
        }

        static Nesne Yaya(double konum) => new Nesne(5, konum);
        static Nesne Araba(double hiz, double konum) => new Nesne(hiz, konum);

        public static int[] Lambalari(bool gece, Nesne[] nesneler) =>
            KontrolMantigi.ComputeLampLevelsForAll(gece, nesneler.Select(n => n.Durum).ToArray());

        static Soru S(string kimlik, bool gece, Nesne[] nesneler, string metin, string[] secenekler, int dogru,
                      string aciklama, int lamba = 0, bool gizli = false) => new Soru
        {
            Kimlik = kimlik, Gece = gece, Nesneler = nesneler, Metin = metin, Secenekler = secenekler, Dogru = dogru,
            Aciklama = aciklama, Lamba = lamba, NesneGizli = gizli, Lambalar = Lambalari(gece, nesneler),
        };

        static readonly Nesne[] Bos = Array.Empty<Nesne>();

        // ---- Soru bankası (16 soru; her oyunda karışık sırayla SoruSayisi kadarı) ----
        public static readonly Soru[] Banka =
        {
            S("gunduz", false, new[] { Araba(50, 2) },
              "Gündüz yoldan bir araba geçiyor. Sokak lambaları ne yapar?",
              new[] { "Hepsi yanar", "Hepsi kapalı kalır", "Sadece arabanın yanındaki yanar" }, 1,
              "Gündüz güneş yolu zaten aydınlatıyor. Lambalar yansaydı elektrik boşa giderdi."),
            S("bos-yol", true, Bos,
              "Gece oldu ama yolda hiç kimse yok. Lambalar ne yapar?",
              new[] { "Hepsi kapalı kalır", "Hepsi tam yanar", "Yarısı yanar" }, 0,
              "Yolda kimse yokken ışığa ihtiyaç yok. Lambalar kapalı kalır, elektrik tasarruf edilir."),
            S("en-parlak", true, new[] { Yaya(3) },
              "Bir yaya 3. lambanın yanında yürüyor. Hangi lamba en parlak yanar?",
              new[] { "1. lamba", "3. lamba", "5. lamba" }, 1,
              "Yayanın tam yanındaki lamba en parlak yanar. Böylece yaya iyi görünür.", lamba: 3),
            S("yaya-onu", true, new[] { Yaya(2) },
              "Yaya yürümeye devam ediyor. Önündeki lambalar ne yapar?",
              new[] { "Hiç yanmaz", "En parlak yanar", "Biraz yanar, yolunu görsün diye" }, 2,
              "Önündeki lambalar biraz yanar. Yaya önünü görür, elektrik de boşa gitmez."),
            S("geride-kalan", true, new[] { Yaya(4) },
              "Yaya 4. lambaya kadar yürüdü. Çok geride kalan 1. lamba ne olur?",
              new[] { "Söner", "En parlak yanar", "Yanıp söner" }, 0,
              "Geride kalan lambaya artık kimse ihtiyaç duymuyor, o yüzden söner.", lamba: 1),
            S("arkasindaki", true, new[] { Araba(50, 3) },
              "Araba bir lambanın yanından geçip gitti. O lamba ne olur?",
              new[] { "Daha da parlar", "Önce biraz kısılır, sonra söner", "Sonsuza kadar tam yanar" }, 1,
              "Hemen arkadaki lamba bir süre az yanık kalır, daha gerideki lambalar söner.", lamba: 2),
            S("hizli-araba", true, new[] { Araba(90, 1) },
              "Hızlı bir araba geliyor. Önündeki lambalar ne zaman yanar?",
              new[] { "Araba gelmeden önce", "Araba geçtikten sonra", "Hiç yanmaz" }, 0,
              "Hızlı araba çabuk yol alır. Sistem önündeki lambaları önceden yakar, sürücü yolu karanlıkta görmez."),
            S("kim-cok", true, new[] { Araba(90, 1) },
              "Hangisinin önünde daha çok lamba tam yanar?",
              new[] { "Yavaş yürüyen yaya", "Hızlı giden araba" }, 1,
              "Araba hızlı gittiği için daha uzağı görmesi gerekir. Önündeki birkaç lamba birden tam yanar."),
            S("yavas-nesne", true, new[] { new Nesne(4, 2) },
              "Sensör yoldaki şeyin çok yavaş gittiğini ölçtü. Sistem onu ne sanar?",
              new[] { "Yaya", "Araba" }, 0,
              "Sistem hıza bakar. Yavaş giden yaya sayılır.", gizli: true),
            S("hizli-nesne", true, new[] { Araba(60, 2) },
              "Sensör yoldaki şeyin hızlı gittiğini ölçtü. Sistem onu ne sanar?",
              new[] { "Yaya", "Araba" }, 1,
              "Sistem hıza bakar. Hızlı giden araba sayılır ve önündeki lambalar önceden yanar.", gizli: true),
            S("nasil-anlar", true, new[] { Yaya(2) },
              "Sistem yoldakinin yaya mı araba mı olduğunu nasıl anlar?",
              new[] { "Rengine bakarak", "Hızını ölçerek", "Sesini dinleyerek" }, 1,
              "Yol boyundaki sensörler hızı ölçer. Yürüyüş hızından hızlı giden araba sayılır."),
            S("gece-mi", true, Bos,
              "Sistem gece mi gündüz mü olduğunu nasıl anlar?",
              new[] { "Işık sensörüyle", "Arabaların farlarından", "Kuşların sesinden" }, 0,
              "Işık sensörü havanın ne kadar aydınlık olduğunu ölçer. Hava kararınca gece kuralları başlar."),
            S("neden-kisar", true, new[] { Yaya(3) },
              "Akıllı sistem lambaları neden kısar?",
              new[] { "Lambalar daha güzel görünsün diye", "Elektrik tasarrufu için", "Sürücüleri şaşırtmak için" }, 1,
              "Kimsenin olmadığı yerde tam yanan lamba elektriği boşa harcar. Kısınca enerji tasarruf edilir."),
            S("az-elektrik", true, new[] { Yaya(3) },
              "Hangisi daha az elektrik harcar?",
              new[] { "Bütün gece hepsi tam yanan lambalar", "Akıllı sokak lambaları" }, 1,
              "Akıllı lambalar yalnızca gereken yeri gerektiği kadar aydınlatır, bu yüzden çok daha az elektrik harcar."),
            S("yaya-araba", true, new[] { Yaya(1), Araba(50, 3) },
              "Yolda hem yaya hem araba var. Aradaki lamba hangisine göre yanar?",
              new[] { "Hep yayaya göre", "Hep arabaya göre", "Kime daha çok ışık gerekiyorsa ona göre" }, 2,
              "Her lamba, ondan en çok ışık isteyene göre yanar. Böylece kimse karanlıkta kalmaz.", lamba: 2),
            S("karanlik", true, new[] { Yaya(2) },
              "Yayanın yanındaki lamba yanmasaydı ne olurdu?",
              new[] { "Yaya karanlıkta kalırdı, sürücüler onu göremezdi", "Hiçbir şey olmazdı" }, 0,
              "Bu yüzden sistem, yayanın yanındaki lambayı her zaman tam yakar.", lamba: 2),
        };

        // ---- Oyun ----

        // Bankadan karışık sırayla SoruSayisi kadar soru (kısmi Fisher-Yates; aynı tohum aynı sırayı verir)
        public static Soru[] SorulariSec(int tohum)
        {
            var r = new Random(tohum);
            var kopya = (Soru[])Banka.Clone();
            int adet = Math.Min(SoruSayisi, kopya.Length);
            var secilen = new Soru[adet];
            for (int i = 0; i < adet; i++)
            {
                int j = r.Next(i, kopya.Length);
                (kopya[i], kopya[j]) = (kopya[j], kopya[i]);
                secilen[i] = kopya[i];
            }
            return secilen;
        }

        // 100 üzerinden: 6 soruda 6 doğru 100, 5 doğru 83, 4 doğru 67, 3 doğru 50…
        public static int Puan(int dogru, int toplam) =>
            toplam <= 0 ? 0 : (int)Math.Round(EnYuksekPuan * (double)Math.Clamp(dogru, 0, toplam) / toplam);
    }
}
