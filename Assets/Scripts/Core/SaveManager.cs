using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kayıt sistemi (Yapılacaklar 8.1): seviye yıldızları, kilitler, para, açık araçlar, seçili araç ve ayarlar.
///
/// Kullanım:
///  - Seviye:   SaveManager.GetStars(level), SaveManager.IsLevelUnlocked(levels, index), SaveManager.TotalStars
///              (LevelManager başarılı seviyeyi kendisi kaydeder: <see cref="RecordLevelResult"/>)
///  - Para:     SaveManager.Coins, AddCoins(n), TrySpendCoins(n)
///  - Araç:     SaveManager.IsCarOwned(id), TryPurchaseCar(carData), TrySelectCar(id), SelectedCarId
///
/// Veri akışı:
///  - Veri ilk erişimde yerel depodan (<see cref="ISaveStorage"/>) okunur. Değişiklikler hemen belleğe işlenir; diske yazma aynı
///    karede toplu yapılır. Sekme arka plana geçerken ve oyun kapanırken bekleyen kayıt hemen yazılır.
///  - Ayarlar (ses, kamera, dil) kendi sistemlerinde PlayerPrefs'te yaşamaya devam eder; her yazımda bunların anlık görüntüsü
///    kayda da eklenir. Böylece bulut kaydıyla taşınırlar. Kayıt dışarıdan (buluttan) alınınca ayarlar canlı sistemlere uygulanır.
///  - Kilit durumu saklanmaz, seviye sırası ve tamamlanma bilgisinden hesaplanır (<see cref="IsLevelUnlocked"/>).
///
/// Bulut kaydı: Yandex entegrasyonunda (11.5) <see cref="ISaveStorage"/> uygulayan bir sınıf yazılıp
/// <see cref="SetCloudStorage"/> ile takılır. Çakışma kuralı şimdilik basittir (daha çok yıldızı olan kazanır), 11.5'te gözden geçirilir.
/// Bulut yazımının sıklık sınırı da (Yandex isteği seyrek ister) 11.5'te o depo sınıfında ele alınmalıdır.
/// </summary>
public static class SaveManager
{
    /// <summary>Başlangıç aracı (ücretsiz). <see cref="CarData.Id"/> ile aynı olmalı.</summary>
    public const string StarterCarId = "pixi";

    /// <summary>Para değişince tetiklenir (yeni bakiye ile).</summary>
    public static event Action<int> CoinsChanged;

    /// <summary>Seçili araç değişince tetiklenir (araç kimliği ile).</summary>
    public static event Action<string> SelectedCarChanged;

    /// <summary>Bir seviyenin en iyi yıldızı artınca ya da seviye ilk kez bitince tetiklenir.</summary>
    public static event Action ProgressChanged;

    /// <summary>Kayıt tümüyle değişince (ör. buluttan yüklenince) tetiklenir. Arayüzler kendilerini yenilemelidir.</summary>
    public static event Action DataReplaced;

    /// <summary>Bir başarımın ödülü alınınca tetiklenir.</summary>
    public static event Action AchievementsChanged;

    /// <summary>Sahip olunan araçlar değişince (satın alma ya da ücretsiz açma) tetiklenir.</summary>
    public static event Action OwnedCarsChanged;

