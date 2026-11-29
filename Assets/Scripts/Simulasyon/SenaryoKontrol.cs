using UnityEngine;

namespace AkilliAydinlatma
{
    // Hazır senaryoları (Senaryolar.cs) her kare ilerletir. Arayüzdeki senaryo düğmeleri ve kamera turu kullanır.
    [RequireComponent(typeof(SimulasyonYoneticisi))]
    public class SenaryoKontrol : MonoBehaviour
    {
        SimulasyonYoneticisi sim;

        public SenaryoOynatici Oynatici { get; } = new SenaryoOynatici();

        void Awake() => sim = GetComponent<SimulasyonYoneticisi>();

        public void Baslat(Senaryo senaryo)
        {
            if (senaryo != null) Oynatici.Baslat(senaryo, sim);
        }

        public void Durdur() => Oynatici.Durdur();

        void Update() => Oynatici.Ilerle(sim);
    }
}
