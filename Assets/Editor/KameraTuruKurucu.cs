using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Sunum açılışındaki kamera turunun kamerası: Assets/Prefabs/KameraTuru.prefab (Camera + Animator).
// Tur, grafik dersi gereği Animation penceresinde ELLE girilen anahtar karelerle yapılır (kökün Position ve
// Rotation'ı); bu betik yalnızca kamerayı, boş ve döngüsüz bir klibi (KameraTuru, 60 kare/sn) ve Animator
// Controller'ı hazırlar. Turu oynatma/bitirme ve ana kameraya dönüş çalışma anında KameraTuru.cs'te.
//
// Kökün varsayılan duruşu (0, 0, 0) ve açısı 0: anahtar karelerdeki değerlerin hiçbiriyle aynı değil, böylece
// kayıt sırasında yazılan her değer anahtar kare oluşturur (aynı değer yazılınca Unity anahtar koymaz).
public static class KameraTuruKurucu
{
    public const string PrefabYolu = "Assets/Prefabs/KameraTuru.prefab";
    const string ControllerYolu = "Assets/Animations/KameraTuru.controller";
    public const string KlipYolu = "Assets/Animations/KameraTuru.anim";

    // Sahne kurulumu çağırır: prefab yoksa oluşturur, varsa olduğu gibi kullanır (klipteki anahtarlar korunur)
    public static GameObject Hazirla()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabYolu);
        return prefab != null ? prefab : Olustur();
    }

    [MenuItem("Akıllı Aydınlatma/Kamera Turu Prefabını Yeniden Oluştur")]
    static void MenudenYenidenOlustur()
    {
        if (File.Exists(PrefabYolu) && !EditorUtility.DisplayDialog("Kamera turu prefabı",
                "Kamera turu prefabı baştan oluşturulacak. Animasyon klibi ve Animator Controller korunur. Devam edilsin mi?",
                "Yeniden oluştur", "Vazgeç"))
            return;
        Olustur();
        Debug.Log($"[KameraTuruKurucu] Prefab oluşturuldu: {PrefabYolu}");
    }

    static GameObject Olustur()
    {
        var kok = new GameObject("KameraTuru");
        // Ana kamerayla aynı görüntü ayarları (SahneKurucu.KameraKur); tur dışında kapalıdır
        var kamera = kok.AddComponent<Camera>();
        kamera.fieldOfView = 60f;
        kamera.nearClipPlane = 0.3f;
        kamera.farClipPlane = 600f;
        kamera.clearFlags = CameraClearFlags.Skybox;
        kamera.backgroundColor = new Color(0.02f, 0.03f, 0.08f);
        kamera.enabled = false;
        var urpKamera = kamera.GetUniversalAdditionalCameraData();
        urpKamera.renderPostProcessing = true;
        urpKamera.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var animator = kok.AddComponent<Animator>();
        animator.runtimeAnimatorController = AnimasyonHazirla();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        // Animator prefabda açık (Animation penceresi kayıt için ister); çalışma anında KameraTuru yönetir

        Directory.CreateDirectory(Path.GetDirectoryName(PrefabYolu));
        var prefab = PrefabUtility.SaveAsPrefabAsset(kok, PrefabYolu);
        Object.DestroyImmediate(kok);
        AssetDatabase.SaveAssets();
        return prefab;
    }

    // Controller ve boş, döngüsüz KameraTuru klibi (varsayılan durum). Var olanlar korunur.
    static AnimatorController AnimasyonHazirla()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ControllerYolu));
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerYolu)
                         ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerYolu);
        if (controller.layers[0].stateMachine.states.Length > 0) return controller;

        var klip = AssetDatabase.LoadAssetAtPath<AnimationClip>(KlipYolu);
        if (klip == null)
        {
            klip = new AnimationClip { frameRate = 60f };
            var ayar = AnimationUtility.GetAnimationClipSettings(klip);
            ayar.loopTime = false; // tur bir kez oynar
            AnimationUtility.SetAnimationClipSettings(klip, ayar);
            AssetDatabase.CreateAsset(klip, KlipYolu);
        }
        controller.AddMotion(klip); // durum adı klibin adı: "KameraTuru"
        return controller;
    }
}
