using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hangi sahnede hangi müziğin çalacağını yönetir (Yapılacaklar 7.4).
/// Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur (AudioManager ve GameSfx gibi).
///
///  - MainMenu sahnesi: <see cref="SfxLibrary.MenuMusic"/> döngüyle çalar.
///  - Game sahnesi: müzik yoktur (GDD: sürüşte yalnızca motor ve efekt sesleri); çalan müzik kararıp durur.
///  - Bootstrap: dokunmaz (hemen başka sahneye geçer).
///
/// Müzik kanalının açılıp kapanması ve ses seviyesi <see cref="AudioManager"/> tarafından uygulanır.
/// Sahne adları aşağıdaki sabitlerdir.
/// </summary>
[DisallowMultipleComponent]
public class MusicDirector : MonoBehaviour
{
    public const string MainMenuSceneName = "MainMenu";
    public const string GameSceneName = "Game";

    private static MusicDirector _instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("MusicDirector");
        DontDestroyOnLoad(go);
        go.AddComponent<MusicDirector>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        // Oyun doğrudan bir sahneden başlatıldıysa (editörde) sceneLoaded kaçırılmış olabilir.
        Apply(SceneManager.GetActiveScene().name);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) Apply(scene.name);
    }

    private static void Apply(string sceneName)
    {
        SfxLibrary library = GameSfx.Library;

        if (sceneName == MainMenuSceneName)
        {
            if (library != null && library.MenuMusic != null)
                AudioManager.PlayMusic(library.MenuMusic, library.MenuMusicFadeSeconds);
        }
        else if (sceneName == GameSceneName)
        {
            AudioManager.StopMusic();
        }
    }
}
