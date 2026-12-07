using NUnit.Framework;
using UnityEngine;

namespace AkilliAydinlatma.Tests
{
    // "Sen mi akıllı sistem mi?": ilgili lamba, karanlık sayımı ve puanın uç durumları.
    public class OyunTestleri
    {
        [Test]
        public void IlgiliLamba_VeKaranlik()
        {
            Assert.AreEqual(0, OyunHesabi.IlgiliLamba(0.3));  // yol girişi → 1. lamba
            Assert.AreEqual(0, OyunHesabi.IlgiliLamba(1.4));
            Assert.AreEqual(1, OyunHesabi.IlgiliLamba(1.5));  // JS Math.round gibi .5 yukarı
            Assert.AreEqual(4, OyunHesabi.IlgiliLamba(5.8));  // son lambadan sonra → 5. lamba

            var nesneler = new[]
            {
                new TrackedObject(ObjectType.Car, 50, 1.2),
                new TrackedObject(ObjectType.Pedestrian, 5, 3.0),
                new TrackedObject(ObjectType.Car, 50, -0.2), // henüz yolda değil
            };
            Assert.AreEqual(2, OyunHesabi.YoldakiNesne(nesneler));
            // Araç (1. lambada) önündeki 2. lamba kapalıyken karanlıkta; açılınca güvende. Yaya (3. lamba) karanlıkta.
            Assert.AreEqual(2, OyunHesabi.KaranliktakiNesne(nesneler, new[] { 100, 0, 0, 0, 0 }));
            Assert.AreEqual(1, OyunHesabi.KaranliktakiNesne(nesneler, new[] { 100, 100, 0, 0, 0 }));
            Assert.IsFalse(OyunHesabi.Karanlikta(new TrackedObject(ObjectType.Car, 50, 5.2), new[] { 0, 0, 0, 0, 100 }),
                           "Son lambadaki aracın önü yolun sonu");
            Assert.AreEqual(100, OyunHesabi.Guc(new[] { 100, 0, 0, 0, 0 }), 1e-9);
        }

        // Oyunun trafiğini 60 sn oynatır; her adımda verilen strateji lambaları belirler
        static (OyunHesabi.Sonuc oyuncu, OyunHesabi.Sonuc akilli) Oyna(System.Func<SystemState, int[]> strateji)
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                var oyuncu = new OyunHesabi.Sonuc();
                var akilli = new OyunHesabi.Sonuc();
                int sira = 0;
                const double dt = 0.05;
                for (double t = 0; t < OyunHesabi.SureSn; t += dt)
                {
                    while (sira < OyunHesabi.Trafik.Length && OyunHesabi.Trafik[sira].Zaman <= t
                           && sim.Spawn(OyunHesabi.Trafik[sira].HizKmh)) sira++;
                    var s = sim.State;
                    var n = sim.Nesneler;
                    int[] lambalar = strateji(s);
                    int yoldaki = OyunHesabi.YoldakiNesne(n);
                    oyuncu.Ekle(dt, yoldaki, OyunHesabi.KaranliktakiNesne(n, lambalar), OyunHesabi.Guc(lambalar), s.NormalPowerW);
                    akilli.Ekle(dt, yoldaki, OyunHesabi.KaranliktakiNesne(n, s.Lamps), s.PowerW, s.NormalPowerW);
                    sim.Advance(dt);
                }
                return (oyuncu, akilli);
            }
            finally { Object.DestroyImmediate(sim.gameObject); }
        }

        // Yıldızlar (çocuklara göre): 60 / 70 / 80; akıllı sistemin bile ulaşamadığı yoğun seviyede eşikler aşağı çekilir
        [Test]
        public void Yildiz_Esikleri()
        {
            Assert.AreEqual(0, OyunHesabi.Yildiz(59, 95));
            Assert.AreEqual(1, OyunHesabi.Yildiz(60, 95), "Hepsini yakmak (herkes aydınlıkta) bir yıldız");
            Assert.AreEqual(2, OyunHesabi.Yildiz(70, 95));
            Assert.AreEqual(3, OyunHesabi.Yildiz(80, 95));
            Assert.AreEqual(3, OyunHesabi.Yildiz(64, 67), "Yoğun seviyede üç yıldız akıllı sistemin biraz altında");
            Assert.AreEqual(2, OyunHesabi.Yildiz(62, 67));
            Assert.AreEqual(1, OyunHesabi.Yildiz(60, 67));
            for (double akilli = 40; akilli <= 100; akilli += 0.5)
            {
                var (bir, iki, uc) = OyunHesabi.YildizEsikleri(akilli);
                Assert.That(bir < iki && iki < uc && uc <= OyunHesabi.UcYildiz, $"akıllı {akilli}");
            }
        }

        // Seviyeler kısa ve yavaş: gerçek süre 25–60 sn, trafik süre içinde başlar, araç seviyeleri ağır çekim
        [Test]
        public void Seviyeler_KisaVeYavas()
        {
            for (int i = 0; i < OyunHesabi.Seviyeler.Length; i++)
            {
                var s = OyunHesabi.Seviyeler[i];
                Assert.AreEqual(i + 1, s.No);
                double gercekSn = s.SureSn / s.ZamanCarpani;
                Assert.That(gercekSn >= 25 && gercekSn <= 60, $"{s.Ad}: {gercekSn:0} sn");
                foreach (var t in s.Trafik) Assert.Less(t.Zaman, s.SureSn, s.Ad);
                bool aracVar = System.Array.Exists(s.Trafik, t => t.HizKmh > 7);
                if (aracVar) Assert.LessOrEqual(s.ZamanCarpani, 1.0, $"{s.Ad} araç seviyesi hızlandırılmamalı");
                Assert.IsTrue(OyunIlerleme.Acik(s.No), "Bütün seviyeler açık");
            }
        }

        [Test]
        public void HepsiAcik60_HepsiKapali40_AkilliDahaIyi()
        {
            var (hepsiAcik, akilli) = Oyna(_ => new[] { 100, 100, 100, 100, 100 });
            Assert.AreEqual(100, hepsiAcik.GuvenlikPuani, 1e-9);
            Assert.AreEqual(0, hepsiAcik.TasarrufYuzde, 1e-9);
            Assert.AreEqual(60, hepsiAcik.Puan, 1e-9);

            var (hepsiKapali, _) = Oyna(_ => new int[5]);
            Assert.AreEqual(0, hepsiKapali.GuvenlikPuani, 1e-9);
            Assert.AreEqual(40, hepsiKapali.Puan, 1e-9);

            // Akıllı sistem kimseyi karanlıkta bırakmaz ve tasarruf eder
            Assert.AreEqual(0, akilli.KaranlikSn, 1e-9);
            Assert.Greater(akilli.Puan, 60);
            Debug.Log($"[OyunTestleri] Akıllı sistem: tasarruf %{akilli.TasarrufYuzde:0.0}, puan {akilli.Puan:0.0}");

            // Akıllı sistemi birebir kopyalayan oyuncu aynı puanı alır
            var (kopya, akilli2) = Oyna(s => s.Lamps);
            Assert.AreEqual(akilli2.Puan, kopya.Puan, 1e-9);
        }
    }
}
