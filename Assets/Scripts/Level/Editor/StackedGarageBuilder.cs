#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// E4 (yeniden): katların gerçekten üst üste bindiği iki katlı otopark prototipi (elle tasarlanmış, katalogda değil).
/// Eski arka arkaya dizilen prototipten (MultiStoryPrototypeBuilder) bağımsızdır; ikisi de korunur.
///
/// Düzen (seviye yerel metre, +Z yukarı): alan x -10..10, z 0..48. Kat yüksekliği 3 m.
///  - Rampa: x 4..8, z 8..28 (20 m, en dik yerde yaklaşık 9,7 derece), 1. kata çıkar. Kenarları yerden yukarı dolu duvardır
///    (altına girilemez; LevelLayoutChecker yandan sızamaz).
///  - Platform ('Deck', dolu blok): x 2..10, z 28..36, üst yüzey 3 m.
///  - 1. kat döşemesi ('Slabs' grubu): Slab_West x -10..2, z 8..48; Slab_East x 2..10, z 36..48. Rampanın üstü (x 2..10, z 8..28) açık.
///    Döşeme alt yüzü 2,7 m: alt kattaki araç (1,9 m payla) altından geçer. Kenarlarda 0,7 m korkuluk ('Parapets').
///  - Park hedefi 1. katta (-5, 3, 42): zemin katın tam üstünde. Zemin katta 2 kolon (alt kata ait engel).
/// 'Slabs' grubu LevelLayoutChecker'ı çok katlı moda sokar.
///
/// Menü: Parking School/Level/Build Stacked Garage Prototype (yeniden çalıştırılırsa prefab baştan üretilir).
/// Çıktı: Assets/Prefabs/Level/Prototypes/Level_Proto_Garage.prefab
/// </summary>
public static class StackedGarageBuilder
{
    private const string Folder = "Assets/Prefabs/Level/Prototypes";
    private const string OutPath = Folder + "/Level_Proto_Garage.prefab";
    private const string TempPath = "Assets/Prefabs/Level/Levels/Level_1_98.prefab";

    private const float FloorHeight = 3f;
    private const float SlabThickness = 0.3f;
    private const float RailHeight = 0.7f;
    private const float RampX = 6f;
    private const float RampZ0 = 8f;
    private const float RampLength = 20f;
    private const float RampHalfWidth = 2f;
    private const float EaseLength = 2.5f;
    private const float RampThickness = 0.3f;

    private const string Spec =
        "level 98 spawn=6,3,0 minGears=1\n" +
        "area -10 0 10 48\n" +
        "slot perp 1 -5 42 0 target=1\n";

