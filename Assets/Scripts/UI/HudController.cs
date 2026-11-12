using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyun içi HUD (Yapılacaklar 6.4): seviye numarası, çarpma/yıldız göstergesi, süre (yalnızca süreli seviyelerde),
/// duraklat ve yeniden başlat butonları ile duraklatma paneli.
///
/// <see cref="LevelManager"/> olaylarına (LevelStarted / LevelCompleted / LevelFailed / LevelContinued) ve aktif aracın
/// <see cref="CarCollisionTracker"/> olayına abone olur; seviye değişince kendini yeniden bağlar.
/// Seviye sonu ve başarısızlık ekranları bu HUD'un işi değildir (6.6, 6.7); bu sınıf yalnızca
/// seviye bittiğinde duraklat butonunu kapatır.
///
/// Duraklatma <c>Time.timeScale = 0</c> ile yapılır: fizik, araç ve LevelManager süresi durur.
/// Yeniden başlatma ya da yeni seviye duraklatmayı otomatik kaldırır.
/// </summary>
[DisallowMultipleComponent]
public class HudController : MonoBehaviour
{
    [Header("Seviye bilgisi")]
    [SerializeField] private TMP_Text levelLabel;

    [Header("Çarpma / yıldız")]
    [Tooltip("Soldan sağa yıldız görselleri. Kalan yıldız = kalan çarpma hakkı.")]
    [SerializeField] private Image[] starImages = new Image[0];
    [SerializeField] private TMP_Text collisionLabel;
    [SerializeField] private Color starOnColor = new Color(1f, 0.82f, 0.20f, 1f);
    [SerializeField] private Color starOffColor = new Color(0.25f, 0.29f, 0.38f, 0.9f);

    [Header("Süre (yalnızca süreli seviyelerde görünür)")]
    [SerializeField] private GameObject timerRoot;
    [SerializeField] private TMP_Text timerText;
    [SerializeField] private Color timerNormalColor = Color.white;
    [SerializeField] private Color timerWarningColor = new Color(1f, 0.35f, 0.30f, 1f);
    [Tooltip("Kalan süre bu değerin altına düşünce süre kırmızıya döner.")]
    [SerializeField] private float warningSeconds = 10f;
    [Tooltip("Kalan süre bu değerin altına düşünce her saniye başında tik-tak sesi çalar ve süre yazısı vurgulanıp yanıp söner.")]
    [SerializeField] private float urgentSeconds = 5f;
    [Tooltip("Son saniyelerde her saniye başında yazının ilk büyüme oranı (0 = büyüme yok).")]
    [SerializeField] private float urgentPunchScale = 0.3f;

    [Header("Seviye başlangıç banner'ı")]
    [Tooltip("Kapalıyken banner yalnızca yeni bir seviyeye girince görünür; aynı seviyeyi R ya da yeniden başlat ile tekrar başlatınca görünmez.")]
    [SerializeField] private bool bannerOnRestart = false;

    [Header("Butonlar")]
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button restartButton;

    [Header("Duraklatma paneli")]
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button pauseRestartButton;
    [Tooltip("Duraklatma panelindeki Ayarlar butonu.")]
    [SerializeField] private Button settingsButton;
    [Tooltip("Ses ve dil ayarlarının bulunduğu ekran (SettingsScreen prefab'ı). Pause panelinin üstünde açılır.")]
    [SerializeField] private GameObject settingsScreen;
    [Tooltip("Duraklatma panelindeki 'Nasıl oynanır' butonu.")]
    [SerializeField] private Button howToPlayButton;
    [Tooltip("Tuşları ve mekanikleri ikonlarla anlatan yardım ekranı (HowToPlayScreen). Pause panelinin üstünde açılır.")]
    [SerializeField] private GameObject howToPlayScreen;

    private LevelManager manager;
    private CarCollisionTracker tracker;
    private int lastShownSecond = -1;
    private HudStarBreakFx starFx;
    private bool urgentActive;
    private LevelBanner banner;
    private CarHintToast carHint;
    private LevelData lastBannerLevel;
    private SfxLibrary sfxLibrary;


