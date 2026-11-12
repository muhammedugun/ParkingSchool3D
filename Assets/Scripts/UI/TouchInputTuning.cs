using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Mobilde EventSystem.pixelDragThreshold değerini yükseltir: parmağın küçük titremesi
/// bir dokunuşu "sürükleme"ye çevirip buton tıklamasını kaçırmasın (özellikle ScrollRect içindeki butonlarda).
/// Sahne yüklendikten sonra kendini oluşturur, sahneler arası kalıcıdır.
/// </summary>
public sealed class TouchInputTuning : MonoBehaviour
{
    private const int DesktopThreshold = 10;
    private const int MobileThreshold = 30;

    private EventSystem tuned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("TouchInputTuning");
        DontDestroyOnLoad(go);
        go.AddComponent<TouchInputTuning>();
    }

    private void Update()
    {
        EventSystem es = EventSystem.current;
        if (es == null || es == tuned) return;

        IPlatformService platform = PlatformService.Current;
        if (platform == null) return; // henüz hazır değil, sonraki karede tekrar dene

        tuned = es;
        es.pixelDragThreshold = platform.IsMobileDevice ? MobileThreshold : DesktopThreshold;
    }
}
