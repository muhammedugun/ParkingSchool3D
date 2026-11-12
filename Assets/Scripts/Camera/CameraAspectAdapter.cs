using UnityEngine;

/// <summary>
/// Kamerayı ekran oranına uyarlar (16:9, 19.5:9, 4:3 ve arası). Oyun kamerasının bulunduğu objeye eklenir.
///
/// Unity'de FOV dikeydir; oran değişince yatay görüş de değişir. Bu yüzden:
/// - Dar ekranda (4:3, tablet): yatay görüşün büyük kısmı korunur (dikey FOV artar), kamera biraz uzaklaşıp yükselir.
///   Böylece araç ve park yeri yanlardan kesilmez.
/// - Geniş ekranda (19.5:9, 20:9, 21:9): yatay FOV sınırlanır (dikey FOV hafif düşer). Kenarlarda gerilme ve balıkgözü etkisi olmaz.
/// - Referans oran (16:9) hiçbir şeyi değiştirmez: tüm çarpanlar 1'dir.
///
/// FollowCamera ve TopDownCamera bu bileşeni kendi objelerinden bulur; yoksa eski davranış aynen sürer.
/// Değerler oran değiştiğinde (yatay çevirme, pencere boyutu) otomatik yeniden hesaplanır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public class CameraAspectAdapter : MonoBehaviour
{
    [Header("Referans")]
    [Tooltip("Kamera ayarlarının tasarlandığı en-boy oranı. Bu oranda tüm çarpanlar 1'dir.")]
    [Min(1f)] [SerializeField] private float referenceAspect = 16f / 9f;

    [Header("Dar ekran (referanstan dar: 4:3, tablet)")]
    [Tooltip("Yatay görüşün ne kadarının korunacağı. 0 = dikey FOV sabit (yanlar kırpılır), 1 = yatay FOV tam korunur (dikey FOV çok artar, perspektif bozulur).")]
    [Range(0f, 1f)] [SerializeField] private float narrowFovKeep = 0.7f;

    [Tooltip("3. kişi kamerasında dar ekranda mesafe ve yüksekliğe eklenen oran. 4:3'te çarpan = 1 + 0.333 x bu değer.")]
    [Range(0f, 2f)] [SerializeField] private float narrowFollowBoost = 0.6f;

    [Tooltip("Kuş bakışı kamerada dar ekranda yatay alanın ne kadarının korunacağı (yükseklik artar). 0 = değişmez, 1 = yatay alan tam korunur.")]
    [Range(0f, 1f)] [SerializeField] private float narrowTopDownKeep = 0.6f;

    [Tooltip("Mesafe/yükseklik çarpanı için üst sınır (yanlışlıkla dikey ekranda kamera çok uzaklaşmasın).")]
    [Range(1f, 2f)] [SerializeField] private float maxScale = 1.5f;

    [Header("Geniş ekran (referanstan geniş: 19.5:9, 20:9, 21:9)")]
    [Tooltip("Yatay görüş açısı (FOV) üst sınırı (derece). Daha genişi kenarlarda gerilmeye yol açar; dikey FOV buna göre kısılır.")]
    [Range(80f, 130f)] [SerializeField] private float maxHorizontalFov = 100f;

    [Header("Genel sınır")]
    [Tooltip("Dikey FOV üst sınırı (derece).")]
    [Range(50f, 110f)] [SerializeField] private float maxVerticalFov = 80f;

    private Camera cam;
    private float cachedAspect = -1f;
    private float narrowTanScale = 1f;
    private float maxHalfTanH;
    private float followScale = 1f;
    private float topDownScale = 1f;
    private float aspectValue = 16f / 9f;

    /// <summary>Şu anki en-boy oranı (sınırlanmış).</summary>
    public float Aspect { get { Refresh(); return aspectValue; } }

    /// <summary>3. kişi kamerasında mesafe çarpanı (16:9 = 1).</summary>
    public float DistanceScale { get { Refresh(); return followScale; } }

    /// <summary>3. kişi kamerasında yükseklik çarpanı (16:9 = 1).</summary>
    public float HeightScale { get { Refresh(); return followScale; } }

    /// <summary>Kuş bakışı kamerada yükseklik çarpanı (16:9 = 1).</summary>
    public float TopDownHeightScale { get { Refresh(); return topDownScale; } }

    /// <summary>
    /// Referans orana göre verilen dikey FOV'u (derece) bu ekran oranına uyarlar.
    /// Hız/darbe gibi ek FOV değerleri eklendikten sonra çağrılır, böylece yatay sınır onlar için de geçerli olur.
    /// </summary>
    public float AdaptFov(float referenceVerticalFov)
    {
        Refresh();
        float tanV = Mathf.Tan(referenceVerticalFov * 0.5f * Mathf.Deg2Rad) * narrowTanScale;
        tanV = Mathf.Min(tanV, maxHalfTanH / aspectValue);                                   // yatay FOV sınırı
        tanV = Mathf.Min(tanV, Mathf.Tan(maxVerticalFov * 0.5f * Mathf.Deg2Rad));            // dikey FOV sınırı
        return 2f * Mathf.Atan(tanV) * Mathf.Rad2Deg;
    }

    private void Awake()
    {
        cam = GetComponent<Camera>();
        Refresh(true);
    }

    private void OnEnable()
    {
        if (cam == null) cam = GetComponent<Camera>();
        Refresh(true);
    }

    private void OnValidate()
    {
        cachedAspect = -1f; // Inspector'da değer değişince yeniden hesapla.
    }

    private void Refresh(bool force = false)
    {
        if (cam == null) cam = GetComponent<Camera>();
        float aspect = cam != null ? cam.aspect : referenceAspect;
        aspect = Mathf.Clamp(aspect, 0.5f, 3.5f);
        if (!force && Mathf.Abs(aspect - cachedAspect) < 0.001f) return;

        cachedAspect = aspect;
        aspectValue = aspect;
        maxHalfTanH = Mathf.Tan(maxHorizontalFov * 0.5f * Mathf.Deg2Rad);

        if (aspect < referenceAspect)
        {
            float ratio = referenceAspect / aspect;                 // 4:3 -> 1.333
            narrowTanScale = Mathf.Lerp(1f, ratio, narrowFovKeep);
            followScale = Mathf.Min(maxScale, 1f + (ratio - 1f) * narrowFollowBoost);
            topDownScale = Mathf.Min(maxScale, Mathf.Lerp(1f, ratio, narrowTopDownKeep));
        }
        else
        {
            narrowTanScale = 1f;
            followScale = 1f;
            topDownScale = 1f;
        }
    }

    [ContextMenu("Log profile")]
    private void LogProfile()
    {
        Refresh(true);
        float hFov = 2f * Mathf.Atan(Mathf.Tan(AdaptFov(60f) * 0.5f * Mathf.Deg2Rad) * aspectValue) * Mathf.Rad2Deg;
        Debug.Log($"[CameraAspectAdapter] aspect={aspectValue:F3} fov(60)->{AdaptFov(60f):F1} yatayFov={hFov:F1} mesafe/yükseklik x{followScale:F2} kuşBakışı x{topDownScale:F2}", this);
    }
}
