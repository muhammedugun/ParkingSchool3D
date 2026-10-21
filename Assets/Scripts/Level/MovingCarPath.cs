using UnityEngine;

/// <summary>
/// Hareket eden engel araba (Level 8 ve sonrası). <see cref="ParkedCarSpawner"/> ile aynı nesneye eklenir;
/// spawner arabayı oluşturduktan sonra bu bileşen arabayı seçilen rota boyunca sürekli hareket ettirir.
///
/// Rota, spawner nesnesinin YEREL uzayında (x, z metre) tanımlanır: spawner taşınır ya da döndürülürse rota da onunla gider.
///
/// İki rota tipi vardır:
///  - Circle (daire): merkez, yarıçap ve başlangıç açısı. Araba sürekli tur atar. Varsayılan ayarda daire
///    spawner'ın bulunduğu noktadan geçer (araba tam spawner'ın yerinden başlar).
///  - Line (düz çizgi): başlangıç ve bitiş noktası. Araba bitişe varınca yok olur (görünmez ve çarpışmasız olur),
///    respawnDelay saniye sonra başlangıçta yeniden doğar ve aynı çizgide ilerler.
///
/// Çarpma: oyuncu aracına çarpınca engel araba pauseAfterHit saniye durur, sonra yoluna devam eder
/// (LoopingCar ile aynı davranış). Çarpma cezası oyuncunun CarCollisionTracker'ında normal çarpma olarak sayılır.
///
/// Araba park halindeki bir araç olduğundan Rigidbody'si yoktur; bu bileşen çalışma anında kinematik bir
/// Rigidbody ekler. Zamanlama bileşenin kendi sayacıyla ilerler; seviye her başladığında aynı noktadan başlar.
/// Sahnede (spawner seçiliyken) rota sarı/camgöbeği çizgiyle gösterilir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParkedCarSpawner))]
public class MovingCarPath : MonoBehaviour
{
    public enum PathType
    {
        Circle,
        Line
    }

    [Header("Rota")]
    [SerializeField] private PathType pathType = PathType.Circle;

    [Tooltip("Sabit hız (m/s).")]
    [Min(0.1f)] [SerializeField] private float speed = 3f;

    [Header("Daire (spawner'ın yerel uzayı, metre)")]
    [Tooltip("Dairenin merkezi (x, z). Varsayılan (4, 0) ve yarıçap 4: daire spawner'ın bulunduğu noktadan geçer.")]
    [SerializeField] private Vector2 circleCenter = new Vector2(4f, 0f);

    [Min(0.5f)] [SerializeField] private float circleRadius = 4f;

    [Tooltip("Aracın daire üzerindeki başlangıç açısı (derece). 0 = +X tarafı, 90 = +Z tarafı. 180 = merkezin -X tarafı.")]
    [SerializeField] private float startAngleDeg = 180f;

    [Tooltip("İşaretliyse saat yönünde, değilse saat yönünün tersine (yukarıdan bakınca) döner.")]
    [SerializeField] private bool clockwise;

    [Header("Düz çizgi (spawner'ın yerel uzayı, metre)")]
    [SerializeField] private Vector2 lineStart = Vector2.zero;
    [SerializeField] private Vector2 lineEnd = new Vector2(0f, 10f);

    [Tooltip("Araba çizginin sonunda yok olduktan sonra başlangıçta yeniden doğana kadar geçen süre (sn).")]
    [Min(0f)] [SerializeField] private float respawnDelay = 2f;

    [Header("Çarpma")]
    [Tooltip("Oyuncu aracına çarpınca durma süresi (sn). 0 = durmaz.")]
    [Min(0f)] [SerializeField] private float pauseAfterHit = 1f;

    [Tooltip("Yola çıktıktan sonra, oyuncuya yaslı kalırsa yeniden durmadan önce beklenen süre (sn).")]
    [Min(0.1f)] [SerializeField] private float rehitGrace = 0.4f;

    private ParkedCarSpawner spawner;
    private Transform car;
    private Rigidbody body;
    private Collider[] colliders;
    private Renderer[] renderers;
    private BlobShadow blobShadow;

    private float travelled;
    private float pauseLeft;
    private float waitLeft;
    private float resumeTime = -999f;
    private bool hidden;
    private Bounds footprint;
    private bool hasFootprint;


    public PathType Type => pathType;
    public float Speed => speed;
    public bool IsHidden => hidden;
    public bool IsPaused => pauseLeft > 0f;

    /// <summary>Yolun toplam uzunluğu (m): daire için çevre, çizgi için uzunluk.</summary>
    public float PathLength => pathType == PathType.Circle
        ? 2f * Mathf.PI * Mathf.Max(0.5f, circleRadius)
        : (lineEnd - lineStart).magnitude;

