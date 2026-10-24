#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// D2: OneWayGate prefabını üretir. Kaynak: Barrier_Moving_Striped_3m (aynı gövde, çubuk ve ışık). MovingBarrier bileşeni kaldırılır,
/// yerine OneWayGate eklenir ve parça referansları aktarılır; köke kapının iki yanını kaplayan tetikleyici bölge eklenir.
/// ClassOneEnvBuilder prefab yoksa bunu kendisi çağırır. Prefab varsa dokunmaz; yeniden üretmek için prefabı silip menüyü çalıştırın.
/// </summary>
public static class OneWayGatePrefabBuilder
{
    public const string SourcePath = "Assets/Prefabs/Level/Pieces/Barriers/Barrier_Moving_Striped_3m.prefab";
    public const string FolderPath = "Assets/Prefabs/Level/Pieces/Mechanics";
    public const string PrefabPath = FolderPath + "/OneWayGate.prefab";

    [MenuItem("Parking School/Level/Build One Way Gate")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return "OneWayGate prefabı zaten var.";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath) == null) return "Kaynak prefab yok: " + SourcePath;

        if (!AssetDatabase.IsValidFolder(FolderPath)) AssetDatabase.CreateFolder("Assets/Prefabs/Level/Pieces", "Mechanics");
        if (!AssetDatabase.CopyAsset(SourcePath, PrefabPath)) return "Kopyalanamadı: " + SourcePath;

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            root.name = "OneWayGate";
            MovingBarrier mb = root.GetComponent<MovingBarrier>();
            if (mb == null) return "Kaynak prefabta MovingBarrier yok.";

            var mso = new SerializedObject(mb);
            SerializedProperty segs = mso.FindProperty("segments");
            var segList = new Object[segs.arraySize];
            for (int i = 0; i < segList.Length; i++) segList[i] = segs.GetArrayElementAtIndex(i).objectReferenceValue;
            Object arm = mso.FindProperty("armCollider").objectReferenceValue;
            Object ind = mso.FindProperty("indicator").objectReferenceValue;
            Object.DestroyImmediate(mb);

            OneWayGate gate = root.GetComponent<OneWayGate>();
            if (gate == null) gate = root.AddComponent<OneWayGate>();
            var gso = new SerializedObject(gate);
            SerializedProperty gsegs = gso.FindProperty("segments");
            gsegs.arraySize = segList.Length;
            for (int i = 0; i < segList.Length; i++) gsegs.GetArrayElementAtIndex(i).objectReferenceValue = segList[i];
            gso.FindProperty("armCollider").objectReferenceValue = arm;
            gso.FindProperty("indicator").objectReferenceValue = ind;
            gso.ApplyModifiedPropertiesWithoutUndo();

            BoxCollider zone = root.GetComponent<BoxCollider>();
            if (zone == null) zone = root.AddComponent<BoxCollider>();
            zone.isTrigger = true;
            zone.center = new Vector3(0f, 1f, 0f);
            zone.size = new Vector3(6f, 2f, 7f);   // geçit boyunca ±3,5 m, yanlara ±3 m

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        return "OneWayGate prefabı üretildi: " + PrefabPath;
    }
}
#endif
