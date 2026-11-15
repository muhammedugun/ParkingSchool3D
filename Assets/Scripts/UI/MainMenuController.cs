using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ana menü (Yapılacaklar 8.2): Oyna, Sınıflar, Garaj, Başarımlar, Liderlik, Ayarlar butonları, toplam yıldız ve para göstergesi.
///
///  - Oyna: kayıttaki ilerlemeye göre bitirilmemiş ilk seviyeyi açar (<see cref="LevelCatalog.GetContinueIndex"/>). Butonun altında
///    hangi seviyenin açılacağı yazar.
///  - Diğer butonlar kendi ekranlarını açar. Ekranlar sonraki adımlarda yapılır (Sınıflar 8.3, Ayarlar 8.4, Garaj 9.2, Başarımlar 9.3,
///    Liderlik 11.5): ekranın kök objesi ilgili alana atanınca buton onu açar. Atanmamış ekranlarda "Yakında" bildirimi gösterilir.
///
/// Toplam yıldız ve para kayıt sisteminden (<see cref="SaveManager"/>) okunur, değişince kendiliğinden güncellenir.
/// </summary>
[DisallowMultipleComponent]
public class MainMenuController : MonoBehaviour
{
    [Header("Butonlar")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button classesButton;
    [SerializeField] private Button garageButton;
    [SerializeField] private Button achievementsButton;
    [SerializeField] private Button leaderboardButton;
    [SerializeField] private Button settingsButton;

    [Header("Ekranlar (yapıldıkça atanır; boşsa \"Yakında\" gösterilir)")]
    [SerializeField] private GameObject classesScreen;
    [SerializeField] private GameObject garageScreen;
    [SerializeField] private GameObject achievementsScreen;
    [SerializeField] private GameObject leaderboardScreen;
    [SerializeField] private GameObject settingsScreen;

    [Header("Bilgi")]
    [Tooltip("Oyna butonunun altındaki yazı (hangi seviye açılacak).")]
    [SerializeField] private TMP_Text continueLabel;
    [SerializeField] private TMP_Text starsText;
    [SerializeField] private TMP_Text coinsText;

    [Tooltip("Başarımlar butonu üzerindeki rozet: ödülü alınmayı bekleyen başarım varsa görünür (Yapılacaklar 9.3).")]
    [SerializeField] private GameObject achievementsBadge;
    [SerializeField] private TMP_Text achievementsBadgeText;

    [Header("Bildirim (Yakında)")]
    [SerializeField] private CanvasGroup toast;
    [SerializeField] private float toastSeconds = 1.6f;
    [SerializeField] private float toastFadeSeconds = 0.3f;

    private bool loading;
    private Coroutine toastRoutine;

    private void Awake()
    {
        if (playButton != null) playButton.onClick.AddListener(OnPlayClicked);
        if (classesButton != null) classesButton.onClick.AddListener(() => OpenScreen(classesScreen));
        if (garageButton != null) garageButton.onClick.AddListener(() => OpenScreen(garageScreen));
        if (achievementsButton != null) achievementsButton.onClick.AddListener(() => OpenScreen(achievementsScreen));
        if (leaderboardButton != null) leaderboardButton.onClick.AddListener(() => OpenScreen(leaderboardScreen));
        if (settingsButton != null) settingsButton.onClick.AddListener(() => OpenScreen(settingsScreen));

        // GamePix'te giriş ve liderlik tablosu yoktur (GamePix SDK'sı sunmaz): liderlik düğmesi gizlenir.
        if (GamePixInfo.IsActive && leaderboardButton != null) leaderboardButton.gameObject.SetActive(false);

        if (toast != null)
        {
            toast.alpha = 0f;
            toast.gameObject.SetActive(false);
        }
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += RefreshContinueLabel;
        SaveManager.CoinsChanged += OnCoinsChanged;
        SaveManager.ProgressChanged += RefreshAll;
        SaveManager.DataReplaced += RefreshAll;
        SaveManager.AchievementsChanged += RefreshBadge;
        SaveManager.OwnedCarsChanged += RefreshBadge;
        RefreshAll();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= RefreshContinueLabel;
        SaveManager.CoinsChanged -= OnCoinsChanged;
        SaveManager.ProgressChanged -= RefreshAll;
        SaveManager.DataReplaced -= RefreshAll;
        SaveManager.AchievementsChanged -= RefreshBadge;
        SaveManager.OwnedCarsChanged -= RefreshBadge;
    }

    private void Update()
    {
        if (GameInput.BackPressed)
        {
            if (classesScreen != null && classesScreen.activeSelf) { classesScreen.SetActive(false); return; }
            if (garageScreen != null && garageScreen.activeSelf) { garageScreen.SetActive(false); return; }
            if (achievementsScreen != null && achievementsScreen.activeSelf) { achievementsScreen.SetActive(false); return; }
            if (leaderboardScreen != null && leaderboardScreen.activeSelf) { leaderboardScreen.SetActive(false); return; }
            if (settingsScreen != null && settingsScreen.activeSelf) { settingsScreen.SetActive(false); return; }
        }
    }

    // ---------------------------------------------------------------- BUTONLAR

    private void OnPlayClicked()
    {
        if (loading) return;
        loading = true;

        LevelCatalog catalog = LevelCatalog.Load();
        SceneFlow.LoadGame(catalog != null ? catalog.GetContinueIndex() : 0);
    }

    private void OpenScreen(GameObject screen)
    {
        if (loading) return;

        if (screen != null) screen.SetActive(true);
        else ShowToast();
    }

    // ---------------------------------------------------------------- GÖSTERGELER

    private void RefreshAll()
    {
        RefreshContinueLabel();
        if (starsText != null) starsText.text = SaveManager.TotalStars.ToString();
        if (coinsText != null) coinsText.text = SaveManager.Coins.ToString();
        RefreshBadge();
    }

    private void OnCoinsChanged(int coins)
    {
        if (coinsText != null) coinsText.text = coins.ToString();
    }

    private void RefreshContinueLabel()
    {
        if (continueLabel == null) return;

        LevelCatalog catalog = LevelCatalog.Load();
        LevelData level = catalog != null ? catalog.Get(catalog.GetContinueIndex()) : null;
        if (level == null)
        {
            continueLabel.text = string.Empty;
            return;
        }

        string text = Localization.Get("ui.class", level.ClassNo) + "  •  " + Localization.Get("ui.level", level.LevelNo);
        if (level.IsExam) text += "  •  " + Localization.Get("ui.exam");
        continueLabel.text = text;
    }

    /// <summary>Başarımlar butonundaki rozet: ödülü alınmayı bekleyen başarım sayısı. Hiç yoksa gizlenir.</summary>
    private void RefreshBadge()
    {
        if (achievementsBadge == null) return;

        int count = Achievements.ClaimableCount();
        achievementsBadge.SetActive(count > 0);
        if (achievementsBadgeText != null) achievementsBadgeText.text = count.ToString();
    }

    // ---------------------------------------------------------------- BİLDİRİM

    private void ShowToast()
    {
        if (toast == null) return;

        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        toast.gameObject.SetActive(true);
        toast.alpha = 1f;

        yield return new WaitForSecondsRealtime(toastSeconds);

        float t = 0f;
        while (t < toastFadeSeconds)
        {
            t += Time.unscaledDeltaTime;
            toast.alpha = 1f - Mathf.Clamp01(t / Mathf.Max(0.01f, toastFadeSeconds));
            yield return null;
        }

        toast.alpha = 0f;
        toast.gameObject.SetActive(false);
        toastRoutine = null;
    }
}
