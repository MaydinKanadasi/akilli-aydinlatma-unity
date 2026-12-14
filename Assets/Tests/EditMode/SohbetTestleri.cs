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

        // LUMA "Otoyol senaryosunu başlat" deyince: enerji ve süre sıfırlanır, senaryonun çarpanı, gece, yol boş
        [Test]
        public void EylemleriUygula_SenaryoBaslatir()
        {
            var go = new GameObject("TestSim");
            var sim = go.AddComponent<SimulasyonYoneticisi>();
            var kontrol = go.AddComponent<SenaryoKontrol>();
            try
            {
                sim.SetNight(false);
                sim.Spawn(50);
                sim.Advance(5);
                sim.SetPaused(true);
                var c = SohbetIstemcisi.CevabiCoz(
                    "{\"reply\":\"\",\"actions\":[{\"name\":\"start_scenario\",\"args\":{\"id\":\"otoyol\"}}," +
                    "{\"name\":\"start_scenario\",\"args\":{\"id\":\"yok\"}}]}");
                var etiketler = SohbetIstemcisi.EylemleriUygula(c.actions, sim);
                CollectionAssert.AreEqual(new[] { "Senaryo başladı: Otoyol" }, etiketler, "Bilinmeyen senaryo yok sayılır");
                Assert.AreSame(Senaryolar.Otoyol, kontrol.Oynatici.Aktif);
                Assert.IsTrue(sim.IsNight);
                Assert.IsFalse(sim.Paused);
                Assert.AreEqual(Senaryolar.Otoyol.VarsayilanCarpan, sim.TimeScale);
                Assert.AreEqual(0, sim.NesneSayisi);
                Assert.AreEqual(0, sim.SmartWh, 1e-12);
                Assert.AreEqual(0, sim.NormalWh, 1e-12);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void IstekGovdesi_BaglamVeSenaryoSonuclari()
        {
            var mesajlar = new List<SohbetMesaji> { new SohbetMesaji(SohbetRolu.Kullanici, "Otoyolda neden az tasarruf var?") };
            var b = new SohbetBaglami
            {
                Mod = "senaryo", AktifSenaryo = Senaryolar.Otoyol, Gonderilen = 3, SenaryoGecenSn = 12.5,
                Sonuclar = new[] { new SenaryoSonucu("otoyol", "Otoyol", 10, 0, 1, 60, 3.5, 4.2, 90, 130) },
            };
            string g = SohbetIstemcisi.IstekGovdesi(mesajlar, BosGece, 0, 0, 0, 1, false, b);
            StringAssert.Contains("\"paused\":false},\"context\":{\"mode\":\"senaryo\",\"scenario\":{\"id\":\"otoyol\",\"name\":\"Otoyol\",\"sent\":3,\"total\":" +
                                  Senaryolar.Otoyol.Adimlar.Length + ",\"elapsedSec\":12.5}", g);
            StringAssert.EndsWith("\"scenarioResults\":[{\"id\":\"otoyol\",\"name\":\"Otoyol\",\"cars\":10,\"pedestrians\":0," +
                                  "\"carSpeedMinKmh\":90,\"carSpeedMaxKmh\":130,\"durationSec\":60,\"timeScale\":1,\"smartWh\":3.5,\"normalWh\":4.2}]}}", g);
            // Bağlamsız gövde eskisi gibi (web sözleşmesi değişmez)
            StringAssert.EndsWith("\"paused\":false}}", SohbetIstemcisi.IstekGovdesi(mesajlar, BosGece, 0, 0, 0, 1, false));
        }

        // Senaryo sonuçları kodla, sabit adımla hesaplanır: iki kez hesaplanınca birebir aynı; canlı oynatma ölçümüyle uyumlu
        [Test]
        public void SenaryoSonuclari_SabitVeOlcumleUyumlu()
        {
            var a = SenaryoHesabi.Hesapla(Senaryolar.Otoyol);
            var b = SenaryoHesabi.Hesapla(Senaryolar.Otoyol);
            Assert.AreEqual(a.AkilliWh, b.AkilliWh, 0, "Aynı senaryo aynı sonuç");
            Assert.AreEqual(a.NormalWh, b.NormalWh, 0);
            // 14 Aralık ölçümü (30/60/120 FPS ve düzensiz): Gece yarısı %63,4, Okul çıkışı %52,8, Otoyol %16,7
            Assert.AreEqual(16.7, a.TasarrufYuzde, 0.1);
            Assert.AreEqual(63.4, SenaryoHesabi.Hesapla(Senaryolar.GeceYarisi).TasarrufYuzde, 0.1);
            Assert.AreEqual(52.8, SenaryoHesabi.Hesapla(Senaryolar.OkulCikisi).TasarrufYuzde, 0.1);
            Assert.AreEqual(10, a.Arac);
            Assert.GreaterOrEqual(a.AracHizMin, 90);
            Assert.LessOrEqual(a.AracHizMax, 130);

            var hepsi = SenaryoHesabi.Hepsi();
            Assert.AreEqual(Senaryolar.Hepsi.Count + 1, hepsi.Count, "3 senaryo + Bütün gece");
            var gece = hepsi[hepsi.Count - 1];
            Assert.AreEqual(SenaryoHesabi.ButunGeceKimlik, gece.Kimlik);
            Assert.AreEqual(4000, gece.NormalWh, 1e-6, "Normal sistem 8 saat × 500 W");
            Debug.Log($"[SohbetTestleri] Senaryo sonuçları: " + string.Join(" | ", System.Linq.Enumerable.Select(hepsi,
                r => $"{r.Ad}: {r.Arac} araç {r.Yaya} yaya, {r.SureSn:0} sn, akıllı {r.AkilliWh:0.000} / normal {r.NormalWh:0.000} Wh, %{r.TasarrufYuzde:0.0}")));
        }
    }
}
