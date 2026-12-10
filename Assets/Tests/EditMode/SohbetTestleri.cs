using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AkilliAydinlatma.Tests
{
    // LUMA sohbet istemcisi: istek gövdesi /api/chat sözleşmesine uyuyor mu, cevap ve komutlar doğru işleniyor mu
    // (ağa çıkmadan; canlı sunucu kullanıcı denemesiyle doğrulanır).
    public class SohbetTestleri
    {
        static readonly SystemState BosGece = KontrolMantigi.ComputeState(true, null);

        [Test]
        public void IstekGovdesi_YoldaNesneYokken_ObjectNull()
        {
            var mesajlar = new List<SohbetMesaji> { new SohbetMesaji(SohbetRolu.Kullanici, "Gece yap") };
            string g = SohbetIstemcisi.IstekGovdesi(mesajlar, BosGece, 1.5, 10, 72, 5, false);
            StringAssert.StartsWith("{\"messages\":[{\"role\":\"user\",\"content\":\"Gece yap\"}],\"state\":{", g);
            StringAssert.Contains("\"source\":\"unity\",\"isNight\":true,\"object\":null,\"objects\":[],\"lamps\":[0,0,0,0,0]", g);
            StringAssert.Contains("\"powerW\":0,\"normalPowerW\":500,\"smartWh\":1.5,\"normalWh\":10,\"simTimeSec\":72", g);
            StringAssert.EndsWith("\"timeScale\":5,\"paused\":false}}", g);
        }

        [Test]
        public void IstekGovdesi_AracVeTurkceMetin()
        {
            // Dokümandaki örnek: gece, 40 km/s araç, konum 2,3 → lambalar 20 100 100 100 40
            var s = KontrolMantigi.ComputeState(true, new TrackedObject(ObjectType.Car, 40, 2.3));
            var mesajlar = new List<SohbetMesaji>
            {
                new SohbetMesaji(SohbetRolu.Kullanici, "Işığı \"kıs\"\nlütfen \\ ğüşİöç"),
            };
            string g = SohbetIstemcisi.IstekGovdesi(mesajlar, s, 0, 0, 0, 1, true);
            StringAssert.Contains("\"content\":\"Işığı \\\"kıs\\\"\\nlütfen \\\\ ğüşİöç\"", g);
            StringAssert.Contains("\"object\":{\"type\":\"car\",\"speedKmh\":40,\"position\":2.3}," +
                                  "\"objects\":[{\"type\":\"car\",\"speedKmh\":40,\"position\":2.3}]", g);
            StringAssert.Contains("\"lamps\":[20,100,100,100,40],\"powerW\":360", g);
        }

        [Test]
        public void IstekGovdesi_SonOnMesaj()
        {
            var mesajlar = new List<SohbetMesaji>();
            for (int i = 0; i < 13; i++)
                mesajlar.Add(new SohbetMesaji(i % 2 == 0 ? SohbetRolu.Kullanici : SohbetRolu.Asistan, $"m{i}"));
            string g = SohbetIstemcisi.IstekGovdesi(mesajlar, BosGece, 0, 0, 0, 5, false);
            StringAssert.DoesNotContain("\"m2\"", g);
            StringAssert.Contains("{\"role\":\"assistant\",\"content\":\"m3\"}", g);
            StringAssert.Contains("{\"role\":\"user\",\"content\":\"m12\"}]", g);
        }

        [Test]
        public void CevabiCoz_KomutlarVeHata()
        {
            var c = SohbetIstemcisi.CevabiCoz(
                "{\"reply\":\"Gece yaptım ve araç gönderdim.\",\"actions\":[{\"name\":\"set_night\",\"args\":{\"isNight\":true}}," +
                "{\"name\":\"spawn_object\",\"args\":{\"speedKmh\":70}}],\"model\":\"openai/gpt-oss-120b\"}");
            Assert.AreEqual("Gece yaptım ve araç gönderdim.", c.reply);
            Assert.AreEqual(2, c.actions.Length);
            Assert.AreEqual("spawn_object", c.actions[1].name);
            Assert.AreEqual(70, c.actions[1].args.speedKmh, 1e-9);

            var h = SohbetIstemcisi.CevabiCoz("{\"error\":\"Çok fazla istek.\"}");
            Assert.AreEqual("Çok fazla istek.", h.error);
            Assert.AreEqual(0, h.actions.Length);

            Assert.IsNull(SohbetIstemcisi.CevabiCoz("<html>502</html>"));
            Assert.IsNull(SohbetIstemcisi.CevabiCoz(""));
        }

        [Test]
        public void EylemleriUygula_SimulasyonaUygular()
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                var c = SohbetIstemcisi.CevabiCoz(
                    "{\"reply\":\"\",\"actions\":[{\"name\":\"set_night\",\"args\":{\"isNight\":false}}," +
                    "{\"name\":\"set_time_scale\",\"args\":{\"scale\":10}},{\"name\":\"bilinmeyen\",\"args\":{}}," +
                    "{\"name\":\"spawn_object\",\"args\":{\"speedKmh\":70}}]}");
                var etiketler = SohbetIstemcisi.EylemleriUygula(c.actions, sim);
                Assert.IsFalse(sim.IsNight);
                Assert.AreEqual(10, sim.TimeScale);
                Assert.AreEqual(ObjectType.Car, sim.Nesne.Value.Type);
                Assert.AreEqual(70, sim.Nesne.Value.SpeedKmh, 1e-9);
                CollectionAssert.AreEqual(
                    new[] { "Gündüz yapıldı", "Zaman çarpanı 10x", "Araç gönderildi (70 km/s)" }, etiketler);
            }
            finally { Object.DestroyImmediate(sim.gameObject); }
        }

        [Test]
        public void EylemleriUygula_HavuzDoluysaGonderildiYazmaz()
        {
            var sim = new GameObject("TestSim").AddComponent<SimulasyonYoneticisi>();
            try
            {
                for (int i = 0; i < 6; i++) Assert.IsTrue(sim.Spawn(50));
                var c = SohbetIstemcisi.CevabiCoz("{\"reply\":\"Tamam.\",\"actions\":[{\"name\":\"spawn_object\",\"args\":{\"speedKmh\":70}}]}");
                var etiketler = SohbetIstemcisi.EylemleriUygula(c.actions, sim, out bool nesneGonderildi);
                Assert.IsFalse(nesneGonderildi);
                Assert.AreEqual(0, etiketler.Count);
                Assert.AreEqual(6, sim.NesneSayisi);
            }
            finally { Object.DestroyImmediate(sim.gameObject); }
        }
    }
}
