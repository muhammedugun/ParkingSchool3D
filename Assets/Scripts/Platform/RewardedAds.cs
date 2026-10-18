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
    private static IRewardedAdProvider _provider = new MockRewardedAdProvider();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _provider = new MockRewardedAdProvider();
    }

    /// <summary>Reklam sağlayıcısını değiştirir (ör. Yandex). null verilirse sahte sağlayıcıya döner.</summary>
    public static void SetProvider(IRewardedAdProvider provider)
    {
        _provider = provider ?? new MockRewardedAdProvider();
    }

    /// <summary>Ödüllü reklam gösterir; sonuç <paramref name="onFinished"/> ile bildirilir.</summary>
    public static void ShowRewarded(Action<bool> onFinished)
    {
        _provider.ShowRewarded(onFinished);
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
