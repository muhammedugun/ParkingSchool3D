using System;
using UnityEngine;

/// <summary>
/// Yerelleştirme merkezi (TR / EN / RU).
///
/// Kullanım:
///  - Kodda metin almak:       Localization.Get("ui.play")  /  Localization.Get("ui.level", 5)
///  - Dil değiştirmek:         Localization.SetLanguage(GameLanguage.RU)   (seçim PlayerPrefs'e kaydedilir)
///  - Dil değişimini dinlemek: Localization.LanguageChanged += Refresh;
///  - UI'da metin için:        TMP_Text'in olduğu objeye <see cref="Localize"/> bileşeni eklenir.
///
/// Başlangıç dili sırası: kayıtlı oyuncu seçimi → platform algılayıcı (<see cref="ILanguageDetector"/>) → İngilizce.
/// Algılanan dil kaydedilmez; böylece platform dili sonradan (Yandex SDK) devreye girebilir.
/// Platform algılayıcısı (WebGL'de Yandex dili, editörde sistem dili) varsayılan olarak <see cref="PlatformService"/> üzerinden gelir (11.5).
/// </summary>
public static class Localization
{
    private const string PrefsKey = "Language";
    private const string TableResourcePath = "Localization/LocalizationTable";
    private const GameLanguage FallbackLanguage = GameLanguage.EN;

    private static ILanguageDetector _detector = DefaultDetector();
    private static LocalizationTable _table;
    private static GameLanguage _current = FallbackLanguage;
    private static bool _initialized;

    /// <summary>Dil değiştiğinde tetiklenir. <see cref="Localize"/> bileşenleri bunu dinler.</summary>
    public static event Action LanguageChanged;

    /// <summary>Şu an seçili dil.</summary>
    public static GameLanguage Current
    {
        get { EnsureInitialized(); return _current; }
    }

    /// <summary>Oyuncu daha önce bir dil seçip kaydetti mi?</summary>
    public static bool HasSavedLanguage => PlayerPrefs.HasKey(PrefsKey);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _detector = DefaultDetector();
        _table = null;
        _current = FallbackLanguage;
        _initialized = false;
        LanguageChanged = null;
    }

    /// <summary>
    /// Dil algılama kaynağını değiştirir (örn. Yandex SDK). Oyuncu dil seçmediyse yeni algılama hemen uygulanır.
    /// </summary>
    public static void SetDetector(ILanguageDetector detector)
    {
        _detector = detector ?? DefaultDetector();
        if (_initialized && !HasSavedLanguage)
            ApplyLanguage(ResolveInitialLanguage(), save: false);
    }

    /// <summary>Dili değiştirir. <paramref name="save"/> true ise oyuncu seçimi olarak kaydedilir.</summary>
    public static void SetLanguage(GameLanguage language, bool save = true)
    {
        EnsureInitialized();
        ApplyLanguage(language, save);
    }

    /// <summary>Anahtarın seçili dildeki metni. Bulunamazsa "[anahtar]" döner ve uyarı verir.</summary>
    public static string Get(string key)
    {
        EnsureInitialized();
        if (_table != null && _table.TryGet(key, _current, out string value))
            return value;

        Debug.LogWarning($"[Localization] Metin bulunamadı: '{key}'");
        return $"[{key}]";
    }

    /// <summary>Biçimli metin: "Seviye {0}" gibi yer tutuculara <paramref name="args"/> yerleştirilir.</summary>
    public static string Get(string key, params object[] args)
    {
        string text = Get(key);
        if (args == null || args.Length == 0) return text;
        try { return string.Format(text, args); }
        catch (FormatException)
        {
            Debug.LogWarning($"[Localization] '{key}' metni verilen parametrelerle biçimlenemedi.");
            return text;
        }
    }

    /// <summary>Dilin kendi yazısıyla adı (dil seçim butonları için; çevrilmez).</summary>
    public static string GetLanguageName(GameLanguage language)
    {
        switch (language)
        {
            case GameLanguage.TR: return "Türkçe";
            case GameLanguage.RU: return "Русский";
            default: return "English";
        }
    }

    /// <summary>"tr", "en-US", "ru_RU" gibi kodları dile çevirir. Tanınmazsa false döner.</summary>
    public static bool TryParseLanguageCode(string code, out GameLanguage language)
    {
        language = FallbackLanguage;
        if (string.IsNullOrEmpty(code)) return false;

        string c = code.Trim().ToLowerInvariant();
        if (c.StartsWith("tr")) { language = GameLanguage.TR; return true; }
        if (c.StartsWith("ru")) { language = GameLanguage.RU; return true; }
        if (c.StartsWith("en")) { language = GameLanguage.EN; return true; }
        return false;
    }

    /// <summary>Varsayılan algılayıcı: platformun (Yandex) algılayıcısı, yoksa Unity sistem dili (11.5).</summary>
    private static ILanguageDetector DefaultDetector()
    {
        return PlatformService.Current.LanguageDetector ?? new SystemLanguageDetector();
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;
        _initialized = true;

        _table = Resources.Load<LocalizationTable>(TableResourcePath);
        if (_table == null)
            Debug.LogError($"[Localization] Tablo bulunamadı: Resources/{TableResourcePath}.asset");

        _current = ResolveInitialLanguage();
    }

    private static GameLanguage ResolveInitialLanguage()
    {
        if (PlayerPrefs.HasKey(PrefsKey))
        {
            int saved = PlayerPrefs.GetInt(PrefsKey, (int)FallbackLanguage);
            if (Enum.IsDefined(typeof(GameLanguage), saved))
                return (GameLanguage)saved;
        }

        if (TryParseLanguageCode(_detector.DetectLanguageCode(), out GameLanguage detected))
            return detected;

        return FallbackLanguage;
    }

    private static void ApplyLanguage(GameLanguage language, bool save)
    {
        if (save)
        {
            PlayerPrefs.SetInt(PrefsKey, (int)language);
            PlayerPrefs.Save();
        }

        if (_current == language) return;
        _current = language;
        LanguageChanged?.Invoke();
    }
}
