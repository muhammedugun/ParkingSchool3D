#if UNITY_EDITOR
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
    private const string PreviewName = "LEVEL_ONIZLEME (kaydetme)";

    [SerializeField] private int levelNo;
    [SerializeField] private bool autoDifficulty = true;
    [SerializeField] private int difficulty = 5;
    [SerializeField] private int seed = 1;
    [SerializeField] private bool newSeedEachTime = true;
    [SerializeField] private string spec = "";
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
            EditorGUILayout.LabelField("Hesaplanan zorluk", Mathf.Clamp(levelNo - 9, 1, 10).ToString());

        seed = EditorGUILayout.IntField("Seed", seed);
        newSeedEachTime = EditorGUILayout.Toggle("Her üretimde yeni seed", newSeedEachTime);

        EditorGUILayout.Space();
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
        int d = autoDifficulty ? Mathf.Clamp(levelNo - 9, 1, 10) : difficulty;
        if (newSeedEachTime) seed = Random.Range(1, 1000000);

        ProceduralLevelGenerator.Result r = ProceduralLevelGenerator.Generate(PreviewNo, d, seed);
        if (!r.ok) { report = r.info; return; }
        spec = r.spec;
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
        string target = LevelsFolder + "/Level_1_" + levelNo.ToString("00") + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(target) != null &&
            !EditorUtility.DisplayDialog("Seviye zaten var", "Level_1_" + levelNo.ToString("00") + " zaten var. Üzerine yazılsın mı?", "Üzerine yaz", "Vazgeç"))
            return;

        string finalSpec = Regex.Replace(spec, @"^level\s+\d+", "level " + levelNo, RegexOptions.Multiline);
        try
        {
            string build = ClassOneEnvBuilder.Build(finalSpec, true);
            ClearPreviewInstance();
            AssetDatabase.DeleteAsset(PreviewPath);
            report = "Level " + levelNo + " kataloga eklendi (seed " + seed + ").\n\n" + build;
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
