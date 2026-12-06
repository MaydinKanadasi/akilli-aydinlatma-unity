using UnityEditor;
using UnityEngine;

// Kenney CC0 modelleri (Assets/Models/Kenney): araç gövdeleri ve yol çevresi (evler, ağaçlar, çitler, çiçeklikler).
// Modeller farklı ölçek ve yönlerde gelebildiği için boyutlar çalışma anında değil, kurulumda sınır kutusundan
// (Renderer.bounds) ölçülüp hedef boyuta getirilir.
public static class CevreKurucu
{
    public const string AracKlasoru = "Assets/Models/Kenney/Araclar";
    public const string BanliyoKlasoru = "Assets/Models/Kenney/Banliyo";

    public static GameObject Model(string klasor, string ad)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{klasor}/{ad}.fbx");
        if (go == null) Debug.LogError($"[CevreKurucu] Model yok: {klasor}/{ad}.fbx");
        return go;
    }

    public static Bounds Sinirlar(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    // Araç modelini aracın altına gövde olarak ekler: önü +X'e (gidiş yönü) döner, boyu hedefUzunluk olur, tekerlekler
    // yola (y = 0) basar. Önü, adında "front" geçen alt nesnelerin (ön tekerlekler) konumundan bulunur. Aracın kendi
    // koordinatında sınır kutusunu döndürür (far ve stop camları buna göre yerleşir).
    public static Bounds AracGovdesiEkle(Transform arac, string model, float hedefUzunluk)
    {
        var kaynak = Model(AracKlasoru, model);
        var govde = (GameObject)PrefabUtility.InstantiatePrefab(kaynak, arac);
        govde.name = "Govde_" + model;
        govde.transform.localPosition = Vector3.zero;
        govde.transform.localRotation = Quaternion.identity;
        govde.transform.localScale = Vector3.one;

        float onZ = 0f;
        foreach (Transform c in govde.GetComponentsInChildren<Transform>(true))
            if (c != govde.transform && c.name.ToLowerInvariant().Contains("front")) onZ += c.localPosition.z;
        float uzunluk = Sinirlar(govde).size.z;
        float olcek = hedefUzunluk / Mathf.Max(uzunluk, 0.01f);
        govde.transform.localScale = Vector3.one * olcek;
        govde.transform.localRotation = Quaternion.Euler(0f, onZ >= 0f ? 90f : -90f, 0f); // önü +X

        // Ortala ve tekerlekleri yere bastır
        var b = Sinirlar(govde);
        Vector3 yerel = arac.InverseTransformPoint(b.center);
        govde.transform.localPosition -= new Vector3(yerel.x, 0f, yerel.z);
        b = Sinirlar(govde);
        govde.transform.localPosition -= new Vector3(0f, b.min.y - arac.position.y, 0f);
        b = Sinirlar(govde);
        return new Bounds(arac.InverseTransformPoint(b.center), b.size);
    }

    // Yol çevresi (6 Aralık): iki yanda ön bahçeli evler (bazılarının önünde çit), lamba tarafında büyük ağaçlar
    // (lambaların arasında), yaya tarafında küçük ağaçlar (ana kameradan yayaları örtmesin diye daha geride ve alçak),
    // kaldırım kenarlarında çiçeklikler. Sabit tohumla her kurulumda aynı sokak. kenar = yol yarı genişliği + kaldırım.
    static readonly string[] Evler =
    {
        "building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
        "building-type-f", "building-type-g", "building-type-h", "building-type-k", "building-type-l",
    };
    const float EvOlcegi = 7.5f, AgacOlcegi = 9f, KucukAgacOlcegi = 8f, CitOlcegi = 5f, CicekOlcegi = 4f;
    const float OnBahce = 9f; // kaldırım ile ev önü arası (m)

    public static void CevreKur(Transform kok, float kenar, float yolUzunlugu, float lambaAraligi)
    {
        var cevre = new GameObject("Cevre").transform;
        cevre.SetParent(kok, false);
        var r = new System.Random(2026);

        foreach (int taraf in new[] { 1, -1 }) // +1: lamba tarafı (+Z), -1: yaya tarafı (-Z)
        {
            for (float x = -30f; x <= yolUzunlugu + 30f; x += 15f + (float)r.NextDouble() * 4f)
            {
                var ev = Koy(cevre, Evler[r.Next(Evler.Length)], EvOlcegi, taraf > 0 ? 180f : 0f);
                float derinlik = Sinirlar(ev).size.z;
                ev.transform.position = new Vector3(x, 0f, taraf * (kenar + OnBahce + derinlik / 2f));
                if (r.NextDouble() < 0.5)
                {
                    var cit = Koy(cevre, "fence-1x4", CitOlcegi, 0f);
                    cit.transform.position = new Vector3(x, 0f, taraf * (kenar + OnBahce - 1.5f));
                }
            }

            // Ağaçlar: lambaların arasında (x = 15, 45, …) ve yolun iki ucunda
            for (float x = -lambaAraligi / 2f; x <= yolUzunlugu + lambaAraligi / 2f; x += lambaAraligi)
            {
                bool buyuk = taraf > 0;
                var agac = Koy(cevre, buyuk ? "tree-large" : "tree-small", buyuk ? AgacOlcegi : KucukAgacOlcegi,
                               (float)r.NextDouble() * 360f);
                float jitter = ((float)r.NextDouble() - 0.5f) * 4f;
                agac.transform.position = new Vector3(x + jitter, 0f, taraf * (kenar + (buyuk ? 1.8f : 3f)));
            }

            // Çiçeklikler: kaldırımın dış kenarında, ağaçların arasında
            for (float x = 0f; x <= yolUzunlugu; x += lambaAraligi)
            {
                var cicek = Koy(cevre, "planter", CicekOlcegi, 0f);
                cicek.transform.position = new Vector3(x + lambaAraligi * 0.25f, 0.15f, taraf * (kenar - 0.6f));
            }
        }
    }

    static GameObject Koy(Transform ebeveyn, string ad, float olcek, float yAcisi)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Model(BanliyoKlasoru, ad), ebeveyn);
        go.transform.localScale = Vector3.one * olcek;
        go.transform.rotation = Quaternion.Euler(0f, yAcisi, 0f);
        foreach (var rd in go.GetComponentsInChildren<Renderer>()) rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go;
    }

    // Batchmode: modellerin boyutunu ve merkezini yazar (yerleşimi ayarlamak için)
    public static void KomutSatirindanOlc()
    {
        foreach (var (klasor, adlar) in new[]
                 {
                     (AracKlasoru, new[] { "sedan", "hatchback-sports", "suv", "taxi", "van", "police" }),
                     (BanliyoKlasoru, new[] { "building-type-a", "building-type-b", "building-type-c", "building-type-d", "building-type-e",
                                              "building-type-f", "building-type-g", "building-type-h", "building-type-k", "building-type-l",
                                              "tree-large", "tree-small", "planter", "fence-low", "fence-1x4" }),
                 })
            foreach (var ad in adlar)
            {
                var m = Model(klasor, ad);
                if (m == null) continue;
                var go = (GameObject)Object.Instantiate(m);
                var b = Sinirlar(go);
                var mat = go.GetComponentInChildren<Renderer>()?.sharedMaterial;
                Debug.Log($"[CevreKurucu] {ad}: boyut {b.size.x:0.##} x {b.size.y:0.##} x {b.size.z:0.##}, " +
                          $"merkez {b.center.x:0.##},{b.center.y:0.##},{b.center.z:0.##}, ölçek {go.transform.localScale.x:0.##}, " +
                          $"alt nesne {go.transform.childCount}, malzeme {(mat != null ? mat.name + "/" + mat.shader.name : "yok")}");
                Object.DestroyImmediate(go);
            }
    }
}
