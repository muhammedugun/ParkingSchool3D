#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>Oyun GameMonetize üzerinde mi çalışıyor? (Adaptör JS tarafında algılar; editörde ve diğer platformlarda false.)</summary>
public static class GameMonetizeInfo
{
#if UNITY_WEBGL && !UNITY_EDITOR && !GAMEPIX_BUILD
    [DllImport("__Internal")]
    private static extern int IsGameMonetize_js();

    [DllImport("__Internal")]
    private static extern int IsGameMonetizeAdPlaying_js();

    private static int _cached = -1;

    public static bool IsActive
    {
        get
        {
            if (_cached < 0)
            {
                try { _cached = IsGameMonetize_js(); }
                catch (System.Exception) { _cached = 0; }
            }
            return _cached == 1;
        }
    }

    /// <summary>GameMonetize reklamı şu an ekranda mı? (Kendiliğinden başlayan açılış reklamı dahil.)</summary>
    public static bool IsAdPlaying
    {
        get
        {
            if (!IsActive) return false;
            try { return IsGameMonetizeAdPlaying_js() == 1; }
            catch (System.Exception) { return false; }
        }
    }
#else
    public static bool IsActive => false;
    public static bool IsAdPlaying => false;
#endif
}
