using System.Collections.Generic;
using NUnit.Framework;

namespace AkilliAydinlatma.Tests
{
    // Puan tablosu: sıralama, eşit puan, 10 kayıt sınırı, tabloya girme ve ad temizleme (PlayerPrefs'e dokunmaz).
    public class PuanTablosuTestleri
    {
        static PuanTablosu.Kayit K(string ad, int puan) => new PuanTablosu.Kayit { ad = ad, puan = puan };

        [Test]
        public void Ekle_SiralarVeKirpar()
        {
            var l = new List<PuanTablosu.Kayit>();
            Assert.AreEqual(1, PuanTablosu.Ekle(l, K("A", 50)));
            Assert.AreEqual(1, PuanTablosu.Ekle(l, K("B", 80)));
            Assert.AreEqual(3, PuanTablosu.Ekle(l, K("C", 50)), "Eşit puanda önce yazılan üstte kalır");
            CollectionAssert.AreEqual(new[] { "B", "A", "C" }, l.ConvertAll(k => k.ad));

            for (int i = 0; i < 10; i++) PuanTablosu.Ekle(l, K($"x{i}", 60));
            Assert.AreEqual(PuanTablosu.EnFazlaKayit, l.Count);
            Assert.AreEqual(80, l[0].puan);
            Assert.AreEqual(60, l[l.Count - 1].puan, "50 puanlılar tablodan düştü");

            Assert.IsFalse(PuanTablosu.Girer(l, 60), "Dolu tabloya sonuncuya eşit puan girmez");
            Assert.AreEqual(0, PuanTablosu.Ekle(l, K("D", 60)));
            Assert.IsTrue(PuanTablosu.Girer(l, 61));
            Assert.AreEqual(2, PuanTablosu.Ekle(l, K("E", 61)));
            Assert.AreEqual(PuanTablosu.EnFazlaKayit, l.Count);
            Assert.IsTrue(PuanTablosu.Girer(new List<PuanTablosu.Kayit>(), 0), "Boş tabloya her puan girer");
        }

        [Test]
        public void AdiTemizle()
        {
            Assert.AreEqual("Oyuncu", PuanTablosu.AdiTemizle("   "));
            Assert.AreEqual("Oyuncu", PuanTablosu.AdiTemizle(null));
            Assert.AreEqual("Ayşe", PuanTablosu.AdiTemizle("  Ayşe "));
            Assert.AreEqual(PuanTablosu.AdUzunlugu, PuanTablosu.AdiTemizle(new string('a', 40)).Length);
        }
    }
}
