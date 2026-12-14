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

        // Enerji ve süre sıfırdan, senaryonun kendi zaman çarpanıyla (menüdeki kart ve LUMA'nın "start_scenario" komutu)
        public void SifirdanBaslat(Senaryo senaryo)
        {
            if (senaryo == null) return;
            sim ??= GetComponent<SimulasyonYoneticisi>();
            sim.ResetEnergy();
            sim.ZamaniSifirla();
            sim.SetTimeScale(senaryo.VarsayilanCarpan);
            sim.SetPaused(false);
            Oynatici.Baslat(senaryo, sim);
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
