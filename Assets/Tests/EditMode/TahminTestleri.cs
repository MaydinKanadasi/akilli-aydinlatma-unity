using System.Linq;
using NUnit.Framework;

namespace AkilliAydinlatma.Tests
{
    // "Tahmin Et!": soru bankasının tutarlılığı, sahneye dayalı soruların doğru şıkkının kontrol mantığıyla
    // uyuşması, soru seçimi ve puan.
    public class TahminTestleri
    {
        static TahminHesabi.Soru Bul(string kimlik) => TahminHesabi.Banka.Single(s => s.Kimlik == kimlik);

        [Test]
        public void Banka_HerSoruTutarli()
        {
            Assert.GreaterOrEqual(TahminHesabi.Banka.Length, TahminHesabi.SoruSayisi);
            Assert.AreEqual(TahminHesabi.Banka.Length, TahminHesabi.Banka.Select(s => s.Kimlik).Distinct().Count());
            foreach (var s in TahminHesabi.Banka)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Metin));
                Assert.IsFalse(string.IsNullOrWhiteSpace(s.Aciklama), s.Kimlik);
                Assert.That(s.Secenekler.Length >= 2 && s.Secenekler.Length <= 4, s.Kimlik);
                Assert.That(s.Dogru >= 0 && s.Dogru < s.Secenekler.Length, $"Doğru şık şıklarda yok: {s.Kimlik}");
                Assert.AreEqual(s.Secenekler.Length, s.Secenekler.Distinct().Count(), $"Aynı şık iki kez: {s.Kimlik}");
                Assert.That(s.Lamba >= 0 && s.Lamba <= KontrolMantigi.LampCount, s.Kimlik);
                CollectionAssert.AreEqual(TahminHesabi.Lambalari(s.Gece, s.Nesneler), s.Lambalar, s.Kimlik);
                // Çocuklara uygun: soruda sayı yalnızca lamba numarası olarak geçer
                Assert.IsFalse(s.Metin.Any(char.IsDigit) && s.Lamba == 0, $"Sayısal soru olmamalı: {s.Kimlik}");
            }
        }

        // Sahnedeki lambalar (cevaptan sonra yanan) doğru şıkkı gerçekten gösteriyor
        [Test]
        public void SahneCevabiGosteriyor()
        {
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0 }, Bul("gunduz").Lambalar, "Gündüz hepsi kapalı");
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 0, 0 }, Bul("bos-yol").Lambalar, "Boş yolda hepsi kapalı");

            var enParlak = Bul("en-parlak");
            int parlak = System.Array.IndexOf(enParlak.Lambalar, enParlak.Lambalar.Max()) + 1;
            Assert.AreEqual($"{parlak}. lamba", enParlak.Secenekler[enParlak.Dogru]);

            var onu = Bul("yaya-onu").Lambalar; // yaya 2. lambada: önündekiler kısık ama açık
            Assert.That(onu[2] > 0 && onu[2] < 100 && onu[3] > 0 && onu[3] < 100);

            Assert.AreEqual(0, Bul("geride-kalan").Lambalar[0], "Çok geride kalan söner");
            int arkasi = Bul("arkasindaki").Lambalar[1]; // araba 3. lambada, 2. hemen arkasında
            Assert.That(arkasi > 0 && arkasi < 100, "Hemen arkadaki kısık ama yanık");

            var hizli = Bul("hizli-araba").Lambalar; // araba 1. lambada: önündeki lambalar şimdiden tam
            Assert.AreEqual(100, hizli[1]);
            Assert.AreEqual(100, hizli[2]);
            int arabaTam = hizli.Skip(1).Count(y => y == 100);
            int yayaTam = TahminHesabi.Lambalari(true, new[] { new TahminHesabi.Nesne(5, 1) }).Skip(1).Count(y => y == 100);
            Assert.Greater(arabaTam, yayaTam, "Hızlı arabanın önünde daha çok lamba tam yanar");

            var yavas = Bul("yavas-nesne");
            Assert.AreEqual(ObjectType.Pedestrian, yavas.Nesneler[0].Durum.Type);
            Assert.AreEqual("Yaya", yavas.Secenekler[yavas.Dogru]);
            var hizliNesne = Bul("hizli-nesne");
            Assert.AreEqual(ObjectType.Car, hizliNesne.Nesneler[0].Durum.Type);
            Assert.AreEqual("Araba", hizliNesne.Secenekler[hizliNesne.Dogru]);

            Assert.Less(Bul("az-elektrik").Lambalar.Sum(), 500, "Akıllı sistem hepsi yanandan az harcar");
            // Yaya 1., araba 3. lambada: 2. lamba yayanın önü (%40) ve arabanın arkası (%20); büyüğü yanar
            Assert.AreEqual(40, Bul("yaya-araba").Lambalar[1]);
            Assert.AreEqual(100, Bul("karanlik").Lambalar[1], "Yayanın yanındaki lamba tam yanar");
        }

        [Test]
        public void SoruSecimi_VePuan()
        {
            var a = TahminHesabi.SorulariSec(42);
            Assert.AreEqual(TahminHesabi.SoruSayisi, a.Length);
            Assert.AreEqual(a.Length, a.Distinct().Count(), "Aynı soru iki kez");
            CollectionAssert.AreEqual(a, TahminHesabi.SorulariSec(42), "Aynı tohum aynı sıra");

            int n = TahminHesabi.SoruSayisi;
            Assert.AreEqual(100, TahminHesabi.Puan(n, n), "Hepsini bilen 100 alır");
            Assert.AreEqual(0, TahminHesabi.Puan(0, n));
            Assert.AreEqual(50, TahminHesabi.Puan(3, 6));
            Assert.AreEqual(83, TahminHesabi.Puan(5, 6));
            Assert.AreEqual(67, TahminHesabi.Puan(4, 6));
            for (int d = 1; d <= n; d++) Assert.Greater(TahminHesabi.Puan(d, n), TahminHesabi.Puan(d - 1, n), "Her doğru puanı artırır");
        }

        // Sonuç cümleleri ve puan tablosu tebrikleri "Eksik sesleri indir" listesinde: internetsiz sunumda da sesli
        [Test]
        public void SonucVeTebrikCumleleri_SesOnbellegiListesinde()
        {
            var liste = new System.Collections.Generic.HashSet<string>(GirisMenusu.TumSabitSesCumleleri());
            int n = TahminHesabi.SoruSayisi;
            for (int d = 0; d <= n; d++)
            {
                Assert.IsTrue(liste.Contains(TahminModu.SonucMetni(d, n, false)), $"{d} doğru, rekorsuz");
                Assert.IsTrue(liste.Contains(TahminModu.SonucMetni(d, n, true)), $"{d} doğru, yeni rekor");
            }
            for (int sira = 1; sira <= PuanTablosu.EnFazlaKayit; sira++)
                Assert.IsTrue(liste.Contains(PuanTablosu.TebrikMetni(sira)), $"{sira}. sıra tebriği");
            StringAssert.EndsWith("Yeni rekor!", TahminModu.SonucMetni(3, n, true));
        }
    }
}
