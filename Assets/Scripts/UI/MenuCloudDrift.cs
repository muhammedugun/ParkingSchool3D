using UnityEngine;

/// <summary>Çocuk nesneleri (bulutlar) +x yönünde yavaşça sürükler; sınıra varınca diğer uçtan geri sarar. Zaman unscaled.</summary>
[DisallowMultipleComponent]
public class MenuCloudDrift : MonoBehaviour
{
    [SerializeField] private float speed = 1.2f;
    [SerializeField] private float wrapHalfWidth = 220f;

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform c = transform.GetChild(i);
            // Büyük/uzak bulutlar biraz daha hızlı görünür; yükseklik oranıyla hafif çeşitlilik.
            float k = 0.6f + (c.localScale.x % 7f) * 0.08f;
            Vector3 p = c.localPosition;
            p.x += speed * k * dt;
            if (p.x > wrapHalfWidth) p.x = -wrapHalfWidth;
            c.localPosition = p;
        }
    }
}
