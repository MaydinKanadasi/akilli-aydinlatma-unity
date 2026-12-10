using NUnit.Framework;
using UnityEngine;

namespace AkilliAydinlatma.Tests
{
    // "Bütün gece" modu: trafik planı, saat metni, özet hesabı ve tam bir gecenin enerji toplamı.
    public class GeceTestleri
    {
        [Test]
        public void TrafikPlani_SaatlikSayilar_Sirali_Tekrarlanabilir()
        {
            var plan = GeceHesabi.TrafikPlani();
            var arac = new int[GeceHesabi.SaatSayisi];
            var yaya = new int[GeceHesabi.SaatSayisi];
            for (int i = 0; i < plan.Count; i++)
            {
                if (i > 0) Assert.GreaterOrEqual(plan[i].ZamanSn, plan[i - 1].ZamanSn, "sıralı olmalı");
                int h = (int)(plan[i].ZamanSn / 3600);
                if (KontrolMantigi.ClassifyBySpeed(plan[i].HizKmh) == ObjectType.Car) arac[h]++; else yaya[h]++;
            }
            CollectionAssert.AreEqual(GeceHesabi.AracSaatlik, arac);
            CollectionAssert.AreEqual(GeceHesabi.YayaSaatlik, yaya);

            var tekrar = GeceHesabi.TrafikPlani();
            Assert.AreEqual(plan.Count, tekrar.Count);
            Assert.AreEqual(plan[17].ZamanSn, tekrar[17].ZamanSn, "aynı tohum aynı gece");
        }

        [Test]
        public void Saat_YirmiIkidenBaslar()
        {
            Assert.AreEqual("22:00", GeceHesabi.Saat(0));
            Assert.AreEqual("00:01", GeceHesabi.Saat(2 * 3600 + 90));
            Assert.AreEqual("05:59", GeceHesabi.Saat(GeceHesabi.GeceSuresiSn - 1));
        }

        [Test]
        public void Ozet_Hesaplari()
        {
            var o = new GeceHesabi.Ozet(normalWh: 4000, akilliWh: 1000, lambaSayisi: 5);
            Assert.AreEqual(3, o.TasarrufKWh, 1e-9);
            Assert.AreEqual(75, o.TasarrufYuzde, 1e-9);
            Assert.AreEqual(3 * GeceHesabi.TLkWh, o.TasarrufTL, 1e-9);
            Assert.AreEqual(3 * GeceHesabi.KgCO2kWh, o.TasarrufKgCO2, 1e-9);
            Assert.AreEqual(3 * 365, o.YillikKWh, 1e-9);
            Assert.AreEqual(3 * 365 * 200, o.SehirYillikKWh, 1e-6); // 1000 / 5 lamba = 200 kat
        }

        [Test]
        public void TamGece_NormalSistem4kWh_AkilliDahaAz()
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                var plan = GeceHesabi.TrafikPlani();
                int sira = 0;
                double t0 = sim.SimTimeSec;
                while (sim.SimTimeSec - t0 < GeceHesabi.GeceSuresiSn - 1e-6)
                {
                    double gecen = sim.SimTimeSec - t0;
                    while (sira < plan.Count && plan[sira].ZamanSn <= gecen && sim.Spawn(plan[sira].HizKmh)) sira++;
                    sim.Advance(System.Math.Min(1.0, GeceHesabi.GeceSuresiSn - gecen));
                }
                Assert.AreEqual(4000, sim.NormalWh, 1e-6, "Normal sistem 8 saat × 500 W");
                double tasarruf = (1 - sim.SmartWh / sim.NormalWh) * 100;
                Assert.Greater(tasarruf, 50, "Akıllı sistem gece boyunca belirgin tasarruf etmeli");
                Assert.Less(tasarruf, 100);
                Assert.Greater(sira, plan.Count * 0.95, "Varışların neredeyse hepsi yola girmeli");
                Debug.Log($"[GeceTestleri] Tam gece: akıllı {sim.SmartWh:0} Wh, normal {sim.NormalWh:0} Wh, tasarruf %{tasarruf:0.0}");
            }
            finally { Object.DestroyImmediate(sim.gameObject); }
        }
    }
}
