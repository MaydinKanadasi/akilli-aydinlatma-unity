using System;
using UnityEngine;

namespace AkilliAydinlatma
{
    // Oyunlar için hafif, prosedürel ses efektleri (lamba tıkı, doğru/yanlış, geri sayım, seviye sonu).
    // Harici ses dosyası ya da API kredisi gerektirmez; klipler ilk kullanımda bir kez üretilip önbellekte
    // tutulur ve çıkışta serbest bırakılır. LumaSes.Acik kapalıysa efektler de çalmaz.
    public static class OyunEfektleri
    {
        public const int OrnekHizi = 22050;

        static AudioSource ses;
        static bool cikisBagli;
        static AudioClip acKlip, kisKlip, dogruKlip, yanlisKlip, bipKlip, baslaKlip, zaferKlip, uzgunKlip;

        public static void LambaAc() => Cal(ref acKlip, "SfxAc", () => NotalarUret(0.48f, (523.25f, 0.045f), (783.99f, 0.065f)));
        public static void LambaKis() => Cal(ref kisKlip, "SfxKis", () => NotalarUret(0.42f, (440f, 0.04f), (329.63f, 0.06f)));
        public static void Dogru() => Cal(ref dogruKlip, "SfxDogru", () => NotalarUret(0.55f, (523.25f, 0.08f), (659.25f, 0.08f), (783.99f, 0.16f)));
        public static void Yanlis() => Cal(ref yanlisKlip, "SfxYanlis", () => NotalarUret(0.48f, (329.63f, 0.11f), (261.63f, 0.17f)));
        public static void GeriSayim(bool basla)
        {
            if (basla) Cal(ref baslaKlip, "SfxBasla", () => NotalarUret(0.55f, (880f, 0.18f)));
            else Cal(ref bipKlip, "SfxBip", () => NotalarUret(0.45f, (659.25f, 0.09f)));
        }

        public static void Zafer(bool basarili)
        {
            if (basarili)
                Cal(ref zaferKlip, "SfxZafer", () => NotalarUret(0.55f, (523.25f, 0.09f), (659.25f, 0.09f), (783.99f, 0.09f), (1046.5f, 0.22f)));
            else
                Cal(ref uzgunKlip, "SfxUzgun", () => NotalarUret(0.45f, (392f, 0.11f), (329.63f, 0.11f), (261.63f, 0.18f)));
        }

        // Ardışık yumuşak sinüs notaları üretir (kırpma yok, başta ve sonda çıtlama önleyici zarf)
        public static float[] NotalarUret(float sesDuzeyi, params (float frekansHz, float sureSn)[] notalar)
        {
            int toplamOrnek = 0;
            foreach (var n in notalar) toplamOrnek += Math.Max(1, (int)(n.sureSn * OrnekHizi));
            var veri = new float[toplamOrnek];
            int konum = 0;
            foreach (var (frek, sure) in notalar)
            {
                int adet = Math.Max(1, (int)(sure * OrnekHizi));
                int giris = Math.Max(1, Math.Min(adet / 6, (int)(0.008f * OrnekHizi)));
                for (int i = 0; i < adet && konum + i < toplamOrnek; i++)
                {
                    float t = i / (float)OrnekHizi;
                    float ilerleme = i / (float)adet;
                    // Yumuşak giriş + üstel sönümleme (çan/marimba benzeri tını)
                    float zarf = (i < giris ? i / (float)giris : 1f) * Mathf.Pow(1f - ilerleme, 1.3f);
                    float temel = Mathf.Sin(2f * Mathf.PI * frek * t);
                    float harmonik = 0.25f * Mathf.Sin(4f * Mathf.PI * frek * t);
                    veri[konum + i] = Mathf.Clamp((temel + harmonik) * zarf * sesDuzeyi, -1f, 1f);
                }
                konum += adet;
            }
            return veri;
        }

        static void Cal(ref AudioClip klip, string ad, Func<float[]> uret)
        {
            if (!LumaSes.Acik || !Application.isPlaying) return;
            if (klip == null)
            {
                float[] veri = uret();
                klip = AudioClip.Create(ad, veri.Length, 1, OrnekHizi, false);
                klip.SetData(veri, 0);
            }
            KaynakHazirla().PlayOneShot(klip);
        }

        static AudioSource KaynakHazirla()
        {
            if (ses != null) return ses;
            var go = new GameObject("OyunEfektleri") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            ses = go.AddComponent<AudioSource>();
            ses.playOnAwake = false;
            ses.spatialBlend = 0f;
            if (!cikisBagli)
            {
                cikisBagli = true;
                Application.quitting += Temizle;
            }
            return ses;
        }

        static void Temizle()
        {
            YokEt(ref acKlip);
            YokEt(ref kisKlip);
            YokEt(ref dogruKlip);
            YokEt(ref yanlisKlip);
            YokEt(ref bipKlip);
            YokEt(ref baslaKlip);
            YokEt(ref zaferKlip);
            YokEt(ref uzgunKlip);
        }

        static void YokEt(ref AudioClip klip)
        {
            if (klip == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(klip);
            else UnityEngine.Object.DestroyImmediate(klip);
            klip = null;
        }
    }
}
