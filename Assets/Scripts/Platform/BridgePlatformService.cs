#if UNITY_WEBGL
using System;
using System.Collections.Generic;
using System.Globalization;
using Playgama;
using Playgama.Modules.Advertisement;
using Playgama.Modules.Leaderboards;
using Playgama.Modules.Platform;
using UnityEngine;

/// <summary>
/// Playgama Bridge üzerinden çalışan gerçek platform servisi (Yandex Games, CrazyGames, Poki vb. için tek kod).
/// Yalnızca WebGL derlemesinde seçilir (bkz. <see cref="PlatformService"/>). Platformun desteklemediği özellikler
/// (reklam, liderlik tablosu, giriş) sessizce "yapılamadı" sonucu döner; oyun kilitli kalmaz.
/// </summary>
public class BridgePlatformService : IPlatformService
{
    private const string RewardedPlacement = "reward";
    private const string LeaderboardDefaultName = "stars";

    // Reklam hiç açılmazsa / durum değişmezse bu süre sonunda "gösterilmedi" sayılır.
    private const float AdOpenTimeout = 8f;

    private bool _rewardedBusy;
    private bool _interstitialBusy;
    private bool _gameplayStartedOnce;

    // Skor yazma isteklerini sınırlamak için asgari aralık (Yandex ~saniyede 1).
    private const float SubmitMinInterval = 1.1f;
    private float _lastSubmitTime = -100f;
    private int _lastSubmittedScore = int.MinValue;
    private bool _hasPending;
    private int _pendingScore;
    private string _pendingName;
    private bool _flusherCreated;

    private BridgeSaveStorage _cloudSave;
    private readonly BridgeLanguageDetector _languageDetector = new BridgeLanguageDetector();

    public BridgePlatformService()
    {
        // Platform oyunu duraklat/devam ettirmek isteyince (reklam, sekme değişimi) FocusPause tek duraklatıcı olarak kullanılır.
        Bridge.platform.pauseStateChanged += OnPlatformPause;

        // Bulut kaydı sonradan kazanıp toplam yıldızı değiştirirse tablo da güncellensin.
        SaveManager.DataReplaced += () => SubmitScore(LeaderboardDefaultName, SaveManager.TotalStars);
    }

    private static void OnPlatformPause(bool pause)
    {
        FocusPause.SetExternalPause(pause);
    }

    public bool IsReady => Bridge.instance != null;
    // Yandex deviceType: mobile / tablet / desktop / tv. Dokunmatik kontroller mobil ve tablette açılır.
    // Bridge henüz hazır değilse tarayıcının kendi mobil algısına düşer.
    public bool IsMobileDevice
    {
        get
        {
            try
            {
                if (Bridge.instance != null)
                {
                    var type = Bridge.device.type;
                    return type == Playgama.Modules.Device.DeviceType.Mobile
                        || type == Playgama.Modules.Device.DeviceType.Tablet;
                }
            }
            catch (Exception) { }
            return Application.isMobilePlatform;
        }
    }

    public Rect SafeAreaPixels
    {
        get
        {
            try
            {
                if (Bridge.instance != null)
                {
                    var sa = Bridge.device.safeArea;
                    if (sa != null && (sa.top > 0 || sa.bottom > 0 || sa.left > 0 || sa.right > 0))
                    {
                        float sw = Screen.width;
                        float sh = Screen.height;
                        float x = sa.left;
                        float y = sa.bottom;
                        float w = sw - sa.left - sa.right;
                        float h = sh - sa.top - sa.bottom;
                        if (w > 0f && h > 0f) return new Rect(x, y, w, h);
                    }
                }
            }
            catch (Exception) { }
            return Screen.safeArea;
        }
    }


    public ISaveStorage CloudSaveStorage => _cloudSave ?? (_cloudSave = new BridgeSaveStorage());

    public ILanguageDetector LanguageDetector => _languageDetector;

    public bool IsAuthorized => Bridge.player.isAuthorized;

    public void RequestLogin(Action onLoggedIn)
    {
        if (Bridge.player.isAuthorized)
        {
            onLoggedIn?.Invoke();
            return;
        }

        // Platform girişi desteklemiyorsa ya da oyuncu reddederse geri çağrı yapılmaz.
        if (!Bridge.player.isAuthorizationSupported) return;

        Bridge.player.Authorize(null, success =>
        {
            if (!success || !Bridge.player.isAuthorized) return;

            // Giriş sonrası bulut verisi değişmiş olabilir: kayıt yeniden okunur, çakışmayı SaveManager çözer.
            if (_cloudSave != null) _cloudSave.NotifyDataChanged();
            onLoggedIn?.Invoke();
        });
    }

    // ---------------------------------------------------------------- Reklamlar

    public bool IsRewardedAdSupported
    {
        get
        {
            try { return Bridge.instance != null && Bridge.advertisement.isRewardedSupported; }
            catch (Exception) { return false; }
        }
    }

