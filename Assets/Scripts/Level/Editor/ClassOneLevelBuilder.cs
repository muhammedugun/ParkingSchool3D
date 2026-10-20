#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sınıf 1 seviye üretici (Yapılacaklar 10.1 ve sonrası). Seviyeleri kısa bir metin tanımından üretir:
/// Level_1_03 prefab'ının kopyası (zemin, çit, kaldırım, dekor, LevelRoot) alınır; park yeri, hedef, doğma noktası
/// ve engeller tanıma göre yeniden kurulur. Ardından LevelData asset'i oluşturulur ve LevelCatalog'a eklenir.
///
/// Tanım biçimi (x, z metre; yaw derece; seviye yerel koordinatları, araç +Z'ye bakar, park sırası z = 12):
///   level 4 bays=3 slotX=0 target=0 spawn=-6,-4,0
///   cone x z
///   car x z [yaw]        park halindeki araç (rastgele model/renk)
///   wall5 x z yaw        tuğla duvar 5 m      wall25 x z yaw   tuğla duvar 2,5 m      pillar x z
///   barrier2 x z yaw     şeritli bariyer 2 m  barrier3 x z yaw 3 m  barrier_construction x z yaw inşaat bariyeri (1.6 m)
///   barrier_moving x z yaw [closed=2 open=2 move=0.8 offset=0]   hareketli bariyer (süreler sn; offset = döngü başlangıç kayması)

///   gate x z [yaw]       iki duvarlı geçit (rahat, boşluk 2,8 m)      gateT x z [yaw]  dar geçit (2,2 m)
/// '#' ile başlayan satırlar yorumdur. Bir 'level' satırı yeni seviye başlatır.
///
/// Ölçüler LevelMetrics'e uygun olmalıdır (park yeri rahat).
/// </summary>
public static class ClassOneLevelBuilder
{
    private const string LevelsFolder = "Assets/Prefabs/Level/Levels";
    private const string DataFolder = "Assets/ScriptableObjects/Levels";
    private const string BasePrefab = "Assets/Prefabs/Level/LevelBase.prefab";
    private const string PiecesRoot = "Assets/Prefabs/Level/Pieces";
    private const float SlotRowZ = 12f;

    // Seviye tanımları ClassOneLevelSpecs.cs içindedir.

    private sealed class Item
    {
        public string kind;
        public float x, z, yaw;
        public float sx = 1f;
        // Yalnızca barrier_moving: -1 = prefab varsayılanı
        public float closed = -1f, open = -1f, move = -1f, offset;
    }

    private sealed class Spec
    {
        public int levelNo;
        public int bays = 3;
        public float slotX, targetX;
        public float spawnX, spawnZ, spawnYaw;
        public int minGears;
        public readonly List<Item> items = new List<Item>();
    }

    [MenuItem("Parking School/Level/Build Class 1 Levels 2-8")]
    private static void BuildMenu()
    {
        Debug.Log(Build(ClassOneLevelSpecs.Levels2To8, true));
    }

    /// <summary>Metin tanımındaki seviyeleri üretir; register true ise LevelData ve katalog da güncellenir. Rapor metni döndürür.</summary>
    public static string Build(string specText, bool register)
    {
        var report = new StringBuilder();
        List<Spec> specs = Parse(specText, report);

        foreach (Spec spec in specs)
        {
            string path = BuildPrefab(spec);
            report.AppendLine(Path.GetFileNameWithoutExtension(path) + ": üretildi");
            if (register) Register(spec, path);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return report.ToString();
    }

    // ------------------------------------------------------------------ AYRIŞTIRMA

    private static List<Spec> Parse(string text, StringBuilder report)
    {
        var list = new List<Spec>();
        Spec cur = null;

        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;

            string[] t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (t[0] == "level")
            {
                cur = new Spec { levelNo = int.Parse(t[1], CultureInfo.InvariantCulture) };
                for (int i = 2; i < t.Length; i++)
                {
                    string[] kv = t[i].Split('=');
                    if (kv.Length != 2) continue;
                    switch (kv[0])
                    {
                        case "bays": cur.bays = int.Parse(kv[1], CultureInfo.InvariantCulture); break;
                        case "minGears": cur.minGears = int.Parse(kv[1], CultureInfo.InvariantCulture); break;
                        case "slotX": cur.slotX = F(kv[1]); break;
                        case "target": cur.targetX = F(kv[1]); break;
                        case "spawn":
                            string[] s = kv[1].Split(',');
                            cur.spawnX = F(s[0]); cur.spawnZ = F(s[1]); cur.spawnYaw = s.Length > 2 ? F(s[2]) : 0f;
                            break;
                    }
                }
                list.Add(cur);
                continue;
            }

            if (cur == null) { report.AppendLine("Uyarı: 'level' satırından önce öğe: " + line); continue; }

            switch (t[0])
            {
                case "wallh": AddWallLine(cur, true, F(t[1]), F(t[2]), F(t[3])); continue;
                case "wallv": AddWallLine(cur, false, F(t[1]), F(t[2]), F(t[3])); continue;
                case "coneh": AddConeLine(cur, true, F(t[1]), F(t[2]), F(t[3]), t.Length > 4 ? F(t[4]) : 1.5f); continue;
                case "conev": AddConeLine(cur, false, F(t[1]), F(t[2]), F(t[3]), t.Length > 4 ? F(t[4]) : 1.5f); continue;
            }

            var item = new Item { kind = t[0], x = F(t[1]), z = F(t[2]) };
            for (int ti = 3; ti < t.Length; ti++)
            {
                string[] optParts = t[ti].Split('=');
                if (optParts.Length == 2)
                {
                    switch (optParts[0])
                    {
                        case "closed": item.closed = F(optParts[1]); break;
                        case "open": item.open = F(optParts[1]); break;
                        case "move": item.move = F(optParts[1]); break;
                        case "offset": item.offset = F(optParts[1]); break;
                    }
                }
                else if (ti == 3) item.yaw = F(t[ti]);
            }
            cur.items.Add(item);
        }

        return list;
    }

