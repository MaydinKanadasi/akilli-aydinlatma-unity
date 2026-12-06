using System.Collections.Generic;
using System.IO;
using System.Linq;
using AkilliAydinlatma;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// "Akıllı Aydınlatma → Sahneyi Kur" menü komutu.
// Yol, kaldırımlar, 5 lamba, ay ışığı ve kamerayı koddan kurar ve Assets/Scenes/Sokak.unity olarak kaydeder.
// Her çalıştırmada sahne sıfırdan yeniden oluşturulur; elle yapılan değişiklikler bu sahnede kalıcı olmaz.
//
// Ölçek: 1 birim = 1 m. Yol X ekseni boyunca uzanır.
// Konum (lamba cinsinden) p ise dünyadaki X = p × LambaAraligi. 0 = yola giriş, 6 = çıkış (180 m).
public static class SahneKurucu
{
    // Web arayüzündeki controller.ts ile aynı değerler
    public const int LambaSayisi = 5;
    public const float LambaAraligi = 30f; // m

    // Yol ölçüleri (m)
    const float YolUzunlugu = (LambaSayisi + 1) * LambaAraligi; // 180 m
    const float YolGenisligi = 7f; // iki şerit
    const float KaldirimGenisligi = 3f;
    const float KaldirimYuksekligi = 0.15f;

    // Lamba ölçüleri (m)
    const float DirekYuksekligi = 8f;
    const float DirekZ = YolGenisligi / 2f + 1f; // direk, yolun +Z tarafındaki kaldırımda
    const float ArmaturZ = 1.5f; // armatür, kolla yolun üstüne uzanır

    // Spot ışık ayarları. Şiddet %100'deki değerdir; LambaKontrol PWM yüzdesiyle doğrusal ölçekler.
    // Işık 7,75 m yükseklikte; ters kare düşüşüyle yere ulaşan aydınlık şiddet / yükseklik² kadardır.
    // 26 Kasım: 110° / 25 m / 150'de iki lamba ortasındaki yaya (karşı kaldırım) %100 lambaya dikeyden
    // ~65° açıda ve ~18 m uzakta kalıyor, koninin dışında olduğu için hiç ışık almıyordu. Geniş koni ve
    // uzun menzil ("D" ayarı, kullanıcı Play'de M ile karşılaştırıp seçti): ışık havuzları birleşir, yaya
    // lambalar arasında da aydınlık kalır. Denenen ara ayar "M": 220 / 40 m / 150° / iç oran 0,7
    // (havuzlar daha belirgin, lamba ortasında yaya daha loş).
    const float IsikSiddeti = 250f;
    const float IsikMenzili = 45f;
    const float IsikAcisi = 165f;
    const float IsikIcOrani = 0.85f; // iç koni / dış koni: iç konide tam şiddet, kenara doğru yumuşak düşüş
    // %100'deki armatür parlaması (emission). HDR: 1'den büyük değerler bloom eşiğini (1) aşar ve
    // armatürün çevresine ışık taşar. PWM ile doğrusal ölçeklenir: %20'de 1 (hale yok denecek kadar),
    // %100'de 5 (belirgin hale). 20 denendi: haleler ışık havuzlarını örtüyordu.
    static readonly Color ArmaturIsimasi = new Color(1f, 0.85f, 0.6f) * 5f;

    // Araç farları (Spot Light, 0,7 m yükseklikte): sıcak beyaz, yola FarEgimi kadar eğik
    const float FarSiddeti = 250f;
    const float FarMenzili = 40f;
    const float FarAcisi = 50f;
    const float FarEgimi = 2.5f; // derece, aşağı
    static readonly Color FarRengi = new Color(1f, 0.95f, 0.85f);
    static readonly Color FarCamiIsimasi = new Color(1f, 0.95f, 0.85f) * 4f; // HDR, bloom ile parlar
    static readonly Color StopCamiIsimasi = new Color(1f, 0.05f, 0.03f) * 3f;

    // Son işlem (post-processing): URP Global Volume ile bloom ve tonemapping
    const string VolumeProfiliYolu = "Assets/Settings/SokakVolumeProfili.asset";
    const float BloomEsigi = 1f;     // bu parlaklığın üstündeki pikseller taşar
    const float BloomSiddeti = 0.8f;
    const float BloomYayilimi = 0.65f; // taşmanın ne kadar geniş yayılacağı (0–1)
    const float PozlamaEV = 1f; // ACES sahneyi koyulaştırır; +1 EV görüntüyü iki kat aydınlatır

