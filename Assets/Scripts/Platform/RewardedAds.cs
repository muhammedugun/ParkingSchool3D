using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Ödüllü reklam sağlayıcı arayüzü. Şimdilik <see cref="MockRewardedAdProvider"/> kullanılır (Yapılacaklar 6.6, 6.7);
/// Yandex entegrasyonunda (11.2, 11.3) gerçek sağlayıcı <see cref="RewardedAds.SetProvider"/> ile takılır.
/// </summary>
public interface IRewardedAdProvider
{
    /// <summary>
    /// Ödüllü reklamı gösterir. Reklam sonunda <paramref name="onFinished"/> çağrılır:
    /// true = oyuncu ödülü hak etti, false = reklam yüklenmedi / kapatıldı (oyuncu cezalandırılmaz).
    /// </summary>
    void ShowRewarded(Action<bool> onFinished);
}

/// <summary>Ödüllü reklam erişim noktası. UI bu sınıf üzerinden reklam ister.</summary>
public static class RewardedAds
{
    private static IRewardedAdProvider _provider = new PlatformRewardedAdProvider();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _provider = new PlatformRewardedAdProvider();
    }

    /// <summary>Reklam sağlayıcısını değiştirir (ör. Yandex). null verilirse sahte sağlayıcıya döner.</summary>
    public static void SetProvider(IRewardedAdProvider provider)
    {
        _provider = provider ?? new PlatformRewardedAdProvider();
    }

    /// <summary>Platform ödüllü reklamı destekliyor mu? false ise ödüllü reklam butonları gösterilmez (örn. GameMonetize).</summary>
    public static bool IsAvailable => PlatformService.Current.IsRewardedAdSupported;

    // Metrica reklam olayları (11.9). Ödüllü reklam kabul oranı = ad_rewarded_watched / ad_rewarded_offered.
    public const string EventOffered = "ad_rewarded_offered";   // oyuncu teklifi kabul edip reklamı başlattı
    public const string EventWatched = "ad_rewarded_watched";   // reklam sonuna kadar izlendi, ödül verildi
    public const string EventDeclined = "ad_rewarded_declined"; // reklam yarıda kapatıldı / hata / gösterilemedi

    /// <summary>
    /// Ödüllü reklam gösterir; sonuç <paramref name="onFinished"/> ile bildirilir.
    /// <paramref name="placement"/> reklamın hangi tekliften geldiğini belirtir (Metrica'da yer bazlı kabul oranı için).
    /// </summary>
    public static void ShowRewarded(Action<bool> onFinished, string placement = "unknown")
    {
        SendAdEvent(EventOffered, placement);

        // Reklam boyunca oyun ve ses durur; izlenirse geçiş reklamı sayacı sıfırlanır (11.4).
        FocusPause.SetExternalPause(true);
        _provider.ShowRewarded(success =>
        {
            FocusPause.SetExternalPause(false);
            if (success) InterstitialAds.ResetCounter();
            SendAdEvent(success ? EventWatched : EventDeclined, placement);
            onFinished?.Invoke(success);
        });
    }

    private static void SendAdEvent(string eventName, string placement)
    {
        PlatformService.Current.SendAnalytics(eventName, new System.Collections.Generic.Dictionary<string, string>
        {
            { "placement", placement }
        });
    }
}

/// <summary>
/// Sahte ödüllü reklam: kısa bir bekleme sonrası her zaman başarılı döner.
/// Bekleme gerçek zamanlıdır (Time.timeScale'den etkilenmez).
/// </summary>
public class MockRewardedAdProvider : IRewardedAdProvider
{
    private readonly float _fakeDurationSeconds;

    public MockRewardedAdProvider(float fakeDurationSeconds = 1f)
    {
        _fakeDurationSeconds = Mathf.Max(0f, fakeDurationSeconds);
    }

    public void ShowRewarded(Action<bool> onFinished)
    {
        var go = new GameObject("MockRewardedAd");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<MockAdRunner>().Run(_fakeDurationSeconds, onFinished);
    }

    private sealed class MockAdRunner : MonoBehaviour
    {
        public void Run(float seconds, Action<bool> onFinished)
        {
            StartCoroutine(Routine(seconds, onFinished));
        }

        private IEnumerator Routine(float seconds, Action<bool> onFinished)
        {
            yield return new WaitForSecondsRealtime(seconds);
            onFinished?.Invoke(true);
            Destroy(gameObject);
        }
    }
}

/// <summary>
/// Varsayılan sağlayıcı: reklamı <see cref="PlatformService.Current"/> üzerinden ister.
/// Editörde sahte reklam (1 sn), WebGL'de gerçek Yandex ödüllü reklamı çalışır (Yapılacaklar 11.3).
/// </summary>
public class PlatformRewardedAdProvider : IRewardedAdProvider
{
    public void ShowRewarded(Action<bool> onFinished)
    {
        PlatformService.Current.ShowRewardedAd(onFinished);
    }
}
