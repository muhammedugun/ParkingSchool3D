using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Park halindeki araçları (Yapılacaklar 4.6) üretir:
///  1) Boya varyantları: CarKit'in colormap dokusunun yalnızca kaporta boyası hücreleri farklı renklerle yeniden boyanır
///     (cam, lastik, plastik ve far hücrelerine dokunulmaz). Her renk için bir doku ve bir materyal çıkar.
///  2) Boya paleti (ParkedCarPalette) ve araç havuzu (ParkedCarSet).
///  3) Her model için park halinde araç prefab'ı: sedan, hatchback-sports, suv, delivery, sedan-sports (oyuncu araçlarının
///     renk varyantları) ve taxi, suv-luxury, van (ek araçlar).
///  4) ParkedSpot_Random: seviyeye bırakılan rastgele araç noktası (ParkedCarSpawner).
///
/// Menü: Parking School > Level > Build Parked Cars
///
/// Yeniden çalıştırmak güvenlidir: prefab'lar aynı yolda ve aynı GUID ile güncellenir, palet ve havuzdaki elle
/// değiştirilmiş ağırlıklar korunur, mevcut materyallerin elle yapılan ayarları ezilmez (yalnızca doku bağlantısı yenilenir).
/// Sonda BlobShadowBuilder.Apply() çağrılır, böylece yeniden üretilen prefab'larda gölge kaybolmaz.
///
/// Boya hücreleri (colormap.png, 512x512, 32 piksellik hücreler): her renk bir çift sütundur; soldaki hücre düz renk,
/// sağdaki hücre yukarıdan aşağıya koyulaşan gradyandır. Araçlar gradyan sütunlarını kullanır: kırmızı 13, yeşil 7,
/// sarı 9, mavi 15 (satır 8-11). Gri/antrasit (cam, tampon, lastik) ve diğer hücreler değişmez.
/// </summary>
public static class ParkedCarBuilder
{
    private const string ModelRoot = "Assets/ThirdParty/Kenney/CarKit/Models/FBX format/";
    private const string ColormapPath = ModelRoot + "Textures/colormap.png";
    private const string PaintRoot = "Assets/Materials/Cars/Paints";
    private const string PrefabRoot = "Assets/Prefabs/Level/ParkedCars";
    private const string DataRoot = "Assets/ScriptableObjects";
    private const string PalettePath = DataRoot + "/ParkedCarPalette.asset";
    private const string SetPath = DataRoot + "/ParkedCarSet_Default.asset";

    private const int CellSize = 32;
    private const int PaintRowStart = 8;
    private const int PaintRowCount = 4;
    private static readonly int[] PaintColumns = { 7, 9, 13, 15 };

    /// <summary>Çarpışma kutusunun zeminden kaldırıldığı miktar (m). Alt kenar zemine sürtünmesin.</summary>
    private const float GroundClearance = 0.06f;

    private struct PaintDef
    {
        public string name;
        public Color color;
        public float weight;

        public PaintDef(string name, Color color, float weight)
        {
            this.name = name;
            this.color = color;
            this.weight = weight;
        }
    }

    private struct CarDef
    {
        public string model;
        public string prefabName;
        public bool randomPaint;
        public float weight;

        public CarDef(string model, string prefabName, bool randomPaint, float weight)
        {
            this.model = model;
            this.prefabName = prefabName;
            this.randomPaint = randomPaint;
            this.weight = weight;
        }
    }

    // Sakin renkler (beyaz, gri, antrasit) sık, canlı renkler seyrek çıkar.
    private static readonly PaintDef[] Paints =
    {
        new PaintDef("White", new Color(0.95f, 0.95f, 0.93f), 1.4f),
        new PaintDef("Gray", new Color(0.62f, 0.64f, 0.70f), 1.2f),
        new PaintDef("Graphite", new Color(0.28f, 0.29f, 0.34f), 1.0f),
        new PaintDef("Red", new Color(0.86f, 0.25f, 0.22f), 1.0f),
        new PaintDef("Blue", new Color(0.24f, 0.52f, 0.92f), 1.0f),
        new PaintDef("Green", new Color(0.30f, 0.72f, 0.42f), 0.8f),
        new PaintDef("Yellow", new Color(1.00f, 0.78f, 0.20f), 0.7f),
        new PaintDef("Orange", new Color(1.00f, 0.52f, 0.18f), 0.7f),
        new PaintDef("Teal", new Color(0.28f, 0.76f, 0.70f), 0.7f),
        new PaintDef("Purple", new Color(0.60f, 0.42f, 0.88f), 0.6f)
    };

