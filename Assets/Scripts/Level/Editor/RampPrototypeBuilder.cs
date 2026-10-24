#if UNITY_EDITOR
using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// E2: tek rampalı prototip seviye (elle tasarlanmış, katalogda değil). E3'ten sonra geometriyi RampBuilder üretir;
/// bu sınıf yalnızca 'ramp' satırlı bir spec'i ClassOneEnvBuilder ile üretip prototip klasörüne taşır.
///
/// Düzen (seviye yerel metre, +Z yukarı): alt alan x -10..10, z 0..30. Rampa (0, 8) noktasından başlar (x -2..2, z 8..20),
/// platform z 20..28, yükseklik 1.2 m. Park hedefi platformda (-2.5, 1.2, 23.5).
///
/// Menü: Parking School/Level/Build Ramp Prototype (yeniden çalıştırılırsa prefab baştan üretilir).
/// Çıktı: Assets/Prefabs/Level/Prototypes/Level_Proto_Ramp.prefab
/// </summary>
public static class RampPrototypeBuilder
{
    private const string Folder = "Assets/Prefabs/Level/Prototypes";
    private const string OutPath = Folder + "/Level_Proto_Ramp.prefab";
    private const string TempPath = "Assets/Prefabs/Level/Levels/Level_1_99.prefab";

    private const string Spec =
        "level 99 spawn=0,3,0 minGears=0\n" +
        "area -10 0 10 30\n" +
        "slot perp 1 -2.5 23.5 0 target=1\n" +
        "ramp 0 8 0\n";

    [MenuItem("Parking School/Level/Build Ramp Prototype")]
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

        GameObject root = PrefabUtility.LoadPrefabContents(OutPath);
        try
        {
            root.name = "Level_Proto_Ramp";
            PrefabUtility.SaveAsPrefabAsset(root, OutPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Ramp prototipi üretildi: " + OutPath + "\n" + LevelLayoutChecker.Describe(OutPath);
    }
}
#endif
