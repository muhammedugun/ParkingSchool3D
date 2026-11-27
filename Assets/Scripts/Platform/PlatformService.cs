// WebGL build'i tam olarak BIR site icin alinir: PLATFORM_GAMEMONETIZE ya da PLATFORM_GAMEPIX tanimli olmali.
// Menu: Parking School > Build > GameMonetize / GamePix (Assets/Editor/PlatformBuilder.cs tanimi kendisi ekler).
#if UNITY_WEBGL && !UNITY_EDITOR
#if !PLATFORM_GAMEMONETIZE && !PLATFORM_GAMEPIX
#error WebGL build icin site secilmedi. File > Build Settings yerine Parking School > Build menusunu kullan.
#endif
#if PLATFORM_GAMEMONETIZE && PLATFORM_GAMEPIX
#error Ayni build'de birden fazla site tanimli (PLATFORM_GAMEMONETIZE ve PLATFORM_GAMEPIX). Yalnizca biri olmali.
#endif
#endif

using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Liderlik tablosundaki tek satır (platformdan bağımsız).</summary>
public struct LeaderboardEntry
{
    public int rank;
    public string name;      // Gizli oyuncular için boş olabilir (ekran yerelleştirilmiş ad gösterir).
    public int score;
    public bool isPlayer;    // Bu satır şu anki oyuncu mu?
}

/// <summary>
/// Platform katmanının (GameMonetize, GamePix) tek giriş arayüzü (Yapılacaklar 11.2).
/// Oyun kodu platform SDK'sını doğrudan çağırmaz, yalnızca <see cref="PlatformService.Current"/> üzerinden bu arayüzü kullanır.
///  - Editörde ve WebGL dışı hedeflerde: <see cref="EditorPlatformService"/> (sahte, SDK gerektirmez).
///  - WebGL derlemesinde: <see cref="WebPlatformService"/> (build'in şablonundaki platform-adapter.js üzerinden gerçek site SDK çağrıları).
/// Kayıt (<see cref="ISaveStorage"/>) ve dil (<see cref="ILanguageDetector"/>) arayüzleri zaten ayrı olarak var;
/// bulut kaydı ve dil algılama bağlantıları 11.5'te, ödüllü reklam bağlantısı 11.3'te yapılır.
/// </summary>
public interface IPlatformService
{
    /// <summary>Platform SDK'sı kullanıma hazır mı? (Editörde her zaman true.)</summary>
    bool IsReady { get; }
    /// <summary>Mobil / tablet cihaz mı? (Bridge: Yandex deviceType. Editörde ForceMobileInEditor ile denenir.) Dokunmatik kontroller buna göre açılır.</summary>
    bool IsMobileDevice { get; }

    /// <summary>Çentik / sistem çubukları için güvenli alan, piksel cinsinden (ekran koordinatları, sol-alt orijin). Bilinmiyorsa Screen.safeArea.</summary>
    Rect SafeAreaPixels { get; }


    /// <summary>Bulut kayıt deposu (11.5). Editörde null: yalnızca yerel kayıt kullanılır.</summary>
    ISaveStorage CloudSaveStorage { get; }

    /// <summary>Platform dil algılayıcısı (11.5). Editörde null: Unity sistem dili kullanılır.</summary>
    ILanguageDetector LanguageDetector { get; }

    /// <summary>Oyuncu platformda giriş yapmış mı? (11.5, giriş isteğe bağlıdır.)</summary>
    bool IsAuthorized { get; }

    /// <summary>Giriş penceresini açar. Yalnızca giriş BAŞARILI olursa <paramref name="onLoggedIn"/> çağrılır; reddedilirse çağrılmaz.</summary>
    void RequestLogin(Action onLoggedIn);

    /// <summary>Bu platformda ödüllü reklam var mı? (Örn. GameMonetize'ta yok.) false ise ödüllü reklam butonları gizlenir.</summary>
    bool IsRewardedAdSupported { get; }

    /// <summary>Ödüllü reklam gösterir. true = ödül hak edildi, false = yüklenmedi / kapatıldı.</summary>
    void ShowRewardedAd(Action<bool> onFinished);

    /// <summary>Geçiş reklamı gösterir. true = reklam gösterildi, false = gösterilemedi.</summary>
    void ShowInterstitialAd(Action<bool> onFinished);

    /// <summary>Liderlik tablosuna skor gönderir (oyuncu girişliyse).</summary>
    void SubmitScore(string leaderboardName, int score);

    /// <summary>
    /// Liderlik tablosunu çeker: ilk <paramref name="topCount"/> oyuncu ve (girişliyse) oyuncunun çevresindeki <paramref name="aroundCount"/> kişi.
    /// Sonuç sıra numarasına göre sıralı gelir. Veri yoksa boş liste verilir. Geri çağrı mümkünse tek kez çağrılır; ağ hatasında hiç çağrılmayabilir
    /// (çağıran taraf zaman aşımı koymalıdır).
    /// </summary>
    void GetLeaderboard(string leaderboardName, int topCount, int aroundCount, Action<List<LeaderboardEntry>> onLoaded);

    /// <summary>Analitik olayı gönderir (Metrica).</summary>
    void SendAnalytics(string eventName, Dictionary<string, string> data = null);

    /// <summary>Oyun yüklendi ve oynanmaya hazır (Yandex "Game Ready").</summary>
    void GameReady();

    /// <summary>Oynanış başladı (Yandex Gameplay API).</summary>
    void GameplayStart();

    /// <summary>Oynanış durdu (menü, reklam, duraklatma vb.).</summary>
    void GameplayStop();
}

/// <summary>Platform servisine erişim noktası. Derleme hedefine göre doğru uygulamayı seçer.</summary>
public static class PlatformService
{
    private static IPlatformService _current;

    /// <summary>Etkin platform servisi. İlk erişimde oluşturulur.</summary>
    public static IPlatformService Current
    {
        get
        {
            if (_current == null) _current = Create();
            return _current;
        }
    }

    /// <summary>Servisi elle değiştirir (test için). null verilirse hedefe uygun varsayılana döner.</summary>
    public static void SetService(IPlatformService service)
    {
        _current = service;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _current = null;
    }

    private static IPlatformService Create()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return new WebPlatformService();
#else
        return new EditorPlatformService();
#endif
    }
}
