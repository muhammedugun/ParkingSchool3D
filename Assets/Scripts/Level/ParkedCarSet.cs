using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Park halindeki araçların model havuzu (Yapılacaklar 4.6): hangi araç prefab'ları hangi sıklıkla çıkacak ve hangi
/// boya paletiyle boyanacak. <see cref="ParkedCarSpawner"/> bu havuzdan rastgele bir model seçer.
///
/// Havuz "Parking School > Level > Build Parked Cars" menüsüyle üretilir. Ağırlıkları elle değiştirmek güvenlidir;
/// menü yeniden çalıştırıldığında mevcut ağırlıklar korunur.
/// </summary>
[CreateAssetMenu(fileName = "ParkedCarSet", menuName = "Parking School/Parked Car Set")]
public class ParkedCarSet : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public ParkedCar prefab;

        [Min(0f)] public float weight;
    }

    [Tooltip("Spawner'ın seçtiği araca uygulayacağı boya paleti.")]
    [SerializeField] private ParkedCarPalette palette;

    [SerializeField] private Entry[] cars = new Entry[0];

    public ParkedCarPalette Palette => palette;

    public int Count => cars != null ? cars.Length : 0;

    public IReadOnlyList<Entry> Cars => cars;

    /// <summary>Ağırlıklara göre bir araç prefab'ı seçer. Seçilebilir araç yoksa null döner.</summary>
    public ParkedCar PickPrefab(System.Random rng)
    {
        if (cars == null || cars.Length == 0) return null;

        float total = 0f;
        for (int i = 0; i < cars.Length; i++)
        {
            if (IsPickable(i)) total += cars[i].weight;
        }

        if (total <= 0f) return null;

        double roll = rng.NextDouble() * total;
        for (int i = 0; i < cars.Length; i++)
        {
            if (!IsPickable(i)) continue;
            roll -= cars[i].weight;
            if (roll <= 0.0) return cars[i].prefab;
        }

        // Yuvarlama payı: son seçilebilir araç.
        for (int i = cars.Length - 1; i >= 0; i--)
        {
            if (IsPickable(i)) return cars[i].prefab;
        }

        return null;
    }

    private bool IsPickable(int index)
    {
        return cars[index].prefab != null && cars[index].weight > 0f;
    }

    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void Configure(ParkedCarPalette newPalette, Entry[] entries)
    {
        palette = newPalette;
        cars = entries ?? new Entry[0];
    }
}
