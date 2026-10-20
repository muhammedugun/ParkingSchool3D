using System.Collections.Generic;
using UnityEngine;

/// <summary>Başarımın neye bağlı olduğu.</summary>
public enum AchievementKind
{
    /// <summary>En az 1 yıldızla bitirilmiş seviye sayısı.</summary>
    LevelsCompleted = 0,

    /// <summary>3 yıldızla (hiç çarpmadan) bitirilmiş seviye sayısı.</summary>
    FlawlessLevels = 1,

    /// <summary>Tüm seviyelerdeki en iyi yıldızların toplamı.</summary>
    TotalStars = 2,

    /// <summary>Sahip olunan araç sayısı.</summary>
    CarsOwned = 3,

    /// <summary>Sınıf rozeti: o sınıfın sınav seviyesi bitirilince açılır (GDD Bölüm 4).</summary>
    ClassBadge = 4
}

/// <summary>
/// Tek bir başarımın sabit tanımı. Ad ve açıklama metinleri yerelleştirme tablosunda
/// <c>ach.{Id}.name</c> ve <c>ach.{Id}.desc</c> anahtarlarıyla durur.
/// </summary>
public sealed class AchievementDef
{
    /// <summary>Kararlı kimlik (kayıtta ödülün alındığı bununla tutulur). Yayından sonra değiştirilmemeli.</summary>
    public string Id { get; private set; }

    public AchievementKind Kind { get; private set; }

    /// <summary>Hedef değer (ör. 10 seviye). Sınıf rozetinde ilerleme çubuğunun paydası (sınıftaki seviye sayısı).</summary>
    public int Target { get; private set; }

    /// <summary>Yalnızca <see cref="AchievementKind.ClassBadge"/> için: hangi sınıf.</summary>
    public int ClassNo { get; private set; }

    /// <summary>Ödül (oyun içi para).</summary>
    public int Reward { get; private set; }

    public string NameKey { get { return "ach." + Id + ".name"; } }
    public string DescKey { get { return "ach." + Id + ".desc"; } }

    public AchievementDef(string id, AchievementKind kind, int target, int classNo, int reward)
    {
        Id = id;
        Kind = kind;
        Target = target;
        ClassNo = classNo;
        Reward = reward;
    }
}

/// <summary>Bir başarımın o anki durumu.</summary>
public struct AchievementStatus
{
    public AchievementDef def;

    /// <summary>Şu anki değer (hedefi geçmez).</summary>
    public int current;

    public int target;

    /// <summary>Koşul sağlandı mı?</summary>
    public bool unlocked;

    /// <summary>Ödülü alındı mı?</summary>
    public bool claimed;

    /// <summary>Açık ama ödülü henüz alınmamış.</summary>
    public bool Claimable { get { return unlocked && !claimed; } }
}

/// <summary>
/// Kayıt ve seviye kataloğundan o anki sayıları çıkarır. Başarım durumunun tamamı bu sayılardan hesaplanır,
/// bu yüzden ayrı bir sayaç tutulmaz ve eski kayıtlar da otomatik olarak doğru ilerlemeyle açılır.
/// </summary>
public sealed class AchievementSnapshot
{
    public int CompletedLevels { get; private set; }
    public int FlawlessLevels { get; private set; }
    public int TotalStars { get; private set; }
    public int OwnedCars { get; private set; }

    private readonly Dictionary<int, int> classLevelCount = new Dictionary<int, int>();
    private readonly Dictionary<int, int> classCompletedCount = new Dictionary<int, int>();
    private readonly HashSet<int> examCompleted = new HashSet<int>();

    public static AchievementSnapshot Capture()
    {
        var snapshot = new AchievementSnapshot();
        snapshot.TotalStars = SaveManager.TotalStars;
        snapshot.OwnedCars = SaveManager.OwnedCarIds.Count;

        LevelCatalog catalog = LevelCatalog.Load();
        if (catalog == null) return snapshot;

        for (int i = 0; i < catalog.Count; i++)
        {
            LevelData level = catalog.Get(i);
            if (level == null) continue;

            int classNo = level.ClassNo;
            Increment(snapshot.classLevelCount, classNo);

            int stars = SaveManager.GetStars(level);
            if (stars <= 0) continue;

            snapshot.CompletedLevels++;
            Increment(snapshot.classCompletedCount, classNo);
            if (stars >= 3) snapshot.FlawlessLevels++;
            if (level.IsExam) snapshot.examCompleted.Add(classNo);
        }

        return snapshot;
    }

