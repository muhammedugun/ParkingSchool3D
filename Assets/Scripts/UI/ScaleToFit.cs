using UnityEngine;

/// <summary>
/// Paneli, ebeveyninin (genelde SafeArea paneli) içine sığacak kadar küçültür; büyütmez.
/// İçeriğe göre boyutlanan (ContentSizeFitter) panellerin kısa / çok geniş ekranlarda taşmasını önler.
/// Ölçek, RectTransform boyutunu değiştirmediği için yerleşimle döngüye girmez.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class ScaleToFit : MonoBehaviour
{
    [Tooltip("Ebeveyn kenarlarından bırakılacak boşluk (canvas birimi).")]
    [SerializeField] private float margin = 32f;

    [Tooltip("En fazla ne kadar küçültülebilir.")]
    [SerializeField] private float minScale = 0.4f;

    private RectTransform rt;
    private RectTransform parent;
    private Vector2 lastSize;
    private Vector2 lastParent;

    private void OnEnable()
    {
        rt = (RectTransform)transform;
        parent = rt.parent as RectTransform;
        Apply(true);
    }

    private void LateUpdate()
    {
        Apply(false);
    }

    private void Apply(bool force)
    {
        if (rt == null || parent == null) return;
        Vector2 size = rt.rect.size;
        Vector2 avail = parent.rect.size;
        if (!force && size == lastSize && avail == lastParent) return;
        lastSize = size;
        lastParent = avail;
        if (size.x <= 0f || size.y <= 0f) return;

        float k = Mathf.Min(1f, Mathf.Min((avail.x - 2f * margin) / size.x, (avail.y - 2f * margin) / size.y));
        k = Mathf.Max(minScale, k);
        rt.localScale = new Vector3(k, k, 1f);
    }
}
