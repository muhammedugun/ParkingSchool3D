using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Tells the generated PlaygamaBootstrap.jslib that Unity is running, so queued Bridge events
/// (ad state, audio, pause...) are delivered to the PlaygamaBridge object.
/// Also makes sure the jslib is linked into the WebGL build.
/// Does nothing when the WebGL template already bootstrapped the Bridge (e.g. Yandex Games).
/// </summary>
public static class PlaygamaBootstrapLoader
{
#if UNITY_WEBGL && !UNITY_EDITOR && !GAMEPIX_BUILD
    [DllImport("__Internal")]
    private static extern void PlaygamaBootstrapUnityReady();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void NotifyUnityReady()
    {
        PlaygamaBootstrapUnityReady();
    }
#endif
}
