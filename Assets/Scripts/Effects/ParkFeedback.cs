using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Park anı geri bildirimi (game feel). Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur
/// (ParkCelebration, GameSfx gibi) ve her seviyedeki <see cref="ParkingTarget"/>'a kendiliğinden bağlanır.
///
/// Ne yapar:
///  - Park halkası: araç alana girip yavaşladıkça aracın üstünde bir gösterge belirir. Dıştaki halka hold sayacı kadar
///    dolar ve sarıdan yeşile geçer; ortadaki daire doluluğa (içeride + yavaş) göre büyür. Park bitince halka patlar.
///  - Ses: araç alana oturunca (şartlar ilk kez sağlanınca) kısa bir "tık"; sayaç işlerken pitch'i yükselen,
///    giderek sıklaşan tonlar; sayaç bozulursa alçak bir "pıt". Klipler koddan üretilir (ek asset gerekmez).
///  - Titreşim: oturma ve park anında (<see cref="Haptics"/>).
///  - "Mükemmel!" afişi: <see cref="ShowPerfect"/> ile (ParkCelebration çağırır): afiş, parıltı, tını ve titreşim.
///
/// Hepsi gerçek zamanlıdır (unscaled); kutlamanın ağır çekiminde de akıcı kalır.
/// </summary>
[DisallowMultipleComponent]
public class ParkFeedback : MonoBehaviour
{
    private static ParkFeedback _instance;

    // Renkler: ParkingTarget'ın alan renkleriyle uyumlu sarı → yeşil. Mükemmel: altın.
    private static readonly Color YellowColor = new Color(1f, 0.90f, 0.30f, 1f);
    private static readonly Color GreenColor = new Color(0.25f, 1f, 0.40f, 1f);
    private static readonly Color GoldColor = new Color(1f, 0.84f, 0.25f, 1f);

    // Görünüm
    private const float RingSize = 150f;          // Tuval birimi (1920x1080 referans).
    private const float RingLift = 1.6f;          // Halka, aracın bu kadar (m) üstündeki noktaya çizilir.
    private const float PopSeconds = 0.5f;        // Park bitince halkanın patlama süresi.
    private const float BannerSeconds = 1.7f;
    private const float MobileRingScale = 1.4f;   // Mobilde halka büyür (küçük ekranda okunur olsun).

    // Ses
    private const float TickIntervalStart = 0.20f;  // Sayaç başında tonlar arası (sn).
    private const float TickIntervalEnd = 0.09f;    // Sayaç sonunda (sıklaşır).
    private const float PitchOctaves = 1.25f;       // Sayaç boyunca pitch bu kadar oktav yükselir.

    /// <summary>Mükemmel park afişini gösterir (ParkCelebration çağırır). bonusCoins 0 ise para satırı gizlenir.</summary>
    public static void ShowPerfect(int bonusCoins)
    {
        if (_instance != null) _instance.BeginBanner(bonusCoins);
    }

    /// <summary>Afişi ve halkayı hemen kapatır (seviye yeniden başlarken).</summary>
    public static void Cancel()
    {
        if (_instance != null) _instance.ResetVisuals();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("ParkFeedback");
        DontDestroyOnLoad(go);
        go.AddComponent<ParkFeedback>();
    }

    // ---------------------------------------------------------------- DURUM

    private LevelManager manager;
    private ParkingTarget target;

    // Arayüz (ilk gerekince kurulur)
    private Canvas canvas;
    private RectTransform canvasRect;
    private RectTransform ringRoot;
    private CanvasGroup ringGroup;
    private Image trackImage;
    private Image fillImage;
    private Image discImage;
    private RectTransform bannerRoot;
    private CanvasGroup bannerGroup;
    private TMP_Text bannerText;
    private TMP_Text bannerShadow;
    private TMP_Text bonusText;
    private TMP_Text bonusShadow;

    private Sprite ringSprite;
    private Sprite discSprite;

    // Halka animasyonu
    private float ringAlpha;
    private float displayFill;
    private float popTimer;
    private Color popColor = GreenColor;
    private float punch;
    private bool mobile;
    private float nextMobileCheck;

    // Ses
    private float tickTimer;
    private AudioClip clickClip;
    private AudioClip blipClip;
    private AudioClip chimeClip;

