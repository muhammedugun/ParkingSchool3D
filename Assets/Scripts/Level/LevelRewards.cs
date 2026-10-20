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

    /// <summary>Verilen yıldız sayısı için kazanılan para (0-3 yıldız).</summary>
    public static int CoinsForStars(int stars)
    {
        return Mathf.Clamp(stars, 0, 3) * CoinsPerStar;
    }
}
