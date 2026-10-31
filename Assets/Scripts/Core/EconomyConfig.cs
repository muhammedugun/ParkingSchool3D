using System;
using UnityEngine;

/// <summary>
/// Oyun ekonomisinin tek merkezi. Tüm para ödülleri, çarpanlar ve araç fiyatları burada ayarlanır.
/// Asset konumu: Assets/Resources/EconomyConfig.asset (Resources'tan yüklenir, WebGL'de de çalışır).
///
/// Hedef (reklamsız, ortalama oyuncu ~240 para/seviye):
/// Sedra seviye 8, Terra 14, Vanto 22, Flash 30'da alınır.
/// </summary>
[CreateAssetMenu(fileName = "EconomyConfig", menuName = "Parking School/Economy Config", order = 1)]
public class EconomyConfig : ScriptableObject
{
    [Serializable]
    public struct LevelMultiplierTier
    {
        [Tooltip("Bu kademenin başladığı seviye numarası (1 tabanlı, sınıftan bağımsız sıralı numara).")]
        public int fromLevel;
        [Tooltip("Seviye ödülüne uygulanan çarpan.")]
        public float multiplier;
    }

    [Serializable]
    public struct CarPrice
    {
        [Tooltip("CarData.Id ile aynı olmalı (ör. \"sedra\").")]
        public string carId;
        public int price;
    }

    [Header("Seviye ödülü")]
    [Min(0)] public int coinsPerStar = 100;
    [Min(0)] public int perfectBonusCoins = 40;

    [Tooltip("Seviye daha önceki en iyi yıldızı geçemezse ödül bu çarpanla azalır (0.5 = %50 düşer). İlk bitiriş ve daha yüksek yıldız tam ödül verir.")]
    [Range(0f, 1f)] public float replayRewardMultiplier = 0.5f;

    [Tooltip("fromLevel'e göre artan sırada olmalı. Seviye numarasına uyan en yüksek fromLevel'in çarpanı kullanılır.")]
    public LevelMultiplierTier[] levelMultipliers =
    {
        new LevelMultiplierTier { fromLevel = 1,  multiplier = 1.0f },
        new LevelMultiplierTier { fromLevel = 9,  multiplier = 1.5f },
        new LevelMultiplierTier { fromLevel = 23, multiplier = 2.0f },
    };

    [Header("Reklam")]
    [Tooltip("Seviye sonu 2x reklamında eklenen çarpan (2 = ödülün bir kopyası daha eklenir).")]
    [Min(1)] public int levelEndAdMultiplier = 2;
    [Min(0)] public int freeCoinsReward = 150;
    [Min(0)] public float freeCoinsCooldownSeconds = 120f;

    [Header("Araç fiyatları")]
    public CarPrice[] carPrices =
    {
        new CarPrice { carId = "pixi",  price = 0 },
        new CarPrice { carId = "sedra", price = 1900 },
        new CarPrice { carId = "terra", price = 2100 },
        new CarPrice { carId = "vanto", price = 2800 },
        new CarPrice { carId = "flash", price = 3800 },
    };

    /// <summary>Seviye numarasına (1 tabanlı) göre ödül çarpanı.</summary>
    public float GetLevelMultiplier(int levelNumber)
    {
        float result = 1f;
        int best = int.MinValue;
        if (levelMultipliers == null) return result;
        for (int i = 0; i < levelMultipliers.Length; i++)
        {
            var t = levelMultipliers[i];
            if (levelNumber >= t.fromLevel && t.fromLevel >= best)
            {
                best = t.fromLevel;
                result = t.multiplier;
            }
        }
        return result;
    }

    /// <summary>Araç id'sine göre fiyat. Bulunamazsa fallback döner.</summary>
    public int GetCarPrice(string carId, int fallback)
    {
        if (carPrices != null)
        {
            for (int i = 0; i < carPrices.Length; i++)
                if (carPrices[i].carId == carId) return carPrices[i].price;
        }
        return fallback;
    }

    // ---- Statik erişim ----
    private static EconomyConfig _instance;

    /// <summary>Resources'tan yüklenir. Asset yoksa varsayılan değerlerle geçici bir örnek üretir.</summary>
    public static EconomyConfig Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = Resources.Load<EconomyConfig>("EconomyConfig");
                if (_instance == null)
                {
                    Debug.LogWarning("EconomyConfig asset'i bulunamadı (Assets/Resources/EconomyConfig.asset). Varsayılan değerler kullanılıyor.");
                    _instance = CreateInstance<EconomyConfig>();
                }
            }
            return _instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { _instance = null; }
}
