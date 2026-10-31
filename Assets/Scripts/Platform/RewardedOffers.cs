using UnityEngine;

/// <summary>
/// Mağazadaki (garaj) ödüllü reklam tekliflerinin ortak kuralları (Yapılacaklar 11.3).
/// Şimdilik: reklam izle, ücretsiz para al. Ödül miktarı ve ödüller arası bekleme burada tek yerden ayarlanır.
/// Bekleme süresi oturum boyunca tutulur (gerçek zamanlı, Time.timeScale'den etkilenmez).
/// </summary>
public static class RewardedOffers
{
    /// <summary>Ücretsiz para reklamının verdiği para.</summary>
    public static int FreeCoinsReward { get { return EconomyConfig.Instance.freeCoinsReward; } }

    /// <summary>İki ücretsiz para ödülü arasındaki bekleme (sn).</summary>
    public static float FreeCoinsCooldownSeconds { get { return EconomyConfig.Instance.freeCoinsCooldownSeconds; } }

    private static float _freeCoinsReadyAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _freeCoinsReadyAt = -1f;
    }

    /// <summary>Ücretsiz para için kalan bekleme (sn). 0 = hazır.</summary>
    public static float FreeCoinsRemainingSeconds
    {
        get { return Mathf.Max(0f, _freeCoinsReadyAt - Time.realtimeSinceStartup); }
    }

    public static bool IsFreeCoinsReady
    {
        get { return FreeCoinsRemainingSeconds <= 0f; }
    }

    /// <summary>Reklam izlendi: parayı cüzdana yazar ve beklemeyi başlatır.</summary>
    public static void ClaimFreeCoins()
    {
        _freeCoinsReadyAt = Time.realtimeSinceStartup + FreeCoinsCooldownSeconds;
        SaveManager.AddCoins(FreeCoinsReward);
    }
}
