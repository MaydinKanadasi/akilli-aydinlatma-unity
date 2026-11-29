using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AkilliAydinlatma
{
    // LUMA'nın sesi: macOS'un yerleşik konuşma motoru (/usr/bin/say) ve Türkçe "Yelda" sesi. Ücretsiz, internetsiz;
    // sunum Mac'te yapıldığı için yeterli (Windows/WebGL'de sessizce hiçbir şey yapmaz).
    // Metin geçici dosyadan okunur (say -f): komut satırında tırnak/özel karakter sorunu olmaz.
    // Yelda yoksa (Sistem Ayarları → Erişilebilirlik → Seslendirilen İçerik → Sistem sesi'nden indirilir) say
    // varsayılan sesle okur.
    public static class LumaSes
    {
        public const string Ses = "Yelda";
        const int Hiz = 190; // kelime/dk (varsayılan ~175; LUMA biraz canlı konuşsun)
        const string AcikAnahtari = "LumaSesAcik";

        static Process surec;

        public static bool Destekleniyor =>
#if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
            File.Exists("/usr/bin/say");
#else
            false;
#endif

        // Kullanıcının tercihi (arayüzdeki ses düğmesi); oturumlar arasında saklanır
        public static bool Acik
        {
            get => PlayerPrefs.GetInt(AcikAnahtari, 1) == 1;
            set { PlayerPrefs.SetInt(AcikAnahtari, value ? 1 : 0); if (!value) Sustur(); }
        }

        public static bool Konusuyor
        {
            get
            {
                try { return surec != null && !surec.HasExited; }
                catch (InvalidOperationException) { return false; }
            }
        }

        public static void Konus(string metin)
        {
            Sustur();
            if (!Acik || !Destekleniyor || string.IsNullOrWhiteSpace(metin)) return;
            try
            {
                string dosya = Path.Combine(Application.temporaryCachePath, "luma_ses.txt");
                File.WriteAllText(dosya, metin, new UTF8Encoding(false));
                surec = Process.Start(new ProcessStartInfo
                {
                    FileName = "/usr/bin/say",
                    Arguments = $"-v {Ses} -r {Hiz} -f \"{dosya}\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[LumaSes] Konuşma başlatılamadı: {e.Message}");
                surec = null;
            }
        }

        public static void Sustur()
        {
            try
            {
                if (surec != null && !surec.HasExited) surec.Kill();
            }
            catch (InvalidOperationException) { /* süreç zaten bitmiş */ }
            surec?.Dispose();
            surec = null;
        }
    }
}
