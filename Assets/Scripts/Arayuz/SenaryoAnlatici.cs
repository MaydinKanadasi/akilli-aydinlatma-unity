using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Senaryo sırasında LUMA'nın anlatımı ve senaryo sonu özet kartı (Arayuz.uxml'deki "senaryo-ozet").
    //  - Başlarken: senaryonun tanıtımı. Olay anlarında (her biri senaryo başına bir kez): ilk hızlı araç (önden tam
    //    yakma), ilk yaya (kademeli %40/%20), yolda üç ya da daha çok nesne ("en yüksek istek" kuralı).
    //    LUMA o an konuşuyorsa cümle bekletilir. Sabit cümleler LumaSes önbelleğinde kalır (kredi harcamaz).
    //  - Bitince (Durdur ile değil, kendiliğinden): senaryonun kendi enerji ölçümüyle kart (geçen araç/yaya, süre,
    //    akıllı/normal Wh, tasarruf %), LUMA özeti sesli okur. Tekrar / Başka senaryo / Serbest mod.
    // Menüdeki arka plan trafiği de bir senaryo olduğundan menü açıkken anlatım ve özet yoktur.
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(SenaryoKontrol))]
    public class SenaryoAnlatici : MonoBehaviour
    {
        static string Tanitim(Senaryo s) => s.Kimlik switch
        {
            "geceyarisi" => "Gece yarısı senaryosu. Yol çoğu zaman boş, arada bir yaya ya da araç geçecek. Boş yolda lambalar tamamen kapalı kalır; tasarruf burada en yüksek.",
            "cikis" => "Okul çıkışı. Kaldırımda yayalar yürüyecek, yolda yavaş araçlar olacak. Yayaların önündeki lambaların yüzde kırk ve yirmi ile kademeli yandığını izleyin.",
            "otoyol" => "Otoyol senaryosu. Araçlar saatte doksan ile yüz otuz kilometre arasında gidecek. Hızlı araç, üç saniyede ulaşacağı lambaları önceden tam yaktırır.",
            _ => $"{s.Ad} başlıyor.",
        };

        const string HizliArac = "Dikkat: araç hızlı geldiği için önündeki lambalar şimdiden yüzde yüz yanıyor. Sürücü önünü karanlıkta görmez.";
        const string IlkYaya = "Yaya yavaş ilerliyor; önden tam yakmaya gerek yok. Önündeki lambalar yüzde kırk ve yirmi ile kademeli yanıyor.";
        const string CokluNesne = "Yolda birden çok nesne var. Her lamba, nesnelerden en çok ışık isteyene göre yanıyor.";

        public static System.Collections.Generic.IEnumerable<string> SabitCumleler()
        {
            foreach (var s in Senaryolar.Hepsi) yield return Tanitim(s);
            yield return HizliArac;
            yield return IlkYaya;
            yield return CokluNesne;
        }

        SimulasyonYoneticisi sim;
        SenaryoKontrol senaryo;
        SohbetPaneli sohbet;
        VisualElement kok, kart, satirlar;
        Label baslik, alt;

        Senaryo aktif, sonBiten;
        double basAkilliWh, basNormalWh, birikenAkilliWh, birikenNormalWh, basZaman;
        bool hizliSoylendi, yayaSoylendi, cokluSoylendi;
        string bekleyen;

        void Start()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            senaryo = GetComponent<SenaryoKontrol>();
            sohbet = GetComponent<SohbetPaneli>();
            kok = GetComponent<UIDocument>()?.rootVisualElement;
            kart = kok?.Q("senaryo-ozet");
            if (kart == null)
            {
                Debug.LogError("[SenaryoAnlatici] Arayuz.uxml'de \"senaryo-ozet\" yok.");
                enabled = false;
                return;
            }
            satirlar = kok.Q("senaryo-ozet-satirlar");
            baslik = kok.Q<Label>("senaryo-ozet-baslik");
            alt = kok.Q<Label>("senaryo-ozet-alt");
            kok.Q<Button>("senaryo-ozet-tekrar").clicked += () =>
            {
                KartiKapat();
                if (sonBiten == null) return;
                sim.ResetEnergy();
                sim.ZamaniSifirla();
                sim.SetTimeScale(sonBiten.VarsayilanCarpan);
                senaryo.Baslat(sonBiten);
            };
            kok.Q<Button>("senaryo-ozet-baska").clicked += () =>
            {
                KartiKapat();
                var menu = GetComponent<GirisMenusu>();
                if (menu != null) menu.SenaryolariAc();
            };
            kok.Q<Button>("senaryo-ozet-serbest").clicked += () => { KartiKapat(); sim.YoluTemizle(); };

            senaryo.Oynatici.Basladi += Basladi;
            senaryo.Oynatici.Bitti += Bitti;
            sim.EnerjiSifirlanacak += EnerjiSifirlanacak;
        }

        void OnDestroy()
        {
            if (senaryo != null)
            {
                senaryo.Oynatici.Basladi -= Basladi;
                senaryo.Oynatici.Bitti -= Bitti;
            }
            if (sim != null) sim.EnerjiSifirlanacak -= EnerjiSifirlanacak;
        }

        void EnerjiSifirlanacak()
        {
            if (aktif == null || sim == null) return;
            birikenAkilliWh += System.Math.Max(0, sim.SmartWh - basAkilliWh);
            birikenNormalWh += System.Math.Max(0, sim.NormalWh - basNormalWh);
            basAkilliWh = 0;
            basNormalWh = 0;
        }

        bool MenuAcik => kok != null && kok.ClassListContains("menu-modu");

        void Basladi(Senaryo s)
        {
            KartiKapat();
            aktif = MenuAcik ? null : s; // menüdeki arka plan trafiği anlatılmaz
            if (aktif == null) return;
            basAkilliWh = sim.SmartWh;
            basNormalWh = sim.NormalWh;
            birikenAkilliWh = 0;
            birikenNormalWh = 0;
            basZaman = sim.SimTimeSec;
            hizliSoylendi = yayaSoylendi = cokluSoylendi = false;
            bekleyen = null;
            Soyle(Tanitim(s));
        }

        void Update()
        {
            if (aktif == null) return;
            if (senaryo.Oynatici.Aktif != aktif || MenuAcik) // Durdur'a basıldı ya da menüye dönüldü
            {
                aktif = null;
                return;
            }

            // Olay anları (yolda, girişi geçmiş nesnelere bakılır)
            foreach (var o in sim.Nesneler)
            {
                if (o.Position < 0.3) continue;
                if (!hizliSoylendi && o.Type == ObjectType.Car && o.SpeedKmh >= 60) { hizliSoylendi = true; Soyle(HizliArac); }
                if (!yayaSoylendi && o.Type == ObjectType.Pedestrian) { yayaSoylendi = true; Soyle(IlkYaya); }
            }
            if (!cokluSoylendi && sim.NesneSayisi >= 3) { cokluSoylendi = true; Soyle(CokluNesne); }

            // LUMA konuşuyorsa bekleyen cümle sonra söylenir
            if (bekleyen != null && !LumaSes.Mesgul) { string m = bekleyen; bekleyen = null; Soyle(m); }
        }

        void Soyle(string metin)
        {
            // en fazla bir cümle bekler; LUMA'nın komut cevabı (ör. "senaryoyu başlattım") önce okunur
            if (LumaSes.Mesgul || SohbetPaneli.CevapUygulaniyor) { bekleyen ??= metin; return; }
            if (sohbet != null) sohbet.LumaSoylesin(metin);
            else LumaSes.Konus(metin);
        }

        void Bitti(Senaryo s)
        {
            if (aktif != s || MenuAcik) { aktif = null; return; }
            aktif = null;
            sonBiten = s;
            bekleyen = null;

            int arac = 0;
            foreach (var a in s.Adimlar) if (KontrolMantigi.ClassifyBySpeed(a.HizKmh) == ObjectType.Car) arac++;
            int yaya = s.Adimlar.Length - arac;
            double akilli = birikenAkilliWh + System.Math.Max(0, sim.SmartWh - basAkilliWh);
            double normal = birikenNormalWh + System.Math.Max(0, sim.NormalWh - basNormalWh);
            double sure = sim.SimTimeSec - basZaman;
            double tasarruf = normal > 0 ? (1 - akilli / normal) * 100 : 0;

            baslik.text = $"Senaryo bitti: {s.Ad}";
            alt.text = $"{arac} araç ve {yaya} yaya geçti · simülasyon süresi {ArayuzPaneli.SureYaz(sure)}";
            satirlar.Clear();
            Satir("Normal sistem (hepsi yüzde 100)", ArayuzPaneli.EnerjiYaz(normal));
            Satir("Akıllı sistem", ArayuzPaneli.EnerjiYaz(akilli));
            Satir("Tasarruf", $"%{ArayuzPaneli.SayiYaz(tasarruf, "0.0")}", vurgu: true);
            kart.RemoveFromClassList("gizli");

            LumaSes.Sustur();
            Soyle($"{s.Ad} senaryosu bitti. {arac} araç ve {yaya} yaya geçti. " +
                  $"Akıllı sistem normal sisteme göre yüzde {ArayuzPaneli.SayiYaz(tasarruf, "0")} tasarruf etti. " +
                  "Başka bir senaryo deneyebilirsiniz.");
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
            satirlar.Add(satir);
        }

        void KartiKapat() => kart?.AddToClassList("gizli");
    }
}
