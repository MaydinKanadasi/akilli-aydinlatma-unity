using UnityEngine;

namespace AkilliAydinlatma
{
    // LUMA'nın sohbete tepkisi (salınma ve pervaneler Animator'daki elle yapılmış klipte; bu betik kökü taşır):
    //  - Düşünürken: amber gözler, ağız, anten ampulü ve alttaki ışık kısılıp nabız gibi atar; ağız daralır.
    //  - Cevap gelince: komut uygulandıysa birkaç saniye parlak ve geniş ağızla "güler", sonra normale döner.
    //  - Araç/yaya gönderilince yolun başına uçar, bir süre orada bekleyip yerine döner.
    //  - Konuşurken ağzı açılıp kapanır (cevap konuşma balonunda ve sesli; SohbetPaneli, LumaSes).
    // Işıma MaterialPropertyBlock ile değişir (paylaşılan LumaAmber malzemesi değişmez).
    public class LumaKontrol : MonoBehaviour
    {
        public enum Durum { Bekliyor, Dusunuyor, Mutlu }

        [SerializeField] Renderer[] amberParcalar;
        [SerializeField] Renderer[] pwmLedler;
        [SerializeField] Light isik;
        [SerializeField] Transform agiz;
        [SerializeField] Color isima = new Color(1f, 0.62f, 0.15f) * 4f;
        [SerializeField] SimulasyonYoneticisi sim;

        const float MutluSuresi = 3f;      // sn
        const float YoldaBekleme = 6f;     // sn: yolun başında kalma süresi (uçuş dahil)
        const float UcusYumusakligi = 1.2f; // SmoothDamp süresi: büyüdükçe uçuş yavaşlar
        const float YolunBasiX = 15f;      // m: yol girişi (0) ana kameranın kadrajı dışında, yarım lamba ilerisi

        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock mpb;
        Vector3 evKonumu, hedef, hiz;
        float donusZamani, mutluBitis, isikTemel;
        Vector3 agizTemel;
        float[] pwmYukseklik;
        bool hazir;
        bool kenarda; // oyun sırasında yolun kenarında bekler (yolu kapatmasın)
        Camera takipKamerasi;                        // null: ana kamera (oyun); menüde tur kamerası
        Vector3 ekranKonumu = OyunEkranKonumu;
        bool menude;                                 // menüde yüzü kameraya döner
        Quaternion evDonusu;
        float agizAcikligi;

        public Durum Hal { get; private set; }

        // Konuşurken (balonda yazı akarken ya da ses çalarken) ağız açılıp kapanır; SohbetPaneli her kare ayarlar
        public bool Konusuyor { get; set; }

        // Konuşma balonunun bağlandığı nokta: anten ampulünün biraz üstü (salınma dahil değil; balon titremesin)
        public Vector3 BalonNoktasi => transform.position + Vector3.up * (1.1f * transform.lossyScale.y);

        public void Baglan(Renderer[] amberParcalar, Light isik, Transform agiz, Color isima,
                           Renderer[] pwmLedler = null, SimulasyonYoneticisi sim = null)
        {
            this.amberParcalar = amberParcalar;
            this.pwmLedler = pwmLedler;
            this.isik = isik;
            this.agiz = agiz;
            this.isima = isima;
            this.sim = sim;
        }

        void Start() => Hazirla();

        void Hazirla()
        {
            if (hazir) return;
            evKonumu = transform.position;
            evDonusu = transform.rotation;
            hedef = evKonumu;
            isikTemel = isik != null ? isik.intensity : 0f;
            agizTemel = agiz != null ? agiz.localScale : Vector3.one;
            if (pwmLedler != null)
            {
                pwmYukseklik = new float[pwmLedler.Length];
                for (int i = 0; i < pwmLedler.Length; i++)
                    pwmYukseklik[i] = pwmLedler[i] != null ? pwmLedler[i].transform.localScale.y : 0.095f;
            }
            if (sim == null) sim = FindAnyObjectByType<SimulasyonYoneticisi>();
            hazir = true;
        }

        public void Dusun()
        {
            Hazirla();
            Hal = Durum.Dusunuyor;
        }

        public void Cevapladi(bool komutUygulandi)
        {
            Hazirla();
            Hal = komutUygulandi ? Durum.Mutlu : Durum.Bekliyor;
            mutluBitis = Time.time + MutluSuresi;
        }

        public void YolunBasinaUc()
        {
            Hazirla();
            hedef = new Vector3(YolunBasiX, evKonumu.y, evKonumu.z);
            donusZamani = Time.time + YoldaBekleme;
        }

        // Oyunda LUMA ekranın orta üstüne (yolun yukarısına) uçar: yolu ve lambaları kapatmaz, balonu da onu
        // izlediği için orta üstte kalır. Konum ana kameradan hesaplanır (ekran oranı değişse de aynı yer). Yere düşen
        // ışığı oyunda kapalı: oyuncunun yakmadığı bir yeri aydınlatmasın.
        public static readonly Vector3 OyunEkranKonumu = new Vector3(0.5f, 0.64f, 42f); // viewport x, y, uzaklık (m)

        // Giriş menüsünde LUMA, menü panelinin sağında kameraya yakın durur (büyük görünür) ve yüzü kameraya döner;
        // menü kapanınca (kamera null) evine uçar. Menü her kare çağırır: tur kamerası hareket ettikçe izler.
        public static readonly Vector3 MenuEkranKonumu = new Vector3(0.7f, 0.5f, 12f); // viewport x, y, uzaklık (m)