    /// <summary>Katalogda bu sınıfa ait en az bir seviye var mı?</summary>
    public bool HasClass(int classNo)
    {
        return classLevelCount.ContainsKey(classNo);
    }

    /// <summary>Sınıftaki bitirilmiş seviye sayısı.</summary>
    public int ClassCompleted(int classNo)
    {
        int count;
        return classCompletedCount.TryGetValue(classNo, out count) ? count : 0;
    }

    /// <summary>Sınıfın sınav seviyesi bitirildi mi?</summary>
    public bool ExamCompleted(int classNo)
    {
        return examCompleted.Contains(classNo);
    }

    private static void Increment(Dictionary<int, int> map, int key)
    {
        int count;
        map.TryGetValue(key, out count);
        map[key] = count + 1;
    }
}

/// <summary>
/// Başarımlar sistemi (Yapılacaklar 9.3): tanımlar, ilerleme hesabı ve ödül alma.
///
/// Çalışma şekli:
///  - Açık olma durumu her seferinde kayıttan ve seviye kataloğundan hesaplanır (<see cref="AchievementSnapshot"/>).
///  - Kayıtta yalnızca ödülün alındığı tutulur (<see cref="SaveData.claimedAchievementIds"/>). Ödül, oyuncu başarım
///    ekranında "Al" dediğinde cüzdana eklenir.
///  - Sınıf rozetleri yalnızca katalogda o sınıfın seviyesi varsa listelenir. Yeni sınıf eklenince rozeti kendiliğinden görünür.
///
/// Yeni başarım eklemek: <see cref="Build"/> listesine satır ekle, metinlerini LocalizationTable'a
/// <c>ach.{id}.name</c> / <c>ach.{id}.desc</c> olarak yaz (AchievementsScreenBuilder bu metinleri üretir).
///
/// Ekonomi: 3 yıldızlı seviye 150 para verir (LevelRewards). Başarım ödülleri bunun yanında küçük tutulmuştur.
/// </summary>
public static class Achievements
{
    /// <summary>GDD: her sınıfta 20 seviye vardır.</summary>
    public const int LevelsPerClass = 20;

    /// <summary>GDD tam sürüm hedefi: 5 sınıf.</summary>
    public const int MaxClasses = 5;

    private static readonly List<AchievementDef> all = Build();

    /// <summary>Tüm tanımlar (sınıf rozetleri dahil; görünürlük için <see cref="IsVisible"/> kullanılır).</summary>
    public static IReadOnlyList<AchievementDef> All { get { return all; } }

    private static List<AchievementDef> Build()
    {
        var list = new List<AchievementDef>
        {
            // Seviye tamamlama
            new AchievementDef("levels_1", AchievementKind.LevelsCompleted, 1, 0, 25),
            new AchievementDef("levels_10", AchievementKind.LevelsCompleted, 10, 0, 100),
            new AchievementDef("levels_25", AchievementKind.LevelsCompleted, 25, 0, 250),

            // Hiç çarpmadan (3 yıldız)
            new AchievementDef("flawless_1", AchievementKind.FlawlessLevels, 1, 0, 50),
            new AchievementDef("flawless_10", AchievementKind.FlawlessLevels, 10, 0, 200),
            new AchievementDef("flawless_25", AchievementKind.FlawlessLevels, 25, 0, 400),

            // Toplam yıldız
            new AchievementDef("stars_30", AchievementKind.TotalStars, 30, 0, 100),
            new AchievementDef("stars_75", AchievementKind.TotalStars, 75, 0, 250),

            // Garaj
            new AchievementDef("cars_2", AchievementKind.CarsOwned, 2, 0, 100),
            new AchievementDef("cars_3", AchievementKind.CarsOwned, 3, 0, 200)
        };

        // Sınıf rozetleri (GDD: sınav seviyesini bitirince sınıf rozeti verilir).
        int[] classRewards = { 300, 400, 500, 600, 700 };
        for (int c = 1; c <= MaxClasses; c++)
        {
            list.Add(new AchievementDef("class_" + c, AchievementKind.ClassBadge, LevelsPerClass, c, classRewards[c - 1]));
        }

        return list;
    }

