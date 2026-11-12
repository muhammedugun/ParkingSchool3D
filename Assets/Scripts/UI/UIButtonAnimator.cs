using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hover / press / pop-in animation for any UI Selectable. Uses unscaled time.
/// On Toggles (or when scaleChildrenInstead is set) the hover/press scaling is applied to the
/// children, each around its own pivot, while the root keeps a fixed size. The root also gets an
/// invisible full-size raycast graphic, so the whole row is clickable (label included) and the
/// click target never moves under the cursor.
/// </summary>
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
    [Tooltip("Scale the children instead of this object so the hit area stays still. Auto-enabled on Toggles.")]
    [SerializeField] private bool scaleChildrenInstead;

    private Vector3 baseScale = Vector3.one;
    private bool baseCaptured;
    private bool hovered, pressed, selected;
    private float popTimer;
    private float popDelay;
    private Selectable selectable;

    private Transform[] childTargets;
    private Vector3[] childBaseScales;

    private void Awake()
    {
        Capture();
    }

    private void Capture()
    {
        if (baseCaptured) return;
        baseScale = transform.localScale;
        selectable = GetComponent<Selectable>();
        if (selectable is Toggle) scaleChildrenInstead = true;

        if (scaleChildrenInstead)
        {
            EnsureHitArea();
            int n = transform.childCount;
            childTargets = new Transform[n];
            childBaseScales = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                childTargets[i] = transform.GetChild(i);
                childBaseScales[i] = childTargets[i].localScale;

                // Text grows from its alignment edge (left-aligned text must not grow leftwards).
                TMP_Text tmp = childTargets[i].GetComponent<TMP_Text>();
                RectTransform rt = childTargets[i] as RectTransform;
                if (tmp != null && rt != null)
                {
                    float px = 0.5f;
                    if (tmp.horizontalAlignment == HorizontalAlignmentOptions.Left) px = 0f;
                    else if (tmp.horizontalAlignment == HorizontalAlignmentOptions.Right) px = 1f;

                    // Changing the pivot shifts the rect visually; compensate so nothing moves.
                    Vector2 oldPivot = rt.pivot;
                    Vector2 newPivot = new Vector2(px, oldPivot.y);
                    rt.anchoredPosition += Vector2.Scale(newPivot - oldPivot, rt.rect.size);
                    rt.pivot = newPivot;
                }
            }
        }
        baseCaptured = true;
    }

    /// <summary>Makes sure the root has an (invisible) graphic covering the whole row that catches clicks.</summary>
    private void EnsureHitArea()
    {
        Graphic g = GetComponent<Graphic>();
        if (g == null)
        {
            Image img = gameObject.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.canvasRenderer.cullTransparentMesh = false; // otherwise alpha 0 is culled and not raycastable
            g = img;
        }
        g.raycastTarget = true;
    }

    private void ResetChildScales()
    {
        if (childTargets == null) return;
        for (int i = 0; i < childTargets.Length; i++)
            if (childTargets[i] != null) childTargets[i].localScale = childBaseScales[i];
    }

    private void OnEnable()
    {
        Capture();
        hovered = pressed = selected = false;
        ResetChildScales();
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
        if (!baseCaptured) return;
        transform.localScale = baseScale;
        ResetChildScales();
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

        float k = 1f - Mathf.Exp(-smoothing * dt);

        if (scaleChildrenInstead)
        {
            // Root (hit area) stays fixed; visuals scale in place around their own pivots.
            transform.localScale = baseScale;
            for (int i = 0; i < childTargets.Length; i++)
            {
                Transform c = childTargets[i];
                if (c == null) continue;
                c.localScale = Vector3.Lerp(c.localScale, childBaseScales[i] * target, k);
            }
        }
        else
        {
            Vector3 goal = baseScale * target;
            transform.localScale = Vector3.Lerp(transform.localScale, goal, k);
        }
    }

    private static float EaseOutBack(float t)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = t - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        // Dokunmatik cihazlarda hover yoktur; butonun dokunduktan sonra büyütülmüş kalmasını önler.
        if (PlatformService.Current.IsMobileDevice) return;
        hovered = true;
    }

    public void OnPointerExit(PointerEventData e)
    {
        hovered = false;
        pressed = false;
    }

    public void OnPointerDown(PointerEventData e)
    {
        pressed = true;
    }

    public void OnPointerUp(PointerEventData e)
    {
        pressed = false;
        if (PlatformService.Current.IsMobileDevice)
        {
            hovered = false;
            selected = false;
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }

    public void OnSelect(BaseEventData e)
    {
        if (!PlatformService.Current.IsMobileDevice) selected = true;
    }

    public void OnDeselect(BaseEventData e)
    {
        selected = false;
    }
}