    /// <summary>Oyun şu an duraklatılmış mı?</summary>
    public bool IsPaused { get; private set; }

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        if (pauseButton != null) pauseButton.onClick.AddListener(Pause);
        if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
        if (restartButton != null) restartButton.onClick.AddListener(RestartLevel);
        if (pauseRestartButton != null) pauseRestartButton.onClick.AddListener(RestartLevel);
        if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
        if (howToPlayButton != null) howToPlayButton.onClick.AddListener(OpenHowToPlay);

        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsScreen != null) settingsScreen.SetActive(false);
        if (howToPlayScreen != null) howToPlayScreen.SetActive(false);
        if (timerRoot != null) timerRoot.SetActive(false);

        // Yıldız kaybı efekti (sallanma, çatlak, parçalanma). Prefab'a dokunmadan çalışma anında eklenir.
        starFx = GetComponent<HudStarBreakFx>();
        if (starFx == null) starFx = gameObject.AddComponent<HudStarBreakFx>();

        // Seviye başlangıç banner'ı. Prefab'a dokunmadan çalışma anında kurulur; yazı tipi seviye etiketinden alınır.
        banner = LevelBanner.Create(transform, levelLabel != null ? levelLabel.font : null);

        // "Yeni araç alabilirsin" bildirimi. Aynı şekilde çalışma anında kurulur.
        carHint = CarHintToast.Create(transform, levelLabel != null ? levelLabel.font : null);

    }

    private void OnEnable()
    {
        Localization.LanguageChanged += RefreshTexts;
        TryBind();
    }

