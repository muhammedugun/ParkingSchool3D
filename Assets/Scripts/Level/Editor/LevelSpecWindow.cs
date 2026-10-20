#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Seviye tanımını yapıştırıp tek tuşla seviye üretir (Claude / MCP gerekmez).
/// Tanımda "area" satırı varsa ClassOneEnvBuilder (şekilli arena, çim, dekor), yoksa ClassOneLevelBuilder kullanılır.
/// Menü: Parking School > Level > Level Spec Window
/// Yer: Assets/Scripts/Level/Editor/LevelSpecWindow.cs
/// </summary>
public class LevelSpecWindow : EditorWindow
{
    [SerializeField] private string spec = "";
    private bool register = true;
    private string report = "";
    private Vector2 scrollSpec, scrollReport;

    [MenuItem("Parking School/Level/Level Spec Window")]
    private static void Open() { GetWindow<LevelSpecWindow>("Level Spec"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Seviye tanımı", EditorStyles.boldLabel);
        scrollSpec = EditorGUILayout.BeginScrollView(scrollSpec, GUILayout.Height(position.height * 0.55f));
        spec = EditorGUILayout.TextArea(spec, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();

        register = EditorGUILayout.ToggleLeft("LevelData oluştur + kataloga ekle", register);

        if (GUILayout.Button("Seviyeleri Üret", GUILayout.Height(30)))
        {
            try
            {
                if (spec.Contains("\narea ") || spec.StartsWith("area "))
                {
                    report = ClassOneEnvBuilder.Build(spec, register);
                }
                else
                {
                    report = ClassOneLevelBuilder.Build(spec, register);
                }
            }
            catch (System.Exception e) { report = "HATA: " + e.Message; }
            Debug.Log(report);
        }

        scrollReport = EditorGUILayout.BeginScrollView(scrollReport);
        EditorGUILayout.HelpBox(string.IsNullOrEmpty(report) ? "Rapor burada görünür." : report, MessageType.None);
        EditorGUILayout.EndScrollView();
    }
}
#endif
