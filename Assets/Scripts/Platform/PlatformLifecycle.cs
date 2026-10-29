using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Yandex oyun yaşam döngüsü olaylarını gönderir (Yapılacaklar 11.6). Sahneye bir şey koymak gerekmez; oyun başlarken kurulur.
///  - Game Ready: Bootstrap sahnesi bittikten sonra ilk gerçek sahne (menü ya da seviye) yüklenince bir kez gönderilir.
///    (Yandex'e "yüklendim, oynanabilirim" demenin doğru anı budur; bu yüzden YG2'nin otomatik GameReady ayarı kapalıdır.)
///  - Gameplay Start/Stop: seviye OYNANIYORKEN başlar; menü, duraklatma paneli, seviye sonu/başarısızlık,
///    reklam ve sekme arka planda iken durur. Karar her karede <see cref="ShouldBePlaying"/> ile verilir.
///  - Duraklat/devam: Yandex SDK'nın duraklat/devam olayı <see cref="YandexPlatformService"/> içinde FocusPause'a bağlanır.
/// </summary>
[DisallowMultipleComponent]
public class PlatformLifecycle : MonoBehaviour
{
    private static PlatformLifecycle _instance;

    private bool _readySent;
    private bool _playing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("PlatformLifecycle");
        DontDestroyOnLoad(go);
        go.AddComponent<PlatformLifecycle>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (_instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopPlaying();
        _instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (_readySent) return;
        if (scene.name == SceneFlow.BootstrapSceneName) return;

        _readySent = true;
        PlatformService.Current.GameReady();
    }

    private void Update()
    {
        bool should = ShouldBePlaying();
        if (should == _playing) return;

        if (should)
        {
            _playing = true;
            PlatformService.Current.GameplayStart();
        }
        else
        {
            StopPlaying();
        }
    }

    private void StopPlaying()
    {
        if (!_playing) return;
        _playing = false;
        PlatformService.Current.GameplayStop();
    }

    private static bool ShouldBePlaying()
    {
        var manager = LevelManager.Current;
        if (manager == null || manager.State != LevelState.Playing) return false;
        if (Time.timeScale <= 0f) return false;   // Duraklatma paneli, reklam ya da seviye sonu efekti.
        if (FocusPause.IsPaused) return false;    // Sekme arka planda ya da dış duraklatma.
        return true;
    }
}