    private static ISaveStorage _storage = new PlayerPrefsSaveStorage();
    private static ISaveStorage _cloud;
    private static SaveData _data;
    private static bool _dirty;
    private static bool _quitting;
    private static string _lastSettingsJson = string.Empty;
    private static SaveRunner _runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _storage = new PlayerPrefsSaveStorage();
        _cloud = null;
        _data = null;
        _dirty = false;
        _quitting = false;
        _lastSettingsJson = string.Empty;
        _runner = null;
        CoinsChanged = null;
        SelectedCarChanged = null;
        ProgressChanged = null;
        DataReplaced = null;
        AchievementsChanged = null;
        OwnedCarsChanged = null;
    }

    // ---------------------------------------------------------------- YÜKLEME

    private static SaveData Data
    {
        get { EnsureLoaded(); return _data; }
    }

    private static void EnsureLoaded()
    {
        if (_data != null) return;

        string json = null;
        _storage.Load(loaded => json = loaded);

        SaveData parsed = ParseJson(json);
        _data = parsed ?? new SaveData();
        _data.Sanitize();

        // Yerel depoda ayar anlık görüntüsü eskimiş olabilir; canlı ayarlar (PlayerPrefs) esas kaynaktır, burada uygulanmaz.
        CaptureSettings();
        _lastSettingsJson = JsonUtility.ToJson(_data.settings);
    }

    private static SaveData ParseJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return null;

        try
        {
            SaveData parsed = JsonUtility.FromJson<SaveData>(json);
            if (parsed != null) parsed.Sanitize();
            return parsed;
        }
        catch (Exception e)
        {
            Debug.LogError("[SaveManager] Kayıt okunamadı, yeni kayıtla devam ediliyor: " + e.Message);
            return null;
        }
    }

    // ---------------------------------------------------------------- SEVİYE İLERLEMESİ

    /// <summary>Tüm seviyelerdeki en iyi yıldızların toplamı.</summary>
    public static int TotalStars => Data.TotalStars;

    /// <summary>Yandex liderlik tablosunun teknik adı (Yandex konsolunda bu adla oluşturulmalı).</summary>
    public const string LeaderboardName = "stars";

    /// <summary>Seviyenin en iyi yıldızı. Hiç bitirilmediyse 0.</summary>
    public static int GetStars(string levelKey)
    {
        LevelProgress entry = Data.FindLevel(levelKey);
        return entry != null ? entry.stars : 0;
    }

    public static int GetStars(LevelData level)
    {
        return level != null ? GetStars(level.SaveKey) : 0;
    }

    /// <summary>Seviye en az bir kez başarıyla bitirildi mi?</summary>
    public static bool IsCompleted(LevelData level)
    {
        return GetStars(level) > 0;
    }

    /// <summary>
    /// Seviye açık mı? İlk seviye her zaman açıktır; diğerleri sıradaki önceki seviye bitince açılır. Seviyeler sınıf sırasıyla
    /// dizildiği için bir sınıfın sınav seviyesini bitirmek sonraki sınıfın ilk seviyesini açar (GDD Bölüm 4).
    /// <paramref name="orderedLevels"/> oynanma sırasındaki liste olmalıdır (LevelManager'daki liste).
    /// </summary>
    public static bool IsLevelUnlocked(IReadOnlyList<LevelData> orderedLevels, int index)
    {
        if (orderedLevels == null || index < 0 || index >= orderedLevels.Count) return false;
        if (index == 0) return true;
        if (IsCompleted(orderedLevels[index])) return true;
        return IsCompleted(orderedLevels[index - 1]);
    }

    /// <summary>
    /// Biten seviyenin sonucunu kaydeder. Yalnızca başarılı sonuçlar işlenir ve yıldız sadece artarsa güncellenir.
    /// Yeni seviye ya da daha iyi yıldız ise true döner.
    /// </summary>
    public static bool RecordLevelResult(LevelResult result)
    {
        if (!result.success || result.level == null) return false;

        // Seviye başarıyla bitti: deneme aracıyla oynandıysa deneme sona erer (11.3).
        EndTrialIfEquipped();

        SaveData data = Data;
        string key = result.level.SaveKey;
        int stars = Mathf.Clamp(result.stars, 1, 3);

        LevelProgress entry = data.FindLevel(key);
        if (entry == null)
        {
            data.levels.Add(new LevelProgress { key = key, stars = stars });
        }
        else if (stars > entry.stars)
        {
            entry.stars = stars;
        }
        else
        {
            return false;
        }

        MarkDirty();
        ProgressChanged?.Invoke();

        // Toplam yıldız liderlik tablosuna gönderilir (11.5). Editörde yalnızca konsola yazılır.
        PlatformService.Current.SubmitScore(LeaderboardName, TotalStars);
        return true;
    }

    // ---------------------------------------------------------------- PARA

    public static int Coins => Data.coins;

    /// <summary>Cüzdana para ekler (negatif değer yok sayılır).</summary>
    public static void AddCoins(int amount)
    {
        if (amount <= 0) return;

        SaveData data = Data;
        data.coins = (int)Mathf.Min((long)data.coins + amount, int.MaxValue);
        MarkDirty();
        CoinsChanged?.Invoke(data.coins);
    }

    /// <summary>Yeterli para varsa düşer ve true döner; yoksa hiçbir şey değişmez.</summary>
    public static bool TrySpendCoins(int amount)
    {
        if (amount < 0) return false;
        if (amount == 0) return true;

        SaveData data = Data;
        if (data.coins < amount) return false;

        data.coins -= amount;
        MarkDirty();
        CoinsChanged?.Invoke(data.coins);
        return true;
    }

    // ---------------------------------------------------------------- ARAÇLAR

    public static string SelectedCarId => Data.selectedCarId;

    public static IReadOnlyList<string> OwnedCarIds => Data.ownedCarIds;

    public static bool IsCarOwned(string carId)
    {
        return !string.IsNullOrEmpty(carId) && Data.ownedCarIds.Contains(carId);
    }

    // ---- Araç denemesi (11.3): reklam izleyen oyuncu kilitli aracı 1 seviye boyunca kullanır.

    /// <summary>Şu an denenen araç (yoksa boş).</summary>
    public static string TrialCarId => Data.trialCarId;

    public static bool IsCarTrial(string carId)
    {
        return !string.IsNullOrEmpty(carId) && Data.trialCarId == carId;
    }

    /// <summary>Araç sahip olunan ya da denenen araçsa seçilebilir.</summary>
    public static bool IsCarUsable(string carId)
    {
        return IsCarOwned(carId) || IsCarTrial(carId);
    }

    /// <summary>
    /// Aracı deneme olarak başlatır ve seçer. Sahip olunan araçta false döner.
    /// Başka bir araç denemedeyse yerini alır (geri dönülecek araç korunur).
    /// </summary>
    public static bool StartTrial(string carId)
    {
        if (string.IsNullOrEmpty(carId) || IsCarOwned(carId)) return false;

        SaveData data = Data;
        bool trialCarEquipped = !string.IsNullOrEmpty(data.trialCarId) && data.selectedCarId == data.trialCarId;
        if (!trialCarEquipped) data.trialPreviousCarId = data.selectedCarId;

        data.trialCarId = carId;
        data.selectedCarId = carId;
        MarkDirty();
        SelectedCarChanged?.Invoke(carId);
        return true;
    }

    /// <summary>Deneme aracı seçiliyken seviye bitince denemeyi bitirir ve önceki araca döner.</summary>
    private static void EndTrialIfEquipped()
    {
        SaveData data = Data;
        if (string.IsNullOrEmpty(data.trialCarId) || data.selectedCarId != data.trialCarId) return;

        string previous = data.trialPreviousCarId;
        data.trialCarId = string.Empty;
        data.selectedCarId = data.ownedCarIds.Contains(previous) ? previous : StarterCarId;
        MarkDirty();
        SelectedCarChanged?.Invoke(data.selectedCarId);
    }

    /// <summary>Aracı ücretsiz açar (ödül, test vb.). Zaten sahipse false döner.</summary>
    public static bool UnlockCar(string carId)
    {
        if (string.IsNullOrEmpty(carId) || IsCarOwned(carId)) return false;

        // Deneme aracı satın alınırsa deneme biter, seçim aynı kalır.
        if (Data.trialCarId == carId) Data.trialCarId = string.Empty;

        Data.ownedCarIds.Add(carId);
        MarkDirty();
        OwnedCarsChanged?.Invoke();
        return true;
    }

    /// <summary>Aracı fiyatıyla satın alır. Zaten sahipse ya da para yetmiyorsa false döner ve para düşmez.</summary>
    public static bool TryPurchaseCar(CarData car)
    {
        if (car == null || string.IsNullOrEmpty(car.Id) || IsCarOwned(car.Id)) return false;
        if (!TrySpendCoins(car.Price)) return false;

        return UnlockCar(car.Id);
    }

    /// <summary>Garajda aracı seçer. Araç açık değilse false döner.</summary>
    public static bool TrySelectCar(string carId)
    {
        if (!IsCarUsable(carId)) return false;

        SaveData data = Data;
        if (data.selectedCarId == carId) return true;

        data.selectedCarId = carId;
        MarkDirty();
        SelectedCarChanged?.Invoke(carId);
        return true;
    }

    /// <summary>"Yeni araç alabilirsin" bildirimi bu araç için daha önce gösterildi mi?</summary>
    public static bool IsCarHintShown(string carId)
    {
        return !string.IsNullOrEmpty(carId) && Data.carHintShownIds.Contains(carId);
    }

    /// <summary>Bildirimin bu araç için gösterildiğini kaydeder (bir daha çıkmaz).</summary>
    public static void MarkCarHintShown(string carId)
    {
        if (string.IsNullOrEmpty(carId) || IsCarHintShown(carId)) return;

        Data.carHintShownIds.Add(carId);
        MarkDirty();
    }

    // ---------------------------------------------------------------- BAŞARIMLAR

    /// <summary>Başarımın ödülü daha önce alındı mı?</summary>
    public static bool IsAchievementClaimed(string achievementId)
    {
        return !string.IsNullOrEmpty(achievementId) && Data.claimedAchievementIds.Contains(achievementId);
    }

    /// <summary>
    /// Başarımı "ödülü alındı" olarak işaretler ve parayı cüzdana ekler. Zaten alınmışsa false döner ve para verilmez.
    /// Başarımın gerçekten açık olup olmadığını denetlemez; bunu <see cref="Achievements.TryClaim"/> yapar, arayüz onu kullanmalıdır.
    /// </summary>
    public static bool TryClaimAchievement(string achievementId, int rewardCoins)
    {
        if (string.IsNullOrEmpty(achievementId) || IsAchievementClaimed(achievementId)) return false;

        // Önce işaretlenir, sonra para eklenir: para olayını dinleyen arayüz güncel durumu görsün.
        Data.claimedAchievementIds.Add(achievementId);
        if (rewardCoins > 0) AddCoins(rewardCoins);
        else MarkDirty();

        AchievementsChanged?.Invoke();
        return true;
    }

    // ---------------------------------------------------------------- AYARLAR

    /// <summary>Canlı ayarların (ses, dil, kamera) anlık görüntüsünü kayda yazar.</summary>
    private static void CaptureSettings()
    {
        SettingsData s = _data.settings;
        s.musicEnabled = AudioManager.MusicEnabled;
        s.sfxEnabled = AudioManager.SfxEnabled;
        s.musicVolume = AudioManager.MusicVolume;
        s.sfxVolume = AudioManager.SfxVolume;
        s.language = Localization.HasSavedLanguage ? (int)Localization.Current : -1;
        s.cameraMode = PlayerPrefs.GetInt(CameraModeSwitcher.PrefsKey, 0);
    }

    /// <summary>Kayıttaki ayarları canlı sistemlere uygular (dışarıdan, ör. buluttan kayıt alınınca).</summary>
    private static void ApplySettings()
    {
        SettingsData s = _data.settings;
        AudioManager.SetMusicEnabled(s.musicEnabled);
        AudioManager.SetSfxEnabled(s.sfxEnabled);
        AudioManager.SetMusicVolume(s.musicVolume);
        AudioManager.SetSfxVolume(s.sfxVolume);

        if (s.language >= 0 && Enum.IsDefined(typeof(GameLanguage), s.language))
            Localization.SetLanguage((GameLanguage)s.language);

        if (Enum.IsDefined(typeof(CameraModeSwitcher.Mode), s.cameraMode))
        {
            var switcher = UnityEngine.Object.FindFirstObjectByType<CameraModeSwitcher>();
            if (switcher != null)
            {
                switcher.SetMode((CameraModeSwitcher.Mode)s.cameraMode);
            }
            else
            {
                PlayerPrefs.SetInt(CameraModeSwitcher.PrefsKey, s.cameraMode);
                PlayerPrefs.Save();
            }
        }
    }

    // ---------------------------------------------------------------- YAZMA

    /// <summary>Kaydı hemen yazar (bekleyen değişiklik yoksa, yalnızca ayarlar değiştiyse yine yazar).</summary>
    public static void Flush()
    {
        if (_data == null) return;

        CaptureSettings();
        string settingsJson = JsonUtility.ToJson(_data.settings);
        bool settingsChanged = settingsJson != _lastSettingsJson;
        if (!_dirty && !settingsChanged) return;

        _dirty = false;
        _lastSettingsJson = settingsJson;
        WriteAll();
    }

    private static void WriteAll()
    {
        _data.savedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        string json = JsonUtility.ToJson(_data);

        try { _storage.Save(json); }
        catch (Exception e) { Debug.LogError("[SaveManager] Yerel kayıt yazılamadı: " + e.Message); }

        if (_cloud != null)
        {
            try { _cloud.Save(json); }
            catch (Exception e) { Debug.LogError("[SaveManager] Bulut kaydı yazılamadı: " + e.Message); }
        }
    }

    private static void MarkDirty()
    {
        _dirty = true;

        // Editörde (oyun çalışmıyorken) toplu yazmayı yürütecek bir nesne yoktur; hemen yaz.
        if (!Application.isPlaying)
        {
            Flush();
            return;
        }

        EnsureRunner();
    }

    private static void EnsureRunner()
    {
        if (_runner != null || _quitting) return;

        var go = new GameObject("SaveManager");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        _runner = go.AddComponent<SaveRunner>();
    }

    // ---------------------------------------------------------------- DEPO DEĞİŞTİRME / BULUT

    /// <summary>
    /// Bulut deposunu takar (Yandex, 11.5). Bulut kaydı okunur; daha çok yıldızı olan (eşitse daha yeni olan) kayıt kazanır.
    /// Uzak kayıt kazanırsa yerele işlenir, ayarlar uygulanır ve <see cref="DataReplaced"/> tetiklenir; yerel kazanırsa buluta gönderilir.
    /// Sonra her yazım hem yerel hem bulut depoya gider. null verilirse bulut kapatılır.
    /// </summary>
    public static void SetCloudStorage(ISaveStorage cloud, Action onSynced = null)
    {
        EnsureLoaded();
        _cloud = cloud;

        if (cloud == null)
        {
            onSynced?.Invoke();
            return;
        }

        cloud.Load(json =>
        {
            SaveData remote = ParseJson(json);
            if (remote != null && RemoteWins(remote, _data))
            {
                ReplaceData(remote);
            }
            else
            {
                // Yerel kayıt kazandı (ya da bulutta kayıt yok): buluta gönder.
                MarkDirty();
            }

            onSynced?.Invoke();
        });
    }

    private static bool RemoteWins(SaveData remote, SaveData local)
    {
        if (remote.TotalStars != local.TotalStars) return remote.TotalStars > local.TotalStars;
        return remote.savedAtUnix > local.savedAtUnix;
    }

    private static void ReplaceData(SaveData data)
    {
        data.Sanitize();
        _data = data;
        ApplySettings();
        CaptureSettings();
        _lastSettingsJson = JsonUtility.ToJson(_data.settings);

        // Yeni kayıt yerel depoya (ve bulutta eski kalmasın diye buluta) yazılsın.
        _dirty = true;
        if (Application.isPlaying) EnsureRunner(); else Flush();

        DataReplaced?.Invoke();
        CoinsChanged?.Invoke(_data.coins);
        SelectedCarChanged?.Invoke(_data.selectedCarId);
        ProgressChanged?.Invoke();
    }

    // ---------------------------------------------------------------- TEST / ARAÇLAR

    /// <summary>Kaydın JSON hali (hata ayıklama için).</summary>
    public static string ExportJson()
    {
        CaptureSettings();
        return JsonUtility.ToJson(Data, true);
    }

    /// <summary>Tüm ilerlemeyi siler ve yeni kayıt başlatır. Ayarlar (ses, dil, kamera) korunur. Yalnızca test ve "kaydı sıfırla" için.</summary>
    public static void ResetProgress()
    {
        EnsureLoaded();
        SettingsData keepSettings = _data.settings;
        _data = new SaveData { settings = keepSettings };
        _data.Sanitize();

        _dirty = true;
        if (Application.isPlaying) EnsureRunner(); else Flush();

        DataReplaced?.Invoke();
        CoinsChanged?.Invoke(_data.coins);
        SelectedCarChanged?.Invoke(_data.selectedCarId);
        ProgressChanged?.Invoke();
    }

    // ---------------------------------------------------------------- ÇALIŞTIRICI

    /// <summary>Toplu yazmayı ve kapanışta/arka plana geçişte yazmayı yürüten gizli nesne.</summary>
    private sealed class SaveRunner : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (_dirty) Flush();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Flush();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Flush();
        }

        private void OnApplicationQuit()
        {
            _quitting = true;
            Flush();
        }

        private void OnDestroy()
        {
            if (_runner == this) _runner = null;
        }
    }
}
