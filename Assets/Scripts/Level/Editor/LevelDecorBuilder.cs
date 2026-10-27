using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dekor prefab'larını (Yapılacaklar 4.4) üretir: okul binası, ağaçlar, çalılar, ışık ve bayrak direkleri,
/// tabelalar, konteyner, bank ve saksı.
///
/// Menü: Parking School > Level > Build Decor Prefabs
///
/// Kurallar:
///  - Her prefab'ın kökünde LevelPiece (tür: Decor) vardır. Pivot zemin seviyesindedir (Y = 0), taban ortasıdır.
///    Okul binasında pivot ön cephenin ortasıdır ve cephe -Z yönüne bakar. Işık direğinin kolu -Z'ye uzanır.
///  - Görsel "Model" alt nesnesindedir, collider kökte durur. Araç dekora çarparsa çarpma sayılır;
///    yalnızca çalılar "yumuşak dekor" olduğu için IgnoreCollisionPenalty taşır.
///  - Kit modelleri farklı ölçeklerde geldiği için her modele gerçek dünya boyuna göre bir ölçek uygulanır
///    (araç 1.5 m genişlikte; ağaç 4-6 m, okul yaklaşık 24 m genişlik, 6.6 m yükseklik).
///  - NatureKit ve RacingKit materyalleri FBX'ten hatalı renkle geldiği için (yaprak camgöbeği, gövde şeftali)
///    projedeki Level_* materyalleriyle değiştirilir. Çalılar NatureKit plant_bush* modelleri düz ve sivri
///    olduğu için (referans görseldeki yuvarlak çalıya benzemiyor) prosedürel low-poly küreden üretilir.
///  - Okul binası CityKitCommercial building-e (kanatlar) ve building-k (orta blok) modellerinden kurulur.
///    Duvar renkleri materyal tonuyla (tint) ve variation-a paletiyle verilir.
///
/// Prefab'lar aynı yolda ve aynı GUID ile güncellenir; malzemeler yalnızca yoksa oluşturulur.
/// Çıktı: Assets/Prefabs/Level/Decor/... ve Assets/Materials/Level/...
/// </summary>
public static class LevelDecorBuilder
{
    private const string DecorRoot = "Assets/Prefabs/Level/Decor";
    private const string MeshRoot = DecorRoot + "/Meshes";
    private const string MatRoot = "Assets/Materials/Level";

    private const string NatureDir = "Assets/ThirdParty/Kenney/NatureKit/Models/FBX format/";
    private const string RoadsDir = "Assets/ThirdParty/Kenney/CityKitRoads/Models/FBX format/";
    private const string RacingDir = "Assets/ThirdParty/Kenney/RacingKit/Models/FBX format/";
    private const string SuburbanDir = "Assets/ThirdParty/Kenney/CityKitSuburban/Models/FBX format/";
    private const string RetroDir = "Assets/ThirdParty/Kenney/RetroUrbanKit/Models/";
    private const string CommercialDir = "Assets/ThirdParty/Kenney/CityKitCommercial/Models/";
    private const string SignModel = "Assets/ThirdParty/Quaternius/StreetPack/Sign_NoParking.fbx";

    private sealed class Mats
    {
        public Material leaves, leavesDark, bark, wood, flagGreen, poleGrey;
        public Material red, white, metal;
        public Material schoolLime, schoolOrange, schoolGreen;
    }

    // ============================================================================================ MENÜ

