using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Oyunların yerel puan tablosu: her oyun için en iyi 10 skor, PlayerPrefs'te JSON olarak
    // ("PuanTablosu_<oyun>": {"kayitlar":[{"ad","puan","bilgi","tarih"}]}). Sıralama puana göre büyükten küçüğe;
    // eşit puanda önce yazılan üstte kalır. Ekle / Girer saf fonksiyonlardır (testler PlayerPrefs'e dokunmaz).
    public static class PuanTablosu
    {
        public const int EnFazlaKayit = 10;
        public const int AdUzunlugu = 16;
        public const string Tahmin = "tahmin", Lamba = "lamba";
        const string SonAdAnahtari = "PuanTablosuSonAd";

        [Serializable]
        public class Kayit
        {
            public string ad;
            public int puan;
            public string bilgi;  // ör. "9/10 doğru" ya da "3. Hızlı araç · 2 yıldız"
            public string tarih;  // gg.aa.yyyy
        }

        [Serializable]
        class Liste { public List<Kayit> kayitlar = new List<Kayit>(); }

        public static string OyunAdi(string oyun) => oyun == Tahmin ? "Tahmin Et!" : "Lamba Ustası";

        // Tabloya girince LUMA'nın tebriği (iki oyunda ortak); 1..EnFazlaKayit hâlleri ses önbelleğine iner
        public static string TebrikMetni(int sira) => $"Tebrikler! Puan tablosunda {sira}. sıradasınız.";

        public static IEnumerable<string> SabitCumleler()
        {
            for (int sira = 1; sira <= EnFazlaKayit; sira++) yield return TebrikMetni(sira);
        }

        // ---- Saf fonksiyonlar ----

        public static string AdiTemizle(string ad)
        {
            ad = (ad ?? "").Trim();
            if (ad.Length > AdUzunlugu) ad = ad.Substring(0, AdUzunlugu).Trim();
            return ad.Length == 0 ? "Oyuncu" : ad;
        }

        // Bu puan tabloya girer mi? (tablo dolu değilse her puan girer; doluysa sonuncudan büyük olmalı)
        public static bool Girer(IReadOnlyList<Kayit> liste, int puan) =>
            liste.Count < EnFazlaKayit || puan > liste[liste.Count - 1].puan;

        // Kaydı sıraya ekler, listeyi EnFazlaKayit'a kırpar; sıra (1'den başlar) ya da girmediyse 0 döner
        public static int Ekle(List<Kayit> liste, Kayit k)
        {
            int i = 0;
            while (i < liste.Count && liste[i].puan >= k.puan) i++;
            if (i >= EnFazlaKayit) return 0;
            liste.Insert(i, k);
            if (liste.Count > EnFazlaKayit) liste.RemoveRange(EnFazlaKayit, liste.Count - EnFazlaKayit);
            return i + 1;
        }

        // ---- Kayıt (PlayerPrefs) ----

        static string Anahtar(string oyun) => "PuanTablosu_" + oyun;

        public static List<Kayit> Oku(string oyun)
        {
            string json = PlayerPrefs.GetString(Anahtar(oyun), "");
            if (string.IsNullOrEmpty(json)) return new List<Kayit>();
            try { return JsonUtility.FromJson<Liste>(json)?.kayitlar ?? new List<Kayit>(); }
            catch (ArgumentException) { return new List<Kayit>(); } // bozuk kayıt: boş tablo
        }

        public static int Yaz(string oyun, string ad, int puan, string bilgi)
        {
            var liste = Oku(oyun);
            ad = AdiTemizle(ad);
            int sira = Ekle(liste, new Kayit { ad = ad, puan = puan, bilgi = bilgi, tarih = DateTime.Now.ToString("dd.MM.yyyy") });
            if (sira > 0)
            {
                PlayerPrefs.SetString(Anahtar(oyun), JsonUtility.ToJson(new Liste { kayitlar = liste }));
                PlayerPrefs.SetString(SonAdAnahtari, ad);
                PlayerPrefs.Save();
            }
            return sira;
        }

        public static void Temizle(string oyun)
        {
            PlayerPrefs.DeleteKey(Anahtar(oyun));
            PlayerPrefs.Save();
        }

        public static void SonAdiTemizle()
        {
            PlayerPrefs.DeleteKey(SonAdAnahtari);
            PlayerPrefs.Save();
        }

        // ---- Arayüz ----

        // Sonuç kartına eklenen satır: ad kutusu + "Tabloya yaz". Puan tabloya girmiyorsa yalnızca bilgi yazar.
        // Kaydedilince satır "3. sıradasınız" olur ve kaydedildi(sıra) çağrılır.
        public static VisualElement KayitSatiri(string oyun, int puan, string bilgi, Action<int> kaydedildi)
        {
            var kap = new VisualElement();
            kap.AddToClassList("puan-kayit");
            var liste = Oku(oyun);
            if (!Girer(liste, puan))
            {
                kap.Add(Yazi($"Puan tablosuna girmek için {liste[liste.Count - 1].puan} puandan fazlası gerekiyor. Bir daha deneyin!", "puan-kayit-bilgi"));
                return kap;
            }
            kap.Add(Yazi("Puan tablosuna girdiniz! Adınızı yazın:", "puan-kayit-bilgi"));
            var satir = new VisualElement();
            satir.AddToClassList("satir");
            var alan = new TextField { value = PlayerPrefs.GetString(SonAdAnahtari, ""), maxLength = AdUzunlugu };
            alan.AddToClassList("ad-alani");
            var dugme = new Button { text = "Tabloya yaz" };
            dugme.AddToClassList("dugme");
            dugme.AddToClassList("vurgu");
            satir.Add(alan);
            satir.Add(dugme);
            kap.Add(satir);

            bool yazildi = false;
            void Kaydet()
            {
                if (yazildi) return;
                yazildi = true;
                int sira = Yaz(oyun, alan.value, puan, bilgi);
                kap.Clear();
                kap.Add(Yazi(sira > 0 ? $"{AdiTemizle(alan.value)}, puan tablosunda {sira}. sıradasınız!" : "Tablo bu arada doldu; bir daha deneyin.",
                             "puan-kayit-bilgi"));
                kaydedildi?.Invoke(sira);
            }
            dugme.clicked += Kaydet;
            alan.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Kaydet();
            }, TrickleDown.TrickleDown);
            alan.schedule.Execute(() => alan.Focus());
            return kap;
        }

        // Menüdeki tablo görünümünde bir oyunun sütunu
        public static VisualElement TabloSutunu(string oyun)
        {
            var sutun = new VisualElement();
            sutun.AddToClassList("puan-sutun");
            sutun.Add(Yazi(OyunAdi(oyun), "puan-sutun-baslik"));
            var liste = Oku(oyun);
            if (liste.Count == 0) sutun.Add(Yazi("Henüz kimse yok. İlk siz olun!", "puan-bos"));
            for (int i = 0; i < liste.Count; i++)
            {
                var k = liste[i];
                var satir = new VisualElement();
                satir.AddToClassList("puan-satir");
                if (i == 0) satir.AddToClassList("birinci");
                satir.Add(Yazi($"{i + 1}.", "puan-sira"));
                var orta = new VisualElement();
                orta.AddToClassList("puan-orta");
                orta.Add(Yazi(k.ad, "puan-ad"));
                orta.Add(Yazi($"{k.bilgi} · {k.tarih}", "puan-bilgi"));
                satir.Add(orta);
                satir.Add(Yazi(k.puan.ToString(), "puan-deger"));
                sutun.Add(satir);
            }
            return sutun;
        }

        static Label Yazi(string metin, string sinif)
        {
            var l = new Label(metin);
            l.AddToClassList(sinif);
            return l;
        }
    }
}
