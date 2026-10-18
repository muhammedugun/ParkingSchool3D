using UnityEngine;

/// <summary>
/// Seviye ödülü hesabı. GDD: oyun içi para yıldız sayısına göre kazanılır.
///
/// Değerler şimdilik YER TUTUCUDUR (seviye sonu ekranı 6.6 için). Para kazanımı ve cüzdan bağlantısı
/// Aşama 9.1'de yapılırken denge (ekonomi) değerleri belirlenecek ve bu sınıf oraya taşınacak.
/// </summary>
public static class LevelRewards
{
    /// <summary>Her yıldız için verilen para (yer tutucu).</summary>
    public const int CoinsPerStar = 10;

    /// <summary>Verilen yıldız sayısı için kazanılan para (0-3 yıldız).</summary>
    public static int CoinsForStars(int stars)
    {
        return Mathf.Clamp(stars, 0, 3) * CoinsPerStar;
    }
}
