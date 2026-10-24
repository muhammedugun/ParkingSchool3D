using UnityEngine;

/// <summary>
/// 3. kişi takip kamerası (varsayılan oyun kamerası).
///
/// - Konum, hedefi küçük bir gecikmeyle (üstel yumuşatma) izler.
/// - Yön (yaw) hedefin yönüne gecikmeli uyum sağlar: araç döndüğünde kamera hemen değil, biraz sonra arkasına geçer.
///   Böylece dönüşün hissi korunur ve el freniyle savrulmada kamera aniden fırlamaz.
/// - Araç geri giderken kamera yumuşakça 180° dönüp aracın önüne geçer ve geriye (gidilen yöne) bakar; ileri gidince tekrar arkaya döner.
/// - Kare hızından bağımsızdır, Time.timeScale = 0 iken donar.
///
/// Hedef araç LevelManager tarafından spawn edildiğinde <see cref="SetTarget"/> ile atanır.
/// Araçta Rigidbody.interpolation = Interpolate olduğu için kamera LateUpdate'te titreşimsiz çalışır.
/// </summary>
[DisallowMultipleComponent]
public class FollowCamera : MonoBehaviour
{
    [Header("Hedef")]
    [SerializeField] private Transform target;

    [Header("Konum (aracın arkası, hedefin yerel yaw uzayında)")]
    [Tooltip("Aracın ne kadar arkasında (m).")]
    [Min(0.5f)] [SerializeField] private float distance = 4.2f;

    [Tooltip("Aracın ne kadar üstünde (m).")]
    [Min(0.5f)] [SerializeField] private float height = 3.2f;

    [Header("Bakış noktası")]
    [Tooltip("Kamera aracın bu kadar önündeki noktaya bakar (m). Araç ekranın alt kısmında durur, yol önü görünür.")]
    [Min(0f)] [SerializeField] private float lookAhead = 3f;

    [Tooltip("Bakış noktasının araç merkezinden yüksekliği (m).")]
    [SerializeField] private float lookHeight = 0.4f;

    [Tooltip("Eğimde (rampa) bakış noktasının araç eğimine göre kayma oranı. 0 = kapalı (eski davranış), 1 = tam. Düz zeminde etkisi yoktur.")]
    [Range(0f, 1f)] [SerializeField] private float slopeLookFactor = 0.6f;

    [Header("Yumuşatma")]
    [Tooltip("Konum takibinin zaman sabiti (sn). 0 = sert takip. Büyük değer = kamera geride kalır.")]
    [Min(0f)] [SerializeField] private float positionLag = 0.08f;

    [Tooltip("Aracın yönüne uyum hızı (1/sn). Küçük değer = daha gecikmeli ve daha yumuşak dönüş. Zaman sabiti = 1 / değer.")]
    [Min(0.1f)] [SerializeField] private float rotationFollowSpeed = 3.5f;

    private Vector3 smoothedPosition;
    private float smoothedYaw;
    private bool hasState;

    [Header("Geri vites")]
    [Tooltip("Aracın ileri eksenindeki hızı bu değerin (m/s) altına düşünce (geri gidiş) kamera geriye bakar.")]
    [Min(0f)] [SerializeField] private float reverseEnterSpeed = 1.5f;

    [Tooltip("Geri gidiş bu hızın (m/s) altına inince kamera tekrar normal (arkadan) görünüme döner. Titremeyi önler.")]
    [Min(0f)] [SerializeField] private float reverseExitSpeed = 0.5f;

    [Tooltip("Kameranın geri/ileri görünüm arasında dönme hızı (1/sn). Küçük değer = daha yavaş ve yumuşak.")]
    [Min(0.1f)] [SerializeField] private float reverseTurnSpeed = 4f;

    private Vector3 lastTargetPosition;
    private float forwardSpeed;
    private bool isReversing;
    private float reverseYaw;

    [Header("Hız hissi")]
    [Tooltip("Bu hızda (km/s) hız etkileri tam güce ulaşır.")]
    [Min(1f)] [SerializeField] private float speedEffectMaxKmh = 60f;

    [Tooltip("Tam hızda görüş açısına (FOV) eklenen derece.")]
    [Min(0f)] [SerializeField] private float extraFov = 9f;

    [Tooltip("Tam hızda kameranın aracın ne kadar daha arkasına çekileceği (m).")]
    [Min(0f)] [SerializeField] private float extraDistance = 1.4f;

