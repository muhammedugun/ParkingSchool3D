using System;

/// <summary>
/// İsteğe bağlı giriş (Yapılacaklar 11.5). Oyun girişsiz açılır ve girişsiz oynanır; giriş yalnızca liderlik tablosu
/// ve bulut kaydı için kullanılır. Yandex 1.2.1: giriş penceresi yalnızca oyuncunun bilinçli eylemiyle (düğmeyle) açılır,
/// bu yüzden otomatik istek yoktur. Giriş düğmesi Ayarlar ekranındadır.
/// Giriş başarılı olursa bulut kaydı eşitlenir (YandexSaveStorage kendisi yapar) ve toplam yıldız liderlik tablosuna yeniden gönderilir.
/// </summary>
public static class LoginPrompt
{
    /// <summary>Giriş penceresini açar (zaten girişliyse yalnızca <paramref name="onLoggedIn"/> çağrılır). Yalnızca oyuncu düğmesinden çağrılmalıdır.</summary>
    public static void RequestNow(Action onLoggedIn = null)
    {
        if (PlatformService.Current.IsAuthorized)
        {
            onLoggedIn?.Invoke();
            return;
        }

        PlatformService.Current.RequestLogin(() =>
        {
            OnLoggedIn();
            onLoggedIn?.Invoke();
        });
    }

    private static void OnLoggedIn()
    {
        // Giriş sonrası liderlik tablosu mevcut toplam yıldızla güncellenir; bulut eşitlemesi kayıt deposunda yapılır.
        PlatformService.Current.SubmitScore(SaveManager.LeaderboardName, SaveManager.TotalStars);
    }
}
