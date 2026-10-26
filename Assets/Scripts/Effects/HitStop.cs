using UnityEngine;

/// <summary>
/// Çarpma anındaki "vuruş" hissi (hit stop): orta/ağır çarpmada oyun, gerçek zamanla 40-70 ms boyunca neredeyse durur,
/// sonra aynen devam eder. Kısa donma çarpmanın ağırlığını hissettirir.
///
/// - Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur (<see cref="ParkCelebration"/> gibi).
/// - Süre gerçek zamanla ölçülür (Time.unscaledTime), düşük FPS'te de aynı kalır.
/// - Zaman tam 0 yapılmaz (varsayılan 0.05). Motor sesi gibi sistemler timeScale = 0'ı "duraklatıldı" diye okuyor.
/// - Yalnızca oyun normal hızda (timeScale = 1) akarken çalışır. Oyuncu duraklattıysa (0) ya da park kutlamasının
///   ağır çekimi sürüyorsa (ParkCelebration) hiçbir şeye dokunmaz.
/// - Bitişte timeScale'i yalnızca hâlâ kendi değerimizdeyse 1'e döndürür; araya başka bir sistem girdiyse onu bozmaz.
/// - Sekme odağı tam donma anında kaybolursa (FocusPause timeScale'i kaydedip geri yükler) takılı kalan değer
///   bekçi kodu ile 1'e çekilir.
/// </summary>
[DisallowMultipleComponent]
public class HitStop : MonoBehaviour
{
    private static HitStop _instance;

    private bool active;
    private float endTime;      // Time.unscaledTime cinsinden bitiş anı
    private float appliedScale; // En son uyguladığımız timeScale

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("HitStop");
        DontDestroyOnLoad(go);
        go.AddComponent<HitStop>();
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

    private void OnDestroy()
    {
        if (_instance == this)
        {
            End();
            _instance = null;
        }
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>
    /// Oyunu seconds (gerçek saniye) boyunca timeScale değerine yavaşlatır.
    /// Zaten bir hit stop sürüyorsa, oyun duraklatılmışsa ya da ağır çekim varsa yok sayılır.
    /// </summary>
    public static void Trigger(float seconds, float timeScale = 0.05f)
    {
        if (_instance == null || seconds <= 0f) return;
        _instance.Begin(seconds, timeScale);
    }

    /// <summary>Sürüyorsa hit stop'u hemen bitirir (zaman normale döner).</summary>
    public static void Cancel()
    {
        if (_instance != null) _instance.End();
    }

    // ---------------------------------------------------------------- İÇ

    private void Begin(float seconds, float scale)
    {
        if (active) return;
        if (!Mathf.Approximately(Time.timeScale, 1f)) return; // Duraklatma (0) ya da ağır çekim (ParkCelebration).

        appliedScale = Mathf.Clamp(scale, 0.01f, 0.5f);
        Time.timeScale = appliedScale;
        endTime = Time.unscaledTime + seconds;
        active = true;
    }

    private void End()
    {
        if (!active) return;
        active = false;

        // Yalnızca hâlâ bizim değerimizdeyse geri al. Duraklatma ya da kutlama araya girdiyse dokunma.
        if (Mathf.Approximately(Time.timeScale, appliedScale)) Time.timeScale = 1f;
    }

    private void Update()
    {
        if (active)
        {
            if (Time.unscaledTime >= endTime) End();
            return;
        }

        // Bekçi: FocusPause donma anında timeScale'i kaydedip sonra geri yüklediyse değer takılı kalabilir.
        if (appliedScale > 0f && Time.timeScale > 0f && Mathf.Abs(Time.timeScale - appliedScale) < 0.0005f)
            Time.timeScale = 1f;
    }
}
