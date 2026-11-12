using UnityEngine;

/// <summary>
/// Kuş bakışı kamera. Hedefin yukarısından, aşağı doğru eğik bakar.
///
/// - Varsayılanda kamera aracın baktığı yöne bakar (followTargetHeading = true): araç hep ekranda yukarı bakar.
///   Kapatılırsa dünya yönü sabit kalır (fixedYaw), park alanı ekranda sabit durur.
/// - Konum, hedefi küçük bir gecikmeyle (üstel yumuşatma) izler. Kare hızından bağımsızdır.
/// - Hedef FollowCamera ile aynıdır; geçişi <see cref="CameraModeSwitcher"/> yönetir.
/// </summary>
[DisallowMultipleComponent]
public class TopDownCamera : MonoBehaviour
{
    [Header("Hedef")]
    [SerializeField] private Transform target;

    [Header("Konum")]
    [Tooltip("Hedefin ne kadar yukarısında (m).")]
    [Min(2f)] [SerializeField] private float height = 16f;

    [Tooltip("Eğim açısı (derece). 90 = tam yukarıdan, küçüldükçe daha yatık bakar.")]
    [Range(45f, 90f)] [SerializeField] private float pitch = 75f;

    [Tooltip("Sabit dünya yönü: kameranın yaw açısı (derece). rotateWithTarget kapalıyken kullanılır.")]
    [SerializeField] private float fixedYaw = 0f;

    [Header("Yön")]
    [Tooltip("Açıksa kamera aracın yönüne gecikmeli uyum sağlar. Kapalıysa dünya yönü sabit kalır.")]
    [SerializeField] private bool followTargetHeading = true;

    [Tooltip("rotateWithTarget açıkken yön uyum hızı (1/sn).")]
    [Min(0.1f)] [SerializeField] private float rotationFollowSpeed = 3.5f;

    [Header("Yumuşatma")]
    [Tooltip("Konum takibinin zaman sabiti (sn). 0 = sert takip.")]
    [Min(0f)] [SerializeField] private float positionLag = 0.1f;

    private Vector3 smoothedPosition;
    private float smoothedYaw;
    private bool hasState;

    [Header("Hız hissi")]
    [Tooltip("Bu hızda (km/s) hız etkisi tam güce ulaşır.")]
    [Min(1f)] [SerializeField] private float speedEffectMaxKmh = 60f;

    [Tooltip("Tam hızda kameranın ne kadar daha yükseğe çıkacağı (m). Kamera uzaklaşır, daha geniş alan görünür.")]
    [Min(0f)] [SerializeField] private float extraHeight = 3f;

    [Tooltip("Hız etkisinin artış/azalış hızı (1/sn). Küçük değer = daha yumuşak.")]
    [Min(0.1f)] [SerializeField] private float speedEffectSmoothing = 2.5f;

    private Vector3 lastTargetPosition;
    private float speedMs;
    private CameraAspectAdapter aspectAdapter;
    private bool adapterSearched;
    private float speedBlend;

