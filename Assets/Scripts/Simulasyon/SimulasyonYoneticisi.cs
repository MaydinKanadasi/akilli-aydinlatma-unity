using System.Collections.Generic;
using UnityEngine;

namespace AkilliAydinlatma
{
    // Web'deki useMockSimulation.ts'in Unity karşılığı: nesneleri yürütür, enerjiyi biriktirir,
    // kontrol mantığının çıktısını lambalara uygular. Komutlar (Spawn, SetNight, SetPaused,
    // SetTimeScale, ResetEnergy) LLM asistanının araçlarıyla aynı adları taşır.
    //
    // ÇOKLU NESNE (29 Kasım, yalnızca Unity): yolda aynı anda birden çok araç ve yaya olabilir. Lambalar
    // KontrolMantigi.ComputeStateForAll ile hesaplanır (her lamba nesnelerin istediği en yüksek seviye; tek
    // nesnede web ile birebir aynı). Spawn yola yeni nesne ekler (eskisini silmez). Aynı türdeki nesneler
    // birbirinin içinden geçmez: arkadaki, öndekine takip mesafesinden fazla yaklaşamaz (sollama yok); yeni
    // nesne giriş doluysa yolun biraz gerisinden (eksi konumdan) başlar.
    public class SimulasyonYoneticisi : MonoBehaviour
    {
        [SerializeField] LambaKontrol[] lambalar;
        [SerializeField] SensorAlani[] sensorler;
        [SerializeField] Transform[] yayalar;  // görünüm havuzu: her yaya nesnesine bir model
        [SerializeField] Transform[] araclar;  // görünüm havuzu: her araç nesnesine bir model (farklı renkler)
        [SerializeField] OrtamGecisi ortam;    // gece/gündüz görünümü (ışık, gökyüzü)

        public const double AracTakipM = 9;    // iki aracın merkezleri arası en az (araç 4,2 m + ~5 m boşluk)
        public const double YayaTakipM = 1.5;

        // Yoldaki bir nesne ve onu izlemek için gereken ek bilgi (sensör ölçümü, görünüm modeli)
        sealed class YoldakiNesne
        {
            public TrackedObject Durum;
            public int GorselNo;
            public int SonSensor = -1;
            public double SonSensorZamani;
        }

        readonly List<YoldakiNesne> nesneler = new List<YoldakiNesne>(); // gönderilme sırasıyla
        readonly List<YoldakiNesne> siraliTampon = new List<YoldakiNesne>(); // Advance() sıralama tamponu
        readonly List<TrackedObject> nesneTampon = new List<TrackedObject>();
        SystemState onbellekDurum;
        bool durumKirli = true;

        // ---- Durum (web ile aynı başlangıç: gece, yol boş, 5x, çalışıyor) ----
        public bool IsNight { get; private set; } = true;
        public bool Paused { get; private set; }
        public int TimeScale { get; private set; } = 5;
        public double SmartWh { get; private set; }   // akıllı sistemin biriken tüketimi
        public double NormalWh { get; private set; }  // aynı sürede normal sistemin tüketimi
        public double SimTimeSec { get; private set; }

        void DurumuGuncelle()
        {
            if (!durumKirli) return;
            nesneTampon.Clear();
            for (int i = 0; i < nesneler.Count; i++) nesneTampon.Add(nesneler[i].Durum);
            onbellekDurum = KontrolMantigi.ComputeStateForAll(IsNight, nesneTampon);
            durumKirli = false;
        }

        // Yoldaki tüm nesneler (gönderilme sırasıyla) ve en son gönderilen (tek nesneli komutlar için)
        public IReadOnlyList<TrackedObject> Nesneler
        {
            get { DurumuGuncelle(); return nesneTampon; }
        }
        public TrackedObject? Nesne => nesneler.Count > 0 ? nesneler[nesneler.Count - 1].Durum : (TrackedObject?)null;
        public int NesneSayisi => nesneler.Count;

        // Sensörlerden ölçülen son hız: aynı nesnenin iki sensör arası mesafesi / geçen simülasyon süresi
        public double? OlculenHizKmh { get; private set; }

        public SystemState State
        {
            get { DurumuGuncelle(); return onbellekDurum; }
        }

        public void Baglan(LambaKontrol[] lambalar, SensorAlani[] sensorler, Transform[] yayalar, Transform[] araclar,
                           OrtamGecisi ortam)
        {
            this.lambalar = lambalar;
            this.sensorler = sensorler;
            this.yayalar = yayalar;
            this.araclar = araclar;
            this.ortam = ortam;
        }

