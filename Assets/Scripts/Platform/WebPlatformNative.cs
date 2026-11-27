using System;
using System.Runtime.InteropServices;

/// <summary>
/// C# tarafindan WebGL sablonundaki platform bagdastiricisina (platform-adapter.js) giden tek kapi.
/// Yalnizca WebPlatform.jslib'i cagirir; jslib de window.PlatformAdapter'a yonlendirir.
/// Bagdastiriciyi her site kendi sablonunda tanimlar (Assets/WebGLTemplates/&lt;Site&gt;/platform-adapter.js),
/// bu yuzden bir build'e yalnizca o sitenin SDK'si girer. Editorde ve WebGL disi hedeflerde cagrilar guvenli varsayilan doner.
/// </summary>
internal static class WebPlatformNative
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern int WebPlatform_IsInterstitialSupported();
    [DllImport("__Internal")] private static extern int WebPlatform_IsRewardedSupported();
    [DllImport("__Internal")] private static extern void WebPlatform_ShowInterstitial();
    [DllImport("__Internal")] private static extern void WebPlatform_ShowRewarded();
    [DllImport("__Internal")] private static extern int WebPlatform_IsAdPlaying();
    [DllImport("__Internal")] private static extern void WebPlatform_GameReady();
    [DllImport("__Internal")] private static extern void WebPlatform_GameplayStart();
    [DllImport("__Internal")] private static extern void WebPlatform_GameplayStop();
    [DllImport("__Internal")] private static extern void WebPlatform_Report(string type, int value);
    [DllImport("__Internal")] private static extern int WebPlatform_GetLanguageCode();
    [DllImport("__Internal")] private static extern int WebPlatform_IsMobile();
    [DllImport("__Internal")] private static extern int WebPlatform_GetSafeAreaInset(int side);

    public static bool IsInterstitialSupported()
    {
        try { return WebPlatform_IsInterstitialSupported() == 1; }
        catch (Exception) { return false; }
    }

    public static bool IsRewardedSupported()
    {
        try { return WebPlatform_IsRewardedSupported() == 1; }
        catch (Exception) { return false; }
    }

    /// <summary>Gecis reklamini ister. Sonuc WebPlatformReceiver.InterstitialStateChanged ile gelir. Hata olursa firlatir.</summary>
    public static void ShowInterstitial() { WebPlatform_ShowInterstitial(); }

    /// <summary>Odullu reklami ister. Sonuc WebPlatformReceiver.RewardedStateChanged ile gelir. Hata olursa firlatir.</summary>
    public static void ShowRewarded() { WebPlatform_ShowRewarded(); }

    public static bool IsAdPlaying()
    {
        try { return WebPlatform_IsAdPlaying() == 1; }
        catch (Exception) { return false; }
    }

    public static void GameReady()
    {
        try { WebPlatform_GameReady(); }
        catch (Exception) { }
    }

    public static void GameplayStart()
    {
        try { WebPlatform_GameplayStart(); }
        catch (Exception) { }
    }

    public static void GameplayStop()
    {
        try { WebPlatform_GameplayStop(); }
        catch (Exception) { }
    }

    public static void Report(string type, int value)
    {
        try { WebPlatform_Report(type, value); }
        catch (Exception) { }
    }

    /// <summary>Platformun bildirdigi dil (iki harfli kod, ornegin "tr"). Bilinmiyorsa null.</summary>
    public static string GetLanguage()
    {
        try
        {
            int code = WebPlatform_GetLanguageCode();
            if (code <= 0) return null;
            return new string(new[] { (char)(code >> 8), (char)(code & 0xFF) });
        }
        catch (Exception) { return null; }
    }

    public static bool IsMobile()
    {
        try { return WebPlatform_IsMobile() == 1; }
        catch (Exception) { return false; }
    }

    /// <summary>Guvenli alan boslugu, cihaz pikseli. side: 0 sol, 1 ust, 2 sag, 3 alt.</summary>
    public static int GetSafeAreaInset(int side)
    {
        try { return WebPlatform_GetSafeAreaInset(side); }
        catch (Exception) { return 0; }
    }
#else
    public static bool IsInterstitialSupported() { return false; }
    public static bool IsRewardedSupported() { return false; }
    public static void ShowInterstitial() { }
    public static void ShowRewarded() { }
    public static bool IsAdPlaying() { return false; }
    public static void GameReady() { }
    public static void GameplayStart() { }
    public static void GameplayStop() { }
    public static void Report(string type, int value) { }
    public static string GetLanguage() { return null; }
    public static bool IsMobile() { return false; }
    public static int GetSafeAreaInset(int side) { return 0; }
#endif
}