    const string SahneYolu = "Assets/Scenes/Sokak.unity";
    const string MalzemeKlasoru = "Assets/Materials/Sahne";

    [MenuItem("Akıllı Aydınlatma/Sahneyi Kur")]
    public static void MenudenKur()
    {
        // Açık sahnede kaydedilmemiş değişiklik varsa önce kullanıcıya sor
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Kur();
        Debug.Log($"[SahneKurucu] Sahne kuruldu ve kaydedildi: {SahneYolu}");
    }

    // Terminalden: Unity -batchmode -quit -projectPath ... -executeMethod SahneKurucu.KomutSatirindanKur
    public static void KomutSatirindanKur()
    {
        Kur();
        Debug.Log($"[SahneKurucu] Batchmode: sahne kuruldu ve kaydedildi: {SahneYolu}");
    }

    static void Kur()
    {
        var malzeme = MalzemeleriHazirla();

        // Her seferinde boş bir sahneden başla: eski sahne tamamen silinmiş olur
        var sahne = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var kok = new GameObject("Sokak");

        ZeminKur(kok.transform, malzeme);
        YolKur(kok.transform, malzeme);
        var lambalar = LambalariKur(kok.transform, malzeme);
        var sensorler = SensorleriKur(kok.transform, malzeme);
        var (yaya, arac) = NesneleriKur(kok.transform, malzeme); // görünüm havuzları (çoklu nesne)
        var luma = LumaKur(kok.transform);
        var ay = AyIsigiKur(kok.transform);
        var anaKamera = KameraKur(kok.transform);
        var gokyuzu = GeceOrtamiAyarla(ay);
        GorselEfektleriKur(kok.transform);

        // Simülasyon yöneticisi, gece/gündüz geçişi ve arayüz
        var simGo = new GameObject("Simulasyon");
        simGo.transform.SetParent(kok.transform, false);
        var ortam = simGo.AddComponent<OrtamGecisi>();
        ortam.Baglan(ay, gokyuzu);
        var sim = simGo.AddComponent<SimulasyonYoneticisi>();
        sim.Baglan(lambalar, sensorler, yaya, arac, ortam);
        var arayuz = ArayuzKur(simGo, luma);
        var tur = KameraTuruKur(kok.transform, anaKamera, sim, arayuz);
        simGo.AddComponent<GirisMenusu>().Baglan(tur, anaKamera); // açılış ekranı

        Directory.CreateDirectory(Path.GetDirectoryName(SahneYolu));
        EditorSceneManager.SaveScene(sahne, SahneYolu);
        SahneyiDerlemeListesineEkle();
    }

    // ---------- Arayüz (UI Toolkit) ----------

    const string ArayuzKlasoru = "Assets/UI";

    // Ekran üstündeki arayüz şeridi: Arayuz.uxml + Arayuz.uss, tema Tema.tss. PanelSettings varlığı yoksa
    // oluşturulur, varsa ayarları her kurulumda yeniden yazılır (Inspector'dan değiştirilenler geri alınır).
    // Ölçekleme 1600 piksel genişliğe göre (1920 yazıları küçük bırakıyordu): dar pencerede şerit küçülür ama
    // ekrandan taşmaz (şerit ~1450 piksel).
    static UnityEngine.UIElements.UIDocument ArayuzKur(GameObject simGo, LumaKontrol luma)
    {
        string ayarYolu = $"{ArayuzKlasoru}/ArayuzPanelAyarlari.asset";
        var ayar = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>(ayarYolu);
        if (ayar == null)
        {
            ayar = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
            AssetDatabase.CreateAsset(ayar, ayarYolu);
        }
        ayar.themeStyleSheet = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.ThemeStyleSheet>($"{ArayuzKlasoru}/Tema.tss");
        ayar.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
        ayar.referenceResolution = new Vector2Int(1600, 900);
        ayar.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
        ayar.match = 0f; // genişliğe göre
        EditorUtility.SetDirty(ayar);
        AssetDatabase.SaveAssets();

        var belge = simGo.AddComponent<UnityEngine.UIElements.UIDocument>();
        belge.panelSettings = ayar;
        belge.visualTreeAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>($"{ArayuzKlasoru}/Arayuz.uxml");
        if (ayar.themeStyleSheet == null || belge.visualTreeAsset == null)
            Debug.LogError("[SahneKurucu] Arayüz dosyaları (Assets/UI/Tema.tss, Arayuz.uxml) yüklenemedi.");
        simGo.AddComponent<SenaryoKontrol>(); // hazır senaryolar (arayüzdeki düğmeler)
        simGo.AddComponent<SenaryoAnlatici>(); // LUMA'nın senaryo anlatımı ve senaryo sonu özet kartı
        simGo.AddComponent<ButunGece>();      // menüdeki "Bütün gece" modu ve özet ekranı
        simGo.AddComponent<OyunModu>();       // menüdeki "Sen mi akıllı sistem mi?" oyunu
        simGo.AddComponent<ArayuzPaneli>();
        simGo.AddComponent<SohbetPaneli>().Baglan(luma); // LUMA sohbet kutusu (sağ alt)
        return belge;
    }

