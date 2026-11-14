using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Seviye sonu (başarı) ekranı (Yapılacaklar 6.6): yıldız animasyonu, kazanılan para, "2x (video)" butonu,
/// sonraki seviye ve yeniden oyna butonları.
///
/// <see cref="LevelManager"/> olaylarına abone olur:
///  - LevelCompleted: ekranı açar, yıldızları sırayla patlatır, kazanılan parayı sayarak gösterir.
///  - LevelStarted:   ekranı kapatır (R ile yeniden başlatma, sonraki seviye, yeniden oyna).
/// Başarısız ekranı (6.7) bu sınıfın işi değildir.
///
/// "2x (video)" butonu <see cref="RewardedAds"/> üzerinden (şimdilik sahte) ödüllü reklam ister; reklam
/// başarılıysa kazanılan para 2 katına çıkar. Reklam başarısızsa oyuncu cezalandırılmaz, buton yeniden açılır.
///
/// Para cüzdana (<see cref="SaveManager"/>) yazılır (Yapılacaklar 9.1): ekran açılınca kazanılan para,
/// 2x reklam başarılı olunca ek olarak aynı miktar. <see cref="CoinsEarned"/> ve <see cref="BonusClaimed"/> olayları bilgi amaçlıdır.
///
/// Tüm animasyonlar gerçek zamanlıdır (unscaled).
/// </summary>
[DisallowMultipleComponent]
public class LevelEndController : MonoBehaviour
{
    [Header("Ekran")]
    [Tooltip("Açılıp kapanan içerik (karartma + panel). Bu bileşenin olduğu obje hep aktif kalır.")]
    [SerializeField] private GameObject screenRoot;

    [Header("Yıldızlar")]
    [Tooltip("Soldan sağa yıldız görselleri.")]
    [SerializeField] private Image[] starImages = new Image[0];
    [SerializeField] private Color starOnColor = new Color(1f, 0.82f, 0.20f, 1f);
    [SerializeField] private Color starOffColor = new Color(0.25f, 0.29f, 0.38f, 0.9f);
    [Tooltip("Ekran açıldıktan sonra ilk yıldıza kadar bekleme (sn).")]
    [SerializeField] private float starStartDelay = 0.35f;
    [Tooltip("Yıldızlar arası bekleme (sn).")]
    [SerializeField] private float starInterval = 0.4f;
    [SerializeField] private float starPopDuration = 0.45f;

    [Header("Para")]
    [SerializeField] private RectTransform coinRow;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private float coinCountDuration = 0.6f;
    [Tooltip("Oyuncunun toplam parası (cüzdan). Boşsa gösterilmez.")]
    [SerializeField] private TMP_Text totalCoinsText;

    [Header("Butonlar")]
    [SerializeField] private Button doubleButton;
    [SerializeField] private Button nextButton;
    [SerializeField] private Button restartButton;

    /// <summary>Seviye sonu ekranı açıldığında kazanılan (2x öncesi) para ile tetiklenir. Cüzdan (9.1) buna bağlanır.</summary>
    public event Action<LevelResult, int> CoinsEarned;

    /// <summary>2x reklamı izlenince verilen EK para ile tetiklenir.</summary>
    public event Action<LevelResult, int> BonusClaimed;

    private LevelManager manager;
    private LevelResult currentResult;
    private int baseCoins;
    private int shownCoins;
    private int walletBefore;
    private bool doubled;
    private bool adPending;

    // Eski bir animasyonun ya da reklam sonucunun yeni seviyeye karışmaması için.
    private int session;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        if (doubleButton != null) doubleButton.onClick.AddListener(OnDoubleClicked);
        if (nextButton != null) nextButton.onClick.AddListener(OnNextClicked);
        if (restartButton != null) restartButton.onClick.AddListener(OnRestartClicked);