private void OnDisable()
    {
        Localization.LanguageChanged -= RefreshTexts;
        Unbind();
        if (starFx != null) starFx.CancelAll();
        if (banner != null) banner.Hide();
        if (carHint != null) carHint.Hide();

        // HUD kapanırken oyun donuk kalmasın.
        if (IsPaused) SetPaused(false);
    }

    private void Update()
    {
        if (GameInput.BackPressed)
        {
            if (howToPlayScreen != null && howToPlayScreen.activeSelf)
            {
                howToPlayScreen.SetActive(false);
                return;
            }
            if (settingsScreen != null && settingsScreen.activeSelf)
            {
                settingsScreen.SetActive(false);
                return;
            }
            if (IsPaused)
            {
                Resume();
                return;
            }
            if (manager != null && manager.State == LevelState.Playing)
            {
                Pause();
                return;
            }
        }

        // LevelManager HUD'dan sonra açılmış olabilir.
        if (manager == null)
        {
            TryBind();
            return;
        }

        UpdateTimer();
    }

    // ---------------------------------------------------------------- BAĞLANTI

    private void TryBind()
    {
        if (manager != null) return;

        manager = LevelManager.Current;
        if (manager == null) return;

        manager.LevelStarted += OnLevelStarted;
        manager.LevelCompleted += OnLevelEnded;
        manager.LevelFailed += OnLevelEnded;
        manager.LevelContinued += OnLevelContinued;

        if (manager.State == LevelState.Playing)
            OnLevelStarted(manager.CurrentLevel);
    }

    private void Unbind()
    {
        if (manager != null)
        {
            manager.LevelStarted -= OnLevelStarted;
            manager.LevelCompleted -= OnLevelEnded;
            manager.LevelFailed -= OnLevelEnded;
            manager.LevelContinued -= OnLevelContinued;
            manager = null;
        }
        UnbindTracker();
    }

    private void BindTracker(CarCollisionTracker newTracker)
    {
        UnbindTracker();
        tracker = newTracker;
        if (tracker != null) tracker.CollisionCounted += OnCollisionCounted;
    }

    private void UnbindTracker()
    {
        if (tracker != null) tracker.CollisionCounted -= OnCollisionCounted;
        tracker = null;
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void OnLevelStarted(LevelData level)
    {
        HandleLevelBegin(level);

        // Banner: yeni seviyede her zaman; aynı seviyenin yeniden başlatılmasında yalnızca ayar açıksa.
        if (banner != null && level != null && (bannerOnRestart || level != lastBannerLevel))
            banner.Show(level);
        lastBannerLevel = level;

        // Para yeni bir aracın fiyatına ulaştıysa (önceki seviyenin ödülüyle) bir kez bildir.
        CarData hintCar = CarPurchaseHint.FindPendingHintCar();
        if (carHint != null && hintCar != null)
        {
            carHint.Show(hintCar);
            CarPurchaseHint.MarkShown(hintCar);
        }
    }

    /// <summary>"Devam et" ile başarısız seviyeye dönüşte banner gösterilmez.</summary>
    private void OnLevelContinued(LevelData level)
    {
        HandleLevelBegin(level);
    }

    private void HandleLevelBegin(LevelData level)
    {
        // Yeni seviye ya da yeniden başlatma: duraklatma kalksın.
        if (IsPaused) SetPaused(false);

        // Önceki seviyeden kalan yıldız efekti varsa kes; yıldızlar normal dönüş ve ölçeğe dönsün.
        if (starFx != null) starFx.CancelAll();

        BindTracker(manager != null ? manager.Tracker : null);

        if (timerRoot != null) timerRoot.SetActive(level != null && level.IsTimed);
        lastShownSecond = -1;
        ResetTimerVisual();
        if (pauseButton != null) pauseButton.interactable = true;

        RefreshTexts();
        RefreshStars(-1);
        UpdateTimer();
    }

    private void OnLevelEnded(LevelResult result)
    {
        if (IsPaused) SetPaused(false);
        if (pauseButton != null) pauseButton.interactable = false;
        RefreshStars(-1);
        UpdateTimer();
    }

    private void OnCollisionCounted(CarCollisionInfo info)
    {
        // Kaybedilen yıldız: kalan yıldız sayısı kadar sıradaki.
        int lostIndex = tracker != null ? tracker.Stars : -1;
        RefreshStars(lostIndex);
    }

    // ---------------------------------------------------------------- GÖSTERGELER

    private void RefreshTexts()
    {
        if (levelLabel != null)
        {
            LevelData level = manager != null ? manager.CurrentLevel : null;
            levelLabel.text = level != null ? BuildLevelText(level) : string.Empty;
        }
        RefreshCollisionLabel();
    }

    private static string BuildLevelText(LevelData level)
    {
        string text = Localization.Get("ui.class", level.ClassNo) + "  •  " + Localization.Get("ui.level", level.LevelNo);
        if (level.IsExam) text += "  •  " + Localization.Get("ui.exam");
        return text;
    }

    private void RefreshCollisionLabel()
    {
        if (collisionLabel == null) return;

        if (tracker == null)
        {
            collisionLabel.text = string.Empty;
            return;
        }

        collisionLabel.text = Localization.Get("ui.collisions") + ": " + tracker.CollisionCount + "/" + tracker.MaxCollisions;
    }

private void RefreshStars(int pulseIndex)
    {
        int max = tracker != null ? tracker.MaxCollisions : starImages.Length;
        int remaining = tracker != null ? tracker.Stars : starImages.Length;

        for (int i = 0; i < starImages.Length; i++)
        {
            Image star = starImages[i];
            if (star == null) continue;

            star.gameObject.SetActive(i < max);
            star.color = i < remaining ? starOnColor : starOffColor;

            if (i == pulseIndex && isActiveAndEnabled)
            {
                // Kaybedilen yıldız: sallanır, çatlar, parçalanır. Efekt yoksa eski büyüyüp küçülme nabzına dön.
                if (starFx != null) starFx.Play(star, starOnColor, starOffColor);
                else StartCoroutine(PulseRoutine(star.rectTransform));
            }
        }

        RefreshCollisionLabel();
    }

    private void UpdateTimer()
    {
        if (timerRoot == null || timerText == null || manager == null) return;
        if (manager.CurrentLevel == null || !manager.CurrentLevel.IsTimed) return;

        float remaining = manager.TimeRemaining;
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        bool urgent = manager.State == LevelState.Playing && seconds > 0 && remaining <= urgentSeconds;
        bool secondChanged = seconds != lastShownSecond;

        if (secondChanged)
        {
            bool firstShow = lastShownSecond < 0;
            lastShownSecond = seconds;
            timerText.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            if (urgent && !firstShow) PlayTick(seconds);
        }

        if (urgent)
        {
            urgentActive = true;
            ApplyUrgentPulse(seconds, remaining);
        }
        else if (secondChanged || urgentActive)
        {
            ResetTimerVisual();
        }
    }

    /// <summary>
    /// Son saniyelerde süre yazısı: her saniye başında beyaz ve büyük başlar, saniye ilerledikçe küçülüp kırmızıya döner.
    /// Kalan süreden hesaplanır (kare başına durum tutmaz); duraklatınca kendiliğinden donar.
    /// </summary>
    private void ApplyUrgentPulse(int seconds, float remaining)
    {
        float phase = Mathf.Clamp01(seconds - remaining); // 0 = saniyenin başı, 1 = sonu
        float punch = 1f - phase;
        punch = punch * punch * punch;

        timerText.rectTransform.localScale = Vector3.one * (1f + urgentPunchScale * punch);
        timerText.color = Color.Lerp(Color.white, timerWarningColor, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phase / 0.45f)));
    }

    /// <summary>Süre yazısını normal ölçeğe ve süreye uygun renge döndürür.</summary>
    private void ResetTimerVisual()
    {
        urgentActive = false;
        if (timerText == null) return;

        timerText.rectTransform.localScale = Vector3.one;
        float remaining = manager != null ? manager.TimeRemaining : float.MaxValue;
        timerText.color = remaining <= warningSeconds ? timerWarningColor : timerNormalColor;
    }

    private void PlayTick(int secondsLeft)
    {
        if (sfxLibrary == null) sfxLibrary = Resources.Load<SfxLibrary>("SfxLibrary");
        if (sfxLibrary == null || sfxLibrary.TimerTick == null) return;

        // Süre azaldıkça tik hafifçe tizleşir.
        float t = urgentSeconds > 0f ? Mathf.Clamp01((urgentSeconds - secondsLeft) / urgentSeconds) : 1f;
        AudioManager.PlaySfx(sfxLibrary.TimerTick, sfxLibrary.TimerTickVolume, Mathf.Lerp(0.95f, 1.25f, t));
    }

    private static IEnumerator PulseRoutine(RectTransform target)
    {
        const float duration = 0.35f;
        float t = 0f;
        while (t < duration && target != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            target.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, k * k);
            yield return null;
        }
        if (target != null) target.localScale = Vector3.one;
    }

    // ---------------------------------------------------------------- BUTON İŞLEVLERİ

    /// <summary>Oyunu duraklatır (yalnızca seviye oynanırken).</summary>
    public void Pause()
    {
        if (manager == null || manager.State != LevelState.Playing) return;
        SetPaused(true);
    }

    /// <summary>Duraklatmayı kaldırır.</summary>
    public void Resume()
    {
        SetPaused(false);
    }

