using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Seviye başlangıç banner'ı (game feel): ekranın üst-orta bölümünde koyu bir bant açılır, "Seviye N" yazısı soldan,
/// "Sınıf X" (sınavsa "• Sınav") yazısı sağdan kayarak gelir, kısa bekler ve çıkar.
///
/// <see cref="HudController"/> çalışma anında oluşturur (HUD prefab'ına dokunulmaz) ve seviye başlayınca <see cref="Show"/> çağırır.
/// Tıklamaları engellemez, sürüşü bekletmez. Gerçek zamanlıdır (Time.timeScale 0 iken de akar). Hepsi tek Canvas içinde,
/// Image ve TMP dışında ekstra kaynak ya da animasyon asset'i kullanmaz (WebGL için hafif).
/// Seviyelerin ayrı bir adı yoktur; kimlik olarak seviye ve sınıf numarası (ve sınav bilgisi) gösterilir.
/// </summary>
[DisallowMultipleComponent]
public class LevelBanner : MonoBehaviour
{
    private const float StartDelay = 0.2f;   // ekran karartmasından (SceneFader) açılırken animasyon görünsün
    private const float InSeconds = 0.32f;
    private const float HoldSeconds = 0.9f;
    private const float OutSeconds = 0.35f;

    private const float AnchorY = 0.72f;     // ekran yüksekliğinin oranı; araç ekran ortasında kaldığı için üstte durur
    private const float BandHeight = 200f;

    private static readonly Color BandColor = new Color(0.04f, 0.05f, 0.08f, 0.8f);
    private static readonly Color AccentColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color SubtitleColor = new Color(1f, 0.9f, 0.55f, 1f);
    private static readonly Color ExamColor = new Color(1f, 0.55f, 0.22f, 1f);

    private CanvasGroup group;
    private RectTransform band;
    private RectTransform accent;
    private RectTransform titleRt;
    private RectTransform subtitleRt;
    private Image accentImage;
    private TMP_Text title;
    private TMP_Text subtitle;

    private float time;
    private bool playing;

    /// <summary>Banner'ı <paramref name="parent"/> altında (en arkada) kurar. Kapalı başlar.</summary>
    public static LevelBanner Create(Transform parent, TMP_FontAsset font)
    {
        var go = new GameObject("LevelBanner", typeof(RectTransform), typeof(CanvasGroup));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        rt.SetAsFirstSibling(); // Duraklatma paneli ve ayarlar üstte kalsın.

        var banner = go.AddComponent<LevelBanner>();
        banner.Build(font);
        go.SetActive(false);
        return banner;
    }

    /// <summary>Banner'ı baştan oynatır. Çalışırken tekrar çağrılırsa başa sarar.</summary>
    public void Show(LevelData level)
    {
        if (level == null || title == null) return;

        title.text = Localization.Get("ui.level", level.LevelNo);

        string sub = Localization.Get("ui.class", level.ClassNo);
        if (level.IsExam) sub += "  •  " + Localization.Get("ui.exam");
        subtitle.text = sub;

        subtitle.color = level.IsExam ? ExamColor : SubtitleColor;
        accentImage.color = level.IsExam ? ExamColor : AccentColor;

        time = 0f;
        playing = true;
        group.alpha = 0f;
        gameObject.SetActive(true);
    }

    /// <summary>Banner'ı hemen kapatır.</summary>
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

        group.alpha = 1f - o;

        // Bant hızlıca açılır, çıkışta kapanır.
        band.localScale = new Vector3(1f, Mathf.Clamp01(inK * 2.2f) * (1f - o), 1f);
        accent.localScale = new Vector3(e, 1f, 1f);

        // Başlık soldan gelir (hafif büyük başlar, oturur), çıkışta sağa kayar.
        titleRt.anchoredPosition = new Vector2(Mathf.Lerp(-240f, 0f, e) + Mathf.Lerp(0f, 160f, o), 24f);
        titleRt.localScale = Vector3.one * Mathf.Lerp(1.15f, 1f, e);
        title.alpha = Mathf.Clamp01(inK * 1.6f);

        // Alt başlık biraz gecikmeyle sağdan gelir, çıkışta sola kayar.
        float sk = Mathf.Clamp01((t - 0.08f) / InSeconds);
        float se = 1f - Mathf.Pow(1f - sk, 3f);
        subtitleRt.anchoredPosition = new Vector2(Mathf.Lerp(200f, 0f, se) + Mathf.Lerp(0f, -160f, o), -52f);
        subtitle.alpha = Mathf.Clamp01(sk * 1.6f);
    }

    // ---------------------------------------------------------------- KURULUM

    private void Build(TMP_FontAsset font)
    {
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        Image bandImage = MakeImage("Band", BandColor);
        band = bandImage.rectTransform;
        band.anchorMin = new Vector2(0f, AnchorY);
        band.anchorMax = new Vector2(1f, AnchorY);
        band.pivot = new Vector2(0.5f, 0.5f);
        band.sizeDelta = new Vector2(0f, BandHeight);

        accentImage = MakeImage("Accent", AccentColor);
        accent = accentImage.rectTransform;
        SetCentered(accent, new Vector2(0f, -BandHeight * 0.5f), new Vector2(900f, 6f));

        title = MakeText("Title", font, 92f, FontStyles.Bold, Color.white);
        titleRt = title.rectTransform;
        SetCentered(titleRt, new Vector2(0f, 24f), new Vector2(1400f, 110f));

        subtitle = MakeText("Subtitle", font, 48f, FontStyles.Normal, SubtitleColor);
        subtitleRt = subtitle.rectTransform;
        SetCentered(subtitleRt, new Vector2(0f, -52f), new Vector2(1400f, 64f));
    }

    private static void SetCentered(RectTransform rt, Vector2 position, Vector2 size)
    {
        rt.anchorMin = new Vector2(0.5f, AnchorY);
        rt.anchorMax = new Vector2(0.5f, AnchorY);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private Image MakeImage(string objectName, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(transform, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text MakeText(string objectName, TMP_FontAsset font, float size, FontStyles style, Color color)
    {
        var go = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
