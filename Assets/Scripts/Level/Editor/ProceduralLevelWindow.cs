#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Prosedürel seviye üretici penceresi. Menü: Parking School > Level > Procedural Level Generator
///
/// Akış: "Üret ve Önizle" rastgele bir seviye üretir, geçici Level_1_99 prefab'ı olarak kurar ve açık sahneye ekler.
/// Beğenirseniz "Seviyeye Ekle" aynı seviyeyi seviye numarasıyla kaydeder + LevelData oluşturur + kataloga ekler.
/// Beğenmezseniz tekrar "Üret ve Önizle"ye basın; önceki önizleme silinir.
/// </summary>
public class ProceduralLevelWindow : EditorWindow
{
    private const int PreviewNo = 99;
    private const string LevelsFolder = "Assets/Prefabs/Level/Levels";
    private const string PreviewPath = LevelsFolder + "/Level_1_99.prefab";
    private const string DataFolder = "Assets/ScriptableObjects/Levels";
    private const string BackupFolder = "Assets/Prefabs/Level/LevelBackups";
    private const string SeedFilePath = "Assets/ScriptableObjects/Levels/LevelSeeds.json";
    private const string PreviewName = "LEVEL_ONIZLEME (kaydetme)";

    [SerializeField] private int levelNo;
    [SerializeField] private bool autoDifficulty = true;
    [SerializeField] private int difficulty = 5;
    [SerializeField] private int seed = 1;
    [SerializeField] private bool newSeedEachTime = true;
    [SerializeField] private bool movingLine = true;
    [SerializeField] private bool movingCircle = true;
    [SerializeField] private bool parking;
    [SerializeField] private int parkingFloors = 2;
    [SerializeField] private float parkingWidth = 30f;
    [SerializeField] private bool ice;
    [SerializeField] private int iceCount = 1;
    [SerializeField] private string spec = "";
    [SerializeField] private int lastSeed;
    [SerializeField] private int lastDifficulty;
    [SerializeField] private string lastLayout = "";
    [SerializeField] private bool lastMovingLine;
    [SerializeField] private bool lastMovingCircle;
    [SerializeField] private bool lastParking;
    [SerializeField] private int lastParkingFloors = 2;
    [SerializeField] private float lastParkingWidth = 30f;
    [SerializeField] private bool lastIce;
    [SerializeField] private int lastIceCount = 1;
    [SerializeField] private string report = "";
    [SerializeField] private Vector3 boundsCenter;
    [SerializeField] private Vector3 boundsSize;
    private Vector2 scroll;

    [MenuItem("Parking School/Level/Procedural Level Generator")]
    private static void Open() { GetWindow<ProceduralLevelWindow>("Level Generator"); }

    private void OnEnable()
    {
        if (levelNo <= 0) levelNo = NextLevelNo();
    }

    private void OnDestroy()
    {
        ClearPreviewInstance();
        AssetDatabase.DeleteAsset(PreviewPath);
    }

    /// <summary>Zorluk seviye 1'den 40'a eşit aralıkla 1'den 10'a artar.</summary>
    private static int AutoDifficulty(int lvl)
    {
        return Mathf.Clamp(Mathf.RoundToInt(1f + 9f * (lvl - 1) / 39f), 1, 10);
    }

    private bool InvalidLevel()
    {
        if (levelNo >= 1) return false;
        report = "Seviye numarası 1 veya üzeri olmalı.";
        return true;
    }