    // Sunum açılışındaki kamera turu: prefab (anahtar kareler elle, KameraTuruKurucu) + oynatan KameraTuru.
    // Bileşen prefaba değil sahnedeki örneğe eklenir (sahne nesnelerine bağlanır).
    static KameraTuru KameraTuruKur(Transform kok, Camera anaKamera, SimulasyonYoneticisi sim, UnityEngine.UIElements.UIDocument arayuz)
    {
        var tur = (GameObject)PrefabUtility.InstantiatePrefab(KameraTuruKurucu.Hazirla(), kok);
        tur.name = "KameraTuru";
        var kontrol = tur.AddComponent<KameraTuru>();
        kontrol.Baglan(tur.GetComponent<Camera>(), tur.GetComponent<Animator>(), anaKamera, sim, arayuz);
        return kontrol;
    }

    // ---------- Sahne parçaları ----------

    static void ZeminKur(Transform kok, Dictionary<string, Material> m)
    {
        var zemin = Kutu("Zemin", kok, m["Zemin"]);
        zemin.transform.position = new Vector3(YolUzunlugu / 2f, -0.05f, 0f);
        // Kamera 48° aşağı baktığı için kadrajın üstü ~170 m ileriyi görür: zemin kenarı görünmesin diye geniş
        zemin.transform.localScale = new Vector3(600f, 0.1f, 600f);
    }

    static void YolKur(Transform kok, Dictionary<string, Material> m)
    {
        var yol = new GameObject("Yol").transform;
        yol.SetParent(kok, false);

        var asfalt = Kutu("Asfalt", yol, m["Asfalt"]);
        asfalt.transform.position = new Vector3(YolUzunlugu / 2f, 0.01f, 0f);
        asfalt.transform.localScale = new Vector3(YolUzunlugu, 0.02f, YolGenisligi);

        // Kaldırımlar: yolun iki yanında, biraz yüksek
        float kaldirimZ = YolGenisligi / 2f + KaldirimGenisligi / 2f;
        foreach (var (ad, z) in new[] { ("Kaldirim_Sol", kaldirimZ), ("Kaldirim_Sag", -kaldirimZ) })
        {
            var k = Kutu(ad, yol, m["Kaldirim"]);
            k.transform.position = new Vector3(YolUzunlugu / 2f, KaldirimYuksekligi / 2f, z);
            k.transform.localScale = new Vector3(YolUzunlugu, KaldirimYuksekligi, KaldirimGenisligi);
        }

        // Orta şerit çizgisi: 3 m çizgi, 3 m boşluk
        var cizgiler = new GameObject("SeritCizgileri").transform;
        cizgiler.SetParent(yol, false);
        const float cizgiBoyu = 3f, bosluk = 3f;
        int i = 0;
        for (float x = cizgiBoyu / 2f; x < YolUzunlugu; x += cizgiBoyu + bosluk, i++)
        {
            var c = Kutu($"Cizgi_{i + 1}", cizgiler, m["Cizgi"]);
            c.transform.position = new Vector3(x, 0.025f, 0f);
            c.transform.localScale = new Vector3(cizgiBoyu, 0.01f, 0.15f);
        }

        // Giriş ve çıkış çizgileri (konum 0 ve 6)
        foreach (var (ad, x) in new[] { ("GirisCizgisi", 0f), ("CikisCizgisi", YolUzunlugu) })
        {
            var c = Kutu(ad, yol, m["Cizgi"]);
            c.transform.position = new Vector3(x, 0.025f, 0f);
            c.transform.localScale = new Vector3(0.4f, 0.01f, YolGenisligi);
        }
    }

