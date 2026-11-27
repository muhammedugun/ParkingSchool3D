using System;
using UnityEngine;

/// <summary>
/// WebGL sablonundaki JavaScript'ten gelen mesajlari alir (unityInstance.SendMessage('WebPlatformReceiver', ...)).
/// Nesne oyun baslarken kendiliginden kurulur; sahneye bir sey koymak gerekmez.
///  - Reklam durumu (loading / opened / rewarded / closed / failed) olay olarak <see cref="WebPlatformService"/>'e iletilir.
///  - Platformun duraklat / devam olayi dogrudan <see cref="FocusPause.SetExternalPause"/>'a baglanir.
/// </summary>
[DisallowMultipleComponent]
public class WebPlatformReceiver : MonoBehaviour
{
    /// <summary>JS tarafinin SendMessage ile hedefledigi nesne adi (sablonlardaki PlatformHost ile ayni olmali).</summary>
    public const string ObjectName = "WebPlatformReceiver";

    public static event Action<string> InterstitialStateChanged;
    public static event Action<string> RewardedStateChanged;

    private static WebPlatformReceiver _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        InterstitialStateChanged = null;
        RewardedStateChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        if (_instance != null) return;

        var go = new GameObject(ObjectName);
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<WebPlatformReceiver>();
#endif
    }

    // Asagidaki yontemleri JavaScript SendMessage ile cagirir; parametre her zaman string.

    public void OnInterstitialStateChanged(string state)
    {
        InterstitialStateChanged?.Invoke(state);
    }

    public void OnRewardedStateChanged(string state)
    {
        RewardedStateChanged?.Invoke(state);
    }

    /// <summary>Platformun ses kapat / ac olayi ("true" = sesi kapat). Oyunu durdurmaz.</summary>
    public void OnMuteStateChanged(string value)
    {
        FocusPause.SetExternalMute(value == "true");
    }

    public void OnPauseStateChanged(string value)
    {
        FocusPause.SetExternalPause(value == "true");
    }
}
