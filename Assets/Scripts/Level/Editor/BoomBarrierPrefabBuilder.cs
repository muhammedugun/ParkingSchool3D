#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// D3: BoomBarrier prefabını üretir. Kaynak: Barrier_Moving_Striped_3m (aynı gövde, kol ve ışık). MovingBarrier bileşeni kaldırılır,
/// yerine BoomBarrier eklenir; kol (Arm) menteşe noktasına (Pivot) bağlanır, köke kapının iki yanını kaplayan sensör bölgesi eklenir.
/// ClassOneEnvBuilder prefab yoksa bunu kendisi çağırır. Prefab varsa dokunmaz; yeniden üretmek için prefabı silip menüyü çalıştırın.
/// </summary>
public static class BoomBarrierPrefabBuilder
{
    public const string SourcePath = "Assets/Prefabs/Level/Pieces/Barriers/Barrier_Moving_Striped_3m.prefab";
    public const string FolderPath = "Assets/Prefabs/Level/Pieces/Mechanics";
    public const string PrefabPath = FolderPath + "/BoomBarrier.prefab";

    // MovingBarrier ile aynı geometri (yerel uzay, metre).
    private const float ArmStartX = -1.1f;
    private const float ArmLength = 2.6f;
    private const float ArmY = 0.72f;

    [MenuItem("Parking School/Level/Build Boom Barrier")]
    public static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return "BoomBarrier prefabı zaten var.";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath) == null) return "Kaynak prefab yok: " + SourcePath;

        if (!AssetDatabase.IsValidFolder(FolderPath)) AssetDatabase.CreateFolder("Assets/Prefabs/Level/Pieces", "Mechanics");
        if (!AssetDatabase.CopyAsset(SourcePath, PrefabPath)) return "Kopyalanamadı: " + SourcePath;

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        string result;
        try
        {
            root.name = "BoomBarrier";
            MovingBarrier mb = root.GetComponent<MovingBarrier>();
            if (mb == null) { result = "Kaynak prefabta MovingBarrier yok."; }
            else
            {
                var mso = new SerializedObject(mb);
                Object indicator = mso.FindProperty("indicator").objectReferenceValue;
                BoxCollider armCollider = mso.FindProperty("armCollider").objectReferenceValue as BoxCollider;
                Object.DestroyImmediate(mb);

                // Kol (Arm): segmentler tam uzunlukta ve sabit görünür; collider kolun tamamını kaplar.
                Transform arm = armCollider != null ? armCollider.transform : root.transform.Find("Arm");
                if (arm == null) { result = "Kaynak prefabta Arm yok."; }
                else
                {
                    for (int i = 0; i < arm.childCount; i++)
                    {
                        Transform seg = arm.GetChild(i);
                        seg.gameObject.SetActive(true);
                        float len = ArmLength / arm.childCount;
                        seg.localPosition = new Vector3(ArmStartX + len * (i + 0.5f), ArmY, 0f);
                        seg.localScale = new Vector3(len, 0.28f, 0.10f);
                    }
                    if (armCollider == null) armCollider = arm.gameObject.AddComponent<BoxCollider>();
                    armCollider.isTrigger = false;
                    armCollider.center = new Vector3(ArmStartX + ArmLength * 0.5f, ArmY, 0f);
                    armCollider.size = new Vector3(ArmLength, 0.28f, 0.10f);
                    armCollider.enabled = true;

                    // Menteşe: kolun başında, gövdeye bitişik. Kol dünya konumunu koruyarak menteşenin altına alınır.
                    var pivotGo = new GameObject("Pivot");
                    pivotGo.transform.SetParent(root.transform, false);
                    pivotGo.transform.localPosition = new Vector3(ArmStartX, ArmY, 0f);
                    arm.SetParent(pivotGo.transform, true);

                    BoomBarrier boom = root.GetComponent<BoomBarrier>();
                    if (boom == null) boom = root.AddComponent<BoomBarrier>();
                    var bso = new SerializedObject(boom);
                    bso.FindProperty("pivot").objectReferenceValue = pivotGo.transform;
                    bso.FindProperty("armCollider").objectReferenceValue = armCollider;
                    bso.FindProperty("indicator").objectReferenceValue = indicator;
                    bso.ApplyModifiedPropertiesWithoutUndo();

                    // Sensör bölgesi: geçit boyunca ±3,5 m, yanlara ±3 m (OneWayGate ile aynı).
                    BoxCollider zone = null;
                    foreach (BoxCollider bc in root.GetComponents<BoxCollider>()) if (bc.isTrigger) { zone = bc; break; }
                    if (zone == null) zone = root.AddComponent<BoxCollider>();
                    zone.isTrigger = true;
                    zone.center = new Vector3(0f, 1f, 0f);
                    zone.size = new Vector3(6f, 2f, 7f);

                    PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                    result = "BoomBarrier prefabı üretildi: " + PrefabPath;
                }
            }
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        return result;
    }
}
#endif
