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
    /// <summary>Araç yönü, park yönü kuralına uygun mu? (Any ise her zaman true.)</summary>
    public bool directionOk;


    /// <summary>Araç yeterince yavaşladı ya da durdu mu?</summary>
    public bool stopped;

    /// <summary>Park alanı ekseni ile araç ekseni arasındaki açı farkı (derece, 0..90 ya da 0..180).</summary>
    public float angleError;

    /// <summary>Aracın yatay hızı (km/h).</summary>
    public float speedKmh;

    /// <summary>Alanın dışına taşan en büyük mesafe (m). 0 = tamamen içeride.</summary>
    public float overflow;

    // Hizalama artık park şartı değil (bilgi amaçlı hesaplanır).
    public bool AllMet => inside && stopped && directionOk;
}
/// <summary>Seviyede park etme yönü kuralı.</summary>
public enum ParkingDirectionRule
{
    /// <summary>İleri ya da geri geri park edilebilir.</summary>
    Any,
    /// <summary>Yalnızca ileri park (araç burnu alan yönüne bakar).</summary>
    ForwardOnly,
    /// <summary>Yalnızca geri geri park (araç burnu alan yönünün tersine bakar).</summary>
    ReverseOnly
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

    [Tooltip("Any: ileri/geri serbest. ForwardOnly: araç burnu alan yönüne (+Z) bakarak ileri park etmeli. ReverseOnly: araç geri geri park etmeli (burnu alan yönünün tersine bakar).")]
    [SerializeField] private ParkingDirectionRule directionRule = ParkingDirectionRule.Any;


    [Tooltip("Araç gövdesinin alan çizgisinin dışına taşabileceği en fazla mesafe (m).")]
    [Min(0f)] [SerializeField] private float edgeTolerance = 0.15f;

    [Tooltip("Araç alanın içindeyken bu hızın (km/h) altına inerse sayaç başlar.")]
    [Min(0.05f)] [SerializeField] private float parkSpeedKmh = 3f;

    [Tooltip("Şartlar (içeride + yavaş/durmuş) kesintisiz bu kadar saniye sürerse park tamamlanır.")]
    [Min(0.1f)] [SerializeField] private float holdSeconds = 1f;

    [Header("Mükemmel park (ödül şartı; park şartı DEĞİLDİR)")]
    [Tooltip("Mükemmel park için park anında izin verilen en büyük açı farkı (derece).")]
    [Range(0.5f, 20f)] [SerializeField] private float perfectMaxAngle = 4f;

    [Tooltip("Mükemmel park için park anında alan çizgisinin dışına izin verilen en büyük taşma (m). 0 = araç tamamen çizgilerin içinde.")]
    [Min(0f)] [SerializeField] private float perfectMaxOverflow = 0f;

    [Header("Geri bildirim")]
    [Tooltip("Alanın içindeki araç bu hızın (km/h) üstündeyse doluluk 0 sayılır; parkSpeedKmh altında 1'e ulaşır.")]
    [Min(1f)] [SerializeField] private float occupancySlowKmh = 12f;

    [Header("Mobil (dokunmatik) kolaylaştırma — yalnızca mobil/tablette")]
    [Tooltip("Mobilde alan çizgisinin dışına taşma toleransına eklenen mesafe (m). Dokunmatik sürüş klavyeden daha az hassastır.")]
    [Min(0f)] [SerializeField] private float mobileEdgeToleranceBonus = 0.10f;

    [Tooltip("Mobilde mükemmel park açı eşiğinin çarpanı.")]
    [Range(1f, 3f)] [SerializeField] private float mobilePerfectAngleScale = 1.5f;

    [Tooltip("Mobilde mükemmel park için izin verilen taşmaya eklenen mesafe (m).")]
    [Min(0f)] [SerializeField] private float mobilePerfectOverflowBonus = 0.05f;

    [Tooltip("Mobilde yön okunun büyütme çarpanı (küçük ekranda okunur olsun).")]
    [Range(1f, 2f)] [SerializeField] private float mobileArrowScale = 1.3f;