    [MenuItem("Parking School/Level/Build Decor Prefabs")]
    public static void BuildAll()
    {
        Mats mats = CreateMaterials();
        var created = new List<string>();

        // --- Okul binası
        created.Add(BuildSchool(mats));

        // --- Ağaçlar (NatureKit): ölçek, gövde yarıçapı, gövde yüksekliği
        created.Add(BuildTree(mats, "Decor_Tree_Default", "tree_default", 3.6f, 0.32f, 2.6f));
        created.Add(BuildTree(mats, "Decor_Tree_Simple", "tree_simple", 3.6f, 0.14f, 2.6f));
        created.Add(BuildTree(mats, "Decor_Tree_Small", "tree_small", 3.6f, 0.14f, 1.6f));
        created.Add(BuildTree(mats, "Decor_Tree_Oak", "tree_oak", 4.5f, 0.32f, 2.2f));

        // --- Çalılar (prosedürel): genişlik, yükseklik
        created.Add(BuildBush(mats, "Decor_Bush_Small", 0.9f, 0.65f, 1));
        created.Add(BuildBush(mats, "Decor_Bush", 1.3f, 0.9f, 2));
        created.Add(BuildBush(mats, "Decor_Bush_Large", 1.8f, 1.2f, 3));

        // --- Işık direkleri
        created.Add(BuildLightPost(mats, "Decor_LightPost_Square", RoadsDir + "light-square.fbx", 8f, null));
        created.Add(BuildLightPost(mats, "Decor_LightPost_Modern", RacingDir + "lightPostModern.fbx", 0.6f,
            new Dictionary<string, Material> { { "_defaultMat", mats.white }, { "grey", mats.poleGrey } }));

        // --- Bayrak direkleri
        created.Add(BuildFlagPole(mats, "Decor_FlagPole_Red", "flagRed", mats.red));
        created.Add(BuildFlagPole(mats, "Decor_FlagPole_Green", "flagGreen", mats.flagGreen));

        // --- Tabelalar
        created.Add(BuildSign(mats, "Decor_Sign_NoParking", SignModel, 100f));
        created.Add(BuildSign(mats, "Decor_Sign_Stop", RoadsDir + "road-sign-stop.fbx", 4.5f));
        created.Add(BuildSign(mats, "Decor_Sign_Warning", RoadsDir + "road-sign-warning.fbx", 4.5f));
        created.Add(BuildSign(mats, "Decor_Sign_Street", RoadsDir + "road-sign-street.fbx", 4.5f));

        // --- Eşyalar
        created.Add(BuildBoxProp(mats, "Decor_Dumpster", RoadsDir + "dumpster.fbx", 5.5f, null));
        created.Add(BuildBoxProp(mats, "Decor_Bench", RetroDir + "detail-bench.fbx", 2.5f,
            new Dictionary<string, Material> { { "metal", mats.metal }, { "planks", mats.wood } }));
        created.Add(BuildBoxProp(mats, "Decor_Planter", SuburbanDir + "planter.fbx", 3.5f, null));

        // --- Kapı (demir çit kapısı)
        created.Add(BuildGate(mats));

        // --- Yaya geçidi (zemine yatık beyaz şeritler)
        created.Add(BuildCrosswalk(mats));

        // --- Kesik şerit çizgisi (yolu iki şeride ayıran tek çizgi parçası)
        created.Add(BuildLaneDash(mats));

        // --- Tema dekoru (kum: kaya ve kuru ağaç, kar: karlı çam ve kar yığını)
        created.AddRange(BuildThemeDecorSet());

        created.AddRange(BuildThemeExtraSet());   // C5: tema ek dekoru
        BlobShadowBuilder.Apply(); // 4.5: yeniden uretilen prefab'lara sahte golge ekle

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("LevelDecorBuilder: " + created.Count + " dekor prefab'ı üretildi:\n" + string.Join("\n", created));
    }

[MenuItem("Parking School/Level/Build Theme Decor Prefabs")]
    public static void BuildThemeDecor()
    {
        List<string> created = BuildThemeDecorSet();
        created.AddRange(BuildThemeExtraSet());
        BlobShadowBuilder.Apply();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("LevelDecorBuilder: " + created.Count + " tema dekor prefab'ı üretildi:\n" + string.Join("\n", created));
    }

    // ============================================================================================ TEMA DEKORU

    private const string CaveDir = "Assets/ThirdParty/Kenney/kenney_modular-cave-kit_1.0/";
    private const string GraveyardDir = "Assets/ThirdParty/Kenney/kenney_graveyard-kit_5.0/";
    private const string HolidayDir = "Assets/ThirdParty/Kenney/kenney_holiday-kit/";

