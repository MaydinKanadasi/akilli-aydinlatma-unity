using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Simülasyonun UI Toolkit arayüzü (Assets/UI/Arayuz.uxml + Arayuz.uss): kontroller, durum (lambalar ve
    // PWM duty), enerji. Komutlar SimulasyonYoneticisi'nin LLM araçlarıyla aynı adlı metotlarına gider.
    // Değerler her karede simülasyondan okunur (arayüz kendi durum tutmaz; LUMA komut verince de güncel kalır).
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class ArayuzPaneli : MonoBehaviour
    {
        SimulasyonYoneticisi sim;
        SenaryoKontrol senaryo;

        VisualElement panel;
        Button gizleDugmesi, goster, menuKucuk, geceGunduz, duraklat;
        Button gonderYaya, gonderArac, gonderHizli, gonderDugmesi, sifirlaDugmesi;
        Button[] olcekler;
        Slider hiz;
        Label ortam, simDurumu, hizDegeri, nesne, olculenHiz;
        Label gucAkilli, gucNormal, tasarrufAnlik, tasarrufToplam, bildirim;
        VisualElement cekmece, kokOge, senaryoOzet;
        Button kontrollerDugmesi, kameraAcisiDugmesi;
        readonly System.Collections.Generic.List<System.Action> temizlenecekOlaylar =
            new System.Collections.Generic.List<System.Action>();

        // Serbest mod kamera açıları: Genel (sahnenin varsayılan üst bakışı), Sokak (alçak açı), Çapraz (3/4 genel)
        readonly struct KameraAcisi
        {
            public readonly string Ad;
            public readonly Vector3 Konum;
            public readonly Quaternion Donus;
            public KameraAcisi(string ad, Vector3 konum, Quaternion donus) { Ad = ad; Konum = konum; Donus = donus; }
            public static KameraAcisi Bakisla(string ad, Vector3 konum, Vector3 bakis) =>
                new KameraAcisi(ad, konum, Quaternion.LookRotation(bakis - konum));
        }

        Camera anaKamera;
        KameraAcisi[] kameraAcilari;
        int aciIndeksi;
        Vector3 gecisBasKonum;
        Quaternion gecisBasDonus;
        float gecisT = 1f;
        const float KameraGecisSuresi = 0.7f; // sn (gerçek zaman; duraklatıldığında da yumuşak geçer)

        // Tek nesne bildirimi: yol dolduğu andan boşaldığı ana kadar geçenlerin özeti (senaryo dışında)
        bool yolDoluydu;
        int pencereNesne, oncekiSayi;
        string ilkNesne;
        double pencereAkilliWh, pencereNormalWh, pencereBirikenAkilliWh, pencereBirikenNormalWh, pencereBaslangic;
        float bildirimBitis;
        const float BildirimSuresi = 5f;
        VisualElement[] lambaDolgu;
        Label[] lambaYuzde, lambaDuty;

        static readonly int[] OlcekDegerleri = { 1, 2, 5, 10 };

        void TiklamaBagla(Button dugme, System.Action islem)
        {
            if (dugme == null) return;
            System.Action sarmal = () => { islem(); dugme.Blur(); };
            dugme.clicked += sarmal;
            temizlenecekOlaylar.Add(() => dugme.clicked -= sarmal);
        }

        // UIDocument ağacı kendi OnEnable'ında (bizimkinden önce) kurar; etkinleştirilince yeniden kurulur
        void OnEnable()
        {
            OlaylariTemizle();
            sim = GetComponent<SimulasyonYoneticisi>();
            var kok = GetComponent<UIDocument>().rootVisualElement;
            kokOge = kok;
            if (kok == null || kok.Q("panel") == null)
            {
                Debug.LogError("[ArayuzPaneli] Arayüz yüklenemedi: UIDocument'te Arayuz.uxml yok mu?");
                enabled = false;
                return;
            }

            panel = kok.Q("panel");
            gizleDugmesi = kok.Q<Button>("gizle");
            goster = kok.Q<Button>("goster");
            menuKucuk = kok.Q<Button>("menu-kucuk"); // panel gizliyken menüye dönüş (GirisMenusu bağlar)
            TiklamaBagla(gizleDugmesi, () => Gizle(true));
            TiklamaBagla(goster, () => Gizle(false));

            gonderYaya = kok.Q<Button>("gonder-yaya");
            gonderArac = kok.Q<Button>("gonder-arac");
            gonderHizli = kok.Q<Button>("gonder-hizli");
            TiklamaBagla(gonderYaya, () => Gonder(5));
            TiklamaBagla(gonderArac, () => Gonder(50));
            TiklamaBagla(gonderHizli, () => Gonder(90));
            hiz = kok.Q<Slider>("hiz");
            hizDegeri = kok.Q<Label>("hiz-degeri");
            // Kaydırıcı sıradaki "Gönder" için hızı ayarlar (yoldaki mevcut araçları aniden yayaya çevirmez)
            EventCallback<ChangeEvent<float>> hizDegisti = e => hizDegeri.text = $"{Mathf.Round(e.newValue):0} km/s";
            hiz.RegisterValueChangedCallback(hizDegisti);
            temizlenecekOlaylar.Add(() => hiz.UnregisterValueChangedCallback(hizDegisti));
            gonderDugmesi = kok.Q<Button>("gonder");
            TiklamaBagla(gonderDugmesi, () => sim.Spawn(Mathf.Round(hiz.value)));

            geceGunduz = kok.Q<Button>("gece-gunduz");
            TiklamaBagla(geceGunduz, () => sim.SetNight(!sim.IsNight));
            duraklat = kok.Q<Button>("duraklat");
            TiklamaBagla(duraklat, () => sim.SetPaused(!sim.Paused));
            olcekler = new Button[OlcekDegerleri.Length];
            for (int i = 0; i < OlcekDegerleri.Length; i++)
            {
                int k = OlcekDegerleri[i];
                olcekler[i] = kok.Q<Button>($"olcek-{k}");
                TiklamaBagla(olcekler[i], () => sim.SetTimeScale(k));
            }
            sifirlaDugmesi = kok.Q<Button>("sifirla");
            TiklamaBagla(sifirlaDugmesi, () => sim.ResetEnergy());

            // Aktif senaryo durumu üst bilgide gösterilir (senaryolar giriş menüsünden seçilir)
            senaryo = GetComponent<SenaryoKontrol>();

            ortam = kok.Q<Label>("ortam");
            simDurumu = kok.Q<Label>("sim-durumu");
            nesne = kok.Q<Label>("nesne");
            olculenHiz = kok.Q<Label>("olculen-hiz");
            gucAkilli = kok.Q<Label>("guc-akilli");
            gucNormal = kok.Q<Label>("guc-normal");
            tasarrufAnlik = kok.Q<Label>("tasarruf-anlik");
            tasarrufToplam = kok.Q<Label>("tasarruf-toplam");
            bildirim = kok.Q<Label>("bildirim");
            cekmece = kok.Q("cekmece");
            senaryoOzet = kok.Q("senaryo-ozet");
            kontrollerDugmesi = kok.Q<Button>("kontroller-ac");
            kameraAcisiDugmesi = kok.Q<Button>("kamera-acisi");
            TiklamaBagla(kameraAcisiDugmesi, SonrakiKameraAcisi);
            KameraAcilariniHazirla();
            if (kontrollerDugmesi != null && cekmece != null)
                TiklamaBagla(kontrollerDugmesi, () =>
                {
                    bool ac = cekmece.ClassListContains("gizli");
                    cekmece.EnableInClassList("gizli", !ac);
                    kontrollerDugmesi.EnableInClassList("acik", ac);
                    kontrollerDugmesi.text = ac ? "Kapat" : "Kontroller";
                });

            if (sim != null) sim.EnerjiSifirlanacak += EnerjiSifirlanacak;

            LambalariKur(kok.Q("lambalar"), KontrolMantigi.LampCount);
            Guncelle();
        }

        void OnDisable()
        {
            if (sim != null) sim.EnerjiSifirlanacak -= EnerjiSifirlanacak;
            OlaylariTemizle();
        }

        void OlaylariTemizle()
        {
            foreach (var temizle in temizlenecekOlaylar) temizle();
            temizlenecekOlaylar.Clear();
        }

        // Geçiş sürerken enerji sıfırlanırsa o ana dek biriken enerjiyi koru (fark negatife düşmesin)
        void EnerjiSifirlanacak()
        {
            if (!yolDoluydu || sim == null) return;
            pencereBirikenAkilliWh += System.Math.Max(0, sim.SmartWh - pencereAkilliWh);
            pencereBirikenNormalWh += System.Math.Max(0, sim.NormalWh - pencereNormalWh);
            pencereAkilliWh = 0;
            pencereNormalWh = 0;
        }

        // Her lamba: ad, parlaklık çubuğu, yüzde ve PWM duty (0–255)
        void LambalariKur(VisualElement kap, int adet)
        {
            kap.Clear();
            lambaDolgu = new VisualElement[adet];
            lambaYuzde = new Label[adet];
            lambaDuty = new Label[adet];
            for (int i = 0; i < adet; i++)
            {
                var lamba = new VisualElement();
                lamba.AddToClassList("lamba");
                var ad = new Label($"L{i + 1}");
                ad.AddToClassList("lamba-ad");
                var cubuk = new VisualElement();
                cubuk.AddToClassList("lamba-cubuk");
                lambaDolgu[i] = new VisualElement();
                lambaDolgu[i].AddToClassList("lamba-dolgu");
                cubuk.Add(lambaDolgu[i]);
                lambaYuzde[i] = new Label();
                lambaYuzde[i].AddToClassList("lamba-yuzde");
                lambaDuty[i] = new Label();
                lambaDuty[i].AddToClassList("lamba-duty");
                lamba.Add(ad);
                lamba.Add(cubuk);
                lamba.Add(lambaYuzde[i]);
                lamba.Add(lambaDuty[i]);
                kap.Add(lamba);
            }
        }

        void KameraAcilariniHazirla()
        {
            if (anaKamera == null) anaKamera = Camera.main;
            if (anaKamera == null) return;
            if (kameraAcilari == null)
            {
                kameraAcilari = new[]
                {
                    new KameraAcisi("Genel", anaKamera.transform.position, anaKamera.transform.rotation),
                    KameraAcisi.Bakisla("Sokak", new Vector3(20f, 3.2f, -4.5f), new Vector3(120f, 4.5f, 0.5f)),
                    KameraAcisi.Bakisla("Çapraz", new Vector3(14f, 21f, -28f), new Vector3(95f, 2f, 1f)),
                };
            }
            KameraAcisiDugmesiniGuncelle();
        }

        void SonrakiKameraAcisi()
        {
            if (anaKamera == null || kameraAcilari == null || kameraAcilari.Length == 0) return;
            aciIndeksi = (aciIndeksi + 1) % kameraAcilari.Length;
            gecisBasKonum = anaKamera.transform.position;
            gecisBasDonus = anaKamera.transform.rotation;
            gecisT = 0f;
            KameraAcisiDugmesiniGuncelle();
        }

        void KamerayiGeneleAl()
        {
            if (aciIndeksi == 0 && gecisT >= 1f) return;
            aciIndeksi = 0;
            gecisT = 1f;
            if (anaKamera != null && kameraAcilari != null && kameraAcilari.Length > 0)
            {
                anaKamera.transform.SetPositionAndRotation(kameraAcilari[0].Konum, kameraAcilari[0].Donus);
            }
            KameraAcisiDugmesiniGuncelle();
        }

        void KameraAcisiDugmesiniGuncelle()
        {
            if (kameraAcisiDugmesi != null && kameraAcilari != null && aciIndeksi < kameraAcilari.Length)
                kameraAcisiDugmesi.text = $"Açı: {kameraAcilari[aciIndeksi].Ad}";
        }

        void KamerayiGuncelle()
        {
            if (anaKamera == null || kameraAcilari == null) return;
            if (BaskaModAcik())
            {
                KamerayiGeneleAl();
                return;
            }
            if (gecisT >= 1f) return;
            gecisT = Mathf.MoveTowards(gecisT, 1f, Time.unscaledDeltaTime / KameraGecisSuresi);
            float k = Mathf.SmoothStep(0f, 1f, gecisT);
            var hedef = kameraAcilari[aciIndeksi];
            anaKamera.transform.SetPositionAndRotation(
                Vector3.Lerp(gecisBasKonum, hedef.Konum, k),
                Quaternion.Slerp(gecisBasDonus, hedef.Donus, k));
        }

        void Update()
        {
            KisayollariKontrolEt();
            KamerayiGuncelle();
            Guncelle();
        }

        // Serbest mod klavye kısayolları: Space (duraklat), G (gece/gündüz), C (kamera açısı), H (panel), 1/2/3 (gönder).
        // Sohbet kutusunda yazı yazılırken ya da başka bir mod/kart açıkken tetiklenmez.
        void KisayollariKontrolEt()
        {
            if (sim == null || kokOge == null || panel == null || GirisMenusu.CikisOnayiAcik) return;
            if (BaskaModAcik() || (senaryoOzet != null && !senaryoOzet.ClassListContains("gizli"))) return;
            if (YaziAlaniOdakli()) return;

            var k = Keyboard.current;
            if (k == null) return;
            if (k.spaceKey.wasPressedThisFrame) sim.SetPaused(!sim.Paused);
            else if (k.gKey.wasPressedThisFrame) sim.SetNight(!sim.IsNight);
            else if (k.cKey.wasPressedThisFrame) SonrakiKameraAcisi();
            else if (k.hKey.wasPressedThisFrame) Gizle(!panel.ClassListContains("gizli"));
            else if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) Gonder(5);
            else if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) Gonder(50);
            else if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) Gonder(90);
        }

        bool BaskaModAcik() =>
            kokOge.ClassListContains("menu-modu") || kokOge.ClassListContains("gece-modu") ||
            kokOge.ClassListContains("oyun-modu") || kokOge.ClassListContains("tahmin-modu") ||
            kokOge.ClassListContains("tur-modu");

        bool YaziAlaniOdakli()
        {
            var odakli = kokOge?.panel?.focusController?.focusedElement;
            if (odakli == null) return false;
            return odakli is TextField || (odakli is VisualElement ve && ve.GetFirstAncestorOfType<TextField>() != null);
        }

        void Guncelle()
        {
            if (sim == null || panel == null) return;
            var s = sim.State;

            ortam.text = s.IsNight ? "Gece" : "Gündüz";
            ortam.EnableInClassList("gece", s.IsNight);
            ortam.EnableInClassList("gunduz", !s.IsNight);
            string senaryoDurumu = senaryo != null ? senaryo.Oynatici.Durum : null;
            string hal = sim.Paused ? "Duraklatıldı · " : "";
            simDurumu.text = $"{hal}{sim.TimeScale}x · {SureYaz(sim.SimTimeSec)}" +
                             (senaryoDurumu != null ? $" · {senaryoDurumu}" : "");

            geceGunduz.text = s.IsNight ? "Gündüze geç" : "Geceye geç";
            duraklat.text = sim.Paused ? "Devam et" : "Duraklat";
            for (int i = 0; i < olcekler.Length; i++)
                olcekler[i].EnableInClassList("secili", sim.TimeScale == OlcekDegerleri[i]);

            nesne.text = NesnelerYaz(s.Objects);
            olculenHiz.text = "Sensörle ölçülen hız: " +
                              (sim.OlculenHizKmh is double olc ? $"{SayiYaz(olc, "0.0")} km/s" : "—");

            for (int i = 0; i < lambaDolgu.Length && i < s.Lamps.Length; i++)
            {
                int yuzde = s.Lamps[i];
                lambaDolgu[i].style.height = Length.Percent(yuzde);
                lambaYuzde[i].text = $"%{yuzde}";
                lambaDuty[i].text = $"duty {KontrolMantigi.PercentToDuty(yuzde)}";
            }

            gucAkilli.text = $"{s.PowerW:0} W";
            gucNormal.text = $"{s.NormalPowerW:0} W";
            tasarrufAnlik.text = TasarrufYaz(s.PowerW, s.NormalPowerW, "0");
            tasarrufToplam.text = TasarrufYaz(sim.SmartWh, sim.NormalWh, "0.0");
            GecisBildirimi(s);
        }

        // Senaryo yokken yol boştan doluya geçince ölçmeye başlar; boşalınca "Araç (50 km/s) geçti · 13 sn ·
        // tasarruf %58" bildirimini birkaç saniye gösterir. Menü, bütün gece, oyun ve tur modlarında ölçmez.
        void GecisBildirimi(SystemState s)
        {
            int sayi = sim.NesneSayisi;
            bool baskaMod = BaskaModAcik();
            bool senaryoVar = senaryo != null && senaryo.Oynatici.Aktif != null;
            if (baskaMod || senaryoVar)
            {
                yolDoluydu = false; // bu sırada başlayan geçişler sayılmaz
                oncekiSayi = sayi;
            }
            else if (!yolDoluydu && sayi > 0)
            {
                yolDoluydu = true;
                pencereNesne = sayi;
                ilkNesne = NesneKisaYaz(sim.Nesne);
                pencereAkilliWh = sim.SmartWh;
                pencereNormalWh = sim.NormalWh;
                pencereBirikenAkilliWh = 0;
                pencereBirikenNormalWh = 0;
                pencereBaslangic = sim.SimTimeSec;
            }
            else if (yolDoluydu && sayi > 0 && sayi > oncekiSayi)
            {
                pencereNesne += sayi - oncekiSayi; // yeni gönderilenler
            }
            else if (yolDoluydu && sayi == 0)
            {
                yolDoluydu = false;
                double akilli = pencereBirikenAkilliWh + System.Math.Max(0, sim.SmartWh - pencereAkilliWh);
                double normal = pencereBirikenNormalWh + System.Math.Max(0, sim.NormalWh - pencereNormalWh);
                string kim = pencereNesne == 1 ? ilkNesne : $"{pencereNesne} nesne";
                bildirim.text = $"{kim} geçti · {SayiYaz(sim.SimTimeSec - pencereBaslangic, "0")} sn · " +
                                $"tasarruf {TasarrufYaz(akilli, normal, "0")}";
                bildirim.RemoveFromClassList("gizli");
                bildirimBitis = Time.time + BildirimSuresi;
            }
            if (yolDoluydu || baskaMod || senaryoVar) oncekiSayi = sayi;
            if (bildirimBitis > 0 && Time.time > bildirimBitis)
            {
                bildirim.AddToClassList("gizli");
                bildirimBitis = 0;
            }
        }

        public static string NesneKisaYaz(TrackedObject? o) =>
            o is TrackedObject n
                ? $"{(n.Type == ObjectType.Car ? "Araç" : "Yaya")} ({SayiYaz(n.SpeedKmh, "0.#")} km/s)"
                : "Nesne";

        void Gonder(float kmh)
        {
            hiz.SetValueWithoutNotify(kmh);
            hizDegeri.text = $"{kmh:0} km/s";
            sim.Spawn(kmh);
        }

        void Gizle(bool gizle)
        {
            panel.EnableInClassList("gizli", gizle);
            goster.EnableInClassList("gizli", !gizle);
            menuKucuk?.EnableInClassList("gizli", !gizle);
        }

        // ---- Biçimlendirme (Türkçe ondalık virgül; web arayüzündeki EnergyPanel ile aynı kurallar) ----

        public static string SayiYaz(double deger, string bicim) =>
            deger.ToString(bicim, CultureInfo.InvariantCulture).Replace('.', ',');

        // 1000 Wh'ten itibaren kWh
        public static string EnerjiYaz(double wh) =>
            wh >= 1000 ? $"{SayiYaz(wh / 1000, "0.00")} kWh" : $"{SayiYaz(wh, "0.0")} Wh";

        // Normal sistem hiç tüketmiyorsa (gündüz) tasarruf yüzdesi anlamsızdır
        public static string TasarrufYaz(double akilli, double normal, string bicim) =>
            normal > 0 ? $"%{SayiYaz((1 - akilli / normal) * 100, bicim)}" : "—";

        public static string NesneYaz(TrackedObject? o) =>
            o is TrackedObject n
                ? $"{(n.Type == ObjectType.Car ? "Araç" : "Yaya")} · {SayiYaz(n.SpeedKmh, "0.#")} km/s · konum {SayiYaz(n.Position, "0.00")}"
                : "Yolda nesne yok";

        // Çoklu nesne: "2 araç, 1 yaya · en önde: Araç · 50 km/s · konum 3,20"
        public static string NesnelerYaz(System.Collections.Generic.IReadOnlyList<TrackedObject> nesneler)
        {
            if (nesneler == null || nesneler.Count == 0) return "Yolda nesne yok";
            if (nesneler.Count == 1) return NesneYaz(nesneler[0]);
            int arac = 0;
            var onde = nesneler[0];
            foreach (var n in nesneler)
            {
                if (n.Type == ObjectType.Car) arac++;
                if (n.Position > onde.Position) onde = n;
            }
            int yaya = nesneler.Count - arac;
            string sayilar = arac > 0 && yaya > 0 ? $"{arac} araç, {yaya} yaya" : arac > 0 ? $"{arac} araç" : $"{yaya} yaya";
            return $"{sayilar} · en önde: {NesneYaz(onde)}";
        }

        // dk:sn (1 saatten uzunsa sa:dk:sn)
        public static string SureYaz(double sn)
        {
            int toplam = (int)sn;
            int sa = toplam / 3600, dk = toplam / 60 % 60, s = toplam % 60;
            return sa > 0 ? $"{sa}:{dk:00}:{s:00}" : $"{dk}:{s:00}";
        }
    }
}