    public void ShowRewardedAd(Action<bool> onFinished)
    {
        var ads = Bridge.advertisement;

        // Reklam desteklenmiyor ya da başka reklam açık/yükleniyor: geri çağrı hiç gelmezdi, hemen "ödül yok" dön.
        if (_rewardedBusy || !ads.isRewardedSupported || IsAnyAdActive(ads))
        {
            onFinished?.Invoke(false);
            return;
        }

        _rewardedBusy = true;
        bool rewarded = false;
        bool started = false;
        bool done = false;
        Action<RewardedState> onState = null;
        AdWatchdog watchdog = null;

        // Ne olursa olsun yalnızca bir kez ve mutlaka çağrılır: oyun reklam sonrası asla kilitli kalmaz.
        Action<bool> finish = result =>
        {
            if (done) return;
            done = true;
            ads.rewardedStateChanged -= onState;
            if (watchdog != null) watchdog.Stop();
            _rewardedBusy = false;
            onFinished?.Invoke(result);
        };

        onState = state =>
        {
            switch (state)
            {
                case RewardedState.Loading:
                case RewardedState.Opened:
                    started = true;
                    break;
                case RewardedState.Rewarded:
                    started = true;
                    rewarded = true;
                    break;
                case RewardedState.Closed:
                    finish(rewarded);
                    break;
                case RewardedState.Failed:
                    finish(false);
                    break;
            }
        };

        ads.rewardedStateChanged += onState;
        watchdog = AdWatchdog.Begin(AdOpenTimeout, () => started, () => finish(false));
        ads.ShowRewarded(RewardedPlacement);
    }

    public void ShowInterstitialAd(Action<bool> onFinished)
    {
        var ads = Bridge.advertisement;

        if (_interstitialBusy || !ads.isInterstitialSupported || IsAnyAdActive(ads))
        {
            onFinished?.Invoke(false);
            return;
        }

        _interstitialBusy = true;
        bool opened = false;
        bool started = false;
        bool done = false;
        Action<InterstitialState> onState = null;
        AdWatchdog watchdog = null;

        Action<bool> finish = result =>
        {
            if (done) return;
            done = true;
            ads.interstitialStateChanged -= onState;
            if (watchdog != null) watchdog.Stop();
            _interstitialBusy = false;
            onFinished?.Invoke(result);
        };

        onState = state =>
        {
            switch (state)
            {
                case InterstitialState.Loading:
                    started = true;
                    break;
                case InterstitialState.Opened:
                    started = true;
                    opened = true;
                    break;
                case InterstitialState.Closed:
                    finish(opened);
                    break;
                case InterstitialState.Failed:
                    finish(false);
                    break;
            }
        };

        ads.interstitialStateChanged += onState;
        watchdog = AdWatchdog.Begin(AdOpenTimeout, () => started, () => finish(false));
        ads.ShowInterstitial();
    }

    private static bool IsAnyAdActive(AdvertisementModule ads)
    {
        return ads.rewardedState == RewardedState.Loading || ads.rewardedState == RewardedState.Opened
            || ads.interstitialState == InterstitialState.Loading || ads.interstitialState == InterstitialState.Opened;
    }

    /// <summary>Reklam süre içinde başlamazsa geri çağrıyı tetikleyen küçük zamanlayıcı (gerçek zamanlı).</summary>
    private sealed class AdWatchdog : MonoBehaviour
    {
        private bool _stopped;

        public static AdWatchdog Begin(float timeout, Func<bool> hasStarted, Action onTimeout)
        {
            var go = new GameObject("AdWatchdog");
            DontDestroyOnLoad(go);
            var w = go.AddComponent<AdWatchdog>();
            w.StartCoroutine(w.Run(timeout, hasStarted, onTimeout));
            return w;
        }

        public void Stop() { _stopped = true; }

        private System.Collections.IEnumerator Run(float timeout, Func<bool> hasStarted, Action onTimeout)
        {
            float t = 0f;
            while (t < timeout)
            {
                if (_stopped || hasStarted())
                {
                    Destroy(gameObject);
                    yield break;
                }
                t += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!_stopped && !hasStarted()) onTimeout?.Invoke();
            Destroy(gameObject);
        }
    }

    // ---------------------------------------------------------------- Liderlik tablosu

    public void SubmitScore(string leaderboardName, int score)
    {
        // Yalnızca giriş yapmış oyuncunun skoru ve liderlik tablosu olan platformlarda gönderilir.
        if (!Bridge.player.isAuthorized) return;
        if (Bridge.leaderboards.type == LeaderboardType.NotAvailable) return;

        if (string.IsNullOrEmpty(leaderboardName)) leaderboardName = LeaderboardDefaultName;

        // Aynı skoru tekrar gönderme.
        if (!_hasPending && score == _lastSubmittedScore) return;

        // Çok sık istek atma: aralık dolmadıysa en son skoru beklet, süre dolunca gönderilir.
        if (Time.realtimeSinceStartup - _lastSubmitTime < SubmitMinInterval)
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
        _lastSubmitTime = Time.realtimeSinceStartup;
        _lastSubmittedScore = score;
        Bridge.leaderboards.SetScore(leaderboardName, score);
    }

