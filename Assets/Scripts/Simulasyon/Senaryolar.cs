using System;
using System.Collections.Generic;

namespace AkilliAydinlatma
{
    // Hazır senaryo: yola girecek nesneler ve giriş zamanları (senaryonun başından itibaren simülasyon saniyesi).
    // Çoklu nesne sayesinde aynı anda birden çok araç/yaya yolda olabilir; 6 kural her nesneye ayrı uygulanır.
    public sealed class Senaryo
    {
        public readonly string Kimlik;   // arayüz düğmesi ("senaryo-<kimlik>") ve LUMA için kısa ad
        public readonly string Ad;       // ekranda görünen ad
        public readonly string Aciklama; // giriş menüsündeki kart için
        public readonly int VarsayilanCarpan; // sunumda rahat izlenmesi için başlangıç zaman çarpanı
        public readonly (double Zaman, double HizKmh)[] Adimlar; // zamana göre sıralı

        public Senaryo(string kimlik, string ad, string aciklama, int varsayilanCarpan, params (double, double)[] adimlar)
        {
            Kimlik = kimlik;
            Ad = ad;
            Aciklama = aciklama;
            VarsayilanCarpan = varsayilanCarpan;
            Adimlar = adimlar;
        }
    }

    public static class Senaryolar
    {
        // Sabit listeler: sunumda her seferinde aynı akış. Hızlar: ≤ 7 km/s yaya, üstü araç (Kural 6).
        // Araç 50 km/s ile yolu (180 m) ~13 sn'de geçer; yaya 5 km/s ile ~130 sn'de.
        public static readonly Senaryo GeceYarisi = new Senaryo("geceyarisi", "Gece yarısı",
            "Seyrek: arada bir yaya ya da araç, uzun karanlık aralıklar; tasarruf en yüksek.", 2,
            (2, 5), (45, 50), (90, 4.5), (150, 60), (200, 5.5));

        public static readonly Senaryo OkulCikisi = new Senaryo("cikis", "Okul çıkışı",
            "Kaldırımda art arda yayalar, yolda yavaş araçlar; kademeli yanma (yüzde 40 ve 20) iyi görünür.", 2,
            (0, 5), (4, 4.5), (6, 30), (9, 5.5), (14, 4), (18, 35), (20, 6), (26, 5), (32, 30), (36, 4.5));

        public static readonly Senaryo Otoyol = new Senaryo("otoyol", "Otoyol",
            "Hızlı araçlar (90–130 km/s): araçlar 3 saniyede ulaşacağı 3–4 lambayı önceden tam yakar.", 1,
            (0, 90), (2, 110), (5, 130), (7, 100), (10, 120), (12, 95), (15, 130), (17, 105), (20, 115), (23, 90));

        public static readonly IReadOnlyList<Senaryo> Hepsi = new[] { GeceYarisi, OkulCikisi, Otoyol };

        public static Senaryo Bul(string kimlik)
        {
            foreach (var s in Hepsi)
                if (string.Equals(s.Kimlik, kimlik, StringComparison.OrdinalIgnoreCase)) return s;
            return null;
        }
    }

    // Senaryoyu simülasyon zamanıyla oynatır (duraklatma ve zaman çarpanı geçerlidir). MonoBehaviour değil:
    // SenaryoKontrol her kare Ilerle'yi çağırır; testler doğrudan kullanır.
    public sealed class SenaryoOynatici
    {
        public Senaryo Aktif { get; private set; }
        public int Gonderilen { get; private set; }  // yola giren nesne sayısı
        double baslangic;                             // senaryonun başladığı simülasyon zamanı

        public event Action<Senaryo> Basladi;
        public event Action<Senaryo> Bitti;

        // Yolu boşaltır ve geceye geçer (senaryolar gece içindir; gündüz tüm lambalar kapalı)
        public void Baslat(Senaryo senaryo, SimulasyonYoneticisi sim)
        {
            Aktif = senaryo;
            Gonderilen = 0;
            baslangic = sim.SimTimeSec;
            sim.YoluTemizle();
            sim.SetNight(true);
            Basladi?.Invoke(senaryo);
        }

        public void Durdur() => Aktif = null;

        public void Ilerle(SimulasyonYoneticisi sim)
        {
            if (Aktif == null) return;
            double gecen = sim.SimTimeSec - baslangic;
            // Zamanı gelenleri gönder (büyük zaman adımında birden çok); havuz doluysa sonraki karede tekrar dener
            while (Gonderilen < Aktif.Adimlar.Length && gecen >= Aktif.Adimlar[Gonderilen].Zaman)
            {
                if (!sim.Spawn(Aktif.Adimlar[Gonderilen].HizKmh)) break;
                Gonderilen++;
            }
            // Hepsi gönderildi ve yol boşaldı: senaryo bitti
            if (Gonderilen >= Aktif.Adimlar.Length && sim.NesneSayisi == 0)
            {
                var biten = Aktif;
                Durdur();
                Bitti?.Invoke(biten);
            }
        }

        public double GecenSn(SimulasyonYoneticisi sim) => Aktif == null ? 0 : sim.SimTimeSec - baslangic;

        // Ekranda: "Akşam trafiği 3/12"
        public string Durum => Aktif == null ? null : $"{Aktif.Ad} {Gonderilen}/{Aktif.Adimlar.Length}";
    }
}
