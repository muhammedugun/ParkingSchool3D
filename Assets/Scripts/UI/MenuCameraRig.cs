using UnityEngine;

/// <summary>
/// Ana menü kamerası (Yapılacaklar 8.2): başlangıç konumunun etrafında yavaşça süzülür ve hep aynı noktaya bakar.
/// Zaman <see cref="Time.unscaledTime"/> ile ilerler; oyun duraklasa da kamera akar.
/// </summary>
[DisallowMultipleComponent]
public class MenuCameraRig : MonoBehaviour
{
    [Tooltip("Kameranın baktığı dünya noktası.")]
    [SerializeField] private Vector3 lookAtPoint = new Vector3(3f, 1f, 2f);

    [Tooltip("Başlangıç konumundan en fazla ne kadar uzaklaşacağı (x: yan, y: yükseklik, z: ileri-geri).")]
    [SerializeField] private Vector3 swayAmplitude = new Vector3(1.4f, 0.15f, 0.8f);

    [Tooltip("Süzülme hızı (döngü/sn).")]
    [Min(0f)] [SerializeField] private float swaySpeed = 0.07f;

    private Vector3 basePosition;

    private void Awake()
    {
        basePosition = transform.position;
    }

    private void LateUpdate()
    {
        float t = Time.unscaledTime * swaySpeed * Mathf.PI * 2f;
        Vector3 offset = new Vector3(
            Mathf.Sin(t) * swayAmplitude.x,
            Mathf.Sin(t * 1.7f) * swayAmplitude.y,
            Mathf.Sin(t * 1.3f + 1f) * swayAmplitude.z);

        transform.position = basePosition + offset;
        transform.rotation = Quaternion.LookRotation(lookAtPoint - transform.position, Vector3.up);
    }
}
