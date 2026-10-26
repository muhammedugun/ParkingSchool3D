using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Titreşim (haptik) geri bildirimi. Hedef platform Yandex Games (WebGL): tarayıcının
/// <c>navigator.vibrate</c> API'sine <c>Assets/Plugins/WebGL/Haptics.jslib</c> üzerinden köprü kurar.
///
/// Notlar:
///  - Yalnızca titreşimi destekleyen tarayıcılarda (çoğunlukla Android) çalışır; iOS Safari ve masaüstünde sessizce atlanır.
///  - Tarayıcı, sayfada kullanıcı etkileşimi olmadan titreşime izin vermez; oyun kontrolleri bunu zaten sağlar.
///  - Editörde ve diğer platformlarda hiçbir şey yapmaz (çağıran tarafta #if gerekmez).
///  - Oyuncu tercihi PlayerPrefs'te saklanır ("Vibration", varsayılan açık). Ayarlar ekranına bir anahtar
///    bağlanacaksa <see cref="Enabled"/> yazmak yeterlidir.
/// </summary>
public static class Haptics
{
    private const string PrefsKey = "Vibration";

    private static bool loaded;
    private static bool enabled = true;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern void Haptics_Vibrate(int milliseconds);
    [DllImport("__Internal")] private static extern void Haptics_Pattern(int on1, int gap, int on2);
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        enabled = true;
    }

    /// <summary>Titreşim açık mı? (Oyuncu tercihi.)</summary>
    public static bool Enabled
    {
        get
        {
            EnsureLoaded();
            return enabled;
        }
        set
        {
            EnsureLoaded();
            if (enabled == value) return;
            enabled = value;
            PlayerPrefs.SetInt(PrefsKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    /// <summary>Tek bir kısa titreşim (ms).</summary>
    public static void Vibrate(int milliseconds)
    {
        if (milliseconds <= 0 || !Enabled) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        try { Haptics_Vibrate(milliseconds); } catch (System.Exception) { }
#endif
    }

    /// <summary>İki vuruşlu titreşim: on1 ms titre, gap ms bekle, on2 ms titre.</summary>
    public static void Pattern(int on1, int gap, int on2)
    {
        if (!Enabled) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        try { Haptics_Pattern(on1, gap, on2); } catch (System.Exception) { }
#endif
    }

    private static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;
        enabled = PlayerPrefs.GetInt(PrefsKey, 1) != 0;
    }
}
