using System;
using UnityEngine;

/// <summary>
/// Geçiş (interstitial) reklam kuralları (Yapılacaklar 11.4).
///  - Yalnızca seviye geçişinde (seviye sonu ekranında "Sonraki") gösterilir.
///  - İlk seviyelerde reklam yok: <see cref="FirstAdLevelNumber"/> ve sonrasında tamamlanan seviyelerde başlar.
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
    public const float SecondsBetweenAds = 180f;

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