    // Taksi her zaman kendi sarısında kalır (randomPaint = false).
    private static readonly CarDef[] Cars =
    {
        new CarDef("sedan", "Parked_Sedan", true, 1.5f),
        new CarDef("hatchback-sports", "Parked_HatchbackSports", true, 1.5f),
        new CarDef("suv", "Parked_Suv", true, 1.2f),
        new CarDef("delivery", "Parked_Delivery", true, 0.5f),
        new CarDef("sedan-sports", "Parked_SedanSports", true, 0.6f),
        new CarDef("taxi", "Parked_Taxi", false, 0.6f),
        new CarDef("suv-luxury", "Parked_SuvLuxury", true, 0.8f),
        new CarDef("van", "Parked_Van", true, 0.8f)
    };

    // ============================================================================================ MENÜ

    [MenuItem("Parking School/Level/Build Parked Cars")]
    public static void BuildAll()
    {
        if (!File.Exists(ColormapPath))
        {
            Debug.LogError("ParkedCarBuilder: colormap dokusu bulunamadı: " + ColormapPath);
            return;
        }

        Material template = FindTemplateMaterial();
        if (template == null)
        {
            Debug.LogError("ParkedCarBuilder: şablon materyal bulunamadı (sedan.fbx).");
            return;
        }

        EnsureFolder(PaintRoot);
        EnsureFolder(PrefabRoot);
        EnsureFolder(DataRoot);

        // --- 1) Boya dokuları ve materyalleri
        Color32[] source;
        int width, height;
        ReadColormap(out source, out width, out height);

        var paintMaterials = new List<Material>();
        foreach (PaintDef def in Paints)
        {
            Texture2D tex = EnsureVariantTexture(source, width, height, def);
            paintMaterials.Add(EnsurePaintMaterial(def, tex, template));
        }

        // --- 2) Palet (elle değiştirilmiş ağırlıklar korunur)
        var palette = LoadOrCreate<ParkedCarPalette>(PalettePath);
        var oldPaintWeights = new Dictionary<string, float>();
        foreach (ParkedCarPalette.Paint p in palette.Paints)
        {
            if (!string.IsNullOrEmpty(p.name)) oldPaintWeights[p.name] = p.weight;
        }

        var paintList = new List<ParkedCarPalette.Paint>();
        for (int i = 0; i < Paints.Length; i++)
        {
            float weight;
            if (!oldPaintWeights.TryGetValue(Paints[i].name, out weight)) weight = Paints[i].weight;
            paintList.Add(new ParkedCarPalette.Paint { name = Paints[i].name, material = paintMaterials[i], weight = weight });
        }

        palette.SetPaints(paintList.ToArray());
        EditorUtility.SetDirty(palette);

        // --- 3) Araç prefab'ları
        var set = LoadOrCreate<ParkedCarSet>(SetPath);
        var oldCarWeights = new Dictionary<string, float>();
        foreach (ParkedCarSet.Entry e in set.Cars)
        {
            if (e.prefab != null) oldCarWeights[e.prefab.name] = e.weight;
        }

        var entries = new List<ParkedCarSet.Entry>();
        var report = new List<string>();
        foreach (CarDef def in Cars)
        {
            ParkedCar prefab = BuildCarPrefab(def, palette);
            if (prefab == null) continue;

            float weight;
            if (!oldCarWeights.TryGetValue(prefab.name, out weight)) weight = def.weight;
            entries.Add(new ParkedCarSet.Entry { prefab = prefab, weight = weight });
            report.Add(def.prefabName);
        }

        set.Configure(palette, entries.ToArray());
        EditorUtility.SetDirty(set);

        // --- 4) Rastgele araç noktası
        BuildSpotPrefab(set);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Prefab'lar yeniden üretildiği için gölgeleri yeniden ekle.
        BlobShadowBuilder.Apply();

        Debug.Log("ParkedCarBuilder: " + Paints.Length + " boya, " + report.Count + " araç prefab'ı hazır: " + string.Join(", ", report.ToArray()));
    }

    // ============================================================================================ BOYA

