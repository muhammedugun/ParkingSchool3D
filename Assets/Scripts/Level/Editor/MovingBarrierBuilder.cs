using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hareketli bariyer prefab'ını üretir (Level 7): Barrier_Moving_Striped_3m.
///
/// Menü: Parking School > Level > Build Moving Barrier
///
/// Yapı:
///   Barrier_Moving_Striped_3m  (LevelPiece = Barrier, MovingBarrier)
///   ├── Post       sabit gövde (solda) + collider + BlobShadow
///   ├── Indicator  gövdenin üstündeki durum ışığı
///   └── Arm        hareketli çubuğun collider'ı
///       └── Seg_0..Seg_8   kırmızı/beyaz segmentler (soldan sağa)
///
/// Pivot: taban ortası, uzun eksen X, gövde solda (-X). Gövdeyi sağa almak için parçayı Y ekseninde 180 derece çevir.
/// Malzemeler Level_Red / Level_White / Level_Metal (LevelPieceBuilder'ınkiler) olarak yeniden kullanılır.
/// Prefab aynı yolda ve aynı GUID ile güncellenir.
/// </summary>
public static class MovingBarrierBuilder
{
    private const string PrefabPath = "Assets/Prefabs/Level/Pieces/Barriers/Barrier_Moving_Striped_3m.prefab";
    private const string MatRoot = "Assets/Materials/Level";
    private const string LightMaterialPath = MatRoot + "/Level_BarrierLight.mat";

    private const float Length = 3f;
    private const float PostWidth = 0.4f;
    private const float PostHeight = 0.9f;
    private const float PostDepth = 0.3f;

    private const float ArmY = 0.72f;
    private const float ArmHeight = 0.28f;
    private const float ArmThickness = 0.1f;
    private const int SegmentCount = 9;

    [MenuItem("Parking School/Level/Build Moving Barrier")]
    public static void Build()
    {
        Material red = LoadMaterial("Level_Red");
        Material white = LoadMaterial("Level_White");
        Material metal = LoadMaterial("Level_Metal");
        if (red == null || white == null || metal == null)
        {
            Debug.LogError("MovingBarrierBuilder: Level_Red/White/Metal malzemeleri yok. " +
                           "Önce Parking School > Level > Build Modular Pieces menüsünü çalıştır.");
            return;
        }

        Material lightMat = EnsureLightMaterial();
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

        float postX = -Length * 0.5f + PostWidth * 0.5f;
        float armStartX = -Length * 0.5f + PostWidth;
        float armLength = Length - PostWidth;

        var root = new GameObject("Barrier_Moving_Striped_3m");

        // Sabit gövde
        GameObject post = AddPart(root.transform, "Post", cube, metal,
            new Vector3(postX, PostHeight * 0.5f, 0f), new Vector3(PostWidth, PostHeight, PostDepth), true);
        post.AddComponent<BoxCollider>();
        post.AddComponent<BlobShadow>().Configure(BlobShadowShape.Box, 1.3f);

        // Durum ışığı
        GameObject indicatorGo = AddPart(root.transform, "Indicator", cube, lightMat,
            new Vector3(postX, PostHeight + 0.07f, 0f), new Vector3(0.16f, 0.14f, 0.16f), false);

        // Hareketli çubuk
        var arm = new GameObject("Arm");
        arm.transform.SetParent(root.transform, false);
        var armCollider = arm.AddComponent<BoxCollider>();
        armCollider.center = new Vector3(armStartX + armLength * 0.5f, ArmY, 0f);
        armCollider.size = new Vector3(armLength, ArmHeight, ArmThickness);

        float segLength = armLength / SegmentCount;
        var segments = new Transform[SegmentCount];
        for (int i = 0; i < SegmentCount; i++)
        {
            float x = armStartX + (i + 0.5f) * segLength;
            GameObject seg = AddPart(arm.transform, "Seg_" + i, cube, i % 2 == 0 ? red : white,
                new Vector3(x, ArmY, 0f), new Vector3(segLength, ArmHeight, ArmThickness), true);
            segments[i] = seg.transform;
        }

        // Bileşenler
        var movingBarrier = root.AddComponent<MovingBarrier>();
        var so = new SerializedObject(movingBarrier);
        SerializedProperty segProp = so.FindProperty("segments");
        segProp.arraySize = SegmentCount;
        for (int i = 0; i < SegmentCount; i++)
            segProp.GetArrayElementAtIndex(i).objectReferenceValue = segments[i];
        so.FindProperty("armCollider").objectReferenceValue = armCollider;
        so.FindProperty("indicator").objectReferenceValue = indicatorGo.GetComponent<Renderer>();
        so.FindProperty("armStartX").floatValue = armStartX;
        so.FindProperty("fullLength").floatValue = armLength;
        so.FindProperty("armY").floatValue = ArmY;
        so.FindProperty("armHeight").floatValue = ArmHeight;
        so.FindProperty("armThickness").floatValue = ArmThickness;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<LevelPiece>().Configure(LevelPieceType.Barrier,
            new Vector3(Length, PostHeight, 0.5f), new Vector3(0f, PostHeight * 0.5f, 0f),
            false, MetricTolerance.Comfortable);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("MovingBarrierBuilder: " + PrefabPath + " üretildi.", prefab);
    }

    private static GameObject AddPart(Transform parent, string name, Mesh mesh, Material material,
        Vector3 position, Vector3 scale, bool castShadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    private static Material LoadMaterial(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(MatRoot + "/" + name + ".mat");
    }

    /// <summary>Gösterge ışığı malzemesi: emisyon açık, rengi çalışma anında MovingBarrier verir.</summary>
    private static Material EnsureLightMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(LightMaterialPath);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Level_BarrierLight" };
        mat.SetColor("_BaseColor", new Color(0.2f, 1f, 0.35f));
        mat.SetFloat("_Smoothness", 0.3f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.2f, 1f, 0.35f) * 1.6f);
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        AssetDatabase.CreateAsset(mat, LightMaterialPath);
        return mat;
    }
}
