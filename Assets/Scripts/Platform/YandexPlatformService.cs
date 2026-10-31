using System;
using System.Collections.Generic;
using YG;
using YG.Insides;
using YG.Utils.LB;

/// <summary>
/// Yandex Games (YG2 / Plugin Your Games) üzerinden çalışan gerçek platform servisi (Yapılacaklar 11.2).
/// Yalnızca WebGL derlemesinde seçilir (bkz. <see cref="PlatformService"/>). Bu sınıf YG2 çağrılarını sarar;
/// reklam kuralları (sayaç, ses kapatma vb.) 11.3 ve 11.4'te, kayıt ve dil 11.5'te, yaşam döngüsü 11.6'da (PlatformLifecycle + duraklat/devam bağlantısı) eklendi.
/// </summary>
public class YandexPlatformService : IPlatformService
{
    private const string RewardedAdId = "reward";
    private const string LeaderboardDefaultName = "stars";

    private bool _rewardedBusy;
    private bool _interstitialBusy;

    // Yandex skor yazma isteklerini saniyede ~1 ile sınırlar; bunun altına inmemek için asgari aralık.
    private const float SubmitMinInterval = 1.1f;
    private float _lastSubmitTime = -100f;
    private int _lastSubmittedScore = int.MinValue;
    private bool _hasPending;
    private int _pendingScore;
    private string _pendingName;
    private bool _flusherCreated;



    public YandexPlatformService()
    {
        // Yandex SDK oyunu duraklat/devam ettirmek isteyince (reklam, sekme değişimi) FocusPause tek duraklatıcı olarak kullanılır (11.6).
        YG2.onPauseGame += OnYandexPause;

        // Bulut kaydı sonradan kazanıp toplam yıldızı değiştirirse (giriş sonrası eşitleme) tablo da güncellensin.
        SaveManager.DataReplaced += () => SubmitScore(LeaderboardDefaultName, SaveManager.TotalStars);
        // SDK verisi (oyuncu dili dahil) gelince, oyuncu dil seçmediyse dil Yandex diline göre yeniden çözülür.
        YG2.onGetSDKData += () =>
        {
            if (!Localization.HasSavedLanguage) Localization.SetDetector(_languageDetector);
        };

    }

    private static void OnYandexPause(bool pause)
    {
        FocusPause.SetExternalPause(pause);
    }

    public bool IsReady => YG2.isSDKEnabled;

    private YandexSaveStorage _cloudSave;
    public ISaveStorage CloudSaveStorage => _cloudSave ?? (_cloudSave = new YandexSaveStorage());

    private readonly YandexLanguageDetector _languageDetector = new YandexLanguageDetector();
    public ILanguageDetector LanguageDetector => _languageDetector;

    public bool IsAuthorized => YG2.player.auth;

    public void RequestLogin(Action onLoggedIn)
    {
        if (YG2.player.auth)
        {
            onLoggedIn?.Invoke();
            return;
        }

        // Giriş başarılı olunca YG2 verileri yeniden yükler ve onGetSDKData tetiklenir; reddedilirse hiçbir şey olmaz.
        Action onData = null;
        onData = () =>
        {
            if (!YG2.player.auth) return;
            YG2.onGetSDKData -= onData;
            onLoggedIn?.Invoke();
        };
        YG2.onGetSDKData += onData;
        YG2.OpenAuthDialog();
    }