    /// <summary>
    /// Kum teması: çöl kayası (büyük), uzun ve kısa kuru ağaç gövdesi; çalı yerine küçük kayalar.
    /// Kar teması: uzun ve kısa karlı çam (kısa olan aynı modelin küçültülmüşü), çalı yerine kar yığınları.
    /// Asfalt teması yeni prefab istemez: direk ve tabela mevcut Decor_LightPost_* ve Decor_Sign_Street prefablarıdır.
    /// Adlar BlobShadowBuilder kurallarına uyar (Decor_Tree_*, Decor_Bush*), gölge otomatik eklenir.
    /// </summary>
    private static List<string> BuildThemeDecorSet()
    {
        var list = new List<string>();
        // Kum
        list.Add(BuildThemeModel("Decor_Tree_Rock", CaveDir + "template-detail.fbx", 0.8f, "Trees", false, 0f, 0f));
        list.Add(BuildThemeModel("Decor_Tree_DryLong", GraveyardDir + "trunk-long.fbx", 3.2f, "Trees", false, 0.5f, 3.2f));
        list.Add(BuildThemeModel("Decor_Tree_DryShort", GraveyardDir + "trunk.fbx", 3.2f, "Trees", false, 0.5f, 1.4f));
        list.Add(BuildThemeModel("Decor_Bush_Rock_Small", CaveDir + "template-detail.fbx", 0.15f, "Bushes", true, 0f, 0f));
        list.Add(BuildThemeModel("Decor_Bush_Rock", CaveDir + "template-detail.fbx", 0.22f, "Bushes", true, 0f, 0f));
        list.Add(BuildThemeModel("Decor_Bush_Rock_Large", CaveDir + "template-detail.fbx", 0.3f, "Bushes", true, 0f, 0f));
        // Kar
        list.Add(BuildThemeModel("Decor_Tree_SnowTall", HolidayDir + "tree-snow-a.fbx", 2.8f, "Trees", false, 0.35f, 2.0f));
        list.Add(BuildThemeModel("Decor_Tree_SnowShort", HolidayDir + "tree-snow-b.fbx", 1.7f, "Trees", false, 0.3f, 1.5f));
        list.Add(BuildThemeModel("Decor_Bush_Snow_Small", HolidayDir + "snow-pile.fbx", 1.5f, "Bushes", true, 0f, 0f));
        list.Add(BuildThemeModel("Decor_Bush_Snow", HolidayDir + "snow-pile.fbx", 2.2f, "Bushes", true, 0f, 0f));
        list.Add(BuildThemeModel("Decor_Bush_Snow_Large", HolidayDir + "snow-pile.fbx", 3.0f, "Bushes", true, 0f, 0f));
        return list;
    }

    /// <summary>Kit modelini ölçekler, X/Z'de ortalar, tabanı Y = 0'a oturtur. radius > 0 ise kapsül, değilse kutu collider.</summary>
    private static string BuildThemeModel(string name, string modelPath, float scale, string folder, bool soft, float radius, float colHeight)
    {
        GameObject root = CreateModelRoot(name, modelPath, scale, out GameObject model);
        Bounds mb = RendererBounds(root);
        model.transform.localPosition = new Vector3(-mb.center.x, -mb.min.y, -mb.center.z);
        Bounds b = RendererBounds(root);
        if (radius > 0f) AddCapsule(root, new Vector3(0f, colHeight * 0.5f, 0f), radius, colHeight);
        else AddBox(root, b.center, b.size);
        return SaveDecor(root, folder, soft);
    }


    // ============================================================================================ EK DEKOR (C5)

    private const string KenneyDir = "Assets/ThirdParty/Kenney/";