    /// <summary>Editör aracı ya da seviye kurucu daire rotası ayarlar.</summary>
    public void ConfigureCircle(Vector2 center, float radius, float startAngle, float newSpeed, bool isClockwise)
    {
        pathType = PathType.Circle;
        circleCenter = center;
        circleRadius = Mathf.Max(0.5f, radius);
        startAngleDeg = startAngle;
        speed = Mathf.Max(0.1f, newSpeed);
        clockwise = isClockwise;
    }

    /// <summary>Editör aracı ya da seviye kurucu düz çizgi rotası ayarlar.</summary>
    public void ConfigureLine(Vector2 start, Vector2 end, float newSpeed, float newRespawnDelay)
    {
        pathType = PathType.Line;
        lineStart = start;
        lineEnd = end;
        speed = Mathf.Max(0.1f, newSpeed);
        respawnDelay = Mathf.Max(0f, newRespawnDelay);
    }

private void Start()
    {
        spawner = GetComponent<ParkedCarSpawner>();

        ParkedCar parked = spawner.Spawned;
        if (parked == null) parked = spawner.Spawn();
        if (parked == null)
        {
            enabled = false;
            return;
        }

        car = parked.transform;
        colliders = car.GetComponentsInChildren<Collider>(true);
        renderers = car.GetComponentsInChildren<Renderer>(true);

        // Yeniden doğarken oyuncunun üstüne binmemek için aracın yerel ayak izi (collider'lar açıkken) saklanır.
        hasFootprint = ParkingTarget.ComputeLocalFootprint(car, out footprint);

        body = car.GetComponent<Rigidbody>();
        if (body == null) body = car.gameObject.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;

        // Sahte gölge kinematik gövdeyi takip etmez; araba hareket ettiği için gölgeyi elle takibe al.
        blobShadow = car.GetComponent<BlobShadow>();
        if (blobShadow != null) blobShadow.SetFollowing(true);

        var relay = car.gameObject.GetComponent<HitRelay>();
        if (relay == null) relay = car.gameObject.AddComponent<HitRelay>();
        relay.owner = this;

        ResetCycle();
    }

    /// <summary>Aracı rotanın başına alır, görünür yapar ve beklemeleri sıfırlar.</summary>
    public void ResetCycle()
    {
        travelled = 0f;
        pauseLeft = 0f;
        waitLeft = 0f;
        resumeTime = -999f;
        SetHidden(false);
        Place(true);
    }

private void FixedUpdate()
    {
        if (car == null) return;

        float dt = Time.fixedDeltaTime;

        // Çizgi sonunda yok olduktan sonra yeniden doğmayı bekliyor.
        if (waitLeft > 0f)
        {
            waitLeft -= dt;
            if (waitLeft <= 0f)
            {
                // Oyuncu başlangıç noktasındaysa araba onun üstüne doğmaz; yer boşalana kadar kısa aralıklarla bekler.
                if (!IsStartClear())
                {
                    waitLeft = 0.2f;
                    return;
                }

                waitLeft = 0f;
                travelled = 0f;
                SetHidden(false);
                Place(true);
            }
            return;
        }

        if (pauseLeft > 0f)
        {
            pauseLeft -= dt;
            if (pauseLeft <= 0f)
            {
                pauseLeft = 0f;
                resumeTime = Time.time;
            }
            return;
        }

        travelled += speed * dt;

        if (pathType == PathType.Circle)
        {
            travelled = Mathf.Repeat(travelled, PathLength);
        }
        else if (travelled >= PathLength)
        {
            // Çizginin sonu: araba yok olur (görünmez + çarpışmasız), respawnDelay sonra başlangıçta yeniden doğar.
            pauseLeft = 0f;
            SetHidden(true);
            waitLeft = Mathf.Max(respawnDelay, 0.02f);
            return;
        }

        Place(false);
    }

/// <summary>Rotanın başlangıç noktasında oyuncu aracı var mı? Yoksa true (araba güvenle doğabilir).</summary>
    private bool IsStartClear()
    {
        if (!hasFootprint) return true;

        Pose(0f, out Vector3 localPos, out Vector3 localDir);
        Vector3 worldPos = transform.TransformPoint(localPos);
        Quaternion worldRot = transform.rotation * Quaternion.LookRotation(localDir, Vector3.up);

        Vector3 scale = car.lossyScale;
        Vector3 center = worldPos + worldRot * Vector3.Scale(footprint.center, scale);
        Vector3 halfExtents = Vector3.Scale(footprint.extents, scale) + Vector3.one * 0.1f;

        // Yalnızca yeniden doğarken (nadiren) çağrılır; dizi ayırması önemsiz.
        Collider[] hits = Physics.OverlapBox(center, halfExtents, worldRot, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && hits[i].GetComponentInParent<CarCollisionTracker>() != null) return false;
        }