    [Tooltip("Mobilde alan parlamasının nabız genliği çarpanı. Küçük değer = çizgiler daha sabit ve okunur.")]
    [Range(0f, 1f)] [SerializeField] private float mobilePulseScale = 0.5f;

    [Header("Görünüm")]
    [Tooltip("Zemine yatık, 9-slice (Sliced) SpriteRenderer. Boyut koddan ayarlanır.")]
    [SerializeField] private SpriteRenderer glow;

    // Renkler koddan sabit: prefab'lardaki eski (yeşil) serileştirilmiş değerler etkisiz kalır.
    // Bekleme: açık sarı. Park şartları sağlanırken yeşile doğru geçer. Park kabul edilince yeşil.
    private static readonly Color idleColor = new Color(1f, 0.95f, 0.55f, 1f);
    private static readonly Color holdColor = new Color(0.55f, 1f, 0.3f, 1f);
    private static readonly Color completedColor = new Color(0.2f, 1f, 0.35f, 1f);

    [Tooltip("Parlama nabzı hızı (saniyede tur).")]
    [Min(0f)] [SerializeField] private float pulseSpeed = 0.9f;

    [Tooltip("Parlama nabzının alfa genliği (0 = sabit).")]
    [Range(0f, 0.5f)] [SerializeField] private float pulseAmount = 0.25f;

    [Tooltip("Parlama zeminin bu kadar (m) üstünde durur (z-fighting olmasın).")]
    [Min(0.005f)] [SerializeField] private float glowHeight = 0.03f;

    [Tooltip("Trigger kutusunun yüksekliği (m). Araç yüksekliğini kapsamalı.")]
    [Min(0.5f)] [SerializeField] private float triggerHeight = 2.5f;

    [Header("Yön oku")]
    [Tooltip("Yön serbest değilse alanın üstünde aracın burnunun bakması gereken yönü gösteren ok çizilir.")]
    [SerializeField] private bool showDirectionArrow = true;

    [SerializeField] private Color arrowColor = new Color(1f, 1f, 1f, 0.9f);

    /// <summary>Park tamamlandığında bir kez tetiklenir.</summary>
    public event Action<ParkingTarget> Parked;

    /// <summary>Oyuncu alana yanlış yönde park etmeye çalıştığında tetiklenir.</summary>
    public event Action<ParkingTarget> WrongDirection;

    /// <summary>Park şartları ilk kez sağlandığında (araç alana "oturdu", sayaç başladı) tetiklenir.</summary>
    public event Action<ParkingTarget> Settled;

    /// <summary>Sayaç başladıktan sonra şartlar bozulup sayaç sıfırlandığında tetiklenir (araç kıpırdadı ya da çıktı).</summary>
    public event Action<ParkingTarget> HoldBroken;

    private float wrongTimer;
    private float nextWarningTime;
    private float warningUntil;
    private SpriteRenderer arrowRenderer;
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

    // Geri bildirim durumu
    private const float OccupancyOverflowRange = 1f;   // Bu kadar (m) dışarı taşan araçta doluluk 0.
    private float occupancyTarget;
    private float occupancy;
    private float pulsePhase;
    private float settleFlash;
    private bool perfect;
    private ParkingEvaluation completedEvaluation;
    private static readonly Color perfectColor = new Color(1f, 0.86f, 0.25f, 1f);

    public float SlotWidth => slotWidth;
    public float SlotLength => slotLength;

    private bool mobile;
    private float nextMobileCheck;
    private Vector3 arrowBaseScale = Vector3.one;

    /// <summary>Mobil / tablet mi? (Bridge geç hazır olabilir; yarım saniyede bir yeniden okunur.)</summary>
    private bool IsMobile
    {
        get
        {
            if (Time.unscaledTime >= nextMobileCheck)
            {
                IPlatformService platform = PlatformService.Current;
                mobile = platform != null && platform.IsMobileDevice;
                nextMobileCheck = Time.unscaledTime + 0.5f;
            }
            return mobile;
        }
    }

