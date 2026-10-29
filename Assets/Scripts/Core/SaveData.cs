using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bir seviyenin en iyi sonucu. Kayıtta yalnızca başarıyla bitirilmiş seviyeler bulunur (1-3 yıldız).</summary>
[Serializable]
public class LevelProgress
{
    /// <summary><see cref="LevelData.SaveKey"/>, ör. "c2_l14".</summary>
    public string key;

    /// <summary>En iyi yıldız sayısı (1-3).</summary>
    public int stars;
}

/// <summary>
/// Ayarların kayıt kopyası. Canlı ayarlar kendi sistemlerinde durur (AudioManager, CameraModeSwitcher, Localization);
/// bu sınıf onların anlık görüntüsüdür ve bulut kaydıyla taşınabilmeleri için kayda eklenir.
/// </summary>
[Serializable]
public class SettingsData
{
    public bool musicEnabled = true;
    public bool sfxEnabled = true;
    public float musicVolume = AudioManager.DefaultMusicVolume;
    public float sfxVolume = AudioManager.DefaultSfxVolume;

    /// <summary><see cref="GameLanguage"/> değeri. -1 = oyuncu dil seçmedi (platform dili kullanılır).</summary>
    public int language = -1;

    /// <summary><see cref="CameraModeSwitcher.Mode"/> değeri (0 = 3. kişi, 1 = kuş bakışı).</summary>
    public int cameraMode = 0;
}

/// <summary>
/// Oyuncunun tüm kalıcı verisi (Yapılacaklar 8.1). <see cref="SaveManager"/> bunu JSON olarak yerel depoya (ve ileride buluta) yazar.
/// JsonUtility kullanıldığı için sözlük yok, listeler var. Yeni alan eklemek güvenlidir: eski kayıtta olmayan alan varsayılan değerini alır.
/// Kilit durumu ayrıca saklanmaz; seviye sırası ve <see cref="levels"/> içindeki tamamlanma bilgisinden hesaplanır.
/// </summary>
[Serializable]
public class SaveData
{
    public const int CurrentVersion = 1;

    public int version = CurrentVersion;

    /// <summary>Son yazılma zamanı (Unix saniye). Yerel ve bulut kaydı karşılaştırılırken kullanılır.</summary>
    public long savedAtUnix;

    public int coins;

    /// <summary>Garajda seçili araç (<see cref="CarData.Id"/>).</summary>
    public string selectedCarId = SaveManager.StarterCarId;

    /// <summary>Sahip olunan araçlar (<see cref="CarData.Id"/>).</summary>
    public List<string> ownedCarIds = new List<string> { SaveManager.StarterCarId };

    /// <summary>Reklamla denenen araç (<see cref="CarData.Id"/>). Boş = deneme yok. Araç sahiplik listesinde DEĞİLDİR; deneme seviye bitince sona erer (11.3).</summary>
    public string trialCarId = string.Empty;

    /// <summary>Deneme başlarken seçili olan araç. Deneme bitince bu araç geri seçilir.</summary>
    public string trialPreviousCarId = string.Empty;

    public List<LevelProgress> levels = new List<LevelProgress>();

    /// <summary>Ödülü alınmış başarımlar (<see cref="AchievementDef.Id"/>). Başarımın açık olup olmadığı kayıttan hesaplanır; yalnızca ödülün alındığı burada tutulur.</summary>
    public List<string> claimedAchievementIds = new List<string>();

    /// <summary>"Yeni araç alabilirsin" bildirimi gösterilmiş araçlar (<see cref="CarData.Id"/>). Her araç için bildirim yalnızca bir kez çıkar.</summary>
    public List<string> carHintShownIds = new List<string>();

    public SettingsData settings = new SettingsData();

    /// <summary>Tüm seviyelerdeki en iyi yıldızların toplamı (liderlik tablosu bunu kullanacak).</summary>
    public int TotalStars
    {
        get
        {
            int total = 0;
            for (int i = 0; i < levels.Count; i++) total += levels[i].stars;
            return total;
        }
    }

    public LevelProgress FindLevel(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        for (int i = 0; i < levels.Count; i++)
        {
            if (levels[i].key == key) return levels[i];
        }
        return null;
    }

    /// <summary>
    /// Bozuk ya da eksik veriyi düzeltir: negatif para, geçersiz yıldız, tekrarlı kayıt, başlangıç aracının eksikliği,
    /// sahip olunmayan araç seçimi. Diskten ya da buluttan okunan her veri bundan geçer.
    /// </summary>
    public void Sanitize()
    {
        if (version <= 0) version = CurrentVersion;
        if (coins < 0) coins = 0;
        if (carHintShownIds == null) carHintShownIds = new List<string>();

        if (ownedCarIds == null) ownedCarIds = new List<string>();
        var ownedClean = new List<string>();
        for (int i = 0; i < ownedCarIds.Count; i++)
        {
            string id = ownedCarIds[i];
            if (!string.IsNullOrEmpty(id) && !ownedClean.Contains(id)) ownedClean.Add(id);
        }
        if (!ownedClean.Contains(SaveManager.StarterCarId)) ownedClean.Insert(0, SaveManager.StarterCarId);
        ownedCarIds = ownedClean;

        // Deneme: araç artık sahipse ya da kimlik boşsa deneme geçersizdir.
        if (string.IsNullOrEmpty(trialCarId) || ownedCarIds.Contains(trialCarId)) trialCarId = string.Empty;
        if (string.IsNullOrEmpty(trialPreviousCarId) || !ownedCarIds.Contains(trialPreviousCarId)) trialPreviousCarId = SaveManager.StarterCarId;

        bool selectedUsable = !string.IsNullOrEmpty(selectedCarId) && (ownedCarIds.Contains(selectedCarId) || selectedCarId == trialCarId);
        if (!selectedUsable) selectedCarId = SaveManager.StarterCarId;

        if (levels == null) levels = new List<LevelProgress>();
        var levelsClean = new List<LevelProgress>();
        for (int i = 0; i < levels.Count; i++)
        {
            LevelProgress entry = levels[i];
            if (entry == null || string.IsNullOrEmpty(entry.key) || entry.stars < 1) continue;

            entry.stars = Mathf.Min(entry.stars, 3);
            LevelProgress existing = null;
            for (int j = 0; j < levelsClean.Count; j++)
            {
                if (levelsClean[j].key == entry.key) { existing = levelsClean[j]; break; }
            }

            if (existing == null) levelsClean.Add(entry);
            else existing.stars = Mathf.Max(existing.stars, entry.stars);
        }
        levels = levelsClean;

        if (claimedAchievementIds == null) claimedAchievementIds = new List<string>();
        var claimedClean = new List<string>();
        for (int i = 0; i < claimedAchievementIds.Count; i++)
        {
            string id = claimedAchievementIds[i];
            if (!string.IsNullOrEmpty(id) && !claimedClean.Contains(id)) claimedClean.Add(id);
        }
        claimedAchievementIds = claimedClean;

        if (settings == null) settings = new SettingsData();
        settings.musicVolume = Mathf.Clamp01(settings.musicVolume);
        settings.sfxVolume = Mathf.Clamp01(settings.sfxVolume);
    }
}
