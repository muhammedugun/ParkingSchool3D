using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Metrica seviye olayları (Yapılacaklar 11.8). Sahneye bir şey koymak gerekmez; oyun başlarken kurulur.
/// Olaylar <see cref="PlatformService"/> üzerinden gider (editörde konsola yazılır, GameMonetize / GamePix build'lerinde gönderilmez).
///
/// Olay adları ve parametreleri:
///  - <c>level_start</c>    : level (ör. "1-3"), level_no (listedeki sıra, 1'den), attempt (bu oturumda o seviyeye kaçıncı giriş)
///  - <c>level_complete</c> : level, level_no, attempt, stars, collisions, seconds, continues
///  - <c>level_fail</c>     : level, level_no, attempt, reason (TooManyCollisions / TimeUp), collisions, seconds, continues
///
/// Metrica panelinde: Seviye 1 tamamlama oranı = level_complete (level=1-1) / level_start (level=1-1).
/// Seviye bazlı oyuncu kaybı için level_start ile level_complete sayıları seviyeler arasında karşılaştırılır.
/// Yeniden başlatma da yeni bir level_start sayılır; bu yüzden attempt = 1 olanlar "ilk giriş" oranını verir.
/// </summary>
[DisallowMultipleComponent]
public class LevelAnalytics : MonoBehaviour
{
    public const string EventStart = "level_start";
    public const string EventComplete = "level_complete";
    public const string EventFail = "level_fail";

    private static LevelAnalytics _instance;

    private LevelManager _bound;
    private readonly Dictionary<string, int> _attempts = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("LevelAnalytics");
        DontDestroyOnLoad(go);
        go.AddComponent<LevelAnalytics>();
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
        Unbind();
        _instance = null;
    }

    // sceneLoaded, sahnedeki Awake/OnEnable'dan sonra ve Start'tan önce gelir: LevelManager.Current hazırdır,
    // ilk LevelStarted (LevelManager.Start içinde) kaçmaz.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Bind(LevelManager.Current);
    }

    private void Bind(LevelManager manager)
    {
        if (manager == _bound) return;
        Unbind();
        if (manager == null) return;

        _bound = manager;
        _bound.LevelStarted += OnLevelStarted;
        _bound.LevelCompleted += OnLevelCompleted;
        _bound.LevelFailed += OnLevelFailed;
    }

    private void Unbind()
    {
        if (_bound == null) return;
        _bound.LevelStarted -= OnLevelStarted;
        _bound.LevelCompleted -= OnLevelCompleted;
        _bound.LevelFailed -= OnLevelFailed;
        _bound = null;
    }

    private void OnLevelStarted(LevelData level)
    {
        if (level == null) return;

        string id = level.DisplayId;
        int attempt;
        _attempts.TryGetValue(id, out attempt);
        attempt++;
        _attempts[id] = attempt;

        Send(EventStart, level, attempt, null);
    }

    private void OnLevelCompleted(LevelResult result)
    {
        if (result.level == null) return;

        var extra = new Dictionary<string, string>
        {
            { "stars", result.stars.ToString() },
            { "collisions", result.collisions.ToString() },
            { "seconds", Mathf.RoundToInt(result.elapsedSeconds).ToString() },
            { "continues", result.continuesUsed.ToString() }
        };
        Send(EventComplete, result.level, CurrentAttempt(result.level), extra);

        // GamePix: skor (toplam yildiz; kayit bu olaydan once guncellenir), seviye numarasi ve mutlu an.
        GamePixInfo.ReportLevelCompleted(result.levelNumber, SaveManager.TotalStars);
    }

    private void OnLevelFailed(LevelResult result)
    {
        if (result.level == null) return;

        var extra = new Dictionary<string, string>
        {
            { "reason", result.failReason.ToString() },
            { "collisions", result.collisions.ToString() },
            { "seconds", Mathf.RoundToInt(result.elapsedSeconds).ToString() },
            { "continues", result.continuesUsed.ToString() }
        };
        Send(EventFail, result.level, CurrentAttempt(result.level), extra);

        GamePixInfo.ReportLevelFailed();
    }

    private int CurrentAttempt(LevelData level)
    {
        int attempt;
        return _attempts.TryGetValue(level.DisplayId, out attempt) ? attempt : 1;
    }

    private void Send(string eventName, LevelData level, int attempt, Dictionary<string, string> extra)
    {
        int levelNo = _bound != null ? _bound.CurrentIndex + 1 : 0;

        var data = new Dictionary<string, string>
        {
            { "level", level.DisplayId },
            { "level_no", levelNo.ToString() },
            { "attempt", attempt.ToString() }
        };
        if (extra != null)
        {
            foreach (var kv in extra) data[kv.Key] = kv.Value;
        }

        PlatformService.Current.SendAnalytics(eventName, data);
    }
}
