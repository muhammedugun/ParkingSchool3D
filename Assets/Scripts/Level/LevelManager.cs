using System;
using UnityEngine;

/// <summary>Seviyenin o anki durumu.</summary>
public enum LevelState
{
    /// <summary>Henüz seviye yüklenmedi.</summary>
    None = 0,
    Playing = 1,
    Succeeded = 2,
    Failed = 3
}

/// <summary>Seviyenin neden başarısız olduğu.</summary>
public enum LevelFailReason
{
    None = 0,
    /// <summary>Çarpma sınırına ulaşıldı (3. çarpma).</summary>
    TooManyCollisions = 1,
    /// <summary>Süreli seviyede süre doldu.</summary>
    TimeUp = 2
}

/// <summary>Biten bir seviyenin sonucu (seviye sonu ekranı, kayıt ve para sistemi bunu kullanır).</summary>
public struct LevelResult
{
    public LevelData level;
    public bool success;
    public LevelFailReason failReason;

    /// <summary>0-3. Başarısız seviyede 0.</summary>
    public int stars;

    public int collisions;
    public float elapsedSeconds;
}

/// <summary>
/// Seviye akışını yönetir (Yapılacaklar 4.1): seviye başlatma, R ile yeniden başlatma, başarı / başarısızlık
/// durumları ve seviyeden seviyeye geçiş.
///
/// Akış:
///  1) LoadLevel: önceki seviye ve araç silinir, seviye prefab'ı oluşturulur, oyuncu aracı LevelRoot'taki doğma
///     noktasında doğar, kamera araca bağlanır.
///  2) Playing: süre sayılır. Park hedefi tamamlanırsa başarı, çarpma sınırı dolarsa ya da süre biterse başarısızlık.
///  3) Succeeded / Failed: araç girişi kapanır, el freni tutulur, çarpma sayımı durur ve sonuç olayı tetiklenir.
///  4) Restart (R) ya da NextLevel: seviye baştan kurulur.
///
/// Yeniden başlatma, seviyeyi ve aracı SIFIRDAN kurar. Böylece çarpmayla yerinden oynayan park halindeki araçlar,
/// devrilen koniler ve kopan parçalar kendiliğinden temizlenir.
///
/// UI (HUD, seviye sonu ekranı) bu sınıfın olaylarına abone olur; oyuncu aracı seçimi için
/// <see cref="SetPlayerCar"/> kullanılır (Garaj, Aşama 9).
/// </summary>
[DisallowMultipleComponent]
public class LevelManager : MonoBehaviour
{
    [Header("Seviyeler")]
    [Tooltip("Oyundaki tüm seviyeler, oynanma sırasıyla.")]
    [SerializeField] private LevelData[] levels = new LevelData[0];

    [Tooltip("Sahne başlayınca başlangıç seviyesini otomatik yükle. Ana menü/kayıt sistemi gelince kapatılır.")]
    [SerializeField] private bool autoStart = true;

    [Min(0)] [SerializeField] private int startLevelIndex = 0;

    [Header("Oyuncu")]
    [Tooltip("Oyuncu aracı prefab'ı (CarController, CarInput, CarCollisionTracker bulunmalı). Garaj seçimi bunu değiştirir.")]
    [SerializeField] private GameObject playerCarPrefab;

    [Tooltip("Boşsa sahnedeki ilk CameraModeSwitcher otomatik bulunur.")]
    [SerializeField] private CameraModeSwitcher cameraSwitcher;

    /// <summary>Sahnedeki aktif LevelManager (UI için kısayol).</summary>
    public static LevelManager Current { get; private set; }

    /// <summary>Bir seviye yüklenip oyun başladığında tetiklenir (yeniden başlatmada da).</summary>
    public event Action<LevelData> LevelStarted;

    /// <summary>Park tamamlanıp seviye başarıyla bittiğinde tetiklenir.</summary>
    public event Action<LevelResult> LevelCompleted;