        return true;
    }


    private void Place(bool teleport)
    {
        Pose(travelled, out Vector3 localPos, out Vector3 localDir);

        Vector3 worldPos = transform.TransformPoint(localPos);
        Quaternion worldRot = transform.rotation * Quaternion.LookRotation(localDir, Vector3.up);

        if (teleport || body == null)
        {
            car.SetPositionAndRotation(worldPos, worldRot);
            if (body != null)
            {
                body.position = worldPos;
                body.rotation = worldRot;
            }
        }
        else
        {
            body.MovePosition(worldPos);
            body.MoveRotation(worldRot);
        }
    }

    private void SetHidden(bool value)
    {
        hidden = value;
        if (blobShadow != null) blobShadow.SetShadowVisible(!value);
        if (colliders != null)
        {
            for (int i = 0; i < colliders.Length; i++)
            {
                if (colliders[i] != null) colliders[i].enabled = !value;
            }
        }

        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].enabled = !value;
            }
        }
    }

    /// <summary>Yolun distance kadar ilerisindeki yerel konum (y = 0) ve birim yön.</summary>
    private void Pose(float distance, out Vector3 localPos, out Vector3 localDir)
    {
        if (pathType == PathType.Circle)
        {
            float radius = Mathf.Max(0.5f, circleRadius);
            float sign = clockwise ? -1f : 1f;
            float angle = startAngleDeg * Mathf.Deg2Rad + sign * (distance / radius);
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);

            Vector2 p = circleCenter + new Vector2(cos, sin) * radius;
            Vector2 t = sign * new Vector2(-sin, cos);

            localPos = new Vector3(p.x, 0f, p.y);
            localDir = new Vector3(t.x, 0f, t.y);
            return;
        }

        Vector2 delta = lineEnd - lineStart;
        float length = delta.magnitude;
        Vector2 dir = length > 0.001f ? delta / length : Vector2.up;
        Vector2 q = lineStart + dir * Mathf.Min(distance, length);

        localPos = new Vector3(q.x, 0f, q.y);
        localDir = new Vector3(dir.x, 0f, dir.y);
    }

    // ------------------------------------------------------------------ ÇARPMA

    private void OnCarHit(Collision collision, bool isStay)
    {
        if (collision.collider == null) return;
        if (collision.collider.GetComponentInParent<CarCollisionTracker>() == null) return;

        if (isStay)
        {
            // Oyuncuya yaslı kaldıysa (sıkışma) yola çıktıktan kısa süre sonra yeniden dur.
            if (pauseLeft > 0f || Time.time - resumeTime < rehitGrace) return;
        }

        if (pauseAfterHit > 0f) pauseLeft = pauseAfterHit;
    }

    /// <summary>Arabanın üzerinde çarpma olaylarını bu bileşene ileten küçük yardımcı (çalışma anında eklenir).</summary>
    private sealed class HitRelay : MonoBehaviour
    {
        public MovingCarPath owner;

        private void OnCollisionEnter(Collision collision)
        {
            if (owner != null) owner.OnCarHit(collision, false);
        }

        private void OnCollisionStay(Collision collision)
        {
            if (owner != null) owner.OnCarHit(collision, true);
        }
    }

    // ------------------------------------------------------------------ SAHNE GÖSTERİMİ

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        const float y = 0.1f;

        if (pathType == PathType.Circle)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.1f);
            float radius = Mathf.Max(0.5f, circleRadius);
            const int steps = 64;

            Vector3 prev = CirclePoint(0f, radius, y);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 cur = CirclePoint(2f * Mathf.PI * i / steps, radius, y);
                Gizmos.DrawLine(prev, cur);
                prev = cur;
            }

            Gizmos.DrawWireSphere(new Vector3(circleCenter.x, y, circleCenter.y), 0.15f);

            // Başlangıç noktası ve gidiş yönü oku.
            float a = startAngleDeg * Mathf.Deg2Rad;
            Vector3 start = CirclePoint(a, radius, y);
            float sign = clockwise ? -1f : 1f;
            Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * sign;

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(start, 0.25f);
            Gizmos.DrawLine(start, start + tangent * 1.5f);
        }
        else
        {
            Vector3 a = new Vector3(lineStart.x, y, lineStart.y);
            Vector3 b = new Vector3(lineEnd.x, y, lineEnd.y);

            Gizmos.color = new Color(0.1f, 0.9f, 1f);
            Gizmos.DrawLine(a, b);

            Vector3 dir = (b - a).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Gizmos.DrawLine(b, b - dir * 0.8f + side * 0.4f);
            Gizmos.DrawLine(b, b - dir * 0.8f - side * 0.4f);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(a, 0.25f);
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(b, 0.25f);
        }
    }

    private Vector3 CirclePoint(float angle, float radius, float y)
    {
        return new Vector3(circleCenter.x + Mathf.Cos(angle) * radius, y, circleCenter.y + Mathf.Sin(angle) * radius);
    }
}