    internal void FlushPending()
    {
        if (!_hasPending) return;
        if (!Bridge.player.isAuthorized) { _hasPending = false; return; }
        if (Time.realtimeSinceStartup - _lastSubmitTime < SubmitMinInterval) return;
        if (_pendingScore == _lastSubmittedScore) { _hasPending = false; return; }
        SendScore(_pendingName, _pendingScore);
    }

    private void EnsureFlusher()
    {
        if (_flusherCreated) return;
        _flusherCreated = true;
        var go = new GameObject("BridgeScoreFlusher");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<BridgeScoreFlusher>().Init(this);
    }

    public void GetLeaderboard(string leaderboardName, int topCount, int aroundCount, Action<List<LeaderboardEntry>> onLoaded)
    {
        if (string.IsNullOrEmpty(leaderboardName)) leaderboardName = LeaderboardDefaultName;

        // Bu platformda oyun içi liderlik tablosu yoksa boş liste dön (ekran "veri yok" gösterir).
        if (Bridge.leaderboards.type != LeaderboardType.InGame)
        {
            onLoaded?.Invoke(new List<LeaderboardEntry>());
            return;
        }

        Bridge.leaderboards.GetEntries(leaderboardName, (success, entries) =>
        {
            var list = new List<LeaderboardEntry>();

            if (success && entries != null)
            {
                string playerId = Bridge.player.isAuthorized ? Bridge.player.id : null;

                foreach (var e in entries)
                {
                    if (e == null) continue;

                    string name = Get(e, "name");
                    bool hidden = string.IsNullOrEmpty(name) || name == "anonymous";
                    string id = Get(e, "id");

                    list.Add(new LeaderboardEntry
                    {
                        rank = ParseInt(Get(e, "rank")),
                        name = hidden ? string.Empty : name,
                        score = ParseInt(Get(e, "score")),
                        isPlayer = !string.IsNullOrEmpty(playerId) && id == playerId
                    });
                }
            }

            list.Sort((a, b) => a.rank.CompareTo(b.rank));
            onLoaded?.Invoke(list);
        });
    }

    private static string Get(Dictionary<string, string> dict, string key)
    {
        string value;
        return dict.TryGetValue(key, out value) ? value : null;
    }

    private static int ParseInt(string s)
    {
        int n;
        return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
    }

    // ---------------------------------------------------------------- Analitik ve yaşam döngüsü

    // Yandex Metrica sayaç numarası (yalnızca Yandex Games üzerinde yüklenir, bkz. MetricaBridge.jslib).
    private const int MetricaCounterId = 113954669;

#if !UNITY_EDITOR && !GAMEPIX_BUILD
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern void MetricaGoal_js(int counterId, string name, string json);
#endif

    public void SendAnalytics(string eventName, Dictionary<string, string> data = null)
    {
        Dictionary<string, object> payload = null;
        if (data != null)
        {
            payload = new Dictionary<string, object>();
            foreach (var kv in data) payload[kv.Key] = kv.Value;
        }

        Bridge.analytics.Send(eventName, payload);

#if !UNITY_EDITOR && !GAMEPIX_BUILD
        MetricaGoal_js(MetricaCounterId, eventName, ToJson(data));
#endif
    }

    private static string ToJson(Dictionary<string, string> data)
    {
        if (data == null || data.Count == 0) return string.Empty;

        var sb = new System.Text.StringBuilder("{");
        bool first = true;
        foreach (var kv in data)
        {
            if (!first) sb.Append(',');
            first = false;
            sb.Append('"').Append(Escape(kv.Key)).Append("\":\"").Append(Escape(kv.Value)).Append('"');
        }
        return sb.Append('}').ToString();
    }

    private static string Escape(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");
    }

    public void GameReady()
    {
        Bridge.platform.SendMessage(PlatformMessage.GameReady);
    }

    public void GameplayStart()
    {
        // İlk başlangıç LevelStarted, duraklatmadan sonraki devam LevelResumed olarak bildirilir.
        Bridge.platform.SendMessage(_gameplayStartedOnce ? PlatformMessage.LevelResumed : PlatformMessage.LevelStarted);
        _gameplayStartedOnce = true;
    }

    public void GameplayStop()
    {
        Bridge.platform.SendMessage(PlatformMessage.LevelPaused);
    }
}

/// <summary>Aralık yüzünden bekletilen liderlik skorunu süre dolunca gönderir.</summary>
internal class BridgeScoreFlusher : MonoBehaviour
{
    private BridgePlatformService _service;

    public void Init(BridgePlatformService service)
    {
        _service = service;
    }

    private void Update()
    {
        if (_service != null) _service.FlushPending();
    }
}
#endif
