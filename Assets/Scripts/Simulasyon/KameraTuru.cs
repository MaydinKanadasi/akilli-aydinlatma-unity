using UnityEngine;
using UnityEngine.UIElements;

namespace AkilliAydinlatma
{
    // Sunum açılışındaki kamera turu. Tur kamerasının hareketi elle girilmiş anahtar karelerdedir
    // (Assets/Animations/KameraTuru.anim, KameraTuru.prefab'ın Animator'ı); bu betik yalnızca oynatır:
    //  - Giriş menüsünden (GirisMenusu) ya da üst paneldeki "Kamera turu" düğmesiyle başlar (otomatikBasla
    //    menü gelince kapatıldı). Bitince Bitti olayı: menü kendini yeniden açar.
    //  - Tur boyunca: gece, zaman çarpanı 1x ve yola 50 km/s bir araç (lambalar kamera önünde sırayla yanar);
    //    ana kamera kapalı, arayüz gizli ("tur-modu" sınıfı), yalnızca "Turu atla" düğmesi görünür.
    //  - Klip bitince ya da atlanınca ana kameraya ve önceki zaman çarpanına döner. Klibin son anahtar karesi
    //    ana kameranın duruşuyla aynı olduğu için geçiş görünmez.
    // Klip boşsa (anahtar kare girilmemişse) tur başlamaz.
    public class KameraTuru : MonoBehaviour
    {
        [SerializeField] Camera turKamerasi;
        [SerializeField] Animator animator;
        [SerializeField] Camera anaKamera;
        [SerializeField] SimulasyonYoneticisi sim;
        [SerializeField] UIDocument arayuz;
        [SerializeField] bool otomatikBasla = false;

        const string DurumAdi = "KameraTuru"; // Animator'daki durum (klibin adı)
        const float TurAracHizi = 50f;        // km/s: 1x'te yolu ~13 sn'de geçer (tur 16 sn)

        VisualElement kok;
        int oncekiCarpan = 5;

        public bool Oynuyor { get; private set; }
        public event System.Action Bitti;

        public void Baglan(Camera turKamerasi, Animator animator, Camera anaKamera, SimulasyonYoneticisi sim, UIDocument arayuz)
        {
            this.turKamerasi = turKamerasi;
            this.animator = animator;
            this.anaKamera = anaKamera;
            this.sim = sim;
            this.arayuz = arayuz;
        }

        void Start()
        {
            kok = arayuz != null ? arayuz.rootVisualElement : null;
            if (kok != null)
            {
                var turDugmesi = kok.Q<Button>("kamera-turu");
                if (turDugmesi != null) turDugmesi.clicked += Baslat;
                var atla = kok.Q<Button>("tur-atla");
                if (atla != null) atla.clicked += Bitir;
            }
            if (turKamerasi != null) turKamerasi.enabled = false;
            if (animator != null) animator.enabled = false;
            if (otomatikBasla) Baslat();
        }

        bool KlipVar()
        {
            var controller = animator != null ? animator.runtimeAnimatorController : null;
            if (controller == null) return false;
            foreach (var klip in controller.animationClips)
                if (klip != null && !klip.empty && klip.length > 0f) return true;
            return false;
        }

        public void Baslat()
        {
            if (Oynuyor) return;
            if (!KlipVar())
            {
                Debug.Log("[KameraTuru] Klipte anahtar kare yok; tur atlandı.");
                return;
            }
            Oynuyor = true;
            if (sim != null)
            {
                var senaryo = sim.GetComponent<SenaryoKontrol>();
                if (senaryo != null) senaryo.Durdur(); // turun kendi aracı var
                oncekiCarpan = sim.TimeScale;
                sim.SetNight(true);
                sim.SetTimeScale(1);
                sim.Spawn(TurAracHizi);
            }
            if (anaKamera != null) anaKamera.enabled = false;
            turKamerasi.enabled = true;
            animator.enabled = true;
            animator.Play(DurumAdi, 0, 0f);
            kok?.AddToClassList("tur-modu");
        }

        public void Bitir()
        {
            if (!Oynuyor) return;
            Oynuyor = false;
            animator.enabled = false;
            turKamerasi.enabled = false;
            if (anaKamera != null) anaKamera.enabled = true;
            if (sim != null) sim.SetTimeScale(oncekiCarpan);
            kok?.RemoveFromClassList("tur-modu");
            Bitti?.Invoke();
        }

        void Update()
        {
            if (Oynuyor && animator.GetCurrentAnimatorStateInfo(0).normalizedTime >= 1f) Bitir();
        }
    }
}
