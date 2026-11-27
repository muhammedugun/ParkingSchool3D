/// <summary>
/// Oyun GameMonetize build'i olarak mi calisiyor? Build'e gore derleme zamaninda belirlenir
/// (PLATFORM_GAMEMONETIZE, bkz. Assets/Editor/PlatformBuilder.cs). Editorde ve diger build'lerde false.
/// </summary>
public static class GameMonetizeInfo
{
#if UNITY_WEBGL && !UNITY_EDITOR && PLATFORM_GAMEMONETIZE
    public static bool IsActive => true;

    /// <summary>GameMonetize reklami su an ekranda mi? (Kendiliginden baslayan acilis reklami dahil.)</summary>
    public static bool IsAdPlaying => WebPlatformNative.IsAdPlaying();
#else
    public static bool IsActive => false;
    public static bool IsAdPlaying => false;
#endif
}