        // Tek yaya/araç modeliyle (testler)
        public void Baglan(LambaKontrol[] lambalar, SensorAlani[] sensorler, Transform yaya, Transform arac,
                           OrtamGecisi ortam) =>
            Baglan(lambalar, sensorler, yaya != null ? new[] { yaya } : null, arac != null ? new[] { arac } : null, ortam);

        // Yürüyüş klibi (YayaYuru, 1 sn) bir döngüde iki adım atar; adım ≈ 0,7 m (bacak boyu 0,92 m,
        // açılar +20° / -25°) → döngü başına ≈ 1,4 m. Animator hızı = saniyedeki döngü sayısı.
        public const double YayaDonguBoyuM = 1.4;
        Animator[] yayaAnimatorleri;

        // Bacak salınımı yayanın ilerleyişiyle aynı hızda olsun (ayaklar yerde kaymasın):
        // hız (m/s) / döngü boyu × zaman çarpanı; duraklatınca 0 (yaya olduğu pozda donar)
        public static float YayaAnimasyonHizi(double speedKmh, int timeScale, bool paused) =>
            paused ? 0f : (float)(speedKmh / 3.6 / YayaDonguBoyuM * timeScale);

        void Start()
        {
            if (yayalar != null)
            {
                yayaAnimatorleri = new Animator[yayalar.Length];
                for (int i = 0; i < yayalar.Length; i++)
                    if (yayalar[i] != null) yayaAnimatorleri[i] = yayalar[i].GetComponent<Animator>();
            }
            OrtamiUygula(aninda: true);
            GorunumuGuncelle();
        }

        public const double MinHizKmh = 1;
        public const double MaksHizKmh = 200;

        public static double HiziSinirla(double speedKmh) =>
            double.IsFinite(speedKmh) ? System.Math.Clamp(speedKmh, MinHizKmh, MaksHizKmh) : MinHizKmh;

        // Enerji sıfırlanmadan hemen önce tetiklenir (senaryo özeti / geçiş bildirimi birikimi korusun)
        public event System.Action EnerjiSifirlanacak;

        // Ek hız çarpanı ("Bütün gece" modu 240 kat hızlandırır; arayüzdeki 1x/5x/10x'ten ayrı). Büyük adımlar
        // 1 sn'lik parçalara bölünür: takip mesafesi ve enerji toplamı doğru kalsın.
        public double DisCarpan { get; set; } = 1;

        // false iken Update() Advance() çağırmaz (ButunGece alt adımları kendi varış zamanlarına göre sürer)
        public bool OtomatikIlerle { get; set; } = true;

        // Oyun modu ("Sen mi akıllı sistem mi?"): doluyken lambalar akıllı sistemi değil oyuncuyu gösterir.
        // Enerji sayaçları (SmartWh) yine akıllı sistemi ölçer; oyunun kendi ölçümü OyunModu'nda.
        public int[] ElKontrolLambalari { get; set; }

        void Update()
        {
            if (!Paused && OtomatikIlerle)
            {
                double dt = Time.deltaTime * TimeScale * DisCarpan;
                while (dt > 1e-9)
                {
                    double adim = System.Math.Min(dt, 1.0);
                    Advance(adim);
                    dt -= adim;
                }
            }
            GorunumuGuncelle();
        }

        // ---- Komutlar ----

        int HavuzBoyu(ObjectType tur)
        {
            var havuz = tur == ObjectType.Car ? araclar : yayalar;
            return havuz != null && havuz.Length > 0 ? havuz.Length : 6; // modelsiz (testlerde) en fazla 6
        }

        // Yola yeni nesne ekler; tür hızdan belirlenir (Kural 6). Giriş boşsa 1. lambanın gerisinden (konum 0),
        // aynı türden bir nesne girişe takip mesafesinden yakınsa onun gerisinden başlar.
        // Aynı türden model kalmadıysa (havuz dolu) gönderilmez; false döner.
        readonly bool[] havuzDoluYazildi = new bool[2]; // ObjectType başına

