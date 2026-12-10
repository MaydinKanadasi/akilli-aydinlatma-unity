using UnityEngine;

namespace AkilliAydinlatma
{
    // LumaSes'in sahnedeki gizli nesnesi: sesi çalan AudioSource ve /api/tts isteklerini yürüten coroutine'ler.
    // LumaSes ilk konuşmada kendisi oluşturur (sahne kurulumunda yok).
    public class LumaSesKaynagi : MonoBehaviour
    {
        public AudioSource Ses;

        void OnApplicationQuit() => LumaSes.Sustur();
    }
}