    static LambaKontrol[] LambalariKur(Transform kok, Dictionary<string, Material> m)
    {
        var lambalar = new GameObject("Lambalar").transform;
        lambalar.SetParent(kok, false);
        var kontroller = new LambaKontrol[LambaSayisi];

        for (int i = 1; i <= LambaSayisi; i++)
        {
            float x = i * LambaAraligi; // 30, 60, 90, 120, 150 m
            var lamba = new GameObject($"Lamba_{i}").transform;
            lamba.SetParent(lambalar, false);
            lamba.position = new Vector3(x, 0f, 0f);

            var direk = Silindir("Direk", lamba, m["Direk"]);
            direk.transform.position = new Vector3(x, DirekYuksekligi / 2f, DirekZ);
            direk.transform.localScale = new Vector3(0.2f, DirekYuksekligi / 2f, 0.2f); // silindir 2 birim boyunda

            // Direğin tepesinden yola uzanan kol
            float kolBoyu = DirekZ - ArmaturZ;
            var kol = Kutu("Kol", lamba, m["Direk"]);
            kol.transform.position = new Vector3(x, DirekYuksekligi, (DirekZ + ArmaturZ) / 2f);
            kol.transform.localScale = new Vector3(0.12f, 0.12f, kolBoyu);

            var armatur = Kutu("Armatur", lamba, m["Armatur"]);
            armatur.transform.position = new Vector3(x, DirekYuksekligi - 0.1f, ArmaturZ);
            armatur.transform.localScale = new Vector3(0.6f, 0.15f, 0.9f);

            // Aşağı bakan spot ışık; yumuşak gölgeli (5 spot gölgesi PC_RPAsset'teki 4096'lık alana sığar)
            var isikGo = new GameObject("Isik");
            isikGo.transform.SetParent(lamba, false);
            isikGo.transform.position = new Vector3(x, DirekYuksekligi - 0.25f, ArmaturZ);
            isikGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var isik = isikGo.AddComponent<Light>();
            isik.type = LightType.Spot;
            isik.color = new Color(1f, 0.85f, 0.6f); // sıcak beyaz
            isik.intensity = IsikSiddeti;
            isik.range = IsikMenzili;
            isik.spotAngle = IsikAcisi;
            isik.innerSpotAngle = IsikAcisi * IsikIcOrani;
            isik.shadows = LightShadows.Soft;
            isik.lightmapBakeType = LightmapBakeType.Realtime;

            // Işık şiddeti ve armatür parlaması simülasyonda PWM yüzdesine göre ayarlanır
            kontroller[i - 1] = lamba.gameObject.AddComponent<LambaKontrol>();
            kontroller[i - 1].Baglan(isik, armatur.GetComponent<Renderer>(), IsikSiddeti, ArmaturIsimasi);
        }
        return kontroller;
    }

    // Algılama çizgileri: yol girişinde (konum 0) ve her lambanın hizasında (konum 1..5)
    static SensorAlani[] SensorleriKur(Transform kok, Dictionary<string, Material> m)
    {
        var klasor = new GameObject("Sensorler").transform;
        klasor.SetParent(kok, false);
        var sensorler = new SensorAlani[LambaSayisi + 1];
        for (int k = 0; k <= LambaSayisi; k++)
        {
            var cizgi = Kutu($"Sensor_{k}", klasor, m["Sensor"]);
            cizgi.transform.position = new Vector3(k * LambaAraligi, 0.022f, 0f);
            cizgi.transform.localScale = new Vector3(0.5f, 0.01f, YolGenisligi);
            sensorler[k] = cizgi.AddComponent<SensorAlani>();
            sensorler[k].Baglan(k, cizgi.GetComponent<Renderer>());
        }
        return sensorler;
    }

    // Çoklu nesne için görünüm havuzları: her yaya/araç nesnesine bir model (SimulasyonYoneticisi atar, X'ini
    // günceller, kullanılmayanları gizler). İlk modellerin adı "Yaya" ve "Arac" (SahneOnizleme bunları arar).
    static readonly (string ad, Color renk)[] AracRenkleri =
    {
        ("Arac", new Color(0.75f, 0.12f, 0.12f)), ("Arac_Mavi", new Color(0.12f, 0.3f, 0.75f)),
        ("Arac_Beyaz", new Color(0.85f, 0.85f, 0.82f)), ("Arac_Sari", new Color(0.9f, 0.7f, 0.1f)),
        ("Arac_Yesil", new Color(0.15f, 0.5f, 0.25f)), ("Arac_Gri", new Color(0.35f, 0.37f, 0.4f)),
    };
    static readonly (string ad, Color renk)[] CeketRenkleri =
    {
        ("Yaya", new Color(0.95f, 0.55f, 0.15f)), ("Yaya_Mavi", new Color(0.2f, 0.45f, 0.9f)),
        ("Yaya_Yesil", new Color(0.25f, 0.7f, 0.35f)), ("Yaya_Mor", new Color(0.55f, 0.3f, 0.8f)),
        ("Yaya_Kirmizi", new Color(0.85f, 0.2f, 0.2f)), ("Yaya_Turkuaz", new Color(0.1f, 0.7f, 0.7f)),
    };

