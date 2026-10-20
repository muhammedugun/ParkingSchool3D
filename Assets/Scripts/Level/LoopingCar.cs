using UnityEngine;

/// <summary>
/// Kapalı bir yolda dönen araç (Level 8): yuvarlatılmış dikdörtgen bir yolu sabit hızla, saat yönünün tersine
/// (ya da saat yönünde) tur atar. Oyuncunun araca çarpmadan, doğru anda geçmesi gerekir.
///
/// Yapı (prefab): kök = yolun merkezi (sabit, hareket etmez). "Car" çocuğu = hareket eden araç; bu bileşen,
/// kinematik Rigidbody'si ve BoxCollider'ı Car üzerindedir. Yol, kökün yerel uzayında tanımlanır:
/// kök yerleştirildiği yerde (x, z) yolun merkezi olur. Kök döndürülürse yol da döner.
///
/// Yol şekli: merkez (0,0), yarı genişlik (X), yarı yükseklik (Z) ve köşe yarıçapı. Yol, aracın merkez hattıdır.
/// Köşe yarıçapı büyükse yol elipse yaklaşır. Hız yay uzunluğuna göre uygulanır: köşelerde de aynı kalır.
/// Aracın burnu her an yolun teğetine bakar.
///
/// Başlangıç: yolun alt kenarının ortası (x = 0, z = -yarıYükseklik). phase (0..1) başlangıcı yol boyunca kaydırır.
/// Zamanlama MovingBarrier gibi bileşenin kendi sayacıyla ilerler; seviye her başladığında aynı noktadan başlar.
///
/// Çarpma: oyuncu aracına çarpınca taksi pauseAfterHit saniye (varsayılan 1 sn) durur, sonra yoluna devam eder.
/// Oyuncuya yaslı kalırsa (sıkışma) yeniden durur. Çarpma cezası oyuncunun CarCollisionTracker'ında normal çarpma
/// olarak sayılır; burada ayrıca bir şey yapılmaz.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class LoopingCar : MonoBehaviour
{
    private struct Segment
    {
        public float length;
        public bool isArc;
        public Vector2 start;      // doğru: başlangıç noktası
        public Vector2 dir;        // doğru: birim yön
        public Vector2 center;     // yay: merkez
        public float radius;       // yay: yarıçap
        public float startAngle;   // yay: başlangıç açısı (rad), saat yönünün tersine artar
    }

    [Header("Yol (üst nesnenin yerel uzayı, metre)")]
    [Tooltip("Yolun (aracın merkez hattının) X yönündeki yarı genişliği.")]
    [Min(0.5f)] [SerializeField] private float halfWidth = 5f;

    [Tooltip("Yolun Z yönündeki yarı yüksekliği.")]
    [Min(0.5f)] [SerializeField] private float halfHeight = 3.5f;

    [Tooltip("Köşe yarıçapı. Yarı genişlik ve yarı yüksekliğin küçüğüne kadar çıkabilir (büyük değer = elips gibi).")]
    [Min(0.1f)] [SerializeField] private float cornerRadius = 3f;

    [Header("Hareket")]
    [Tooltip("Sabit hız (m/s).")]
    [Min(0.1f)] [SerializeField] private float speed = 3f;

    [Tooltip("İşaretliyse saat yönünün tersine (yukarıdan bakınca) döner.")]
    [SerializeField] private bool counterClockwise = true;

    [Tooltip("Başlangıç noktası, yol boyunca oran (0..1). 0 = alt kenarın ortası.")]
    [Range(0f, 1f)] [SerializeField] private float phase;

    [Header("Çarpma")]
    [Tooltip("Oyuncu aracına çarpınca durma süresi (sn). 0 = durmaz.")]
    [Min(0f)] [SerializeField] private float pauseAfterHit = 1f;

    [Tooltip("Yola çıktıktan sonra, oyuncuya yaslı kalırsa yeniden durmadan önce beklenen süre (sn).")]
    [Min(0.1f)] [SerializeField] private float rehitGrace = 0.4f;

    private Segment[] segments;
    private float totalLength;
    private float travelled;
    private float pauseLeft;
    private float resumeTime = -999f;
    private Rigidbody body;

    /// <summary>Yolun toplam uzunluğu (m).</summary>
    public float LoopLength
    {
        get { EnsurePath(); return totalLength; }
    }

    /// <summary>Bir tam turun süresi (sn), duraklamalar hariç.</summary>
    public float LapTime => LoopLength / Mathf.Max(0.01f, speed);

    /// <summary>Taksi şu an çarpma sonrası bekliyor mu?</summary>
    public bool IsPaused => pauseLeft > 0f;

    /// <summary>Seviye kurucu ya da editör aracı yolu ve hızı ayarlar.</summary>
    public void Configure(float newHalfWidth, float newHalfHeight, float newCornerRadius, float newSpeed, bool newCounterClockwise, float newPhase)
    {
        halfWidth = Mathf.Max(0.5f, newHalfWidth);
        halfHeight = Mathf.Max(0.5f, newHalfHeight);
        cornerRadius = Mathf.Max(0.1f, newCornerRadius);
        speed = Mathf.Max(0.1f, newSpeed);
        counterClockwise = newCounterClockwise;
        phase = Mathf.Repeat(newPhase, 1f);
        segments = null;
        ResetCycle();
    }

    /// <summary>Aracı başlangıç noktasına (phase) alır ve beklemeyi sıfırlar.</summary>
    public void ResetCycle()
    {
        EnsurePath();
        travelled = phase * totalLength;
        pauseLeft = 0f;
        resumeTime = -999f;
        ApplyImmediate();
    }

    /// <summary>Aracı yolun verilen oranına (0..1) koyar (editörde ve test için). Çalışma sayacını değiştirmez.</summary>
    public void PreviewAt(float fraction01)
    {
        EnsurePath();
        Pose(fraction01 * totalLength, out Vector3 pos, out Quaternion rot);
        transform.SetPositionAndRotation(pos, rot);
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        ResetCycle();
    }

    private void OnValidate()
    {
        segments = null;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        if (pauseLeft > 0f)
        {
            pauseLeft -= dt;
            if (pauseLeft <= 0f)
            {
                pauseLeft = 0f;
                resumeTime = Time.time;
            }
        }
        else
        {
            EnsurePath();
            travelled = Mathf.Repeat(travelled + speed * dt, totalLength);
        }

        Pose(travelled, out Vector3 pos, out Quaternion rot);
        if (body != null)
        {
            body.MovePosition(pos);
            body.MoveRotation(rot);
        }
        else
        {
            transform.SetPositionAndRotation(pos, rot);
        }
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (IsPlayer(collision)) StartPause();
    }

    private void OnCollisionStay(Collision collision)
    {
        // Oyuncuya yaslı kaldıysa (sıkıştırma) yola çıktıktan kısa süre sonra yeniden dur.
        if (pauseLeft > 0f || Time.time - resumeTime < rehitGrace) return;
        if (IsPlayer(collision)) StartPause();
    }

    private void StartPause()
    {
        if (pauseAfterHit <= 0f) return;
        pauseLeft = pauseAfterHit;
    }

    private static bool IsPlayer(Collision collision)
    {
        return collision.collider != null && collision.collider.GetComponentInParent<CarCollisionTracker>() != null;
    }

    private void ApplyImmediate()
    {
        Pose(travelled, out Vector3 pos, out Quaternion rot);
        transform.SetPositionAndRotation(pos, rot);
        if (body != null)
        {
            body.position = pos;
            body.rotation = rot;
        }
    }

    // ------------------------------------------------------------------ YOL

    private void EnsurePath()
    {
        if (segments != null) return;

        float r = Mathf.Clamp(cornerRadius, 0.05f, Mathf.Min(halfWidth, halfHeight));
        float a = halfWidth - r;
        float b = halfHeight - r;
        float half = Mathf.PI * 0.5f;

        // Alt kenarın ortasından başlayıp saat yönünün tersine: alt-yarı, sağ-alt köşe, sağ kenar, sağ-üst köşe,
        // üst kenar, sol-üst köşe, sol kenar, sol-alt köşe, alt-yarı (kalan).
        segments = new[]
        {
            Line(new Vector2(0f, -halfHeight), Vector2.right, a),
            Arc(new Vector2(a, -b), -half, r),
            Line(new Vector2(halfWidth, -b), Vector2.up, 2f * b),
            Arc(new Vector2(a, b), 0f, r),
            Line(new Vector2(a, halfHeight), Vector2.left, 2f * a),
            Arc(new Vector2(-a, b), half, r),
            Line(new Vector2(-halfWidth, b), Vector2.down, 2f * b),
            Arc(new Vector2(-a, -b), Mathf.PI, r),
            Line(new Vector2(-a, -halfHeight), Vector2.right, a)
        };

        totalLength = 0f;
        for (int i = 0; i < segments.Length; i++) totalLength += segments[i].length;
        totalLength = Mathf.Max(0.01f, totalLength);
    }

    private static Segment Line(Vector2 start, Vector2 dir, float length)
    {
        return new Segment { length = Mathf.Max(0f, length), isArc = false, start = start, dir = dir };
    }

    private static Segment Arc(Vector2 center, float startAngle, float radius)
    {
        return new Segment { length = Mathf.PI * radius * 0.5f, isArc = true, center = center, radius = radius, startAngle = startAngle };
    }

    /// <summary>Yol üzerinde, saat yönünün tersindeki yay uzunluğu s'ye karşılık gelen nokta ve teğet (yerel XZ).</summary>
    private void Sample(float s, out Vector2 pos, out Vector2 tangent)
    {
        float t = Mathf.Repeat(s, totalLength);
        for (int i = 0; i < segments.Length; i++)
        {
            Segment seg = segments[i];
            if (t <= seg.length || i == segments.Length - 1)
            {
                t = Mathf.Min(t, seg.length);
                if (seg.isArc)
                {
                    float ang = seg.startAngle + t / seg.radius;
                    float cos = Mathf.Cos(ang), sin = Mathf.Sin(ang);
                    pos = seg.center + new Vector2(cos, sin) * seg.radius;
                    tangent = new Vector2(-sin, cos);
                }
                else
                {
                    pos = seg.start + seg.dir * t;
                    tangent = seg.dir;
                }
                return;
            }
            t -= seg.length;
        }

        pos = Vector2.zero;
        tangent = Vector2.right;
    }

    /// <summary>Alınan yolun distance kadar ilerisindeki dünya konumu ve yönü (burun teğete bakar).</summary>
    private void Pose(float distance, out Vector3 pos, out Quaternion rot)
    {
        EnsurePath();

        float d = counterClockwise ? distance : totalLength - distance;
        Sample(d, out Vector2 p, out Vector2 tn);
        if (!counterClockwise) tn = -tn;

        var localPos = new Vector3(p.x, 0f, p.y);
        var localDir = new Vector3(tn.x, 0f, tn.y);

        Transform pivot = transform.parent;
        if (pivot != null)
        {
            pos = pivot.TransformPoint(localPos);
            rot = Quaternion.LookRotation(pivot.TransformDirection(localDir), Vector3.up);
        }
        else
        {
            pos = localPos;
            rot = Quaternion.LookRotation(localDir, Vector3.up);
        }
    }

    private void OnDrawGizmosSelected()
    {
        EnsurePath();
        Gizmos.color = new Color(1f, 0.85f, 0.1f);

        const int steps = 96;
        Pose(0f, out Vector3 prev, out _);
        for (int i = 1; i <= steps; i++)
        {
            Pose(totalLength * i / steps, out Vector3 cur, out _);
            Gizmos.DrawLine(prev + Vector3.up * 0.1f, cur + Vector3.up * 0.1f);
            prev = cur;
        }
    }
}
