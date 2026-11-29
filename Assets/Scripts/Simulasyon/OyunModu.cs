using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // "Sen mi akıllı sistem mi?" oyunu (kurallar ve puan OyunHesabi.cs'te). Menüden açılır:
    //  1. Giriş kartı (nasıl oynanır) → "Başla".
    //  2. 60 sn: sabit trafik yola girer; oyuncu lambaları 1–5 tuşlarıyla ya da ekrandaki düğmelerle yakıp söndürür.
    //     Lambalar oyuncunun seçimini gösterir (SimulasyonYoneticisi.ElKontrolLambalari); akıllı sistem aynı trafikte
    //     arka planda ölçülür.
    //  3. Sonuç: oyuncu ve akıllı sistem yan yana (karanlıkta kalma, enerji, tasarruf, puan); LUMA kazananı söyler.
    // Simülasyon arayüzü bu modda gizlidir (kökte "oyun-modu").
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class OyunModu : MonoBehaviour
    {
        SimulasyonYoneticisi sim;
        VisualElement kok, giris, panel, sonucEkrani, sonucTablo;
        Label sure, durum, karar;
        readonly Button[] lambaDugmeleri = new Button[KontrolMantigi.LampCount];

        readonly int[] oyuncuLambalari = new int[KontrolMantigi.LampCount];
        OyunHesabi.Sonuc oyuncu, akilli;
        int siradaki;
        double baslangic, sonSim;

        public bool Oynuyor { get; private set; }

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            kok = GetComponent<UIDocument>().rootVisualElement;
            giris = kok?.Q("oyun-giris");
            panel = kok?.Q("oyun-paneli");
            sonucEkrani = kok?.Q("oyun-sonuc");
            if (giris == null || panel == null || sonucEkrani == null)
            {
                Debug.LogError("[OyunModu] Arayuz.uxml'de oyun bölümleri yok.");
                enabled = false;
                return;
            }
            sure = kok.Q<Label>("oyun-sure");
            durum = kok.Q<Label>("oyun-durum");
            karar = kok.Q<Label>("oyun-karar");
            sonucTablo = kok.Q("oyun-sonuc-tablo");
            for (int i = 0; i < lambaDugmeleri.Length; i++)
            {
                int no = i;
                lambaDugmeleri[i] = kok.Q<Button>($"oyun-lamba-{i + 1}");
                if (lambaDugmeleri[i] != null) lambaDugmeleri[i].clicked += () => Degistir(no);
            }
            kok.Q<Button>("oyun-basla").clicked += OyunuBaslat;
            kok.Q<Button>("oyun-tekrar").clicked += Ac;
            foreach (var ad in new[] { "oyun-giris-menu", "oyun-sonuc-menu", "oyun-cik" })
            {
                var d = kok.Q<Button>(ad);
                if (d != null) d.clicked += MenuyeDon;
            }
        }

        // Menüden: giriş kartını gösterir, yolu hazırlar (oyun "Başla" ile başlar)
        public void Ac()
        {
            Oynuyor = false;
            sim.YoluTemizle();
            sim.SetNight(true);
            sim.SetPaused(false);
            sim.SetTimeScale(1);
            System.Array.Clear(oyuncuLambalari, 0, oyuncuLambalari.Length);
            sim.ElKontrolLambalari = oyuncuLambalari;
            DugmeleriGuncelle();
            kok.AddToClassList("oyun-modu");
            giris.RemoveFromClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            LumaSes.Konus("Yoldan geçenler karanlıkta kalmasın, ama enerjiyi de boşa harcamayın. Bakalım benden iyi misiniz?");
        }

        void OyunuBaslat()
        {
            oyuncu = new OyunHesabi.Sonuc();
            akilli = new OyunHesabi.Sonuc();
            siradaki = 0;
            sim.YoluTemizle();
            System.Array.Clear(oyuncuLambalari, 0, oyuncuLambalari.Length);
            DugmeleriGuncelle();
            baslangic = sonSim = sim.SimTimeSec;
            Oynuyor = true;
            LumaSes.Sustur();
            giris.AddToClassList("gizli");
            panel.RemoveFromClassList("gizli");
        }

        void Degistir(int no)
        {
            if (!Oynuyor) return;
            oyuncuLambalari[no] = oyuncuLambalari[no] == 0 ? 100 : 0;
            DugmeleriGuncelle();
        }

        void DugmeleriGuncelle()
        {
            for (int i = 0; i < lambaDugmeleri.Length; i++)
                lambaDugmeleri[i]?.EnableInClassList("acik", oyuncuLambalari[i] > 0);
        }

        void Update()
        {
            if (!Oynuyor) return;

            // 1–5 tuşları (Input System; ana klavye ve sayı tuş takımı)
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Degistir(0);
                if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Degistir(1);
                if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Degistir(2);
                if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) Degistir(3);
                if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) Degistir(4);
            }

            double gecen = sim.SimTimeSec - baslangic;
            while (siradaki < OyunHesabi.Trafik.Length && OyunHesabi.Trafik[siradaki].Zaman <= gecen
                   && sim.Spawn(OyunHesabi.Trafik[siradaki].HizKmh))
                siradaki++;

            // Geçen karenin ölçümü (oyuncu ve akıllı sistem aynı nesnelerle)
            double dt = sim.SimTimeSec - sonSim;
            sonSim = sim.SimTimeSec;
            if (dt > 0)
            {
                var nesneler = sim.Nesneler;
                var s = sim.State;
                int yoldaki = OyunHesabi.YoldakiNesne(nesneler);
                oyuncu.Ekle(dt, yoldaki, OyunHesabi.KaranliktakiNesne(nesneler, oyuncuLambalari),
                            OyunHesabi.Guc(oyuncuLambalari), s.NormalPowerW);
                akilli.Ekle(dt, yoldaki, OyunHesabi.KaranliktakiNesne(nesneler, s.Lamps), s.PowerW, s.NormalPowerW);
            }

            double kalan = OyunHesabi.SureSn - gecen;
            sure.text = $"{Mathf.CeilToInt((float)System.Math.Max(0, kalan))}";
            durum.text = $"Karanlıkta kalma: {ArayuzPaneli.SayiYaz(oyuncu.KaranlikSn, "0.0")} sn · " +
                         $"harcanan: {ArayuzPaneli.SayiYaz(oyuncu.EnerjiWh, "0.00")} Wh · " +
                         $"tasarruf %{ArayuzPaneli.SayiYaz(oyuncu.TasarrufYuzde, "0")}";
            if (kalan <= 0) Bitir();
        }

        void Bitir()
        {
            Oynuyor = false;
            panel.AddToClassList("gizli");

            sonucTablo.Clear();
            Satir("", "Siz", "Akıllı sistem", baslik: true);
            Satir("Karanlıkta kalma", $"{S(oyuncu.KaranlikSn, "0.0")} sn", $"{S(akilli.KaranlikSn, "0.0")} sn");
            Satir("Güvenlik puanı", S(oyuncu.GuvenlikPuani, "0"), S(akilli.GuvenlikPuani, "0"));
            Satir("Harcanan enerji", $"{S(oyuncu.EnerjiWh, "0.00")} Wh", $"{S(akilli.EnerjiWh, "0.00")} Wh");
            Satir("Tasarruf", $"%{S(oyuncu.TasarrufYuzde, "0")}", $"%{S(akilli.TasarrufYuzde, "0")}");
            Satir("PUAN", S(oyuncu.Puan, "0"), S(akilli.Puan, "0"), vurgu: true);

            int fark = (int)System.Math.Round(oyuncu.Puan) - (int)System.Math.Round(akilli.Puan);
            string metin = fark > 0
                ? $"Tebrikler, akıllı sistemi {fark} puanla geçtiniz!"
                : fark == 0
                    ? "Berabere! Akıllı sistem kadar iyi yönettiniz."
                    : $"Akıllı sistem {-fark} puan önde: kimseyi karanlıkta bırakmadan yüzde {S(akilli.TasarrufYuzde, "0")} tasarruf etti.";
            karar.text = metin;
            sonucEkrani.RemoveFromClassList("gizli");
            LumaSes.Konus(metin);
        }

        static string S(double d, string bicim) => ArayuzPaneli.SayiYaz(d, bicim);

        void Satir(string ad, string siz, string akilliDeger, bool baslik = false, bool vurgu = false)
        {
            var satir = new VisualElement();
            satir.AddToClassList("oyun-satir");
            if (baslik) satir.AddToClassList("baslik");
            if (vurgu) satir.AddToClassList("vurgu");
            foreach (var (metin, sinif) in new[] { (ad, "oyun-hucre-ad"), (siz, "oyun-hucre"), (akilliDeger, "oyun-hucre") })
            {
                var l = new Label(metin);
                l.AddToClassList(sinif);
                satir.Add(l);
            }
            sonucTablo.Add(satir);
        }

        void MenuyeDon()
        {
            Oynuyor = false;
            sim.ElKontrolLambalari = null; // lambalar yeniden akıllı sistemde
            LumaSes.Sustur();
            giris.AddToClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            kok.RemoveFromClassList("oyun-modu");
            var menu = GetComponent<GirisMenusu>();
            if (menu != null) menu.Ac();
        }
    }
}
