using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// macOS derlemesi (sunum için, editörsüz çalışır). Batchmode:
//   $U -batchmode -quit -projectPath . -executeMethod Derleyici.KomutSatirindanDerle -logFile <kayıt>
// Çıktı Builds/AkilliAydinlatma.app (Builds/ git dışında). Sahneler derleme listesinden (Sokak.unity).
// Uygulama adı (productName) bilerek değiştirilmez: değişirse persistentDataPath değişir ve LUMA'nın ses önbelleği
// (luma_ses/) ile kayıtlar yeni bir klasöre düşer.
public static class Derleyici
{
    public const string CiktiYolu = "Builds/AkilliAydinlatma.app";

    [MenuItem("Akıllı Aydınlatma/macOS Derlemesi Al")]
    static void MenudenDerle() => Derle();

    public static void KomutSatirindanDerle()
    {
        bool basarili = Derle();
        EditorApplication.Exit(basarili ? 0 : 1);
    }

    static bool Derle()
    {
        var sahneler = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var secenekler = new BuildPlayerOptions
        {
            scenes = sahneler,
            locationPathName = CiktiYolu,
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None,
        };
        var rapor = BuildPipeline.BuildPlayer(secenekler);
        var ozet = rapor.summary;
        Debug.Log($"[Derleyici] Sonuç: {ozet.result}, süre {ozet.totalTime.TotalSeconds:0} sn, boyut {ozet.totalSize / (1024f * 1024f):0.0} MB, " +
                  $"hata {ozet.totalErrors}, uyarı {ozet.totalWarnings}, çıktı {CiktiYolu}, sahneler: {string.Join(", ", sahneler)}");
        return ozet.result == BuildResult.Succeeded;
    }
}
