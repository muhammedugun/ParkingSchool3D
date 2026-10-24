using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tek yönlü kapı (D2): koridoru kapatan duvarların açıklığında duran, yalnızca bir yönde açılan çubuk.
///
/// Yapı: MovingBarrier prefabıyla aynı (Post = gövde, Arm = collider, Seg_N = kırmızı/beyaz segmentler, Indicator = ışık).
/// Kökte, kapının iki yanını kaplayan bir tetikleyici bölge (trigger) bulunur. Geçiş yönü yerel +Z'dir (allowedDirection = -1 ise -Z).
///
/// Kural: bölgeye ilk araç girdiği anda hangi taraftan geldiğine bakılır.
///  - İzin verilen yönden (kapının arkasından, ileri giderek) gelirse kapı açılır ve araç bölgede kaldığı sürece açık kalır.
///    Araç bölgeyi terk ettikten closeDelay saniye sonra kapı yeniden kapanır.
///  - Ters yönden gelirse çubuk kapalı kalır. Bu fiziksel bir engeldir: araç çubuğa çarparsa normal çarpma cezası sayılır.
/// Çubuk MovingBarrier gibi segmentler gövdeye çekilerek açılır, collider çubuğun o anki uzunluğuna uyar.
/// Işık: kapalı = kırmızı, açık = yeşil.
/// </summary>
[DisallowMultipleComponent]
public class OneWayGate : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Parçalar (prefab tarafından atanır)")]
    [SerializeField] private Transform[] segments;
    [SerializeField] private BoxCollider armCollider;
    [SerializeField] private Renderer indicator;

    [Header("Geometri (yerel uzay, metre; MovingBarrier ile aynı)")]
    [SerializeField] private float armStartX = -1.1f;
    [Min(0.1f)] [SerializeField] private float fullLength = 2.6f;
    [SerializeField] private float armY = 0.72f;
    [SerializeField] private float armHeight = 0.28f;
    [SerializeField] private float armThickness = 0.1f;

    [Header("Davranış")]
    [Tooltip("+1: yerel +Z yönünde giden araç geçebilir. -1: yerel -Z yönünde giden araç geçebilir.")]
    [SerializeField] private float allowedDirection = 1f;

    [Tooltip("Çubuğun açılıp kapanma süresi (sn).")]
    [Min(0.05f)] [SerializeField] private float moveTime = 0.35f;

    [Tooltip("Son araç bölgeyi terk ettikten sonra kapının kapanmaya başlama süresi (sn).")]
    [Min(0f)] [SerializeField] private float closeDelay = 0.6f;

    [Header("Gösterge ışığı")]
    [SerializeField] private Color closedColor = new Color(1f, 0.18f, 0.12f);
    [SerializeField] private Color openColor = new Color(0.2f, 1f, 0.35f);
    [Min(0f)] [SerializeField] private float emissionIntensity = 1.6f;

    private readonly HashSet<Collider> inside = new HashSet<Collider>();
    private bool admitted;
    private float closeTimer;
    private float extension = 1f;
    private float lastExtension = -1f;
    private MaterialPropertyBlock block;

    /// <summary>Çubuğun uzama oranı: 0 = tamamen çekilmiş (açık), 1 = tam uzamış (kapalı).</summary>
    public float Extension01 { get { return extension; } }

    /// <summary>Çubuk yolu fiilen kapatıyor mu? (çarpışma mümkün)</summary>
    public bool IsBlocking { get { return extension > 0.05f; } }

    /// <summary>Kapı şu an bir araca izin veriyor mu?</summary>
    public bool IsAdmitting { get { return admitted; } }

    public float AllowedDirection { get { return allowedDirection; } }

    /// <summary>Seviye kurucu geçiş yönünü ayarlar.</summary>
    public void SetAllowedDirection(float direction)
    {
        allowedDirection = direction < 0f ? -1f : 1f;
    }

    private void Awake()
    {
        extension = 1f;
        ApplyArm(extension);
        ApplyIndicator();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>Kapı mantığını dt saniye ilerletir (Update çağırır; testler doğrudan kullanabilir).</summary>
    public void Tick(float dt)
    {
        inside.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);

        if (inside.Count == 0)
        {
            if (closeTimer > 0f) closeTimer -= dt;
            else admitted = false;
        }

        float target = admitted ? 0f : 1f;
        extension = Mathf.MoveTowards(extension, target, dt / Mathf.Max(0.05f, moveTime));

        if (!Mathf.Approximately(extension, lastExtension))
        {
            lastExtension = extension;
            ApplyArm(extension);
        }
        ApplyIndicator();
    }

    private void OnTriggerEnter(Collider other)
    {
        CarController car = other.GetComponentInParent<CarController>();
        if (car == null) return;

        if (inside.Count == 0)
        {
            // Aracın kapıya göre hangi yanda olduğu: izin verilen yönde ilerleyecekse kapının gerisindedir (negatif).
            float side = Vector3.Dot(car.transform.position - transform.position, transform.forward) * (allowedDirection < 0f ? -1f : 1f);
            admitted = side < 0f;
        }
        inside.Add(other);
        closeTimer = closeDelay;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!inside.Remove(other)) return;
        if (inside.Count == 0) closeTimer = closeDelay;
    }

    private void ApplyArm(float ext)
    {
        float length = Mathf.Clamp01(ext) * fullLength;

        if (segments != null && segments.Length > 0)
        {
            float segLength = fullLength / segments.Length;
            for (int i = 0; i < segments.Length; i++)
            {
                Transform seg = segments[i];
                if (seg == null) continue;

                float from = i * segLength;
                float visible = Mathf.Clamp(length - from, 0f, segLength);
                bool show = visible > 0.001f;

                if (seg.gameObject.activeSelf != show) seg.gameObject.SetActive(show);
                if (!show) continue;

                seg.localPosition = new Vector3(armStartX + from + visible * 0.5f, armY, 0f);
                seg.localScale = new Vector3(visible, armHeight, armThickness);
            }
        }

        if (armCollider != null)
        {
            bool solid = length > 0.02f;
            if (armCollider.enabled != solid) armCollider.enabled = solid;
            if (solid)
            {
                armCollider.center = new Vector3(armStartX + length * 0.5f, armY, 0f);
                armCollider.size = new Vector3(length, armHeight, armThickness);
            }
        }
    }

    private void ApplyIndicator()
    {
        if (indicator == null) return;
        Color color = admitted ? openColor : closedColor;
        if (block == null) block = new MaterialPropertyBlock();
        indicator.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        block.SetColor(EmissionColorId, color * emissionIntensity);
        indicator.SetPropertyBlock(block);
    }
}
