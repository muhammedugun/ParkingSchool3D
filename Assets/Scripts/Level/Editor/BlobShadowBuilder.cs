using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sahte gölge (Yapılacaklar 4.5) varlıklarını üretir ve gölgeyi taşıyacak prefab'lara <see cref="BlobShadow"/> ekler.
///
/// Menü: Parking School > Level > Build Blob Shadows
///
/// Üretilenler (Assets/Resources/BlobShadow/):
///  - BlobShadow_Round.png / BlobShadow_Box.png: siyah, kenarları yumuşayan alfa dokuları.
///  - BlobShadow_Round.mat / BlobShadow_Box.mat: "Universal Render Pipeline/Unlit" (saydam, ışıktan etkilenmez).
///
/// BlobShadow eklenen prefab'lar: araçlar, koni, ağaç, çalı, okul, konteyner, bank, saksı, tuğla duvar, bariyer.
/// Çit, kaldırım, direk ve tabela gibi ince ya da alçak parçalara gölge eklenmez.
///
/// LevelDecorBuilder ve LevelPieceBuilder prefab'ları sıfırdan ürettiği için, ikisi de işini bitirince
/// <see cref="Apply"/> çağırır. Böylece yeniden üretimde gölgeler kaybolmaz.
/// </summary>
public static class BlobShadowBuilder
{
    private const string ResourceDir = "Assets/Resources/BlobShadow";
    private const float MaxAlpha = 0.6f;
    private const int TextureSize = 64;

    private struct Rule
    {
        public string folder;
        public string namePrefix;
        public BlobShadowShape shape;
        public float sizeScale;

        public Rule(string folder, string namePrefix, BlobShadowShape shape, float sizeScale)
        {
            this.folder = folder;
            this.namePrefix = namePrefix;
            this.shape = shape;
            this.sizeScale = sizeScale;
        }
    }

    private static readonly Rule[] Rules =
    {
        new Rule("Assets/Prefabs/Cars", "Car_", BlobShadowShape.Box, 1.4f),
        new Rule("Assets/Prefabs/Level/Pieces/Cones", "Cone", BlobShadowShape.Round, 2.1f),
        new Rule("Assets/Prefabs/Level/Pieces/Walls", "Wall_", BlobShadowShape.Box, 1.3f),
        new Rule("Assets/Prefabs/Level/Pieces/Barriers", "Barrier_", BlobShadowShape.Box, 1.3f),
        new Rule("Assets/Prefabs/Level/Decor/Trees", "Decor_Tree_", BlobShadowShape.Round, 0.85f),
        new Rule("Assets/Prefabs/Level/Decor/Bushes", "Decor_Bush", BlobShadowShape.Round, 1.35f),
        new Rule("Assets/Prefabs/Level/Decor/Buildings", "Decor_School", BlobShadowShape.Box, 1.05f),
        new Rule("Assets/Prefabs/Level/Decor/Props", "Decor_", BlobShadowShape.Box, 1.3f),
        new Rule("Assets/Prefabs/Level/ParkedCars", "Parked_", BlobShadowShape.Box, 1.4f)
    };

    [MenuItem("Parking School/Level/Build Blob Shadows")]
    public static void BuildAll()
    {
        Apply();
    }

    /// <summary>Dokuları ve materyalleri (yoksa) üretir, ilgili prefab'lara BlobShadow ekler.</summary>
    public static void Apply()
    {
        EnsureAssets();

        int changed = 0;
        foreach (Rule rule in Rules)
        {
            if (!AssetDatabase.IsValidFolder(rule.folder)) continue;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { rule.folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!Path.GetFileName(path).StartsWith(rule.namePrefix)) continue;
                if (AddToPrefab(path, rule)) changed++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("BlobShadowBuilder: " + changed + " prefab güncellendi.");
    }

    private static bool AddToPrefab(string path, Rule rule)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var shadow = contents.GetComponent<BlobShadow>();
            if (shadow == null) shadow = contents.AddComponent<BlobShadow>();
            shadow.Configure(rule.shape, rule.sizeScale);
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ============================================================================================ VARLIKLAR

    private static void EnsureAssets()
    {
        EnsureFolder(ResourceDir);
        Material round = EnsureMaterial("BlobShadow_Round", BlobShadowShape.Round);
        Material box = EnsureMaterial("BlobShadow_Box", BlobShadowShape.Box);
        EditorUtility.SetDirty(round);
        EditorUtility.SetDirty(box);
    }

    private static Material EnsureMaterial(string name, BlobShadowShape shape)
    {
        Texture2D tex = EnsureTexture(name, shape);

        string path = ResourceDir + "/" + name + ".mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.shader = shader;
        mat.SetTexture("_BaseMap", tex);
        mat.SetColor("_BaseColor", Color.white);

        // URP Unlit'i kodla saydam yap: alfa karışımı, derinlik yazma kapalı, iki yüz, gölge geçişi kapalı.
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetShaderPassEnabled("ShadowCaster", false);
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return mat;
    }

    private static Texture2D EnsureTexture(string name, BlobShadowShape shape)
    {
        string path = ResourceDir + "/" + name + ".png";
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
        var pixels = new Color32[TextureSize * TextureSize];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                float px = (x + 0.5f) / TextureSize - 0.5f;
                float py = (y + 0.5f) / TextureSize - 0.5f;
                float a = (shape == BlobShadowShape.Round ? RoundAlpha(px, py) : BoxAlpha(px, py)) * MaxAlpha;
                if (PlayerSettings.colorSpace == ColorSpace.Gamma) a = LinearLookAlpha(a);
                pixels[y * TextureSize + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Default;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>
    /// Gamma renk uzayında (Yandex WebGL derlemesi) alfa karışımı, Linear'a göre daha koyu bir gölge verir.
    /// Bu dönüşüm, Linear'daki görünümü yakalayacak alfayı hesaplar: 1 - (1 - a)^(1/2.2).
    /// </summary>
    private static float LinearLookAlpha(float a)
    {
        return 1f - Mathf.Pow(1f - Mathf.Clamp01(a), 1f / 2.2f);
    }

    /// <summary>Yalnızca gölge dokularını ve materyallerini yeniden üretir (prefab'lara dokunmaz). Renk uzayı değişince çalıştır.</summary>
    [MenuItem("Parking School/Level/Rebuild Blob Shadow Textures")]
    public static void RebuildTextures()
    {
        EnsureAssets();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("BlobShadowBuilder: gölge dokuları yeniden üretildi (renk uzayı: " + PlayerSettings.colorSpace + ").");
    }

    private static float Smooth(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    /// <summary>Ortası dolu, kenara doğru yumuşakça sönen daire.</summary>
    private static float RoundAlpha(float x, float y)
    {
        float r = Mathf.Sqrt(x * x + y * y) / 0.5f;
        return Smooth((1f - r) / 0.7f);
    }

    /// <summary>Yuvarlatılmış köşeli dikdörtgen: içi dolu, kenarı yumuşak.</summary>
    private static float BoxAlpha(float x, float y)
    {
        const float radius = 0.3f;
        const float soft = 0.16f;
        float qx = Mathf.Abs(x) - (0.5f - radius);
        float qy = Mathf.Abs(y) - (0.5f - radius);
        float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
        float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        return Smooth(-d / soft);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
