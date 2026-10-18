using UnityEngine;

/// <summary>
/// 3. kişi takip kamerası (varsayılan oyun kamerası).
///
/// - Konum, hedefi küçük bir gecikmeyle (üstel yumuşatma) izler.
/// - Yön (yaw) hedefin yönüne gecikmeli uyum sağlar: araç döndüğünde kamera hemen değil, biraz sonra arkasına geçer.
///   Böylece dönüşün hissi korunur ve el freniyle savrulmada kamera aniden fırlamaz.
/// - Geri giderken kamera aracın arkasında kalır (araç yönüne bağlıdır, hız yönüne değil), yani 180° çevrilme olmaz.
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

    [Header("Yumuşatma")]
    [Tooltip("Konum takibinin zaman sabiti (sn). 0 = sert takip. Büyük değer = kamera geride kalır.")]
    [Min(0f)] [SerializeField] private float positionLag = 0.08f;

    [Tooltip("Aracın yönüne uyum hızı (1/sn). Küçük değer = daha gecikmeli ve daha yumuşak dönüş. Zaman sabiti = 1 / değer.")]
    [Min(0.1f)] [SerializeField] private float rotationFollowSpeed = 3.5f;

    private Vector3 smoothedPosition;
    private float smoothedYaw;
    private bool hasState;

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

        float yawK = 1f - Mathf.Exp(-rotationFollowSpeed * dt);
        smoothedYaw = Mathf.LerpAngle(smoothedYaw, target.eulerAngles.y, yawK);

        Apply();
    }

    private void Apply()
    {
        Quaternion yawRotation = Quaternion.Euler(0f, smoothedYaw, 0f);
        Vector3 cameraPosition = smoothedPosition + yawRotation * new Vector3(0f, height, -distance);
        Vector3 focusPoint = smoothedPosition + yawRotation * new Vector3(0f, lookHeight, lookAhead);

        Vector3 toFocus = focusPoint - cameraPosition;
        transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(toFocus, Vector3.up));
    }
}