    /// <summary>
    /// Her tema için küçük ek dekorlar (C5). Prefab'lar Decor/Extras altına yazılır; ClassOneEnvBuilder bunları
    /// çalı ve ağaç noktalarının bir kısmı yerine yerleştirir (seçilme oranı ClassOneEnvBuilder.ExtraShortRate / ExtraTallRate).
    /// Çim: kutu, çiçek, uzun çiçek. Asfalt: şemsiye, tente. Kum: taş grubu, kütük, kısa kaktüs, uzun kaktüs, iki palmiye.
    /// Kar: orta ve küçük karlı kaya, kar yığını. Ölçekler kit modellerinin ölçülen boyutuna göre seçildi (kutu 0,72 m, taş 0,9 m, kaya 2 m vb.).
    /// Dekor çitin 5-13 m ötesine konduğu için araç çarpmaz; küçük olanlar yine de yumuşak dekordur (ceza yok).
    /// </summary>
    private static List<string> BuildThemeExtraSet()
    {
        Mats mats = CreateMaterials();
        Material cactus = GetMaterial("Level_Cactus", new Color(0.30f, 0.58f, 0.32f), 0f, null);
        var cactusMap = new Dictionary<string, Material> { { "leafsGreen", cactus } };
        var palmMap = new Dictionary<string, Material> { { "leafsGreen", mats.leaves }, { "woodBark", mats.bark }, { "woodInner", mats.wood } };
        var logMap = new Dictionary<string, Material> { { "woodBark", mats.bark }, { "woodInner", mats.wood } };

        string carKit = KenneyDir + "CarKit/Models/FBX format/";
        string platformer = KenneyDir + "kenney_platformer-kit/";
        string commercial = KenneyDir + "kenney_city-kit-commercial_2.1/";
        string forest = KenneyDir + "kenney_mini-forest_1.0/";

        var list = new List<string>();
        // Çim
        list.Add(BuildExtraModel("Decor_Extra_Box", carKit + "box.fbx", 2.0f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_Flowers", platformer + "flowers.fbx", 2.5f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_FlowersTall", platformer + "flowers-tall.fbx", 2.5f, true, 0f, 0f, null));
        // Asfalt
        list.Add(BuildExtraModel("Decor_Extra_Parasol", commercial + "detail-parasol-a.fbx", 4.5f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_Awning", commercial + "detail-awning.fbx", 4.5f, true, 0f, 0f, null));
        // Kum
        list.Add(BuildExtraModel("Decor_Extra_Stones", forest + "stones.fbx", 2.5f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_Log", NatureDir + "log.fbx", 4.0f, true, 0f, 0f, logMap));
        list.Add(BuildExtraModel("Decor_Extra_CactusShort", NatureDir + "cactus_short.fbx", 3.6f, false, 0.45f, 1.9f, cactusMap));
        list.Add(BuildExtraModel("Decor_Extra_CactusTall", NatureDir + "cactus_tall.fbx", 3.6f, false, 0.5f, 2.7f, cactusMap));
        list.Add(BuildExtraModel("Decor_Extra_PalmTall", NatureDir + "tree_palmTall.fbx", 3.6f, false, 0.3f, 3.0f, palmMap));
        list.Add(BuildExtraModel("Decor_Extra_PalmShort", NatureDir + "tree_palmShort.fbx", 3.6f, false, 0.3f, 2.4f, palmMap));
        // Kar
        list.Add(BuildExtraModel("Decor_Extra_RocksMedium", HolidayDir + "rocks-medium.fbx", 1.5f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_RocksSmall", HolidayDir + "rocks-small.fbx", 1.3f, true, 0f, 0f, null));
        list.Add(BuildExtraModel("Decor_Extra_SnowFlat", HolidayDir + "snow-flat.fbx", 1.5f, true, 0f, 0f, null));
        return list;
    }

    /// <summary>BuildThemeModel ile aynı, ek olarak materyal eşlemesi (NatureKit modellerinin hatalı renkleri için) ve Extras klasörü.</summary>
    private static string BuildExtraModel(string name, string modelPath, float scale, bool soft, float radius, float colHeight, Dictionary<string, Material> remap)
    {
        GameObject root = CreateModelRoot(name, modelPath, scale, out GameObject model);
        Remap(model, remap);
        Bounds mb = RendererBounds(root);
        model.transform.localPosition = new Vector3(-mb.center.x, -mb.min.y, -mb.center.z);
        Bounds b = RendererBounds(root);
        if (radius > 0f) AddCapsule(root, new Vector3(0f, colHeight * 0.5f, 0f), radius, colHeight);
        else AddBox(root, b.center, b.size);
        return SaveDecor(root, "Extras", soft);
    }

    // ============================================================================================ MALZEMELER

    private static Mats CreateMaterials()
    {
        EnsureFolder(MatRoot);
        var colormap = AssetDatabase.LoadAssetAtPath<Texture2D>(CommercialDir + "FBX format/Textures/colormap.png");
        var variationA = AssetDatabase.LoadAssetAtPath<Texture2D>(CommercialDir + "Textures/variation-a.png");

        return new Mats
        {
            leaves = GetMaterial("Level_Leaves", new Color(0.36f, 0.70f, 0.30f), 0f, null),
            leavesDark = GetMaterial("Level_LeavesDark", new Color(0.30f, 0.62f, 0.27f), 0f, null),
            bark = GetMaterial("Level_Bark", new Color(0.50f, 0.33f, 0.22f), 0f, null),
            wood = GetMaterial("Level_Wood", new Color(0.62f, 0.44f, 0.28f), 0.05f, null),
            flagGreen = GetMaterial("Level_FlagGreen", new Color(0.25f, 0.66f, 0.32f), 0.1f, null),
            poleGrey = GetMaterial("Level_PoleGrey", new Color(0.45f, 0.47f, 0.52f), 0.3f, null),

            // 4.3'te LevelPieceBuilder'ın ürettiği ortak materyaller (varsa aynen kullanılır).
            red = GetMaterial("Level_Red", new Color(0.88f, 0.20f, 0.16f), 0.1f, null),
            white = GetMaterial("Level_White", new Color(0.96f, 0.96f, 0.96f), 0.1f, null),
            metal = GetMaterial("Level_Metal", new Color(0.24f, 0.26f, 0.30f), 0.35f, null, 0.3f),

            // Okul duvarları: kit paletinin üzerine ton verilir (pencere ve çatı koyu kalır).
            schoolLime = GetMaterial("Decor_School_Lime", new Color(0.82f, 0.93f, 0.52f), 0.1f, colormap),
            schoolOrange = GetMaterial("Decor_School_Orange", new Color(1f, 0.86f, 0.70f), 0.1f, variationA),
            schoolGreen = GetMaterial("Decor_School_Green", new Color(0.64f, 0.88f, 0.64f), 0.1f, colormap)
        };
    }

    private static Material GetMaterial(string name, Color color, float smoothness, Texture2D map, float metallic = 0f)
    {
        string path = MatRoot + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", color);
        if (map != null) mat.SetTexture("_BaseMap", map);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    // ============================================================================================ ORTAK YARDIMCILAR

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Mesh SaveMesh(Mesh mesh)
    {
        EnsureFolder(MeshRoot);
        string path = MeshRoot + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    /// <summary>Kök nesne (orijinde) ve içine kit modelinin bir örneği ("Model"). Kök dönüş FBX'ten korunur.</summary>
    private static GameObject CreateModelRoot(string rootName, string modelPath, float scale, out GameObject model)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (src == null) throw new FileNotFoundException("Model bulunamadı: " + modelPath);

        var root = new GameObject(rootName);
        model = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = src.transform.localRotation;
        model.transform.localScale = Vector3.one * scale;
        return root;
    }

    /// <summary>Kökün (orijinde, birim dönüşlü) tüm renderer'larının sınırı. Kök yerel uzayı = dünya.</summary>
    private static Bounds RendererBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    /// <summary>Materyalleri ada göre değiştirir (FBX'ten gelen hatalı renkler için).</summary>
    private static void Remap(GameObject go, Dictionary<string, Material> map)
    {
        if (map == null) return;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] != null && map.TryGetValue(mats[i].name, out Material replacement))
                {
                    mats[i] = replacement;
                    changed = true;
                }
            }

            if (changed) r.sharedMaterials = mats;
        }
    }

    private static void SetAllMaterials(GameObject go, Material mat)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            var arr = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < arr.Length; i++) arr[i] = mat;
            r.sharedMaterials = arr;
        }
    }

