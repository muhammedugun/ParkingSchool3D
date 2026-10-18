using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Park halindeki araçların boya renkleri (Yapılacaklar 4.6). Her kayıt, CarKit'in colormap dokusunun yalnızca kaporta
/// boyası hücreleri yeniden boyanmış bir materyaldir (cam, lastik ve plastik parçalar aynı kalır).
///
/// Ağırlık, rengin ne kadar sık seçileceğini belirler: beyaz, gri ve antrasit gibi sakin renkler sık, canlı renkler
/// (sarı, turuncu, mor) daha seyrek çıkar. Ağırlık 0 olan renk hiç seçilmez.
///
/// Materyaller ve doku dosyaları "Parking School > Level > Build Parked Cars" menüsüyle üretilir.
/// </summary>
[CreateAssetMenu(fileName = "ParkedCarPalette", menuName = "Parking School/Parked Car Palette")]
public class ParkedCarPalette : ScriptableObject
{
    [Serializable]
    public struct Paint
    {
        public string name;
        public Material material;

        [Min(0f)] public float weight;
    }

    [SerializeField] private Paint[] paints = new Paint[0];

    public int Count => paints != null ? paints.Length : 0;

    public IReadOnlyList<Paint> Paints => paints;

    public Material GetMaterial(int index)
    {
        if (paints == null || index < 0 || index >= paints.Length) return null;
        return paints[index].material;
    }

    public string GetPaintName(int index)
    {
        if (paints == null || index < 0 || index >= paints.Length) return string.Empty;
        return paints[index].name;
    }

    /// <summary>
    /// Ağırlıklara göre bir renk indeksi seçer. avoidIndex verilirse (ve başka seçenek varsa) o renk atlanır;
    /// yan yana aynı rengin gelmesini azaltmak için kullanılabilir. Seçilebilir renk yoksa -1 döner.
    /// </summary>
    public int PickIndex(System.Random rng, int avoidIndex = -1)
    {
        if (paints == null || paints.Length == 0) return -1;

        float total = 0f;
        for (int i = 0; i < paints.Length; i++)
        {
            if (IsPickable(i, avoidIndex)) total += paints[i].weight;
        }

        if (total <= 0f)
        {
            // Kaçınılacak renkten başka seçenek kalmadıysa kısıtı gevşet.
            return avoidIndex >= 0 ? PickIndex(rng, -1) : -1;
        }

        double roll = rng.NextDouble() * total;
        for (int i = 0; i < paints.Length; i++)
        {
            if (!IsPickable(i, avoidIndex)) continue;
            roll -= paints[i].weight;
            if (roll <= 0.0) return i;
        }

        // Yuvarlama payı: son seçilebilir renk.
        for (int i = paints.Length - 1; i >= 0; i--)
        {
            if (IsPickable(i, avoidIndex)) return i;
        }

        return -1;
    }

    private bool IsPickable(int index, int avoidIndex)
    {
        return index != avoidIndex && paints[index].material != null && paints[index].weight > 0f;
    }

    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void SetPaints(Paint[] newPaints)
    {
        paints = newPaints ?? new Paint[0];
    }
}