        public void MenudeKarsila(Camera kamera)
        {
            Hazirla();
            if (kamera == null)
            {
                if (!menude) return;
                menude = false;
                kenarda = false;
                takipKamerasi = null;
                ekranKonumu = OyunEkranKonumu;
                hedef = evKonumu;
                if (isik != null) isik.enabled = true;
                return;
            }
            menude = true;
            kenarda = true;
            takipKamerasi = kamera;
            ekranKonumu = MenuEkranKonumu;
            if (isik != null) isik.enabled = false; // yere düşen ışık menüde gereksiz
        }

        public void KenaraCekil(bool cekil)
        {
            Hazirla();
            menude = false;
            takipKamerasi = null;
            ekranKonumu = OyunEkranKonumu;
            kenarda = cekil;
            var kamera = Camera.main;
            hedef = cekil && kamera != null ? kamera.ViewportToWorldPoint(OyunEkranKonumu) : evKonumu;
            if (isik != null) isik.enabled = !cekil;
        }

        void Update()
        {
            if (!hazir) return;

            if (kenarda)
            {
                // Her kare yeniden: oyun açılırken ana kamera bir an kapalı olabilir (menünün tur kamerası)
                var kamera = takipKamerasi != null ? takipKamerasi : Camera.main;
                if (kamera != null) hedef = kamera.ViewportToWorldPoint(ekranKonumu);
            }
            else if (hedef != evKonumu && Time.time > donusZamani) hedef = evKonumu;
            transform.position = Vector3.SmoothDamp(transform.position, hedef, ref hiz, UcusYumusakligi);

            // Menüde yüzü (+Z) kameraya döner (yalnızca yatayda); dışında sahnedeki ilk duruşuna
            var bakis = evDonusu;
            if (menude && takipKamerasi != null)
            {
                var yon = takipKamerasi.transform.position - transform.position;
                yon.y = 0f;
                if (yon.sqrMagnitude > 0.01f) bakis = Quaternion.LookRotation(yon);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, bakis, 1f - Mathf.Exp(-4f * Time.deltaTime));

            if (Hal == Durum.Mutlu && Time.time > mutluBitis) Hal = Durum.Bekliyor;
            float k = Hal switch
            {
                Durum.Dusunuyor => 0.35f + 0.25f * Mathf.Sin(Time.time * 6f), // nabız
                Durum.Mutlu => 1.6f,
                _ => 1f,
            };
            IsimaUygula(isima * k);
            if (sim != null) PwmGoster(sim.ElKontrolLambalari ?? sim.State.Lamps);
            if (isik != null) isik.intensity = isikTemel * k;
            if (menude) Konusuyor = LumaSes.Konusuyor; // menüdeki karşılama balonsuz konuşur: ağız sese bağlı
            if (agiz != null && Konusuyor)
            {
                // Ses çalıyorsa ağız sesin şiddetiyle açılır (ElevenLabs); yalnızca yazı akıyorsa ya da yedek
                // sesteyse (ölçülemez) ~5 hece/sn sabit ritim. Ağız yüksekliği 1–3 kat arasında.
                float seviye = LumaSes.Seviye;
                float hedef = seviye > 0f ? seviye : seviye < 0f || !LumaSes.Konusuyor ? Mathf.Abs(Mathf.Sin(Time.time * 15f)) : 0f;
                agizAcikligi = Mathf.Lerp(agizAcikligi, hedef, 0.5f);
                float acik = agizAcikligi;
                agiz.localScale = new Vector3(agizTemel.x * 1.2f, agizTemel.y * (1f + 2f * acik), agizTemel.z);
            }
            else if (agiz != null)
                agiz.localScale = Hal switch
                {
                    Durum.Mutlu => new Vector3(agizTemel.x * 1.6f, agizTemel.y * 2.5f, agizTemel.z),
                    Durum.Dusunuyor => new Vector3(agizTemel.x * 0.5f, agizTemel.y, agizTemel.z),
                    _ => agizTemel,
                };
        }

        // Göğüsteki 5 LED çubuğunu 5 lambanın PWM yüzdesine göre ölçekler ve parlatır
        public void PwmGoster(int[] yuzdeler)
        {
            if (pwmLedler == null || yuzdeler == null) return;
            mpb ??= new MaterialPropertyBlock();
            Color sonuk = new Color(0.06f, 0.05f, 0.03f);
            Color parlak = isima * 1.15f;
            for (int i = 0; i < pwmLedler.Length && i < yuzdeler.Length; i++)
            {
                var r = pwmLedler[i];
                if (r == null) continue;
                float k = Mathf.Clamp01(yuzdeler[i] / 100f);
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColor, Color.Lerp(sonuk, parlak, k));
                r.SetPropertyBlock(mpb);

                float temelY = pwmYukseklik != null && i < pwmYukseklik.Length ? pwmYukseklik[i] : r.transform.localScale.y;
                var s = r.transform.localScale;
                r.transform.localScale = new Vector3(s.x, temelY * Mathf.Lerp(0.22f, 1f, k), s.z);
            }
        }

        void IsimaUygula(Color renk)
        {
            if (amberParcalar == null) return;
            mpb ??= new MaterialPropertyBlock();
            foreach (var r in amberParcalar)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionColor, renk);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
