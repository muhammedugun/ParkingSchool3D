using UnityEngine;

/// <summary>Bir nesneyi rüzgârda sallanıyormuş gibi yavaşça salındırır (ağaç, bayrak, çalı). Zaman unscaled.</summary>
[DisallowMultipleComponent]
public class MenuSway : MonoBehaviour
{
    [SerializeField] private Vector3 axisAmplitudeDegrees = new Vector3(0.8f, 0f, 1.2f);
    [Min(0f)] [SerializeField] private float speed = 0.35f;
    [SerializeField] private float phaseOffset;

    private Quaternion baseRotation;

    private void Awake()
    {
        baseRotation = transform.localRotation;
        if (phaseOffset == 0f) phaseOffset = Random.value * 10f;
    }

    private void LateUpdate()
    {
        float t = Time.unscaledTime * speed * Mathf.PI * 2f + phaseOffset;
        Vector3 e = new Vector3(
            Mathf.Sin(t) * axisAmplitudeDegrees.x,
            Mathf.Sin(t * 0.8f + 1.3f) * axisAmplitudeDegrees.y,
            Mathf.Sin(t * 1.17f + 0.4f) * axisAmplitudeDegrees.z);
        transform.localRotation = baseRotation * Quaternion.Euler(e);
    }
}
