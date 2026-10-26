using UnityEngine;

/// <summary>
/// Seviye ödülü hesabı. GDD: oyun içi para yıldız sayısına göre kazanılır.
///
/// Ekonomi dengesi (Yapılacaklar 9.1): araç fiyatları 2500 (Sedra) ve 5000 (Terra). Mükemmel (3 yıldız) seviye = 150 para,
/// 2x reklamla 300. Yaklaşık 17 mükemmel seviyede (reklamla ~9) Sedra, 33'te (reklamla ~17) Terra alınır.
/// Ödül LevelEndController tarafından cüzdana (SaveManager) yazılır.
/// </summary>
public static class LevelRewards
{
    /// <summary>Her yıldız için verilen para.</summary>
    public const int CoinsPerStar = 50;

    /// <summary>
    /// "Mükemmel park" bonusu (düz + çizgilerin içinde). Küçük tutuldu: 3 yıldızlı seviyenin (150) yaklaşık %13'ü.
    /// 2x reklamda bonus da ikiye katlanır (taban para olarak sayılır).
    /// </summary>
    public const int PerfectBonusCoins = 20;

    /// <summary>Verilen yıldız sayısı için kazanılan para (0-3 yıldız).</summary>
    public static int CoinsForStars(int stars)
    {
        return Mathf.Clamp(stars, 0, 3) * CoinsPerStar;
    }

    /// <summary>Seviye sonucu için kazanılan para: yıldızlar + (varsa) mükemmel park bonusu.</summary>
    public static int CoinsForResult(LevelResult result)
    {
        int coins = CoinsForStars(result.stars);
        if (result.success && result.perfectPark) coins += PerfectBonusCoins;
        return coins;
    }

    /// <summary>Sonuçtaki mükemmel park bonusu (yoksa 0). Kutlama afişi gösterir.</summary>
    public static int PerfectBonusFor(LevelResult result)
    {
        return result.success && result.perfectPark ? PerfectBonusCoins : 0;
    }
}
