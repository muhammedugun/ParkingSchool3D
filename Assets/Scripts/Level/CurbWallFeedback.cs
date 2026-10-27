using UnityEngine;

/// <summary>
/// Kaldırım collider'ına (görünmez duvar) oyuncu aracı çarptığında / sürtündüğünde saydam bir duvarı kısa süre gösterir.
/// Duvar görseli (glow) kapalı bir MeshRenderer'dır; temas sırasında açılır, temas bitince yumuşakça kaybolur.
/// Alfa MaterialPropertyBlock ile değiştirilir, materyal kopyası oluşmaz.
/// </summary>
[DisallowMultipleComponent]
public class CurbWallFeedback : MonoBehaviour
{
    [Tooltip("Duvar görseli (collider'ı olmayan, saydam materyalli küp).")]
    [SerializeField] private Renderer glow;

    [SerializeField] private Color color = new Color(0.25f, 0.85f, 1f, 1f);
    [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.45f;
    [Tooltip("Son temastan sonra duvarın tam görünür kalma süresi (sn).")]
    [SerializeField] private float holdTime = 0.25f;
    [SerializeField] private float fadeInTime = 0.08f;
    [SerializeField] private float fadeOutTime = 0.45f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock block;
    private float timeSinceHit = 999f;
    private float alpha;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        if (glow != null) glow.enabled = false;
    }

    private void OnCollisionEnter(Collision collision) { Hit(collision); }
    private void OnCollisionStay(Collision collision) { Hit(collision); }

    private void Hit(Collision collision)
    {
        if (glow == null) return;
        if (collision.collider.GetComponentInParent<CarCollisionTracker>() == null) return;

        timeSinceHit = 0f;
        if (!glow.enabled) glow.enabled = true;
    }

    private void Update()
    {
        if (glow == null || !glow.enabled) return;

        timeSinceHit += Time.deltaTime;
        float target = timeSinceHit < holdTime ? maxAlpha : 0f;
        float duration = target > alpha ? fadeInTime : fadeOutTime;
        alpha = Mathf.MoveTowards(alpha, target, maxAlpha * Time.deltaTime / Mathf.Max(0.01f, duration));

        if (alpha <= 0.001f && target <= 0f)
        {
            alpha = 0f;
            glow.enabled = false;
            return;
        }

        block.SetColor(BaseColorId, new Color(color.r, color.g, color.b, alpha));
        glow.SetPropertyBlock(block);
    }
}
