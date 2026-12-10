using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// macOS derlemesi (sunum için, editörsüz çalışır). Batchmode:
//   $U -batchmode -quit -projectPath . -executeMethod Derleyici.KomutSatirindanDerle -logFile <kayıt>
// Çıktı Builds/AkilliAydinlatma.app (Builds/ git dışında). Sahneler derleme listesinden (Sokak.unity).
// Uygulama adı (productName) bilerek değiştirilmez: değişirse persistentDataPath değişir ve LUMA'nın ses önbelleği
// (luma_ses/) ile kayıtlar yeni bir klasöre düşer.
// Simge: LUMA (Assets/UI/LumaIkon.png, sahneden çekilip köşeleri yuvarlatıldı). Derleme başarılıysa uygulama
// ~/Applications/Akıllı Aydınlatma.app olarak kopyalanır (Dock'taki simge oraya bakar; yeniden derlenince güncellenir).
public static class Derleyici
{
    public const string CiktiYolu = "Builds/AkilliAydinlatma.app";
    public const string IkonYolu = "Assets/UI/LumaIkon.png";
    public const string KurulumAdi = "Akıllı Aydınlatma.app";

    [MenuItem("Akıllı Aydınlatma/macOS Derlemesi Al")]
    static void MenudenDerle() => Derle();

    public static void KomutSatirindanDerle()
    {
        bool basarili = Derle();
        EditorApplication.Exit(basarili ? 0 : 1);
    }

    static bool Derle()
    {
        var ikon = AssetDatabase.LoadAssetAtPath<Texture2D>(IkonYolu);
        if (ikon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { ikon }, IconKind.Any); // varsayılan simge
        else Debug.LogWarning($"[Derleyici] Simge yok: {IkonYolu}");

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
        if (ozet.result != BuildResult.Succeeded) return false;
        UygulamalaraKopyala();
        return true;
    }

    // ~/Applications'a kopyala (ditto: paket izinleri ve öznitelikleriyle birlikte, eskisinin yerine)
    static void UygulamalaraKopyala()
    {
        string hedefKlasor = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Personal), "Applications");
        string hedef = Path.Combine(hedefKlasor, KurulumAdi);
        Directory.CreateDirectory(hedefKlasor);
        if (Directory.Exists(hedef)) Directory.Delete(hedef, true);
        var surec = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("/usr/bin/ditto", $"\"{Path.GetFullPath(CiktiYolu)}\" \"{hedef}\"")
        {
            UseShellExecute = false,
        });
        surec?.WaitForExit();
        Debug.Log($"[Derleyici] Kopyalandı: {hedef} (çıkış {surec?.ExitCode})");
    }
}
