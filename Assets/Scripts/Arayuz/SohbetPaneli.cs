using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // LUMA ile sohbet. Kullanıcı sağ alttaki alana yazar; mesaj o anki simülasyon durumuyla canlı /api/chat'e gider.
    // Cevabı LUMA'nın kendisi verir: sağ alttaki konuşma balonunda (oyunlarda LUMA'nın başının üstünde) harf harf
    // yazılır, ElevenLabs Türkçe sesiyle okunur (LumaSes) ve konuşurken ağzı oynar. Dönen komutlar simülasyona uygulanır
    // ve balonda etiket olarak görünür. İstek sürerken LUMA "düşünür"; araç/yaya gönderilince yolun başına uçar
    // (balon onu izler). Tüm konuşma isteğe bağlı açılan "Geçmiş" listesinde de durur.
    [RequireComponent(typeof(SimulasyonYoneticisi), typeof(UIDocument))]
    public class SohbetPaneli : MonoBehaviour
    {
        const string Karsilama =
            "Merhaba, ben LUMA! Bana yazabilirsin: \"Gece yap ve 70 km/s hızla araç gönder\" ya da \"Ne kadar tasarruf ettik?\"";
        const float HarfHizi = 30f;          // harf/sn: balondaki yazının akışı (ses biraz geriden gelir)
        const float KalmaSuresi = 6f;        // sn: yazı ve ses bittikten sonra balonun ekranda kalma süresi
        const float KarsilamaSuresi = 10f;   // sn: Play başında karşılama balonu

        [SerializeField] LumaKontrol luma;

        SimulasyonYoneticisi sim;
        VisualElement kokOge, sohbet, balon, balonEtiketler, balonKuyruk;
        Label balonMetin;
        ScrollView mesajlar;
        TextField giris;
        Button gonder, ac, temizle, gecmisDugmesi, sesDugmesi, kucultDugmesi;
        readonly List<SohbetMesaji> gecmis = new List<SohbetMesaji>(); // karşılama mesajı sunucuya gitmez
        bool bekliyor;
        bool olaylarBagli;

        // Balon durumu
        string balonYazisi = "";
        float yaziBaslangic, gizlemeZamani = -1f;
        bool dusunuyor;

        public void Baglan(LumaKontrol luma) => this.luma = luma;

        void OnEnable()
        {
            sim = GetComponent<SimulasyonYoneticisi>();
            var kok = GetComponent<UIDocument>().rootVisualElement;
            kokOge = kok;
            sohbet = kok?.Q("sohbet");
            balon = kok?.Q("luma-balon");
            ozetKartlari = kok?.Query(className: "gece-ozet").ToList(); // sonuç/özet kartları (açıkken balon gizlenir)
            if (sohbet == null || balon == null)
            {
                Debug.LogError("[SohbetPaneli] Arayuz.uxml'de \"sohbet\" ya da \"luma-balon\" bölümü yok.");
                enabled = false;
                return;
            }
            balonMetin = kok.Q<Label>("luma-balon-metin");
            balonEtiketler = kok.Q("luma-balon-etiketler");
            balonKuyruk = balon.Q(className: "luma-balon-kuyruk");
            mesajlar = kok.Q<ScrollView>("sohbet-mesajlar");
            giris = kok.Q<TextField>("sohbet-metin");
            gonder = kok.Q<Button>("sohbet-gonder");
            ac = kok.Q<Button>("sohbet-ac");
            temizle = kok.Q<Button>("sohbet-temizle");
            gecmisDugmesi = kok.Q<Button>("sohbet-gecmis");
            sesDugmesi = kok.Q<Button>("sohbet-ses");
            kucultDugmesi = kok.Q<Button>("sohbet-kucult");

            giris.maxLength = SohbetIstemcisi.EnFazlaKarakter;
            giris.textEdition.placeholder = "LUMA'ya yaz ve Enter'a bas…";
            giris.textEdition.hidePlaceholderOnFocus = true;
            OlaylariBagla();

            sesDugmesi.EnableInClassList("gizli", !LumaSes.Destekleniyor);
            SesDugmesiniGuncelle();

            mesajlar.Clear();
            Balon(SohbetRolu.Asistan, Karsilama);
            foreach (var m in gecmis) Balon(m.Rol, m.Icerik); // yeniden etkinleştirilince geçmiş geri gelsin
            LumaKonussun(Karsilama, null, sesli: false, sure: KarsilamaSuresi);
        }

        void OlaylariBagla()
        {
            if (olaylarBagli) return;
            olaylarBagli = true;
            // Enter ile gönder (TextField tek satırlı; olayı alan kendisi işlemeden yakala)
            giris.RegisterCallback<KeyDownEvent>(GirisTusu, TrickleDown.TrickleDown);
            giris.RegisterCallback<FocusInEvent>(GirisOdaklandi);
            giris.RegisterCallback<FocusOutEvent>(GirisOdakCikti);
            gonder.clicked += Gonder;
            temizle.clicked += Temizle;
            gecmisDugmesi.clicked += GecmisiDegistir;
            if (kucultDugmesi != null) kucultDugmesi.clicked += Kucult;
            ac.clicked += Buyut;
            sesDugmesi.clicked += SesiDegistir;
        }

        void OlaylariCoz()
        {
            if (!olaylarBagli) return;
            olaylarBagli = false;
            giris?.UnregisterCallback<KeyDownEvent>(GirisTusu, TrickleDown.TrickleDown);
            giris?.UnregisterCallback<FocusInEvent>(GirisOdaklandi);
            giris?.UnregisterCallback<FocusOutEvent>(GirisOdakCikti);
            giris?.RemoveFromClassList("odakli");
            if (gonder != null) gonder.clicked -= Gonder;
            if (temizle != null) temizle.clicked -= Temizle;
            if (gecmisDugmesi != null) gecmisDugmesi.clicked -= GecmisiDegistir;
            if (kucultDugmesi != null) kucultDugmesi.clicked -= Kucult;
            if (ac != null) ac.clicked -= Buyut;
            if (sesDugmesi != null) sesDugmesi.clicked -= SesiDegistir;
        }

        void GirisOdaklandi(FocusInEvent _) => giris?.AddToClassList("odakli");
        void GirisOdakCikti(FocusOutEvent _) => giris?.RemoveFromClassList("odakli");

        void GirisTusu(KeyDownEvent e)
        {
            if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
            Gonder();
            e.StopPropagation();
        }

        void GecmisiDegistir() => GecmisiGoster(mesajlar.ClassListContains("gizli"));
        void Kucult() => Goster(false);
        void Buyut() => Goster(true);
        void SesiDegistir() { LumaSes.Acik = !LumaSes.Acik; SesDugmesiniGuncelle(); }

        void OnDisable()
        {
            OlaylariCoz();
            LumaSes.Sustur();
        }

        void SesDugmesiniGuncelle() => sesDugmesi.text = LumaSes.Acik ? "Ses: açık" : "Ses: kapalı";

        void GecmisiGoster(bool goster)
        {
            mesajlar.EnableInClassList("gizli", !goster);
            gecmisDugmesi.text = goster ? "Geçmişi gizle" : "Geçmiş";
            if (goster && mesajlar.childCount > 0)
                mesajlar.schedule.Execute(() => mesajlar.ScrollTo(mesajlar[mesajlar.childCount - 1])).StartingIn(30);
        }

        void Goster(bool goster)
        {
            sohbet.EnableInClassList("gizli", !goster);
            ac.EnableInClassList("gizli", goster);
        }

        // Geçmişi siler: listede yalnızca karşılama kalır, LUMA'ya giden sonraki istek önceki mesajları içermez.
        // Cevap beklenirken kapalıdır (gelen cevap silinmiş geçmişe eklenmesin).
        void Temizle()
        {
            if (bekliyor) return;
            gecmis.Clear();
            mesajlar.Clear();
            Balon(SohbetRolu.Asistan, Karsilama);
            LumaSes.Sustur();
            BalonuGizle();
            giris.value = "";
            giris.Focus();
        }

        void Gonder()
        {
            if (bekliyor) return;
            string metin = (giris.value ?? "").Trim();
            if (metin.Length == 0) return;
            if (metin.Length > SohbetIstemcisi.EnFazlaKarakter) metin = metin.Substring(0, SohbetIstemcisi.EnFazlaKarakter);
            giris.value = "";

            gecmis.Add(new SohbetMesaji(SohbetRolu.Kullanici, metin));
            Balon(SohbetRolu.Kullanici, metin);
            Bekle(true);
            LumaSes.Sustur();
            LumaDusunsun();

            string govde = SohbetIstemcisi.IstekGovdesi(gecmis, sim.State, sim.SmartWh, sim.NormalWh,
                sim.SimTimeSec, sim.TimeScale, sim.Paused, Baglam());
            StartCoroutine(SohbetIstemcisi.Gonder(govde,
                cevap =>
                {
                    var eylemler = cevap.actions ?? new SohbetEylemi[0];
                    // Komutla başlayan senaryonun tanıtımı LUMA'nın cevabından sonra okunsun (SenaryoAnlatici bekletir)
                    CevapUygulaniyor = true;
                    List<string> uygulanan;
                    bool nesneGonderildi;
                    try { uygulanan = SohbetIstemcisi.EylemleriUygula(eylemler, sim, out nesneGonderildi); }
                    finally { CevapUygulaniyor = false; }
                    string yanit = string.IsNullOrWhiteSpace(cevap.reply) ? "Tamam." : cevap.reply;
                    gecmis.Add(new SohbetMesaji(SohbetRolu.Asistan, yanit));
                    Balon(SohbetRolu.Asistan, yanit, uygulanan);
                    LumaKonussun(yanit, uygulanan, sesli: true);
                    if (luma != null)
                    {
                        luma.Cevapladi(uygulanan.Count > 0);
                        if (nesneGonderildi) luma.YolunBasinaUc();
                    }
                    if (!string.IsNullOrEmpty(cevap.model)) Debug.Log($"[SohbetPaneli] Model: {cevap.model}");
                    Bekle(false);
                },
                hata =>
                {
                    Balon(SohbetRolu.Asistan, hata).AddToClassList("hata");
                    LumaKonussun(hata, null, sesli: true, hataMi: true);
                    if (luma != null) luma.Cevapladi(false);
                    Bekle(false);
                }));
        }

        void Bekle(bool b)
        {
            bekliyor = b;
            gonder.SetEnabled(!b);
            temizle.SetEnabled(!b);
            if (!b) giris.Focus();
        }

        // ---- LUMA'nın konuşma balonu ----

        // Başka betiklerin LUMA'ya söylettiği cümleler (senaryo anlatımı): balonda yazılır ve sesli okunur,
        // sohbet geçmişine girmez. LUMA bir cevap beklerken susar.
        // LUMA'nın sunucudan dönen komutları uygularken true (senaryo tanıtımı o sırada araya girmez)
        public static bool CevapUygulaniyor { get; private set; }

        // LUMA'ya giden bağlam: mod, çalışan senaryo ve kodla hesaplanan senaryo sonuçları
        SohbetBaglami Baglam()
        {
            var b = new SohbetBaglami { Sonuclar = SenaryoHesabi.Hepsi() };
            var kontrol = GetComponent<SenaryoKontrol>();
            var o = kontrol != null ? kontrol.Oynatici : null;
            if (o?.Aktif != null)
            {
                b.Mod = "senaryo";
                b.AktifSenaryo = o.Aktif;
                b.Gonderilen = o.Gonderilen;
                b.SenaryoGecenSn = o.GecenSn(sim);
            }
            return b;
        }

        public void LumaSoylesin(string metin)
        {
            if (bekliyor || balon == null) return;
            LumaKonussun(metin, null, sesli: true);
        }

        void LumaDusunsun()
        {
            dusunuyor = true;
            balonYazisi = "";
            balonEtiketler.Clear();
            balon.RemoveFromClassList("hata");
            balon.RemoveFromClassList("gizli");
            gizlemeZamani = -1f;
            if (luma != null) luma.Dusun();
        }

        void LumaKonussun(string metin, IReadOnlyList<string> etiketler, bool sesli, bool hataMi = false, float sure = -1f)
        {
            dusunuyor = false;
            balonYazisi = metin;
            yaziBaslangic = Time.time;
            balonMetin.text = "";
            balonEtiketler.Clear();
            if (etiketler != null)
                foreach (var e in etiketler)
                {
                    var etiket = new Label(e) { pickingMode = PickingMode.Ignore };
                    etiket.AddToClassList("eylem-etiketi");
                    balonEtiketler.Add(etiket);
                }
            balon.EnableInClassList("hata", hataMi);
            balon.RemoveFromClassList("gizli");
            // sure verilmişse balon o kadar kalır; verilmemişse yazı ve ses bitince KalmaSuresi kadar
            gizlemeZamani = sure > 0 ? Time.time + sure : -1f;
            if (sesli) LumaSes.Konus(metin);
        }

        void BalonuGizle()
        {
            balon.AddToClassList("gizli");
            balonYazisi = "";
            dusunuyor = false;
            if (luma != null) luma.Konusuyor = false;
        }

        void Update()
        {
            if (balon == null || balon.ClassListContains("gizli")) return;

            bool yaziyor = false;
            if (dusunuyor)
            {
                int nokta = 1 + (int)(Time.time * 3f) % 3;
                balonMetin.text = "Düşünüyorum" + new string('.', nokta);
            }
            else
            {
                int harf = Mathf.Min(balonYazisi.Length, (int)((Time.time - yaziBaslangic) * HarfHizi));
                yaziyor = harf < balonYazisi.Length;
                balonMetin.text = balonYazisi.Substring(0, harf);
                if (!yaziyor && !LumaSes.Konusuyor && gizlemeZamani < 0f) gizlemeZamani = Time.time + KalmaSuresi;
                if (gizlemeZamani > 0f && Time.time > gizlemeZamani && !LumaSes.Konusuyor) BalonuGizle();
            }
            if (luma != null) luma.Konusuyor = !dusunuyor && (yaziyor || LumaSes.Konusuyor);
        }

        // Balon her kare LUMA'nın başının üstüne (dünya → ekran → panel koordinatı); LUMA uçunca da izler
        // Bir sonuç/özet kartı açıkken balon kartın üstüne binmesin: gizlenir (LUMA yine sesli konuşur, rakamlar kartta)
        System.Collections.Generic.List<VisualElement> ozetKartlari;

        bool KartAcik()
        {
            if (ozetKartlari == null) return false;
            foreach (var k in ozetKartlari)
                if (!k.ClassListContains("gizli") && k.resolvedStyle.display != DisplayStyle.None) return true;
            return false;
        }

        void LateUpdate()
        {
            if (balon == null) return;
            bool oyunda = kokOge != null && (kokOge.ClassListContains("oyun-modu") || kokOge.ClassListContains("tahmin-modu"));
            bool gecmisAcik = !oyunda && sohbet != null && !sohbet.ClassListContains("gizli") &&
                              mesajlar != null && !mesajlar.ClassListContains("gizli");
            balon.style.visibility = KartAcik() || gecmisAcik ? Visibility.Hidden : Visibility.Visible;
            if (balon.ClassListContains("gizli")) return;

            // Serbest mod ve senaryolarda sağ altta sabit (yolu ve lambaları kapatmaz)
            balon.EnableInClassList("sabit", !oyunda);
            if (!oyunda)
            {
                balon.EnableInClassList("kucuk-sohbet", sohbet != null && sohbet.ClassListContains("gizli"));
                balon.style.left = StyleKeyword.Null;
                balon.style.top = StyleKeyword.Null;
                return;
            }
            balon.RemoveFromClassList("kucuk-sohbet");

            if (luma == null || balon.panel == null) return;
            var kamera = Camera.main;
            if (kamera == null) return;
            Vector3 ekran = kamera.WorldToScreenPoint(luma.BalonNoktasi);
            if (ekran.z < 0f) return; // kameranın arkasında
            Vector2 p = RuntimePanelUtils.ScreenToPanel(balon.panel, new Vector2(ekran.x, Screen.height - ekran.y));
            // Balon LUMA'nın tam üstünde ortalı açılır; ekranın dışına taşacaksa içeri kayar, kuyruk LUMA'yı
            // göstermeye devam eder. USS'te translate -40px: kutunun sol kenarı = left - 40.
            const float Kenar = 12f, Kayma = 40f;
            float panelGenislik = balon.panel.visualTree.layout.width;
            float kutu = balon.layout.width;
            float sol = kutu > 0f ? p.x - kutu / 2f : p.x - Kayma;
            if (kutu > 0f && panelGenislik > 0f) sol = Mathf.Clamp(sol, Kenar, Mathf.Max(Kenar, panelGenislik - kutu - Kenar));
            balon.style.left = sol + Kayma;
            balon.style.top = Mathf.Max(p.y, balon.layout.height + Kenar); // translate -100%: top = alt kenar
            if (balonKuyruk != null && kutu > 0f)
                balonKuyruk.style.left = Mathf.Clamp(p.x - sol - 10f, 14f, kutu - 30f);
        }

        // ---- Geçmiş listesi ----

        // Bir mesaj balonu ekler (asistan balonunun altında uygulanan komutlar etiket olarak) ve en alta kaydırır
        VisualElement Balon(SohbetRolu rol, string metin, IReadOnlyList<string> etiketler = null)
        {
            var b = new VisualElement();
            b.AddToClassList("balon");
            b.AddToClassList(rol == SohbetRolu.Kullanici ? "kullanici" : "asistan");
            var yazi = new Label(metin);
            yazi.AddToClassList("balon-metin");
            b.Add(yazi);
            if (etiketler != null && etiketler.Count > 0)
            {
                var satir = new VisualElement();
                satir.AddToClassList("etiketler");
                foreach (var e in etiketler)
                {
                    var etiket = new Label(e);
                    etiket.AddToClassList("eylem-etiketi");
                    satir.Add(etiket);
                }
                b.Add(satir);
            }
            mesajlar.Add(b);
            // Yerleşim hesaplandıktan sonra kaydır (aynı karede boyut henüz belli değil)
            mesajlar.schedule.Execute(() => mesajlar.ScrollTo(b)).StartingIn(30);
            return b;
        }
    }
}