    private static void AddCapsule(GameObject go, Vector3 center, float radius, float height)
    {
        var c = go.AddComponent<CapsuleCollider>();
        c.direction = 1;
        c.center = center;
        c.radius = radius;
        c.height = Mathf.Max(height, radius * 2f);
    }

    private static void AddBox(GameObject go, Vector3 center, Vector3 size)
    {
        var b = go.AddComponent<BoxCollider>();
        b.center = center;
        b.size = size;
    }

    /// <summary>LevelPiece ekler, prefab olarak kaydeder, geçici nesneyi siler.</summary>
    private static string SaveDecor(GameObject root, string folderName, bool soft)
    {
        Bounds b = RendererBounds(root);
        root.AddComponent<LevelPiece>().Configure(LevelPieceType.Decor, b.size, b.center, false, MetricTolerance.Comfortable);
        if (soft) root.AddComponent<IgnoreCollisionPenalty>();

        // Bitki örtüsü (ağaç, çalı, çiçek, palmiye) hafifçe sallansın
        string nm = root.name;
        if (folderName == "Trees" || folderName == "Bushes" || nm.StartsWith("Decor_Extra_Flowers") || nm.StartsWith("Decor_Extra_Palm"))
        {
            Transform vm = root.transform.Find("Model");
            if (vm != null && vm.GetComponent<MenuSway>() == null) vm.gameObject.AddComponent<MenuSway>();
        }

        string folder = DecorRoot + "/" + folderName;
        EnsureFolder(folder);
        string path = folder + "/" + root.name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return folderName + "/" + prefab.name + "  (" + b.size.x.ToString("0.0") + " x " + b.size.y.ToString("0.0") + " x " + b.size.z.ToString("0.0") + " m)";
    }

    // ============================================================================================ OKUL BİNASI

