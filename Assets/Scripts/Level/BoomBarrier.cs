using System.Collections.Generic;
using UnityEngine;

/// <summary>Bariyer kolunun anlık durumu.</summary>
public enum BoomBarrierState
{
    /// <summary>Kol yatay, yol kapalı.</summary>
    Closed = 0,

    /// <summary>Araç sensör bölgesinde; yeterince beklerse kol kalkacak.</summary>
    Sensing = 1,

    /// <summary>Kol yukarı kalkıyor.</summary>
    Opening = 2,

    /// <summary>Kol dikey, yol açık.</summary>
    Open = 3,

    /// <summary>Kol aşağı iniyor.</summary>
    Closing = 4
}

/// <summary>
/// Açılıp kapanan bariyer (D3): otopark girişlerindeki gibi, yatay duran kol sensörlü açılır.
///
/// Yapı (prefab): kök = taban ortası, uzun eksen X. Post = gövde (solda), Pivot = kolun menteşesi, Pivot/Arm = kol (collider ve kırmızı-beyaz
/// segmentler), Indicator = gövdenin üstündeki ışık. Kökte, geçidin iki yanını kaplayan bir tetikleyici bölge (sensör) bulunur.
///
/// Kural: araç sensör bölgesine girince sayaç işler. Araç bölgede senseTime saniye kalırsa (yavaşlamak ya da durmak gerekir) kol menteşesinden yukarı kalkar.
/// Araç bölgede kaldığı sürece kol açık kalır; son araç bölgeyi terk ettikten closeDelay saniye sonra kol iner.
/// Hızla gelen araç, kol kalkmadan çubuğa çarpar: normal çarpma cezası sayılır. Bekleyen araç için bariyer her zaman açılır, seviye çözülebilir kalır.
///
/// MovingBarrier'dan farkı: zamana bağlı değil, araca bağlıdır (oyuncu ritmi değil, sabrı sınanır). OneWayGate'ten farkı: yön gözetmez.
/// Işık: kapalı = kırmızı, sayıyor = yanıp sönen sarı, açılıyor = sarı, açık = yeşil, kapanıyor = yanıp sönen kırmızı.
/// </summary>
[DisallowMultipleComponent]
public class BoomBarrier : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Parçalar (prefab tarafından atanır)")]
    [Tooltip("Kolun menteşesi. Z ekseninde döner; kol yerel +X yönünde uzanır.")]
    [SerializeField] private Transform pivot;

    [Tooltip("Kolun collider'ı. Kol dikeye yakınken kapatılır.")]
    [SerializeField] private BoxCollider armCollider;

    [Tooltip("Gövdenin üstündeki durum ışığı.")]
    [SerializeField] private Renderer indicator;

    [Header("Davranış")]
    [Tooltip("Kolun tam açık olduğu açı (derece).")]
    [Range(45f, 90f)] [SerializeField] private float raiseAngle = 85f;

    [Tooltip("Kolun kalkması ya da inmesi için geçen süre (sn).")]
    [Min(0.05f)] [SerializeField] private float moveTime = 0.6f;

    [Tooltip("Aracın sensör bölgesinde kalması gereken süre (sn). Bu süreden sonra kol kalkmaya başlar.")]
    [Min(0f)] [SerializeField] private float senseTime = 0.8f;

    [Tooltip("Son araç bölgeyi terk ettikten sonra kolun inmeye başlama süresi (sn).")]
    [Min(0f)] [SerializeField] private float closeDelay = 1.0f;

    [Header("Gösterge ışığı")]
    [SerializeField] private Color closedColor = new Color(1f, 0.18f, 0.12f);
    [SerializeField] private Color warnColor = new Color(1f, 0.72f, 0.1f);
    [SerializeField] private Color openColor = new Color(0.2f, 1f, 0.35f);
    [Min(0f)] [SerializeField] private float emissionIntensity = 1.6f;
    [Min(0.5f)] [SerializeField] private float blinkRate = 6f;

    private readonly HashSet<Collider> inside = new HashSet<Collider>();
    private bool open;
    private float dwell;
    private float closeTimer;
    private float lift;          // 0 = kapalı (yatay), 1 = tam açık (dikey)
    private float lastLift = -1f;
    private MaterialPropertyBlock block;

    /// <summary>Kolun kalkma oranı: 0 = yatay (kapalı), 1 = dikey (açık).</summary>
    public float Lift01 { get { return lift; } }

    /// <summary>Kol yolu fiilen kapatıyor mu? (çarpışma mümkün)</summary>
    public bool IsBlocking { get { return lift < 0.6f; } }

    public float SenseTime { get { return senseTime; } }

    public BoomBarrierState State
    {
        get
        {
            if (open) return lift >= 0.999f ? BoomBarrierState.Open : BoomBarrierState.Opening;
            if (lift > 0.001f) return BoomBarrierState.Closing;
            return dwell > 0.001f ? BoomBarrierState.Sensing : BoomBarrierState.Closed;
        }
    }

    /// <summary>Seviye kurucu algılama süresini ayarlar.</summary>
    public void SetSenseTime(float seconds)
    {
        senseTime = Mathf.Max(0f, seconds);
    }

    private void Awake()
    {
        lift = 0f;
        ApplyArm(lift);
        ApplyIndicator();
    }

    private void Update()
    {
        Tick(Time.deltaTime);
    }

    /// <summary>Bariyer mantığını dt saniye ilerletir (Update çağırır; testler doğrudan kullanabilir).</summary>
    public void Tick(float dt)
    {
        inside.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);

        bool present = inside.Count > 0;
        if (present)
        {
            dwell += dt;
            // Kol inerken yeni bir araç gelirse bekletmeden yeniden kalkar (aracın üstüne inmesin).
            if (!open && (dwell >= senseTime || lift > 0.05f)) open = true;
            if (open) closeTimer = closeDelay;
        }
        else
        {
            dwell = Mathf.Max(0f, dwell - dt * 2f);
            if (open)
            {
                closeTimer -= dt;
                if (closeTimer <= 0f) open = false;
            }
        }

        lift = Mathf.MoveTowards(lift, open ? 1f : 0f, dt / Mathf.Max(0.05f, moveTime));
        if (!Mathf.Approximately(lift, lastLift))
        {
            lastLift = lift;
            ApplyArm(lift);
        }
        ApplyIndicator();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<CarController>() == null) return;
        inside.Add(other);
    }

    private void OnTriggerExit(Collider other)
    {
        inside.Remove(other);
    }

    private void ApplyArm(float t)
    {
        if (pivot != null) pivot.localRotation = Quaternion.Euler(0f, 0f, raiseAngle * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t)));
        if (armCollider != null)
        {
            bool solid = t < 0.75f;
            if (armCollider.enabled != solid) armCollider.enabled = solid;
        }
    }

    private void ApplyIndicator()
    {
        if (indicator == null) return;

        Color color;
        bool lit = true;
        switch (State)
        {
            case BoomBarrierState.Sensing:
                color = warnColor;
                lit = BlinkOn();
                break;
            case BoomBarrierState.Opening:
                color = warnColor;
                break;
            case BoomBarrierState.Open:
                color = openColor;
                break;
            case BoomBarrierState.Closing:
                color = closedColor;
                lit = BlinkOn();
                break;
            default:
                color = closedColor;
                break;
        }

        if (!lit) color *= 0.15f;

        if (block == null) block = new MaterialPropertyBlock();
        indicator.GetPropertyBlock(block);
        block.SetColor(BaseColorId, color);
        block.SetColor(EmissionColorId, lit ? color * emissionIntensity : Color.black);
        indicator.SetPropertyBlock(block);
    }

    private bool BlinkOn()
    {
        return Mathf.Repeat(Time.time * blinkRate, 1f) < 0.5f;
    }
}
