using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Oyundaki tüm seviyelerin oynanma sırasıyla listesi (tek kaynak). Hem Game sahnesindeki <see cref="LevelManager"/> hem de
/// menüler (Oyna, sınıf/seviye seçimi) bu listeyi kullanır; menü sahnesinde LevelManager olmadığı için liste bir asset'tir.
///
/// Yeni seviye eklemek: LevelData asset'ini bu listenin SONUNA ekle (sıra = oynanma sırası; sınıflar ardışık dizilir).
/// Asset: Assets/Resources/LevelCatalog.asset
/// </summary>
[CreateAssetMenu(fileName = "LevelCatalog", menuName = "Parking School/Level Catalog", order = 11)]
public class LevelCatalog : ScriptableObject
{
    public const string ResourcePath = "LevelCatalog";

    [Tooltip("Tüm seviyeler, oynanma sırasıyla.")]
    [SerializeField] private LevelData[] levels = new LevelData[0];

    public IReadOnlyList<LevelData> Levels => levels;
    public int Count => levels != null ? levels.Length : 0;

    /// <summary>Resources'taki katalog. Yoksa null.</summary>
    public static LevelCatalog Load()
    {
        return Resources.Load<LevelCatalog>(ResourcePath);
    }

    public LevelData Get(int index)
    {
        return index >= 0 && index < Count ? levels[index] : null;
    }

    public int IndexOf(LevelData level)
    {
        if (level == null) return -1;
        for (int i = 0; i < Count; i++)
        {
            if (levels[i] == level) return i;
        }
        return -1;
    }

    /// <summary>
    /// "Oyna" ile açılacak seviye: henüz bitirilmemiş ilk seviye (kilit sıralı olduğu için o zaten açıktır).
    /// Hepsi bitirilmişse son seviye döner. Liste boşsa 0.
    /// </summary>
    public int GetContinueIndex()
    {
        if (Count == 0) return 0;

        for (int i = 0; i < Count; i++)
        {
            if (levels[i] != null && !SaveManager.IsCompleted(levels[i])) return i;
        }
        return Count - 1;
    }

    /// <summary>Seviye listesinin kopyası (LevelManager çalışma anında bunu kullanır).</summary>
    public LevelData[] ToArray()
    {
        var copy = new LevelData[Count];
        for (int i = 0; i < copy.Length; i++) copy[i] = levels[i];
        return copy;
    }
}
