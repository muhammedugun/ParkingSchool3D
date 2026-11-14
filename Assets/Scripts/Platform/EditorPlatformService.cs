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
    /// <summary>Editörde "giriş yapılmış" durumunu denemek için. Başlangıçta false; RequestLogin çağrısı true yapar.</summary>
    public static bool FakeAuthorized;


    public bool IsReady => true;
    public bool IsRewardedAdSupported => true;
    /// <summary>Editörde (ve WebGL dışı hedeflerde) dokunmatik kontrolleri denemek için true yap. Menü: Tools/Mobile/Toggle Touch Controls.</summary>
    public static bool ForceMobileInEditor;

    public bool IsMobileDevice => ForceMobileInEditor || Application.isMobilePlatform;

    /// <summary>Editörde çentik/güvenli alan simülasyonu. Menü: Tools/Mobile/Toggle Simulated Safe Area.</summary>
    public static bool SimulateNotchInEditor;

    public Rect SafeAreaPixels
    {
        get
        {
            if (SimulateNotchInEditor)
            {
                float scaleX = Screen.width / 1920f;
                float scaleY = Screen.height / 1080f;
                float insetLeft = 90f * scaleX;
                float insetRight = 45f * scaleX;
                float insetBottom = 35f * scaleY;
                float w = Screen.width - insetLeft - insetRight;
                float h = Screen.height - insetBottom;
                return new Rect(insetLeft, insetBottom, w, h);
            }
            return Screen.safeArea;
        }
    }


    public ISaveStorage CloudSaveStorage => null;
    public ILanguageDetector LanguageDetector => null;

    public bool IsAuthorized => FakeAuthorized;

    public void RequestLogin(Action onLoggedIn)
    {
        Debug.Log("[Platform/Editör] Giriş isteği (sahte): başarılı sayıldı.");
        FakeAuthorized = true;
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

    public void GetLeaderboard(string leaderboardName, int topCount, int aroundCount, Action<List<LeaderboardEntry>> onLoaded)
    {
        // Sahte veri: ekran düzenini ve boş/dolu durumlarını editörde denemek için.
        string[] names = { "Alex", "Mira", "Deniz", "Sasha", "Kemal", "Olga", "Emre", "Nina", "Burak", "Lena" };
        var list = new List<LeaderboardEntry>();
        int count = Mathf.Clamp(topCount, 1, names.Length);
        for (int i = 0; i < count; i++)
        {
            list.Add(new LeaderboardEntry { rank = i + 1, name = names[i], score = 180 - i * 13, isPlayer = false });
        }

        if (IsAuthorized)
        {
            // Oyuncu ilk 10'un dışında: çevresindeki sıralarla (13-14-15) birlikte gelir.
            list.Add(new LeaderboardEntry { rank = 13, name = "Zeynep", score = 98, isPlayer = false });
            list.Add(new LeaderboardEntry { rank = 14, name = "Sen", score = 95, isPlayer = true });
            list.Add(new LeaderboardEntry { rank = 15, name = "Igor", score = 91, isPlayer = false });
        }

        Debug.Log("[Platform/Editör] Liderlik tablosu (sahte) istendi: " + leaderboardName);
        onLoaded?.Invoke(list);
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
