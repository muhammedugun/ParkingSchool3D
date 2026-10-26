using UnityEngine;

/// <summary>
/// Park anının "oturma" anı (game feel). Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur
/// (ParkFeedback, ParkCelebration gibi) ve her seviyedeki <see cref="LevelManager"/>'a kendiliğinden bağlanır.
///
/// Park tamamlanınca (LevelCompleted) sırayla şunlar olur:
///  1) t = 0:       El freni sesi çalar. Seviye bitince oyunun koyduğu el freni <see cref="CarSkidAudio"/> tarafından
///                  bilerek sessiz bırakılır; park anında bu sesi buradan çalarız. Aynı anda gövde "oturur":
///                  süspansiyon çöker, burun hafifçe dalar ve yaylar toparlayıp durulur (<see cref="CarBodyMotion.PlaySettle"/>).
///  2) t = ~0.3 sn: Motor rölantiden kapanır (<see cref="CarEngineAudio"/>, kapanma sesi). Aynı anda kamera "nefes verir":
///                  görüş açısı yavaşça daralır (hafif zoom-in), kısa bekler ve normale döner
///                  (<see cref="FollowCamera.PlayParkBreath"/>, kuş bakışında <see cref="TopDownCamera.PlayParkBreath"/>).
///
/// Kamera nefesi, motorun kapanma olayına (<see cref="CarEngineAudio.EngineStopped"/>) bağlıdır; böylece ses ile görüntü
/// her zaman birebir senkron kalır. Olay herhangi bir nedenle gelmezse kısa bir yedek süre sonra nefes yine başlar.
///
/// Seviye yeniden başlayınca ya da devam edilince bekleyen her şey iptal edilir ve kamera hemen normale döner.
/// </summary>
[DisallowMultipleComponent]
public class ParkSettle : MonoBehaviour
{
    private static ParkSettle _instance;

    // Motor kapanma olayı gelmezse (ör. araçta CarEngineAudio kapalıysa) nefesin yine başlayacağı en geç süre (gerçek zamanlı sn).
    private const float BreathFallbackSeconds = 1.2f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("ParkSettle");
        DontDestroyOnLoad(go);
        go.AddComponent<ParkSettle>();
    }

    // ---------------------------------------------------------------- DURUM

    private LevelManager manager;
    private CarEngineAudio boundEngine;
    private bool breathPending;
    private float breathFallbackAt;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            BindManager(null);
            _instance = null;
        }
    }

    private void Update()
    {
        // LevelManager yalnızca oyun sahnesinde vardır; sahne değişince yeniden bağlan.
        if (manager != LevelManager.Current) BindManager(LevelManager.Current);

        if (breathPending && Time.unscaledTime >= breathFallbackAt) PlayCameraBreath();
    }

    // ---------------------------------------------------------------- BAĞLANTI

    private void BindManager(LevelManager next)
    {
        if (manager != null)
        {
            manager.LevelStarted -= OnLevelReset;
            manager.LevelContinued -= OnLevelReset;
            manager.LevelCompleted -= OnLevelCompleted;
        }

        CancelPending();
        manager = next;

        if (manager != null)
        {
            manager.LevelStarted += OnLevelReset;
            manager.LevelContinued += OnLevelReset;
            manager.LevelCompleted += OnLevelCompleted;
        }
    }

    private void UnbindEngine()
    {
        // Araç yok edilmiş olabilir; yine de aboneliği çözmeyi dene (yönetilen nesne hâlâ geçerli).
        if ((object)boundEngine != null) boundEngine.EngineStopped -= OnEngineStopped;
        boundEngine = null;
    }

    /// <summary>Bekleyen nefesi iptal eder ve kamerayı hemen normal görüşe döndürür.</summary>
    private void CancelPending()
    {
        UnbindEngine();
        breathPending = false;

        FollowCamera follow = FindFirstObjectByType<FollowCamera>();
        if (follow != null) follow.CancelParkBreath();

        TopDownCamera topDown = FindFirstObjectByType<TopDownCamera>();
        if (topDown != null) topDown.CancelParkBreath();
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void OnLevelReset(LevelData level)
    {
        CancelPending();
    }

    private void OnLevelCompleted(LevelResult result)
    {
        GameObject carObject = manager != null ? manager.Car : null;
        if (carObject == null) return;

        UnbindEngine();

        // 1) El freni sesi. Seviye bitince oyunun koyduğu el freni bilerek sessizdir (CarSkidAudio), bu yüzden burada çalınır.
        GameSfx.PlayHandbrake();

        // 2) Gövde oturması: süspansiyon çöker, burun dalar, yaylar toparlar.
        CarBodyMotion body = carObject.GetComponent<CarBodyMotion>();
        if (body != null) body.PlaySettle();

        // 3) Kamera nefesi motorun kapanma anında başlar. Motor sesi yoksa hemen başlar.
        CarEngineAudio engine = carObject.GetComponent<CarEngineAudio>();
        if (engine != null && engine.isActiveAndEnabled)
        {
            boundEngine = engine;
            boundEngine.EngineStopped += OnEngineStopped;
            breathPending = true;
            breathFallbackAt = Time.unscaledTime + BreathFallbackSeconds;
        }
        else
        {
            PlayCameraBreath();
        }
    }

    private void OnEngineStopped()
    {
        PlayCameraBreath();
    }

    private void PlayCameraBreath()
    {
        UnbindEngine();
        breathPending = false;

        // Yalnızca o an etkin olan kamera nefes alır (diğeri PlayParkBreath içinde kendini eler).
        FollowCamera follow = FindFirstObjectByType<FollowCamera>();
        if (follow != null) follow.PlayParkBreath();

        TopDownCamera topDown = FindFirstObjectByType<TopDownCamera>();
        if (topDown != null) topDown.PlayParkBreath();
    }
}
