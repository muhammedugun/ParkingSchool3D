using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Park şartlarının o anki durumu (HUD, ipucu ve test için).</summary>
public struct ParkingEvaluation
{
    /// <summary>Aracın tüm gövdesi (tolerans dahil) park alanının içinde mi?</summary>
    public bool inside;

    /// <summary>Araç yönü park alanı yönüyle yeterince hizalı mı?</summary>
    public bool aligned;

    /// <summary>Araç yeterince yavaşladı ya da durdu mu?</summary>
    public bool stopped;

    /// <summary>Park alanı ekseni ile araç ekseni arasındaki açı farkı (derece, 0..90 ya da 0..180).</summary>
    public float angleError;

    /// <summary>Aracın yatay hızı (km/h).</summary>
    public float speedKmh;

    /// <summary>Alanın dışına taşan en büyük mesafe (m). 0 = tamamen içeride.</summary>
    public float overflow;

    // Hizalama artık park şartı değil (bilgi amaçlı hesaplanır).
    public bool AllMet => inside && stopped;
}

/// <summary>
/// Park alanı hedefi: yeşil parlayan alan + trigger.
///
/// Park tamamlanma şartları (ikisi birlikte holdSeconds boyunca sürerse tamamlanır):
///  1) İçeride: aracın gövde ayak izinin dört köşesi alanın içinde (edgeTolerance kadar taşmaya izin).
///  2) Yavaş/durmuş: aracın hızı parkSpeedKmh'in altında.
///  Hizalama park şartı değildir; açı farkı yalnızca bilgi amaçlı hesaplanır.
///
/// Yerel eksenler: X = alan genişliği, Z = alan derinliği (aracın park yönü), Y = yukarı.
/// Boyutlar LevelMetrics'ten (Vanto'ya göre) alınabilir ya da elle girilebilir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class ParkingTarget : MonoBehaviour
{
    [Header("Boyut")]
    [Tooltip("Atanırsa ve 'Size From Metrics' açıksa alan boyutu buradan okunur (dik park yeri).")]
    [SerializeField] private LevelMetrics metrics;

    [SerializeField] private bool sizeFromMetrics = true;

    [SerializeField] private MetricTolerance metricTolerance = MetricTolerance.Comfortable;

    [Tooltip("Alan genişliği (m). 'Size From Metrics' açıkken metrikten gelir.")]
    [Min(0.5f)] [SerializeField] private float slotWidth = 2.5f;

    [Tooltip("Alan derinliği (m). 'Size From Metrics' açıkken metrikten gelir.")]
    [Min(0.5f)] [SerializeField] private float slotLength = 4f;

    [Header("Park şartları")]
    [Tooltip("Alan ekseni ile araç ekseni arasında izin verilen en büyük açı farkı (derece).")]
    [Range(1f, 45f)] [SerializeField] private float maxAngleDegrees = 12f;

    [Tooltip("Açıksa araç alana geri geri de park edebilir (araç yönü 180° ters olabilir).")]
    [SerializeField] private bool allowReverseParking = true;

    [Tooltip("Araç gövdesinin alan çizgisinin dışına taşabileceği en fazla mesafe (m).")]
    [Min(0f)] [SerializeField] private float edgeTolerance = 0.15f;

    [Tooltip("Araç alanın içindeyken bu hızın (km/h) altına inerse sayaç başlar.")]
    [Min(0.05f)] [SerializeField] private float parkSpeedKmh = 3f;

    [Tooltip("Şartlar (içeride + yavaş/durmuş) kesintisiz bu kadar saniye sürerse park tamamlanır.")]
    [Min(0.1f)] [SerializeField] private float holdSeconds = 1f;

    [Header("Görünüm")]
    [Tooltip("Zemine yatık, 9-slice (Sliced) SpriteRenderer. Boyut koddan ayarlanır.")]
    [SerializeField] private SpriteRenderer glow;

    [SerializeField] private Color idleColor = new Color(0.2f, 1f, 0.35f, 1f);
    [SerializeField] private Color holdColor = new Color(0.75f, 1f, 0.8f, 1f);
    [SerializeField] private Color completedColor = new Color(1f, 1f, 1f, 1f);

    [Tooltip("Parlama nabzı hızı (saniyede tur).")]
    [Min(0f)] [SerializeField] private float pulseSpeed = 0.9f;

    [Tooltip("Parlama nabzının alfa genliği (0 = sabit).")]
    [Range(0f, 0.5f)] [SerializeField] private float pulseAmount = 0.25f;

    [Tooltip("Parlama zeminin bu kadar (m) üstünde durur (z-fighting olmasın).")]
    [Min(0.005f)] [SerializeField] private float glowHeight = 0.03f;

    [Tooltip("Trigger kutusunun yüksekliği (m). Araç yüksekliğini kapsamalı.")]
    [Min(0.5f)] [SerializeField] private float triggerHeight = 2.5f;

    /// <summary>Park tamamlandığında bir kez tetiklenir.</summary>
    public event Action<ParkingTarget> Parked;

    private BoxCollider box;
    private readonly HashSet<Collider> insideColliders = new HashSet<Collider>();
    private readonly List<Collider> pruneBuffer = new List<Collider>();

    private CarController trackedCar;
    private CarController footprintCar;
    private Bounds footprintLocal;
    private bool hasFootprint;

    private float holdTimer;
    private bool completed;
    private ParkingEvaluation lastEvaluation;

    public float SlotWidth => slotWidth;
    public float SlotLength => slotLength;
    public bool IsCompleted => completed;

    /// <summary>Şu an alanın trigger'ında bir araç var mı?</summary>
    public bool HasCar => trackedCar != null;

    /// <summary>Şartların sağlanma süresi / gereken süre (0..1).</summary>
    public float HoldProgress => completed ? 1f : Mathf.Clamp01(holdTimer / holdSeconds);

    /// <summary>Son fizik adımındaki şart durumu.</summary>
    public ParkingEvaluation LastEvaluation => lastEvaluation;

    // ------------------------------------------------------------------ KURULUM

    private void Reset()
    {
        EnsureCollider();
        ApplyLayout();
    }

    private void Awake()
    {
        EnsureCollider();
        ApplyLayout();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        // SpriteRenderer özellikleri OnValidate içinde değiştirilemez (SendMessage uyarısı); bir sonraki editör döngüsüne ertele.
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            EnsureCollider();
            ApplyLayout();
        };
#endif
    }

    private void EnsureCollider()
    {
        if (box == null) box = GetComponent<BoxCollider>();
        if (box != null) box.isTrigger = true;
    }

    /// <summary>Boyutu metrikten alır (tolerans seviyesine göre) ve yerleşimi günceller.</summary>
    public void ApplyMetrics(LevelMetrics levelMetrics, MetricTolerance tolerance)
    {
        metrics = levelMetrics;
        metricTolerance = tolerance;
        sizeFromMetrics = true;
        ApplyLayout();
    }

    /// <summary>Boyutu elle ayarlar (metrik kullanmadan).</summary>
    public void SetSize(float width, float length)
    {
        sizeFromMetrics = false;
        slotWidth = Mathf.Max(0.5f, width);
        slotLength = Mathf.Max(0.5f, length);
        ApplyLayout();
    }

    private void ApplyLayout()
    {
        if (sizeFromMetrics && metrics != null)
        {
            slotWidth = metrics.PerpendicularSlotWidth(metricTolerance);
            slotLength = metrics.PerpendicularSlotDepth(metricTolerance);
        }

        if (box != null)
        {
            box.center = new Vector3(0f, triggerHeight * 0.5f, 0f);
            box.size = new Vector3(slotWidth, triggerHeight, slotLength);
        }

        if (glow != null)
        {
            if (glow.drawMode != SpriteDrawMode.Sliced) glow.drawMode = SpriteDrawMode.Sliced;
            Vector2 wantedSize = new Vector2(slotWidth, slotLength);
            if ((glow.size - wantedSize).sqrMagnitude > 0.000001f) glow.size = wantedSize;
            Transform t = glow.transform;
            t.localPosition = new Vector3(0f, glowHeight, 0f);
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            t.localScale = Vector3.one;
        }
    }

    // ------------------------------------------------------------------ ALGILAMA

    private void OnTriggerEnter(Collider other)
    {
        CarController car = FindCar(other);
        if (car == null) return;
        insideColliders.Add(other);
        trackedCar = car;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!insideColliders.Remove(other)) return;
        if (insideColliders.Count == 0) ClearTrackedCar();
    }

    private void OnDisable()
    {
        insideColliders.Clear();
        ClearTrackedCar();
    }

    private static CarController FindCar(Collider other)
    {
        if (other.isTrigger) return null;
        Rigidbody body = other.attachedRigidbody;
        return body != null ? body.GetComponent<CarController>() : other.GetComponentInParent<CarController>();
    }

    private void ClearTrackedCar()
    {
        trackedCar = null;
        holdTimer = 0f;
        lastEvaluation = default(ParkingEvaluation);
    }

    // ------------------------------------------------------------------ DEĞERLENDİRME

    private void FixedUpdate()
    {
        // Yok edilen ya da kapatılan collider'lar için OnTriggerExit gelmeyebilir; temizle.
        if (insideColliders.Count > 0)
        {
            pruneBuffer.Clear();
            foreach (Collider c in insideColliders)
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy) pruneBuffer.Add(c);
            foreach (Collider c in pruneBuffer) insideColliders.Remove(c);
            if (insideColliders.Count == 0) ClearTrackedCar();
        }

        if (completed || trackedCar == null) return;

        lastEvaluation = Evaluate(trackedCar);
        if (lastEvaluation.AllMet)
        {
            holdTimer += Time.fixedDeltaTime;
            if (holdTimer >= holdSeconds) Complete();
        }
        else
        {
            holdTimer = 0f;
        }
    }

    private void Complete()
    {
        completed = true;
        holdTimer = holdSeconds;
        Parked?.Invoke(this);
    }

    /// <summary>Seviye yeniden başlatılırken hedefi ilk haline döndürür.</summary>
    public void ResetTarget()
    {
        completed = false;
        holdTimer = 0f;
        lastEvaluation = default(ParkingEvaluation);
        hasFootprint = false;
        footprintCar = null;
        if (insideColliders.Count == 0) trackedCar = null;
    }

    /// <summary>Verilen aracın şu anki park durumunu hesaplar.</summary>
    public ParkingEvaluation Evaluate(CarController car)
    {
        if (!TryGetFootprint(car, out Bounds local)) return default(ParkingEvaluation);
        return Evaluate(car.transform, local, car.SpeedKmh);
    }

    /// <summary>
    /// Saf hesap: araç transform'u, aracın yerel ayak izi kutusu ve hızı verilince park durumunu döndürür.
    /// </summary>
    public ParkingEvaluation Evaluate(Transform carTransform, Bounds carLocalFootprint, float speedKmh)
    {
        var result = new ParkingEvaluation { speedKmh = speedKmh };

        // Açı: iki yönün yatay düzlemdeki farkı.
        Vector3 carForward = Vector3.ProjectOnPlane(carTransform.forward, transform.up);
        float angle = Vector3.Angle(transform.forward, carForward);
        if (allowReverseParking) angle = Mathf.Min(angle, 180f - angle);
        result.angleError = angle;
        result.aligned = angle <= maxAngleDegrees;

        // Ayak izinin dört köşesi alanın yerelinde.
        Vector3 c = carLocalFootprint.center;
        Vector3 e = carLocalFootprint.extents;
        float halfW = slotWidth * 0.5f;
        float halfL = slotLength * 0.5f;
        float worst = 0f;
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = new Vector3(c.x + sx * e.x, 0f, c.z + sz * e.z);
                Vector3 p = transform.InverseTransformPoint(carTransform.TransformPoint(corner));
                worst = Mathf.Max(worst, Mathf.Abs(p.x) - halfW, Mathf.Abs(p.z) - halfL);
            }
        }
        result.overflow = Mathf.Max(0f, worst);
        result.inside = worst <= edgeTolerance;

        result.stopped = speedKmh <= parkSpeedKmh;
        return result;
    }

    // ------------------------------------------------------------------ AYAK İZİ

    private bool TryGetFootprint(CarController car, out Bounds local)
    {
        if (hasFootprint && footprintCar == car)
        {
            local = footprintLocal;
            return true;
        }

        hasFootprint = ComputeLocalFootprint(car.transform, out footprintLocal);
        footprintCar = hasFootprint ? car : null;
        local = footprintLocal;
        return hasFootprint;
    }

    /// <summary>Aracın tetikleyici olmayan collider'larının, araç köküne göre yerel sınır kutusunu hesaplar.</summary>
    public static bool ComputeLocalFootprint(Transform root, out Bounds local)
    {
        bool any = false;
        local = new Bounds(Vector3.zero, Vector3.zero);
        foreach (Collider col in root.GetComponentsInChildren<Collider>())
        {
            if (col.isTrigger || !col.enabled) continue;

            Vector3 center;
            Vector3 size;
            Transform t = col.transform;
            var boxCol = col as BoxCollider;
            var meshCol = col as MeshCollider;
            if (boxCol != null) { center = boxCol.center; size = boxCol.size; }
            else if (meshCol != null && meshCol.sharedMesh != null) { center = meshCol.sharedMesh.bounds.center; size = meshCol.sharedMesh.bounds.size; }
            else
            {
                // Diğer collider tipleri: dünya sınırını köşe köşe dönüştür (yaklaşık).
                Bounds wb = col.bounds;
                center = t.InverseTransformPoint(wb.center);
                size = t.InverseTransformVector(wb.size);
                size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            }

            Vector3 half = size * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = center + new Vector3(
                    (i & 1) == 0 ? -half.x : half.x,
                    (i & 2) == 0 ? -half.y : half.y,
                    (i & 4) == 0 ? -half.z : half.z);
                Vector3 p = root.InverseTransformPoint(t.TransformPoint(corner));
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        return any;
    }

    // ------------------------------------------------------------------ GÖRÜNÜM

    private void Update()
    {
        if (glow == null) return;

        Color baseColor;
        float alpha;
        if (completed)
        {
            baseColor = completedColor;
            alpha = 1f;
        }
        else
        {
            float p = HoldProgress;
            baseColor = Color.Lerp(idleColor, holdColor, p);
            float speed = pulseSpeed * (1f + 2f * p);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * speed * Mathf.PI * 2f);
            alpha = 1f - pulseAmount + pulseAmount * pulse;
        }

        baseColor.a = alpha;
        glow.color = baseColor;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 1f, 0.35f, 1f);
        Gizmos.DrawWireCube(new Vector3(0f, 0.05f, 0f), new Vector3(slotWidth, 0.1f, slotLength));
        Gizmos.color = new Color(1f, 0.9f, 0.2f, 1f);
        Gizmos.DrawWireCube(new Vector3(0f, 0.05f, 0f),
            new Vector3(slotWidth + 2f * edgeTolerance, 0.1f, slotLength + 2f * edgeTolerance));
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(Vector3.zero, Vector3.forward * (slotLength * 0.5f));
    }
}
