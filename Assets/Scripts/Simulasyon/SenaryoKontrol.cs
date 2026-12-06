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

        // Çalışan bir senaryo durdurulunca yol da hemen temizlenir ve LUMA susar (yalnızca yeni araç göndermeyi
        // kesmek yetmiyordu: 5x'te araçların çoğu zaten yolda olduğu için düğme çalışmıyormuş gibi görünüyordu).
        // Senaryo yokken elle gönderilen araçlara dokunmaz.
        public void Durdur()
        {
            bool vardi = Oynatici.Aktif != null;
            Oynatici.Durdur();
            if (!vardi) return;
            sim.YoluTemizle();
            LumaSes.Sustur();
        }

        void Update() => Oynatici.Ilerle(sim);
    }
}