    static (Transform[] yayalar, Transform[] araclar) NesneleriKur(Transform kok, Dictionary<string, Material> m)
    {
        var klasor = new GameObject("Nesneler").transform;
        klasor.SetParent(kok, false);

        // Yaya: eklemli prefab (YayaKurucu; yürüyüş anahtar kareleri prefabın Animator'ında).
        // Direklerin karşısındaki kaldırımda yürür; prefabın yüzü +Z, 90° döndürülerek yürüyüş yönüne (+X) bakar.
        // Diğer yayalarda ceket malzemesi (prefabda "Yaya") başka renkle değiştirilir (sahnedeki örneğe yazılır).
        var yayalar = new Transform[CeketRenkleri.Length];
        for (int i = 0; i < yayalar.Length; i++)
        {
            var yaya = (GameObject)PrefabUtility.InstantiatePrefab(YayaKurucu.Hazirla(), klasor);
            yaya.name = i == 0 ? "Yaya" : $"Yaya_{i + 1}";
            yaya.transform.position = new Vector3(0f, KaldirimYuksekligi, -(YolGenisligi / 2f + KaldirimGenisligi / 2f));
            yaya.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            if (i > 0)
            {
                var ceket = Malzeme(CeketRenkleri[i].ad, CeketRenkleri[i].renk);
                foreach (var r in yaya.GetComponentsInChildren<Renderer>(true))
                    if (r.sharedMaterial != null && r.sharedMaterial.name == "Yaya") r.sharedMaterial = ceket;
            }
            yaya.SetActive(false);
            yayalar[i] = yaya.transform;
        }

        var araclar = new Transform[AracRenkleri.Length];
        for (int i = 0; i < araclar.Length; i++)
        {
            var kasa = i == 0 ? m["Arac"] : Malzeme(AracRenkleri[i].ad, AracRenkleri[i].renk, metalik: 0.4f, puruzsuzluk: 0.6f);
            var arac = AracKur(klasor, m, i == 0 ? "Arac" : $"Arac_{i + 1}", kasa);
            arac.SetActive(false);
            araclar[i] = arac.transform;
        }
        return (yayalar, araclar);
    }

    // Araç sağ şeritte +X yönünde gider: basit şekillerden kasa, kabin, tekerler (4,2 × 1,8 m, ~1,5 m yüksek).
    // Kök boş nesnedir ve yol seviyesinde durur (ölçeklenmez: altındaki ışıklar ve camlar bozulmasın);
    // simülasyon yalnızca kökün X'ini değiştirir. Önde iki far (Spot Light + parlayan cam), arkada stop camları;
    // gece yanar, gündüz söner (AracFarlari). Far ışıkları gölgesiz: sokak lambalarının gölge alanını paylaşmasın.
    static GameObject AracKur(Transform klasor, Dictionary<string, Material> m, string ad, Material kasa)
    {
        var arac = new GameObject(ad);
        arac.transform.SetParent(klasor, false);
        arac.transform.position = new Vector3(0f, 0f, -YolGenisligi / 4f);

        Parca(Kutu("Kasa_Sekil", arac.transform, kasa), new Vector3(0f, 0.6f, 0f), new Vector3(4.2f, 0.7f, 1.8f));
        Parca(Kutu("Kabin_Sekil", arac.transform, kasa), new Vector3(-0.2f, 1.22f, 0f), new Vector3(2.2f, 0.55f, 1.6f));
        foreach (float x in new[] { -1.35f, 1.35f })
            foreach (float z in new[] { -0.9f, 0.9f })
            {
                var teker = Silindir("Teker_Sekil", arac.transform, m["AracTeker"]);
                Parca(teker, new Vector3(x, 0.32f, z), new Vector3(0.64f, 0.12f, 0.64f));
                teker.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // silindirin ekseni yana (Z)
            }

        var farlar = new Light[2];
        var farCamlari = new Renderer[2];
        var stopCamlari = new Renderer[2];
        for (int i = 0; i < 2; i++)
        {
            float z = i == 0 ? 0.6f : -0.6f;
            string taraf = i == 0 ? "Sol" : "Sag"; // sürücüye göre: +X'e bakarken +Z soldadır
            var farCami = Kutu($"FarCami_{taraf}", arac.transform, m["AracFar"]);
            Parca(farCami, new Vector3(2.11f, 0.7f, z), new Vector3(0.04f, 0.18f, 0.38f));
            farCamlari[i] = farCami.GetComponent<Renderer>();
            var stopCami = Kutu($"StopCami_{taraf}", arac.transform, m["AracStop"]);
            Parca(stopCami, new Vector3(-2.11f, 0.7f, z * 1.08f), new Vector3(0.04f, 0.16f, 0.3f));
            stopCamlari[i] = stopCami.GetComponent<Renderer>();

            var farGo = new GameObject($"Far_{taraf}");
            farGo.transform.SetParent(arac.transform, false);
            farGo.transform.localPosition = new Vector3(2.16f, 0.7f, z);
            // +X'e bakar, FarEgimi kadar yola eğik (önce X ekseninde eğ, sonra Y'de +X'e çevir)
            farGo.transform.localRotation = Quaternion.Euler(FarEgimi, 90f, 0f);
            var far = farGo.AddComponent<Light>();
            far.type = LightType.Spot;
            far.color = FarRengi;
            far.intensity = FarSiddeti;
            far.range = FarMenzili;
            far.spotAngle = FarAcisi;
            far.innerSpotAngle = FarAcisi * 0.6f;
            far.shadows = LightShadows.None;
            farlar[i] = far;
        }

        var farKontrol = arac.AddComponent<AracFarlari>();
        farKontrol.Baglan(farlar, farCamlari, stopCamlari, FarCamiIsimasi, StopCamiIsimasi);
        farKontrol.Ayarla(gece: true); // simülasyon gece başlar
        return arac;
    }

