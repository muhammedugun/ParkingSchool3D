using UnityEditor;
using UnityEngine;

/// <summary>
/// <see cref="MovingCarPath"/> için editör aracı. ParkedCarSpawner nesnesini seçince Scene görünümünde rotayı
/// sürüklenebilir tutamaçlarla ayarlatır, Inspector'da rota tipini ve ayarlarını gösterir.
///
/// Daire:  sarı tutamaç = merkez (taşır), yeşil tutamaç = başlangıç noktası (yarıçapı ve başlangıç açısını ayarlar).
/// Çizgi:  yeşil tutamaç = başlangıç, kırmızı tutamaç = bitiş.
/// Ctrl basılıyken sürüklemek 0.25 m'ye yuvarlar. Tutamaçlar yalnızca XZ düzleminde (yerden bakarken yukarıdan) çalışır;
/// en rahat kullanım için Scene görünümünü yukarıdan (Top / Y ekseni) açın.
/// Rota spawner'ın yerel uzayında saklanır; spawner'ı taşımak/döndürmek rotayı da taşır.
/// </summary>
[CustomEditor(typeof(MovingCarPath))]
public class MovingCarPathEditor : Editor
{
    private const float HandleY = 0.1f;
    private const float SnapStep = 0.25f;

    private SerializedProperty pathType;
    private SerializedProperty speed;
    private SerializedProperty circleCenter;
    private SerializedProperty circleRadius;
    private SerializedProperty startAngleDeg;
    private SerializedProperty clockwise;
    private SerializedProperty lineStart;
    private SerializedProperty lineEnd;
    private SerializedProperty endWait;
    private SerializedProperty turnDuration;
    private SerializedProperty pauseAfterHit;
    private SerializedProperty rehitGrace;

    private void OnEnable()
    {
        pathType = serializedObject.FindProperty("pathType");
        speed = serializedObject.FindProperty("speed");
        circleCenter = serializedObject.FindProperty("circleCenter");
        circleRadius = serializedObject.FindProperty("circleRadius");
        startAngleDeg = serializedObject.FindProperty("startAngleDeg");
        clockwise = serializedObject.FindProperty("clockwise");
        lineStart = serializedObject.FindProperty("lineStart");
        lineEnd = serializedObject.FindProperty("lineEnd");
        endWait = serializedObject.FindProperty("endWait");
        turnDuration = serializedObject.FindProperty("turnDuration");
        pauseAfterHit = serializedObject.FindProperty("pauseAfterHit");
        rehitGrace = serializedObject.FindProperty("rehitGrace");
    }

    // ------------------------------------------------------------------ INSPECTOR

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.PropertyField(pathType, new GUIContent("Rota tipi"));
        EditorGUILayout.PropertyField(speed, new GUIContent("Hız (m/s)"));

        bool circle = pathType.enumValueIndex == (int)MovingCarPath.PathType.Circle;

