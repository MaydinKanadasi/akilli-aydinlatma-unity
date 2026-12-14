using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // "Tahmin Et!" bilgi oyunu (sorular ve puan TahminHesabi.cs'te).
    //  1. Giriş kartı (en iyi puan) → Başla: bankadan karışık TahminHesabi.SoruSayisi (6) soru.
    //  2. Her soruda sahne kurulur: gece/gündüz, nesneler sorudaki konumlara yerleşir, simülasyon donuktur ve lambalar
    //     cevap verilene kadar karanlıktır (ElKontrolLambalari = hepsi 0). LUMA soruyu okur; şıklar tıklanır ya da 1–4.
    //  3. Cevapta: doğru şık yeşil, yanlışsa seçilen kırmızı; lambalar kurallara göre yanar (alttaki kutularda yüzdeler),
    //     açıklama yazılır ve LUMA okur. "Sonraki soru" (ya da Enter/boşluk) ile devam.
    //  4. Sonuç: doğru sayısı, puan, en iyi puan (PlayerPrefs), LUMA'nın sesli kararı; Tekrar / Menü.
    // Simülasyon arayüzü bu modda gizlidir (kökte "tahmin-modu"); LUMA oyun sırasında ekranın orta üstündedir.
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class TahminModu : MonoBehaviour
    {
        const string Karsilama = "Tahmin Et'e hoş geldiniz. Yolu bir an donduracağım, siz de lambaların ne yapacağını tahmin edeceksiniz.";
        const string EnIyiAnahtari = "TahminEnIyiPuan";

        public static System.Collections.Generic.IEnumerable<string> SabitCumleler()
        {
            yield return Karsilama;
            foreach (var q in TahminHesabi.Banka)
            {
                yield return q.Metin;
                yield return q.Aciklama;
            }
            // Sonuç cümlesinin bütün hâlleri (0..SoruSayisi doğru, rekorlu/rekorsuz): internetsiz de sesli söylenir
            for (int d = 0; d <= TahminHesabi.SoruSayisi; d++)
            {
                yield return SonucMetni(d, TahminHesabi.SoruSayisi, false);
                yield return SonucMetni(d, TahminHesabi.SoruSayisi, true);
            }
        }

        // Oyun sonunda LUMA'nın kararı (ekranda yazar ve sesli okunur)
        public static string SonucMetni(int dogru, int toplam, bool yeniRekor)
        {
            string metin = dogru >= toplam ? "Harika! Bütün soruları bildiniz. Artık siz de bir lamba ustasısınız!"
                : dogru >= toplam - 1 ? $"Çok iyi! {dogru} doğru. Akıllı lambaları çok iyi anlamışsınız."
                : dogru * 2 >= toplam ? $"Güzel! {dogru} doğru. Bir kez daha oynarsanız hepsini bilirsiniz."
                : $"{dogru} doğru. Hiç sorun değil; açıklamaları dinleyip bir daha deneyin, her seferinde daha iyi olacak.";
            return yeniRekor ? metin + " Yeni rekor!" : metin;
        }
        static readonly Color KoyuKutu = new Color(0.06f, 0.08f, 0.14f);
        static readonly Color Amber = new Color(0.96f, 0.77f, 0.26f);

        SimulasyonYoneticisi sim;
        SohbetPaneli sohbet;
        LumaKontrol luma;
        VisualElement kok, giris, panel, sonucEkrani, lambaKap, sonucSatirlar, kart;
        Label ust, puanYazi, durum, soruYazi, aciklama, enIyi, sonucBaslik, karar, gecis, soruNo;
        readonly VisualElement[] noktalar = new VisualElement[TahminHesabi.SoruSayisi];
        readonly int[] sonuclar = new int[TahminHesabi.SoruSayisi]; // 1 doğru, -1 yanlış, 0 henüz yok
        Button sonraki;
        readonly Button[] siklar = new Button[4];
        readonly VisualElement[] lambaKutulari = new VisualElement[KontrolMantigi.LampCount];
        readonly Label[] lambaYazilari = new Label[KontrolMantigi.LampCount];
        readonly int[] karanlik = new int[KontrolMantigi.LampCount];

        TahminHesabi.Soru[] sorular;
        int sira, puan, dogruSayisi;
        bool cevaplandi, okumaBitti, gecisteMi;
        float soruZamani, gecisBitis;
        const float GecisSn = 1.4f; // sorular arası "Soru 6 / 10" yazısı

        public static int EnIyiPuan => PlayerPrefs.GetInt(EnIyiAnahtari, 0);

        public static void EnIyiSifirla()
        {
            PlayerPrefs.DeleteKey(EnIyiAnahtari);
            PlayerPrefs.Save();
        }

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            sohbet = GetComponent<SohbetPaneli>();
            luma = FindAnyObjectByType<LumaKontrol>();
            kok = GetComponent<UIDocument>().rootVisualElement;
            giris = kok?.Q("tahmin-giris");
            panel = kok?.Q("tahmin-paneli");
            sonucEkrani = kok?.Q("tahmin-sonuc");
            if (giris == null || panel == null || sonucEkrani == null)
            {
                Debug.LogError("[TahminModu] Arayuz.uxml'de \"tahmin-*\" bölümleri yok.");
                enabled = false;
                return;
            }
            ust = kok.Q<Label>("tahmin-ust");
            puanYazi = kok.Q<Label>("tahmin-puan");
            durum = kok.Q<Label>("tahmin-durum");
            soruYazi = kok.Q<Label>("tahmin-soru");
            aciklama = kok.Q<Label>("tahmin-aciklama");
            enIyi = kok.Q<Label>("tahmin-en-iyi");
            sonucBaslik = kok.Q<Label>("tahmin-sonuc-baslik");
            karar = kok.Q<Label>("tahmin-karar");
            sonucSatirlar = kok.Q("tahmin-sonuc-satirlar");
            lambaKap = kok.Q("tahmin-lambalar");
            kart = kok.Q("tahmin-kart");
            gecis = kok.Q<Label>("tahmin-gecis");
            soruNo = kok.Q<Label>("tahmin-soru-no");
            var ilerleme = kok.Q("tahmin-ilerleme");
            for (int i = 0; i < noktalar.Length; i++)
            {
                noktalar[i] = new VisualElement();
                noktalar[i].AddToClassList("tahmin-nokta");
                ilerleme.Add(noktalar[i]);
            }
            sonraki = kok.Q<Button>("tahmin-sonraki");
            sonraki.clicked += SonrakiSoru;
            for (int i = 0; i < siklar.Length; i++)
            {
                int no = i;
                siklar[i] = kok.Q<Button>($"tahmin-sik-{i + 1}");
                siklar[i].clicked += () => Cevapla(no);
            }
            for (int i = 0; i < lambaKutulari.Length; i++)
            {
                var kutu = new VisualElement();
                kutu.AddToClassList("tahmin-lamba");
                var yazi = new Label();
                yazi.AddToClassList("tahmin-lamba-yazi");
                kutu.Add(yazi);
                lambaKap.Add(kutu);
                lambaKutulari[i] = kutu;
                lambaYazilari[i] = yazi;
            }
            kok.Q<Button>("tahmin-basla").clicked += Basla;
            kok.Q<Button>("tahmin-tekrar").clicked += Basla;
            foreach (var ad in new[] { "tahmin-giris-menu", "tahmin-cik", "tahmin-sonuc-menu" })
                kok.Q<Button>(ad).clicked += MenuyeDon;
        }

        // Menüden: giriş kartını gösterir, yolu boşaltır, LUMA orta üste geçer
        public void Ac()
        {
            sorular = null;
            sim.DisCarpan = 1;
            sim.SetTimeScale(1);
            sim.YoluTemizle();
            if (!sim.IsNight) sim.SetNight(true, aninda: true);
            sim.SetPaused(true);
            System.Array.Clear(karanlik, 0, karanlik.Length);
            sim.ElKontrolLambalari = karanlik;
            kok.AddToClassList("tahmin-modu");
            if (luma != null) luma.KenaraCekil(true);
            int enIyiPuan = EnIyiPuan;
            enIyi.text = enIyiPuan > 0 ? $"En iyi puanınız: {enIyiPuan} / {TahminHesabi.EnYuksekPuan}" : "";
            giris.RemoveFromClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            SesleriOnceIndir(null);
            Soyle(Karsilama);
        }

        void Basla()
        {
            sorular = TahminHesabi.SorulariSec(System.Environment.TickCount);
            sira = -1;
            puan = dogruSayisi = 0;
            System.Array.Clear(sonuclar, 0, sonuclar.Length);
            // Seçilen soruların sesleri arka planda sırayla indirilir (sunucu sınırını aşmadan; önbellekte olanlar atlanır)
            SesleriOnceIndir(sorular);
            giris.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            panel.RemoveFromClassList("gizli");
            SonrakiSoru();
        }

        // Soru bankasının bütün cümleleri arka planda önbelleğe iner (önce bu oyunda sorulacaklar). Bir kez inen
        // cümle diskte kalır; sonraki oyunlarda ses isteği gitmez, sınıra takılıp Yelda'ya düşme olmaz.
        static void SesleriOnceIndir(TahminHesabi.Soru[] once)
        {
            var cumleler = new System.Collections.Generic.List<string>();
            if (once != null) foreach (var q in once) { cumleler.Add(q.Metin); cumleler.Add(q.Aciklama); }
            foreach (var q in TahminHesabi.Banka) { cumleler.Add(q.Metin); cumleler.Add(q.Aciklama); }
            LumaSes.OnceIndir(cumleler);
        }

        void SonrakiSoru()
        {
            if (sorular == null) return;
            sira++;
            if (sira >= sorular.Length) { Bitir(); return; }
            var s = sorular[sira];

            // Sahne: donuk yol, nesneler yerinde (tür sorusunda gizli), lambalar karanlık
            sim.SetPaused(true);
            sim.YoluTemizle();
            if (sim.IsNight != s.Gece) sim.SetNight(s.Gece, aninda: true);
            if (!s.NesneGizli)
                foreach (var n in s.Nesneler) sim.Yerlestir(n.HizKmh, n.Konum);
            System.Array.Clear(karanlik, 0, karanlik.Length);
            sim.ElKontrolLambalari = karanlik;

            cevaplandi = false;
            okumaBitti = false;
            ust.text = $"TAHMİN ET! · SORU {sira + 1}/{sorular.Length}";
            soruNo.text = $"SORU {sira + 1} / {sorular.Length}";
            NoktalariGuncelle();
            PuanYaz();
            durum.text = "LUMA soruyu okuyor…";
            soruYazi.text = s.Metin;
            for (int i = 0; i < siklar.Length; i++)
            {
                bool varMi = i < s.Secenekler.Length;
                siklar[i].EnableInClassList("gizli", !varMi);
                siklar[i].RemoveFromClassList("dogru");
                siklar[i].RemoveFromClassList("yanlis");
                siklar[i].SetEnabled(true);
                if (varMi) siklar[i].text = $"{i + 1}.  {s.Secenekler[i]}";
            }
            aciklama.AddToClassList("gizli");
            sonraki.AddToClassList("gizli");
            for (int i = 0; i < lambaKutulari.Length; i++)
            {
                lambaYazilari[i].text = $"{i + 1}. ?";
                lambaKutulari[i].style.backgroundColor = KoyuKutu;
                lambaKutulari[i].EnableInClassList("soruldu", s.Lamba == i + 1);
            }
            // Geçiş: kart gizlenir, ortada "Soru N / 10" yazar; süre dolunca kart açılır ve LUMA soruyu okur
            LumaSes.Sustur();
            kart.AddToClassList("gizli");
            gecis.text = sira + 1 == sorular.Length ? $"Son soru! ({sira + 1} / {sorular.Length})" : $"Soru {sira + 1} / {sorular.Length}";
            gecis.RemoveFromClassList("gizli");
            durum.text = "Sıradaki soru geliyor…";
            gecisteMi = true;
            gecisBitis = Time.time + GecisSn;
        }

        void NoktalariGuncelle()
        {
            for (int i = 0; i < noktalar.Length; i++)
            {
                noktalar[i].EnableInClassList("dogru", sonuclar[i] > 0);
                noktalar[i].EnableInClassList("yanlis", sonuclar[i] < 0);
                noktalar[i].EnableInClassList("simdiki", i == sira && sonuclar[i] == 0);
            }
        }

        void Update()
        {
            if (GirisMenusu.CikisOnayiAcik)
            {
                if (gecisteMi) gecisBitis += Time.deltaTime;
                return;
            }
            if (sorular == null || panel == null || panel.ClassListContains("gizli")) return;

            if (gecisteMi)
            {
                if (Time.time < gecisBitis) return;
                gecisteMi = false;
                gecis.AddToClassList("gizli");
                kart.RemoveFromClassList("gizli");
                durum.text = "LUMA soruyu okuyor…";
                soruZamani = Time.time;
                Soyle(sorular[sira].Metin);
                return;
            }

            // LUMA okumayı bitirince (ses kapalıysa hemen) cevap beklenir
            if (!cevaplandi && !okumaBitti && Time.time - soruZamani > 1f && !LumaSes.Mesgul)
            {
                okumaBitti = true;
                durum.text = "Cevabınız? İstediğiniz kadar düşünebilirsiniz.";
            }

            var k = Keyboard.current;
            if (k == null) return;
            if (!cevaplandi)
            {
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Cevapla(0);
                else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Cevapla(1);
                else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Cevapla(2);
                else if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Cevapla(3);
            }
            else if (k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)
                SonrakiSoru();
        }

        void Cevapla(int secim)
        {
            if (cevaplandi || gecisteMi || sorular == null || sira < 0 || sira >= sorular.Length) return;
            var s = sorular[sira];
            if (secim >= s.Secenekler.Length) return;
            cevaplandi = true;

            bool dogru = secim == s.Dogru;
            if (dogru) { dogruSayisi++; OyunEfektleri.Dogru(); }
            else OyunEfektleri.Yanlis();
            int onceki = puan;
            puan = TahminHesabi.Puan(dogruSayisi, sorular.Length);
            int kazanilan = puan - onceki;
            sonuclar[sira] = dogru ? 1 : -1;
            NoktalariGuncelle();

            for (int i = 0; i < siklar.Length; i++) siklar[i].SetEnabled(false);
            siklar[s.Dogru].AddToClassList("dogru");
            if (!dogru) siklar[secim].AddToClassList("yanlis");

            // Sahne cevabı gösterir: gizli nesne yerleşir, lambalar kurallara göre yanar
            if (s.NesneGizli)
                foreach (var n in s.Nesneler) sim.Yerlestir(n.HizKmh, n.Konum);
            sim.ElKontrolLambalari = null;
            for (int i = 0; i < lambaKutulari.Length; i++)
            {
                int y = s.Lambalar[i];
                lambaYazilari[i].text = $"{i + 1}. %{y}";
                lambaKutulari[i].style.backgroundColor = Color.Lerp(KoyuKutu, Amber, y / 100f * 0.85f);
            }

            string baslangic = dogru ? $"Doğru! +{kazanilan} puan." : $"Yanlış; doğru cevap {s.Secenekler[s.Dogru]}.";
            aciklama.text = $"{baslangic} {s.Aciklama}";
            aciklama.RemoveFromClassList("gizli");
            sonraki.text = sira + 1 >= sorular.Length ? "Sonucu gör ›" : "Sonraki soru ›";
            sonraki.RemoveFromClassList("gizli");
            durum.text = dogru ? $"Doğru: +{kazanilan} puan" : "Yanlış: +0 puan";
            PuanYaz();
            LumaSes.Sustur();
            Soyle(s.Aciklama); // "Doğru/Yanlış" ekranda yazar; okunan cümle soruya özgü ve sabit (önbellekte kalır)
        }

        void PuanYaz() => puanYazi.text = puan.ToString();

        void Bitir()
        {
            gecisteMi = false;
            gecis.AddToClassList("gizli");
            panel.AddToClassList("gizli");
            System.Array.Clear(karanlik, 0, karanlik.Length);
            sim.ElKontrolLambalari = karanlik;
            sim.YoluTemizle();
            if (!sim.IsNight) sim.SetNight(true, aninda: true);

            int onceki = EnIyiPuan;
            bool rekor = puan > onceki;
            if (rekor) { PlayerPrefs.SetInt(EnIyiAnahtari, puan); PlayerPrefs.Save(); }

            sonucBaslik.text = $"Tahmin Et!: {puan} puan";
            sonucSatirlar.Clear();
            Satir("Doğru cevap", $"{dogruSayisi} / {sorular.Length}");
            Satir("Puan", $"{puan} / {TahminHesabi.EnYuksekPuan}");
            Satir("En iyi puan", rekor ? $"{puan} (yeni rekor!)" : onceki.ToString(), vurgu: rekor);
            sonucSatirlar.Add(PuanTablosu.KayitSatiri(PuanTablosu.Tahmin, puan, $"{dogruSayisi}/{sorular.Length} doğru", TabloyaGirdi));

            int toplam = sorular.Length;
            string metin = SonucMetni(dogruSayisi, toplam, rekor && onceki > 0);
            karar.text = metin;
            sorular = null;
            sonucEkrani.RemoveFromClassList("gizli");
            OyunEfektleri.Zafer(dogruSayisi * 2 >= toplam);
            LumaSes.Sustur();
            Soyle(metin);
        }

        void TabloyaGirdi(int sira)
        {
            if (sira <= 0) return;
            LumaSes.Sustur();
            Soyle(PuanTablosu.TebrikMetni(sira));
        }

        void Satir(string ad, string deger, bool vurgu = false)
        {
            var satir = new VisualElement();
            satir.AddToClassList("ozet-satir");
            if (vurgu) satir.AddToClassList("vurgu");
            var a = new Label(ad);
            a.AddToClassList("ozet-ad");
            var d = new Label(deger);
            d.AddToClassList("ozet-deger");
            satir.Add(a);
            satir.Add(d);
            sonucSatirlar.Add(satir);
        }

        void Soyle(string metin)
        {
            if (sohbet != null) sohbet.LumaSoylesin(metin);
            else LumaSes.Konus(metin);
        }

        void MenuyeDon()
        {
            sorular = null;
            gecisteMi = false;
            gecis?.AddToClassList("gizli");
            LumaSes.Sustur();
            giris.AddToClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            kok.RemoveFromClassList("tahmin-modu");
            sim.ElKontrolLambalari = null;
            sim.YoluTemizle();
            if (!sim.IsNight) sim.SetNight(true, aninda: true);
            sim.SetPaused(false);
            sim.SetTimeScale(5);
            if (luma != null) luma.KenaraCekil(false);
            var menu = GetComponent<GirisMenusu>();
            if (menu != null) menu.Ac();
        }
    }
}
