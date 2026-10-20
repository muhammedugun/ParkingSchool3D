using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyundaki tüm araçların (<see cref="CarData"/>) listesi. Menü sahnesi (seçili aracın gösterimi) ve Game sahnesi
/// (oyuncu aracının doğması) kayıttaki seçili araç kimliğinden bu listeyle aracı bulur; Garaj (9.2) da bunu kullanır.
/// Sıra: Pixi, Sedra, Terra, Vanto, Flash (GDD Bölüm 5). Gelecek araçlar da listededir; gösterilip gösterilmeyeceği
/// <see cref="CarData.IsAvailableInCurrentRelease"/> ile belirlenir.
///
/// Asset: Assets/Resources/CarCatalog.asset
/// </summary>
[CreateAssetMenu(fileName = "CarCatalog", menuName = "Parking School/Car Catalog", order = 1)]
public class CarCatalog : ScriptableObject
{
    public const string ResourcePath = "CarCatalog";

    [SerializeField] private CarData[] cars = new CarData[0];

    public IReadOnlyList<CarData> Cars => cars;
    public int Count => cars != null ? cars.Length : 0;

    /// <summary>Resources'taki katalog. Yoksa null.</summary>
    public static CarCatalog Load()
    {
        return Resources.Load<CarCatalog>(ResourcePath);
    }

    public CarData GetById(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        for (int i = 0; i < Count; i++)
        {
            if (cars[i] != null && cars[i].Id == id) return cars[i];
        }
        return null;
    }

    /// <summary>
    /// Kayıttaki seçili araç. Bulunamazsa (ör. kayıtta silinmiş bir kimlik) başlangıç aracı, o da yoksa listedeki ilk araç.
    /// </summary>
    public CarData GetSelected()
    {
        CarData selected = GetById(SaveManager.SelectedCarId);
        if (selected != null) return selected;

        selected = GetById(SaveManager.StarterCarId);
        if (selected != null) return selected;

        for (int i = 0; i < Count; i++)
        {
            if (cars[i] != null) return cars[i];
        }
        return null;
    }
}