    static void Parca(GameObject go, Vector3 yerelKonum, Vector3 olcek)
    {
        go.transform.localPosition = yerelKonum;
        go.transform.localScale = olcek;
    }

    // LLM asistanı LUMA: 2. ve 3. lambanın arasında (75 m), lamba başlarının (8 m) üstünde, kameraya bakarak
    // süzülür. 90 m'de ana kameradan 3. lambanın halesiyle üst üste biniyordu. 3 kat ölçek (~4 m): kamera
    // ~60 m uzakta, gerçek boyutta nokta kadar kalıyordu. Uçuşu Aşama 4'te kodla.
    // Sohbete tepkisi (düşünürken ışık, komutta uçuş) LumaKontrol'de; bileşen prefaba değil sahnedeki örneğe eklenir.
    static LumaKontrol LumaKur(Transform kok)
    {
        var luma = (GameObject)PrefabUtility.InstantiatePrefab(LumaKurucu.Hazirla(), kok);
        luma.name = "Luma";
        luma.transform.position = new Vector3(2.5f * LambaAraligi, 12f, -10f);
        luma.transform.rotation = Quaternion.Euler(0f, 180f, 0f); // yüzü (+Z) kameraya (-Z) döner
        luma.transform.localScale = Vector3.one * 3f;

        var t = luma.transform;
        var amber = new[] { "Govde/Bas/Goz_Sol_Sekil", "Govde/Bas/Goz_Sag_Sekil", "Govde/Bas/Agiz_Sekil",
                            "Govde/Bas/Ampul_Sekil", "Govde/IsikCikisi_Sekil" }
            .Select(yol => t.Find(yol)?.GetComponent<Renderer>()).Where(r => r != null).ToArray();
        var kontrol = luma.AddComponent<LumaKontrol>();
        kontrol.Baglan(amber, t.Find("Govde/Isik")?.GetComponent<Light>(), t.Find("Govde/Bas/Agiz_Sekil"),
                       LumaKurucu.Amber * 4f);
        if (amber.Length != 5) Debug.LogWarning($"[SahneKurucu] LUMA'nın amber parçalarından {amber.Length}/5 bulundu.");
        return kontrol;
    }

    static Light AyIsigiKur(Transform kok)
    {
        var ay = new GameObject("AyIsigi");
        ay.transform.SetParent(kok, false);
        // Gece ay, gündüz güneş: renk, şiddet ve açı OrtamGecisi'nde (GeceOrtamiAyarla gece değerlerini yazar)
        var isik = ay.AddComponent<Light>();
        isik.type = LightType.Directional;
        isik.shadows = LightShadows.Soft;
        RenderSettings.sun = isik;
        return isik;
    }

