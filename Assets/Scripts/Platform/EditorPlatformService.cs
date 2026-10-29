using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// Editör ve WebGL dışı hedefler için sahte platform servisi (Yapılacaklar 11.2). SDK gerektirmez.
/// Ödüllü reklam, mevcut <see cref="MockRewardedAdProvider"/> ile 1 sn sonra başarılı döner; diğer çağrılar konsola yazılır.
/// </summary>
public class EditorPlatformService : IPlatformService
{
    private readonly MockRewardedAdProvider _rewarded = new MockRewardedAdProvider();

    public bool IsReady => true;

    public ISaveStorage CloudSaveStorage => null;
    public ILanguageDetector LanguageDetector => null;

    public bool IsAuthorized => false;

    public void RequestLogin(Action onLoggedIn)
    {
        Debug.Log("[Platform/Editör] Giriş isteği (sahte): başarılı sayıldı.");
        onLoggedIn?.Invoke();
    }

    public void ShowRewardedAd(Action<bool> onFinished)
    {
        _rewarded.ShowRewarded(onFinished);
    }

    public void ShowInterstitialAd(Action<bool> onFinished)
    {
        Debug.Log("[Platform/Editör] Geçiş reklamı (sahte) gösterildi.");
        onFinished?.Invoke(true);
    }

    public void SubmitScore(string leaderboardName, int score)
    {
        Debug.Log("[Platform/Editör] Skor gönderildi: " + leaderboardName + " = " + score);
    }

    public void SendAnalytics(string eventName, Dictionary<string, string> data = null)
    {
        var sb = new StringBuilder("[Platform/Editör] Analitik: " + eventName);
        if (data != null)
        {
            foreach (var kv in data) sb.Append(' ').Append(kv.Key).Append('=').Append(kv.Value);
        }
        Debug.Log(sb.ToString());
    }

    public void GameReady() { Debug.Log("[Platform/Editör] GameReady"); }
    public void GameplayStart() { Debug.Log("[Platform/Editör] GameplayStart"); }
    public void GameplayStop() { Debug.Log("[Platform/Editör] GameplayStop"); }
}
