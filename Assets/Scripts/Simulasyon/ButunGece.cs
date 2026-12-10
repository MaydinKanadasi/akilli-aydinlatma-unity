using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // "Bütün gece" modu: 22:00–06:00 (8 saat) yaklaşık 2 dakikada (240 kat) hızlandırılmış çekim gibi oynar.
    // Trafik GeceHesabi.TrafikPlani'ndan (saatlere göre yoğunluk, sabit tohum); bitince özet ekranı (enerji,
    // tasarruf, TL, CO₂, yıllık ve 1000 lambalık şehir ölçeği, saat saat tasarruf grafiği) ve LUMA'nın sesli özeti.
    // "Sonuca atla" kalan geceyi tek karede hesaplar. Simülasyon arayüzü bu modda gizlidir (kökte "gece-modu").
    [DefaultExecutionOrder(-10)] // simülasyondan önce: bu karenin adımı gecenin sonunu aşmasın
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class ButunGece : MonoBehaviour
    {
        public const double Hiz = 240; // 8 saat / 240 = 2 dakika

        SimulasyonYoneticisi sim;
        VisualElement kok, panel, ozetEkrani, ilerlemeDolgu, ozetSatirlar, ozetGrafik;
        Label saat, durum, ozetTrafik, ozetNot;

        List<GeceHesabi.Varis> plan;
        int siradaki, gonderilenArac, gonderilenYaya;
        double baslangic;
        readonly double[] saatSonuAkilliWh = new double[GeceHesabi.SaatSayisi];
        readonly double[] saatSonuNormalWh = new double[GeceHesabi.SaatSayisi];
        int kaydedilenSaat;

        public bool Calisiyor { get; private set; }

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            kok = GetComponent<UIDocument>().rootVisualElement;
            panel = kok?.Q("gece-paneli");
            ozetEkrani = kok?.Q("gece-ozet");
            if (panel == null || ozetEkrani == null)
            {
                Debug.LogError("[ButunGece] Arayuz.uxml'de \"gece-paneli\" ya da \"gece-ozet\" yok.");
                enabled = false;
                return;
            }
            saat = kok.Q<Label>("gece-saat");
            durum = kok.Q<Label>("gece-durum");
            ilerlemeDolgu = kok.Q("gece-ilerleme-dolgu");
            ozetTrafik = kok.Q<Label>("ozet-trafik");
            ozetSatirlar = kok.Q("ozet-satirlar");
            ozetGrafik = kok.Q("ozet-grafik");
            ozetNot = kok.Q<Label>("ozet-not");
            kok.Q<Button>("gece-atla").clicked += SonucaAtla;
            kok.Q<Button>("gece-iptal").clicked += MenuyeDon;
            kok.Q<Button>("ozet-tekrar").clicked += Baslat;
            kok.Q<Button>("ozet-menu").clicked += MenuyeDon;
        }

        public void Baslat()
        {
            plan = GeceHesabi.TrafikPlani();
            siradaki = gonderilenArac = gonderilenYaya = kaydedilenSaat = 0;
            sim.YoluTemizle();
            sim.ResetEnergy();
            sim.SetNight(true);
            sim.SetPaused(false);
            sim.SetTimeScale(1);
            sim.DisCarpan = Hiz;
            sim.OtomatikIlerle = false; // alt adımları varış zamanlarıyla eşzamanlı biz süreriz
            baslangic = sim.SimTimeSec;
            Calisiyor = true;
            ozetEkrani.AddToClassList("gizli");
            panel.RemoveFromClassList("gizli");
            kok.AddToClassList("gece-modu");
        }

        double Gecen => sim.SimTimeSec - baslangic;

        void Update()
        {
            if (!Calisiyor || sim.Paused) return;
            double hedef = System.Math.Min(GeceHesabi.GeceSuresiSn, Gecen + Time.deltaTime * sim.TimeScale * Hiz);
            Ilerlet(hedef);
            if (GeceHesabi.GeceSuresiSn - Gecen <= 1e-6)
            {
                Bitir();
                return;
            }

            saat.text = GeceHesabi.Saat(Gecen);
            ilerlemeDolgu.style.width = Length.Percent((float)(Gecen / GeceHesabi.GeceSuresiSn * 100));
            string tasarruf = ArayuzPaneli.TasarrufYaz(sim.SmartWh, sim.NormalWh, "0.0");
            durum.text = $"{gonderilenArac} araç, {gonderilenYaya} yaya geçti · tasarruf {tasarruf}";
        }

        // Canlı oynatma ve "Sonuca atla" aynı adım döngüsünü kullanır: her varış tam saniyesinde yola girer,
        // böylece izlemekle atlamak birebir aynı enerji sonucunu üretir.
        void Ilerlet(double hedefGecen)
        {
            while (Gecen < hedefGecen - 1e-9)
            {
                VarislariGonder();
                SaatleriKaydet();
                double kalan = hedefGecen - Gecen;
                double adim = System.Math.Min(1.0, kalan);
                if (siradaki < plan.Count)
                {
                    double sonrakiVaris = plan[siradaki].ZamanSn - Gecen;
                    if (sonrakiVaris > 1e-9) adim = System.Math.Min(adim, sonrakiVaris);
                }
                sim.Advance(adim);
            }
            VarislariGonder();
            SaatleriKaydet();
        }

        // Zamanı gelen varışlar; yolda aynı türden 6 nesne varsa sıradaki bir sonraki karede denenir
        void VarislariGonder()
        {
            while (siradaki < plan.Count && plan[siradaki].ZamanSn <= Gecen + 1e-9)
            {
                double hiz = plan[siradaki].HizKmh;
                if (!sim.Spawn(hiz)) break;
                if (KontrolMantigi.ClassifyBySpeed(hiz) == ObjectType.Car) gonderilenArac++; else gonderilenYaya++;
                siradaki++;
            }
        }

        // Her saat bittiğinde biriken enerjiyi kaydet (saat saat tasarruf grafiği için)
        void SaatleriKaydet()
        {
            while (kaydedilenSaat < GeceHesabi.SaatSayisi && Gecen >= (kaydedilenSaat + 1) * 3600.0 - 1e-6)
            {
                saatSonuAkilliWh[kaydedilenSaat] = sim.SmartWh;
                saatSonuNormalWh[kaydedilenSaat] = sim.NormalWh;
                kaydedilenSaat++;
            }
        }

        // Kalan geceyi aynı adım döngüsüyle tek karede hesaplar (görüntü atlanır)
        void SonucaAtla()
        {
            if (!Calisiyor) return;
            Ilerlet(GeceHesabi.GeceSuresiSn);
            Bitir();
        }

        void Bitir()
        {
            Calisiyor = false;
            sim.OtomatikIlerle = true;
            sim.DisCarpan = 1;
            sim.SetTimeScale(5);
            SaatleriKaydet();
            panel.AddToClassList("gizli");
            OzetiGoster();
            sim.YoluTemizle();
            sim.SetPaused(true);
        }

        void MenuyeDon()
        {
            Calisiyor = false;
            sim.OtomatikIlerle = true;
            sim.DisCarpan = 1;
            sim.SetPaused(false);
            LumaSes.Sustur();
            panel.AddToClassList("gizli");
            ozetEkrani.AddToClassList("gizli");
            kok.RemoveFromClassList("gece-modu");
            var menu = GetComponent<GirisMenusu>();
            if (menu != null) menu.Ac();
        }

        // ---- Özet ekranı ----

        static string S(double d, string bicim) => ArayuzPaneli.SayiYaz(d, bicim);

        void OzetiGoster()
        {
            var o = new GeceHesabi.Ozet(sim.NormalWh, sim.SmartWh, KontrolMantigi.LampCount);
            ozetTrafik.text = $"5 lambalık 180 metrelik yol · {gonderilenArac} araç ve {gonderilenYaya} yaya geçti";

            ozetSatirlar.Clear();
            Satir("Normal sistem (hepsi yüzde 100)", $"{S(o.NormalKWh, "0.00")} kWh");
            Satir("Akıllı sistem", $"{S(o.AkilliKWh, "0.00")} kWh");
            Satir("Tasarruf", $"{S(o.TasarrufKWh, "0.00")} kWh  (%{S(o.TasarrufYuzde, "0.0")})", vurgu: true);
            Satir("Para karşılığı (varsayım: 1 kWh = 4 TL)", $"{S(o.TasarrufTL, "0.00")} TL");
            Satir("Önlenen CO2 (yaklaşık 0,44 kg/kWh)", $"{S(o.TasarrufKgCO2, "0.00")} kg");
            Satir("Bu yol bir yılda (365 gece)", $"{S(o.YillikKWh, "0")} kWh · {S(o.YillikTL, "0")} TL");
            Satir($"{GeceHesabi.SehirLambaSayisi} lambalık bir ilçede yılda",
                  $"{S(o.SehirYillikKWh / 1000, "0.0")} MWh · {S(o.SehirYillikTL / 1000, "0")} bin TL · {S(o.SehirYillikTonCO2, "0.0")} ton CO2", vurgu: true);

            GrafikCiz();
            ozetNot.text = "Trafik profili tahminidir (akşam yoğun, gece seyrek). Elektrik fiyatı varsayımdır; gerçek tarifeyle güncellenecek.";
            ozetEkrani.RemoveFromClassList("gizli");

            LumaSes.Konus($"Bir gecelik özet: akıllı sistem {S(o.AkilliKWh, "0.00")} kilovatsaat, normal sistem " +
                          $"{S(o.NormalKWh, "0.00")} kilovatsaat harcadı. Yüzde {S(o.TasarrufYuzde, "0")} tasarruf ettik; " +
                          $"yaklaşık {S(o.TasarrufKgCO2, "0.0")} kilogram karbondioksit salımı önlendi.");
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
            ozetSatirlar.Add(satir);
        }

        // Saat saat tasarruf yüzdesi: her saat için bir sütun (yükseklik = tasarruf %)
        void GrafikCiz()
        {
            ozetGrafik.Clear();
            double oncekiA = 0, oncekiN = 0;
            for (int h = 0; h < GeceHesabi.SaatSayisi; h++)
            {
                double a = saatSonuAkilliWh[h] - oncekiA, n = saatSonuNormalWh[h] - oncekiN;
                oncekiA = saatSonuAkilliWh[h];
                oncekiN = saatSonuNormalWh[h];
                double yuzde = n > 0 ? (1 - a / n) * 100 : 0;

                var sutun = new VisualElement();
                sutun.AddToClassList("ozet-sutun");
                var deger = new Label($"%{S(yuzde, "0")}");
                deger.AddToClassList("ozet-sutun-deger");
                var kutu = new VisualElement();
                kutu.AddToClassList("ozet-sutun-kutu");
                var dolgu = new VisualElement();
                dolgu.AddToClassList("ozet-sutun-dolgu");
                dolgu.style.height = Length.Percent((float)System.Math.Max(0, yuzde));
                kutu.Add(dolgu);
                var etiket = new Label(GeceHesabi.Saat(h * 3600.0));
                etiket.AddToClassList("ozet-sutun-etiket");
                sutun.Add(deger);
                sutun.Add(kutu);
                sutun.Add(etiket);
                ozetGrafik.Add(sutun);
            }
        }
    }
}
