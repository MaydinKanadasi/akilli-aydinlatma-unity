using System.Collections.Generic;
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

        [Test]
        public void DiregiGecince_SonrakiLambaAciksa_ArkadakiniKismakKaranlikSayilmaz()
        {
            // Araç 2. lambayı geçip 3.'ye ilerliyor (konum 2,2): 3. lamba açıkken 2.'yi kısmak karanlık değil
            var arac = new TrackedObject(ObjectType.Car, 50, 2.2);
            var ucAcik = new[] { 20, 20, 100, 20, 20 };
            Assert.IsFalse(OyunHesabi.Karanlikta(arac, ucAcik));
            Assert.AreEqual((-1, false), OyunHesabi.UyariLambasi(arac, ucAcik, 2.5));

            // 3. lamba da kısıksa karanlık sayılır ama LUMA gerideki 2.'yi değil öndeki 3.'yü (index 2) ister
            var hepsiKisik = new[] { 20, 20, 20, 20, 20 };
            Assert.IsTrue(OyunHesabi.Karanlikta(arac, hepsiKisik));
            Assert.AreEqual((2, true), OyunHesabi.UyariLambasi(arac, hepsiKisik, 2.5));

            // Henüz 2. lambaya yaklaşırken (konum 1,8) 2. lamba kısıksa gerçekten 2.'yi (index 1) ister
            var yaklasan = new TrackedObject(ObjectType.Car, 50, 1.8);
            Assert.IsTrue(OyunHesabi.Karanlikta(yaklasan, ucAcik));
            Assert.AreEqual((1, false), OyunHesabi.UyariLambasi(yaklasan, ucAcik, 2.0));

            // Tek lamba (yaya): 2.'yi geçip (konum 2,1) ışığı 3.'ye taşıyınca karanlıkta kalmaz
            var yaya = new TrackedObject(ObjectType.Pedestrian, 6, 2.1);
            Assert.IsFalse(OyunHesabi.Karanlikta(yaya, ucAcik));

            // 5. lambayı geçip yoldan çıkarken (konum 5,2) 5. lambayı kısmak karanlık sayılmaz
            var cikan = new TrackedObject(ObjectType.Car, 50, 5.2);
            Assert.IsFalse(OyunHesabi.Karanlikta(cikan, hepsiKisik));
        }

        const double TestSureSn = 60;
        static readonly (double Zaman, double HizKmh)[] TestTrafik =
        {
            (1, 45), (5, 60), (9, 5), (13, 40), (18, 50), (22, 70),
            (27, 35), (32, 55), (36, 4.5), (40, 65), (45, 45), (50, 90),
        };

        // Test trafiğini 60 sn oynatır; her adımda verilen strateji lambaları belirler
        static (OyunHesabi.Sonuc oyuncu, OyunHesabi.Sonuc akilli) Oyna(System.Func<SystemState, int[]> strateji)
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                var oyuncu = new OyunHesabi.Sonuc();
                var akilli = new OyunHesabi.Sonuc();
                int sira = 0;
                const double dt = 0.05;
                for (double t = 0; t < TestSureSn; t += dt)
                {
                    while (sira < TestTrafik.Length && TestTrafik[sira].Zaman <= t
                           && sim.Spawn(TestTrafik[sira].HizKmh)) sira++;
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

        // Bir seviyenin trafiğini simülasyon saniyesiyle oynatır; strateji o anki nesnelere göre lambaları verir.
        // Oyuncunun harcadığı enerjiyi (Wh) döndürür.
        static double SeviyeEnerjisi(OyunHesabi.Seviye s, System.Func<IReadOnlyList<TrackedObject>, int[]> strateji)
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                var oyuncu = new OyunHesabi.Sonuc();
                int sira = 0;
                const double dt = 0.05;
                for (double t = 0; t < s.SureSn; t += dt)
                {
                    while (sira < s.Trafik.Length && s.Trafik[sira].Zaman <= t && sim.Spawn(s.Trafik[sira].HizKmh)) sira++;
                    var n = sim.Nesneler;
                    var lambalar = strateji(n);
                    oyuncu.Ekle(dt, OyunHesabi.YoldakiNesne(n), OyunHesabi.KaranliktakiNesne(n, lambalar), OyunHesabi.Guc(lambalar), sim.State.NormalPowerW);
                    sim.Advance(dt);
                }
                return oyuncu.EnerjiWh;
            }
            finally { Object.DestroyImmediate(sim.gameObject); }
        }

        // Kimseyi karanlıkta bırakmadan yalnızca gereken lambaları yakan (aç/kapa) oyuncu
        static int[] GerekenLambalar(IReadOnlyList<TrackedObject> nesneler)
        {
            var l = new int[KontrolMantigi.LampCount];
            for (int k = 0; k < l.Length; k++) l[k] = OyunHesabi.KisikYuzde; // oyuncunun lambaları hiç sönmez
            foreach (var o in nesneler)
            {
                if (!OyunHesabi.Yolda(o.Position)) continue;
                int i = OyunHesabi.IlgiliLamba(o.Position);
                l[i] = 100;
                if (o.Type == ObjectType.Car && i + 1 < l.Length) l[i + 1] = 100;
            }
            return l;
        }

        // "Pil bitmeden": dikkatli oyuncu pili yetiştirir, hepsini yakan bitirir
        [Test]
        public void Pil_DikkatliyeYeter_HepsiniYakanaYetmez()
        {
            var s = System.Array.Find(OyunHesabi.Seviyeler, x => x.PilWh > 0);
            Assert.IsNotNull(s, "Pil seviyesi var");
            double dikkatli = SeviyeEnerjisi(s, GerekenLambalar);
            double hepsi = SeviyeEnerjisi(s, _ => new[] { 100, 100, 100, 100, 100 });
            Debug.Log($"[OyunTestleri] Pil {s.PilWh} Wh; dikkatli oyuncu {dikkatli:0.00} Wh, hepsi açık {hepsi:0.00} Wh");
            Assert.Less(dikkatli * 1.15, s.PilWh, "Dikkatli oyuncuya biraz pay kalmalı");
            Assert.Greater(hepsi, s.PilWh * 1.2, "Hepsini yakan pili bitirmeli");
        }

        [Test]
        public void PilSeviyesi_TumNesnelerSureIcindeYoluBitirir()
        {
            var s = System.Array.Find(OyunHesabi.Seviyeler, x => x.PilWh > 0);
            Assert.IsNotNull(s);
            double yolM = KontrolMantigi.ExitPosition * ControllerConfig.Default.LampSpacingM;
            foreach (var t in s.Trafik)
            {
                double gecisSn = yolM / (t.HizKmh / 3.6);
                Assert.LessOrEqual(t.Zaman + gecisSn, s.SureSn, $"t={t.Zaman} ({t.HizKmh} km/s) süre içinde yolu bitirmeli");
            }
        }

        [Test]
        public void UcOzgunGorev()
        {
            Assert.AreEqual(3, OyunHesabi.Seviyeler.Length);
            var tek = System.Array.Find(OyunHesabi.Seviyeler, x => x.TekLamba);
            Assert.IsNotNull(tek, "Eve dönüş (tek lamba) görevi var");
            // Tek lambayla da kimse karanlıkta kalmamalı: görevde yalnızca yaya var (araç iki lamba ister)
            foreach (var t in tek.Trafik) Assert.LessOrEqual(t.HizKmh, 7, "Tek lamba görevinde araç olmamalı");
            foreach (var s in OyunHesabi.Seviyeler) Assert.IsFalse(string.IsNullOrWhiteSpace(s.Ozet), s.Ad);
        }

        [Test]
        public void LumaOrtakSeviyesi()
        {
            var s = System.Array.Find(OyunHesabi.Seviyeler, x => x.LumaLambaSayisi > 0);
            Assert.IsNotNull(s);
            Assert.That(s.LumaLambaSayisi > 0 && s.LumaLambaSayisi < KontrolMantigi.LampCount, "Oyuncuya da lamba kalmalı");
        }

        [Test]
        public void HepsiAcik60_HepsiKapali40_AkilliDahaIyi()
        {
            var (hepsiAcik, akilli) = Oyna(_ => new[] { 100, 100, 100, 100, 100 });
            Assert.AreEqual(100, hepsiAcik.GuvenlikPuani, 1e-9);
            Assert.AreEqual(0, hepsiAcik.TasarrufYuzde, 1e-9);
            Assert.AreEqual(60, hepsiAcik.Puan, 1e-9);

            // Hepsi kısık: lambaların aydınlattığı bölgedeki herkes karanlıkta (güvenlik yalnızca o bölgede ölçülür)
            var k = OyunHesabi.KisikYuzde;
            var (hepsiKisik, _) = Oyna(_ => new[] { k, k, k, k, k });
            Assert.Less(hepsiKisik.GuvenlikPuani, 30);
            Assert.AreEqual(100 - k, hepsiKisik.TasarrufYuzde, 1e-6);
            Assert.Less(hepsiKisik.Puan, 60, "Hepsini kısık bırakmak hepsini yakmaktan kötü");

            // Akıllı sistem kimseyi karanlıkta bırakmaz ve tasarruf eder
            Assert.AreEqual(0, akilli.KaranlikSn, 1e-9);
            Assert.Greater(akilli.Puan, 60);
            Debug.Log($"[OyunTestleri] Akıllı sistem: tasarruf %{akilli.TasarrufYuzde:0.0}, puan {akilli.Puan:0.0}");

            // Akıllı sistemi birebir kopyalayan oyuncu aynı puanı alır
            var (kopya, akilli2) = Oyna(s => s.Lamps);
            Assert.AreEqual(akilli2.Puan, kopya.Puan, 1e-9);
        }

        [Test]
        public void OyunEfektleri_NotalarUret_GecerliVeKirpmasiz()
        {
            float[] veri = OyunEfektleri.NotalarUret(0.22f, (523.25f, 0.08f), (783.99f, 0.12f));
            Assert.Greater(veri.Length, 1000);
            float maks = 0f;
            foreach (float v in veri)
            {
                Assert.That(v >= -1f && v <= 1f, "Ses örneği [-1, 1] aralığında olmalı");
                maks = Mathf.Max(maks, Mathf.Abs(v));
            }
            Assert.Greater(maks, 0.05f, "Efekt sessiz olmamalı");
            Assert.Less(Mathf.Abs(veri[0]), 1e-4f, "Başlangıçta çıtlama olmamalı");
        }
    }
}
