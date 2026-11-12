using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Mobil dokunmatik arayüz ayarları (yalnızca mobil/tablet cihazda etkin; masaüstünde hiçbir şey yapmaz):
///  1) Dokunma hedefi: Button ve Toggle'ların tıklama alanı görsel boyutu değişmeden en az <see cref="MinTouchSize"/>
///     canvas birimine genişletilir (Graphic.raycastPadding). Komşu butonlarla çakışmasın diye genişleme,
///     komşuya olan boşluğun yarısıyla sınırlanır.
///  2) Sürükleme eşiği: EventSystem.pixelDragThreshold ekran yüksekliğine göre büyütülür; parmağın hafif kayması
///     dokunuşu sürükleme sayıp tıklamayı iptal etmesin (listelerdeki butonlar).
/// Oyun açılırken kendiliğinden kurulur; sahneye bir şey koymak gerekmez. Yarım saniyede bir yeni oluşan
/// arayüz öğelerini tarar.
/// </summary>
[DisallowMultipleComponent]
public class MobileUITuner : MonoBehaviour
{
    /// <summary>Hedef en az bu kadar büyük olsun (1920x1080 referans birimi; ~40-44 CSS px).</summary>
    public const float MinTouchSize = 120f;

    private const float ScanInterval = 0.5f;
    private const float DragThresholdPerScreenHeight = 0.025f;

    private float nextScan;
    private int lastEventSystemId;
    private readonly List<Selectable> targets = new List<Selectable>();
    private readonly List<Rect> rects = new List<Rect>();
    private readonly Vector3[] corners = new Vector3[4];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var go = new GameObject("MobileUITuner");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileUITuner>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextScan) return;
        nextScan = Time.unscaledTime + ScanInterval;
        if (!PlatformService.Current.IsMobileDevice) return;

        TuneDragThreshold();
        TuneTouchTargets();
    }

    private void TuneDragThreshold()
    {
        var es = EventSystem.current;
        if (es == null) return;
        int id = es.GetInstanceID();
        if (id == lastEventSystemId) return;
        lastEventSystemId = id;
        es.pixelDragThreshold = Mathf.Clamp(Mathf.RoundToInt(Screen.height * DragThresholdPerScreenHeight), 10, 40);
    }

    private static bool Eligible(Selectable s)
    {
        if (s == null || !s.isActiveAndEnabled || s.targetGraphic == null) return false;
        if (!(s is Button) && !(s is Toggle)) return false; // Scrollbar / Slider genişletilirse içerik kaydırmayı çalar.
        return s.targetGraphic.canvas != null;
    }

    private Rect WorldRect(RectTransform rt)
    {
        rt.GetWorldCorners(corners);
        return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
    }

    private void TuneTouchTargets()
    {
        targets.Clear();
        rects.Clear();
        var all = FindObjectsByType<Selectable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var s in all)
        {
            if (!Eligible(s)) continue;
            targets.Add(s);
            rects.Add(WorldRect(s.targetGraphic.rectTransform));
        }

        for (int i = 0; i < targets.Count; i++)
        {
            Graphic g = targets[i].targetGraphic;
            RectTransform rt = g.rectTransform;
            Vector3 ls = rt.lossyScale;
            float canvasScale = g.canvas.rootCanvas.transform.lossyScale.x;
            if (ls.x <= 0f || ls.y <= 0f || canvasScale <= 0f) continue;

            Rect r = rects[i];
            float min = MinTouchSize * canvasScale;
            float needX = Mathf.Max(0f, min - r.width) * 0.5f;
            float needY = Mathf.Max(0f, min - r.height) * 0.5f;

            float left = needX, right = needX, bottom = needY, top = needY;

            if (needX > 0f || needY > 0f)
            {
                for (int j = 0; j < targets.Count; j++)
                {
                    if (j == i) continue;
                    Transform a = targets[i].transform, b = targets[j].transform;
                    if (a.IsChildOf(b) || b.IsChildOf(a)) continue;

                    Rect o = rects[j];
                    bool overlapY = o.yMax > r.yMin && o.yMin < r.yMax;
                    bool overlapX = o.xMax > r.xMin && o.xMin < r.xMax;

                    if (overlapY && o.xMax <= r.xMin) left = Mathf.Min(left, (r.xMin - o.xMax) * 0.5f);
                    if (overlapY && o.xMin >= r.xMax) right = Mathf.Min(right, (o.xMin - r.xMax) * 0.5f);
                    if (overlapX && o.yMax <= r.yMin) bottom = Mathf.Min(bottom, (r.yMin - o.yMax) * 0.5f);
                    if (overlapX && o.yMin >= r.yMax) top = Mathf.Min(top, (o.yMin - r.yMax) * 0.5f);
                }
            }

            // Negatif raycastPadding alanı genişletir. Sıra: sol, alt, sağ, üst (yerel birim).
            var pad = new Vector4(-left / ls.x, -bottom / ls.y, -right / ls.x, -top / ls.y);
            if ((g.raycastPadding - pad).sqrMagnitude > 0.25f) g.raycastPadding = pad;
        }
    }
}
