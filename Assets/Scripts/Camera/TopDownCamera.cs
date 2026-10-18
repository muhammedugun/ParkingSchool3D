using UnityEngine;

/// <summary>
/// Kuş bakışı kamera. Hedefin yukarısından, aşağı doğru eğik bakar.
///
/// - Varsayılanda dünya yönü sabittir (rotateWithTarget = false): park alanı ekranda sabit durur, plan gibi okunur.
///   Açılırsa kamera aracın yönüne (gecikmeli) uyum sağlar, araç hep ekranda yukarı bakar.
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
    [SerializeField] private bool rotateWithTarget = false;

    [Tooltip("rotateWithTarget açıkken yön uyum hızı (1/sn).")]
    [Min(0.1f)] [SerializeField] private float rotationFollowSpeed = 3.5f;

    [Header("Yumuşatma")]
    [Tooltip("Konum takibinin zaman sabiti (sn). 0 = sert takip.")]
    [Min(0f)] [SerializeField] private float positionLag = 0.1f;

    private Vector3 smoothedPosition;
    private float smoothedYaw;
    private bool hasState;

    public Transform Target => target;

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
        smoothedYaw = rotateWithTarget ? target.eulerAngles.y : fixedYaw;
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

        float posK = positionLag > 0.0001f ? 1f - Mathf.Exp(-dt / positionLag) : 1f;
        smoothedPosition = Vector3.Lerp(smoothedPosition, target.position, posK);

        if (rotateWithTarget)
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
        Vector3 cameraPosition = smoothedPosition - rotation * Vector3.forward * (height / Mathf.Sin(pitch * Mathf.Deg2Rad));
        transform.SetPositionAndRotation(cameraPosition, rotation);
    }
}
