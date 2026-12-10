using NUnit.Framework;
using UnityEngine;

namespace AkilliAydinlatma.Tests
{
    // Hazır senaryolar: nesneler zamanı gelince yola girer (çoklu nesne), hepsi geçince senaryo biter.
    public class SenaryoTestleri
    {
        SimulasyonYoneticisi sim;

        [SetUp]
        public void Kur() => sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();

        [TearDown]
        public void Temizle() => Object.DestroyImmediate(sim.gameObject);

        [Test]
        public void OkulCikisi_AyniAndaBirdenCokNesneVeBiter()
        {
            sim.SetNight(false);
            sim.Spawn(50); // senaryo başlarken yol temizlenmeli
            var o = new SenaryoOynatici();
            int bitti = 0, enFazla = 0;
            o.Bitti += _ => bitti++;
            o.Baslat(Senaryolar.OkulCikisi, sim);
            Assert.IsTrue(sim.IsNight, "Senaryo geceye geçirmeli");
            Assert.AreEqual(0, sim.NesneSayisi, "Senaryo yolu boşaltmalı");

            for (int adim = 0; adim < 100000 && bitti == 0; adim++)
            {
                o.Ilerle(sim);
                enFazla = Mathf.Max(enFazla, sim.NesneSayisi);
                sim.Advance(0.05);
            }
            Assert.AreEqual(1, bitti);
            Assert.AreEqual(Senaryolar.OkulCikisi.Adimlar.Length, o.Gonderilen);
            Assert.GreaterOrEqual(enFazla, 3, "Okul çıkışında aynı anda en az 3 nesne olmalı");
            Assert.IsNull(o.Aktif);
            Assert.IsNull(o.Durum);
        }

        [Test]
        public void NesnelerZamanindaGelir_DurduruncaGelmez()
        {
            var o = new SenaryoOynatici();
            o.Baslat(Senaryolar.GeceYarisi, sim); // 2. sn yaya, 45. sn araç
            o.Ilerle(sim);
            Assert.AreEqual(0, sim.NesneSayisi);
            sim.Advance(2.05);
            o.Ilerle(sim);
            Assert.AreEqual(ObjectType.Pedestrian, sim.Nesne.Value.Type);
            Assert.AreEqual("Gece yarısı 1/5", o.Durum);

            o.Durdur();
            sim.Advance(50);
            o.Ilerle(sim);
            Assert.AreEqual(1, sim.NesneSayisi, "Durdurulunca yeni nesne gelmemeli");
        }

        [Test]
        public void ButunSenaryolar_GecerliVeSirali()
        {
            Assert.AreEqual(3, Senaryolar.Hepsi.Count);
            foreach (var s in Senaryolar.Hepsi)
            {
                Assert.AreSame(s, Senaryolar.Bul(s.Kimlik));
                Assert.That(s.VarsayilanCarpan == 1 || s.VarsayilanCarpan == 2, $"{s.Ad}: sunuma uygun başlangıç hızı");
                for (int i = 1; i < s.Adimlar.Length; i++)
                    Assert.GreaterOrEqual(s.Adimlar[i].Zaman, s.Adimlar[i - 1].Zaman, $"{s.Ad}: zamanlar sıralı olmalı");
            }
            Assert.IsNull(Senaryolar.Bul("yok"));
        }
    }
}