    private static float F(string s)
    {
        return float.Parse(s, CultureInfo.InvariantCulture);
    }

private const float FenceEdge = 15.04f;

    private static void AddWall(Spec spec, string kind, bool horizontal, float fixedCoord, float along, float scaleX)
    {
        spec.items.Add(new Item
        {
            kind = kind,
            x = horizontal ? along : fixedCoord,
            z = horizontal ? fixedCoord : along,
            yaw = horizontal ? 0f : 90f,
            sx = scaleX
        });
    }

    /// <summary>Düz tuğla duvar hattı: wallh sabitZ x0 x1 (yatay) ya da wallv sabitX z0 z1 (dikey). Uç, çite değmiyorsa sütun eklenir.</summary>
    private static void AddWallLine(Spec spec, bool horizontal, float fixedCoord, float a, float b)
    {
        if (a > b) { float tmp = a; a = b; b = tmp; }
        float len = b - a;
        if (len < 0.3f) return;

        if (len <= 2.6f)
        {
            AddWall(spec, "wall25", horizontal, fixedCoord, (a + b) * 0.5f, len / 2.6f);
        }
        else
        {
            int n = Mathf.CeilToInt(len / 5f - 0.001f);
            float seg = len / n;
            for (int i = 0; i < n; i++) AddWall(spec, "wall5", horizontal, fixedCoord, a + seg * (i + 0.5f), seg / 5f * 1.01f);
        }

        float lowFence = horizontal ? -FenceEdge : -9.9f;
        float highFence = horizontal ? FenceEdge : 14.0f;
        if (a > lowFence + 0.1f) spec.items.Add(new Item { kind = "pillar", x = horizontal ? a : fixedCoord, z = horizontal ? fixedCoord : a });
        if (b < highFence - 0.1f) spec.items.Add(new Item { kind = "pillar", x = horizontal ? b : fixedCoord, z = horizontal ? fixedCoord : b });
    }