    [Tooltip("Tam hızda bakış noktasının ne kadar daha ileriye kayacağı (m).")]
    [Min(0f)] [SerializeField] private float extraLookAhead = 1.5f;

    [Tooltip("Hız etkisinin artış/azalış hızı (1/sn). Küçük değer = daha yumuşak.")]
    [Min(0.1f)] [SerializeField] private float speedEffectSmoothing = 2.5f;

    private Camera cam;
    private float baseFov;
    private float speedBlend;
    private float smoothedSlope;



    public Transform Target => target;

    /// <summary>Hedefi değiştirir. snap = true ise kamera hemen yeni konumuna geçer (spawn / yeniden başlatma).</summary>
    public void SetTarget(Transform newTarget, bool snap = true)
    {
        target = newTarget;
        hasState = false;
        if (snap) Snap();
    }

    /// <summary>Gecikmeyi atlayıp kamerayı anında hedefin arkasına yerleştirir.</summary>
public void Snap()
    {
        if (target == null) return;
        smoothedPosition = target.position;
        smoothedYaw = target.eulerAngles.y;
        lastTargetPosition = target.position;
        forwardSpeed = 0f;
        isReversing = false;
        reverseYaw = 0f;
        speedBlend = 0f;
        smoothedSlope = Mathf.Clamp(target.forward.y, -0.5f, 0.5f);
        hasState = true;
        Apply();
    }

private void OnEnable()
    {
        if (cam == null) cam = GetComponent<Camera>();
        if (cam != null) baseFov = cam.fieldOfView;
        if (target != null) Snap();
    }

private void OnDisable()
    {
        // Kuş bakışı kameraya geçerken FOV normale dönsün.
        if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov;
        speedBlend = 0f;
    }


private void LateUpdate()
    {
        if (target == null) return;
        if (!hasState) { Snap(); return; }

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float posK = positionLag > 0.0001f ? 1f - Mathf.Exp(-dt / positionLag) : 1f;
        smoothedPosition = Vector3.Lerp(smoothedPosition, target.position, posK);

        smoothedSlope = Mathf.Lerp(smoothedSlope, Mathf.Clamp(target.forward.y, -0.5f, 0.5f), 1f - Mathf.Exp(-4f * dt));
        float yawK = 1f - Mathf.Exp(-rotationFollowSpeed * dt);
        smoothedYaw = Mathf.LerpAngle(smoothedYaw, target.eulerAngles.y, yawK);

        // Aracın ileri eksenindeki hızı (konum farkından); hafifçe filtrelenir.
        Vector3 delta = target.position - lastTargetPosition;
        lastTargetPosition = target.position;
        float rawForwardSpeed = Vector3.Dot(delta, target.forward) / dt;
        forwardSpeed = Mathf.Lerp(forwardSpeed, rawForwardSpeed, 1f - Mathf.Exp(-10f * dt));

        if (!isReversing && forwardSpeed < -reverseEnterSpeed) isReversing = true;
        else if (isReversing && forwardSpeed > -reverseExitSpeed) isReversing = false;

        float reverseK = 1f - Mathf.Exp(-reverseTurnSpeed * dt);
        reverseYaw = Mathf.Lerp(reverseYaw, isReversing ? 180f : 0f, reverseK);

        // Hız hissi: hız arttıkça kamera geri çekilir, FOV genişler, bakış ileri kayar.
        float wantedBlend = Mathf.Clamp01(Mathf.Abs(forwardSpeed) * 3.6f / speedEffectMaxKmh);
        speedBlend = Mathf.Lerp(speedBlend, wantedBlend, 1f - Mathf.Exp(-speedEffectSmoothing * dt));

        Apply();
    }

private void Apply()
    {
        float dist = distance + extraDistance * speedBlend;
        float ahead = lookAhead + extraLookAhead * speedBlend;

        Quaternion yawRotation = Quaternion.Euler(0f, smoothedYaw + reverseYaw, 0f);
        Vector3 cameraPosition = smoothedPosition + yawRotation * new Vector3(0f, height, -dist);
        Vector3 focusPoint = smoothedPosition + yawRotation * new Vector3(0f, lookHeight, ahead);
        focusPoint += Vector3.up * (smoothedSlope * ahead * slopeLookFactor * Mathf.Cos(reverseYaw * Mathf.Deg2Rad));

        Vector3 toFocus = focusPoint - cameraPosition;
        transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(toFocus, Vector3.up));

        if (cam != null && baseFov > 0f) cam.fieldOfView = baseFov + extraFov * speedBlend;
    }
}