/// <summary>Duraklatma panelinden ses/dil ayarları ekranını açar. Ekranın Geri butonu panele döndürür.</summary>
    public void OpenSettings()
    {
        if (!IsPaused || settingsScreen == null) return;
        settingsScreen.SetActive(true);
        settingsScreen.transform.SetAsLastSibling();
    }

/// <summary>Duraklatma panelinden "Nasıl oynanır" ekranını açar. Ekranın Geri butonu panele döndürür.</summary>
    public void OpenHowToPlay()
    {
        if (!IsPaused || howToPlayScreen == null) return;
        howToPlayScreen.SetActive(true);
        howToPlayScreen.transform.SetAsLastSibling();
    }



    /// <summary>Seviyeyi baştan başlatır (HUD butonu, duraklatma paneli butonu).</summary>
    public void RestartLevel()
    {
        if (IsPaused) SetPaused(false);
        if (manager != null) manager.Restart();
    }

private void SetPaused(bool value)
    {
        IsPaused = value;
        Time.timeScale = value ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(value);
        // Duraklatma kalkınca açık kalmış ayarlar ekranı da kapanır.
        if (!value && settingsScreen != null) settingsScreen.SetActive(false);
        if (!value && howToPlayScreen != null) howToPlayScreen.SetActive(false);
    }
}