    private static Material FindTemplateMaterial()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelRoot + "sedan.fbx");
        if (model == null) return null;

        var renderer = model.GetComponentInChildren<MeshRenderer>(true);
        return renderer != null ? renderer.sharedMaterial : null;
    }

    private static void ReadColormap(out Color32[] pixels, out int width, out int height)
    {
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.LoadImage(File.ReadAllBytes(ColormapPath));
        width = tex.width;
        height = tex.height;
        pixels = tex.GetPixels32();
        Object.DestroyImmediate(tex);
    }

    private static float Luminance(Color32 c)
    {
        return 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
    }

    /// <summary>
    /// Kaynak dokunun kopyasında yalnızca boya sütunlarını (satır 8-11) hedef renge boyar. Gölge gradyanı korunur:
    /// her pikselin, aynı sütunun düz hücresine göre parlaklık oranı alınır ve hedef renk bu oranla çarpılır.
    /// Gölgede renk çok hafif soğuğa kayar (orijinal palette de böyledir).
    /// </summary>
    private static Texture2D EnsureVariantTexture(Color32[] source, int width, int height, PaintDef def)
    {
        var pixels = (Color32[])source.Clone();
        int y0 = PaintRowStart * CellSize;
        int y1 = (PaintRowStart + PaintRowCount) * CellSize;

        foreach (int column in PaintColumns)
        {
            // Düz hücre: gradyanın en parlak (üst) noktasının rengi.
            Color32 flat = source[(y0 + CellSize + CellSize / 2) * width + (column - 1) * CellSize + CellSize / 2];
            float flatLum = Mathf.Max(1f, Luminance(flat));

            for (int y = y0; y < y1; y++)
            {
                for (int x = column * CellSize; x < (column + 1) * CellSize; x++)
                {
                    Color32 s = source[y * width + x];
                    float ratio = Mathf.Clamp(Luminance(s) / flatLum, 0f, 1.3f);
                    float shade = 1f - Mathf.Clamp01(ratio);

                    float r = def.color.r * ratio * (1f - 0.15f * shade);
                    float g = def.color.g * ratio;
                    float b = def.color.b * ratio * (1f + 0.10f * shade);

                    pixels[y * width + x] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Clamp01(b) * 255f),
                        255);
                }
            }
        }

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.SetPixels32(pixels);
        tex.Apply();

        string path = PaintRoot + "/CarColormap_" + def.name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        // Orijinal colormap'in import ayarlarını kopyala (filtre, mipmap, sıkıştırma, boyut).
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        var original = (TextureImporter)AssetImporter.GetAtPath(ColormapPath);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = original != null ? original.sRGBTexture : true;
        importer.mipmapEnabled = original != null && original.mipmapEnabled;
        importer.filterMode = original != null ? original.filterMode : FilterMode.Bilinear;
        importer.wrapMode = original != null ? original.wrapMode : TextureWrapMode.Repeat;
        importer.textureCompression = original != null ? original.textureCompression : TextureImporterCompression.Compressed;
        importer.maxTextureSize = original != null ? original.maxTextureSize : 512;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material EnsurePaintMaterial(PaintDef def, Texture2D tex, Material template)
    {
        string path = PaintRoot + "/CarPaint_" + def.name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            // FBX'in kendi colormap materyalinin kopyası: shader ve ayarlar aynı kalır, yalnızca doku değişir.
            mat = new Material(template) { name = "CarPaint_" + def.name };
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ============================================================================================ PREFAB

    private static ParkedCar BuildCarPrefab(CarDef def, ParkedCarPalette palette)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelRoot + def.model + ".fbx");
        if (model == null)
        {
            Debug.LogError("ParkedCarBuilder: model bulunamadı: " + def.model);
            return null;
        }

        var root = new GameObject(def.prefabName);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        visual.name = "Model";

        // Kök sıfır noktasında olduğu için renderer sınırları kök uzayıdır.
        MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>();
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);

        var box = root.AddComponent<BoxCollider>();
        box.center = bounds.center + new Vector3(0f, GroundClearance * 0.5f, 0f);
        box.size = bounds.size - new Vector3(0f, GroundClearance, 0f);

        root.AddComponent<LevelPiece>().Configure(LevelPieceType.ParkedCar, bounds.size, bounds.center, false, MetricTolerance.Comfortable);
        root.AddComponent<ParkedCar>().Configure(palette, def.randomPaint);

        string path = PrefabRoot + "/" + def.prefabName + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab != null ? prefab.GetComponent<ParkedCar>() : null;
    }

    private static void BuildSpotPrefab(ParkedCarSet set)
    {
        var root = new GameObject("ParkedSpot_Random");
        root.AddComponent<ParkedCarSpawner>().Configure(set);

        string path = PrefabRoot + "/ParkedSpot_Random.prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
    }

    // ============================================================================================ YARDIMCILAR

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