    [MenuItem("Parking School/Level/Build Stacked Garage Prototype")]
    private static void BuildMenu()
    {
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Prefabs/Level", "Prototypes");

        ClassOneEnvBuilder.Build(Spec, false, 98);
        AssetDatabase.DeleteAsset(OutPath);
        string err = AssetDatabase.MoveAsset(TempPath, OutPath);
        if (!string.IsNullOrEmpty(err)) return "Prefab taşınamadı: " + err;

        GameObject root = PrefabUtility.LoadPrefabContents(OutPath);
        try
        {
            root.name = "Level_Proto_Garage";
            Construct(root);
            PrefabUtility.SaveAsPrefabAsset(root, OutPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "Üst üste katlı otopark prototipi üretildi: " + OutPath + "\n" + LevelLayoutChecker.Describe(OutPath);
    }

    private static void Construct(GameObject root)
    {
        Transform floor = root.transform.Find("Floor");
        Transform obstacles = root.transform.Find("Obstacles");

        Material floorMat = null;
        GameObject floorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Level/Pieces/Floors/Floor_Asphalt_5x5.prefab");
        if (floorPrefab != null)
        {
            Renderer fr = floorPrefab.GetComponentInChildren<Renderer>();
            if (fr != null) floorMat = fr.sharedMaterial;
        }
        Material concrete = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Level/Level_Concrete.mat");

        BuildRamp(floor, obstacles, floorMat, concrete);

        // 1. kat döşemeleri (alt yüzü 2,7 m). Checker: 'Slabs' grubu varlığı çok katlı modu açar.
        Transform slabs = new GameObject("Slabs").transform;
        slabs.SetParent(root.transform, false);
        float slabY = FloorHeight - SlabThickness * 0.5f;
        Box(slabs, "Slab_West", new Vector3(-4f, slabY, 28f), Quaternion.identity, new Vector3(12f, SlabThickness, 40f), concrete);
        Box(slabs, "Slab_East", new Vector3(6f, slabY, 42f), Quaternion.identity, new Vector3(8f, SlabThickness, 12f), concrete);

        // 1. kat korkulukları: dış kenarlar, rampa deliği kenarı, platform ön kenarı (rampa genişliği açık).
        Transform parapets = new GameObject("Parapets_Floor1").transform;
        parapets.SetParent(obstacles, false);
        float ry = FloorHeight + RailHeight * 0.5f;
        Box(parapets, "Parapet_West", new Vector3(-9.85f, ry, 28f), Quaternion.identity, new Vector3(0.3f, RailHeight, 40f), concrete);
        Box(parapets, "Parapet_North", new Vector3(0f, ry, 47.85f), Quaternion.identity, new Vector3(20f, RailHeight, 0.3f), concrete);
        Box(parapets, "Parapet_East", new Vector3(9.85f, ry, 38f), Quaternion.identity, new Vector3(0.3f, RailHeight, 20f), concrete);
        Box(parapets, "Parapet_SouthWest", new Vector3(-4f, ry, 8.15f), Quaternion.identity, new Vector3(12f, RailHeight, 0.3f), concrete);
        Box(parapets, "Parapet_HoleEdge", new Vector3(1.85f, ry, 18f), Quaternion.identity, new Vector3(0.3f, RailHeight, 20f), concrete);
        Box(parapets, "Parapet_DeckFrontL", new Vector3(3f, ry, 28.15f), Quaternion.identity, new Vector3(2f, RailHeight, 0.3f), concrete);
        Box(parapets, "Parapet_DeckFrontR", new Vector3(9f, ry, 28.15f), Quaternion.identity, new Vector3(2f, RailHeight, 0.3f), concrete);

        // Zemin kata ait engeller: döşemenin altında iki kolon (1. kat için engel değil).
        Transform columns = new GameObject("Columns_Ground").transform;
        columns.SetParent(obstacles, false);
        Box(columns, "Column_G1", new Vector3(-2f, 1.35f, 24f), Quaternion.identity, new Vector3(0.6f, 2.7f, 0.6f), concrete);
        Box(columns, "Column_G2", new Vector3(-8f, 1.35f, 40f), Quaternion.identity, new Vector3(0.6f, 2.7f, 0.6f), concrete);

        // Park hedefi ve slot çizgisi 1. kata alınır.
        Transform slot = root.transform.Find("ParkingSlot");
        if (slot != null)
        {
            for (int i = 0; i < slot.childCount; i++)
            {
                Transform c = slot.GetChild(i);
                Vector3 p = c.position;
                c.position = new Vector3(p.x, FloorHeight, p.z);
            }
        }
    }

    /// <summary>Rampa yüksekliği: uçlarda yumuşak geçiş (EaseLength), ortada sabit eğim. z = rampa başından uzaklık.</summary>
    private static float Profile(float z)
    {
        float s = FloorHeight / (RampLength - EaseLength);
        if (z < EaseLength) return s * z * z / (2f * EaseLength);
        if (z > RampLength - EaseLength)
        {
            float d = RampLength - z;
            return FloorHeight - s * d * d / (2f * EaseLength);
        }
        return s * EaseLength * 0.5f + s * (z - EaseLength);
    }

    private static void BuildRamp(Transform floor, Transform obstacles, Material floorMat, Material railMat)
    {
        Transform g = new GameObject("Ramp_0").transform;
        g.SetParent(floor, false);
        g.localPosition = new Vector3(RampX, 0f, RampZ0);

        Transform rails = new GameObject("Ramp_0_Rails").transform;
        rails.SetParent(obstacles, false);
        rails.localPosition = new Vector3(RampX, 0f, RampZ0);

        int count = Mathf.RoundToInt(RampLength);
        for (int i = 0; i < count; i++)
        {
            float za = i, zb = i + 1f;
            float ya = Profile(za), yb = Profile(zb);
            float dz = zb - za, dy = yb - ya;
            float len = Mathf.Sqrt(dz * dz + dy * dy);
            float ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
            float rad = ang * Mathf.Deg2Rad;
            Vector3 n = new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad));
            Vector3 mid = new Vector3(0f, (ya + yb) * 0.5f, (za + zb) * 0.5f);

            Box(g, "Ramp_Seg" + i, mid - n * (RampThickness * 0.5f), Quaternion.Euler(-ang, 0f, 0f),
                new Vector3(RampHalfWidth * 2f, RampThickness, len), floorMat);

            // Yan duvarlar yerden başlar: rampanın altına girilemez, yandan rampaya çıkılamaz.
            float wallH = Mathf.Max(ya, yb) + 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                Box(rails, "Rail_Ramp_" + i + (side < 0 ? "L" : "R"),
                    new Vector3(side * (RampHalfWidth + 0.15f), wallH * 0.5f, (za + zb) * 0.5f),
                    Quaternion.identity, new Vector3(0.3f, wallH, dz), railMat);
            }
        }

        // Platform: x 2..10 (rampa merkezinden +-4), z 28..36, yerden 3 m'ye dolu blok.
        Box(g, "Deck", new Vector3(0f, FloorHeight * 0.5f, RampLength + 4f), Quaternion.identity, new Vector3(8f, FloorHeight, 8f), floorMat);
    }

    private static GameObject Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        return go;
    }
}
#endif
