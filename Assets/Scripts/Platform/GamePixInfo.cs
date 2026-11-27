/// <summary>
/// GamePix'e oyun olaylarini bildirir (seviye bitisi, basarisizlik, skor, seviye). Olaylar build'in sablonundaki
/// platform-adapter.js'e gider; o dosya yalnizca GamePix sablonunda vardir. Editorde ve diger build'lerde cagrilar hicbir sey yapmaz.
/// Skor olarak toplam yildiz sayisi kullanilir (liderlik tablosuyla ayni deger).
/// <see cref="IsActive"/> oyunun GamePix build'i olup olmadigini soyler (GamePix'te giris ve liderlik tablosu gizlenir).
/// Yukleme bitti / oynanis basladi bildirimleri <see cref="IPlatformService.GameReady"/> ve <see cref="IPlatformService.GameplayStart"/> uzerinden gider.
/// </summary>
public static class GamePixInfo
{
#if UNITY_WEBGL && !UNITY_EDITOR && PLATFORM_GAMEPIX
    /// <summary>Oyun GamePix build'i mi? (PLATFORM_GAMEPIX, bkz. Assets/Editor/PlatformBuilder.cs)</summary>
    public static bool IsActive => true;

    private static void Report(string type, int value)
    {
        WebPlatformNative.Report(type, value);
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
