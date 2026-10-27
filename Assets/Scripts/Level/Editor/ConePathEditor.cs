using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ConePath için Scene görünümü aracı: noktaları tıklayarak ekle, sürükleyerek taşı, genişliği ayarla, konileri oluştur.
/// </summary>
[CustomEditor(typeof(ConePath))]
public class ConePathEditor : Editor
{
    private static bool addMode;

    private readonly List<Vector3> centers = new List<Vector3>();
    private readonly List<Vector3> rights = new List<Vector3>();

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var path = (ConePath)target;

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "1) 'Nokta Ekleme Modu'nu aç, Scene'de yolun orta çizgisi boyunca tıkla.\n" +
            "2) Shift + tık: en yakın noktayı siler. Noktaları sürükleyerek de taşıyabilirsin.\n" +
            "3) Genişlik ve Aralık değerlerini ayarla (turuncu önizleme anında güncellenir).\n" +
            "4) 'Konileri Oluştur / Yenile'ye bas.",
            MessageType.Info);

        addMode = GUILayout.Toggle(addMode, "Nokta Ekleme Modu (Scene'de tıkla)", "Button", GUILayout.Height(28));

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Son Noktayı Sil") && path.points.Count > 0)
            {
                Undo.RecordObject(path, "Remove Cone Path Point");
                path.points.RemoveAt(path.points.Count - 1);
                SceneView.RepaintAll();
            }
            if (GUILayout.Button("Noktaları Temizle") && path.points.Count > 0)
            {
                Undo.RecordObject(path, "Clear Cone Path Points");
                path.points.Clear();
                SceneView.RepaintAll();
            }
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Konileri Oluştur / Yenile", GUILayout.Height(32))) Generate(path);
        if (GUILayout.Button("Konileri Sil")) ClearCones(path);
    }

    private void OnSceneGUI()
    {
        var path = (ConePath)target;
        Transform tr = path.transform;

        // Noktalar için sürükleme tutamaçları
        for (int i = 0; i < path.points.Count; i++)
        {
            Vector3 world = tr.TransformPoint(path.points[i]);
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(world, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(path, "Move Cone Path Point");
                path.points[i] = tr.InverseTransformPoint(moved);
            }
            Handles.Label(world + Vector3.up * 0.6f, (i + 1).ToString());
        }

        DrawPreview(path, tr);
        if (addMode) HandleAddMode(path, tr);
    }

    private void DrawPreview(ConePath path, Transform tr)
    {
        path.Sample(centers, rights);
        if (centers.Count < 2) return;

        float half = path.width * 0.5f;
        var centerLine = new Vector3[centers.Count];
        var leftLine = new Vector3[centers.Count];
        var rightLine = new Vector3[centers.Count];
        for (int i = 0; i < centers.Count; i++)
        {
            centerLine[i] = tr.TransformPoint(centers[i]);
            leftLine[i] = tr.TransformPoint(centers[i] - rights[i] * half);
            rightLine[i] = tr.TransformPoint(centers[i] + rights[i] * half);
        }

        Handles.color = new Color(1f, 1f, 1f, 0.5f);
        Handles.DrawDottedLine(centerLine[0], centerLine[centerLine.Length - 1], 4f); // yön göstergesi
        Handles.DrawAAPolyLine(2f, centerLine);

        Handles.color = new Color(1f, 0.55f, 0.1f, 1f);
        if (path.leftRow) DrawRow(leftLine);
        if (path.rightRow) DrawRow(rightLine);
    }

    private static void DrawRow(Vector3[] row)
    {
        Handles.DrawAAPolyLine(3f, row);
        foreach (Vector3 p in row) Handles.DrawSolidDisc(p, Vector3.up, 0.18f);
    }

    private void HandleAddMode(ConePath path, Transform tr)
    {
        Event e = Event.current;
        int controlId = GUIUtility.GetControlID(FocusType.Passive);

        Handles.BeginGUI();
        GUI.Box(new Rect(10, 10, 330, 22), "Ekleme modu: Tık = nokta ekle | Shift+Tık = sil");
        Handles.EndGUI();

        if (e.type == EventType.Layout)
        {
            HandleUtility.AddDefaultControl(controlId);
            return;
        }

        if (e.type != EventType.MouseDown || e.button != 0 || e.alt) return;
        if (HandleUtility.nearestControl != controlId) return; // bir tutamaca tıklandıysa karışma

        // Tıklanan yeri, bu nesnenin yüksekliğindeki yatay düzleme izdüşür.
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        var plane = new Plane(Vector3.up, tr.position);
        if (!plane.Raycast(ray, out float enter)) return;
        Vector3 hit = ray.GetPoint(enter);

        if (e.shift)
        {
            int nearest = -1;
            float best = 20f; // piksel
            for (int i = 0; i < path.points.Count; i++)
            {
                float dist = Vector2.Distance(HandleUtility.WorldToGUIPoint(tr.TransformPoint(path.points[i])), e.mousePosition);
                if (dist < best) { best = dist; nearest = i; }
            }
            if (nearest >= 0)
            {
                Undo.RecordObject(path, "Remove Cone Path Point");
                path.points.RemoveAt(nearest);
            }
        }
        else
        {
            Undo.RecordObject(path, "Add Cone Path Point");
            path.points.Add(tr.InverseTransformPoint(hit));
        }

        e.Use();
        SceneView.RepaintAll();
    }

    private static void Generate(ConePath path)
    {
        if (path.conePrefab == null)
        {
            EditorUtility.DisplayDialog("Cone Path", "Cone Prefab atanmamış.", "Tamam");
            return;
        }

        var centers = new List<Vector3>();
        var rights = new List<Vector3>();
        path.Sample(centers, rights);
        if (centers.Count < 2)
        {
            EditorUtility.DisplayDialog("Cone Path", "En az 2 nokta gerekli.", "Tamam");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Generate Cone Path");

        ClearCones(path);

        var container = new GameObject(ConePath.ContainerName);
        Undo.RegisterCreatedObjectUndo(container, "Generate Cone Path");
        container.transform.SetParent(path.transform, false);

        float half = path.width * 0.5f;
        int count = 0;
        for (int i = 0; i < centers.Count; i++)
        {
            if (path.leftRow) { Spawn(path, container.transform, centers[i] - rights[i] * half); count++; }
            if (path.rightRow) { Spawn(path, container.transform, centers[i] + rights[i] * half); count++; }
        }

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(path.gameObject.scene);
        Debug.Log("ConePath: " + count + " koni oluşturuldu.", path);
    }

    private static void Spawn(ConePath path, Transform parent, Vector3 localPos)
    {
        var cone = (GameObject)PrefabUtility.InstantiatePrefab(path.conePrefab, parent);
        Undo.RegisterCreatedObjectUndo(cone, "Generate Cone Path");
        cone.transform.localPosition = localPos;
        cone.transform.localRotation = Quaternion.identity;
    }

    private static void ClearCones(ConePath path)
    {
        Transform existing = path.transform.Find(ConePath.ContainerName);
        if (existing == null) return;
        Undo.DestroyObjectImmediate(existing.gameObject);
        EditorSceneManager.MarkSceneDirty(path.gameObject.scene);
    }
}