    private static int NextLevelNo()
    {
        int max = 0;
        foreach (string guid in AssetDatabase.FindAssets("Level_1_ t:GameObject", new[] { LevelsFolder }))
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
            int n;
            if (name.StartsWith("Level_1_") && int.TryParse(name.Substring(8), out n) && n != PreviewNo && n > max) max = n;
        }
        return max + 1;
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Boş bir sahnede kullanın. Önizleme açık sahneye \"" + PreviewName + "\" adıyla eklenir; sahneyi kaydetmeden önce " +
            "\"Önizlemeyi Temizle\"ye basın.", MessageType.Info);

        levelNo = EditorGUILayout.IntField("Seviye numarası", levelNo);
        autoDifficulty = EditorGUILayout.Toggle("Zorluğu seviyeden hesapla", autoDifficulty);
        using (new EditorGUI.DisabledScope(autoDifficulty))
            difficulty = EditorGUILayout.IntSlider("Zorluk", difficulty, 1, 10);
        if (autoDifficulty)
            EditorGUILayout.LabelField("Hesaplanan zorluk", AutoDifficulty(levelNo).ToString());

        seed = EditorGUILayout.IntField("Seed", seed);
        newSeedEachTime = EditorGUILayout.Toggle("Her üretimde yeni seed", newSeedEachTime);
        SeedEntry saved = FindSeed(levelNo);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField(saved == null ? "Kayıtlı seed: yok" :
                "Kayıtlı seed: " + saved.seed + " (zorluk " + saved.difficulty + ", düzen " + saved.layout + ", " + saved.date + ")");
            using (new EditorGUI.DisabledScope(saved == null))
            {
                if (GUILayout.Button("Kayıtlı Seed'i Yükle", GUILayout.Width(150))) LoadSavedSeed(saved);
            }
        }
        movingLine = EditorGUILayout.Toggle("Çizgi üzerinde hareketli araba (zorluk 5+)", movingLine);
        movingCircle = EditorGUILayout.Toggle("Daire üzerinde hareketli araba (zorluk 8+)", movingCircle);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Çok katlı otopark", EditorStyles.boldLabel);
        bool parkingAllowed = levelNo >= ProceduralLevelGenerator.ParkingMinLevel;
        if (!parkingAllowed)
        {
            parking = false;
            EditorGUILayout.HelpBox("Çok katlı otopark Level " + ProceduralLevelGenerator.ParkingMinLevel + " ve sonrasında kullanılabilir.", MessageType.Warning);
        }
        using (new EditorGUI.DisabledScope(!parkingAllowed))
        {
            parking = EditorGUILayout.Toggle("Bu levelde otopark olsun", parking);
            using (new EditorGUI.DisabledScope(!parking))
            {
                parkingFloors = EditorGUILayout.IntSlider("Kat sayısı", parkingFloors, 2, 4);
                parkingWidth = EditorGUILayout.Slider("Otopark genişliği (m)", parkingWidth, 20f, 40f);
                parkingWidth = Mathf.Round(parkingWidth / 5f) * 5f;   // 5 m adımları
            }
        }
        if (parking)
            EditorGUILayout.HelpBox("Not: Yapı kat sayısından bağımsız 60 m uzunluğundadır (kat sayısı arttıkça yalnızca yükselir); son koridor yaklaşık 80 m olur. Otoparklı levelde mekanik (koni, kapı vb.) yerleşmez.", MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Kaygan zemin", EditorStyles.boldLabel);
        bool iceAllowed = levelNo >= ProceduralLevelGenerator.IceMinLevel;
        if (!iceAllowed)
        {
            ice = false;
            EditorGUILayout.HelpBox("Kaygan zemin Level " + ProceduralLevelGenerator.IceMinLevel + " ve sonrasında kullanılabilir.", MessageType.Warning);
        }
        using (new EditorGUI.DisabledScope(!iceAllowed))
        {
            ice = EditorGUILayout.Toggle("Bu levelde kaygan zemin olsun", ice);
            using (new EditorGUI.DisabledScope(!ice))
                iceCount = EditorGUILayout.IntSlider("Kaygan zemin adedi", iceCount, 1, ProceduralLevelGenerator.IceMaxCount);
        }
        if (ice && parking)
            EditorGUILayout.HelpBox("Otoparklı levelde kaygan zemin yerleşmez (otoparklı levelde mekanik yok). İkisinden birini kapatın.", MessageType.Warning);

        if (GUILayout.Button("Üret ve Önizle", GUILayout.Height(32))) GenerateAndPreview();

        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(spec)))
        {
            if (GUILayout.Button("Seviyeye Ekle (Level " + levelNo + ")", GUILayout.Height(28))) AddToGame();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Spec'i Panoya Kopyala")) EditorGUIUtility.systemCopyBuffer = spec;
            if (GUILayout.Button("Görünümü Ortala")) FrameView();
            EditorGUILayout.EndHorizontal();
        }
        if (GUILayout.Button("Önizlemeyi Temizle"))
        {
            ClearPreviewInstance();
            AssetDatabase.DeleteAsset(PreviewPath);
            report = "Önizleme temizlendi.";
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(string.IsNullOrEmpty(report) ? "Rapor burada görünür." : report, MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void GenerateAndPreview()
    {
        if (InvalidLevel()) return;
        int d = autoDifficulty ? AutoDifficulty(levelNo) : difficulty;
        if (newSeedEachTime) seed = Random.Range(1, 1000000);
        bool park = parking && levelNo >= ProceduralLevelGenerator.ParkingMinLevel;   // Level 21 oncesinde otopark engelli
        int parkFloors = Mathf.Clamp(parkingFloors, 2, 4);
        float parkWidth = Mathf.Clamp(Mathf.Round(parkingWidth / 5f) * 5f, 20f, 40f);
        bool useIce = ice && levelNo >= ProceduralLevelGenerator.IceMinLevel;   // Level 31 oncesinde kaygan zemin engelli
        int useIceCount = Mathf.Clamp(iceCount, 1, ProceduralLevelGenerator.IceMaxCount);

        ProceduralLevelGenerator.Result r = ProceduralLevelGenerator.Generate(
            PreviewNo, d, seed,
            new ProceduralLevelGenerator.Options { movingLine = movingLine, movingCircle = movingCircle, layoutLevel = levelNo, parking = park, parkingFloors = parkFloors, parkingWidth = parkWidth, ice = useIce, iceCount = useIceCount });
        if (!r.ok) { report = r.info; return; }
        spec = r.spec;
        lastSeed = seed;
        lastDifficulty = d;
        lastLayout = r.layout;
        lastMovingLine = movingLine;
        lastMovingCircle = movingCircle;
        lastParking = park;
        lastParkingFloors = parkFloors;
        lastParkingWidth = parkWidth;
        lastIce = useIce;
        lastIceCount = useIceCount;
        boundsCenter = r.bounds.center;
        boundsSize = r.bounds.size;

        ClearPreviewInstance();
        string build;
        try { build = ClassOneEnvBuilder.Build(spec, false); }
        catch (System.Exception e)
        {
            report = "HATA: " + e.Message + "\n\n" + spec;
            Debug.LogError(report);
            return;
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PreviewPath);
        if (prefab == null) { report = "Önizleme prefab'ı bulunamadı: " + PreviewPath; return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = PreviewName;
        go.transform.position = Vector3.zero;
        Undo.RegisterCreatedObjectUndo(go, "Level önizleme");
        Selection.activeGameObject = go;
        FrameView();

        report = "Seed " + r.seed + " | " + r.attempts + ". denemede bulundu\n" + r.info + "\n\n" + build;
        Debug.Log(report);
    }

    private void AddToGame()
    {
        if (string.IsNullOrEmpty(spec)) return;
        if (InvalidLevel()) return;
        string target = LevelsFolder + "/Level_1_" + levelNo.ToString("00") + ".prefab";
        bool exists = AssetDatabase.LoadAssetAtPath<GameObject>(target) != null;
        if (exists)
        {
            string warn = "Level_1_" + levelNo.ToString("00") + " zaten var. Üzerine yazılsın mı?\n\nEski prefab otomatik olarak yedeklenecek (" + BackupFolder + ").";
            if (levelNo <= 18)
                warn = "DİKKAT: Level " + levelNo + " elle ya da eski generator ile yapılmış olabilir.\n\n" + warn;
            if (!EditorUtility.DisplayDialog("Seviye zaten var", warn, "Üzerine yaz", "Vazgeç"))
                return;
            BackupLevel(levelNo);
        }
        bool keepTimed, keepExam;
        bool hadData = ReadLevelFlags(levelNo, out keepTimed, out keepExam);

        string finalSpec = Regex.Replace(spec, @"^level\s+\d+", "level " + levelNo, RegexOptions.Multiline);
        try
        {
            string build = ClassOneEnvBuilder.Build(finalSpec, true);
            if (hadData) RestoreLevelFlags(levelNo, keepTimed, keepExam);
            SaveSeedEntry(levelNo);
            ClearPreviewInstance();
            AssetDatabase.DeleteAsset(PreviewPath);
            report = "Level " + levelNo + " kataloga eklendi (seed " + seed + ", seed kaydedildi).\n\n" + build;
            Debug.Log(report);
            spec = "";
            levelNo = NextLevelNo();
        }
        catch (System.Exception e)
        {
            report = "HATA: " + e.Message;
            Debug.LogError(report);
        }
    }

    // ------------------------------------------------------------ yedek, bayrak koruma, seed kaydı

    private static void BackupLevel(int no)
    {
        string name = "Level_1_" + no.ToString("00");
        string src = LevelsFolder + "/" + name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(src) == null) return;
        if (!AssetDatabase.IsValidFolder(BackupFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs/Level", "LevelBackups");
        string dst = BackupFolder + "/" + name + "_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".prefab";
        if (!AssetDatabase.CopyAsset(src, dst))
            throw new System.InvalidOperationException("Yedek alınamadı: " + dst);
    }

    /// <summary>Build, LevelData'daki isTimed/isExam değerlerini sıfırlar; üzerine yazmadan önce okuyup sonra geri yazarız.</summary>
    private static bool ReadLevelFlags(int no, out bool timed, out bool exam)
    {
        timed = false;
        exam = false;
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(DataFolder + "/Level_1_" + no.ToString("00") + ".asset");
        if (data == null) return false;
        var so = new SerializedObject(data);
        timed = so.FindProperty("isTimed").boolValue;
        exam = so.FindProperty("isExam").boolValue;
        return true;
    }

    private static void RestoreLevelFlags(int no, bool timed, bool exam)
    {
        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(DataFolder + "/Level_1_" + no.ToString("00") + ".asset");
        if (data == null) return;
        var so = new SerializedObject(data);
        so.FindProperty("isTimed").boolValue = timed;
        so.FindProperty("isExam").boolValue = exam;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();
    }

    [System.Serializable]
    private class SeedEntry
    {
        public int level;
        public int seed;
        public int difficulty;
        public string layout;
        public bool movingLine;
        public bool movingCircle;
        public bool parking;
        public int parkingFloors;
        public float parkingWidth;
        public bool ice;
        public int iceCount;
        public string date;
    }

    [System.Serializable]
    private class SeedFile
    {
        public List<SeedEntry> entries = new List<SeedEntry>();
    }

    private SeedFile seedCache;

    private static SeedFile LoadSeedFile()
    {
        try
        {
            if (System.IO.File.Exists(SeedFilePath))
            {
                SeedFile f = JsonUtility.FromJson<SeedFile>(System.IO.File.ReadAllText(SeedFilePath));
                if (f != null && f.entries != null) return f;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("Seed dosyası okunamadı: " + e.Message); }
        return new SeedFile();
    }

    private SeedEntry FindSeed(int no)
    {
        if (seedCache == null) seedCache = LoadSeedFile();
        foreach (SeedEntry s in seedCache.entries)
            if (s.level == no) return s;
        return null;
    }

    private void SaveSeedEntry(int no)
    {
        SeedFile f = LoadSeedFile();
        f.entries.RemoveAll(x => x.level == no);
        f.entries.Add(new SeedEntry
        {
            level = no, seed = lastSeed, difficulty = lastDifficulty, layout = lastLayout,
            movingLine = lastMovingLine, movingCircle = lastMovingCircle,
            parking = lastParking, parkingFloors = lastParkingFloors, parkingWidth = lastParkingWidth, ice = lastIce, iceCount = lastIceCount,
            date = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm")
        });
        f.entries.Sort((a, b) => a.level.CompareTo(b.level));
        System.IO.File.WriteAllText(SeedFilePath, JsonUtility.ToJson(f, true));
        AssetDatabase.ImportAsset(SeedFilePath);
        seedCache = null;
    }

    private void LoadSavedSeed(SeedEntry s)
    {
        if (s == null) return;
        seed = s.seed;
        newSeedEachTime = false;
        autoDifficulty = false;
        difficulty = s.difficulty;
        movingLine = s.movingLine;
        movingCircle = s.movingCircle;
        parking = s.parking && s.level >= ProceduralLevelGenerator.ParkingMinLevel;
        parkingFloors = s.parkingFloors >= 2 ? Mathf.Min(s.parkingFloors, 4) : 2;
        parkingWidth = s.parkingWidth >= 20f ? Mathf.Min(s.parkingWidth, 40f) : 30f;
        ice = s.ice && s.level >= ProceduralLevelGenerator.IceMinLevel;
        iceCount = s.iceCount >= 1 ? Mathf.Min(s.iceCount, ProceduralLevelGenerator.IceMaxCount) : 1;
        report = "Level " + s.level + " seed'i yüklendi (" + s.seed + "). \"Üret ve Önizle\"ye basarak aynı seviyeyi yeniden üretebilirsiniz.";
    }

    private static void ClearPreviewInstance()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            if (root != null && root.name == PreviewName) Object.DestroyImmediate(root);
    }

    private void FrameView()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv == null) return;
        sv.orthographic = true;
        sv.LookAt(boundsCenter, Quaternion.Euler(90f, 0f, 0f), Mathf.Max(boundsSize.x, boundsSize.z) * 0.6f);
        sv.Repaint();
    }
}
#endif