        public bool Spawn(double speedKmh)
        {
            speedKmh = HiziSinirla(speedKmh);
            var tur = KontrolMantigi.ClassifyBySpeed(speedKmh);
            var kullanilan = new bool[HavuzBoyu(tur)];
            double konum = 0;
            double takip = (tur == ObjectType.Car ? AracTakipM : YayaTakipM) / ControllerConfig.Default.LampSpacingM;
            foreach (var n in nesneler)
            {
                if (n.Durum.Type != tur) continue;
                if (n.GorselNo < kullanilan.Length) kullanilan[n.GorselNo] = true;
                konum = System.Math.Min(konum, n.Durum.Position - takip);
            }
            int no = System.Array.IndexOf(kullanilan, false);
            if (no < 0)
            {
                // Senaryo havuz boşalana kadar her kare yeniden dener: uyarı her dolulukta bir kez yazılır
                // (her kare yazınca binlerce satır oluyordu; LUMA'nın görünmez senaryo hesabını da yavaşlatıyordu)
                if (!havuzDoluYazildi[(int)tur])
                    Debug.Log($"[Simulasyon] Yolda en fazla {kullanilan.Length} {(tur == ObjectType.Car ? "araç" : "yaya")} olabilir.");
                havuzDoluYazildi[(int)tur] = true;
                return false;
            }
            havuzDoluYazildi[(int)tur] = false;
            nesneler.Add(new YoldakiNesne { Durum = new TrackedObject(tur, speedKmh, konum), GorselNo = no });
            durumKirli = true;
            return true;
        }

        // Belirli bir konuma nesne koyar ("Tahmin Et!" sahneleri; takip mesafesine bakılmaz). Havuz doluysa false.
        public bool Yerlestir(double speedKmh, double position)
        {
            speedKmh = HiziSinirla(speedKmh);
            var tur = KontrolMantigi.ClassifyBySpeed(speedKmh);
            var kullanilan = new bool[HavuzBoyu(tur)];
            foreach (var n in nesneler)
                if (n.Durum.Type == tur && n.GorselNo < kullanilan.Length) kullanilan[n.GorselNo] = true;
            int no = System.Array.IndexOf(kullanilan, false);
            if (no < 0) return false;
            nesneler.Add(new YoldakiNesne { Durum = new TrackedObject(tur, speedKmh, position), GorselNo = no });
            durumKirli = true;
            return true;
        }

        // En son gönderilen nesnenin hızını değiştirir; tür de hıza göre yeniden belirlenir.
        // Tür değişirse (yaya ↔ araç) yeni türün havuzundan model alır.
        public void SetObjectSpeed(double speedKmh)
        {
            if (nesneler.Count == 0) return;
            speedKmh = HiziSinirla(speedKmh);
            var son = nesneler[nesneler.Count - 1];
            var tur = KontrolMantigi.ClassifyBySpeed(speedKmh);
            if (tur != son.Durum.Type)
            {
                var kullanilan = new bool[HavuzBoyu(tur)];
                foreach (var n in nesneler)
                    if (n != son && n.Durum.Type == tur && n.GorselNo < kullanilan.Length) kullanilan[n.GorselNo] = true;
                int no = System.Array.IndexOf(kullanilan, false);
                if (no < 0) return; // yeni türde boş model yok: hız değişmez
                son.GorselNo = no;
            }
            son.Durum = new TrackedObject(tur, speedKmh, son.Durum.Position);
            durumKirli = true;
        }

        public void SetNight(bool isNight, bool aninda = false)
        {
            IsNight = isNight;
            durumKirli = true;
            OrtamiUygula(aninda); // kurallar anında; görünüm varsayılan olarak yumuşak geçişle
        }

        public void SetPaused(bool paused) => Paused = paused;

        public void SetTimeScale(int scale) => TimeScale = scale >= 10 ? 10 : scale >= 5 ? 5 : scale >= 2 ? 2 : 1;

        public void ZamaniSifirla() => SimTimeSec = 0;

        public void ResetEnergy()
        {
            EnerjiSifirlanacak?.Invoke();
            SmartWh = 0;
            NormalWh = 0;
        }

        // Yolu boşaltır (senaryo/oyun başlarken)
        public void YoluTemizle()
        {
            nesneler.Clear();
            OlculenHizKmh = null;
            durumKirli = true;
        }

        // ---- Simülasyon adımı (web'deki advance() ile aynı sıra) ----