    /// <summary>Etkin taşma toleransı (m): temel değer + mobil bonusu.</summary>
    public float EffectiveEdgeTolerance => edgeTolerance + (IsMobile ? mobileEdgeToleranceBonus : 0f);

    private float EffectivePerfectAngle => perfectMaxAngle * (IsMobile ? mobilePerfectAngleScale : 1f);
    private float EffectivePerfectOverflow => perfectMaxOverflow + (IsMobile ? mobilePerfectOverflowBonus : 0f);
    public bool IsCompleted => completed;

    /// <summary>Şu an alanın trigger'ında bir araç var mı?</summary>
    public bool HasCar => trackedCar != null;

    /// <summary>Şartların sağlanma süresi / gereken süre (0..1).</summary>
    public float HoldProgress => completed ? 1f : Mathf.Clamp01(holdTimer / holdSeconds);

    /// <summary>Son fizik adımındaki şart durumu.</summary>
    public ParkingEvaluation LastEvaluation => lastEvaluation;

    /// <summary>
    /// Doluluk (0..1): araç alanın içinde ve ne kadar yavaşsa o kadar yüksek. Alan boşken 0, park tamamlanınca 1.
    /// Alanın nabzını ve ekrandaki göstergeyi sürer; park şartı değildir.
    /// </summary>
    public float Occupancy => completed ? 1f : occupancy;

    /// <summary>Park şartları şu an sağlanıyor ve sayaç işliyor mu?</summary>
    public bool IsHolding => !completed && holdTimer > 0f;

    /// <summary>Alanın trigger'ındaki araç (yoksa null).</summary>
    public CarController TrackedCar => trackedCar;

    /// <summary>
    /// Park "mükemmel" mi? Park tamamlandığı anda açı farkı ve taşma eşiklerini birlikte sağlayan park.
    /// Park tamamlanmadan false. Yalnızca ödül şartıdır; park şartı değildir.
    /// </summary>
    public bool IsPerfect => completed && perfect;

    /// <summary>Park tamamlandığı andaki ölçümler (tamamlanmadıysa varsayılan).</summary>
    public ParkingEvaluation CompletedEvaluation => completedEvaluation;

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

    /// <summary>Park yönü kuralı (ileri/geri serbest, yalnız ileri, yalnız geri geri).</summary>
    public ParkingDirectionRule DirectionRule => directionRule;

    /// <summary>Park yönü kuralını koddan ayarlar (seviye kurulumunda kullanılır).</summary>
    public void SetDirectionRule(ParkingDirectionRule rule)
    {
        directionRule = rule;
        UpdateArrow();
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

        UpdateArrow();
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
        holdTimer = 0f; // Kapanırken "sayaç bozuldu" olayı atılmasın.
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
        bool wasHolding = holdTimer > 0f && !completed;
        trackedCar = null;
        holdTimer = 0f;
        wrongTimer = 0f;
        occupancyTarget = 0f;
        lastEvaluation = default(ParkingEvaluation);
        if (wasHolding) HoldBroken?.Invoke(this);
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
        occupancyTarget = ComputeOccupancyTarget(lastEvaluation);
        // Yanlış yönde park girişimi: alanın içinde durmuş ama yön kuralına uymuyor.
        if (lastEvaluation.inside && lastEvaluation.stopped && !lastEvaluation.directionOk)
        {
            wrongTimer += Time.fixedDeltaTime;
            if (wrongTimer >= 0.6f && Time.unscaledTime >= nextWarningTime)
            {
                warningUntil = Time.unscaledTime + 3f;
                nextWarningTime = Time.unscaledTime + 5f;
                WrongDirection?.Invoke(this);
            }
        }
        else
        {
            wrongTimer = 0f;
        }

        if (lastEvaluation.AllMet)
        {
            bool starting = holdTimer <= 0f;
            holdTimer += Time.fixedDeltaTime;
            if (starting)
            {
                settleFlash = 1f;
                Settled?.Invoke(this);
            }
            if (holdTimer >= holdSeconds) Complete();
        }
        else if (holdTimer > 0f)
        {
            holdTimer = 0f;
            HoldBroken?.Invoke(this);
        }
    }