    /// <summary>Seviye başarısız olduğunda tetiklenir (çok çarpma ya da süre doldu).</summary>
    public event Action<LevelResult> LevelFailed;

    public LevelState State { get; private set; } = LevelState.None;
    public LevelData CurrentLevel { get; private set; }
    public int CurrentIndex { get; private set; } = -1;

    /// <summary>Seviyede geçen süre (sn). Yeniden başlatmada sıfırlanır.</summary>
    public float ElapsedSeconds { get; private set; }

    /// <summary>Süreli seviyede kalan süre (sn). Süreli değilse -1.</summary>
    public float TimeRemaining =>
        CurrentLevel != null && CurrentLevel.IsTimed ? Mathf.Max(0f, CurrentLevel.TimeLimitSeconds - ElapsedSeconds) : -1f;

    public GameObject Car => carObject;
    public CarCollisionTracker Tracker => tracker;
    public ParkingTarget Target => target;
    public int LevelCount => levels != null ? levels.Length : 0;
    public bool HasNextLevel => levels != null && CurrentIndex >= 0 && CurrentIndex + 1 < levels.Length;
    public GameObject PlayerCarPrefab => playerCarPrefab;

    private GameObject levelInstance;
    private GameObject carObject;
    private CarController carController;
    private CarInput carInput;
    private CarCollisionTracker tracker;
    private ParkingTarget target;
    private bool inputAcquired;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void OnEnable()
    {
        Current = this;
        if (!inputAcquired)
        {
            GameInput.Acquire();
            inputAcquired = true;
        }
        GameInput.RestartPressed += OnRestartPressed;
    }

    private void OnDisable()
    {
        GameInput.RestartPressed -= OnRestartPressed;
        if (inputAcquired)
        {
            GameInput.Release();
            inputAcquired = false;
        }
        if (Current == this) Current = null;
    }

    private void Start()
    {
        if (!autoStart) return;

        if (levels == null || levels.Length == 0)
        {
            Debug.LogWarning("LevelManager: Seviye listesi boş, otomatik başlatılamadı.", this);
            return;
        }

        LoadLevel(Mathf.Clamp(startLevelIndex, 0, levels.Length - 1));
    }

    private void OnDestroy()
    {
        ClearLevel();
    }