        // dt saniye ilerletir: önce o anki durumun gücü hesaplanır, sonra nesneler hareket eder
        public void Advance(double dt)
        {
            var now = State;

            // Öndekinden arkaya doğru: her nesne aynı türdeki öndekine takip mesafesinden fazla yaklaşamaz
            siraliTampon.Clear();
            siraliTampon.AddRange(nesneler);
            siraliTampon.Sort((a, b) => b.Durum.Position.CompareTo(a.Durum.Position));
            double? onArac = null, onYaya = null;
            foreach (var n in siraliTampon)
            {
                var o = n.Durum;
                double yeni = KontrolMantigi.NextPosition(o, dt);
                bool arac = o.Type == ObjectType.Car;
                double? on = arac ? onArac : onYaya;
                if (on.HasValue)
                {
                    double takip = (arac ? AracTakipM : YayaTakipM) / ControllerConfig.Default.LampSpacingM;
                    yeni = System.Math.Max(o.Position, System.Math.Min(yeni, on.Value - takip));
                }
                SensorleriKontrolEt(n, o.Position, yeni, dt);
                n.Durum = new TrackedObject(o.Type, o.SpeedKmh, yeni);
                if (arac) onArac = yeni; else onYaya = yeni;
            }
            // Son lambayı geçip uzaklaşan nesneler yoldan çıkar
            nesneler.RemoveAll(n => n.Durum.Position > KontrolMantigi.ExitPosition);
            durumKirli = true;

            SmartWh += now.PowerW * dt / 3600;
            NormalWh += now.NormalPowerW * dt / 3600;
            SimTimeSec += dt;
        }

        // Nesne bu adımda (eski, yeni] aralığında hangi sensör çizgilerini geçtiyse onları algılar;
        // hız aynı nesnenin art arda geçtiği iki sensörden ölçülür
        void SensorleriKontrolEt(YoldakiNesne n, double eski, double yeni, double dt)
        {
            if (yeni <= eski) return;
            for (int k = 0; k <= KontrolMantigi.LampCount; k++)
            {
                if (!(eski < k && k <= yeni)) continue;

                // Çizginin adım içinde tam geçildiği an (doğrusal ara değer)
                double t = SimTimeSec + (k - eski) / (yeni - eski) * dt;
                if (n.SonSensor >= 0 && t > n.SonSensorZamani)
                {
                    double metre = (k - n.SonSensor) * ControllerConfig.Default.LampSpacingM;
                    OlculenHizKmh = metre / (t - n.SonSensorZamani) * 3.6;
                }
                n.SonSensor = k;
                n.SonSensorZamani = t;

                if (sensorler != null)
                    foreach (var s in sensorler)
                        if (s != null && s.Konum == k) s.Algila();
            }
        }

        // ---- Görünüm ----

        void GorunumuGuncelle()
        {
            int[] yuzdeler = ElKontrolLambalari ?? State.Lamps;
            if (lambalar != null)
                for (int i = 0; i < lambalar.Length && i < yuzdeler.Length; i++)
                    if (lambalar[i] != null) lambalar[i].YuzdeUygula(yuzdeler[i]);

            HavuzuGuncelle(araclar, ObjectType.Car, null);
            HavuzuGuncelle(yayalar, ObjectType.Pedestrian, yayaAnimatorleri);
        }

        // Her nesne kendi modelinde (GorselNo); kullanılmayan modeller gizlenir
        void HavuzuGuncelle(Transform[] havuz, ObjectType tur, Animator[] animatorler)
        {
            if (havuz == null) return;
            for (int i = 0; i < havuz.Length; i++)
            {
                if (havuz[i] == null) continue;
                YoldakiNesne n = null;
                foreach (var x in nesneler)
                    if (x.Durum.Type == tur && x.GorselNo == i) { n = x; break; }
                bool gorunur = n != null;
                if (havuz[i].gameObject.activeSelf != gorunur) havuz[i].gameObject.SetActive(gorunur);
                if (!gorunur) continue;
                var p = havuz[i].position;
                // Dünya X = konum × lamba aralığı (1 birim = 1 m)
                havuz[i].position = new Vector3((float)(n.Durum.Position * ControllerConfig.Default.LampSpacingM), p.y, p.z);
                if (animatorler != null && i < animatorler.Length && animatorler[i] != null)
                    animatorler[i].speed = YayaAnimasyonHizi(n.Durum.SpeedKmh, TimeScale, Paused) * (float)DisCarpan;
            }
        }

        // Gece/gündüz görünümü OrtamGecisi'nde (EditMode testlerinde bağlı değildir).
        // Araç farları ortamın yumuşak geçişini beklemeden anında yanar/söner (tüm araç modellerinde).
        void OrtamiUygula(bool aninda)
        {
            if (ortam != null) ortam.Ayarla(IsNight, aninda);
            if (araclar == null) return;
            foreach (var a in araclar)
            {
                var farlar = a != null ? a.GetComponent<AracFarlari>() : null;
                if (farlar != null) farlar.Ayarla(IsNight);
            }
        }
    }
}
