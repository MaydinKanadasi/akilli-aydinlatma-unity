using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Açılış ekranı (Arayuz.uxml'deki "giris"). Uygulama bununla açılır; üst paneldeki "Menü" düğmesiyle dönülür.
    //  - Arkada: tur kamerası sahnenin önünde yavaşça süzülür, yolda "Akşam trafiği" döner (lambalar hareketli).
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
        VisualElement kok, giris, senaryoPaneli, hakkindaPaneli;
        Label lumaYazisi;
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
            lumaYazisi = kok.Q<Label>("giris-luma");

            kok.Q<Button>("giris-serbest").clicked += SerbestMod;
            kok.Q<Button>("giris-senaryolar").clicked += () => SagPanel(senaryoPaneli);
            kok.Q<Button>("giris-hakkinda").clicked += () => SagPanel(hakkindaPaneli);
            kok.Q<Button>("giris-tur").clicked += KameraTurunuBaslat;
            kok.Q<Button>("giris-gece").clicked += () =>
            {
                var gece = GetComponent<ButunGece>();
                if (gece == null) return;
                Kapat();
                donusPaneli = null;
                if (senaryo != null) senaryo.Durdur();
                gece.Baslat();
            };
            kok.Q<Button>("giris-oyun").clicked += () =>
            {
                var oyun = GetComponent<OyunModu>();
                if (oyun == null) return;
                Kapat();
                donusPaneli = null;
                if (senaryo != null) senaryo.Durdur();
                oyun.Ac();
            };
            kok.Q<Button>("giris-cikis").clicked += Cikis;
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
        }

        Camera TurKamerasi() => tur != null ? tur.GetComponent<Camera>() : null;

        void SagPanel(VisualElement acilacak)
        {
            senaryoPaneli?.EnableInClassList("gizli", acilacak != senaryoPaneli);
            hakkindaPaneli?.EnableInClassList("gizli", acilacak != hakkindaPaneli);
        }

        void ArkaPlanTrafigi()
        {
            sim.SetPaused(false);
            sim.SetTimeScale(1);
            if (senaryo != null) senaryo.Baslat(Senaryolar.AksamTrafigi);
        }

        // ---- Menü seçenekleri ----

        void SerbestMod()
        {
            Kapat();
            donusPaneli = null;
            if (senaryo != null) senaryo.Durdur();
            sim.YoluTemizle();
            sim.ResetEnergy();
            sim.SetNight(true);
            sim.SetTimeScale(5);
        }

        void SenaryoBaslat(Senaryo s)
        {
            Kapat();
            donusPaneli = senaryoPaneli; // menüye dönünce başka senaryo seçilebilsin
            sim.ResetEnergy();
            sim.SetTimeScale(5);
            if (senaryo != null) senaryo.Baslat(s);
        }

        void KameraTurunuBaslat()
        {
            if (tur == null) return;
            Kapat();
            turMenuden = true;
            tur.Baslat();
            if (!tur.Oynuyor) { turMenuden = false; Ac(); } // klip boşsa menüde kal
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
            if (!Acik || tur == null || tur.Oynuyor) return;
            float t = Time.time - acilisZamani;
            float aci = SalinimAcisi * Mathf.Sin(t * SalinimHizi) * Mathf.Deg2Rad;
            var kamera = tur.transform;
            kamera.position = Merkez + new Vector3(Yaricap * Mathf.Sin(aci), Yukseklik, -Yaricap * Mathf.Cos(aci));
            kamera.LookAt(Merkez);
        }
    }
}
