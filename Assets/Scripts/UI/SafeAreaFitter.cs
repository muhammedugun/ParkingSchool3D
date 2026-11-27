using UnityEngine;

/// <summary>
/// RectTransform'u cihazın güvenli alanına (çentik, sistem çubukları) sığdırır.
/// Kök Canvas'ın altında, tam ekran (anchor 0-1) bir panele eklenir; içerik bu panelin çocuğu olur.
/// Güvenli alan PlatformService.Current.SafeAreaPixels'ten gelir (WebGL şablonu / Screen.safeArea).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class SafeAreaFitter : MonoBehaviour
{
    private RectTransform rt;
    private Rect lastSafe;
    private Vector2Int lastScreen;

    private void OnEnable()
    {
        rt = (RectTransform)transform;
        Apply(true);
    }

    private void Update()
    {
        Apply(false);
    }

    private void Apply(bool force)
    {
        if (rt == null) return;
        Rect safe = PlatformService.Current.SafeAreaPixels;
        var screen = new Vector2Int(Screen.width, Screen.height);
        if (!force && safe == lastSafe && screen == lastScreen) return;
        lastSafe = safe;
        lastScreen = screen;

        if (screen.x <= 0 || screen.y <= 0 || safe.width <= 0f || safe.height <= 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
        }
        else
        {
            rt.anchorMin = new Vector2(safe.xMin / screen.x, safe.yMin / screen.y);
            rt.anchorMax = new Vector2(safe.xMax / screen.x, safe.yMax / screen.y);
        }
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
