using System;
using UnityEngine;

/// <summary>
/// Geçiş (interstitial) reklam kuralları (Yapılacaklar 11.4).
///  - Yalnızca seviye geçişinde (seviye sonu ekranında "Sonraki") gösterilir.
///  - İlk seviyelerde reklam yok: <see cref="FirstAdLevelNumber"/> ve sonrasında tamamlanan seviyelerde başlar.
///  - Başarısızlık sonrası "Tekrar Dene"de de reklam çıkabilir (<see cref="OnLevelFailed"/>): yalnızca süre kuralı geçerli.
///  - Son reklamdan beri <see cref="LevelsBetweenAds"/> seviye geçildiyse YA DA <see cref="SecondsBetweenAds"/> saniye
///    geçtiyse (hangisi önce gelirse) bir sonraki seviye geçişinde reklam gösterilir.
///  - Ödüllü reklam izlenince sayaç sıfırlanır (<see cref="ResetCounter"/>, RewardedAds çağırır).
///  - Reklam sırasında oyun ve ses durdurulur (<see cref="FocusPause.SetExternalPause"/>).
/// </summary>
public static class InterstitialAds
{
    /// <summary>Reklam çıkabilecek ilk tamamlanan seviye numarası (1 tabanlı). Öncesinde reklam yok.</summary>
    public const int FirstAdLevelNumber = 5;

    /// <summary>Son reklamdan sonra kaç seviye geçilince reklam gösterilir.</summary>
    public const int LevelsBetweenAds = 3;

    /// <summary>Son reklamdan sonra kaç saniye geçince reklam gösterilir (gerçek zaman).</summary>
    public const float SecondsBetweenAds = 120f;

    private static int _levelsSinceAd;
    private static float _lastAdTime;
    private static bool _busy;
    private static bool _adShownOnce;

    // GameMonetize doğrulaması reklamın gerçekten gösterilmesini ister: orada ilk reklam 1. seviye sonunda çıkar.
    private static int FirstAdLevel => GameMonetizeInfo.IsActive ? 1 : FirstAdLevelNumber;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _levelsSinceAd = 0;
        _lastAdTime = 0f;
        _busy = false;
        _adShownOnce = false;
    }

    /// <summary>Sayacı sıfırlar (reklam gösterildi ya da ödüllü reklam izlendi).</summary>
    public static void ResetCounter()
    {
        _levelsSinceAd = 0;
        _lastAdTime = Time.realtimeSinceStartup;
    }


    /// <summary>
    /// Oyun yüklendikten hemen sonra, oynanış başlamadan önce çağrılır (GameMonetize doğrulaması bunu ister).
    /// Yalnızca GameMonetize'ta bir geçiş reklamı gösterir; diğer platformlarda hemen <paramref name="proceed"/> çağırır.
    /// </summary>
    public static void OnGameLoaded(Action proceed)
    {
        if (_busy || !GameMonetizeInfo.IsActive)
        {
            proceed?.Invoke();
            return;
        }

        Debug.Log("[InterstitialAds] acilis reklami isteniyor");
        _busy = true;
        FocusPause.SetExternalPause(true);

        PlatformService.Current.ShowInterstitialAd(shown =>
        {
            Debug.Log("[InterstitialAds] acilis reklami bitti, gosterildi=" + shown);
            _busy = false;
            FocusPause.SetExternalPause(false);
            if (shown) { _adShownOnce = true; ResetCounter(); }
            proceed?.Invoke();
        });
    }

    /// <summary>
    /// Oyuncu bir seviyeyi geçip sonraki seviyeye gitmek istediğinde çağrılır. Gerekirse geçiş reklamı gösterir;
    /// reklam bitince (ya da gösterilmeyecekse hemen) <paramref name="proceed"/> çağrılır.
    /// </summary>
    /// <param name="completedLevelNumber">Az önce tamamlanan seviyenin numarası (1 tabanlı).</param>
public static void OnLevelPassed(int completedLevelNumber, Action proceed)
    {
        _levelsSinceAd++;

        bool allowed = completedLevelNumber >= FirstAdLevel;
        bool due = _levelsSinceAd >= LevelsBetweenAds
                   || Time.realtimeSinceStartup - _lastAdTime >= SecondsBetweenAds
                   || (GameMonetizeInfo.IsActive && !_adShownOnce);

        if (_busy || !allowed || !due)
        {
            proceed?.Invoke();
            return;
        }

        ShowAd(proceed);
    }

/// <summary>
    /// Oyuncu başarısız ekranında "Tekrar Dene"ye bastığında çağrılır. Son reklamdan beri <see cref="SecondsBetweenAds"/> saniye
    /// geçtiyse reklam gösterir; reklam bitince (ya da gösterilmeyecekse hemen) <paramref name="proceed"/> çağrılır.
    /// Başarısız denemeler seviye sayacına eklenmez.
    /// </summary>
    public static void OnLevelFailed(int failedLevelNumber, Action proceed)
    {
        bool allowed = failedLevelNumber >= FirstAdLevel;
        bool due = Time.realtimeSinceStartup - _lastAdTime >= SecondsBetweenAds
                   || (GameMonetizeInfo.IsActive && !_adShownOnce);

        if (_busy || !allowed || !due)
        {
            proceed?.Invoke();
            return;
        }

        ShowAd(proceed);
    }

    private static void ShowAd(Action proceed)
    {
        _busy = true;
        FocusPause.SetExternalPause(true); // Oyun ve ses reklam boyunca kapalı.

        PlatformService.Current.ShowInterstitialAd(shown =>
        {
            _busy = false;
            FocusPause.SetExternalPause(false);
            if (shown) { _adShownOnce = true; ResetCounter(); }
            proceed?.Invoke();
        });
    }

}