    public void ShowRewardedAd(Action<bool> onFinished)
    {
        // Başka reklam açıkken YG2.RewardedAdvShow sessizce döner; geri çağrı gelmez ve oyun donuk kalırdı.
        if (_rewardedBusy || YG2.nowAdsShow)
        {
            onFinished?.Invoke(false);
            return;
        }

        _rewardedBusy = true;
        bool rewarded = false;
        bool opened = false;
        bool done = false;
        Action onOpen = null;
        Action onClose = null;
        Action onError = null;
        AdWatchdog watchdog = null;

        // Ne olursa olsun yalnızca bir kez ve mutlaka çağrılır: oyun reklam sonrası asla kilitli kalmaz.
        Action<bool> finish = result =>
        {
            if (done) return;
            done = true;
            YG2.onOpenRewardedAdv -= onOpen;
            YG2.onCloseRewardedAdv -= onClose;
            YG2.onErrorRewardedAdv -= onError;
            if (watchdog != null) watchdog.Stop();
            _rewardedBusy = false;
            onFinished?.Invoke(result);
        };

        onOpen = () => opened = true;
        onClose = () => finish(rewarded);
        onError = () => finish(false);

        YG2.onOpenRewardedAdv += onOpen;
        YG2.onCloseRewardedAdv += onClose;
        YG2.onErrorRewardedAdv += onError;

        watchdog = AdWatchdog.Begin(RewardedOpenTimeout, () => opened, () => finish(false));
        YG2.RewardedAdvShow(RewardedAdId, () => rewarded = true);
    }
    // Reklam hiç açılmazsa (başka reklam açık, SDK/engelleyici sorunu) bu süre sonunda "izlenmedi" sayılır.
    private const float RewardedOpenTimeout = 8f;

    /// <summary>Reklam süre içinde açılmazsa geri çağrıyı tetikleyen küçük zamanlayıcı (gerçek zamanlı).</summary>
    private sealed class AdWatchdog : UnityEngine.MonoBehaviour
    {
        private bool _stopped;

        public static AdWatchdog Begin(float timeout, Func<bool> hasOpened, Action onTimeout)
        {
            var go = new UnityEngine.GameObject("RewardedAdWatchdog");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var w = go.AddComponent<AdWatchdog>();
            w.StartCoroutine(w.Run(timeout, hasOpened, onTimeout));
            return w;
        }

        public void Stop() { _stopped = true; }

        private System.Collections.IEnumerator Run(float timeout, Func<bool> hasOpened, Action onTimeout)
        {
            float t = 0f;
            while (t < timeout)
            {
                if (_stopped || hasOpened())
                {
                    Destroy(gameObject);
                    yield break;
                }
                t += UnityEngine.Time.unscaledDeltaTime;
                yield return null;
            }

            if (!_stopped && !hasOpened()) onTimeout?.Invoke();
            Destroy(gameObject);
        }
    }


    public void ShowInterstitialAd(Action<bool> onFinished)
    {
        if (_interstitialBusy)
        {
            onFinished?.Invoke(false);
            return;
        }

        // YG2.InterstitialAdvShow(), eklentinin kendi aralık sayacı dolmadıysa ya da başka bir reklam açıksa
        // hiçbir olay (kapandı/hata) tetiklemeden geri döner. O durumda geri çağrı hiç gelmez, oyun duraklı
        // ve sessiz kalır. Bu yüzden reklam gösterilemeyecekse hemen "gösterilmedi" diye döneriz.
        if (YG2.nowAdsShow || !YG2.isTimerAdvCompleted)
        {
            onFinished?.Invoke(false);
            return;
        }

        _interstitialBusy = true;
        Action<bool> onClose = null;
        Action onError = null;

        Action<bool> finish = result =>
        {
            YG2.onCloseInterAdvWasShow -= onClose;
            YG2.onErrorInterAdv -= onError;
            _interstitialBusy = false;
            onFinished?.Invoke(result);
        };

        onClose = wasShown => finish(wasShown);
        onError = () => finish(false);

        YG2.onCloseInterAdvWasShow += onClose;
        YG2.onErrorInterAdv += onError;
        YG2.InterstitialAdvShow();
    }

public void SubmitScore(string leaderboardName, int score)
    {
        // Yandex yalnızca giriş yapmış oyuncunun skorunu kabul eder.
        if (!YG2.player.auth) return;

        if (string.IsNullOrEmpty(leaderboardName)) leaderboardName = LeaderboardDefaultName;

        // Aynı skoru tekrar gönderme.
        if (!_hasPending && score == _lastSubmittedScore) return;

        // Çok sık istek atma: aralık dolmadıysa en son skoru beklet, süre dolunca gönderilir.
        if (UnityEngine.Time.realtimeSinceStartup - _lastSubmitTime < SubmitMinInterval)
        {
            _hasPending = true;
            _pendingScore = score;
            _pendingName = leaderboardName;
            EnsureFlusher();
            return;
        }

        SendScore(leaderboardName, score);
    }