    private Coroutine bannerRoutine;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            BindManager(null);
            BindTarget(null);
            _instance = null;
        }
        if (ringSprite != null) Destroy(ringSprite.texture);
        if (discSprite != null) Destroy(discSprite.texture);
        if (clickClip != null) Destroy(clickClip);
        if (blipClip != null) Destroy(blipClip);
        if (chimeClip != null) Destroy(chimeClip);
    }

    private void Update()
    {
        // LevelManager yalnızca oyun sahnesinde vardır; sahne değişince yeniden bağlan.
        if (manager != LevelManager.Current) BindManager(LevelManager.Current);

        ParkingTarget current = manager != null ? manager.Target : null;
        if (current != target) BindTarget(current);

        UpdateHoldTicks();
        UpdateRing();
    }

    // ---------------------------------------------------------------- BAĞLANTI

    private void BindManager(LevelManager next)
    {
        if (manager != null)
        {
            manager.LevelStarted -= OnLevelStarted;
            manager.LevelContinued -= OnLevelStarted;
        }

        manager = next;

        if (manager != null)
        {
            manager.LevelStarted += OnLevelStarted;
            manager.LevelContinued += OnLevelStarted;
        }
    }

    private void BindTarget(ParkingTarget next)
    {
        // Eski hedef yok edilmiş olabilir; yine de aboneliği çözmeyi dene (yönetilen nesne hâlâ geçerli).
        if ((object)target != null)
        {
            target.Settled -= OnSettled;
            target.HoldBroken -= OnHoldBroken;
            target.Parked -= OnParked;
        }

        target = next;
        displayFill = 0f;
        tickTimer = 0f;

        if (target != null)
        {
            target.Settled += OnSettled;
            target.HoldBroken += OnHoldBroken;
            target.Parked += OnParked;
        }
    }

    private void OnLevelStarted(LevelData level)
    {
        ResetVisuals();
    }

    private void ResetVisuals()
    {
        if (bannerRoutine != null)
        {
            StopCoroutine(bannerRoutine);
            bannerRoutine = null;
        }
        if (bannerRoot != null) bannerRoot.gameObject.SetActive(false);

        popTimer = 0f;
        ringAlpha = 0f;
        displayFill = 0f;
        punch = 0f;
        if (ringGroup != null) ringGroup.alpha = 0f;
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void OnSettled(ParkingTarget t)
    {
        // Araç alana "oturdu": net bir tık + kısa titreşim. Sayaç tonları kısa süre sonra başlar.
        PlayClip(GetClick(), 0.75f, 1f);
        Haptics.Vibrate(15);
        tickTimer = TickIntervalStart;
        punch = 1f;
    }

    private void OnHoldBroken(ParkingTarget t)
    {
        // Sayaç bozuldu: alçak, yumuşak bir "pıt" (ceza değil, sadece bilgi).
        PlayClip(GetBlip(), 0.35f, 0.55f);
    }

    private void OnParked(ParkingTarget t)
    {
        popTimer = PopSeconds;
        popColor = t.IsPerfect ? GoldColor : GreenColor;
        Haptics.Vibrate(40);
    }

    // ---------------------------------------------------------------- SES

    /// <summary>Sayaç işlerken pitch'i yükselen, giderek sıklaşan tonlar.</summary>
    private void UpdateHoldTicks()
    {
        if (target == null || !target.IsHolding) return;
        if (manager == null || manager.State != LevelState.Playing) return;

        tickTimer -= Time.deltaTime;
        if (tickTimer > 0f) return;

        float p = target.HoldProgress;
        float pitch = Mathf.Pow(2f, p * PitchOctaves);
        PlayClip(GetBlip(), Mathf.Lerp(0.35f, 0.6f, p), pitch);
        tickTimer = Mathf.Lerp(TickIntervalStart, TickIntervalEnd, p);
        punch = Mathf.Max(punch, 0.6f);
    }

    private static void PlayClip(AudioClip clip, float volume, float pitch)
    {
        AudioManager.PlaySfx(clip, volume, pitch);
    }

    private AudioClip GetClick()
    {
        if (clickClip == null) clickClip = ProceduralSfx.MakeClick();
        return clickClip;
    }

    private AudioClip GetBlip()
    {
        if (blipClip == null) blipClip = ProceduralSfx.MakeBlip();
        return blipClip;
    }

    private AudioClip GetChime()
    {
        if (chimeClip == null) chimeClip = ProceduralSfx.MakeChime();
        return chimeClip;
    }

    // ---------------------------------------------------------------- PARK HALKASI

    private void UpdateRing()
    {
        float dt = Time.unscaledDeltaTime;

        bool show = manager != null && manager.State == LevelState.Playing
                    && target != null && target.HasCar && !target.IsCompleted
                    && target.Occupancy > 0.08f;

        if (!show && popTimer <= 0f && ringAlpha <= 0.001f)
        {
            if (ringGroup != null) ringGroup.alpha = 0f;
            return;
        }

        if (!EnsureUi()) return;

        ringAlpha = Mathf.MoveTowards(ringAlpha, show ? 1f : 0f, dt * 6f);

        float progress = target != null ? target.HoldProgress : 0f;
        // Dolarken anında izle; sayaç bozulunca hızlıca geri boşalsın (sıfırlandığı görünsün).
        displayFill = progress >= displayFill ? progress : Mathf.MoveTowards(displayFill, progress, dt * 3f);

        float occupancy = target != null ? target.Occupancy : 0f;
        punch = Mathf.MoveTowards(punch, 0f, dt * 5f);

        float alpha = ringAlpha;
        float scale = Mathf.Lerp(0.85f, 1f, occupancy) * (1f + 0.18f * punch);
        Color color = Color.Lerp(YellowColor, GreenColor, displayFill);

        if (popTimer > 0f)
        {
            popTimer -= dt;
            float k = 1f - Mathf.Clamp01(popTimer / PopSeconds);
            float easeOut = 1f - (1f - k) * (1f - k);
            displayFill = 1f;
            color = popColor;
            alpha = 1f - k * k;
            scale = 1f + 0.55f * easeOut;
            occupancy = 1f;
        }

        fillImage.fillAmount = displayFill;
        fillImage.color = color;
        trackImage.color = new Color(0f, 0f, 0f, 0.35f);
        discImage.color = new Color(color.r, color.g, color.b, 0.85f);
        discImage.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.62f, occupancy);

        if (Time.unscaledTime >= nextMobileCheck)
        {
            IPlatformService platform = PlatformService.Current;
            mobile = platform != null && platform.IsMobileDevice;
            nextMobileCheck = Time.unscaledTime + 0.5f;
        }
        float ringSize = RingSize * (mobile ? MobileRingScale : 1f);
        ringRoot.sizeDelta = new Vector2(ringSize, ringSize);
        ringRoot.localScale = Vector3.one * scale;
        ringGroup.alpha = Mathf.Clamp01(alpha);

        PositionRing();
    }

    private void PositionRing()
    {
        Camera cam = Camera.main;
        if (cam == null || target == null) return;

        Vector3 world = target.TrackedCar != null ? target.TrackedCar.transform.position : target.transform.position;
        world += Vector3.up * RingLift;

        Vector3 screen = cam.WorldToScreenPoint(world);
        if (screen.z <= 0f)
        {
            ringGroup.alpha = 0f;
            return;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
            ringRoot.anchoredPosition = local;
    }

    // ---------------------------------------------------------------- MÜKEMMEL AFİŞİ

    private void BeginBanner(int bonusCoins)
    {
        if (!EnsureUi()) return;

        if (bannerRoutine != null) StopCoroutine(bannerRoutine);

        string title = Localization.Get("park.perfect");
        bannerText.text = title;
        bannerShadow.text = title;

        bool hasBonus = bonusCoins > 0;
        string bonus = hasBonus ? "+" + bonusCoins : string.Empty;
        bonusText.text = bonus;
        bonusShadow.text = bonus;

        PlayClip(GetChime(), 0.7f, 1f);
        Haptics.Pattern(30, 60, 45);

        bannerRoutine = StartCoroutine(BannerRoutine());
    }

    private IEnumerator BannerRoutine()
    {
        bannerRoot.gameObject.SetActive(true);
        bannerGroup.alpha = 0f;
        bannerRoot.localScale = Vector3.zero;

        // Parıltılar afişin iki ucunda patlar (UiStarSparkle kendi kendine silinir).
        UiStarSparkle.Burst(CreateSparkAnchor(-330f), GoldColor);
        UiStarSparkle.Burst(CreateSparkAnchor(330f), GoldColor);

        const float baseY = 250f;
        float t = 0f;
        while (t < BannerSeconds)
        {
            t += Time.unscaledDeltaTime;

            float inK = Mathf.Clamp01(t / 0.35f);
            float outK = Mathf.Clamp01((t - (BannerSeconds - 0.35f)) / 0.35f);

            bannerRoot.localScale = Vector3.one * EaseOutBack(inK);
            bannerGroup.alpha = Mathf.Clamp01(inK * 3f) * (1f - outK);
            bannerRoot.anchoredPosition = new Vector2(0f, baseY + Mathf.Lerp(0f, 40f, t / BannerSeconds));

            // Altın ile beyaz arasında hafif parıltı.
            float shimmer = 0.5f + 0.5f * Mathf.Sin(t * 9f);
            bannerText.color = Color.Lerp(GoldColor, Color.white, shimmer * 0.45f);

            yield return null;
        }

        bannerRoot.gameObject.SetActive(false);
        bannerRoutine = null;
    }

    private RectTransform CreateSparkAnchor(float x)
    {
        var go = new GameObject("SparkAnchor", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(bannerRoot, false);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    // ---------------------------------------------------------------- ARAYÜZ KURULUMU

    private bool EnsureUi()
    {
        if (canvas != null) return true;

        ringSprite = CreateRingSprite(128, 0.36f, 0.5f);
        discSprite = CreateRingSprite(64, 0f, 0.5f);

        var canvasGo = new GameObject("ParkFeedbackCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20; // Oyun arayüzünün üstünde.

        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        canvasRect = (RectTransform)canvasGo.transform;

        BuildRing();
        BuildBanner();
        return true;
    }

    private void BuildRing()
    {
        var root = new GameObject("ParkRing", typeof(RectTransform), typeof(CanvasGroup));
        ringRoot = (RectTransform)root.transform;
        ringRoot.SetParent(canvasRect, false);
        ringRoot.sizeDelta = new Vector2(RingSize, RingSize);
        ringGroup = root.GetComponent<CanvasGroup>();
        ringGroup.alpha = 0f;
        ringGroup.interactable = false;
        ringGroup.blocksRaycasts = false;

        trackImage = CreateImage("Track", ringRoot, ringSprite, Image.Type.Simple);
        fillImage = CreateImage("Fill", ringRoot, ringSprite, Image.Type.Filled);
        fillImage.fillMethod = Image.FillMethod.Radial360;
        fillImage.fillOrigin = (int)Image.Origin360.Top;
        fillImage.fillClockwise = true;
        fillImage.fillAmount = 0f;

        discImage = CreateImage("Disc", ringRoot, discSprite, Image.Type.Simple);
    }

    private static Image CreateImage(string imageName, RectTransform parent, Sprite sprite, Image.Type type)
    {
        var go = new GameObject(imageName, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = type;
        image.raycastTarget = false;
        return image;
    }

    private void BuildBanner()
    {
        var root = new GameObject("PerfectBanner", typeof(RectTransform), typeof(CanvasGroup));
        bannerRoot = (RectTransform)root.transform;
        bannerRoot.SetParent(canvasRect, false);
        bannerRoot.anchorMin = new Vector2(0.5f, 0.5f);
        bannerRoot.anchorMax = new Vector2(0.5f, 0.5f);
        bannerRoot.sizeDelta = new Vector2(1000f, 220f);
        bannerRoot.anchoredPosition = new Vector2(0f, 250f);
        bannerGroup = root.GetComponent<CanvasGroup>();
        bannerGroup.alpha = 0f;
        bannerGroup.interactable = false;
        bannerGroup.blocksRaycasts = false;

        // Yazı tipi HUD'dakiyle aynı olsun (TR/EN/RU karakterleri için).
        TMP_Text template = FindTemplateText();

        // Gölgeler önce (arkada), asıl yazılar üstünde.
        bannerShadow = CreateLabel("TitleShadow", 120f, new Color(0f, 0f, 0f, 0.55f), new Vector2(5f, 40f - 5f), template);
        bannerText = CreateLabel("Title", 120f, GoldColor, new Vector2(0f, 40f), template);
        bonusShadow = CreateLabel("BonusShadow", 64f, new Color(0f, 0f, 0f, 0.55f), new Vector2(4f, -55f - 4f), template);
        bonusText = CreateLabel("Bonus", 64f, Color.white, new Vector2(0f, -55f), template);

        root.SetActive(false);
    }

    private TMP_Text CreateLabel(string labelName, float size, Color color, Vector2 position, TMP_Text template)
    {
        var go = new GameObject(labelName, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(bannerRoot, false);
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1000f, 150f);
        rt.anchoredPosition = position;

        var text = go.GetComponent<TextMeshProUGUI>();
        if (template != null)
        {
            text.font = template.font;
            text.fontSharedMaterial = template.fontSharedMaterial;
        }
        text.fontSize = size;
        // Bold kullanılmaz: TMP, fontun "bold spacing" değerini ekleyip harfleri açar. HUD yazılarıyla aynı kalınlık korunur.
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        text.text = string.Empty;
        return text;
    }

    private static TMP_Text FindTemplateText()
    {
        var hud = FindFirstObjectByType<HudController>();
        if (hud != null)
        {
            TMP_Text fromHud = hud.GetComponentInChildren<TMP_Text>(true);
            if (fromHud != null) return fromHud;
        }
        return FindFirstObjectByType<TMP_Text>();
    }

    /// <summary>Kenarları yumuşatılmış halka (inner = 0 ise dolu daire) sprite'ı üretir. Ek asset gerekmez.</summary>
    private static Sprite CreateRingSprite(int size, float innerRadius, float outerRadius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };

        float aa = 1.5f / size;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float dy = (y + 0.5f) / size - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Clamp01((outerRadius - d) / aa);
                if (innerRadius > 0f) a *= Mathf.Clamp01((d - innerRadius) / aa);

                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(px);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}

/// <summary>
/// Park sesleri için koddan üretilen kısa klipler (ek asset ve import ayarı gerekmez, WebGL'de çalışır).
/// Pitch, çalma sırasında AudioSource üzerinden ayarlanır; bu yüzden tek bir klip yükselen tonlar için yeter.
/// </summary>
internal static class ProceduralSfx
{
    private const int SampleRate = 44100;

    /// <summary>Oturma "tık"ı: kısa gürültü vuruşu + sönümlü tını.</summary>
    public static AudioClip MakeClick()
    {
        var rng = new System.Random(7);
        return Make("ParkClick", 0.09f, t =>
        {
            float body = Mathf.Sin(2f * Mathf.PI * 1400f * t) * Mathf.Exp(-t * 55f) * 0.55f;
            float top = Mathf.Sin(2f * Mathf.PI * 2800f * t) * Mathf.Exp(-t * 95f) * 0.25f;
            float noise = ((float)rng.NextDouble() - 0.5f) * Mathf.Exp(-t * 900f) * 0.9f;
            return body + top + noise;
        });
    }

    /// <summary>Sayaç tonu: yumuşak, hızlı sönen sinüs (pitch ile yükseltilir).</summary>
    public static AudioClip MakeBlip()
    {
        return Make("ParkBlip", 0.12f, t =>
        {
            float attack = Mathf.Clamp01(t / 0.003f);
            float env = attack * Mathf.Exp(-t * 28f);
            float tone = Mathf.Sin(2f * Mathf.PI * 700f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 1400f * t);
            return tone * env * 0.5f;
        });
    }

    /// <summary>Mükemmel park tınısı: dört notalık yükselen parıltılı arpej.</summary>
    public static AudioClip MakeChime()
    {
        float[] freqs = { 1046.5f, 1318.5f, 1568f, 2093f };
        const float step = 0.085f;
        return Make("ParkPerfectChime", 0.85f, t =>
        {
            float sum = 0f;
            for (int i = 0; i < freqs.Length; i++)
            {
                float local = t - i * step;
                if (local < 0f) continue;
                float env = Mathf.Clamp01(local / 0.004f) * Mathf.Exp(-local * 6f);
                sum += (Mathf.Sin(2f * Mathf.PI * freqs[i] * local) + 0.3f * Mathf.Sin(2f * Mathf.PI * freqs[i] * 2f * local)) * env;
            }
            return sum * 0.22f;
        });
    }

    private static AudioClip Make(string clipName, float seconds, Func<float, float> synth)
    {
        int count = Mathf.CeilToInt(seconds * SampleRate);
        var data = new float[count];
        for (int i = 0; i < count; i++)
        {
            // Sonda tık olmasın diye kısa bir çıkış sönümü.
            float t = i / (float)SampleRate;
            float tail = Mathf.Clamp01((count - i) / (0.005f * SampleRate));
            data[i] = Mathf.Clamp(synth(t) * tail, -1f, 1f);
        }

        var clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
