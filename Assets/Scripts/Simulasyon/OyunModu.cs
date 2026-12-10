using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Seviyelerin en iyi yıldız ve puanı (PlayerPrefs). Çocuklar istediği görevi seçebilir (kilit yok).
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

        public static void Temizle()
        {
            foreach (var s in OyunHesabi.Seviyeler)
            {
                PlayerPrefs.DeleteKey($"OyunV3SeviyeYildiz{s.No}");
                PlayerPrefs.DeleteKey($"OyunV3SeviyePuan{s.No}");
            }
            PlayerPrefs.Save();
        }
    }

    // "Lamba Ustası" (eski adıyla "Sen mi akıllı sistem mi?"; kurallar, seviyeler ve puan OyunHesabi.cs'te).
    //  1. Giriş kartı: 3 görev kartı (yıldızlar, en iyi puan). Seçilen seviye başlar; LUMA seviyeyi tanıtır.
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

        const string Karsilama = "Lamba Ustası'na hoş geldiniz. Bir seviye seçin; bakalım lambaları benden iyi yönetebilecek misiniz?";
        const string PilAzaliyor = "Pil azalıyor! Kimsenin olmadığı yerdeki lambaları kısın.";
        const string PilBittiMetni = "Pil bitti! Boşa yanan lambalar pili çabuk tüketti. Bu sefer kimsenin olmadığı yerdeki lambaları kısın.";

        static string YildizMetni(int yildiz) => yildiz switch
        {
            3 => "Harika! Üç yıldız! Herkes aydınlıkta kaldı, elektrik de boşa gitmedi.",
            2 => "İki yıldız! Çok iyi. Boştaki lambaları biraz daha erken kısarsanız üç yıldız sizin.",
            1 => "Bir yıldız! Herkes güvende. Şimdi kimsenin olmadığı yerdeki lambaları kısmayı deneyin.",
            _ => "Bu sefer biri karanlıkta kaldı. Lambaları biraz daha erken yakmayı deneyin.",
        };

        public static System.Collections.Generic.IEnumerable<string> SabitCumleler()
        {
            yield return Karsilama;
            foreach (var s in OyunHesabi.Seviyeler) yield return s.Tanitim;
            yield return PilAzaliyor;
            for (int k = 1; k <= KontrolMantigi.LampCount; k++)
            {
                yield return $"{k}. lambayı tam yakın, orada biri var!";
                yield return $"{k}. lamba boşa tam yanıyor, kısabilirsiniz.";
                if (k >= 2) yield return $"Araç geliyor, {k}. lambayı da yakın; sürücü önünü görmeli.";
            }
            for (int y = 0; y <= 3; y++) yield return YildizMetni(y);
            yield return PilBittiMetni;
        }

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
        readonly bool[] gerekliLambalar = new bool[KontrolMantigi.LampCount];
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
        int sonGeriSayim;
        const float GeriSayimSn = 3f;
        const float TanitimAgZamanAsimiSn = 3.5f; // ses isteği ağda takılırsa seviye kilitlenmesin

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
            Soyle(Karsilama);
        }

        void SeviyeKartlariniKur()
        {
            seviyeKap.Clear();
            foreach (var s in OyunHesabi.Seviyeler)
            {
                var kart = new Button(() => SeviyeyiBaslat(s)) { text = "" };
                kart.AddToClassList("dugme");
                kart.AddToClassList("seviye-karti");
                var metin = new VisualElement();
                metin.AddToClassList("seviye-metin");
                var ad = new Label($"{s.No}. {s.Ad}");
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
            sonGeriSayim = -1;
            Oynuyor = false;
            sure.text = "";
            durum.text = "LUMA anlatıyor… (Boşluk: geç)";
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
            if (yak) OyunEfektleri.LambaAc(); else OyunEfektleri.LambaKis();
            DugmeleriGuncelle();
        }

        // Oyuncunun lambalarının hepsi kısık (%20); LUMA'nın lambaları her kare akıllı sistemden gelir
        void Kis()
        {
            for (int i = 0; i < oyuncuLambalari.Length; i++) oyuncuLambalari[i] = OyunHesabi.KisikYuzde;
            System.Array.Clear(gerekliLambalar, 0, gerekliLambalar.Length);
        }

        void DugmeleriGuncelle()
        {
            int luma = seviye != null ? seviye.LumaLambaSayisi : 0;
            for (int i = 0; i < lambaDugmeleri.Length; i++)
            {
                if (lambaDugmeleri[i] == null) continue;
                lambaDugmeleri[i].EnableInClassList("acik", oyuncuLambalari[i] >= 100);
                lambaDugmeleri[i].EnableInClassList("luma", i < luma);
                lambaDugmeleri[i].EnableInClassList("gerekli", gerekliLambalar[i]);
                lambaDugmeleri[i].text = i < luma ? $"%{oyuncuLambalari[i]}" : $"{i + 1}"; // LUMA'nın kıstığı yüzde görünür
            }
        }

        void Update()
        {
            if (GirisMenusu.CikisOnayiAcik)
            {
                if (asama == Asama.Tanitim || asama == Asama.GeriSayim) asamaZamani += Time.deltaTime;
                return;
            }

            var k = Keyboard.current;
            if (asama == Asama.Tanitim)
            {
                float gecenTanitim = Time.time - asamaZamani;
                bool gecIstendi = gecenTanitim > 0.5f && k != null &&
                                  (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
                bool agTakildi = !LumaSes.Konusuyor && gecenTanitim > TanitimAgZamanAsimiSn;
                // Ses isteği bekleniyorsa ya da LUMA konuşuyorsa bekle; ağ takılırsa ya da Boşluk'a basılırsa geç
                if (gecIstendi || agTakildi || (gecenTanitim > 1f && !LumaSes.Mesgul))
                {
                    if (gecIstendi) LumaSes.Sustur();
                    asama = Asama.GeriSayim;
                    asamaZamani = Time.time;
                }
                return;
            }
            if (asama == Asama.GeriSayim)
            {
                float kalanSayim = GeriSayimSn - (Time.time - asamaZamani);
                if (kalanSayim > 0f)
                {
                    int saniye = Mathf.CeilToInt(kalanSayim);
                    if (saniye != sonGeriSayim)
                    {
                        sonGeriSayim = saniye;
                        OyunEfektleri.GeriSayim(basla: false);
                    }
                    sure.text = saniye.ToString();
                    durum.text = "Hazır olun…";
                    return;
                }
                OyunEfektleri.GeriSayim(basla: true);
                asama = Asama.Oyun;
                sim.SetPaused(false);
                baslangic = sonSim = sim.SimTimeSec;
                sonKocZamani = Time.time + 2f;
                Oynuyor = true;
            }
            if (!Oynuyor) return;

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
                bool degisti = false;
                for (int i = 0; i < seviye.LumaLambaSayisi; i++)
                {
                    if (oyuncuLambalari[i] == akilliLambalar[i]) continue;
                    oyuncuLambalari[i] = akilliLambalar[i];
                    degisti = true;
                }
                if (degisti) DugmeleriGuncelle();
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
                    Koc(PilAzaliyor);
                }
                if (oran <= 0) { pilBitti = true; Bitir(); return; }
            }
            if (kalan <= 0) Bitir();
        }

        // LUMA'nın canlı koçluğu: sabit cümleler (önbellekte), en az KocAraligi sn arayla, LUMA meşgulse atlanır
        void Kocluk(double dt, System.Collections.Generic.IReadOnlyList<TrackedObject> nesneler, int karanlikta)
        {
            karanlikSuresi = karanlikta > 0 ? karanlikSuresi + dt : 0;
            int ilkUyariLamba = -1;
            bool ilkUyariOnundeki = false;
            double ongorulenSimSn = 0.6 * seviye.ZamanCarpani; // tepki + ses başlama payı (~0,6 gerçek sn)
            var yeniGerekli = new bool[KontrolMantigi.LampCount];
            foreach (var o in nesneler)
            {
                double ileri = KontrolMantigi.NextPosition(o, ongorulenSimSn);
                var (lambaNo, onundeki) = OyunHesabi.UyariLambasi(o, oyuncuLambalari, ileri, seviye.LumaLambaSayisi);
                if (lambaNo < 0) continue;
                yeniGerekli[lambaNo] = true;
                if (ilkUyariLamba < 0) { ilkUyariLamba = lambaNo; ilkUyariOnundeki = onundeki; }
            }
            bool uyariDegisti = false;
            for (int i = 0; i < gerekliLambalar.Length; i++)
            {
                if (gerekliLambalar[i] == yeniGerekli[i]) continue;
                gerekliLambalar[i] = yeniGerekli[i];
                uyariDegisti = true;
            }
            if (uyariDegisti) DugmeleriGuncelle();

            for (int i = 0; i < bosYanmaSuresi.Length; i++)
            {
                bool yakindaBiriVar = false;
                double direk = i + 1;
                foreach (var o in nesneler)
                    if (OyunHesabi.Yolda(o.Position) && o.Position <= direk + 0.35 && direk - o.Position <= 1.6)
                        yakindaBiriVar = true;
                bool lumanin = i < seviye.LumaLambaSayisi;
                bosYanmaSuresi[i] = oyuncuLambalari[i] >= 100 && !yakindaBiriVar && !lumanin ? bosYanmaSuresi[i] + dt : 0;
            }
            if (Time.time < sonKocZamani || LumaSes.Mesgul) return;

            if (karanlikSuresi >= KaranlikEsigi && ilkUyariLamba >= 0)
            {
                if (ilkUyariOnundeki)
                    Koc($"Araç geliyor, {ilkUyariLamba + 1}. lambayı da yakın; sürücü önünü görmeli.");
                else
                    Koc($"{ilkUyariLamba + 1}. lambayı tam yakın, orada biri var!");
                return;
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
            OyunIlerleme.Kaydet(seviye.No, yildiz, puan);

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
            sonrakiDugme.SetEnabled(!sonSeviye);
            string metin = pilBitti ? PilBittiMetni : YildizMetni(yildiz);
            if (!pilBitti && sonSeviye && yildiz >= 1) metin += " Tüm seviyeleri bitirdiniz!";
            karar.text = metin;
            sonucEkrani.RemoveFromClassList("gizli");
            OyunEfektleri.Zafer(!pilBitti && yildiz >= 1);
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
