using UnityEngine;

/// <summary>
/// "Yeni araç alabilirsin" bildiriminin mantığı. Oyuncunun parası, henüz sahip olmadığı ve bu sürümde satılan bir aracın
/// fiyatına ulaştığında o aracı bulur. Her araç için bildirim yalnızca bir kez çıkar (kayıtta tutulur).
/// Arayüz tarafı (bildirim paneli) bu sınıfı sorgular; burada UI yoktur.
/// </summary>
public static class CarPurchaseHint
{
    /// <summary>
    /// Bildirimi hak etmiş araç: satın alınabilir, sahip olunmayan, bildirimi gösterilmemiş ve fiyatı paraya yeten araçlar
    /// arasında en ucuzu. Yoksa null.
    /// </summary>
    public static CarData FindPendingHintCar()
    {
        CarCatalog catalog = CarCatalog.Load();
        if (catalog == null) return null;

        int coins = SaveManager.Coins;
        CarData best = null;

        for (int i = 0; i < catalog.Count; i++)
        {
            CarData car = catalog.Cars[i];
            if (car == null || string.IsNullOrEmpty(car.Id)) continue;
            if (!car.IsAvailableInCurrentRelease) continue;
            if (car.Price <= 0 || car.Price > coins) continue;
            if (SaveManager.IsCarOwned(car.Id)) continue;
            if (SaveManager.IsCarHintShown(car.Id)) continue;

            if (best == null || car.Price < best.Price) best = car;
        }

        return best;
    }

    /// <summary>Katalogdaki tüm araçlar için bildirimi gösterilmiş sayar (oyuncu garajı açtığında; gelecek sürümlerin araçları dahil).</summary>
    public static void MarkAllShown()
    {
        CarCatalog catalog = CarCatalog.Load();
        if (catalog == null) return;

        for (int i = 0; i < catalog.Count; i++)
        {
            if (catalog.Cars[i] != null) SaveManager.MarkCarHintShown(catalog.Cars[i].Id);
        }
    }

    /// <summary>Bildirim gösterildiğinde çağrılır; aynı araç için tekrar çıkmaz.</summary>
    public static void MarkShown(CarData car)
    {
        if (car != null) SaveManager.MarkCarHintShown(car.Id);
    }
}
