#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

/// <summary>
/// GamePix'e oyun olaylarini bildirir (seviye bitisi, basarisizlik, skor, seviye). Adaptor JS tarafinda yalnizca
/// GamePix'te calisir; editorde ve diger platformlarda cagrilar hicbir sey yapmaz.
/// Skor olarak toplam yildiz sayisi kullanilir (liderlik tablosuyla ayni deger).
/// <see cref="IsActive"/> oyunun GamePix uzerinde calisip calismadigini soyler (GamePix'te giris ve liderlik tablosu gizlenir).
/// </summary>
public static class GamePixInfo
{
#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void GamePixReport_js(string type, int value);

    [DllImport("__Internal")]
    private static extern int GamePixIsActive_js();

    private static int _cached = -1;

    /// <summary>Oyun GamePix uzerinde mi? (Adaptor JS tarafinda algilar; editorde ve diger platformlarda false.)</summary>
    public static bool IsActive
    {
        get
        {
            if (_cached < 0)
            {
                try { _cached = GamePixIsActive_js(); }
                catch (System.Exception) { _cached = 0; }
            }
            return _cached == 1;
        }
    }

    private static void Report(string type, int value)
    {
        try { GamePixReport_js(type, value); }
        catch (System.Exception) { }
    }
#else
    public static bool IsActive => false;

    private static void Report(string type, int value) { }
#endif

    /// <summary>Seviye basariyla bitti: skor, seviye numarasi ve "mutlu an" bildirilir.</summary>
    public static void ReportLevelCompleted(int levelNumber, int totalScore)
    {
        Report("score", totalScore);
        Report("level", levelNumber);
        Report("happy", 0);
    }

    /// <summary>Seviye basarisiz oldu: "uzgun an" bildirilir.</summary>
    public static void ReportLevelFailed()
    {
        Report("sad", 0);
    }
}
