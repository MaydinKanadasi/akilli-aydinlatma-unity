using System.Linq;
using NUnit.Framework;

namespace AkilliAydinlatma.Tests
{
    // LUMA'nın ses motoruna (ElevenLabs) giden Türkçe okunuş dönüştürücüsü: rakam, sıra sayısı,
    // ondalık, yüzde ve birimler Türkçe kelimeye çevrilir; gerçek oyun/senaryo cümlelerinde rakam kalmaz.
    public class TurkceOkunusTestleri
    {
        [Test]
        public void Sayilar_TurkceYaziya()
        {
            Assert.AreEqual("sıfır", TurkceOkunus.SayiYaziya(0));
            Assert.AreEqual("bir", TurkceOkunus.SayiYaziya(1));
            Assert.AreEqual("on beş", TurkceOkunus.SayiYaziya(15));
            Assert.AreEqual("yüz", TurkceOkunus.SayiYaziya(100));
            Assert.AreEqual("yüz beş", TurkceOkunus.SayiYaziya(105));
            Assert.AreEqual("üç yüz altmış", TurkceOkunus.SayiYaziya(360));
            Assert.AreEqual("bin", TurkceOkunus.SayiYaziya(1000));
            Assert.AreEqual("bin iki yüz elli", TurkceOkunus.SayiYaziya(1250));
            Assert.AreEqual("iki bin yirmi altı", TurkceOkunus.SayiYaziya(2026));
            Assert.AreEqual("bir milyon", TurkceOkunus.SayiYaziya(1000000));
        }

        [Test]
        public void SiraSayilari_VeCumleSonuNokta()
        {
            Assert.AreEqual("birinci", TurkceOkunus.SiraSayisiYaziya(1));
            Assert.AreEqual("ikinci", TurkceOkunus.SiraSayisiYaziya(2));
            Assert.AreEqual("üçüncü", TurkceOkunus.SiraSayisiYaziya(3));
            Assert.AreEqual("dördüncü", TurkceOkunus.SiraSayisiYaziya(4));
            Assert.AreEqual("beşinci", TurkceOkunus.SiraSayisiYaziya(5));
            Assert.AreEqual("on dördüncü", TurkceOkunus.SiraSayisiYaziya(14));
            Assert.AreEqual("yirminci", TurkceOkunus.SiraSayisiYaziya(20));

            Assert.AreEqual("İkinci lambayı tam yakın, orada biri var!",
                TurkceOkunus.Cevir("2. lambayı tam yakın, orada biri var!"));
            Assert.AreEqual("Araç geliyor, üçüncü lambayı da yakın; sürücü önünü görmeli.",
                TurkceOkunus.Cevir("Araç geliyor, 3. lambayı da yakın; sürücü önünü görmeli."));
            Assert.AreEqual("Tebrikler! Puan tablosunda birinci sıradasınız.",
                TurkceOkunus.Cevir("Tebrikler! Puan tablosunda 1. sıradasınız."));
            // Cümle sonundaki nokta sıra sayısı sayılmaz ("beşinci" değil "beş.")
            Assert.AreEqual("Doğru sayınız beş. Harika!",
                TurkceOkunus.Cevir("Doğru sayınız 5. Harika!"));
        }

        [Test]
        public void Ondalik_Yuzde_VeBirimler()
        {
            Assert.AreEqual("sıfır virgül altmış iki", TurkceOkunus.OndalikYaziya("0", "62"));
            Assert.AreEqual("sıfır virgül sıfır beş", TurkceOkunus.OndalikYaziya("0", "05"));
            Assert.AreEqual("dört", TurkceOkunus.OndalikYaziya("4", "00"));
            Assert.AreEqual("seksen dört virgül beş", TurkceOkunus.OndalikYaziya("84", "5"));

            Assert.AreEqual("Yüzde seksen dört virgül beş tasarruf",
                TurkceOkunus.Cevir("%84,5 tasarruf"));
            Assert.AreEqual("Saatte elli beş kilometre hızla araç gönderdim.",
                TurkceOkunus.Cevir("Saatte 55 km/s hızla araç gönderdim."));
            Assert.AreEqual("Saatte yetmiş kilometre hızla gidiyor.",
                TurkceOkunus.Cevir("70 km/s hızla gidiyor."));
            Assert.AreEqual("Saatte doksan ile yüz otuz kilometre arası",
                TurkceOkunus.Cevir("90–130 km/s arası"));
            Assert.AreEqual("Güç üç yüz altmış vat, on iki virgül beş vatsaat, on kat",
                TurkceOkunus.Cevir("Güç 360 W, 12,5 Wh, 10x"));
            Assert.AreEqual("Bir gecelik özet: akıllı sistem sıfır virgül altmış iki kilovatsaat, normal sistem dört kilovatsaat harcadı.",
                TurkceOkunus.Cevir("Bir gecelik özet: akıllı sistem 0,62 kilovatsaat, normal sistem 4,00 kilovatsaat harcadı."));
            Assert.AreEqual("e se pe otuz iki ile pe ve me kontrolü ve karbondioksit tasarrufu",
                TurkceOkunus.Cevir("ESP32 ile PWM kontrolü ve CO2 tasarrufu"));
        }

        [Test]
        public void TumTahminSorulari_CevrilinceRakamKalmaz()
        {
            foreach (var s in TahminHesabi.Banka)
            {
                string m = TurkceOkunus.Cevir(s.Metin);
                string a = TurkceOkunus.Cevir(s.Aciklama);
                Assert.IsFalse(m.Any(char.IsDigit), $"Soruda rakam kaldı ({s.Kimlik}): {m}");
                Assert.IsFalse(a.Any(char.IsDigit), $"Açıklamada rakam kaldı ({s.Kimlik}): {a}");
            }
        }

        [Test]
        public void TumSabitLumaCumleleri_TekilVeRakamsiz()
        {
            var okunuslar = LumaSes.TekilOkunuslar(GirisMenusu.TumSabitSesCumleleri());
            Assert.GreaterOrEqual(okunuslar.Count, 50, "Tüm modların sabit cümleleri listelenmeli");
            foreach (var c in okunuslar)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(c));
                Assert.IsFalse(c.Any(char.IsDigit), $"Sabit cümlede rakam kaldı: {c}");
            }
        }
    }
}
