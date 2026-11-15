#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>Oyun GameMonetize üzerinde mi çalışıyor? (Adaptör JS tarafında algılar; editörde ve diğer platformlarda false.)</summary>
public static class GameMonetizeInfo
{
#if UNITY_WEBGL && !UNITY_EDITOR && !GAMEPIX_BUILD
    [DllImport("__Internal")]
    private static extern int IsGameMonetize_js();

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
#else
    public static bool IsActive => false;
#endif
}