        if (screenRoot != null) screenRoot.SetActive(false);
    }

    private void OnEnable()
    {
        TryBind();
    }

    private void OnDisable()
    {
        Unbind();
        ParkCelebration.Cancel();
        StopAllCoroutines();
        session++;
        adPending = false;
        if (screenRoot != null) screenRoot.SetActive(false);
    }

    private void Update()
    {
        // LevelManager bu bileşenden sonra açılmış olabilir.
        if (manager == null) TryBind();
    }

    // ---------------------------------------------------------------- BAĞLANTI

    private void TryBind()
    {
        if (manager != null) return;

        manager = LevelManager.Current;
        if (manager == null) return;

        manager.LevelStarted += OnLevelStarted;
        manager.LevelCompleted += OnLevelCompleted;
    }

    private void Unbind()
    {
        if (manager == null) return;
        manager.LevelStarted -= OnLevelStarted;
        manager.LevelCompleted -= OnLevelCompleted;
        manager = null;
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void OnLevelStarted(LevelData level)
    {
        Hide();
    }

    private void OnLevelCompleted(LevelResult result)
    {
        // Önce kutlama (konfeti + kısa ağır çekim), bitince ekran açılır. Yeniden başlatılırsa Hide() iptal eder.
        Transform carTransform = manager != null && manager.Car != null ? manager.Car.transform : null;
        ParkCelebration.Play(carTransform, result.stars, result.perfectPark, LevelRewards.PerfectBonusFor(result), () => Show(result));
    }

    // ---------------------------------------------------------------- EKRAN

    private void Show(LevelResult result)
    {
        StopAllCoroutines();
        session++;

        currentResult = result;
        walletBefore = SaveManager.Coins;
        baseCoins = LevelRewards.CoinsForResult(result);
        shownCoins = 0;
        doubled = false;
        adPending = false;

        PrepareStars(result.stars);
        SetCoinText(0);

        // Ana butonlar (Sonraki Seviye / Yeniden Başlat) gecikmesiz, ekran açılır açılmaz kullanılabilir (CrazyGames:
        // oyuncuyu bekletmek ya da reklama yönlendirmek yok). Para zaten cüzdana yazıldığı için animasyon sürerken geçmek güvenlidir.
        // Yalnızca reklam butonu, ödül miktarı netleşene kadar (para sayımı bitene dek) kapalı kalır; oyuncuyu engellemez.
        if (doubleButton != null)
        {
            doubleButton.gameObject.SetActive(baseCoins > 0 && RewardedAds.IsAvailable);
            doubleButton.interactable = false;
        }
        if (nextButton != null)
        {
            nextButton.gameObject.SetActive(manager != null && manager.HasNextLevel);
            nextButton.interactable = true;
        }
        if (restartButton != null) restartButton.interactable = true;

        if (screenRoot != null) screenRoot.SetActive(true);

        SaveManager.AddCoins(baseCoins);
        CoinsEarned?.Invoke(result, baseCoins);
        StartCoroutine(ShowRoutine(result.stars, session));
    }

    private void Hide()
    {
        ParkCelebration.Cancel();
        HideInternal();
    }

    private void HideInternal()
    {
        StopAllCoroutines();
        session++;
        adPending = false;
        if (screenRoot != null) screenRoot.SetActive(false);
    }

    private void PrepareStars(int earned)
    {
        for (int i = 0; i < starImages.Length; i++)
        {
            Image star = starImages[i];
            if (star == null) continue;

            bool isEarned = i < earned;
            star.color = isEarned ? starOnColor : starOffColor;
            star.rectTransform.localScale = isEarned ? Vector3.zero : Vector3.one;
            star.rectTransform.localRotation = Quaternion.identity;
        }
    }

    private IEnumerator ShowRoutine(int earnedStars, int mySession)
    {
        yield return new WaitForSecondsRealtime(starStartDelay);

        for (int i = 0; i < starImages.Length && i < earnedStars; i++)
        {
            if (starImages[i] != null)
            {
                StartCoroutine(PopRoutine(starImages[i].rectTransform));
                UiStarSparkle.Burst(starImages[i].rectTransform, starOnColor); // 7.5: yıldız parlaması
            }
            yield return new WaitForSecondsRealtime(starInterval);
        }

        // Son yıldız oturduktan sonra para sayılır.
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, starPopDuration - starInterval));
        yield return CountCoinsRoutine(0, baseCoins);

        if (mySession != session) yield break;

        if (doubleButton != null) doubleButton.interactable = true;
    }

    // ---------------------------------------------------------------- ANİMASYONLAR

    private IEnumerator PopRoutine(RectTransform target)
    {
        float t = 0f;
        while (t < starPopDuration && target != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / starPopDuration);
            target.localScale = Vector3.one * EaseOutBack(k);
            target.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-35f, 0f, 1f - (1f - k) * (1f - k)));
            yield return null;
        }
        if (target != null)
        {
            target.localScale = Vector3.one;
            target.localRotation = Quaternion.identity;
        }
    }

    private IEnumerator CountCoinsRoutine(int from, int to)
    {
        if (coinCountDuration <= 0f || from == to)
        {
            SetCoinText(to);
            yield break;
        }

        float t = 0f;
        while (t < coinCountDuration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / coinCountDuration);
            SetCoinText(Mathf.RoundToInt(Mathf.Lerp(from, to, k)));
            yield return null;
        }
        SetCoinText(to);
    }

    private IEnumerator PulseCoinRoutine()
    {
        if (coinRow == null) yield break;

        const float duration = 0.4f;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            coinRow.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, k * k);
            yield return null;
        }
        coinRow.localScale = Vector3.one;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    private void SetCoinText(int value)
    {
        shownCoins = value;
        if (coinText != null) coinText.text = "+" + value;
        if (totalCoinsText != null) totalCoinsText.text = Localization.Get("ui.total_coins", walletBefore + value);
    }

    // ---------------------------------------------------------------- BUTONLAR

    private void OnDoubleClicked()
    {
        if (doubled || adPending) return;

        adPending = true;
        if (doubleButton != null) doubleButton.interactable = false;

        int mySession = session;
        int bonusCoins = baseCoins * Mathf.Max(0, EconomyConfig.Instance.levelEndAdMultiplier - 1);
        RewardedAds.ShowRewarded(success => OnDoubleAdFinished(success, mySession, bonusCoins), "level_end_double");
    }

    private void OnDoubleAdFinished(bool success, int mySession, int bonusCoins)
    {
        // Reklam izlendiyse ödül her durumda verilir (oyuncu reklam sürerken seviyeyi yeniden başlatmış olsa bile).
        if (success) SaveManager.AddCoins(bonusCoins);

        // Ekran kapandıysa ya da seviye yeniden başladıysa arayüz güncellenmez.
        if (this == null || mySession != session) return;

        adPending = false;

        if (!success)
        {
            // Reklam yüklenmedi: oyuncu cezalandırılmaz, buton yeniden açılır.
            if (doubleButton != null) doubleButton.interactable = true;
            return;
        }

        doubled = true;
        int from = shownCoins;
        int to = baseCoins + bonusCoins;

        if (doubleButton != null) doubleButton.gameObject.SetActive(false);

        BonusClaimed?.Invoke(currentResult, baseCoins);
        StartCoroutine(CountCoinsRoutine(from, to));
        StartCoroutine(PulseCoinRoutine());
    }

    private void OnNextClicked()
    {
        if (adPending || manager == null) return;
        if (SceneFader.IsBusy) return;

        // Seviye geçişinde gerekirse geçiş reklamı gösterilir (11.4), sonra sonraki seviyeye geçilir.
        adPending = true;
        int mySession = session;
        InterstitialAds.OnLevelPassed(manager.CurrentIndex + 1, () =>
        {
            if (this == null || mySession != session) return;
            adPending = false;
            if (manager == null || SceneFader.IsBusy) return;
            SceneFader.Dip(() => { if (manager != null) manager.NextLevel(); });
        });
    }

    private void OnRestartClicked()
    {
        if (adPending || manager == null) return;
        if (SceneFader.IsBusy) return;
        SceneFader.Dip(() => { if (manager != null) manager.Restart(); });
    }
}