        EditorGUILayout.Space();
        if (circle)
        {
            EditorGUILayout.LabelField("Daire (spawner'ın yerel uzayı, metre)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(circleCenter, new GUIContent("Merkez (x, z)"));
            EditorGUILayout.PropertyField(circleRadius, new GUIContent("Yarıçap"));
            EditorGUILayout.PropertyField(startAngleDeg, new GUIContent("Başlangıç açısı (°)"));
            EditorGUILayout.PropertyField(clockwise, new GUIContent("Saat yönünde"));

            float r = Mathf.Max(0.5f, circleRadius.floatValue);
            float lap = 2f * Mathf.PI * r / Mathf.Max(0.1f, speed.floatValue);
            EditorGUILayout.HelpBox("Çevre: " + (2f * Mathf.PI * r).ToString("0.0") + " m  |  Tur süresi: " + lap.ToString("0.0") + " sn", MessageType.None);

            if (GUILayout.Button("Daireyi spawner noktasından geçir"))
            {
                float a = startAngleDeg.floatValue * Mathf.Deg2Rad;
                circleCenter.vector2Value = new Vector2(-Mathf.Cos(a) * r, -Mathf.Sin(a) * r);
            }
        }
        else
        {
            EditorGUILayout.LabelField("Düz çizgi (spawner'ın yerel uzayı, metre)", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(lineStart, new GUIContent("Başlangıç (x, z)"));
            EditorGUILayout.PropertyField(lineEnd, new GUIContent("Bitiş (x, z)"));
            EditorGUILayout.PropertyField(endWait, new GUIContent("Uçta bekleme (sn)"));
            EditorGUILayout.PropertyField(turnDuration, new GUIContent("Dönüş süresi (sn)"));

            float length = (lineEnd.vector2Value - lineStart.vector2Value).magnitude;
            float travel = length / Mathf.Max(0.1f, speed.floatValue);
            EditorGUILayout.HelpBox("Uzunluk: " + length.ToString("0.0") + " m  |  Yol süresi: " + travel.ToString("0.0")
                + " sn  |  Gidiş-dönüş: " + (2f * (travel + endWait.floatValue + turnDuration.floatValue)).ToString("0.0") + " sn", MessageType.None);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Başlangıcı spawner noktasına al"))
                {
                    lineStart.vector2Value = Vector2.zero;
                }

                if (GUILayout.Button("Yönü çevir"))
                {
                    Vector2 s = lineStart.vector2Value;
                    lineStart.vector2Value = lineEnd.vector2Value;
                    lineEnd.vector2Value = s;
                }
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Çarpma", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(pauseAfterHit, new GUIContent("Çarpınca durma (sn)"));
        EditorGUILayout.PropertyField(rehitGrace, new GUIContent("Yeniden durma beklemesi (sn)"));

        EditorGUILayout.HelpBox("Rotayı Scene görünümünde tutamaçları sürükleyerek ayarlayın (Ctrl = 0.25 m yuvarlama). "
            + "Araba oyun başlayınca üretilir; editörde yalnızca rota görünür.", MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }

    // ------------------------------------------------------------------ SCENE GÖRÜNÜMÜ

    private void OnSceneGUI()
    {
        var path = (MovingCarPath)target;
        Transform t = path.transform;

        serializedObject.Update();

        if (pathType.enumValueIndex == (int)MovingCarPath.PathType.Circle) DrawCircleHandles(t);
        else DrawLineHandles(t);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawCircleHandles(Transform t)
    {
        Vector2 center = circleCenter.vector2Value;
        float radius = Mathf.Max(0.5f, circleRadius.floatValue);
        float angle = startAngleDeg.floatValue * Mathf.Deg2Rad;
        Vector2 startPoint = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

        Vector3 centerWorld = ToWorld(t, center);
        Vector3 startWorld = ToWorld(t, startPoint);

        // Merkez: tüm daireyi taşır.
        EditorGUI.BeginChangeCheck();
        Vector3 newCenterWorld = MoveHandle(centerWorld, new Color(1f, 0.85f, 0.1f), 0.08f);
        if (EditorGUI.EndChangeCheck())
        {
            circleCenter.vector2Value = Snap(ToLocal(t, newCenterWorld));
            return;
        }

        // Başlangıç noktası: yarıçapı ve başlangıç açısını belirler.
        EditorGUI.BeginChangeCheck();
        Vector3 newStartWorld = MoveHandle(startWorld, Color.green, 0.1f);
        if (EditorGUI.EndChangeCheck())
        {
            Vector2 p = Snap(ToLocal(t, newStartWorld)) - center;
            if (p.magnitude > 0.01f)
            {
                circleRadius.floatValue = Mathf.Max(0.5f, p.magnitude);
                startAngleDeg.floatValue = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            }
        }

        Handles.color = new Color(1f, 0.85f, 0.1f);
        Handles.Label(centerWorld + Vector3.up * 0.5f, "Merkez  R = " + radius.ToString("0.0") + " m");
        Handles.color = Color.green;
        Handles.Label(startWorld + Vector3.up * 0.5f, "Başlangıç");
    }

    private void DrawLineHandles(Transform t)
    {
        Vector3 startWorld = ToWorld(t, lineStart.vector2Value);
        Vector3 endWorld = ToWorld(t, lineEnd.vector2Value);

        EditorGUI.BeginChangeCheck();
        Vector3 newStartWorld = MoveHandle(startWorld, Color.green, 0.1f);
        if (EditorGUI.EndChangeCheck())
        {
            lineStart.vector2Value = Snap(ToLocal(t, newStartWorld));
            return;
        }

        EditorGUI.BeginChangeCheck();
        Vector3 newEndWorld = MoveHandle(endWorld, Color.red, 0.1f);
        if (EditorGUI.EndChangeCheck())
        {
            lineEnd.vector2Value = Snap(ToLocal(t, newEndWorld));
        }

        float length = (lineEnd.vector2Value - lineStart.vector2Value).magnitude;
        Handles.color = Color.green;
        Handles.Label(startWorld + Vector3.up * 0.5f, "Başlangıç");
        Handles.color = Color.red;
        Handles.Label(endWorld + Vector3.up * 0.5f, "Bitiş (" + length.ToString("0.0") + " m)");
    }

    private static Vector3 MoveHandle(Vector3 position, Color color, float size)
    {
        Handles.color = color;
        float handleSize = HandleUtility.GetHandleSize(position) * size;
        return Handles.FreeMoveHandle(position, handleSize, Vector3.zero, Handles.SphereHandleCap);
    }

    private static Vector3 ToWorld(Transform t, Vector2 local)
    {
        return t.TransformPoint(new Vector3(local.x, HandleY, local.y));
    }

    private static Vector2 ToLocal(Transform t, Vector3 world)
    {
        Vector3 local = t.InverseTransformPoint(world);
        return new Vector2(local.x, local.z);
    }

    private static Vector2 Snap(Vector2 value)
    {
        Event e = Event.current;
        if (e == null || !e.control) return value;
        return new Vector2(Mathf.Round(value.x / SnapStep) * SnapStep, Mathf.Round(value.y / SnapStep) * SnapStep);
    }

    // ------------------------------------------------------------------ MENÜ

    private const string MenuPath = "Parking School/Level/Hareketli Araba Rotası Ekle (Seçili Spawner)";

    [MenuItem(MenuPath)]
    private static void AddToSelectedSpawners()
    {
        int added = 0;
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go.GetComponent<ParkedCarSpawner>() == null || go.GetComponent<MovingCarPath>() != null) continue;
            Undo.AddComponent<MovingCarPath>(go);
            added++;
        }

        if (added > 0) Debug.Log("MovingCarPath eklendi: " + added + " spawner. Rotayı Scene görünümünde tutamaçlarla ayarlayın.");
    }

    [MenuItem(MenuPath, true)]
    private static bool ValidateAddToSelectedSpawners()
    {
        foreach (GameObject go in Selection.gameObjects)
        {
            if (go.GetComponent<ParkedCarSpawner>() != null && go.GetComponent<MovingCarPath>() == null) return true;
        }

        return false;
    }
}
