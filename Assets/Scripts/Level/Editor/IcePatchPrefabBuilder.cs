#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// D4: IcePatch prefabını üretir. Birim boyutlu (1 x 1 m) bir buz yüzeyi ve tetikleyici bölge; gerçek boyut yerleştirilirken
/// kökün ölçeğiyle verilir (x = koridor genişliği, z = akış yönündeki uzunluk).
/// ClassOneEnvBuilder prefab yoksa bunu kendisi çağırır. Prefab varsa dokunmaz; yeniden üretmek için prefabı silip menüyü çalıştırın.
/// </summary>
public static class IcePatchPrefabBuilder
{
    public const string FolderPath = "Assets/Prefabs/Level/Pieces/Mechanics";
    public const string PrefabPath = FolderPath + "/IcePatch.prefab";
    public const string MaterialPath = "Assets/Materials/Level/Level_Ice.mat";

    private const float SurfaceHeight = 0.03f;   // zeminle çakışmayı (z-fighting) önlemek için hafif yukarıda
    private const float SurfaceThickness = 0.02f;

    [MenuItem("Parking School/Level/Build Ice Patch")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return "IcePatch prefabı zaten var.";

        if (!AssetDatabase.IsValidFolder(FolderPath)) AssetDatabase.CreateFolder("Assets/Prefabs/Level/Pieces", "Mechanics");

        Material mat = EnsureMaterial();

        var root = new GameObject("IcePatch");
        try
        {
            root.AddComponent<IceZone>();

            BoxCollider zone = root.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 1f, 0f);
            zone.size = new Vector3(1f, 2f, 1f);   // kökün ölçeğiyle büyür; yükseklik ölçeği 1 kalır

            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visual.name = "Visual";
            Object.DestroyImmediate(visual.GetComponent<Collider>());   // görsel katı olmasın, yalnızca kök trigger'ı çalışsın
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, SurfaceHeight, 0f);
            visual.transform.localScale = new Vector3(1f, SurfaceThickness, 1f);

            var mr = visual.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        return "IcePatch prefabı üretildi: " + PrefabPath;
    }

    /// <summary>Açık mavi, parlak (yüksek smoothness) URP/Lit materyal. Tüm temalarda (çim, asfalt, kum, kar) okunur kalması için doygun bir cam göbeği tonu.</summary>
    private static Material EnsureMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat != null) return mat;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        mat = new Material(shader) { name = "Level_Ice" };

        Color ice = new Color(0.62f, 0.86f, 0.96f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", ice);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", ice);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.92f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.92f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.1f);

        AssetDatabase.CreateAsset(mat, MaterialPath);
        return mat;
    }
}
#endif
