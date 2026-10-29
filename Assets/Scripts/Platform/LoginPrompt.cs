using System;
using UnityEngine;

/// <summary>
/// İsteğe bağlı giriş (Yapılacaklar 11.5). Oyun girişsiz açılır ve girişsiz oynanır; giriş yalnızca liderlik tablosu
/// ve bulut kaydı için istenir.
///  - Otomatik istek: oyuncu <see cref="FirstPromptLevelNumber"/>. seviyeyi bitirip "Sonraki"ne bastığında, ömür boyu yalnızca bir kez.
///    Oyuncu reddederse (ya da hiç yanıt vermezse) oyun yerel kayıtla aynen devam eder ve bir daha sorulmaz.
///  - Elle istek: <see cref="RequestNow"/> (ör. ileride ayarlara eklenecek "Giriş yap" butonu).
/// Giriş başarılı olursa bulut kaydı eşitlenir (YandexSaveStorage kendisi yapar) ve toplam yıldız liderlik tablosuna yeniden gönderilir.
/// </summary>
public static class LoginPrompt
{
    /// <summary>Otomatik giriş isteğinin gösterileceği tamamlanan seviye numarası (1 tabanlı).</summary>
    public const int FirstPromptLevelNumber = 3;

    private const string PromptedKey = "LoginPrompted";

    /// <summary>Seviye geçişinde çağrılır; koşullar uygunsa girişi bir kez ister. Akışı engellemez.</summary>
    public static void TryPromptOnce(int completedLevelNumber)
    {
        if (completedLevelNumber < FirstPromptLevelNumber) return;
        if (PlayerPrefs.HasKey(PromptedKey)) return;
        if (PlatformService.Current.IsAuthorized) return;

        PlayerPrefs.SetInt(PromptedKey, 1);
        PlayerPrefs.Save();
        RequestNow();
    }

    /// <summary>Giriş penceresini hemen açar (zaten girişliyse bir şey yapmaz).</summary>
    public static void RequestNow()
    {
        if (PlatformService.Current.IsAuthorized) return;

        PlatformService.Current.RequestLogin(OnLoggedIn);
    }

    private static void OnLoggedIn()
    {
        // Giriş sonrası liderlik tablosu mevcut toplam yıldızla güncellenir; bulut eşitlemesi kayıt deposunda yapılır.
        PlatformService.Current.SubmitScore(SaveManager.LeaderboardName, SaveManager.TotalStars);
    }
}