    /// <summary>İçeride olma (taşmaya göre) ve yavaşlık (hıza göre) çarpımı, 0..1.</summary>
    private float ComputeOccupancyTarget(ParkingEvaluation e)
    {
        if (!hasFootprint) return 0f;
        float insideFactor = 1f - Mathf.Clamp01((e.overflow - EffectiveEdgeTolerance) / OccupancyOverflowRange);
        float span = Mathf.Max(0.1f, occupancySlowKmh - parkSpeedKmh);
        float speedFactor = 1f - Mathf.Clamp01((e.speedKmh - parkSpeedKmh) / span);
        return insideFactor * speedFactor;
    }

    private void Complete()
    {
        completed = true;
        holdTimer = holdSeconds;
        completedEvaluation = lastEvaluation;
        // Mükemmel park: o an hem düz hem çizgilerin içinde. Parked olayından ÖNCE hesaplanır (LevelManager okur).
        perfect = lastEvaluation.angleError <= EffectivePerfectAngle && lastEvaluation.overflow <= EffectivePerfectOverflow;
        Parked?.Invoke(this);
    }

    /// <summary>Seviye yeniden başlatılırken hedefi ilk haline döndürür.</summary>
    public void ResetTarget()
    {
        completed = false;
        holdTimer = 0f;
        wrongTimer = 0f;
        warningUntil = 0f;
        nextWarningTime = 0f;
        lastEvaluation = default(ParkingEvaluation);
        completedEvaluation = default(ParkingEvaluation);
        perfect = false;
        occupancy = 0f;
        occupancyTarget = 0f;
        settleFlash = 0f;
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
        if (directionRule == ParkingDirectionRule.Any) angle = Mathf.Min(angle, 180f - angle);
        else if (directionRule == ParkingDirectionRule.ReverseOnly) angle = 180f - angle;
        result.angleError = angle;
        result.aligned = angle <= maxAngleDegrees;
        // Yön kuralı: aracın burnu alanın +Z yönüne mi (ileri) yoksa tersine mi (geri geri) bakıyor?
        float facing = Vector3.Dot(transform.forward, carForward.normalized);
        switch (directionRule)
        {
            case ParkingDirectionRule.ForwardOnly: result.directionOk = facing > 0f; break;
            case ParkingDirectionRule.ReverseOnly: result.directionOk = facing < 0f; break;
            default: result.directionOk = true; break;
        }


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
        result.inside = worst <= EffectiveEdgeTolerance;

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

    // Yanlış yön uyarısı TutorialHints üzerinden gösterilir (olay: WrongDirection).

    // ------------------------------------------------------------------ YÖN OKU

    private static Sprite arrowSprite;

    /// <summary>Ok görselini koddan üretir, ekstra asset gerekmez. Ok görselde yukarı bakar.</summary>
    private static Sprite GetArrowSprite()
    {
        if (arrowSprite != null) return arrowSprite;
        const int n = 64;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        {
            float v = (y + 0.5f) / n;
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Abs((x + 0.5f) / n - 0.5f);
                bool head = v >= 0.5f && dx <= (1f - v);
                bool shaft = v < 0.5f && v >= 0.02f && dx <= 0.17f;
                px[y * n + x] = (head || shaft) ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
        arrowSprite.hideFlags = HideFlags.HideAndDontSave;
        return arrowSprite;
    }

    /// <summary>Yön serbest değilse alanın üstünde aracın burnunun bakması gereken yönü gösteren oku çizer.</summary>
    private void UpdateArrow()
    {
        // Prefab asset'lerinde (sahne dışı) çocuk nesne oluşturulamaz; yalnızca sahnedeki örneklerde çalış.
        if (!Application.isPlaying || !gameObject.scene.IsValid()) return;

        bool want = showDirectionArrow && directionRule != ParkingDirectionRule.Any && glow != null;
        if (!want)
        {
            if (arrowRenderer != null) arrowRenderer.gameObject.SetActive(false);
            return;
        }

        if (arrowRenderer == null)
        {
            Transform existing = transform.Find("DirectionArrow");
            if (existing != null) arrowRenderer = existing.GetComponent<SpriteRenderer>();
            if (arrowRenderer == null)
            {
                var go = new GameObject("DirectionArrow");
                go.transform.SetParent(transform, false);
                arrowRenderer = go.AddComponent<SpriteRenderer>();
            }
        }

        arrowRenderer.gameObject.SetActive(true);
        arrowRenderer.sprite = GetArrowSprite();
        arrowRenderer.sharedMaterial = glow.sharedMaterial;
        arrowRenderer.sortingLayerID = glow.sortingLayerID;
        arrowRenderer.sortingOrder = glow.sortingOrder + 1;
        arrowRenderer.color = arrowColor;
        arrowRenderer.enabled = !completed;

        float len = Mathf.Min(slotLength * 0.6f, 3f);
        float wid = Mathf.Min(slotWidth * 0.7f, len * 0.6f);
        Transform t = arrowRenderer.transform;
        t.localPosition = new Vector3(0f, glowHeight + 0.02f, 0f);
        // Ok aracın burnunun bakacağı yönü gösterir: ileri = +Z, geri geri = -Z.
        t.localRotation = Quaternion.Euler(90f, directionRule == ParkingDirectionRule.ReverseOnly ? 180f : 0f, 0f);
        arrowBaseScale = new Vector3(wid, len, 1f);
        float arrowK = IsMobile ? mobileArrowScale : 1f;
        t.localScale = new Vector3(wid * arrowK, len * arrowK, 1f);
    }

        // ------------------------------------------------------------------ GÖRÜNÜM

    private void Update()
    {
        // Doluluk yumuşak izlenir: yükselirken yavaşça, boşalırken hızlıca.
        float occTarget = completed ? 1f : occupancyTarget;
        float occRate = occTarget > occupancy ? 2.5f : 4f;
        occupancy = Mathf.MoveTowards(occupancy, occTarget, occRate * Time.deltaTime);
        settleFlash = Mathf.MoveTowards(settleFlash, 0f, Time.deltaTime / 0.25f);

        if (glow == null) return;

        Color baseColor;
        float alpha;
        if (completed)
        {
            baseColor = perfect ? perfectColor : completedColor;
            alpha = 1f;
        }
        else
        {
            float p = HoldProgress;
            baseColor = Color.Lerp(idleColor, holdColor, p);

            // Nabız: araç içeri girip yavaşladıkça (doluluk) ve sayaç doldukça hızlanır ve belirginleşir.
            // Faz biriktirilir; hız değişince nabız sıçramaz.
            float speed = pulseSpeed * (1f + 1.5f * occupancy + 1.5f * p);
            pulsePhase += speed * Time.deltaTime * Mathf.PI * 2f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
            float amount = Mathf.Min(0.5f, pulseAmount * (1f + 0.8f * occupancy) * (IsMobile ? mobilePulseScale : 1f));
            alpha = 1f - amount + amount * pulse;

            // Oturma anında kısa beyaz parlama.
            baseColor = Color.Lerp(baseColor, Color.white, settleFlash * 0.7f);
        }

        baseColor.a = alpha;
        glow.color = baseColor;

        if (arrowRenderer != null)
        {
            arrowRenderer.enabled = !completed;
            float arrowScaleK = IsMobile ? mobileArrowScale : 1f;
            arrowRenderer.transform.localScale = new Vector3(arrowBaseScale.x * arrowScaleK, arrowBaseScale.y * arrowScaleK, 1f);
            // Uyarı sırasında ok kırmızıya doğru yanıp söner.
            arrowRenderer.color = Time.unscaledTime < warningUntil
                ? Color.Lerp(arrowColor, new Color(1f, 0.15f, 0.1f, 1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f))
                : arrowColor;
        }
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
