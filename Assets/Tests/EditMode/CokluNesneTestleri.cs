using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AkilliAydinlatma.Tests
{
    // Çoklu nesne (yalnızca Unity): her lamba nesnelerin istediği en yüksek seviyede yanar; tek nesnede web ile aynı.
    public class CokluNesneTestleri
    {
        [Test]
        public void TekNesnede_EskiHesaplaAyni()
        {
            foreach (bool gece in new[] { true, false })
                foreach (double hiz in new[] { 4.0, 5, 7, 8, 40, 50, 90, 130 })
                    for (double konum = -0.3; konum <= 6.0; konum += 0.17)
                    {
                        var o = new TrackedObject(KontrolMantigi.ClassifyBySpeed(hiz), hiz, konum);
                        var tek = KontrolMantigi.ComputeState(gece, o);
                        var coklu = KontrolMantigi.ComputeStateForAll(gece, new[] { o });
                        CollectionAssert.AreEqual(tek.Lamps, coklu.Lamps, $"gece={gece} hız={hiz} konum={konum}");
                        Assert.AreEqual(tek.PowerW, coklu.PowerW, 1e-9);
                        Assert.AreEqual(tek.NormalPowerW, coklu.NormalPowerW, 1e-9);
                    }
            CollectionAssert.AreEqual(new int[5], KontrolMantigi.ComputeStateForAll(true, new TrackedObject[0]).Lamps);
        }

        [Test]
        public void IkiNesne_HerLambaEnYuksekIstek()
        {
            // 50 km/s araç 1. lambada: 100 100 100 40 20 (önden 2 lamba); yaya 4. lambada: 0 0 20 100 40
            var arac = new TrackedObject(ObjectType.Car, 50, 1.0);
            var yaya = new TrackedObject(ObjectType.Pedestrian, 5, 4.0);
            var s = KontrolMantigi.ComputeStateForAll(true, new[] { arac, yaya });
            CollectionAssert.AreEqual(new[] { 100, 100, 100, 100, 40 }, s.Lamps);
            Assert.AreEqual(440, s.PowerW, 1e-9);
            Assert.AreEqual(2, s.Objects.Length);
            Assert.AreEqual(arac.Position, s.Object.Value.Position);
            // Gündüz yine hepsi kapalı (Kural 1)
            CollectionAssert.AreEqual(new int[5], KontrolMantigi.ComputeStateForAll(false, new[] { arac, yaya }).Lamps);
        }

        SimulasyonYoneticisi sim;

        [SetUp]
        public void Kur() => sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();

        [TearDown]
        public void Temizle() => Object.DestroyImmediate(sim.gameObject);

        [Test]
        public void Araclar_TakipMesafesineUyar_SollamaYok()
        {
            double takip = SimulasyonYoneticisi.AracTakipM / ControllerConfig.Default.LampSpacingM;
            sim.Spawn(30);           // yavaş araç önde
            sim.Advance(0.3);
            sim.Spawn(120);          // hızlı araç arkadan, giriş dolu: gerisinden başlar
            Assert.AreEqual(2, sim.NesneSayisi);
            Assert.AreEqual(120, sim.Nesne.Value.SpeedKmh, 1e-9, "Nesne en son gönderilendir");

            for (int i = 0; i < 2000 && sim.NesneSayisi == 2; i++)
            {
                var n = sim.Nesneler;
                Assert.GreaterOrEqual(n[0].Position - n[1].Position, takip - 1e-9, $"adım {i}: araçlar fazla yaklaştı");
                sim.Advance(0.05);
            }
        }

        [Test]
        public void Havuz_EnFazlaAltiArac_YayaAyriSayilir()
        {
            for (int i = 0; i < 6; i++) Assert.IsTrue(sim.Spawn(50));
            Assert.IsFalse(sim.Spawn(50), "7. araç gönderilmemeli");
            Assert.IsTrue(sim.Spawn(5), "Yaya ayrı havuzda");
            Assert.AreEqual(7, sim.NesneSayisi);

            sim.YoluTemizle();
            Assert.AreEqual(0, sim.NesneSayisi);
            Assert.IsNull(sim.Nesne);
        }

        [Test]
        public void ArayuzYazisi_CokluNesne()
        {
            var liste = new List<TrackedObject>
            {
                new TrackedObject(ObjectType.Car, 50, 3.2),
                new TrackedObject(ObjectType.Car, 40, 1.1),
                new TrackedObject(ObjectType.Pedestrian, 5, 2.0),
            };
            Assert.AreEqual("2 araç, 1 yaya · en önde: Araç · 50 km/s · konum 3,20", ArayuzPaneli.NesnelerYaz(liste));
        }
    }
}
