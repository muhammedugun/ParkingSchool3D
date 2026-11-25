using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Başarısız ekranı (Yapılacaklar 6.7): başarısızlık nedeni, "Tekrar Dene" ve "Devam Et (Video)" butonları.
///
/// <see cref="LevelManager"/> olaylarına abone olur:
///  - LevelFailed:    ekranı açar, nedeni (çok çarpma / süre doldu) gösterir.
///  - LevelStarted:   ekranı kapatır (tekrar dene, R ile yeniden başlatma).
///  - LevelContinued: ekranı kapatır ("devam et" sonrası oyun kaldığı yerden sürer).
///
/// "Devam Et (Video)" butonu <see cref="RewardedAds"/> üzerinden (şimdilik sahte) ödüllü reklam ister;
/// reklam başarılıysa <see cref="LevelManager.ContinueAfterFail"/> çağrılır (güvenli konum, haklar ve süre yenilenir).
/// Reklam başarısızsa oyuncu cezalandırılmaz, buton yeniden açılır. Seviyedeki devam hakkı bittiyse buton gizlenir.
///
/// Tüm animasyonlar gerçek zamanlıdır (unscaled).
/// </summary>
[DisallowMultipleComponent]
public class LevelFailedController : MonoBehaviour
{
    [Header("Ekran")]
    [Tooltip("Açılıp kapanan içerik (karartma + panel). Bu bileşenin olduğu obje hep aktif kalır.")]
    [SerializeField] private GameObject screenRoot;

    [Tooltip("Açılış animasyonunda büyüyen panel.")]
    [SerializeField] private RectTransform panel;

    [Tooltip("Başarısızlık nedeni metni (Localize bileşenli).")]
    [SerializeField] private Localize reasonLabel;

    [SerializeField] private float popDuration = 0.3f;

    [Tooltip("Ekran açıldıktan sonra butonların aktif olmasına kadar bekleme (sn). Yanlışlıkla tıklamayı önler.")]
    [SerializeField] private float buttonDelay = 0.5f;

    [Header("Butonlar")]
    [SerializeField] private Button retryButton;
    [SerializeField] private Button continueButton;

    private LevelManager manager;
    private bool adPending;

    // Eski bir animasyonun ya da reklam sonucunun yeni duruma karışmaması için.
    private int session;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        if (retryButton != null) retryButton.onClick.AddListener(OnRetryClicked);
        if (continueButton != null) continueButton.onClick.AddListener(OnContinueClicked);

        if (screenRoot != null) screenRoot.SetActive(false);
    }

    private void OnEnable()
    {
        TryBind();
    }

    private void OnDisable()
    {
        Unbind();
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
        manager.LevelContinued += OnLevelStarted;
        manager.LevelFailed += OnLevelFailed;
    }

    private void Unbind()
    {
        if (manager == null) return;
        manager.LevelStarted -= OnLevelStarted;
        manager.LevelContinued -= OnLevelStarted;
        manager.LevelFailed -= OnLevelFailed;
        manager = null;
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void OnLevelStarted(LevelData level)
    {
        Hide();
    }

    private void OnLevelFailed(LevelResult result)
    {
        // Çarpma yüzünden kaybedince önce kısa vuruş anı (hit stop + sarsıntı + çarpma noktası işareti), sonra ekran.
        // Süre dolunca anında açılır: oyuncu çarpmadığı için vurulacak bir an yoktur.
        if (result.failReason == LevelFailReason.TooManyCollisions)
        {
            StopAllCoroutines();
            session++;
            int mySession = session;
            FailImpact.Play(() =>
            {
                if (this != null && mySession == session) Show(result);
            });
            return;
        }

        Show(result);
    }

    // ---------------------------------------------------------------- EKRAN

    private void Show(LevelResult result)
    {
        StopAllCoroutines();
        session++;
        adPending = false;

        if (reasonLabel != null)
        {
            reasonLabel.gameObject.SetActive(true);
            reasonLabel.SetKey(result.failReason == LevelFailReason.TimeUp ? "ui.fail_time" : "ui.fail_collisions");
        }

        // "Tekrar Dene" gecikmesiz kullanılabilir (CrazyGames: ana butonlar bekletilmez). Yalnızca reklam butonu kısa süre kapalı
        // kalır, böylece hızlı tıklayan oyuncu yanlışlıkla reklam başlatmaz.
        if (retryButton != null) retryButton.interactable = true;
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(manager != null && manager.CanContinue && RewardedAds.IsAvailable);
            continueButton.interactable = false;
        }

        if (screenRoot != null) screenRoot.SetActive(true);
        StartCoroutine(ShowRoutine(session));
    }

    private void Hide()
    {
        FailImpact.Cancel();
        StopAllCoroutines();
        session++;
        adPending = false;
        if (screenRoot != null) screenRoot.SetActive(false);
    }

    private IEnumerator ShowRoutine(int mySession)
    {
        // Panel hafifçe büyüyerek açılır.
        if (panel != null)
        {
            float t = 0f;
            while (t < popDuration)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / popDuration);
                panel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            panel.localScale = Vector3.one;
        }

        yield return new WaitForSecondsRealtime(Mathf.Max(0f, buttonDelay - popDuration));
        if (mySession != session) yield break;

        if (continueButton != null) continueButton.interactable = true;
    }

    // ---------------------------------------------------------------- BUTONLAR

private void OnRetryClicked()
    {
        if (adPending || manager == null) return;

        // Gerekirse (süre dolduysa) geçiş reklamı gösterilir, sonra seviye yeniden başlar.
        adPending = true;
        if (retryButton != null) retryButton.interactable = false;
        if (continueButton != null) continueButton.interactable = false;

        int mySession = session;
        var m = manager;
        InterstitialAds.OnLevelFailed(m.CurrentIndex + 1, () =>
        {
            // Reklam sürerken seviye başka yoldan yeniden başlatıldıysa (ör. R tuşu) sonuç yok sayılır.
            if (this == null || mySession != session) return;
            adPending = false;
            m.Restart();
        });
    }

    private void OnContinueClicked()
    {
        if (adPending || manager == null || !manager.CanContinue) return;

        adPending = true;
        if (continueButton != null) continueButton.interactable = false;
        if (retryButton != null) retryButton.interactable = false;

        int mySession = session;
        RewardedAds.ShowRewarded(success => OnContinueAdFinished(success, mySession), "level_fail_continue");
    }

    private void OnContinueAdFinished(bool success, int mySession)
    {
        // Reklam sürerken seviye yeniden başlatıldıysa ya da ekran kapandıysa sonuç yok sayılır.
        if (this == null || mySession != session) return;

        adPending = false;

        if (success && manager != null && manager.ContinueAfterFail()) return; // olay ekranı kapatır

        // Reklam yüklenmedi ya da devam edilemedi: oyuncu cezalandırılmaz, butonlar yeniden açılır.
        if (retryButton != null) retryButton.interactable = true;
        if (continueButton != null) continueButton.interactable = manager != null && manager.CanContinue;
    }
}
