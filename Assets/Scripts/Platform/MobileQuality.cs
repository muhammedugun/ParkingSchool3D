using UnityEngine;

/// <summary>
/// Mobil / tablet cihazlarda "Mobile" kalite seviyesini (hafif URP asset: MSAA kapali, render scale 0.85) secer.
/// Masaustunde "PC" seviyesi kalir. Cihaz algisi PlatformService.IsMobileDevice (Yandex deviceType) ile yapilir.
/// </summary>
public static class MobileQuality
{
    private const string MobileLevelName = "Mobile";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        bool mobile;
        try { mobile = PlatformService.Current.IsMobileDevice; }
        catch { mobile = Application.isMobilePlatform; }

        if (!mobile) return;

        string[] names = QualitySettings.names;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] == MobileLevelName)
            {
                QualitySettings.SetQualityLevel(i, true);
                break;
            }
        }

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
    }
}