    /// <summary>Başarım listede gösterilmeli mi? Sınıf rozeti, katalogda o sınıf varsa görünür.</summary>
    public static bool IsVisible(AchievementDef def, AchievementSnapshot snapshot)
    {
        if (def == null) return false;
        if (def.Kind == AchievementKind.ClassBadge) return snapshot != null && snapshot.HasClass(def.ClassNo);
        return true;
    }

    /// <summary>Başarımın o anki durumunu hesaplar.</summary>
    public static AchievementStatus GetStatus(AchievementDef def, AchievementSnapshot snapshot)
    {
        int current;
        bool unlocked;

        switch (def.Kind)
        {
            case AchievementKind.LevelsCompleted:
                current = snapshot.CompletedLevels;
                unlocked = current >= def.Target;
                break;

            case AchievementKind.FlawlessLevels:
                current = snapshot.FlawlessLevels;
                unlocked = current >= def.Target;
                break;

            case AchievementKind.TotalStars:
                current = snapshot.TotalStars;
                unlocked = current >= def.Target;
                break;

            case AchievementKind.CarsOwned:
                current = snapshot.OwnedCars;
                unlocked = current >= def.Target;
                break;

            case AchievementKind.ClassBadge:
                unlocked = snapshot.ExamCompleted(def.ClassNo);
                // Sınav bitmeden çubuk dolu görünmesin.
                current = unlocked ? def.Target : Mathf.Min(snapshot.ClassCompleted(def.ClassNo), def.Target - 1);
                break;

            default:
                current = 0;
                unlocked = false;
                break;
        }

        return new AchievementStatus
        {
            def = def,
            current = Mathf.Min(current, def.Target),
            target = def.Target,
            unlocked = unlocked,
            claimed = SaveManager.IsAchievementClaimed(def.Id)
        };
    }

    /// <summary>
    /// Görünen başarımların durumları, gösterim sırasıyla: önce ödülü alınabilenler, sonra kilitliler (tanım sırasıyla),
    /// en sonda ödülü alınmışlar.
    /// </summary>
    public static List<AchievementStatus> GetVisibleStatuses(AchievementSnapshot snapshot)
    {
        var claimable = new List<AchievementStatus>();
        var locked = new List<AchievementStatus>();
        var claimed = new List<AchievementStatus>();

        for (int i = 0; i < all.Count; i++)
        {
            if (!IsVisible(all[i], snapshot)) continue;

            AchievementStatus status = GetStatus(all[i], snapshot);
            if (status.claimed) claimed.Add(status);
            else if (status.unlocked) claimable.Add(status);
            else locked.Add(status);
        }

        claimable.AddRange(locked);
        claimable.AddRange(claimed);
        return claimable;
    }

    /// <summary>Ödülü alınmayı bekleyen başarım sayısı (ana menü rozeti bunu gösterir).</summary>
    public static int ClaimableCount()
    {
        AchievementSnapshot snapshot = AchievementSnapshot.Capture();
        int count = 0;
        for (int i = 0; i < all.Count; i++)
        {
            if (!IsVisible(all[i], snapshot)) continue;
            if (GetStatus(all[i], snapshot).Claimable) count++;
        }
        return count;
    }

    /// <summary>Başarım açıksa ve ödülü alınmamışsa ödülü cüzdana ekler. Verildiyse true döner.</summary>
    public static bool TryClaim(AchievementDef def)
    {
        if (def == null) return false;

        AchievementStatus status = GetStatus(def, AchievementSnapshot.Capture());
        if (!status.Claimable) return false;

        return SaveManager.TryClaimAchievement(def.Id, def.Reward);
    }

    /// <summary>Alınabilen tüm ödülleri alır. Verilen toplam parayı döndürür.</summary>
    public static int ClaimAll()
    {
        AchievementSnapshot snapshot = AchievementSnapshot.Capture();
        int total = 0;

        for (int i = 0; i < all.Count; i++)
        {
            if (!IsVisible(all[i], snapshot)) continue;
            if (!GetStatus(all[i], snapshot).Claimable) continue;

            if (SaveManager.TryClaimAchievement(all[i].Id, all[i].Reward)) total += all[i].Reward;
        }

        return total;
    }
}
