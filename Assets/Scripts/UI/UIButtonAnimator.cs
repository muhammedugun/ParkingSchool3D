using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Hover / press / pop-in animation for any UI Selectable. Uses unscaled time.</summary>
[DisallowMultipleComponent]
public class UIButtonAnimator : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler,
    ISelectHandler, IDeselectHandler
{
    [SerializeField] private float hoverScale = 1.07f;
    [SerializeField] private float pressScale = 0.93f;
    [SerializeField] private float smoothing = 18f;
    [SerializeField] private bool popIn = true;
    [SerializeField] private float popInDelayPerSibling = 0.04f;
    [SerializeField] private float popInDuration = 0.28f;

    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured;
    private bool hovered, pressed, selected;
    private float popTimer;
    private float popDelay;
    private Selectable selectable;

    private void Awake()
    {
        Capture();
    }

    private void Capture()
    {
        if (baseCaptured) return;
        baseScale = transform.localScale;
        selectable = GetComponent<Selectable>();
        baseCaptured = true;
    }

    private void OnEnable()
    {
        Capture();
        hovered = pressed = selected = false;
        if (popIn)
        {
            popDelay = transform.GetSiblingIndex() * popInDelayPerSibling;
            popTimer = -popDelay;
            transform.localScale = Vector3.zero;
        }
        else
        {
            popTimer = popInDuration;
            transform.localScale = baseScale;
        }
    }

    private void OnDisable()
    {
        if (baseCaptured) transform.localScale = baseScale;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (popTimer < popInDuration)
        {
            popTimer += dt;
            float t = Mathf.Clamp01(popTimer / popInDuration);
            transform.localScale = baseScale * EaseOutBack(t);
            return;
        }

        bool usable = selectable == null || selectable.IsInteractable();
        float target = 1f;
        if (usable)
        {
            if (pressed) target = pressScale;
            else if (hovered || selected) target = hoverScale;
        }

        Vector3 goal = baseScale * target;
        transform.localScale = Vector3.Lerp(transform.localScale, goal, 1f - Mathf.Exp(-smoothing * dt));
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; }
    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
    public void OnPointerDown(PointerEventData e) { pressed = true; }
    public void OnPointerUp(PointerEventData e) { pressed = false; }
    public void OnSelect(BaseEventData e) { selected = true; }
    public void OnDeselect(BaseEventData e) { selected = false; }
}