    /// <summary>
    /// Üç bloklu okul: sol kanat (sarı-yeşil), orta blok (turuncu, daha yüksek, giriş), sağ kanat (yeşil).
    /// Pivot: ön cephenin ortası (Z = 0 cephe düzlemi), bina +Z'ye doğru uzanır, cephe -Z'ye bakar.
    /// </summary>
    private static string BuildSchool(Mats mats)
    {
        const float scale = 4.5f;
        const float overlap = 0.2f;

        var root = new GameObject("Decor_School");
        GameObject left = PlaceBuilding(root, "Wing_Left", "building-e", scale, mats.schoolLime, 0f);
        GameObject center = PlaceBuilding(root, "Center", "building-k", scale, mats.schoolOrange, RendererBounds(left).max.x - overlap);
        GameObject right = PlaceBuilding(root, "Wing_Right", "building-e", scale, mats.schoolGreen, RendererBounds(center).max.x - overlap);

        // Pivotu toplam genişliğin ortasına al.
        float minX = RendererBounds(left).min.x;
        float maxX = RendererBounds(right).max.x;
        float shift = -(minX + maxX) * 0.5f;
        foreach (GameObject part in new[] { left, center, right })
            part.transform.localPosition += new Vector3(shift, 0f, 0f);

        foreach (GameObject part in new[] { left, center, right })
        {
            Bounds b = RendererBounds(part);
            AddBox(root, b.center, b.size);
        }

        return SaveDecor(root, "Buildings", false);
    }

    private static GameObject PlaceBuilding(GameObject root, string name, string modelName, float scale, Material mat, float minX)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(CommercialDir + "FBX format/" + modelName + ".fbx");
        if (src == null) throw new FileNotFoundException("Bina modeli bulunamadı: " + modelName);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(src, root.transform);
        go.name = name;
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = src.transform.localRotation;
        go.transform.localScale = Vector3.one * scale;
        SetAllMaterials(go, mat);

