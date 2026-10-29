using System;
using System.Collections.Generic;
using YG;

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

    public YandexPlatformService()
    {
        // Yandex SDK oyunu duraklat/devam ettirmek isteyince (reklam, sekme değişimi) FocusPause tek duraklatıcı olarak kullanılır (11.6).
        YG2.onPauseGame += OnYandexPause;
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
        if (_rewardedBusy)
        {
            onFinished?.Invoke(false);
            return;
        }

        _rewardedBusy = true;
        bool rewarded = false;
        Action onClose = null;
        Action onError = null;

        Action<bool> finish = result =>
        {
            YG2.onCloseRewardedAdv -= onClose;
            YG2.onErrorRewardedAdv -= onError;
            _rewardedBusy = false;
            onFinished?.Invoke(result);
        };

        onClose = () => finish(rewarded);
        onError = () => finish(false);

        YG2.onCloseRewardedAdv += onClose;
        YG2.onErrorRewardedAdv += onError;
        YG2.RewardedAdvShow(RewardedAdId, () => rewarded = true);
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
        if (string.IsNullOrEmpty(leaderboardName)) leaderboardName = LeaderboardDefaultName;
        YG2.SetLeaderboard(leaderboardName, score);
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
