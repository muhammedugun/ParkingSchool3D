using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Yeni araç alabilirsin" bildirimi: ekranın üst-orta bölümünde, sol tarafta arabanın resmi, sağda başlık ve açıklama olan
/// bir kart yukarıdan kayarak gelir, birkaç saniye durur ve çıkar.
///
/// <see cref="HudController"/> çalışma anında oluşturur (HUD prefab'ına dokunulmaz), <see cref="LevelBanner"/> ile aynı kalıp.
/// Seviye başlangıç banner'ı bittikten sonra görünsün diye kısa bir bekleme ile başlar. Tıklamaları engellemez, sürüşü
/// bekletmez. Gerçek zamanlıdır (Time.timeScale 0 iken de akar). Image ve TMP dışında ekstra kaynak kullanmaz (WebGL için hafif).
/// Hangi aracın gösterileceğini <see cref="CarPurchaseHint"/> belirler; bu sınıf yalnızca gösterir.
/// </summary>
[DisallowMultipleComponent]
public class CarHintToast : MonoBehaviour
{
    private const float StartDelay = 2.2f;     // seviye banner'ı (~1.8 sn) bitsin, sonra çıksın
    private const float InSeconds = 0.4f;
    private const float HoldSeconds = 5f;
    private const float OutSeconds = 0.4f;

    private const float AnchorY = 0.76f;       // ekran yüksekliğinin oranı; üstteki HUD (seviye etiketi, yıldızlar, butonlar) ile çakışmasın
    private const float CardWidth = 820f;
    private const float CardHeight = 190f;
    private const float IconSize = 150f;
    private const float SlideDistance = 260f;

    private static readonly Color CardColor = new Color(0.04f, 0.05f, 0.08f, 0.9f);
    private static readonly Color AccentColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color BodyColor = new Color(0.92f, 0.92f, 0.92f, 1f);

    private CanvasGroup group;
    private RectTransform card;
    private Image iconImage;
    private TMP_Text title;
    private TMP_Text body;

    private float time;
    private bool playing;

    /// <summary>Kartı <paramref name="parent"/> altında (en arkada) kurar. Kapalı başlar.</summary>
    public static CarHintToast Create(Transform parent, TMP_FontAsset font)
    {
        var go = new GameObject("CarHintToast", typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsFirstSibling(); // Duraklatma paneli ve ayarlar üstte kalsın.

        var toast = go.AddComponent<CarHintToast>();
        toast.Build(font);
        go.SetActive(false);
        return toast;
    }

    /// <summary>Bildirimi baştan oynatır. Çalışırken tekrar çağrılırsa başa sarar.</summary>
    public void Show(CarData car)
    {
        if (car == null || title == null) return;

        Sprite icon = car.Icon;
        iconImage.sprite = icon;
        iconImage.gameObject.SetActive(icon != null);

        title.text = Localization.Get("ui.carHint.title");
        body.text = Localization.Get("ui.carHint.body", car.DisplayName);

        time = 0f;
        playing = true;
        group.alpha = 0f;
        gameObject.SetActive(true);
    }

    /// <summary>Bildirimi hemen kapatır.</summary>
    public void Hide()
    {
        playing = false;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!playing) return;

        time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float t = time - StartDelay;
        if (t < 0f)
        {
            group.alpha = 0f;
            return;
        }

        if (t >= InSeconds + HoldSeconds + OutSeconds)
        {
            Hide();
            return;
        }

        float inK = Mathf.Clamp01(t / InSeconds);
        float e = 1f - Mathf.Pow(1f - inK, 3f);                 // giriş: hızlı başlar, yumuşak oturur
        float outK = Mathf.Clamp01((t - InSeconds - HoldSeconds) / OutSeconds);
        float o = outK * outK;                                   // çıkış: yavaş başlar, hızlanır

        group.alpha = Mathf.Clamp01(inK * 2f) * (1f - o);
        card.anchoredPosition = new Vector2(0f, Mathf.Lerp(SlideDistance, 0f, e) + Mathf.Lerp(0f, SlideDistance, o));
    }

    // ---------------------------------------------------------------- KURULUM

    private void Build(TMP_FontAsset font)
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Image cardImage = MakeImage("Card", transform, CardColor);
        card = cardImage.rectTransform;
        card.anchorMin = new Vector2(0.5f, AnchorY);
        card.anchorMax = new Vector2(0.5f, AnchorY);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(CardWidth, CardHeight);

        // Sol kenarda altın renkli ince şerit.
        Image accent = MakeImage("Accent", card, AccentColor);
        RectTransform accentRt = accent.rectTransform;
        accentRt.anchorMin = new Vector2(0f, 0f);
        accentRt.anchorMax = new Vector2(0f, 1f);
        accentRt.pivot = new Vector2(0f, 0.5f);
        accentRt.anchoredPosition = Vector2.zero;
        accentRt.sizeDelta = new Vector2(8f, 0f);

        iconImage = MakeImage("Icon", card, Color.white);
        iconImage.preserveAspect = true;
        RectTransform iconRt = iconImage.rectTransform;
        iconRt.anchorMin = new Vector2(0f, 0.5f);
        iconRt.anchorMax = new Vector2(0f, 0.5f);
        iconRt.pivot = new Vector2(0f, 0.5f);
        iconRt.anchoredPosition = new Vector2(28f, 0f);
        iconRt.sizeDelta = new Vector2(IconSize, IconSize);

        float textLeft = 28f + IconSize + 24f;
        float textWidth = CardWidth - textLeft - 24f;

        title = MakeText("Title", card, font, 44f, FontStyles.Bold, AccentColor);
        RectTransform titleRt = title.rectTransform;
        titleRt.anchorMin = new Vector2(0f, 1f);
        titleRt.anchorMax = new Vector2(0f, 1f);
        titleRt.pivot = new Vector2(0f, 1f);
        titleRt.anchoredPosition = new Vector2(textLeft, -22f);
        titleRt.sizeDelta = new Vector2(textWidth, 56f);

        body = MakeText("Body", card, font, 30f, FontStyles.Normal, BodyColor);
        RectTransform bodyRt = body.rectTransform;
        bodyRt.anchorMin = new Vector2(0f, 1f);
        bodyRt.anchorMax = new Vector2(0f, 1f);
        bodyRt.pivot = new Vector2(0f, 1f);
        bodyRt.anchoredPosition = new Vector2(textLeft, -82f);
        bodyRt.sizeDelta = new Vector2(textWidth, 92f);
    }

    private static Image MakeImage(string objectName, Transform parent, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text MakeText(string objectName, Transform parent, TMP_FontAsset font, float size, FontStyles style, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