        Bounds b = RendererBounds(go);
        go.transform.localPosition = new Vector3(minX - b.min.x, -b.min.y, -b.min.z);
        return go;
    }

    // ============================================================================================ AĞAÇ

    private static string BuildTree(Mats mats, string name, string modelName, float scale, float trunkRadius, float trunkHeight)
    {
        GameObject root = CreateModelRoot(name, NatureDir + modelName + ".fbx", scale, out GameObject model);
        Remap(model, new Dictionary<string, Material> { { "leafsGreen", mats.leaves }, { "woodBark", mats.bark } });
        AddCapsule(root, new Vector3(0f, trunkHeight * 0.5f, 0f), trunkRadius, trunkHeight);
        return SaveDecor(root, "Trees", false);
    }

    // ============================================================================================ ÇALI

    /// <summary>Yuvarlak, düz gölgeli low-poly çalı. Tabanı düz kesilmiştir (zemine oturur). Yumuşak dekor: ceza yok.</summary>
    private static string BuildBush(Mats mats, string name, float width, float height, int seed)
    {
        var root = new GameObject(name);
        Mesh mesh = SaveMesh(BuildBushMesh(name, width, height, seed));

        var visual = new GameObject("Model");
        visual.transform.SetParent(root.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual.AddComponent<MeshRenderer>().sharedMaterial = mats.leavesDark;

        float radius = width * 0.42f;
        var sphere = root.AddComponent<SphereCollider>();
        sphere.radius = radius;
        sphere.center = new Vector3(0f, radius * 0.9f, 0f);

        return SaveDecor(root, "Bushes", true);
    }

    private static Mesh BuildBushMesh(string name, float width, float height, int seed)
    {
        float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
        var v = new List<Vector3>
        {
            new Vector3(-1,  t, 0), new Vector3( 1,  t, 0), new Vector3(-1, -t, 0), new Vector3( 1, -t, 0),
            new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
            new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
        };
        for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized;

        int[] faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
            1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
            4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
        };

        // Bir kez bölerek 80 üçgen. Köşe gürültüsü konuma bağlıdır, paylaşılan köşeler yırtılmaz.
        var tris = new List<Vector3[]>();
        for (int i = 0; i < faces.Length; i += 3)
        {
            Vector3 a = v[faces[i]], b = v[faces[i + 1]], c = v[faces[i + 2]];
            Vector3 ab = ((a + b) * 0.5f).normalized;
            Vector3 bc = ((b + c) * 0.5f).normalized;
            Vector3 ca = ((c + a) * 0.5f).normalized;
            tris.Add(new[] { a, ab, ca });
            tris.Add(new[] { b, bc, ab });
            tris.Add(new[] { c, ca, bc });
            tris.Add(new[] { ab, bc, ca });
        }

        float centerY = height * 0.4f;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();

        foreach (Vector3[] tri in tris)
        {
            var p = new Vector3[3];
            for (int k = 0; k < 3; k++)
            {
                Vector3 s = tri[k] * (1f + (Hash(tri[k], seed) - 0.5f) * 0.18f);
                var q = new Vector3(s.x * width * 0.5f, s.y * height * 0.5f + centerY, s.z * width * 0.5f);
                q.y = Mathf.Max(q.y, 0f);
                p[k] = q;
            }

            Vector3 n = Vector3.Cross(p[1] - p[0], p[2] - p[0]);
            Vector3 centroid = (p[0] + p[1] + p[2]) / 3f;
            if (Vector3.Dot(n, centroid - new Vector3(0f, centerY, 0f)) < 0f)
            {
                Vector3 tmp = p[1]; p[1] = p[2]; p[2] = tmp;
                n = -n;
            }

            n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.down;
            int start = verts.Count;
            for (int k = 0; k < 3; k++)
            {
                verts.Add(p[k]);
                normals.Add(n);
                indices.Add(start + k);
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    private static float Hash(Vector3 p, int seed)
    {
        float h = Mathf.Sin(Mathf.Round(p.x * 1000f) * 12.9898f + Mathf.Round(p.y * 1000f) * 78.233f
                            + Mathf.Round(p.z * 1000f) * 37.719f + seed * 17.17f) * 43758.5453f;
        return h - Mathf.Floor(h);
    }

    // ============================================================================================ IŞIK DİREĞİ

    private static string BuildLightPost(Mats mats, string name, string modelPath, float scale, Dictionary<string, Material> remap)
    {
        GameObject root = CreateModelRoot(name, modelPath, scale, out GameObject model);
        Remap(model, remap);
        Bounds b = RendererBounds(root);
        AddCapsule(root, new Vector3(0f, b.max.y * 0.5f, 0f), 0.15f, b.max.y);
        return SaveDecor(root, "Lights", false);
    }

    // ============================================================================================ BAYRAK DİREĞİ

    /// <summary>
    /// RacingKit bayrak direği. Kit'teki bez direğe göre çok büyük olduğu için bez mesh'i direğin tepesindeki
    /// kenara göre dikeyde küçültülür (yatay, küçük bir bayrak). Direk ekseni orijine alınır.
    /// </summary>
    private static string BuildFlagPole(Mats mats, string name, string modelName, Material cloth)
    {
        const float scale = 0.7f;
        const float poleCenter = 0.17f; // direk gövdesinin model uzayındaki X/Z merkezi

        GameObject root = CreateModelRoot(name, RacingDir + modelName + ".fbx", scale, out GameObject model);
        model.transform.localPosition = new Vector3(-poleCenter * scale, 0f, -poleCenter * scale);

        var clothFilter = model.GetComponent<MeshFilter>();
        if (clothFilter != null && clothFilter.sharedMesh != null)
            clothFilter.sharedMesh = SaveMesh(BuildShrunkCloth(name + "_Cloth", clothFilter.sharedMesh));

        Remap(model, new Dictionary<string, Material>
        {
            { "red", cloth }, { "grass", cloth },
            { "_defaultMat", mats.white }, { "grey", mats.poleGrey }, { "road", mats.metal }
        });

        Bounds b = RendererBounds(root);
        AddCapsule(root, new Vector3(0f, b.max.y * 0.5f, 0f), 0.15f, b.max.y);
        return SaveDecor(root, "Flags", false);
    }

    private static Mesh BuildShrunkCloth(string name, Mesh source)
    {
        Mesh mesh = Object.Instantiate(source);
        mesh.name = name;

        Bounds b = source.bounds;
        var anchor = new Vector3(b.min.x, b.max.y, b.center.z);
        Vector3[] verts = source.vertices;
        for (int i = 0; i < verts.Length; i++)
        {
            Vector3 d = verts[i] - anchor;
            verts[i] = anchor + new Vector3(d.x, d.y * 0.21f, d.z);
        }

        mesh.vertices = verts;
        mesh.RecalculateBounds();
        return mesh;
    }

    // ============================================================================================ TABELA VE EŞYALAR

    private static string BuildSign(Mats mats, string name, string modelPath, float scale)
    {
        GameObject root = CreateModelRoot(name, modelPath, scale, out GameObject model);
        Bounds b = RendererBounds(root);
        AddCapsule(root, new Vector3(0f, b.max.y * 0.5f, 0f), 0.07f, b.max.y);
        return SaveDecor(root, "Signs", false);
    }

    private static string BuildBoxProp(Mats mats, string name, string modelPath, float scale, Dictionary<string, Material> remap)
    {
        GameObject root = CreateModelRoot(name, modelPath, scale, out GameObject model);
        Remap(model, remap);
        Bounds b = RendererBounds(root);
        AddBox(root, b.center, b.size);
        return SaveDecor(root, "Props", false);
    }

    // ============================================================================================ KAPI

    /// <summary>
    /// NatureKit fence_gate modeli koyu demir renge boyanır (kit ahşap geliyor). Model X/Z'de ortalanır, tabanı Y = 0'a oturur.
    /// Tek parça kutu collider: kapıdan geçilmez. Gölge kuralı olmadığı için (Gates klasörü) BlobShadow eklenmez.
    /// </summary>
    private static string BuildGate(Mats mats)
    {
        const float scale = 4.5f;
        GameObject root = CreateModelRoot("Decor_Gate", NatureDir + "fence_gate.fbx", scale, out GameObject model);
        Remap(model, new Dictionary<string, Material> { { "wood", mats.metal }, { "woodDark", mats.metal }, { "stone", mats.poleGrey } });

        Bounds mb = RendererBounds(root);
        model.transform.localPosition = new Vector3(-mb.center.x, -mb.min.y, -mb.center.z);

        Bounds b = RendererBounds(root);
        AddBox(root, b.center, new Vector3(b.size.x, b.size.y, Mathf.Max(b.size.z, 0.3f)));
        return SaveDecor(root, "Gates", false);
    }

    // ============================================================================================ YAYA GEÇİDİ

    /// <summary>
    /// Zebra yaya geçidi: zemine yatık, yukarı bakan 7 beyaz şerit (0.5 m şerit, 0.5 m boşluk) tek mesh'te.
    /// Toplam 6.5 m (X) x 3 m (Z). Şeritler Z boyunca uzanır; yaya X yönünde geçer, yaw 0'da trafik Z yönünde akar.
    /// Y = 0.025 (Slot çizgileri 0.02'de). Collider yok, BlobShadow yok (Markings klasörü), gölge düşürmez.
    /// </summary>
    private static string BuildCrosswalk(Mats mats)
    {
        const int stripes = 7;
        const float stripeWidth = 0.5f;
        const float gap = 0.5f;
        const float length = 3f;
        const float y = 0.025f;

        float totalWidth = stripes * stripeWidth + (stripes - 1) * gap;
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var indices = new List<int>();

        for (int i = 0; i < stripes; i++)
        {
            float x0 = -totalWidth * 0.5f + i * (stripeWidth + gap);
            float x1 = x0 + stripeWidth;
            int s = verts.Count;
            verts.Add(new Vector3(x0, y, -length * 0.5f));
            verts.Add(new Vector3(x0, y, length * 0.5f));
            verts.Add(new Vector3(x1, y, length * 0.5f));
            verts.Add(new Vector3(x1, y, -length * 0.5f));
            for (int k = 0; k < 4; k++) normals.Add(Vector3.up);
            indices.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }

        var mesh = new Mesh { name = "Decor_Crosswalk" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);

        var root = new GameObject("Decor_Crosswalk");
        var visual = new GameObject("Model");
        visual.transform.SetParent(root.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = visual.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mats.white;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return SaveDecor(root, "Markings", false);
    }

    // ============================================================================================ ŞERİT ÇİZGİSİ

    /// <summary>
    /// Tek kesik şerit çizgisi: zemine yatık beyaz dikdörtgen, 0.2 m (X) x 2 m (Z). Y = 0.025. Collider yok, gölge yok.
    /// 'laneline' komutu bu parçayı bir hat boyunca dizer. yaw 0'da Z yönünde uzanır.
    /// </summary>
    private static string BuildLaneDash(Mats mats)
    {
        const float w = 0.2f, l = 2f, y = 0.025f;
        var mesh = new Mesh { name = "Decor_LaneDash" };
        mesh.SetVertices(new List<Vector3> {
            new Vector3(-w * 0.5f, y, -l * 0.5f), new Vector3(-w * 0.5f, y, l * 0.5f),
            new Vector3(w * 0.5f, y, l * 0.5f), new Vector3(w * 0.5f, y, -l * 0.5f) });
        mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);

        var root = new GameObject("Decor_LaneDash");
        var visual = new GameObject("Model");
        visual.transform.SetParent(root.transform, false);
        visual.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = visual.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mats.white;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        return SaveDecor(root, "Markings", false);
    }
}