    private void Update()
    {
        if (State != LevelState.Playing) return;

        ElapsedSeconds += Time.deltaTime;

        if (CurrentLevel != null && CurrentLevel.IsTimed && ElapsedSeconds >= CurrentLevel.TimeLimitSeconds)
        {
            Finish(false, LevelFailReason.TimeUp);
        }
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>Verilen sıradaki seviyeyi sıfırdan yükler ve başlatır. Başarılıysa true.</summary>
    public bool LoadLevel(int index)
    {
        if (levels == null || index < 0 || index >= levels.Length)
        {
            Debug.LogWarning("LevelManager: Geçersiz seviye sırası: " + index, this);
            return false;
        }

        LevelData data = levels[index];
        if (data == null || data.LevelPrefab == null)
        {
            Debug.LogError("LevelManager: " + index + ". sıradaki LevelData ya da seviye prefab'ı boş.", this);
            return false;
        }

        if (playerCarPrefab == null)
        {
            Debug.LogError("LevelManager: Oyuncu aracı prefab'ı atanmamış.", this);
            return false;
        }

        ClearLevel();

        GameObject newLevel = Instantiate(data.LevelPrefab);
        newLevel.name = data.LevelPrefab.name;

        var root = newLevel.GetComponent<LevelRoot>();
        ParkingTarget newTarget = root != null ? root.Target : null;
        if (root == null || newTarget == null)
        {
            Debug.LogError("LevelManager: Seviye prefab'ında LevelRoot ya da ParkingTarget yok: " + data.LevelPrefab.name, this);
            newLevel.SetActive(false);
            Destroy(newLevel);
            return false;
        }

        levelInstance = newLevel;
        target = newTarget;

        Transform spawn = root.CarSpawnPoint;
        carObject = Instantiate(playerCarPrefab, spawn.position, spawn.rotation);
        carObject.name = playerCarPrefab.name;
        carController = carObject.GetComponent<CarController>();
        carInput = carObject.GetComponent<CarInput>();
        tracker = carObject.GetComponent<CarCollisionTracker>();

        if (carController == null || tracker == null)
        {
            Debug.LogError("LevelManager: Oyuncu aracında CarController ya da CarCollisionTracker yok.", this);
        }

        if (tracker != null) tracker.Failed += OnTrackerFailed;
        target.Parked += OnParked;

        BindCamera();

        CurrentIndex = index;
        CurrentLevel = data;
        ElapsedSeconds = 0f;
        State = LevelState.Playing;

        LevelStarted?.Invoke(data);
        return true;
    }

    /// <summary>Şu anki seviyeyi baştan başlatır (R tuşu).</summary>
    public void Restart()
    {
        if (CurrentIndex < 0) return;
        LoadLevel(CurrentIndex);
    }

    /// <summary>Bir sonraki seviyeye geçer. Sonraki seviye yoksa false döner.</summary>
    public bool NextLevel()
    {
        if (!HasNextLevel) return false;
        return LoadLevel(CurrentIndex + 1);
    }

    /// <summary>Oyuncu aracını değiştirir (Garaj). Yeni araç bir sonraki yüklemede (ya da Restart ile) doğar.</summary>
    public void SetPlayerCar(GameObject carPrefab)
    {
        playerCarPrefab = carPrefab;
    }

    // ---------------------------------------------------------------- İÇ AKIŞ

    private void OnRestartPressed()
    {
        Restart();
    }

    private void OnParked(ParkingTarget parked)
    {
        if (State != LevelState.Playing) return;
        Finish(true, LevelFailReason.None);
    }

    private void OnTrackerFailed()
    {
        if (State != LevelState.Playing) return;
        Finish(false, LevelFailReason.TooManyCollisions);
    }

    private void Finish(bool success, LevelFailReason reason)
    {
        State = success ? LevelState.Succeeded : LevelState.Failed;

        // Sonuç hesaplanmadan önce sayım kapatılırsa yıldız değişmez; sayaç zaten sabit kalır.
        int collisions = tracker != null ? tracker.CollisionCount : 0;
        int stars = success && tracker != null ? tracker.Stars : 0;

        if (tracker != null) tracker.SetCounting(false);
        if (carInput != null) carInput.InputEnabled = false;
        if (carController != null) carController.SetInput(0f, 0f, true); // el freni: araç yerinde kalsın

        var result = new LevelResult
        {
            level = CurrentLevel,
            success = success,
            failReason = reason,
            stars = stars,
            collisions = collisions,
            elapsedSeconds = ElapsedSeconds
        };

        if (success) LevelCompleted?.Invoke(result);
        else LevelFailed?.Invoke(result);
    }

    private void BindCamera()
    {
        if (cameraSwitcher == null) cameraSwitcher = FindFirstObjectByType<CameraModeSwitcher>();
        if (cameraSwitcher != null && carObject != null) cameraSwitcher.SetTarget(carObject.transform, true);
    }

    /// <summary>Mevcut seviyeyi, aracı ve olay bağlantılarını temizler.</summary>
    private void ClearLevel()
    {
        if (tracker != null) tracker.Failed -= OnTrackerFailed;
        if (target != null) target.Parked -= OnParked;

        // Önce kapat sonra yok et: Destroy kare sonunda çalışır, o ana kadar eski nesne yeni seviyeyle karışmasın.
        if (carObject != null)
        {
            carObject.SetActive(false);
            Destroy(carObject);
        }

        if (levelInstance != null)
        {
            levelInstance.SetActive(false);
            Destroy(levelInstance);
        }

        carObject = null;
        carController = null;
        carInput = null;
        tracker = null;
        target = null;
        levelInstance = null;
        State = LevelState.None;
    }
}
