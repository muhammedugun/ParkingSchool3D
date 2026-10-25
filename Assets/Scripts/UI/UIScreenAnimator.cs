using UnityEngine;

/// <summary>Fade + scale-in animation every time a menu screen/panel is enabled. Uses unscaled time.</summary>
[DisallowMultipleComponent]
public class UIScreenAnimator : MonoBehaviour
{
    [SerializeField] private float duration = 0.3f;
    [SerializeField] private float startScale = 0.92f;
    [SerializeField] private Vector2 slideOffset = new Vector2(0f, -30f);

    private CanvasGroup group;
    private RectTransform rt;
    private Vector3 baseScale = Vector3.one;
    private Vector2 basePos;
    private bool captured;
    private float timer;

    private void Capture()
    {
        if (captured) return;
        rt = transform as RectTransform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        baseScale = transform.localScale;
        if (rt != null) basePos = rt.anchoredPosition;
        captured = true;
    }

    private void Awake() { Capture(); }

    private void OnEnable()
    {
        Capture();
        timer = 0f;
        Apply(0f);
    }

    private void OnDisable()
    {
        if (!captured) return;
        group.alpha = 1f;
        transform.localScale = baseScale;
        if (rt != null) rt.anchoredPosition = basePos;
    }

    private void Update()
    {
        if (timer >= duration) return;
        timer += Time.unscaledDeltaTime;
        Apply(Mathf.Clamp01(timer / duration));
    }

    private void Apply(float t)
    {
        float e = 1f - Mathf.Pow(1f - t, 3f); // ease out cubic
        group.alpha = e;
        transform.localScale = Vector3.LerpUnclamped(baseScale * startScale, baseScale, e);
        if (rt != null) rt.anchoredPosition = Vector2.LerpUnclamped(basePos + slideOffset, basePos, e);
    }
}
