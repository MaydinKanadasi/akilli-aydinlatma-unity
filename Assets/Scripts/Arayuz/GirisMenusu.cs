using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Açılış ekranı (Arayuz.uxml'deki "giris"). Uygulama bununla açılır; üst paneldeki "Menü" düğmesiyle dönülür.
    //  - Arkada: tur kamerası sahnenin önünde yavaşça süzülür, yolda "Okul çıkışı" trafiği döner (lambalar hareketli).
    //  - LUMA ilk açılışta sesli karşılar (LumaSes; ses kapalıysa yalnızca yazı).
    //  - Serbest mod: yol ve enerji sıfırlanır, simülasyon arayüzü gelir.
    //  - Senaryolar: kartlardan biri seçilince o senaryo başlar.
    //  - Kamera turu: tur oynar, bitince menüye dönülür.
    //  - Hakkında: proje, 6 kural, dersler, LUMA. Çıkış: uygulamayı kapatır (editörde Play'i durdurmaz).
    // Diğer betiklerin Start'ından sonra çalışsın (KameraTuru kamerayı kapatıyor; menü yeniden açar).
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class GirisMenusu : MonoBehaviour
    {
        const string Karsilama =
            "Merhaba, ben LUMA. Akıllı sokak aydınlatması simülasyonuna hoş geldiniz. Başlamak için bir mod seçebilirsiniz.";
        static bool karsiladi; // uygulama boyunca bir kez sesli karşılama

        [SerializeField] KameraTuru tur;
        [SerializeField] Camera anaKamera;

        // Arka plan kamerası: yolun ortasına bakarak önünde yavaşça bir o yana bir bu yana süzülür
        static readonly Vector3 Merkez = new Vector3(90f, 3f, 0f);
        const float Yaricap = 80f, Yukseklik = 26f, SalinimAcisi = 35f, SalinimHizi = 0.08f;

        SimulasyonYoneticisi sim;
        SenaryoKontrol senaryo;
        VisualElement kok, giris, senaryoPaneli, hakkindaPaneli, oyunPaneli, oyunKartlari;
        Label lumaYazisi, sesOnbellekDurum;
        Button sesOnbellekDugme;
        float acilisZamani;
        VisualElement donusPaneli; // menüye dönülünce açık gelecek sağ panel (senaryodan dönülünce kartlar)
        bool turMenuden; // tur menüden başlatıldıysa bitince menüye dön (üst paneldeki düğmeyle başladıysa simülasyonda kal)

        public bool Acik { get; private set; }

        public void Baglan(KameraTuru tur, Camera anaKamera)
        {
            this.tur = tur;
            this.anaKamera = anaKamera;
        }

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            senaryo = GetComponent<SenaryoKontrol>();
            kok = GetComponent<UIDocument>().rootVisualElement;
            giris = kok?.Q("giris");
            if (giris == null)
            {
                Debug.LogError("[GirisMenusu] Arayuz.uxml'de \"giris\" bölümü yok.");
                enabled = false;
                return;
            }
            senaryoPaneli = kok.Q("giris-senaryo-paneli");
            hakkindaPaneli = kok.Q("giris-hakkinda-paneli");
            oyunPaneli = kok.Q("giris-oyun-paneli");
            oyunKartlari = kok.Q("giris-oyun-kartlari");
            lumaYazisi = kok.Q<Label>("giris-luma");
            sesOnbellekDurum = kok.Q<Label>("ses-onbellek-durum");
            sesOnbellekDugme = kok.Q<Button>("ses-onbellek-indir");
            if (sesOnbellekDugme != null) sesOnbellekDugme.clicked += SesOnbellegiIsitVeyaDurdur;

            kok.Q<Button>("giris-serbest").clicked += SerbestMod;
            kok.Q<Button>("giris-senaryolar").clicked += () => SagPanel(senaryoPaneli);
            kok.Q<Button>("giris-hakkinda").clicked += () => SagPanel(hakkindaPaneli);
            kok.Q<Button>("giris-tur").clicked += KameraTurunuBaslat;
            kok.Q<Button>("giris-oyunlar").clicked += () => { OyunKartlariniKur(); SagPanel(oyunPaneli); };
            kok.Q<Button>("puan-kapat").clicked += TabloyuKapat;
            kok.Q<Button>("puan-temizle").clicked += TabloyuTemizle;
            kok.Q<Button>("giris-cikis").clicked += Cikis;
            // Her ekranda çıkış: sol alttaki düğme ve Esc önce onay sorar (sunumda yanlışlıkla kapanmasın)
            cikisOnay = kok.Q("cikis-onay");
            var cikisDugmesi = kok.Q<Button>("cikis-dugmesi");
            if (cikisDugmesi != null) cikisDugmesi.clicked += () => CikisOnayi(true);
            kok.Q<Button>("cikis-evet").clicked += Cikis;
            kok.Q<Button>("cikis-hayir").clicked += () => CikisOnayi(false);
            foreach (var ad in new[] { "menu", "menu-kucuk" })
            {
                var menuDugmesi = kok.Q<Button>(ad);
                if (menuDugmesi != null) menuDugmesi.clicked += Ac;
            }

            KartlariKur(kok.Q("giris-kartlar"));
            if (tur != null) tur.Bitti += () => { if (turMenuden) { turMenuden = false; Ac(); } };
            if (senaryo != null) senaryo.Oynatici.Bitti += _ => { if (Acik) ArkaPlanTrafigi(); };

            Ac();
        }

        void KartlariKur(VisualElement kap)
        {
            if (kap == null) return;
            kap.Clear();
            foreach (var s in Senaryolar.Hepsi)
            {
                var kart = new Button(() => SenaryoBaslat(s));
                kart.AddToClassList("kart");
                kart.text = "";
                var baslik = new Label(s.Ad);
                baslik.AddToClassList("kart-baslik");
                var aciklama = new Label(s.Aciklama);
                aciklama.AddToClassList("kart-aciklama");
                int arac = 0;
                foreach (var a in s.Adimlar) if (KontrolMantigi.ClassifyBySpeed(a.HizKmh) == ObjectType.Car) arac++;
                var bilgi = new Label($"{arac} araç, {s.Adimlar.Length - arac} yaya");
                bilgi.AddToClassList("kart-bilgi");
                kart.Add(baslik);
                kart.Add(aciklama);
                kart.Add(bilgi);
                kap.Add(kart);
            }

            // Bütün gece (ayrı mod, ButunGece.cs) senaryoların sonunda
            if (GetComponent<ButunGece>() != null)
                kap.Add(Kart("Bütün gece",
                             "Akşam 10'dan sabah 6'ya bütün bir gece hızlandırılmış geçer. Sonunda akıllı sistemin " +
                             "ne kadar enerji ve para tasarruf ettiği gösterilir.",
                             "8 saat · yaklaşık 2 dakika", ButunGeceyiBaslat));
        }

        // Oyun kartları: her açılışta yeniden kurulur (yıldızlar ve en iyi puan güncel görünsün)
        void OyunKartlariniKur()
        {
            if (oyunKartlari == null) return;
            oyunKartlari.Clear();
            if (GetComponent<OyunModu>() != null)
            {
                int yildiz = 0;
                foreach (var s in OyunHesabi.Seviyeler) yildiz += OyunIlerleme.Yildiz(s.No);
                oyunKartlari.Add(Kart("Lamba Ustası",
                    "Sokak lambalarını siz yönetin! Yayalar ve arabalar karanlıkta kalmasın ama elektrik de boşa " +
                    "gitmesin. Her seviyede LUMA ile yarışırsınız.",
                    yildiz > 0
                        ? $"{OyunHesabi.Seviyeler.Length} seviye · toplanan yıldız: {yildiz} / {OyunHesabi.Seviyeler.Length * 3}"
                        : $"{OyunHesabi.Seviyeler.Length} seviye",
                    () => OyunuBaslat(GetComponent<OyunModu>().Ac)));
            }
            if (GetComponent<TahminModu>() != null)
            {
                int enIyi = TahminModu.EnIyiPuan;
                oyunKartlari.Add(Kart("Tahmin Et!",
                    "LUMA yolu bir an dondurur ve sorar: Lambalar şimdi ne yapar? Siz tahmin edin, lambalar doğru " +
                    "cevabı göstersin.",
                    enIyi > 0 ? $"{TahminHesabi.SoruSayisi} soru · en iyi puanınız: {enIyi}" : $"{TahminHesabi.SoruSayisi} soru",
                    () => OyunuBaslat(GetComponent<TahminModu>().Ac)));
            }
            int kayit = PuanTablosu.Oku(PuanTablosu.Tahmin).Count + PuanTablosu.Oku(PuanTablosu.Lamba).Count;
            oyunKartlari.Add(Kart("Puan tablosu",
                "İki oyunun en iyi 10 skoru. Bakalım en çok puanı kim toplamış?",
                kayit > 0 ? $"{kayit} kayıt" : "Henüz kayıt yok", TabloyuAc));
        }

        // Puan tablosu: iki oyunun sütunu yan yana (Arayuz.uxml'deki "puan-tablosu" kaplaması)
        void TabloyuAc()
        {
            var kaplama = kok.Q("puan-tablosu");
            var sutunlar = kok.Q("puan-sutunlar");
            if (kaplama == null || sutunlar == null) return;
            sutunlar.Clear();
            sutunlar.Add(PuanTablosu.TabloSutunu(PuanTablosu.Tahmin));
            sutunlar.Add(PuanTablosu.TabloSutunu(PuanTablosu.Lamba));
            var temizle = kok.Q<Button>("puan-temizle");
            temizle.text = "Tüm kayıtları temizle";
            temizle.RemoveFromClassList("uyari");
            kaplama.BringToFront(); // UXML'de menüden önce geliyor; menünün üstünde çizilsin
            kaplama.RemoveFromClassList("gizli");
        }

        void TabloyuKapat()
        {
            kok.Q("puan-tablosu")?.AddToClassList("gizli");
            OyunKartlariniKur();
        }

        // İlk tıklama onay ister, ikincisi iki tabloyu da siler
        void TabloyuTemizle()
        {
            var temizle = kok.Q<Button>("puan-temizle");
            if (!temizle.ClassListContains("uyari"))
            {
                temizle.text = "Emin misiniz? Bir daha tıklayın";
                temizle.AddToClassList("uyari");
                return;
            }
            PuanTablosu.Temizle(PuanTablosu.Tahmin);
            PuanTablosu.Temizle(PuanTablosu.Lamba);
            PuanTablosu.SonAdiTemizle();
            OyunIlerleme.Temizle();
            TahminModu.EnIyiSifirla();
            OyunKartlariniKur();
            TabloyuAc();
        }

        static Button Kart(string baslik, string aciklama, string bilgi, System.Action tiklaninca)
        {
            var kart = new Button(tiklaninca) { text = "" };
            kart.AddToClassList("kart");
            foreach (var (metin, sinif) in new[] { (baslik, "kart-baslik"), (aciklama, "kart-aciklama"), (bilgi, "kart-bilgi") })
            {
                var l = new Label(metin);
                l.AddToClassList(sinif);
                kart.Add(l);
            }
            return kart;
        }

        // Oyundan menüye dönülünce oyun kartları açık gelir
        void OyunuBaslat(System.Action ac)
        {
            Kapat();
            donusPaneli = oyunPaneli;
            if (senaryo != null) senaryo.Durdur();
            ac();
        }

        void ButunGeceyiBaslat()
        {
            var gece = GetComponent<ButunGece>();
            if (gece == null) return;
            Kapat();
            donusPaneli = senaryoPaneli;
            if (senaryo != null) senaryo.Durdur();
            gece.Baslat();
        }

        // ---- Aç / kapat ----

        // Senaryo özet kartındaki "Başka senaryo": menü senaryo kartları açık gelir
        public void SenaryolariAc()
        {
            donusPaneli = senaryoPaneli;
            Ac();
        }

        public void Ac()
        {
            sim.ElKontrolLambalari = null; // oyundan dönülünce lambalar akıllı sistemde
            if (tur != null && tur.Oynuyor) tur.Bitir();
            Acik = true;
            acilisZamani = Time.time;
            kok.AddToClassList("menu-modu");
            giris.RemoveFromClassList("gizli");
            SagPanel(donusPaneli);
            if (anaKamera != null) anaKamera.enabled = false;
            var kamera = TurKamerasi();
            if (kamera != null) kamera.enabled = true;
            ArkaPlanTrafigi();

            lumaYazisi.text = "LUMA: " + Karsilama;
            if (!karsiladi)
            {
                karsiladi = true;
                LumaSes.Konus(Karsilama);
            }
        }

        public void Kapat()
        {
            Acik = false;
            LumaSes.Sustur();
            kok.RemoveFromClassList("menu-modu");
            giris.AddToClassList("gizli");
            var kamera = TurKamerasi();
            if (kamera != null) kamera.enabled = false;
            if (anaKamera != null) anaKamera.enabled = true;
            Luma()?.MenudeKarsila(null); // evine uçar
        }

        LumaKontrol luma;
        LumaKontrol Luma() => luma != null ? luma : luma = FindAnyObjectByType<LumaKontrol>();

        Camera TurKamerasi() => tur != null ? tur.GetComponent<Camera>() : null;

        void SagPanel(VisualElement acilacak)
        {
            senaryoPaneli?.EnableInClassList("gizli", acilacak != senaryoPaneli);
            hakkindaPaneli?.EnableInClassList("gizli", acilacak != hakkindaPaneli);
            oyunPaneli?.EnableInClassList("gizli", acilacak != oyunPaneli);
            if (acilacak == oyunPaneli) OyunKartlariniKur();
            if (acilacak == hakkindaPaneli) SesOnbellegiDurumunuYaz();
        }

        // Tüm sabit LUMA cümleleri (karşılama, senaryolar, Lamba Ustası, Tahmin Et!): sunum öncesi tek tıkla önbelleğe iner
        public static System.Collections.Generic.IEnumerable<string> TumSabitSesCumleleri()
        {
            yield return Karsilama;
            foreach (var c in SenaryoAnlatici.SabitCumleler()) yield return c;
            foreach (var c in OyunModu.SabitCumleler()) yield return c;
            foreach (var c in TahminModu.SabitCumleler()) yield return c;
            foreach (var c in PuanTablosu.SabitCumleler()) yield return c;
        }

        void SesOnbellegiIsitVeyaDurdur()
        {
            if (LumaSes.IndirmeSuruyor)
            {
                LumaSes.IndirmeyiDurdur();
                SesOnbellegiDurumunuYaz();
                return;
            }
            LumaSes.OnbellegiIsit(TumSabitSesCumleleri(), (hazir, toplam, suruyor) =>
                SesOnbellegiYansit(hazir, toplam, suruyor));
        }

        void SesOnbellegiDurumunuYaz()
        {
            var (hazir, toplam) = LumaSes.OnbellekDurumu(TumSabitSesCumleleri());
            SesOnbellegiYansit(hazir, toplam, LumaSes.IndirmeSuruyor);
        }

        void SesOnbellegiYansit(int hazir, int toplam, bool suruyor)
        {
            if (sesOnbellekDurum == null || sesOnbellekDugme == null) return;
            bool hepsiHazir = hazir >= toplam && toplam > 0;
            if (hepsiHazir)
            {
                sesOnbellekDurum.text = $"Tüm sabit sesler diskte hazır ({hazir} / {toplam}). Sunumda internet olmadan da anında çalar.";
                sesOnbellekDugme.text = "Hepsi hazır";
                sesOnbellekDugme.SetEnabled(false);
                sesOnbellekDugme.RemoveFromClassList("uyari");
            }
            else if (suruyor)
            {
                sesOnbellekDurum.text = $"Eksik sesler indiriliyor: {hazir} / {toplam} hazır (sunucu sınırına göre dakikada en fazla {LumaSes.IsitmaSiniri} cümle).";
                sesOnbellekDugme.text = "Durdur";
                sesOnbellekDugme.SetEnabled(true);
                sesOnbellekDugme.AddToClassList("uyari");
            }
            else
            {
                sesOnbellekDurum.text = $"Önbellekte: {hazir} / {toplam} sabit cümle hazır. Sunumdan önce eksikleri indirip çevrimdışı güvence alabilirsiniz.";
                sesOnbellekDugme.text = $"Eksik sesleri indir ({toplam - hazir})";
                sesOnbellekDugme.SetEnabled(true);
                sesOnbellekDugme.RemoveFromClassList("uyari");
            }
        }

        void ArkaPlanTrafigi()
        {
            sim.SetPaused(false);
            sim.SetTimeScale(1);
            if (senaryo != null) senaryo.Baslat(Senaryolar.OkulCikisi);
        }

        // ---- Menü seçenekleri ----

        void SerbestMod()
        {
            Kapat();
            donusPaneli = null;
            if (senaryo != null) senaryo.Durdur();
            sim.YoluTemizle();
            sim.ResetEnergy();
            sim.ZamaniSifirla();
            sim.SetNight(true);
            sim.SetTimeScale(5);
        }

        void SenaryoBaslat(Senaryo s)
        {
            Kapat();
            donusPaneli = senaryoPaneli; // menüye dönünce başka senaryo seçilebilsin
            if (senaryo != null) senaryo.SifirdanBaslat(s);
        }

        void KameraTurunuBaslat()
        {
            if (tur == null) return;
            Kapat();
            turMenuden = true;
            tur.Baslat();
            if (!tur.Oynuyor) { turMenuden = false; Ac(); } // klip boşsa menüde kal
        }

        VisualElement cikisOnay;
        bool cikisIcinDuraklatildi;

        public static bool CikisOnayiAcik { get; private set; }

        void CikisOnayi(bool goster)
        {
            if (cikisOnay == null) return;
            CikisOnayiAcik = goster;
            cikisOnay.EnableInClassList("gizli", !goster);
            if (goster)
            {
                cikisOnay.BringToFront();
                if (sim != null && !sim.Paused)
                {
                    sim.SetPaused(true);
                    cikisIcinDuraklatildi = true;
                }
            }
            else if (cikisIcinDuraklatildi)
            {
                cikisIcinDuraklatildi = false;
                if (sim != null) sim.SetPaused(false);
            }
        }

        void OnDisable() => CikisOnayiAcik = false;

        void Update()
        {
            var k = Keyboard.current;
            if (k == null || !k.escapeKey.wasPressedThisFrame) return;
            if (CikisOnayiAcik) { CikisOnayi(false); return; }
            var puanTablosu = kok?.Q("puan-tablosu");
            if (puanTablosu != null && !puanTablosu.ClassListContains("gizli"))
            {
                TabloyuKapat();
                return;
            }
            if (cikisOnay != null) CikisOnayi(true);
        }

        void Cikis()
        {
            LumaSes.Sustur();
            Debug.Log("[GirisMenusu] Çıkış");
            Application.Quit(); // editörde etkisiz; derlenmiş uygulamada kapatır
        }

        // Arka plan kamerası: menü açıkken her kare (tur oynamıyorken)
        void LateUpdate()
        {
            if (!Acik || tur == null) return;
            if (tur.Oynuyor) { Luma()?.MenudeKarsila(null); return; } // turda LUMA kendi yerinde (yakın plan karesi)
            float t = Time.time - acilisZamani;
            float aci = SalinimAcisi * Mathf.Sin(t * SalinimHizi) * Mathf.Deg2Rad;
            var kamera = tur.transform;
            kamera.position = Merkez + new Vector3(Yaricap * Mathf.Sin(aci), Yukseklik, -Yaricap * Mathf.Cos(aci));
            kamera.LookAt(Merkez);
            // LUMA menü panelinin sağında, kameranın önünde karşılar (her kare: oyundan dönüşte de yerine gelsin)
            Luma()?.MenudeKarsila(tur.GetComponent<Camera>());
        }
    }
}
