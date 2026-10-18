using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adım 7.5: Parçacık kütüphanesini (ParticleLibrary), materyallerini ve sprite ayarlarını üretir,
/// araç prefab'larına CarSkidSmoke ekler.
/// Menü: Parking School > Effects > Build Particle Library
///
/// Tekrar çalıştırılabilir: asset ve materyaller varsa üzerine yazar (Inspector'da elle yapılan değişiklikler kaybolur),
/// prefab'larda bileşen zaten varsa dokunmaz.
///
/// Kullanılan dokular (Kenney ParticlePack / PNG (Transparent)):
///  - Duman ve toz: smoke_05 (normal alfa)
///  - Kıvılcım:     spark_01 (additive)
///  - Yıldız parlaması (arayüz sprite'ı): star_06 (ışınlar), flare_01 (merkez ışıma)
/// Dosya değiştirmek için aşağıdaki sabitleri düzenleyip menüyü yeniden çalıştırmak yeterlidir.
/// </summary>
public static class ParticleLibraryBuilder
{
    private const string TextureFolder = "Assets/ThirdParty/Kenney/ParticlePack/PNG (Transparent)/";
    private const string SmokeTexture = "smoke_05.png";
    private const string SparkTexture = "spark_01.png";
    private const string StarRayTexture = "star_06.png";
    private const string StarGlowTexture = "flare_01.png";

    private const string MaterialFolder = "Assets/Materials/Particles";
    private const string LibraryPath = "Assets/Resources/ParticleLibrary.asset";
    private const string CarPrefabFolder = "Assets/Prefabs/Cars";

    private static readonly List<string> Warnings = new List<string>();

    [MenuItem("Parking School/Effects/Build Particle Library")]
    public static void Build()
    {
        Warnings.Clear();

        EnsureFolder("Assets/Resources");
        EnsureFolder(MaterialFolder);

        // Doku ayarları: arayüz sprite'ları Sprite olur; hepsi WebGL için küçültülür.
        PrepareTexture(SmokeTexture, false);
        PrepareTexture(SparkTexture, false);
        PrepareTexture(StarRayTexture, true);
        PrepareTexture(StarGlowTexture, true);

        Material smoke = BuildMaterial("Particle_Smoke", SmokeTexture, false);
        Material spark = BuildMaterial("Particle_Spark", SparkTexture, true);

        var library = AssetDatabase.LoadAssetAtPath<ParticleLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<ParticleLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        var so = new SerializedObject(library);
        so.FindProperty("smokeMaterial").objectReferenceValue = smoke;
        so.FindProperty("sparkMaterial").objectReferenceValue = spark;
        so.FindProperty("starRaySprite").objectReferenceValue = LoadSprite(StarRayTexture);
        so.FindProperty("starGlowSprite").objectReferenceValue = LoadSprite(StarGlowTexture);
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(library);

        int prefabsUpdated = AddSmokeToCars();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        foreach (string warning in Warnings) Debug.LogWarning("[ParticleLibraryBuilder] " + warning);
        Debug.Log("[ParticleLibraryBuilder] ParticleLibrary hazır: " + LibraryPath + " | CarSkidSmoke eklenen araç prefab'ı: " + prefabsUpdated);
    }

    // ───────────────────────── Materyal ve doku ─────────────────────────

    private static void PrepareTexture(string fileName, bool asSprite)
    {
        string path = TextureFolder + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Warnings.Add("Doku bulunamadı: " + path);
            return;
        }

        bool changed = false;
        if (asSprite)
        {
            if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
            if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        }
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.maxTextureSize > 256) { importer.maxTextureSize = 256; changed = true; }

        if (changed) importer.SaveAndReimport();
    }

    private static Material BuildMaterial(string materialName, string textureFile, bool additive)
    {
        string path = MaterialFolder + "/" + materialName + ".mat";

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
        {
            Warnings.Add("URP Particles/Unlit shader'ı bulunamadı.");
            shader = Shader.Find("Sprites/Default");
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;

        // URP Particles/Unlit: yüzey = şeffaf. Blend: 0 = alfa, 2 = additive.
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", additive ? 2f : 0f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", additive
            ? (float)UnityEngine.Rendering.BlendMode.One
            : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_DstBlendAlpha", additive
            ? (float)UnityEngine.Rendering.BlendMode.One
            : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + textureFile);
        if (texture == null) Warnings.Add("Doku bulunamadı: " + TextureFolder + textureFile);
        material.SetTexture("_BaseMap", texture);
        material.SetColor("_BaseColor", Color.white);

        EditorUtility.SetDirty(material);
        return material;
    }

    private static Sprite LoadSprite(string fileName)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TextureFolder + fileName);
        if (sprite == null) Warnings.Add("Sprite bulunamadı: " + TextureFolder + fileName);
        return sprite;
    }

    // ───────────────────────── Araç prefab'ları ─────────────────────────

    private static int AddSmokeToCars()
    {
        int updated = 0;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { CarPrefabFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (contents.GetComponent<CarController>() == null) continue;
                if (contents.GetComponent<CarSkidSmoke>() != null) continue;

                if (contents.GetComponent<CarSkidAudio>() == null)
                {
                    Warnings.Add(path + ": CarSkidAudio yok, CarSkidSmoke eklenemedi. Önce 'Build Sfx Library' menüsünü çalıştırın.");
                    continue;
                }

                contents.AddComponent<CarSkidSmoke>();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                updated++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        return updated;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
