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

    /// <summary>Bu seviyede ödüllü reklamla kaç kez "devam et" kullanıldı (yıldız/ödül dengesi için).</summary>
    public int continuesUsed;

    /// <summary>Mükemmel park mı? (Park anında düz ve çizgilerin içinde; yalnızca ödül şartı.) Başarısız seviyede false.</summary>
    public bool perfectPark;

    /// <summary>Seviyenin sıralı numarası (1 tabanlı, sınıftan bağımsız). Ödül çarpan kademeleri bunu kullanır.</summary>
    public int levelNumber;

    /// <summary>Bu bitişten önce kayıtlı en iyi yıldız (0 = seviye ilk kez bitiyor). Tekrar oynama ödül indirimi bunu kullanır.</summary>
    public int previousBestStars;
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
    [Tooltip("Tüm seviyelerin tek kaynağı (menüler de bunu kullanır). Atanmışsa ve doluysa aşağıdaki liste yerine bu kullanılır.")]
    [SerializeField] private LevelCatalog catalog;

    [Tooltip("Katalog yoksa ya da boşsa kullanılan seviye listesi, oynanma sırasıyla.")]
    [SerializeField] private LevelData[] levels = new LevelData[0];

    [Tooltip("Sahne başlayınca başlangıç seviyesini otomatik yükle. Ana menü/kayıt sistemi gelince kapatılır.")]
    [SerializeField] private bool autoStart = true;

    [Min(0)] [SerializeField] private int startLevelIndex = 0;

    [Header("Devam et (ödüllü reklam)")]
    [Tooltip("Bir seviyede başarısızlıktan sonra en fazla kaç kez \"devam et\" kullanılabilir.")]
    [Min(0)] [SerializeField] private int maxContinuesPerLevel = 1;

    [Tooltip("Çarpma yüzünden başarısız olunca araç, başarısızlıktan en az bu kadar saniye önceki güvenli konuma döner.")]
    [Min(0.5f)] [SerializeField] private float safePoseRewindSeconds = 2f;

    [Tooltip("Güvenli konum, başarısızlık noktasından en az bu kadar metre uzakta olmalı (engelin dibinde kalınmasın).")]
    [Min(0f)] [SerializeField] private float safePoseMinDistance = 3f;

    [Tooltip("Bir çarpmadan sonra bu kadar saniye geçmeden alınan konumlar güvenli sayılmaz.")]
    [Min(0f)] [SerializeField] private float safePoseCollisionClearSeconds = 1.5f;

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

    /// <summary>Başarısız seviyeye "devam et" ile geri dönüldüğünde tetiklenir (seviye yeniden kurulmaz).</summary>
    public event Action<LevelData> LevelContinued;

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

    /// <summary>Seviyeler, oynanma sırasıyla (katalogdan ya da yedek listeden).</summary>
    public System.Collections.Generic.IReadOnlyList<LevelData> Levels => levels;

    /// <summary>Bu seviyede şimdiye kadar kullanılan "devam et" sayısı.</summary>
    public int ContinuesUsed => continuesUsed;

    /// <summary>Başarısız seviyeye şu an "devam et" ile dönülebilir mi?</summary>
    public bool CanContinue => State == LevelState.Failed && carObject != null && tracker != null && continuesUsed < maxContinuesPerLevel;

    private GameObject levelInstance;
    private GameObject carObject;
    private CarController carController;
    private CarInput carInput;
    private CarCollisionTracker tracker;
    private ParkingTarget target;
    private bool inputAcquired;

    // Araç doğma animasyonu sürerken (sn): sürüş girişi kapalı, süre sayacı durur.
    private float spawnLockRemaining;

    // Devam et: kısa konum geçmişi (güvenli konuma dönmek için).
    private struct PoseSample
    {
        public float time;
        public Vector3 position;
        public Quaternion rotation;
        public bool safe;
    }

    private const float PoseSampleInterval = 0.25f;
    private const float PoseHistorySeconds = 10f;

    private readonly System.Collections.Generic.List<PoseSample> poseHistory = new System.Collections.Generic.List<PoseSample>();
    private float nextPoseSampleTime;
    private float lastCollisionTime = -999f;
    private float failedAtTime;
    private Vector3 failedAtPosition;
    private LevelFailReason lastFailReason;
    private int continuesUsed;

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

    private void Awake()
    {
        // Seviye listesinin tek kaynağı katalogdur; menü sahnesi de aynı listeyi kullanır.
        if (catalog != null && catalog.Count > 0) levels = catalog.ToArray();
    }

    private void Start()
    {
        ApplySavedCar();

        // Menüden gelindiyse istenen seviye açılır; yoksa (sahne doğrudan başlatıldı) başlangıç seviyesi.
        if (SceneFlow.TryConsumeRequestedLevel(out int requestedIndex))
        {
            if (levels != null && levels.Length > 0)
            {
                LoadLevel(Mathf.Clamp(requestedIndex, 0, levels.Length - 1));
                return;
            }
        }

        if (!autoStart) return;

        if (levels == null || levels.Length == 0)
        {
            Debug.LogWarning("LevelManager: Seviye listesi boş, otomatik başlatılamadı.", this);
            return;
        }

        LoadLevel(Mathf.Clamp(startLevelIndex, 0, levels.Length - 1));
    }

    /// <summary>Oyuncu aracı olarak kayıttaki seçili aracı kullanır (Garaj seçimi). Katalog ya da araç yoksa sahnedeki prefab kalır.</summary>
    private void ApplySavedCar()
    {
        CarCatalog carCatalog = CarCatalog.Load();
        CarData saved = carCatalog != null ? carCatalog.GetSelected() : null;
        if (saved != null && saved.Model != null) playerCarPrefab = saved.Model;
    }

    private void OnDestroy()
    {
        ClearLevel();
    }

    private void Update()
    {
        if (State != LevelState.Playing) return;

        // Doğma animasyonu: araç havadan yerine otururken sürüş ve süre beklesin.
        if (spawnLockRemaining > 0f)
        {
            spawnLockRemaining -= Time.deltaTime;
            if (spawnLockRemaining <= 0f)
            {
                spawnLockRemaining = 0f;
                if (carInput != null) carInput.InputEnabled = true;
            }
            return;
        }

        ElapsedSeconds += Time.deltaTime;
        SamplePose();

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
        LevelBatcher.Combine(newLevel);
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

        if (tracker != null)
        {
            tracker.Failed += OnTrackerFailed;
            tracker.CollisionCounted += OnTrackerCollision;
        }
        target.Parked += OnParked;

        BindCamera();

        CurrentIndex = index;
        CurrentLevel = data;
        ElapsedSeconds = 0f;
        continuesUsed = 0;
        lastCollisionTime = -999f;
        lastFailReason = LevelFailReason.None;
        ResetPoseHistory();
        // Doğma animasyonu (seviye başı, R, yeniden başlat, sonraki seviye hepsinde LoadLevel'dan geçer).
        spawnLockRemaining = 0f;
        var bodyMotion = carObject.GetComponent<CarBodyMotion>();
        if (bodyMotion != null)
        {
            bodyMotion.PlaySpawn();
            spawnLockRemaining = bodyMotion.SpawnDuration;
            if (spawnLockRemaining > 0f && carInput != null) carInput.InputEnabled = false;
        }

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

    /// <summary>
    /// Başarısız seviyeye ödüllü reklamla devam eder (GDD: güvenli konumdan devam, haklar ve süre yenilenir).
    ///  - Çarpma yüzünden başarısız olunduysa araç, başarısızlıktan birkaç saniye önceki güvenli konuma döner.
    ///    Süre dolduysa araç olduğu yerde kalır.
    ///  - Çarpma sayacı sıfırlanır, süreli seviyede süre yenilenir. Seviye yeniden kurulmaz.
    /// Not: Çarpma hakları yenilendiği için devamdan sonra yıldız yeniden 3'e çıkabilir; <see cref="LevelResult.continuesUsed"/>
    /// ile ödül/yıldız dengesi sonradan ayarlanabilir.
    /// Devam edilebildiyse true döner.
    /// </summary>
    public bool ContinueAfterFail()
    {
        if (!CanContinue) return false;

        if (lastFailReason == LevelFailReason.TooManyCollisions && TryGetSafePose(out Vector3 position, out Quaternion rotation))
            TeleportCar(position, rotation);

        tracker.ResetTracker();
        if (target != null) target.ResetTarget();
        ElapsedSeconds = 0f;
        continuesUsed++;
        lastCollisionTime = -999f;

        if (carController != null) carController.ResetState();
        if (carInput != null) carInput.InputEnabled = true;
        BindCamera();

        ResetPoseHistory();
        State = LevelState.Playing;
        LevelContinued?.Invoke(CurrentLevel);
        return true;
    }

    // ---------------------------------------------------------------- İÇ AKIŞ

    private void OnTrackerCollision(CarCollisionInfo info)
    {
        lastCollisionTime = Time.time;
    }

    private void ResetPoseHistory()
    {
        poseHistory.Clear();
        nextPoseSampleTime = 0f;
        RecordPose();
    }

    private void SamplePose()
    {
        if (carObject == null || Time.time < nextPoseSampleTime) return;
        RecordPose();
    }

    private void RecordPose()
    {
        if (carObject == null) return;

        nextPoseSampleTime = Time.time + PoseSampleInterval;
        poseHistory.Add(new PoseSample
        {
            time = Time.time,
            position = carObject.transform.position,
            rotation = carObject.transform.rotation,
            safe = Time.time - lastCollisionTime >= safePoseCollisionClearSeconds
        });

        // Yalnızca son birkaç saniye tutulur.
        float oldest = Time.time - PoseHistorySeconds;
        while (poseHistory.Count > 1 && poseHistory[0].time < oldest) poseHistory.RemoveAt(0);
    }

    /// <summary>
    /// Güvenli konumu seçer: çarpmadan uzak, başarısızlık noktasından en az <c>safePoseMinDistance</c> metre uzak ve
    /// başarısızlıktan en az <c>safePoseRewindSeconds</c> önceki en yeni konum. Bulunamazsa şartlar sırayla gevşetilir,
    /// en sonda en eski kayıt (genellikle başlangıç) kullanılır.
    /// </summary>
    private bool TryGetSafePose(out Vector3 position, out Quaternion rotation)
    {
        position = default;
        rotation = default;
        if (poseHistory.Count == 0) return false;

        float timeLimit = failedAtTime - safePoseRewindSeconds;
        float minDistSqr = safePoseMinDistance * safePoseMinDistance;

        // 1. geçiş: zaman ve uzaklık şartı; 2. geçiş: yalnızca uzaklık şartı.
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = poseHistory.Count - 1; i >= 0; i--)
            {
                PoseSample sample = poseHistory[i];
                if (!sample.safe) continue;
                if (pass == 0 && sample.time > timeLimit) continue;
                if ((sample.position - failedAtPosition).sqrMagnitude < minDistSqr) continue;

                position = sample.position;
                rotation = sample.rotation;
                return true;
            }
        }

        // Uygun örnek yok (geçmiş kısa ya da hep engel yakını): en eski kayıt.
        position = poseHistory[0].position;
        rotation = poseHistory[0].rotation;
        return true;
    }

    private void TeleportCar(Vector3 position, Quaternion rotation)
    {
        var body = carObject.GetComponent<Rigidbody>();
        if (body != null)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = position;
            body.rotation = rotation;
        }
        carObject.transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();
    }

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
        bool perfect = success && target != null && target.IsPerfect;
        // RecordLevelResult en iyi yıldızı güncellemeden ÖNCE okunmalı (tekrar oynama ödülü için).
        int previousBest = success ? SaveManager.GetStars(CurrentLevel) : 0;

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
            elapsedSeconds = ElapsedSeconds,
            continuesUsed = continuesUsed,
            perfectPark = perfect,
            levelNumber = CurrentIndex + 1,
            previousBestStars = previousBest
        };

        if (!success)
        {
            lastFailReason = reason;
            failedAtTime = Time.time;
            failedAtPosition = carObject != null ? carObject.transform.position : Vector3.zero;
        }

        // Kayıt: en iyi yıldız saklanır (8.1). Olaydan önce yazılır, böylece dinleyen UI güncel kaydı görür.
        if (success) SaveManager.RecordLevelResult(result);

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
        if (tracker != null)
        {
            tracker.Failed -= OnTrackerFailed;
            tracker.CollisionCounted -= OnTrackerCollision;
        }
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