    static Camera KameraKur(Transform kok)
    {
        var kameraGo = new GameObject("Kamera") { tag = "MainCamera" };
        kameraGo.transform.SetParent(kok, false);
        // Yolun ortasına (90 m) çapraz yukarıdan bakar; 5 lambanın hepsi görünür.
        // Yukarıdan yan bakış (26 Kasım'da önizlemelerle seçildi): lambalar eşit aralıklı ve aynı boyda
        // görünür, kısılma düzeni yan yana okunur; ekranın üstü geliştirici paneline kalır.
        // Sinematik çapraz açılar Aşama 4'teki anahtar kareli kamera turunda.
        // Gölge mesafesi (PC_RPAsset, 200 m) kameranın en uzak lambaya uzaklığından büyük olmalı.
        kameraGo.transform.position = new Vector3(YolUzunlugu / 2f, 55f, -48f);
        kameraGo.transform.LookAt(new Vector3(YolUzunlugu / 2f, 0f, 2f));
        var kamera = kameraGo.AddComponent<Camera>();
        kamera.fieldOfView = 60f;
        kamera.nearClipPlane = 0.3f;
        kamera.farClipPlane = 600f;
        kamera.clearFlags = CameraClearFlags.Skybox; // gökyüzü: Gokyuzu.mat (Skybox/Procedural)
        kamera.backgroundColor = new Color(0.02f, 0.03f, 0.08f); // gökyüzü yoksa yedek renk
        // Son işlem (bloom, tonemapping) kamerada açık olmalı; ince direklerin kenarları için SMAA
        var urpKamera = kamera.GetUniversalAdditionalCameraData();
        urpKamera.renderPostProcessing = true;
        urpKamera.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        kameraGo.AddComponent<AudioListener>();
        return kamera;
    }

    // Sahnenin tamamına etki eden Global Volume. Profil varlık olarak kaydedilir; ayarlar her kurulumda
    // koddaki değerlere döner (Play'de Inspector'dan Bloom'u kapatmak gibi denemeler kalıcı olmaz).
    static void GorselEfektleriKur(Transform kok)
    {
        var go = new GameObject("GlobalVolume");
        go.transform.SetParent(kok, false);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1; // projenin varsayılan profilinin (bloom 0, tonemapping yok) üstünde
        volume.sharedProfile = VolumeProfiliHazirla();
    }

