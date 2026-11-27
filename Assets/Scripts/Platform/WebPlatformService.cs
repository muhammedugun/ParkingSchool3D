#if UNITY_WEBGL
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// WebGL build'inin gercek platform servisi (GameMonetize, GamePix). Yalnizca WebGL derlemesinde secilir (bkz. <see cref="PlatformService"/>).
/// Site SDK'sina dogrudan baglanmaz: WebPlatform.jslib uzerinden o build'in WebGL sablonundaki platform-adapter.js'i cagirir.
/// Siteler yalnizca gecis / odullu reklam ve yasam dongusu sunar; giris, bulut kaydi ve liderlik tablosu yoktur.
/// Platformun desteklemedigi ozellikler sessizce "yapilamadi" sonucu doner, oyun kilitli kalmaz.
/// </summary>
public class WebPlatformService : IPlatformService
{
    // Reklam hic baslamazsa (reklam yok, engelleyici, SDK yuklenmedi) bu sure sonunda "gosterilmedi" sayilir.
    private const float AdOpenTimeout = 8f;

    private bool _rewardedBusy;
    private bool _interstitialBusy;

    private readonly WebLanguageDetector _languageDetector = new WebLanguageDetector();

    // Guvenli alan her karede yuzlerce kez sorulabilir (SafeAreaFitter): bir kare icinde yeniden hesaplanmaz.
    private int _safeAreaFrame = -1;
    private Rect _safeArea;

    public bool IsReady => true;

    // Mobil ve tablette dokunmatik kontroller acilir. JS tarafi kullanici ajanindan, Unity kendi algisindan bakar.
    public bool IsMobileDevice => WebPlatformNative.IsMobile() || Application.isMobilePlatform;

    public Rect SafeAreaPixels
    {
        get
        {
            if (_safeAreaFrame == Time.frameCount) return _safeArea;
            _safeAreaFrame = Time.frameCount;
            _safeArea = ReadSafeArea();
            return _safeArea;
        }
    }

    private static Rect ReadSafeArea()
    {
        int left = WebPlatformNative.GetSafeAreaInset(0);
        int top = WebPlatformNative.GetSafeAreaInset(1);
        int right = WebPlatformNative.GetSafeAreaInset(2);
        int bottom = WebPlatformNative.GetSafeAreaInset(3);

        if (left > 0 || top > 0 || right > 0 || bottom > 0)
        {
            float w = Screen.width - left - right;
            float h = Screen.height - top - bottom;
            if (w > 0f && h > 0f) return new Rect(left, bottom, w, h);
        }

        return Screen.safeArea;
    }

    // Bu sitelerde bulut kaydi yok: kayit yalnizca yerel depoda (PlayerPrefs) tutulur.
    public ISaveStorage CloudSaveStorage => null;

    public ILanguageDetector LanguageDetector => _languageDetector;

    // Giris yok.
    public bool IsAuthorized => false;

    public void RequestLogin(Action onLoggedIn)
    {
        // Platform girisi desteklemiyor: geri cagri yapilmaz (yalnizca giris BASARILI olursa cagrilir).
    }

    // ---------------------------------------------------------------- Reklamlar

    public bool IsRewardedAdSupported => WebPlatformNative.IsRewardedSupported();

    public void ShowRewardedAd(Action<bool> onFinished)
    {
        // Reklam desteklenmiyor ya da baska reklam acik: geri cagri hic gelmezdi, hemen "odul yok" don.
        if (_rewardedBusy || _interstitialBusy || !WebPlatformNative.IsRewardedSupported())
        {
            onFinished?.Invoke(false);
            return;
        }

        _rewardedBusy = true;
        bool rewarded = false;
        bool started = false;
        bool done = false;
        Action<string> onState = null;
        AdWatchdog watchdog = null;

        // Ne olursa olsun yalnizca bir kez ve mutlaka cagrilir: oyun reklam sonrasi asla kilitli kalmaz.
        Action<bool> finish = result =>
        {
            if (done) return;
            done = true;
            WebPlatformReceiver.RewardedStateChanged -= onState;
            if (watchdog != null) watchdog.Stop();
            _rewardedBusy = false;
            onFinished?.Invoke(result);
        };

        onState = state =>
        {
            switch (state)
            {
                case "loading":
                case "opened":
                    started = true;
                    break;
                case "rewarded":
                    started = true;
                    rewarded = true;
                    break;
                case "closed":
                    finish(rewarded);
                    break;
                case "failed":
                    finish(false);
                    break;
            }
        };

        WebPlatformReceiver.RewardedStateChanged += onState;
        watchdog = AdWatchdog.Begin(AdOpenTimeout, () => started, () => finish(false));

        try { WebPlatformNative.ShowRewarded(); }
        catch (Exception e)
        {
            Debug.LogWarning("[Platform] Odullu reklam istenemedi: " + e.Message);
            finish(false);
        }
    }

    public void ShowInterstitialAd(Action<bool> onFinished)
    {
        if (_interstitialBusy || _rewardedBusy || !WebPlatformNative.IsInterstitialSupported())
        {
            onFinished?.Invoke(false);
            return;
        }

        _interstitialBusy = true;
        bool opened = false;
        bool started = false;
        bool done = false;
        Action<string> onState = null;
        AdWatchdog watchdog = null;

        Action<bool> finish = result =>
        {
            if (done) return;
            done = true;
            WebPlatformReceiver.InterstitialStateChanged -= onState;
            if (watchdog != null) watchdog.Stop();
            _interstitialBusy = false;
            onFinished?.Invoke(result);
        };

        onState = state =>
        {
            switch (state)
            {
                case "loading":
                    started = true;
                    break;
                case "opened":
                    started = true;
                    opened = true;
                    break;
                case "closed":
                    finish(opened);
                    break;
                case "failed":
                    finish(false);
                    break;
            }
        };

        WebPlatformReceiver.InterstitialStateChanged += onState;
        watchdog = AdWatchdog.Begin(AdOpenTimeout, () => started, () => finish(false));

        try { WebPlatformNative.ShowInterstitial(); }
        catch (Exception e)
        {
            Debug.LogWarning("[Platform] Gecis reklami istenemedi: " + e.Message);
            finish(false);
        }
    }

    /// <summary>Reklam sure icinde baslamazsa geri cagriyi tetikleyen kucuk zamanlayici (gercek zamanli).</summary>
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

    // ---------------------------------------------------------------- Liderlik tablosu (bu sitelerde yok)

    public void SubmitScore(string leaderboardName, int score)
    {
    }

    public void GetLeaderboard(string leaderboardName, int topCount, int aroundCount, Action<List<LeaderboardEntry>> onLoaded)
    {
        // Oyun ici liderlik tablosu yok: bos liste don (ekran "veri yok" gosterir).
        onLoaded?.Invoke(new List<LeaderboardEntry>());
    }

    // ---------------------------------------------------------------- Analitik ve yasam dongusu

    public void SendAnalytics(string eventName, Dictionary<string, string> data = null)
    {
        // Bu sitelerde harici analitik kullanilmaz (siteler kendi panelinden olcer).
    }

    public void GameReady()
    {
        WebPlatformNative.GameReady();
    }

    public void GameplayStart()
    {
        WebPlatformNative.GameplayStart();
    }

    public void GameplayStop()
    {
        WebPlatformNative.GameplayStop();
    }
}
#endif
