#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// E4: iki katlı, katları gerçekten üst üste binen otopark prototipi (elle tasarlanmış, katalogda değil).
/// Zemin ve temel öğeleri ClassOneEnvBuilder üretir (alan, doğma noktası, hedef sırası, zemin kat salonundaki park halindeki arabalar);
/// rampa, üst kat döşemesi, korkuluklar ve kolonları StackedRampBuilder ekler. LevelLayoutChecker 'Slabs' grubunu görünce çok katlı moda geçer.
///
/// Düzen (seviye yerel metre, +Z yukarı): alan x -15..15, z 0..60. Doğma noktası (6,5; 2,5) zemin katta.
///   A rampası x=10, z 12..33 (21 m, 3 m yükselir, ~9,5°), Deck z 33..36 (üst yüzey 3 m). Rampa kendi üstündeki döşemede açılan boşluktan çıkar.
///   Üst kat döşemesi x -15..15, z 0..60 (zemin katın 3 m üstünde, boşluk dışında). Hedef sırası (5 slot) üst katta kuzey duvarında (z=55).
///   Zemin katta döşemenin altında: 3 kolon (z=49) ve park halindeki 2 araç (z=44).
///
/// Menü: Parking School/Level/Build Multi-Story Prototype (yeniden çalıştırılırsa prefab baştan üretilir).
/// Çıktı: Assets/Prefabs/Level/Prototypes/Level_Proto_MultiStory.prefab
/// </summary>
public static class MultiStoryPrototypeBuilder
{
    private const string Folder = "Assets/Prefabs/Level/Prototypes";
    private const string OutPath = Folder + "/Level_Proto_MultiStory.prefab";
    private const string TempPath = "Assets/Prefabs/Level/Levels/Level_1_99.prefab";

    private const string Spec =
        "level 99 spawn=6.5,2.5,0 minGears=1\n" +
        "area -15 0 15 60\n" +
        "slot perp 5 -7 55 0 target=3\n" +
        "slot perp 3 -7 44 0 empty=1\n";

    [MenuItem("Parking School/Level/Build Multi-Story Prototype")]
    private static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs/Level", "Prototypes");

        ClassOneEnvBuilder.Build(Spec, false, 99);
        AssetDatabase.DeleteAsset(OutPath);
        string err = AssetDatabase.MoveAsset(TempPath, OutPath);
        if (!string.IsNullOrEmpty(err)) return "Prefab taşınamadı: " + err;

        string info;
        GameObject root = PrefabUtility.LoadPrefabContents(OutPath);
        try
        {
            root.name = "Level_Proto_MultiStory";
            StackedRampBuilder.Params p = StackedRampBuilder.StandardParams(Vector2.zero, 0f);   // generator ile aynı ölçüler
            info = StackedRampBuilder.Apply(root.transform, p);
            PrefabUtility.SaveAsPrefabAsset(root, OutPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Çok katlı otopark prototipi üretildi: " + OutPath + " (" + info + ")\n" + LevelLayoutChecker.Describe(OutPath);
    }
}
#endif
