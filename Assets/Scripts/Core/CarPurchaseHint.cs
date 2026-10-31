using UnityEngine;

/// <summary>
/// "Yeni araç alabilirsin" bildiriminin mantığı. Oyuncunun parası, henüz sahip olmadığı ve bu sürümde satılan bir aracın
/// fiyatına ulaştığında o aracı bulur. Her araç için bildirim yalnızca bir kez çıkar (kayıtta tutulur).
/// Arayüz tarafı (bildirim paneli) bu sınıfı sorgular; burada UI yoktur.
/// </summary>
public static class CarPurchaseHint
{
    /// <summary>"Yeni araç alabilirsin" bildiriminin çıkacağı tek araç: en ucuz araç Sedra. Diğer araçlar için bildirim çıkmaz.</summary>
    private const string HintCarId = "sedra";

    /// <summary>
    /// Bildirimi hak etmiş araç: satın alınabilir, sahip olunmayan, bildirimi gösterilmemiş ve fiyatı paraya yeten araçlar
    /// arasında en ucuzu. Yoksa null.
    /// </summary>
public static CarData FindPendingHintCar()
    {
        CarCatalog catalog = CarCatalog.Load();
        if (catalog == null) return null;

        int coins = SaveManager.Coins;

        for (int i = 0; i < catalog.Count; i++)
        {
            CarData car = catalog.Cars[i];
            if (car == null || string.IsNullOrEmpty(car.Id)) continue;
            if (car.Id != HintCarId) continue; // Bildirim yalnızca ilk satın alınabilir araç (Sedra) için çıkar.
            if (!car.IsAvailableInCurrentRelease) continue;
            if (car.Price <= 0 || car.Price > coins) continue;
            if (SaveManager.IsCarOwned(car.Id)) continue;
            if (SaveManager.IsCarHintShown(car.Id)) continue;

            return car;
        }

        return null;
    }

    /// <summary>Oyuncu garajı açtığında, o an parası yeten araçların bildirimini gösterilmiş sayar (zaten görüyor). Parası yetmeyen araçlara dokunmaz.</summary>
public static void MarkAffordableShown()
    {
        CarCatalog catalog = CarCatalog.Load();
        if (catalog == null) return;

        int coins = SaveManager.Coins;
        for (int i = 0; i < catalog.Count; i++)
        {
            CarData car = catalog.Cars[i];
            if (car == null || string.IsNullOrEmpty(car.Id)) continue;

            // Parası henüz yetmeyen araçlar işaretlenmez; para yettiğinde bildirimleri yine çıksın.
            if (car.Price > coins) continue;

            SaveManager.MarkCarHintShown(car.Id);
        }
    }

    /// <summary>Bildirim gösterildiğinde çağrılır; aynı araç için tekrar çıkmaz.</summary>
    public static void MarkShown(CarData car)
    {
        if (car != null) SaveManager.MarkCarHintShown(car.Id);
    }
}
