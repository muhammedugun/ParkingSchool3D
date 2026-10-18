using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Seviye sonu ekranında yıldız belirirken görünen parlama (Yapılacaklar 7.5).
/// Ekran Screen Space Overlay olduğu için dünya parçacıkları yerine arayüz görselleriyle yapılır:
/// ortada kısa bir ışıma ve çevreye saçılıp sönen ışınlar. Sprite'lar <see cref="ParticleLibrary"/> içindendir.
///
/// Kullanım: <c>UiStarSparkle.Burst(starRectTransform, color)</c>. Efekt kendi kendine biter ve silinir.
/// Gerçek zamanlıdır (Time.timeScale 0 iken de çalışır). Yıldız sırasını (layout) bozmaz.
/// </summary>
public class UiStarSparkle : MonoBehaviour
{
    private const int RayCount = 8;
    private const float Duration = 0.65f;
    private const float RayRadius = 95f;
    private const float RaySize = 34f;
    private const float GlowSize = 190f;

    private RectTransform[] rays;
    private Image[] rayImages;
    private float[] rayAngles;
    private RectTransform glow;
    private Image glowImage;
    private Color tint;
    private float age;

    public static void Burst(RectTransform star, Color color)
    {
        if (star == null || star.parent == null) return;

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || (lib.StarRaySprite == null && lib.StarGlowSprite == null)) return;

        var go = new GameObject("StarSparkle", typeof(RectTransform), typeof(LayoutElement));
        go.GetComponent<LayoutElement>().ignoreLayout = true; // Yıldız satırının düzenini bozma.

        var rt = (RectTransform)go.transform;
        rt.SetParent(star.parent, false);
        rt.SetAsLastSibling();
        rt.position = star.position;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;

        go.AddComponent<UiStarSparkle>().Build(lib, color);
    }

    private void Build(ParticleLibrary lib, Color color)
    {
        tint = color;

        if (lib.StarGlowSprite != null)
            glowImage = CreateImage("Glow", lib.StarGlowSprite, GlowSize, out glow);

        rays = new RectTransform[RayCount];
        rayImages = new Image[RayCount];
        rayAngles = new float[RayCount];
        if (lib.StarRaySprite != null)
        {
            for (int i = 0; i < RayCount; i++)
            {
                rayImages[i] = CreateImage("Ray" + i, lib.StarRaySprite, RaySize, out rays[i]);
                rayAngles[i] = (i + Random.Range(-0.25f, 0.25f)) / RayCount * Mathf.PI * 2f;
            }
        }

        Apply(0f);
    }

    private Image CreateImage(string imageName, Sprite sprite, float size, out RectTransform rt)
    {
        var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
        rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.sizeDelta = new Vector2(size, size);

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        image.preserveAspect = true;
        return image;
    }

    private void OnDisable()
    {
        // Ekran kapanırsa (yeniden başlatma, sonraki seviye) yarım kalan parlama silinir.
        Destroy(gameObject);
    }

    private void Update()
    {
        age += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(age / Duration);
        Apply(k);
        if (k >= 1f) Destroy(gameObject);
    }

    private void Apply(float k)
    {
        float easeOut = 1f - (1f - k) * (1f - k);

        if (glow != null)
        {
            glow.localScale = Vector3.one * Mathf.Lerp(0.3f, 1.2f, easeOut);
            Color c = tint;
            c.a = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.85f;
            glowImage.color = c;
        }

        for (int i = 0; i < rays.Length; i++)
        {
            if (rays[i] == null) continue;

            float angle = rayAngles[i];
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            rays[i].anchoredPosition = dir * Mathf.Lerp(20f, RayRadius, easeOut);
            rays[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, k);
            rays[i].localRotation = Quaternion.Euler(0f, 0f, k * 120f * (i % 2 == 0 ? 1f : -1f));

            Color c = Color.Lerp(tint, Color.white, 0.5f);
            c.a = 1f - k * k;
            rayImages[i].color = c;
        }
    }
}