    private void SendScore(string leaderboardName, int score)
    {
        _hasPending = false;
        _lastSubmitTime = UnityEngine.Time.realtimeSinceStartup;
        _lastSubmittedScore = score;
        YG2.SetLeaderboard(leaderboardName, score);
    }

    internal void FlushPending()
    {
        if (!_hasPending) return;
        if (!YG2.player.auth) { _hasPending = false; return; }
        if (UnityEngine.Time.realtimeSinceStartup - _lastSubmitTime < SubmitMinInterval) return;
        if (_pendingScore == _lastSubmittedScore) { _hasPending = false; return; }
        SendScore(_pendingName, _pendingScore);
    }

    private void EnsureFlusher()
    {
        if (_flusherCreated) return;
        _flusherCreated = true;
        var go = new UnityEngine.GameObject("YandexScoreFlusher");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = UnityEngine.HideFlags.HideAndDontSave;
        go.AddComponent<YandexScoreFlusher>().Init(this);
    }

    private Action<LBData> _leaderboardHandler;

    public void GetLeaderboard(string leaderboardName, int topCount, int aroundCount, Action<List<LeaderboardEntry>> onLoaded)
    {
        if (string.IsNullOrEmpty(leaderboardName)) leaderboardName = LeaderboardDefaultName;
        string targetName = leaderboardName;

        // Yanıtı gelmemiş önceki istek varsa bırakılır; yeni istek onun yerini alır.
        if (_leaderboardHandler != null) YG2.onGetLeaderboard -= _leaderboardHandler;

        Action<LBData> handler = null;
        handler = data =>
        {
            if (data == null || data.technoName != targetName) return;

            YG2.onGetLeaderboard -= handler;
            if (_leaderboardHandler == handler) _leaderboardHandler = null;

            var list = new List<LeaderboardEntry>();
            if (data.players != null && data.entries != InfoYG.NO_DATA)
            {
                foreach (LBPlayerData p in data.players)
                {
                    if (p == null) continue;

                    bool hidden = string.IsNullOrEmpty(p.name) || p.name == "anonymous" || p.name == InfoYG.ANONYMOUS;
                    list.Add(new LeaderboardEntry
                    {
                        rank = p.rank,
                        name = hidden ? string.Empty : p.name,
                        score = p.score,
                        isPlayer = YG2.player.auth && p.uniqueID == YG2.player.id
                    });
                }
            }

            list.Sort((a, b) => a.rank.CompareTo(b.rank));
            onLoaded?.Invoke(list);
        };

        _leaderboardHandler = handler;
        YG2.onGetLeaderboard += handler;
        YG2.GetLeaderboard(targetName, Math.Max(1, Math.Min(topCount, 20)), Math.Max(1, Math.Min(aroundCount, 10)), "nonePhoto");
    }

    public void SendAnalytics(string eventName, Dictionary<string, string> data = null)
    {
        if (data == null) YG2.MetricaSend(eventName);
        else YG2.MetricaSend(eventName, data);
    }

    public void GameReady() { YG2.GameReadyAPI(); }
    public void GameplayStart() { YG2.GameplayStart(); }
    public void GameplayStop() { YG2.GameplayStop(); }
}

/// <summary>Aralık yüzünden bekletilen liderlik skorunu süre dolunca gönderir.</summary>
internal class YandexScoreFlusher : UnityEngine.MonoBehaviour
{
    private YandexPlatformService _service;

    public void Init(YandexPlatformService service)
    {
        _service = service;
    }

    private void Update()
    {
        if (_service != null) _service.FlushPending();
    }
}
