using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Seviyelerin en iyi yıldız ve puanı (PlayerPrefs). 1. seviye hep açık; diğerleri öncekinden ≥1 yıldızla açılır.
    public static class OyunIlerleme
    {
        // 7 Aralık: seviyeler üç yeni göreve indi; eski yıldızlar yeni görevlere geçmesin diye anahtarlar "V3"
        public static int Yildiz(int no) => PlayerPrefs.GetInt($"OyunV3SeviyeYildiz{no}", 0);
        public static int Puan(int no) => PlayerPrefs.GetInt($"OyunV3SeviyePuan{no}", 0);
        public static bool Acik(int no) => true; // 7 Aralık: çocuklar istediği seviyeyi seçebilsin (kilit yok)

        public static void Kaydet(int no, int yildiz, int puan)
        {
            if (yildiz > Yildiz(no)) PlayerPrefs.SetInt($"OyunV3SeviyeYildiz{no}", yildiz);
            if (puan > Puan(no)) PlayerPrefs.SetInt($"OyunV3SeviyePuan{no}", puan);
            PlayerPrefs.Save();
        }
    }

    // "Lamba Ustası" (eski adıyla "Sen mi akıllı sistem mi?"; kurallar, seviyeler ve puan OyunHesabi.cs'te).
    //  1. Giriş kartı: 5 seviye kartı (yıldızlar, en iyi puan, kilit). Seçilen seviye başlar; LUMA seviyeyi tanıtır.
    //  2. Oyuncu lambaları 1–5 tuşlarıyla ya da düğmelerle yakıp söndürür (SimulasyonYoneticisi.ElKontrolLambalari);
    //     akıllı sistem aynı trafikte arka planda ölçülür. LUMA canlı koçluk yapar (sabit cümleler, önbellekte):
    //     karanlıkta kalan biri, önü karanlık araç, boşa yanan lamba. Cümleler arası en az KocAraligi sn.
    //  3. Sonuç: yıldızlar (OyunHesabi.Yildiz), oyuncu ve akıllı sistem yan yana, LUMA'nın sesli kararı;
    //     Tekrar / Sonraki seviye / Seviyeler / Menü. Simülasyon arayüzü bu modda gizlidir (kökte "oyun-modu").
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class OyunModu : MonoBehaviour
    {
        const float KocAraligi = 4f;        // sn: LUMA'nın iki koçluk cümlesi arası
        const double KaranlikEsigi = 0.7;   // sn (simülasyon): bu kadar karanlıkta kalan için uyarı
        const double IsrafEsigi = 3.0;      // sn: yakınında kimse olmayan lamba bu kadar yanarsa uyarı

        SimulasyonYoneticisi sim;
        SohbetPaneli sohbet;
        LumaKontrol luma;
        VisualElement kok, giris, panel, sonucEkrani, sonucTablo, seviyeKap, yildizKap;
        Label sure, durum, karar, ust, sonucBaslik;
        Button sonrakiDugme;
        VisualElement pilKutu, pilDolgu;
        Label pilYazi;
        bool pilBitti, pilUyarildi;
        readonly Button[] lambaDugmeleri = new Button[KontrolMantigi.LampCount];

        readonly int[] oyuncuLambalari = new int[KontrolMantigi.LampCount];
        OyunHesabi.Seviye seviye;
        OyunHesabi.Sonuc oyuncu, akilli;
        int siradaki;
        double baslangic, sonSim;

        // Koçluk durumu
        float sonKocZamani;
        double karanlikSuresi;
        readonly double[] bosYanmaSuresi = new double[KontrolMantigi.LampCount];

        public bool Oynuyor { get; private set; }

        // Seviye başında önce LUMA anlatır (simülasyon donuk), sonra 3-2-1 geri sayım, sonra oyun başlar
        enum Asama { Yok, Tanitim, GeriSayim, Oyun }
        Asama asama;
        float asamaZamani;
        const float GeriSayimSn = 3f;

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            sohbet = GetComponent<SohbetPaneli>();
            luma = FindAnyObjectByType<LumaKontrol>();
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
            ust = kok.Q<Label>("oyun-ust");
            sonucBaslik = kok.Q<Label>("oyun-sonuc-baslik");
            sonucTablo = kok.Q("oyun-sonuc-tablo");
            seviyeKap = kok.Q("oyun-seviyeler");
            yildizKap = kok.Q("oyun-yildizlar");
            sonrakiDugme = kok.Q<Button>("oyun-sonraki");
            pilKutu = kok.Q("oyun-pil");
            pilDolgu = kok.Q("oyun-pil-dolgu");
            pilYazi = kok.Q<Label>("oyun-pil-yazi");
            for (int i = 0; i < lambaDugmeleri.Length; i++)
            {
                int no = i;
                lambaDugmeleri[i] = kok.Q<Button>($"oyun-lamba-{i + 1}");
                if (lambaDugmeleri[i] != null) lambaDugmeleri[i].clicked += () => Degistir(no);
            }
            kok.Q<Button>("oyun-tekrar").clicked += () => SeviyeyiBaslat(seviye);
            sonrakiDugme.clicked += () =>
            {
                if (seviye != null && seviye.No < OyunHesabi.Seviyeler.Length) SeviyeyiBaslat(OyunHesabi.Seviyeler[seviye.No]);
            };
            kok.Q<Button>("oyun-seviye-sec").clicked += Ac;
            foreach (var ad in new[] { "oyun-giris-menu", "oyun-sonuc-menu", "oyun-cik" })
            {
                var d = kok.Q<Button>(ad);
                if (d != null) d.clicked += MenuyeDon;
            }
        }

        // Menüden ya da "Seviyeler": seviye kartlarını gösterir, yolu hazırlar
        public void Ac()
        {
            Oynuyor = false;
            asama = Asama.Yok;
            sim.DisCarpan = 1;
            sim.YoluTemizle();
            sim.SetNight(true);
            sim.SetPaused(false);
            sim.SetTimeScale(1);
            Kis(); // hepsi kısık başlar
            sim.ElKontrolLambalari = oyuncuLambalari;
            DugmeleriGuncelle();
            kok.AddToClassList("oyun-modu");
            if (luma != null) luma.KenaraCekil(true);
            SeviyeKartlariniKur();
            giris.RemoveFromClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            Soyle("Lamba Ustası'na hoş geldiniz. Bir seviye seçin; bakalım lambaları benden iyi yönetebilecek misiniz?");
        }

        void SeviyeKartlariniKur()
        {
            seviyeKap.Clear();
            foreach (var s in OyunHesabi.Seviyeler)
            {
                bool acik = OyunIlerleme.Acik(s.No);
                var kart = new Button(() => SeviyeyiBaslat(s)) { text = "" };
                kart.AddToClassList("dugme");
                kart.AddToClassList("seviye-karti");
                kart.SetEnabled(acik);
                var metin = new VisualElement();
                metin.AddToClassList("seviye-metin");
                var ad = new Label($"{s.No}. {s.Ad}" + (acik ? "" : "  (kilitli)"));
                ad.AddToClassList("seviye-ad");
                var ozet = new Label(s.Ozet);
                ozet.AddToClassList("seviye-ozet");
                metin.Add(ad);
                metin.Add(ozet);
                var puan = new Label(OyunIlerleme.Puan(s.No) > 0 ? $"en iyi {OyunIlerleme.Puan(s.No)}" : "");
                puan.AddToClassList("seviye-puan");
                var yildizlar = new VisualElement();
                yildizlar.AddToClassList("yildizlar");
                YildizCiz(yildizlar, OyunIlerleme.Yildiz(s.No));
                kart.Add(metin);
                kart.Add(puan);
                kart.Add(yildizlar);
                seviyeKap.Add(kart);
            }
        }

        static void YildizCiz(VisualElement kap, int dolu)
        {
            kap.Clear();
            for (int i = 0; i < 3; i++)
            {
                var y = new VisualElement();
                y.AddToClassList("yildiz");
                y.EnableInClassList("dolu", i < dolu);
                kap.Add(y);
            }
        }

        void SeviyeyiBaslat(OyunHesabi.Seviye s)
        {
            if (s == null || !OyunIlerleme.Acik(s.No)) return;
            seviye = s;
            oyuncu = new OyunHesabi.Sonuc();
            akilli = new OyunHesabi.Sonuc();
            siradaki = 0;
            karanlikSuresi = 0;
            pilBitti = pilUyarildi = false;
            pilKutu?.EnableInClassList("gizli", s.PilWh <= 0);
            PilCiz(1);
            System.Array.Clear(bosYanmaSuresi, 0, bosYanmaSuresi.Length);
            sonKocZamani = Time.time + 6f; // tanıtım bitmeden koçluk başlamasın
            sim.YoluTemizle();
            sim.ElKontrolLambalari = oyuncuLambalari;
            Kis(); // hepsi kısık başlar
            DugmeleriGuncelle();
            sim.SetTimeScale(1);
            sim.DisCarpan = s.ZamanCarpani;
            sim.SetPaused(true); // LUMA anlatırken trafik yok, süre işlemez
            asama = Asama.Tanitim;
            asamaZamani = Time.time;
            Oynuyor = false;
            sure.text = "";
            durum.text = "LUMA anlatıyor…";
            if (ust != null) ust.text = $"LAMBA USTASI · {s.No}. {s.Ad.ToUpper(new System.Globalization.CultureInfo("tr-TR"))}";
            giris.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            panel.RemoveFromClassList("gizli");
            LumaSes.Sustur();
            Soyle(s.Tanitim);
        }

        void Degistir(int no)
        {
            if (!Oynuyor || (seviye != null && no < seviye.LumaLambaSayisi)) return; // LUMA'nın lambası
            bool yak = oyuncuLambalari[no] < 100;
            if (yak && seviye != null && seviye.TekLamba) Kis(); // eskisi kısılır
            oyuncuLambalari[no] = yak ? 100 : OyunHesabi.KisikYuzde;
            DugmeleriGuncelle();
        }

        // Oyuncunun lambalarının hepsi kısık (%20); LUMA'nın lambaları her kare akıllı sistemden gelir
        void Kis()
        {
            for (int i = 0; i < oyuncuLambalari.Length; i++) oyuncuLambalari[i] = OyunHesabi.KisikYuzde;
        }

        void DugmeleriGuncelle()
        {
            int luma = seviye != null ? seviye.LumaLambaSayisi : 0;
            for (int i = 0; i < lambaDugmeleri.Length; i++)
            {
                if (lambaDugmeleri[i] == null) continue;
                lambaDugmeleri[i].EnableInClassList("acik", oyuncuLambalari[i] >= 100);
                lambaDugmeleri[i].EnableInClassList("luma", i < luma);
                lambaDugmeleri[i].text = i < luma ? $"%{oyuncuLambalari[i]}" : $"{i + 1}"; // LUMA'nın kıstığı yüzde görünür
            }
        }

        void Update()
        {
            if (asama == Asama.Tanitim)
            {
                // Ses isteği bekleniyorsa ya da LUMA konuşuyorsa bekle (en az 1 sn; ses kapalıysa hemen geçer)
                if (Time.time - asamaZamani > 1f && !LumaSes.Mesgul) { asama = Asama.GeriSayim; asamaZamani = Time.time; }
                return;
            }
            if (asama == Asama.GeriSayim)
            {
                float kalanSayim = GeriSayimSn - (Time.time - asamaZamani);
                if (kalanSayim > 0f)
                {
                    sure.text = Mathf.CeilToInt(kalanSayim).ToString();
                    durum.text = "Hazır olun…";
                    return;
                }
                asama = Asama.Oyun;
                sim.SetPaused(false);
                baslangic = sonSim = sim.SimTimeSec;
                sonKocZamani = Time.time + 2f;
                Oynuyor = true;
            }
            if (!Oynuyor) return;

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
            while (siradaki < seviye.Trafik.Length && seviye.Trafik[siradaki].Zaman <= gecen
                   && sim.Spawn(seviye.Trafik[siradaki].HizKmh))
                siradaki++;

            if (seviye.LumaLambaSayisi > 0)
            {
                var akilliLambalar = sim.State.Lamps;
                for (int i = 0; i < seviye.LumaLambaSayisi; i++) oyuncuLambalari[i] = akilliLambalar[i];
                DugmeleriGuncelle();
            }

            double dt = sim.SimTimeSec - sonSim;
            sonSim = sim.SimTimeSec;
            if (dt > 0)
            {
                var nesneler = sim.Nesneler;
                var s = sim.State;
                int yoldaki = OyunHesabi.YoldakiNesne(nesneler);
                int karanlikta = OyunHesabi.KaranliktakiNesne(nesneler, oyuncuLambalari);
                oyuncu.Ekle(dt, yoldaki, karanlikta, OyunHesabi.Guc(oyuncuLambalari), s.NormalPowerW);
                akilli.Ekle(dt, yoldaki, OyunHesabi.KaranliktakiNesne(nesneler, s.Lamps), s.PowerW, s.NormalPowerW);
                Kocluk(dt / seviye.ZamanCarpani, nesneler, karanlikta); // koçluk eşikleri gerçek saniye
            }

            double kalan = seviye.SureSn - gecen;
            sure.text = $"{Mathf.CeilToInt((float)System.Math.Max(0, kalan / seviye.ZamanCarpani))}"; // gerçek saniye
            // Çocuklara göre sade: anlık durum + tasarruf (ayrıntılı sayılar sonuç kartında)
            durum.text = (OyunHesabi.KaranliktakiNesne(sim.Nesneler, oyuncuLambalari) > 0 ? "Dikkat: biri karanlıkta!" : "Herkes aydınlıkta") +
                         $" · Tasarruf %{ArayuzPaneli.SayiYaz(oyuncu.TasarrufYuzde, "0")}";
            if (seviye.LumaLambaSayisi > 0) durum.text += $" · 1–{seviye.LumaLambaSayisi}: LUMA, {seviye.LumaLambaSayisi + 1}–5: siz";
            if (seviye.TekLamba) durum.text += " · Tek lamba";
            if (seviye.PilWh > 0)
            {
                double oran = 1 - oyuncu.EnerjiWh / seviye.PilWh;
                PilCiz(oran);
                if (!pilUyarildi && oran <= 0.3)
                {
                    pilUyarildi = true;
                    LumaSes.Sustur();
                    Koc("Pil azalıyor! Kimsenin olmadığı yerdeki lambaları söndürün.");
                }
                if (oran <= 0) { pilBitti = true; Bitir(); return; }
            }
            if (kalan <= 0) Bitir();
        }

        // LUMA'nın canlı koçluğu: sabit cümleler (önbellekte), en az KocAraligi sn arayla, LUMA meşgulse atlanır
        void Kocluk(double dt, System.Collections.Generic.IReadOnlyList<TrackedObject> nesneler, int karanlikta)
        {
            karanlikSuresi = karanlikta > 0 ? karanlikSuresi + dt : 0;
            for (int i = 0; i < bosYanmaSuresi.Length; i++)
            {
                bool yakindaBiriVar = false;
                foreach (var o in nesneler)
                    if (OyunHesabi.Yolda(o.Position) && System.Math.Abs(o.Position - (i + 1)) < 1.6) yakindaBiriVar = true;
                bool lumanin = i < seviye.LumaLambaSayisi;
                bosYanmaSuresi[i] = oyuncuLambalari[i] >= 100 && !yakindaBiriVar && !lumanin ? bosYanmaSuresi[i] + dt : 0;
            }
            if (Time.time < sonKocZamani || LumaSes.Mesgul) return;

            if (karanlikSuresi >= KaranlikEsigi)
            {
                foreach (var o in nesneler)
                {
                    if (!OyunHesabi.Yolda(o.Position) || !OyunHesabi.Karanlikta(o, oyuncuLambalari)) continue;
                    int i = OyunHesabi.IlgiliLamba(o.Position);
                    if (oyuncuLambalari[i] >= OyunHesabi.AydinlikEsigi && o.Type == ObjectType.Car)
                        Koc($"Araç geliyor, {i + 2}. lambayı da yakın; sürücü önünü görmeli.");
                    else
                        Koc($"{i + 1}. lambayı tam yakın, orada biri var!");
                    return;
                }
            }
            for (int i = 0; i < bosYanmaSuresi.Length; i++)
                if (bosYanmaSuresi[i] >= IsrafEsigi)
                {
                    bosYanmaSuresi[i] = 0;
                    Koc($"{i + 1}. lamba boşa tam yanıyor, kısabilirsiniz.");
                    return;
                }
        }

        // Pil çubuğu: oran 1 dolu, 0 boş; azaldıkça yeşil → amber → kırmızı
        void PilCiz(double oran)
        {
            if (pilDolgu == null) return;
            float o = Mathf.Clamp01((float)oran);
            pilDolgu.style.width = Length.Percent(o * 100f);
            pilDolgu.style.backgroundColor = o > 0.5f ? new Color(0.29f, 0.87f, 0.5f) : o > 0.3f ? new Color(0.96f, 0.77f, 0.26f) : new Color(0.97f, 0.44f, 0.44f);
            if (pilYazi != null) pilYazi.text = $"%{Mathf.CeilToInt(o * 100f)}";
        }

        void Koc(string metin)
        {
            sonKocZamani = Time.time + KocAraligi;
            Soyle(metin);
        }

        void Soyle(string metin)
        {
            if (sohbet != null) sohbet.LumaSoylesin(metin);
            else LumaSes.Konus(metin);
        }

        void Bitir()
        {
            Oynuyor = false;
            asama = Asama.Yok;
            sim.DisCarpan = 1;
            panel.AddToClassList("gizli");
            int yildiz = pilBitti ? 0 : OyunHesabi.Yildiz(oyuncu.Puan, akilli.Puan);
            int puan = (int)System.Math.Round(oyuncu.Puan);
            bool yeniAcildi = seviye.No < OyunHesabi.Seviyeler.Length && !OyunIlerleme.Acik(seviye.No + 1);
            OyunIlerleme.Kaydet(seviye.No, yildiz, puan);
            yeniAcildi &= OyunIlerleme.Acik(seviye.No + 1);

            sonucBaslik.text = $"{seviye.No}. {seviye.Ad}: {puan} puan";
            YildizCiz(yildizKap, yildiz);
            sonucTablo.Clear();
            Satir("", "Siz", "Akıllı sistem", baslik: true);
            Satir("Karanlıkta kalma", $"{S(oyuncu.KaranlikSn, "0.0")} sn", $"{S(akilli.KaranlikSn, "0.0")} sn");
            Satir("Güvenlik puanı", S(oyuncu.GuvenlikPuani, "0"), S(akilli.GuvenlikPuani, "0"));
            Satir("Harcanan enerji", $"{S(oyuncu.EnerjiWh, "0.00")} Wh", $"{S(akilli.EnerjiWh, "0.00")} Wh");
            Satir("Tasarruf", $"%{S(oyuncu.TasarrufYuzde, "0")}", $"%{S(akilli.TasarrufYuzde, "0")}");
            Satir("PUAN", S(oyuncu.Puan, "0"), S(akilli.Puan, "0"), vurgu: true);
            sonucTablo.Add(PuanTablosu.KayitSatiri(PuanTablosu.Lamba, puan, $"{seviye.No}. {seviye.Ad} · {yildiz} yıldız", sira =>
            {
                if (sira <= 0) return;
                LumaSes.Sustur();
                Soyle($"Tebrikler! Puan tablosunda {sira}. sıradasınız.");
            }));

            bool sonSeviye = seviye.No >= OyunHesabi.Seviyeler.Length;
            sonrakiDugme.SetEnabled(!sonSeviye && OyunIlerleme.Acik(seviye.No + 1));
            string metin = yildiz switch
            {
                3 => "Harika! Üç yıldız! Herkes aydınlıkta kaldı, elektrik de boşa gitmedi.",
                2 => "İki yıldız! Çok iyi. Boştaki lambaları biraz daha erken söndürürseniz üç yıldız sizin.",
                1 => "Bir yıldız! Herkes güvende. Şimdi kimsenin olmadığı yerdeki lambaları söndürmeyi deneyin.",
                _ => "Bu sefer biri karanlıkta kaldı. Lambaları biraz daha erken yakmayı deneyin.",
            };
            if (pilBitti) metin = "Pil bitti! Boşa yanan lambalar pili çabuk tüketti. Bu sefer kimsenin olmadığı yerdeki lambaları söndürün.";
            if (yeniAcildi) metin += " Sonraki seviye açıldı.";
            else if (sonSeviye && yildiz >= 1) metin += " Tüm seviyeleri bitirdiniz!";
            karar.text = metin;
            sonucEkrani.RemoveFromClassList("gizli");
            LumaSes.Sustur();
            Soyle(metin);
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
            asama = Asama.Yok;
            sim.DisCarpan = 1;
            sim.SetPaused(false);
            sim.SetTimeScale(5);
            sim.ElKontrolLambalari = null; // lambalar yeniden akıllı sistemde
            LumaSes.Sustur();
            giris.AddToClassList("gizli");
            panel.AddToClassList("gizli");
            sonucEkrani.AddToClassList("gizli");
            kok.RemoveFromClassList("oyun-modu");
            if (luma != null) luma.KenaraCekil(false);
            var menu = GetComponent<GirisMenusu>();
            if (menu != null) menu.Ac();
        }
    }
}