    [Header("Park nefesi")]
    [Tooltip("Park tamamlanıp motor kapanınca kameranın hafifçe alçalıp yaklaşması: yükseklikten düşülen en fazla mesafe (m). 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float parkBreathHeight = 0.9f;

    [Tooltip("Nefes eğrisinin süreleri (zoom-in, bekleme, bırakma).")]
    [SerializeField] private ParkBreath parkBreath = new ParkBreath();

    [Header("Başarısızlık yakınlaşması (çarpma yüzünden kaybedince)")]
    [Tooltip("Tam yakınlaşmada kameranın alçaldığı mesafe (m). 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float failZoomHeight = 5.5f;

    private float failZoomRaw;
    private float failZoomTarget;
    private float failZoomRate = 2f;

    /// <summary>Çarpma yüzünden başarısızlıkta araca yakınlaşır (smoothstep). Seviye yeniden başlayana kadar yakın kalır. Kamera aktif değilse hiçbir şey yapmaz.</summary>
    public void PlayFailZoom(float seconds)
    {
        if (!isActiveAndEnabled) return;
        failZoomRate = 1f / Mathf.Max(0.05f, seconds);
        failZoomTarget = 1f;
    }

    /// <summary>Yakınlaşmayı hemen keser ve normal yüksekliğe döndürür.</summary>
    public void CancelFailZoom()
    {
        failZoomTarget = 0f;
        failZoomRaw = 0f;
    }


    public Transform Target => target;

    /// <summary>Park sonrası "nefes verme" hareketini başlatır: kamera yavaşça alçalıp yaklaşır, sonra normale döner. Kamera aktif değilse hiçbir şey yapmaz.</summary>
    public void PlayParkBreath()
    {
        if (!isActiveAndEnabled || parkBreathHeight <= 0f) return;
        parkBreath.Play();
    }

    /// <summary>Nefes hareketini hemen keser (seviye yeniden başlarken).</summary>
    public void CancelParkBreath()
    {
        parkBreath.Cancel();
    }

    /// <summary>Hedefi değiştirir. snap = true ise kamera hemen yeni konumuna geçer.</summary>
    public void SetTarget(Transform newTarget, bool snap = true)
    {
        target = newTarget;
        hasState = false;
        if (snap) Snap();
    }

    /// <summary>Gecikmeyi atlayıp kamerayı anında hedefin üstüne yerleştirir.</summary>
public void Snap()
    {
        if (target == null) return;
        smoothedPosition = target.position;
        smoothedYaw = followTargetHeading ? target.eulerAngles.y : fixedYaw;
        lastTargetPosition = target.position;
        speedMs = 0f;
        speedBlend = 0f;
        parkBreath.Cancel();
        CancelFailZoom();
        hasState = true;
        Apply();
    }

    private void OnEnable()
    {
        if (target != null) Snap();
    }

    private void LateUpdate()
    {
        if (target == null) return;
        if (!hasState) { Snap(); return; }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Nefes gerçek zamanlıdır (kutlamanın ağır çekiminde de aynı sürede akar); duraklatılınca (dt = 0) yukarıda zaten çıkılır.
        parkBreath.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
        failZoomRaw = Mathf.MoveTowards(failZoomRaw, failZoomTarget, Mathf.Min(Time.unscaledDeltaTime, 0.1f) * failZoomRate);

        float posK = positionLag > 0.0001f ? 1f - Mathf.Exp(-dt / positionLag) : 1f;
        smoothedPosition = Vector3.Lerp(smoothedPosition, target.position, posK);

        // Hız hissi: araç hızlandıkça kamera yükselir.
        Vector3 delta = target.position - lastTargetPosition;
        lastTargetPosition = target.position;
        delta.y = 0f;
        speedMs = Mathf.Lerp(speedMs, delta.magnitude / dt, 1f - Mathf.Exp(-10f * dt));
        float wantedBlend = Mathf.Clamp01(speedMs * 3.6f / speedEffectMaxKmh);
        speedBlend = Mathf.Lerp(speedBlend, wantedBlend, 1f - Mathf.Exp(-speedEffectSmoothing * dt));

        if (followTargetHeading)
        {
            float yawK = 1f - Mathf.Exp(-rotationFollowSpeed * dt);
            smoothedYaw = Mathf.LerpAngle(smoothedYaw, target.eulerAngles.y, yawK);
        }
        else
        {
            smoothedYaw = fixedYaw;
        }

        Apply();
    }

    private void Apply()
    {
        Quaternion rotation = Quaternion.Euler(pitch, smoothedYaw, 0f);
        // Kamera, hedef noktadan "geriye" (bakış yönünün tersine) height uzaklıkta durur.
        float fz = failZoomRaw * failZoomRaw * (3f - 2f * failZoomRaw);
        if (!adapterSearched) { aspectAdapter = GetComponent<CameraAspectAdapter>(); adapterSearched = true; }
        float heightScale = aspectAdapter != null ? aspectAdapter.TopDownHeightScale : 1f; // Dar ekranda yatay alan korunsun.
        float currentHeight = (height + extraHeight * speedBlend) * heightScale - parkBreathHeight * parkBreath.Amount - failZoomHeight * fz;
        Vector3 cameraPosition = smoothedPosition - rotation * Vector3.forward * (currentHeight / Mathf.Sin(pitch * Mathf.Deg2Rad));
        transform.SetPositionAndRotation(cameraPosition, rotation);
    }
}