    /// <summary>Koni hattı: coneh sabitZ x0 x1 [aralık] ya da conev sabitX z0 z1 [aralık]. Uçlar dahil, eşit aralıklı.</summary>
    private static void AddConeLine(Spec spec, bool horizontal, float fixedCoord, float a, float b, float step)
    {
        if (a > b) { float tmp = a; a = b; b = tmp; }
        float len = b - a;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(0.5f, step)));
        for (int i = 0; i <= n; i++)
        {
            float p = a + len * i / n;
            spec.items.Add(new Item { kind = "cone", x = horizontal ? p : fixedCoord, z = horizontal ? fixedCoord : p });
        }
    }

    /// <summary>Tek bir seviyeyi tanım metninden üretir (kayıt isteğe bağlı).</summary>
    public static string BuildOne(string specText, int levelNo, bool register)
    {
        List<Spec> all = Parse(specText, new StringBuilder());
        var report = new StringBuilder();
        foreach (Spec spec in all)
        {
            if (spec.levelNo != levelNo) continue;
            string path = BuildPrefab(spec);
            if (register) Register(spec, path);
            report.AppendLine(Path.GetFileNameWithoutExtension(path) + ": üretildi");
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return report.ToString();
    }



    // ------------------------------------------------------------------ PREFAB ÜRETİMİ

    private static string PrefabFor(string kind)
    {
        switch (kind)
        {
            case "cone": return PiecesRoot + "/Cones/Cone.prefab";
            case "car": return "Assets/Prefabs/Level/ParkedCars/ParkedSpot_Random.prefab";
            case "wall5": return PiecesRoot + "/Walls/Wall_Brick_5m.prefab";
            case "wall25": return PiecesRoot + "/Walls/Wall_Brick_2_5m.prefab";
            case "pillar": return PiecesRoot + "/Walls/Wall_Pillar.prefab";
            case "barrier2": return PiecesRoot + "/Barriers/Barrier_Striped_2m.prefab";
            case "barrier3": return PiecesRoot + "/Barriers/Barrier_Striped_3m.prefab";
            case "barrier_construction": return PiecesRoot + "/Barriers/Barrier_Construction.prefab";
            case "barrier_moving": return PiecesRoot + "/Barriers/Barrier_Moving_Striped_3m.prefab";

            case "gate": return PiecesRoot + "/Passages/Passage_Comfortable.prefab";
            case "gateT": return PiecesRoot + "/Passages/Passage_Tight.prefab";
            default: return null;
        }
    }

    private static string BuildPrefab(Spec spec)
    {
        string name = "Level_1_" + spec.levelNo.ToString("00");
        string path = LevelsFolder + "/" + name + ".prefab";

        AssetDatabase.DeleteAsset(path);
        if (!AssetDatabase.CopyAsset(BasePrefab, path)) throw new InvalidOperationException("Taban prefab kopyalanamadı: " + BasePrefab);

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = name;

            // Park yeri ve hedef
            Transform slotGroup = root.transform.Find("ParkingSlot");
            for (int i = slotGroup.childCount - 1; i >= 0; i--)
            {
                Transform c = slotGroup.GetChild(i);
                if (c.GetComponent<ParkingTarget>() == null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }

            string slotPath = PiecesRoot + "/Slots/Slot_Perp_x" + spec.bays + "_Comfortable.prefab";
            GameObject slotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(slotPath);
            if (slotPrefab == null) throw new InvalidOperationException("Park yeri prefab'ı yok: " + slotPath);
            GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(slotPrefab, slotGroup);
            slot.transform.localPosition = new Vector3(spec.slotX, 0f, SlotRowZ);
            slot.transform.localRotation = Quaternion.identity;

            ParkingTarget target = slotGroup.GetComponentInChildren<ParkingTarget>(true);
            target.transform.localPosition = new Vector3(spec.targetX, 0f, SlotRowZ);
            target.transform.localRotation = Quaternion.identity;

            // Engeller
            Transform obstacles = root.transform.Find("Obstacles");
            if (obstacles == null)
            {
                var go = new GameObject("Obstacles");
                go.transform.SetParent(root.transform, false);
                obstacles = go.transform;
            }
            for (int i = obstacles.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(obstacles.GetChild(i).gameObject);

            foreach (Item item in spec.items)
            {
                string p = PrefabFor(item.kind);
                GameObject prefab = p != null ? AssetDatabase.LoadAssetAtPath<GameObject>(p) : null;
                if (prefab == null) throw new InvalidOperationException("Bilinmeyen öğe ya da prefab yok: " + item.kind);

                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, obstacles);
                inst.transform.localPosition = new Vector3(item.x, 0f, item.z);
                inst.transform.localRotation = Quaternion.Euler(0f, item.yaw, 0f);
                inst.transform.localScale = new Vector3(item.sx, 1f, 1f);
                inst.name = item.kind == "car"
                    ? "ParkedSpot_" + item.x.ToString("0.0", CultureInfo.InvariantCulture) + "_" + item.z.ToString("0.0", CultureInfo.InvariantCulture)
                    : prefab.name;

                if (item.kind == "barrier_moving")
                {
                    var mb = inst.GetComponent<MovingBarrier>();
                    if (mb != null)
                    {
                        var mso = new SerializedObject(mb);
                        if (item.closed >= 0f) mso.FindProperty("closedHold").floatValue = item.closed;
                        if (item.open >= 0f) mso.FindProperty("openHold").floatValue = item.open;
                        if (item.move > 0f) mso.FindProperty("moveTime").floatValue = item.move;
                        mso.FindProperty("startOffset").floatValue = item.offset;
                        mso.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

            }

            // Doğma noktası
            Transform spawn = root.transform.Find("CarSpawnPoint");
            spawn.localPosition = new Vector3(spec.spawnX, 0f, spec.spawnZ);
            spawn.localRotation = Quaternion.Euler(0f, spec.spawnYaw, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        return path;
    }

    // ------------------------------------------------------------------ KAYIT (LevelData + katalog)

    private static void Register(Spec spec, string prefabPath)
    {
        string name = "Level_1_" + spec.levelNo.ToString("00");
        string dataPath = DataFolder + "/" + name + ".asset";

        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<LevelData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }

        var so = new SerializedObject(data);
        so.FindProperty("classNo").intValue = 1;
        so.FindProperty("levelNo").intValue = spec.levelNo;
        so.FindProperty("levelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        so.FindProperty("isTimed").boolValue = false;
        so.FindProperty("isExam").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);

        LevelCatalog catalog = LevelCatalog.Load();
        var cs = new SerializedObject(catalog);
        SerializedProperty levels = cs.FindProperty("levels");
        for (int i = 0; i < levels.arraySize; i++)
        {
            if (levels.GetArrayElementAtIndex(i).objectReferenceValue == data) return;
        }
        levels.arraySize++;
        levels.GetArrayElementAtIndex(levels.arraySize - 1).objectReferenceValue = data;
        cs.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }
}
#endif
