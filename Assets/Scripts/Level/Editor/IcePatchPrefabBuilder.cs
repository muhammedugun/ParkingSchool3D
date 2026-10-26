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

        // Görsel (Kenney snow-tile-wide-straight karoları) yerleştirme sırasında ClassOneEnvBuilder.ConfigureMechanic tarafından döşenir;
        // prefab yalnızca tetikleyici bölgeyi taşır.
        var root = new GameObject("IcePatch");
        try
        {
            root.AddComponent<IceZone>();

            BoxCollider zone = root.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 1f, 0f);
            zone.size = new Vector3(1f, 2f, 1f);   // kökün ölçeğiyle büyür; yükseklik ölçeği 1 kalır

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

}
#endif
