using UnityEngine;

/// <summary>Hareketli bariyerin anlık durumu.</summary>
public enum MovingBarrierState
{
    /// <summary>Çubuk tam uzamış, yol kapalı.</summary>
    Closed = 0,

    /// <summary>Çubuk gövdeye doğru kısalıyor (yol açılıyor).</summary>
    Opening = 1,

    /// <summary>Çubuk tamamen çekilmiş, yol açık.</summary>
    Open = 2,

    /// <summary>Çubuk uzuyor (yol kapanıyor).</summary>
    Closing = 3
}

/// <summary>
/// Hareketli bariyer (Level 7): sabit bir gövdeden çıkan kırmızı-beyaz çubuk belirli aralıklarla uzayıp kısalır.
/// Oyuncunun doğru anda geçmesi gerekir.
///
/// Yapı (prefab): kök = taban ortası, uzun eksen X. Post = sabit gövde (solda), Arm = hareketli çubuğun collider'ı,
/// Seg_0..Seg_N = çubuğun küçük kırmızı/beyaz segmentleri (soldan sağa), Indicator = gövdenin üstündeki ışık.
///
/// Hareket yöntemi: çubuk ölçeklenerek değil, segmentler sırayla gövdeden çıkarak uzar. Yalnızca uçtaki segment
/// kısmen görünür; böylece şeritler gerilmez. Arm collider'ı çubuğun o anki uzunluğuna uyar, tamamen çekilince kapanır.
///
/// Zamanlama döngüsü: [closedHold: kapalı bekle] > [moveTime: açıl] > [openHold: açık bekle] > [moveTime: kapan].
/// Döngü, bariyer oluştuğu andan itibaren kendi sayacıyla (Time.deltaTime) ilerler; böylece seviye her başladığında
/// aynı sırayla başlar ve oyuncu ritmi öğrenebilir. startOffset ile döngünün başlangıç noktası kaydırılır
/// (örn. startOffset = closedHold ise bariyer hemen açılmaya başlar).
///
/// Gösterge ışığı: kapalı = kırmızı, kapanıyor = yanıp sönen kırmızı, açılıyor = sarı, açık = yeşil,
/// kapanmadan warnTime saniye önce = yanıp sönen sarı.
///
/// Level Spec / seviye kurucu parametreleri Configure(...) ile geçirebilir.
/// </summary>
[DisallowMultipleComponent]
public class MovingBarrier : MonoBehaviour
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Parçalar (prefab tarafından atanır)")]
    [Tooltip("Çubuğun segmentleri, gövdeden uca doğru sırayla.")]
    [SerializeField] private Transform[] segments;

    [Tooltip("Çubuğun collider'ı. Çubuğun o anki uzunluğuna göre boyutlanır.")]
    [SerializeField] private BoxCollider armCollider;

    [Tooltip("Gövdenin üstündeki durum ışığı.")]
    [SerializeField] private Renderer indicator;

    [Header("Geometri (yerel uzay, metre)")]
    [Tooltip("Çubuğun gövdeden çıktığı X konumu.")]
    [SerializeField] private float armStartX = -1.1f;

    [Tooltip("Çubuğun tam uzamış boyu.")]
    [Min(0.1f)] [SerializeField] private float fullLength = 2.6f;

    [SerializeField] private float armY = 0.72f;
    [SerializeField] private float armHeight = 0.28f;
    [SerializeField] private float armThickness = 0.1f;

    [Header("Zamanlama (saniye)")]
    [Tooltip("Çubuk tam uzamış halde (yol kapalı) bekleme süresi.")]
    [Min(0f)] [SerializeField] private float closedHold = 2f;

    [Tooltip("Çubuk tamamen çekilmiş halde (yol açık) bekleme süresi.")]
    [Min(0f)] [SerializeField] private float openHold = 2f;

    [Tooltip("Çubuğun uzaması ya da kısalması için geçen süre.")]
    [Min(0.05f)] [SerializeField] private float moveTime = 0.8f;

    [Tooltip("Döngünün başlangıç noktası (sn). 0 = kapalı bekleme başlangıcı.")]
    [SerializeField] private float startOffset;

    [Tooltip("Açık bekleme bitmeden bu kadar saniye önce ışık sarı yanıp söner.")]
    [Min(0f)] [SerializeField] private float warnTime = 0.6f;

    [Header("Gösterge ışığı")]
    [SerializeField] private Color closedColor = new Color(1f, 0.18f, 0.12f);
    [SerializeField] private Color warnColor = new Color(1f, 0.72f, 0.1f);
    [SerializeField] private Color openColor = new Color(0.2f, 1f, 0.35f);
    [Min(0f)] [SerializeField] private float emissionIntensity = 1.6f;
    [Min(0.5f)] [SerializeField] private float blinkRate = 6f;

    private float timer;
    private float lastExtension = -1f;
    private MaterialPropertyBlock block;
    private BlobShadow blobShadow;
    private bool postRangeReady;
    private float postMinX;
    private float postMaxX;


    /// <summary>Çubuğun uzama oranı: 0 = tamamen çekilmiş (açık), 1 = tam uzamış (kapalı).</summary>
    public float Extension01 { get; private set; } = 1f;

    public MovingBarrierState State { get; private set; } = MovingBarrierState.Closed;

    /// <summary>Çubuk yolu fiilen kapatıyor mu? (çarpışma mümkün)</summary>
    public bool IsBlocking => Extension01 > 0.05f;

    /// <summary>Bir tam döngünün süresi (sn).</summary>
    public float CycleLength => closedHold + openHold + 2f * moveTime;

    /// <summary>Seviye kurucu ya da editör aracı zamanlamayı ayarlar.</summary>
    public void Configure(float newClosedHold, float newOpenHold, float newMoveTime, float newStartOffset)
    {
        closedHold = Mathf.Max(0f, newClosedHold);
        openHold = Mathf.Max(0f, newOpenHold);
        moveTime = Mathf.Max(0.05f, newMoveTime);
        startOffset = newStartOffset;
        ResetCycle();
    }

    /// <summary>Döngüyü başa (startOffset noktasına) alır.</summary>
    public void ResetCycle()
    {
        timer = startOffset;
        lastExtension = -1f;
        Refresh();
    }

    /// <summary>
    /// Döngünün verilen anındaki görünümü uygular (editörde ve test için). Çalışma sayacını değiştirmez.
    /// </summary>
    public void PreviewAt(float time)
    {
        lastExtension = -1f;
        Evaluate(time, out float extension, out MovingBarrierState state, out bool warning);
        Apply(extension, state, warning);
    }

    private void Awake()
    {
        timer = startOffset;
        Refresh();
    }

    private void Update()
    {
        timer += Time.deltaTime;
        Refresh();
    }

    private void Refresh()
    {
        Evaluate(timer, out float extension, out MovingBarrierState state, out bool warning);
        Apply(extension, state, warning);
    }

    private void Evaluate(float time, out float extension, out MovingBarrierState state, out bool warning)
    {
        warning = false;
        float t = Mathf.Repeat(time, Mathf.Max(0.01f, CycleLength));

        if (t < closedHold)
        {
            extension = 1f;
            state = MovingBarrierState.Closed;
            return;
        }

        t -= closedHold;
        if (t < moveTime)
        {
            extension = 1f - Mathf.SmoothStep(0f, 1f, t / moveTime);
            state = MovingBarrierState.Opening;
            return;
        }

        t -= moveTime;
        if (t < openHold)
        {
            extension = 0f;
            state = MovingBarrierState.Open;
            warning = openHold - t <= warnTime;
            return;
        }

        t -= openHold;
        extension = Mathf.SmoothStep(0f, 1f, t / moveTime);
        state = MovingBarrierState.Closing;
    }

    private void Apply(float extension, MovingBarrierState state, bool warning)
    {
        Extension01 = extension;
        State = state;

        if (!Mathf.Approximately(extension, lastExtension))
        {
            lastExtension = extension;
            ApplyArm(extension);
        }

        ApplyIndicator(state, warning);
    }

    private void ApplyArm(float extension)
    {
        float length = Mathf.Clamp01(extension) * fullLength;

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

        UpdateShadow(length);
    }

    /// <summary>Kök gölgesini gövde + çubuğun o anki uzunluğuna göre günceller (gölge çubukla birlikte uzar/kısalır).</summary>
    private void UpdateShadow(float length)
    {
        if (blobShadow == null) blobShadow = GetComponent<BlobShadow>();
        if (blobShadow == null) return;

        if (!postRangeReady && !TryGetPostRange()) return;

        float minX = postMinX;
        float maxX = postMaxX;
        if (length > 0.001f)
        {
            minX = Mathf.Min(minX, armStartX);
            maxX = Mathf.Max(maxX, armStartX + length);
        }

        blobShadow.SetLocalXRange(minX, maxX);
    }

    private bool TryGetPostRange()
    {
        Transform post = transform.Find("Post");
        if (post == null) return false;

        MeshFilter filter = post.GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return false;

        Bounds b = filter.sharedMesh.bounds;
        postMinX = float.MaxValue;
        postMaxX = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
            float x = transform.InverseTransformPoint(post.TransformPoint(corner)).x;
            postMinX = Mathf.Min(postMinX, x);
            postMaxX = Mathf.Max(postMaxX, x);
        }

        postRangeReady = true;
        return true;
    }

    private void ApplyIndicator(MovingBarrierState state, bool warning)
    {
        if (indicator == null) return;

        Color color;
        bool lit = true;
        switch (state)
        {
            case MovingBarrierState.Closed:
                color = closedColor;
                break;
            case MovingBarrierState.Closing:
                color = closedColor;
                lit = BlinkOn();
                break;
            case MovingBarrierState.Opening:
                color = warnColor;
                break;
            default:
                color = warning ? warnColor : openColor;
                if (warning) lit = BlinkOn();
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
