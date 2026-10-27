using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Elle çizilen bir yolun iki yanına koni dizen editör aracı (slalom yolu).
/// Noktaları Scene görünümünde sen belirlersin; yol genişliği ve koni aralığı ayarlanabilir.
/// Koniler "ConePath_Cones" adlı çocuk nesnenin altında oluşturulur.
/// Çalışma anında hiçbir şey yapmaz; işin bitince bu bileşeni silebilirsin (koniler kalır).
/// </summary>
[AddComponentMenu("Level/Cone Path")]
public class ConePath : MonoBehaviour
{
    public const string ContainerName = "ConePath_Cones";

    [Tooltip("Yolun orta çizgisini belirleyen noktalar (bu nesnenin yerel uzayında).")]
    public List<Vector3> points = new List<Vector3>();

    [Tooltip("İki koni sırası arasındaki mesafe (metre).")]
    [Min(0.5f)] public float width = 4f;

    [Tooltip("Aynı sıradaki koniler arası mesafe (metre).")]
    [Min(0.3f)] public float spacing = 2f;

    [Tooltip("Açıksa noktalar arasında yumuşak eğri (Catmull-Rom) kullanılır, kapalıysa düz çizgi.")]
    public bool smooth = true;

    public bool leftRow = true;
    public bool rightRow = true;

    public GameObject conePrefab;

#if UNITY_EDITOR
    private void Reset()
    {
        conePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Level/Pieces/Cones/Cone.prefab");
    }
#endif

    /// <summary>
    /// Yolu eşit aralıklı örnekler. centers: orta çizgi noktaları, rights: o noktadaki sağ yön (birim, XZ düzleminde).
    /// Her şey bu nesnenin yerel uzayındadır.
    /// </summary>
    public void Sample(List<Vector3> centers, List<Vector3> rights)
    {
        centers.Clear();
        rights.Clear();
        if (points == null || points.Count < 2) return;

        List<Vector3> dense = BuildDensePolyline();
        if (dense.Count < 2) return;

        var cumulative = new float[dense.Count];
        for (int i = 1; i < dense.Count; i++)
            cumulative[i] = cumulative[i - 1] + Vector3.Distance(dense[i - 1], dense[i]);
        float total = cumulative[dense.Count - 1];
        if (total < 0.01f) return;

        float step = Mathf.Max(0.3f, spacing);
        int idx = 0;
        float lastD = 0f;
        Vector3 lastTangent = Vector3.forward;

        for (float d = 0f; d <= total + 0.0001f; d += step)
        {
            while (idx < dense.Count - 2 && cumulative[idx + 1] < d) idx++;
            AddSample(dense, cumulative, idx, d, centers, rights, ref lastTangent);
            lastD = d;
        }

        // Yolun sonunda boşluk kalmasın: son nokta yeterince uzaktaysa bir sıra daha ekle.
        if (total - lastD > step * 0.5f)
        {
            idx = dense.Count - 2;
            AddSample(dense, cumulative, idx, total, centers, rights, ref lastTangent);
        }
    }

    private static void AddSample(List<Vector3> dense, float[] cumulative, int idx, float d,
        List<Vector3> centers, List<Vector3> rights, ref Vector3 lastTangent)
    {
        float segLen = cumulative[idx + 1] - cumulative[idx];
        float t = segLen > 1e-5f ? Mathf.Clamp01((d - cumulative[idx]) / segLen) : 0f;
        Vector3 pos = Vector3.Lerp(dense[idx], dense[idx + 1], t);

        Vector3 tangent = dense[idx + 1] - dense[idx];
        tangent.y = 0f;
        if (tangent.sqrMagnitude < 1e-8f) tangent = lastTangent;
        tangent.Normalize();
        lastTangent = tangent;

        centers.Add(pos);
        rights.Add(Vector3.Cross(Vector3.up, tangent).normalized);
    }

    private List<Vector3> BuildDensePolyline()
    {
        var dense = new List<Vector3>();
        int n = points.Count;

        if (!smooth || n < 3)
        {
            dense.AddRange(points);
            return dense;
        }

        const int samplesPerSegment = 16;
        for (int i = 0; i < n - 1; i++)
        {
            Vector3 p0 = points[Mathf.Max(i - 1, 0)];
            Vector3 p1 = points[i];
            Vector3 p2 = points[i + 1];
            Vector3 p3 = points[Mathf.Min(i + 2, n - 1)];
            for (int s = 0; s < samplesPerSegment; s++)
                dense.Add(CatmullRom(p0, p1, p2, p3, s / (float)samplesPerSegment));
        }
        dense.Add(points[n - 1]);
        return dense;
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t;
        float t3 = t2 * t;
        return 0.5f * ((2f * p1)
            + (-p0 + p2) * t
            + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2
            + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }
}
