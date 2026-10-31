using UnityEngine;

/// <summary>
/// Seviye ödülü hesabı. GDD: oyun içi para yıldız sayısına göre kazanılır.
///
/// Tüm değerler EconomyConfig asset'inden okunur (Assets/Resources/EconomyConfig.asset).
/// Formül: (yıldız x yıldız başı para + mükemmel park bonusu) x seviye çarpanı x (tekrar oynama indirimi).
/// Tekrar oynama indirimi: seviye daha önceki en iyi yıldızı geçemezse ödül replayRewardMultiplier ile çarpılır.
/// Ödül LevelEndController tarafından cüzdana (SaveManager) yazılır.
/// </summary>
public static class LevelRewards
{
    /// <summary>Her yıldız için verilen para.</summary>
    public static int CoinsPerStar { get { return EconomyConfig.Instance.coinsPerStar; } }

    /// <summary>"Mükemmel park" bonusu (düz + çizgilerin içinde). 2x reklamda bonus da ikiye katlanır (taban para olarak sayılır).</summary>
    public static int PerfectBonusCoins { get { return EconomyConfig.Instance.perfectBonusCoins; } }

    /// <summary>Verilen yıldız sayısı için kazanılan taban para (0-3 yıldız, çarpansız).</summary>
    public static int CoinsForStars(int stars)
    {
        return Mathf.Clamp(stars, 0, 3) * CoinsPerStar;
    }

    /// <summary>Seviye daha önce bitirilmiş ve bu sefer daha yüksek yıldız alınamamış mı?</summary>
    public static bool IsReducedReplay(LevelResult result)
    {
        return result.success && result.previousBestStars > 0 && result.stars <= result.previousBestStars;
    }

    /// <summary>Seviye numarası kademesi x (varsa) tekrar oynama indirimi.</summary>
    private static float RewardMultiplier(LevelResult result)
    {
        EconomyConfig cfg = EconomyConfig.Instance;
        float mult = cfg.GetLevelMultiplier(result.levelNumber);
        if (IsReducedReplay(result)) mult *= cfg.replayRewardMultiplier;
        return mult;
    }

    /// <summary>Seviye sonucu için kazanılan para: (yıldızlar + mükemmel park bonusu) x çarpanlar.</summary>
    public static int CoinsForResult(LevelResult result)
    {
        int coins = CoinsForStars(result.stars);
        if (result.success && result.perfectPark) coins += PerfectBonusCoins;
        return Mathf.RoundToInt(coins * RewardMultiplier(result));
    }

    /// <summary>Sonuçtaki mükemmel park bonusu (yoksa 0), çarpanlar uygulanmış hâliyle. Kutlama afişi gösterir.</summary>
    public static int PerfectBonusFor(LevelResult result)
    {
        if (!(result.success && result.perfectPark)) return 0;
        return Mathf.RoundToInt(PerfectBonusCoins * RewardMultiplier(result));
    }
}