    static VolumeProfile VolumeProfiliHazirla()
    {
        var profil = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfiliYolu);
        if (profil == null)
        {
            profil = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profil, VolumeProfiliYolu);
        }

        // Bloom: eşiği aşan parlak pikseller (armatürler) çevresine yumuşak bir hale yayar
        var bloom = Bilesen<Bloom>(profil);
        bloom.threshold.Override(BloomEsigi);
        bloom.intensity.Override(BloomSiddeti);
        bloom.scatter.Override(BloomYayilimi);
        bloom.highQualityFiltering.Override(true);

        // Tonemapping: HDR parlaklıkları ekrana sığdırır; ACES film benzeri kontrast verir
        var ton = Bilesen<Tonemapping>(profil);
        ton.mode.Override(TonemappingMode.ACES);

        // Pozlama (exposure): fotoğraf makinesindeki gibi tüm görüntünün parlaklığı, EV cinsinden
        var renk = Bilesen<ColorAdjustments>(profil);
        renk.postExposure.Override(PozlamaEV);

        EditorUtility.SetDirty(profil);
        return profil;
    }

    // Profilde bileşen yoksa ekler (profil dosyasının içine alt varlık olarak); her zaman etkin bırakır
    static T Bilesen<T>(VolumeProfile profil) where T : VolumeComponent
    {
        if (!profil.TryGet(out T bilesen))
        {
            bilesen = profil.Add<T>();
            bilesen.name = typeof(T).Name;
            bilesen.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(bilesen, profil);
        }
        bilesen.active = true;
        EditorUtility.SetDirty(bilesen);
        return bilesen;
    }

    // Sahne gece açılır. Gökyüzü Unity'nin hazır Skybox/Procedural shader'ı: güneş yönü RenderSettings.sun'dan
    // gelir, atmosfer saçılmasını hesaplar. Ortam ışığı düz renk (Flat): geçişte her kare hesaplama gerektirmez.
    static Material GeceOrtamiAyarla(Light ay)
    {
        string yol = $"{MalzemeKlasoru}/Gokyuzu.mat";
        var gokyuzu = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (gokyuzu == null)
        {
            gokyuzu = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(gokyuzu, yol);
        }
        gokyuzu.SetFloat("_SunSize", 0.03f);
        gokyuzu.SetColor("_GroundColor", new Color(0.2f, 0.22f, 0.2f));
        OrtamGecisi.GeceDegerleriniYaz(gokyuzu, ay);
        EditorUtility.SetDirty(gokyuzu);

        RenderSettings.skybox = gokyuzu;
        RenderSettings.ambientMode = AmbientMode.Flat;
        return gokyuzu;
    }

    // ---------- Yardımcılar ----------

    static GameObject Kutu(string ad, Transform ebeveyn, Material malzeme) =>
        Ilkel(PrimitiveType.Cube, ad, ebeveyn, malzeme);

    static GameObject Silindir(string ad, Transform ebeveyn, Material malzeme) =>
        Ilkel(PrimitiveType.Cylinder, ad, ebeveyn, malzeme);

    internal static GameObject Ilkel(PrimitiveType tur, string ad, Transform ebeveyn, Material malzeme)
    {
        var go = GameObject.CreatePrimitive(tur);
        go.name = ad;
        go.transform.SetParent(ebeveyn, false);
        // Dekor nesnelerinde çarpışma gerekmiyor; sensör alanları Aşama 2'de ayrıca eklenecek
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = malzeme;
        return go;
    }

    // Malzemeler varlık (asset) olarak kaydedilir; yeniden kurulumda aynı dosyalar güncellenir
    static Dictionary<string, Material> MalzemeleriHazirla()
    {
        Directory.CreateDirectory(MalzemeKlasoru);
        return new Dictionary<string, Material>
        {
            ["Zemin"] = Malzeme("Zemin", new Color(0.12f, 0.16f, 0.1f)),
            ["Asfalt"] = Malzeme("Asfalt", new Color(0.18f, 0.18f, 0.2f), puruzsuzluk: 0.2f),
            ["Kaldirim"] = Malzeme("Kaldirim", new Color(0.45f, 0.44f, 0.42f)),
            ["Cizgi"] = Malzeme("Cizgi", new Color(0.9f, 0.9f, 0.85f)),
            ["Direk"] = Malzeme("Direk", new Color(0.25f, 0.27f, 0.3f), metalik: 0.6f, puruzsuzluk: 0.5f),
            ["Armatur"] = Malzeme("Armatur", new Color(0.9f, 0.85f, 0.7f), isima: ArmaturIsimasi),
            // Sensör çizgisi: emission açık ama siyah; algılayınca SensorAlani yeşile çevirir
            ["Sensor"] = Malzeme("Sensor", new Color(0.1f, 0.12f, 0.1f), isima: Color.black),
            ["Arac"] = Malzeme("Arac", new Color(0.75f, 0.12f, 0.12f), metalik: 0.4f, puruzsuzluk: 0.6f),
            ["AracTeker"] = Malzeme("AracTeker", new Color(0.05f, 0.05f, 0.05f), puruzsuzluk: 0.3f),
            // Far ve stop camları: emission açık; yanık/sönük AracFarlari'nda (gündüz siyah)
            ["AracFar"] = Malzeme("AracFar", new Color(0.85f, 0.85f, 0.8f), puruzsuzluk: 0.9f, isima: FarCamiIsimasi),
            ["AracStop"] = Malzeme("AracStop", new Color(0.4f, 0.03f, 0.03f), puruzsuzluk: 0.9f, isima: StopCamiIsimasi),
        };
    }

    // Yaya malzemeleri YayaKurucu'da; o da bu metodu kullanır
    internal static Material Malzeme(string ad, Color renk, float metalik = 0f, float puruzsuzluk = 0.1f, Color? isima = null)
    {
        string yol = $"{MalzemeKlasoru}/{ad}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[SahneKurucu] URP Lit shader bulunamadı. Proje URP ile mi açıldı?");
                shader = Shader.Find("Standard");
            }
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, yol);
        }

        mat.SetColor("_BaseColor", renk);
        mat.SetFloat("_Metallic", metalik);
        mat.SetFloat("_Smoothness", puruzsuzluk);
        if (isima.HasValue)
        {
            // Emission: armatürün kendi kendine parlaması (HDR; bloom GorselEfektleriKur'da)
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", isima.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SahneyiDerlemeListesineEkle()
    {
        AssetDatabase.SaveAssets();
        // Derlemeye yalnızca Sokak sahnesi girer
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SahneYolu, true) };
    }
}
