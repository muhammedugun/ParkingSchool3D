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

    private LevelManager manager;
    private CarCollisionTracker tracker;
    private int lastShownSecond = -1;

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

        if (pausePanel != null) pausePanel.SetActive(false);
        if (settingsScreen != null) settingsScreen.SetActive(false);
        if (timerRoot != null) timerRoot.SetActive(false);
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

        // HUD kapanırken oyun donuk kalmasın.
        if (IsPaused) SetPaused(false);
    }

    private void Update()
    {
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
        manager.LevelContinued += OnLevelStarted;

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
            manager.LevelContinued -= OnLevelStarted;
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
        // Yeni seviye ya da yeniden başlatma: duraklatma kalksın.
        if (IsPaused) SetPaused(false);

        BindTracker(manager != null ? manager.Tracker : null);

        if (timerRoot != null) timerRoot.SetActive(level != null && level.IsTimed);
        lastShownSecond = -1;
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
                StartCoroutine(PulseRoutine(star.rectTransform));
        }

        RefreshCollisionLabel();
    }

    private void UpdateTimer()
    {
        if (timerRoot == null || timerText == null || manager == null) return;
        if (manager.CurrentLevel == null || !manager.CurrentLevel.IsTimed) return;

        float remaining = manager.TimeRemaining;
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, remaining));
        if (seconds == lastShownSecond) return;
        lastShownSecond = seconds;

        timerText.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        timerText.color = remaining <= warningSeconds ? timerWarningColor : timerNormalColor;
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
    }
}
