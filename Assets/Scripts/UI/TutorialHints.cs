using UnityEngine;

/// <summary>
/// Öğretici ipuçları (Yapılacaklar 6.5): tuş ikonları (InputPrompts), park alanını gösteren ok ve çok kısa metinler.
/// YALNIZCA Sınıf 1 / Seviye 1'de çalışır (<see cref="tutorialClassNo"/>, <see cref="tutorialLevelNo"/>) ve her ipucu
/// yalnızca gerektiğinde görünür:
///
///  Alt orta (birer birer):
///   1) Sür (WASD / ok tuşları): seviye başında. Oyuncu yaklaşık 1,5 sn sürünce kapanır.
///   2) Park et: sürüş öğrenilince. Araç park alanına girince kapanır. (Park oku artık tutorial'dan bağımsızdır, her seviyede görünür.)
///   3) El freni (Space): araç park alanına yaklaşırken hâlâ hızlıysa. Space'e basılınca ya da yavaşlayınca kapanır.
///
///  Alt sol (birer birer, Yeniden başlat öncelikli):
///   4) Yeniden başlat (R): ilk çarpmadan sonra ya da seviye uzun sürerse.
///   5) Kamera (C): sürüş öğrenildikten kısa süre sonra. C'ye basılınca kapanır.
///
/// Gösterilmiş / yapılmış bir ipucu <see cref="PlayerPrefs"/>'e yazılır ve bir daha gösterilmez.
/// Sıfırlamak için: Parking School > UI > Reset Tutorial Progress menüsü ya da <see cref="ResetProgress"/>.
///
/// Süre sayaçları <see cref="Time.deltaTime"/> kullanır: oyun duraklatılınca ipucu zamanlayıcıları da durur.
/// Seviye başlatma/bitirme olaylarını <see cref="LevelManager"/>'dan dinler; kendini seviye değişince yeniden kurar.
/// </summary>
[DisallowMultipleComponent]
public class TutorialHints : MonoBehaviour
{
    private enum Primary { None, Drive, Park, Brake }
    private enum Secondary { None, Camera, Restart }

    private const string PrefsPrefix = "Tutorial.Seen.";
    private const string IdDrive = "Drive";
    private const string IdPark = "Park";
    private const string IdBrake = "Brake";
    private const string IdCamera = "Camera";
    private const string IdRestart = "Restart";
    private const string IdMechBarrier = "Mech.Barrier";
    private const string IdMechMovingCar = "Mech.MovingCar";
    private const string IdMechOneWay = "Mech.OneWay";
    private const string IdMechIce = "Mech.Ice";
    private const string IdMechRamp = "Mech.Ramp";
    private static readonly string[] AllIds =
    {
        IdDrive, IdPark, IdBrake, IdCamera, IdRestart,
        IdMechBarrier, IdMechMovingCar, IdMechOneWay, IdMechIce, IdMechRamp
    };

    /// <summary>Seviyede ilk kez karşılaşılan mekanikler (her biri için bir ipucu).</summary>
    private enum Mechanic { None, Barrier, MovingCar, OneWay, Ice, Ramp }

    private sealed class MechanicInfo
    {
        public Mechanic kind;
        public string id;
        public Transform anchor;
        public Renderer[] renderers;
    }

    [Header("Hangi seviyede gösterilsin")]
    [SerializeField] private int tutorialClassNo = 1;
    [SerializeField] private int tutorialLevelNo = 1;

    [Header("Alt orta ipuçları")]
    [SerializeField] private CanvasGroup driveHint;
    [SerializeField] private CanvasGroup parkHint;
    [SerializeField] private CanvasGroup brakeHint;

    [Header("Alt sol ipuçları")]
    [SerializeField] private CanvasGroup cameraHint;
    [SerializeField] private CanvasGroup restartHint;

    [Header("Park oku")]
    [SerializeField] private CanvasGroup arrowGroup;
    [Tooltip("Konumlanan ve dönen kök (anchor ve pivot merkezde olmalı).")]
    [SerializeField] private RectTransform arrowRoot;
    [Tooltip("Ok görselinin kabı; yukarı aşağı sallanır.")]
    [SerializeField] private RectTransform arrowImage;
    [Tooltip("Okun park alanının kaç metre üstünü göstereceği.")]
    [SerializeField] private float arrowWorldHeight = 1.5f;
    [Tooltip("Ekran kenarından en az bu kadar piksel (1080p'ye göre) içeride durur.")]
    [SerializeField] private float arrowScreenMargin = 110f;
    [Tooltip("Üstteki HUD'un altında kalması için üstten ayrılan alan (1080p'ye göre piksel).")]
    [SerializeField] private float arrowTopReserve = 190f;
    [Tooltip("Alttaki ipuçlarının üstünde kalması için alttan ayrılan alan (1080p'ye göre piksel).")]
    [SerializeField] private float arrowBottomReserve = 200f;
    [Tooltip("Okun boyut çarpanı (1 = tutorial'daki ilk boyut).")]
    [Range(0.3f, 1.5f)] [SerializeField] private float arrowScale = 0.85f;
    [Tooltip("Okun yukarı aşağı sallanma hızı. Küçük değer = daha yavaş.")]
    [Min(0.1f)] [SerializeField] private float arrowBobSpeed = 2.2f;
    [Tooltip("Okun yukarı aşağı sallanma mesafesi (piksel).")]
    [Min(0f)] [SerializeField] private float arrowBobAmount = 10f;


    [Header("Yanlış yön uyarısı (park yönü kuralı olan her seviyede)")]
    [SerializeField] private CanvasGroup wrongForwardHint;
    [SerializeField] private CanvasGroup wrongReverseHint;
    [Tooltip("Uyarı ipucunun ekranda kalma süresi (sn).")]
    [SerializeField] private float wrongDirectionSeconds = 3f;

    [Header("Yeni mekanik ipuçları (her seviyede, ilk karşılaşmada bir kez; alt orta)")]
    [SerializeField] private CanvasGroup barrierHint;
    [SerializeField] private CanvasGroup movingCarHint;
    [SerializeField] private CanvasGroup oneWayHint;
    [SerializeField] private CanvasGroup iceHint;
    [SerializeField] private CanvasGroup rampHint;
    [Tooltip("Araç mekaniğe bu mesafeden (m) yaklaşınca ipucu çıkar.")]
    [SerializeField] private float mechanicNearDistance = 14f;
    [Tooltip("Seviye başladıktan en az bu kadar saniye sonra (seviye banner'ı ile çakışmasın).")]
    [SerializeField] private float mechanicMinDelay = 2.5f;
    [Tooltip("Araç yaklaşmasa bile seviye bu kadar saniye sürünce bekleyen ipucu gösterilir.")]
    [SerializeField] private float mechanicFallbackSeconds = 10f;
    [Tooltip("Her mekanik ipucunun ekranda kalma süresi (sn).")]
    [SerializeField] private float mechanicDuration = 5f;

    [Header("Nabız animasyonu")]
    [Tooltip("Görünen ipuçlarının en fazla ne kadar büyüyeceği (0,06 = %6).")]
    [Range(0f, 0.2f)] [SerializeField] private float pulseAmount = 0.06f;
    [Tooltip("Nabız hızı.")]
    [SerializeField] private float pulseSpeed = 5f;

    [Header("Zamanlama ve eşikler")]
    [Tooltip("Sür ipucu, oyuncu bu kadar saniye sürünce kapanır.")]
    [SerializeField] private float driveSecondsRequired = 1.5f;
    [Tooltip("Araç park alanına bu mesafeden (m) yakınsa ve hızlıysa el freni ipucu çıkar.")]
    [SerializeField] private float brakeNearDistance = 7f;
    [SerializeField] private float brakeTriggerSpeedKmh = 10f;
    [Tooltip("Hız bunun altına düşünce el freni ipucu kapanır.")]
    [SerializeField] private float brakeReleaseSpeedKmh = 3f;
    [Tooltip("Sürüş öğrenildikten bu kadar saniye sonra kamera ipucu çıkar.")]
    [SerializeField] private float cameraDelay = 4f;
    [SerializeField] private float cameraDuration = 6f;
    [Tooltip("Seviye bu kadar saniye sürerse (çarpma olmasa da) yeniden başlat ipucu çıkar.")]
    [SerializeField] private float restartAfterSeconds = 40f;
    [SerializeField] private float restartDuration = 6f;
    [Tooltip("Görünme/kaybolma hızı (saniyede alfa).")]
    [SerializeField] private float fadeSpeed = 4f;

    private LevelManager manager;
    private CarController car;
    private ParkingTarget target;
    private CarCollisionTracker tracker;
    private RectTransform canvasRect;
    private bool inputAcquired;

    private bool tutorialActive;
    private bool driveDone, parkDone, brakeDone, cameraDone, restartDone;
    private bool brakeVisible;
    private float driveTime;
    private float cameraWait;
    private float cameraTimer;
    private float restartTimer;

    private Primary primary = Primary.None;
    private Secondary secondary = Secondary.None;
    private float wrongTimer;
    private ParkingDirectionRule wrongRule;
    private ParkingTarget wrongTarget;

    private readonly System.Collections.Generic.List<MechanicInfo> pendingMechanics = new System.Collections.Generic.List<MechanicInfo>();
    private MechanicInfo mechanicActive;
    private float mechanicTimer;
    private float levelPlayTime;
    private float mechanicCheckTimer;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void OnEnable()
    {
        if (!inputAcquired)
        {
            GameInput.Acquire();
            inputAcquired = true;
        }
        GameInput.RestartPressed += OnRestartKey;
        GameInput.CameraTogglePressed += OnCameraKey;

        HideAllInstant();
        AdaptForMobile();
        TryBind();
    }

    private void AdaptForMobile()
    {
        bool isMobile = PlatformService.Current.IsMobileDevice;
        SetKeyIconsVisible(driveHint, !isMobile);
        SetKeyIconsVisible(brakeHint, !isMobile);
        SetKeyIconsVisible(cameraHint, !isMobile);
        SetKeyIconsVisible(restartHint, !isMobile);
    }

    private static void SetKeyIconsVisible(CanvasGroup group, bool visible)
    {
        if (group == null) return;
        for (int i = 0; i < group.transform.childCount; i++)
        {
            Transform child = group.transform.GetChild(i);
            if (child.name.StartsWith("keyboard_") || child.name == "Separator")
            {
                child.gameObject.SetActive(visible);
            }
        }
    }

    private void OnDisable()
    {
        GameInput.RestartPressed -= OnRestartKey;
        GameInput.CameraTogglePressed -= OnCameraKey;
        Unbind();

        if (inputAcquired)
        {
            GameInput.Release();
            inputAcquired = false;
        }
    }

private void Update()
    {
        // LevelManager ipuçlarından sonra açılmış olabilir.
        if (manager == null) TryBind();

        Primary wantedPrimary = Primary.None;
        Secondary wantedSecondary = Secondary.None;

        if (manager != null && tutorialActive && manager.State == LevelState.Playing && car != null && target != null)
            Evaluate(out wantedPrimary, out wantedSecondary);

        primary = wantedPrimary;
        secondary = wantedSecondary;

        // Yanlış yön ipucu: tutorial seviyesi fark etmeksizin, süre dolana kadar görünür.
        bool wrongActive = manager != null && manager.State == LevelState.Playing && wrongTimer > 0f;
        if (wrongActive) wrongTimer -= Time.deltaTime; else wrongTimer = 0f;

        // Yeni mekanik ipucu: tutorial ipuçları ve yanlış yön uyarısı varken beklemeye alınır.
        Mechanic wantedMechanic = UpdateMechanic(primary == Primary.None && !wrongActive);

        float step = fadeSpeed * Time.unscaledDeltaTime;
        Fade(driveHint, primary == Primary.Drive, step);
        Fade(parkHint, primary == Primary.Park, step);
        Fade(brakeHint, primary == Primary.Brake, step);
        // Park oku tutorial'dan bağımsızdır: her seviyede, seviye sürerken ve araç park alanına girene kadar görünür.
        bool arrowWanted = manager != null && manager.State == LevelState.Playing && target != null && !target.HasCar;
        Fade(arrowGroup, arrowWanted, step);
        Fade(restartHint, secondary == Secondary.Restart, step);
        Fade(cameraHint, secondary == Secondary.Camera, step);
        Fade(wrongForwardHint, wrongActive && wrongRule == ParkingDirectionRule.ForwardOnly, step);
        Fade(wrongReverseHint, wrongActive && wrongRule == ParkingDirectionRule.ReverseOnly, step);
        Fade(barrierHint, wantedMechanic == Mechanic.Barrier, step);
        Fade(movingCarHint, wantedMechanic == Mechanic.MovingCar, step);
        Fade(oneWayHint, wantedMechanic == Mechanic.OneWay, step);
        Fade(iceHint, wantedMechanic == Mechanic.Ice, step);
        Fade(rampHint, wantedMechanic == Mechanic.Ramp, step);

        // Görünen ipuçları hafifçe nabız atar: dikkat çeker, metin gerektirmez.
        Pulse(driveHint); Pulse(parkHint); Pulse(brakeHint); Pulse(cameraHint); Pulse(restartHint);
        Pulse(wrongForwardHint); Pulse(wrongReverseHint);
        Pulse(barrierHint); Pulse(movingCarHint); Pulse(oneWayHint); Pulse(iceHint); Pulse(rampHint);
    }

    private void LateUpdate()
    {
        // Kamera Update/LateUpdate'te hareket eder; okun konumu en son hesaplanır.
        if (arrowGroup == null || arrowRoot == null || arrowGroup.alpha <= 0.001f || target == null) return;
        UpdateArrow();
    }

    // ---------------------------------------------------------------- BAĞLANTI

    private void TryBind()
    {
        if (manager != null) return;

        manager = LevelManager.Current;
        if (manager == null) return;

        manager.LevelStarted += OnLevelStarted;

        if (manager.State == LevelState.Playing)
            OnLevelStarted(manager.CurrentLevel);
    }

    private void Unbind()
    {
        UnbindWrongDirection();
        if (manager != null) manager.LevelStarted -= OnLevelStarted;
        manager = null;
        car = null;
        target = null;
        tracker = null;
    }

private void OnLevelStarted(LevelData level)
    {
        car = manager != null && manager.Car != null ? manager.Car.GetComponent<CarController>() : null;
        target = manager != null ? manager.Target : null;
        tracker = manager != null ? manager.Tracker : null;
        BindWrongDirection();

        tutorialActive = level != null && level.ClassNo == tutorialClassNo && level.LevelNo == tutorialLevelNo;

        driveDone = IsSeen(IdDrive);
        parkDone = IsSeen(IdPark);
        brakeDone = IsSeen(IdBrake);
        cameraDone = IsSeen(IdCamera);
        restartDone = IsSeen(IdRestart);

        brakeVisible = false;
        driveTime = 0f;
        cameraWait = 0f;
        cameraTimer = 0f;
        restartTimer = 0f;
        primary = Primary.None;
        secondary = Secondary.None;

        HideAllInstant();
        DetectMechanics();
    }

    // ---------------------------------------------------------------- MANTIK

    private void Evaluate(out Primary wantedPrimary, out Secondary wantedSecondary)
    {
        float dt = Time.deltaTime;

        // 1) Sürüş öğrenildi mi?
        if (!driveDone && GameInput.Move.sqrMagnitude > 0.01f)
        {
            driveTime += dt;
            if (driveTime >= driveSecondsRequired)
            {
                driveDone = true;
                MarkSeen(IdDrive);
            }
        }

        // 2) Araç park alanına girdi mi? (ok ve metin artık gerekmez)
        if (!parkDone && target.HasCar)
        {
            parkDone = true;
            MarkSeen(IdPark);
        }

        // 3) El freni: park alanına yaklaşırken hâlâ hızlıysa göster.
        Vector3 toTarget = target.transform.position - car.transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        float speed = car.SpeedKmh;

        if (driveDone && !brakeDone)
        {
            if (!brakeVisible)
            {
                brakeVisible = distance < brakeNearDistance && speed > brakeTriggerSpeedKmh;
            }
            else if (GameInput.Handbrake)
            {
                brakeDone = true;
                brakeVisible = false;
                MarkSeen(IdBrake);
            }
            else if (distance > brakeNearDistance + 2f || speed < brakeReleaseSpeedKmh)
            {
                brakeVisible = false;
            }
        }
        else
        {
            brakeVisible = false;
        }

        if (!driveDone) wantedPrimary = Primary.Drive;
        else if (brakeVisible) wantedPrimary = Primary.Brake;
        else if (!parkDone) wantedPrimary = Primary.Park;
        else wantedPrimary = Primary.None;

        // 4) Yeniden başlat: ilk çarpmadan sonra ya da seviye uzun sürerse bir kez göster.
        bool collided = tracker != null && tracker.CollisionCount > 0;
        if (!restartDone && (collided || manager.ElapsedSeconds >= restartAfterSeconds))
        {
            restartDone = true;
            restartTimer = restartDuration;
            MarkSeen(IdRestart);
        }

        // 5) Kamera: sürüş öğrenildikten kısa süre sonra bir kez göster (yeniden başlat ipucu varsa bekle).
        if (driveDone && !cameraDone)
        {
            cameraWait += dt;
            if (cameraWait >= cameraDelay && restartTimer <= 0f)
            {
                cameraDone = true;
                cameraTimer = cameraDuration;
                MarkSeen(IdCamera);
            }
        }

        if (restartTimer > 0f)
        {
            restartTimer -= dt;
            wantedSecondary = Secondary.Restart;
        }
        else if (cameraTimer > 0f)
        {
            cameraTimer -= dt;
            wantedSecondary = Secondary.Camera;
        }
        else
        {
            wantedSecondary = Secondary.None;
        }
    }

    private void OnCameraKey()
    {
        if (!tutorialActive) return;

        // Oyuncu kamerayı zaten değiştirebiliyor: ipucu artık gerekmez.
        if (!cameraDone)
        {
            cameraDone = true;
            MarkSeen(IdCamera);
        }
        cameraTimer = 0f;
    }

    private void OnRestartKey()
    {
        if (!tutorialActive) return;

        if (!restartDone)
        {
            restartDone = true;
            MarkSeen(IdRestart);
        }
        restartTimer = 0f;
    }

// ---------------------------------------------------------------- YENİ MEKANİKLER

    /// <summary>
    /// Seviye başlarken seviyedeki mekanikleri tarar (hareketli bariyer, hareketli araç, tek yön kapısı, buz, rampa).
    /// Daha önce gösterilmemiş olanlar sıraya girer; her biri ilk karşılaşmada kısa, ikon ağırlıklı bir ipucuyla bir kez gösterilir.
    /// </summary>
    private void DetectMechanics()
    {
        pendingMechanics.Clear();
        mechanicActive = null;
        mechanicTimer = 0f;
        levelPlayTime = 0f;
        mechanicCheckTimer = 0f;

        LevelRoot root = FindFirstObjectByType<LevelRoot>();
        if (root == null) return;

        AddMechanic(Mechanic.Barrier, IdMechBarrier, root.GetComponentsInChildren<MovingBarrier>(false));
        AddMechanic(Mechanic.MovingCar, IdMechMovingCar, root.GetComponentsInChildren<MovingCarPath>(false));
        AddMechanic(Mechanic.OneWay, IdMechOneWay, root.GetComponentsInChildren<OneWayGate>(false));
        AddMechanic(Mechanic.Ice, IdMechIce, root.GetComponentsInChildren<IceZone>(false));

        // Rampa için ayrı bir bileşen yok: "Ramp" adlı nesneler aranır (korkuluklar hariç).
        // Hiç bulunamazsa çok katlı seviye (üst kat örtüsü) rampa sayılır.
        if (IsSeen(IdMechRamp)) return;
        var ramps = new System.Collections.Generic.List<Component>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
        {
            string n = t.name;
            if (n.IndexOf("ramp", System.StringComparison.OrdinalIgnoreCase) >= 0 &&
                n.IndexOf("rail", System.StringComparison.OrdinalIgnoreCase) < 0)
                ramps.Add(t);
        }
        if (ramps.Count == 0)
        {
            foreach (UpperFloorOcclusion o in root.GetComponentsInChildren<UpperFloorOcclusion>(false)) ramps.Add(o);
        }
        AddMechanic(Mechanic.Ramp, IdMechRamp, ramps.ToArray());
    }

    private void AddMechanic(Mechanic kind, string id, Component[] sources)
    {
        if (sources == null || sources.Length == 0 || IsSeen(id)) return;

        var info = new MechanicInfo { kind = kind, id = id };
        var found = new System.Collections.Generic.List<Renderer>();
        foreach (Component c in sources)
        {
            if (c == null) continue;
            if (info.anchor == null) info.anchor = c.transform;
            foreach (Renderer r in c.GetComponentsInChildren<Renderer>(false))
            {
                if (found.Count < 24) found.Add(r);
            }
        }
        info.renderers = found.ToArray();
        pendingMechanics.Add(info);
    }

    /// <summary>
    /// Gösterilecek mekanik ipucunu döndürür. Araç mekaniğe yaklaşınca (ya da seviye uzun sürünce) bekleyen ilk ipucu çıkar,
    /// <see cref="mechanicDuration"/> saniye görünür ve bir daha gösterilmemek üzere kaydedilir.
    /// Zamanlayıcı <see cref="Time.deltaTime"/> kullanır: duraklatınca durur. <paramref name="allowed"/> false ise bekler.
    /// </summary>
    private Mechanic UpdateMechanic(bool allowed)
    {
        if (manager == null || manager.State != LevelState.Playing || car == null)
        {
            mechanicActive = null;
            mechanicTimer = 0f;
            return Mechanic.None;
        }

        float dt = Time.deltaTime;
        levelPlayTime += dt;

        if (mechanicActive != null)
        {
            if (!allowed) return Mechanic.None;

            mechanicTimer -= dt;
            if (mechanicTimer <= 0f)
            {
                MarkSeen(mechanicActive.id);
                pendingMechanics.Remove(mechanicActive);
                mechanicActive = null;
                return Mechanic.None;
            }
            return mechanicActive.kind;
        }

        if (!allowed || pendingMechanics.Count == 0 || levelPlayTime < mechanicMinDelay) return Mechanic.None;

        mechanicCheckTimer -= dt;
        if (mechanicCheckTimer > 0f) return Mechanic.None;
        mechanicCheckTimer = 0.2f;

        Vector3 carPos = car.transform.position;
        foreach (MechanicInfo m in pendingMechanics)
        {
            if (levelPlayTime >= mechanicFallbackSeconds || MechanicDistance(m, carPos) <= mechanicNearDistance)
            {
                mechanicActive = m;
                mechanicTimer = mechanicDuration;
                return m.kind;
            }
        }
        return Mechanic.None;
    }

    /// <summary>Aracın, mekaniğin en yakın parçasına olan mesafesi (m). Parça yoksa bağlantı noktasına bakılır.</summary>
    private static float MechanicDistance(MechanicInfo m, Vector3 carPos)
    {
        float best = float.MaxValue;
        foreach (Renderer r in m.renderers)
        {
            if (r == null) continue;
            best = Mathf.Min(best, r.bounds.SqrDistance(carPos));
        }

        if (best == float.MaxValue)
        {
            if (m.anchor == null) return float.MaxValue;
            best = (m.anchor.position - carPos).sqrMagnitude;
        }
        return Mathf.Sqrt(best);
    }


// ---------------------------------------------------------------- YANLIŞ YÖN

    private void BindWrongDirection()
    {
        UnbindWrongDirection();
        wrongTarget = target;
        if (wrongTarget != null) wrongTarget.WrongDirection += OnWrongDirection;
    }

    private void UnbindWrongDirection()
    {
        if (wrongTarget != null) wrongTarget.WrongDirection -= OnWrongDirection;
        wrongTarget = null;
        wrongTimer = 0f;
    }

    /// <summary>Oyuncu yön kuralı olan alana yanlış yönde park etmeye çalışınca ipucunu gösterir (her seviyede, her seferinde).</summary>
    private void OnWrongDirection(ParkingTarget source)
    {
        wrongRule = source.DirectionRule;
        wrongTimer = wrongDirectionSeconds;
    }

        // ---------------------------------------------------------------- GÖRÜNÜM

    private static void Fade(CanvasGroup group, bool show, float step)
    {
        if (group == null) return;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, step);
    }

/// <summary>Görünür ipucu panelini yavaşça büyütüp küçültür. Gizliyken ölçek 1'e döner. Duraklatmada da çalışır (unscaled).</summary>
    private void Pulse(CanvasGroup group)
    {
        if (group == null) return;
        float k = group.alpha <= 0.01f ? 0f : group.alpha;
        float s = 1f + pulseAmount * k * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed));
        group.transform.localScale = new Vector3(s, s, 1f);
    }


private void HideAllInstant()
    {
        SetAlpha(driveHint, 0f);
        SetAlpha(parkHint, 0f);
        SetAlpha(brakeHint, 0f);
        SetAlpha(cameraHint, 0f);
        SetAlpha(restartHint, 0f);
        SetAlpha(arrowGroup, 0f);
        SetAlpha(wrongForwardHint, 0f);
        SetAlpha(wrongReverseHint, 0f);
        SetAlpha(barrierHint, 0f);
        SetAlpha(movingCarHint, 0f);
        SetAlpha(oneWayHint, 0f);
        SetAlpha(iceHint, 0f);
        SetAlpha(rampHint, 0f);
    }

    private static void SetAlpha(CanvasGroup group, float alpha)
    {
        if (group != null) group.alpha = alpha;
    }

    /// <summary>
    /// Oku park alanının üstüne koyar. Alan ekranın dışındaysa ok ekran kenarına yapışır ve alana doğru döner.
    /// </summary>
    private void UpdateArrow()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        if (canvasRect == null)
        {
            Canvas canvas = GetComponentInParent<Canvas>();
            canvasRect = canvas != null ? canvas.rootCanvas.transform as RectTransform : null;
            if (canvasRect == null) return;
        }

        float k = Screen.height / 1080f;
        Vector3 screen = cam.WorldToScreenPoint(target.transform.position + Vector3.up * arrowWorldHeight);
        Vector2 center = new Vector2(Screen.width, Screen.height) * 0.5f;
        Vector2 p = new Vector2(screen.x, screen.y);

        // Kameranın arkasındaki nokta ters yansır; ok yine doğru tarafı göstersin.
        bool behind = screen.z < 0f;
        if (behind) p = center - (p - center);

        float xMin = arrowScreenMargin * k;
        float xMax = Screen.width - xMin;
        float yMin = arrowBottomReserve * k;
        float yMax = Screen.height - arrowTopReserve * k;

        bool onScreen = !behind && p.x >= xMin && p.x <= xMax && p.y >= yMin && p.y <= yMax;

        Vector2 position;
        float angle;
        if (onScreen)
        {
            position = p;
            angle = 180f; // aşağı bakar (ok sprite'ı varsayılan olarak yukarı bakar)
        }
        else
        {
            Vector2 d = p - center;
            if (d.sqrMagnitude < 1f) d = Vector2.down;

            float sx = Mathf.Abs(d.x) < 0.0001f ? float.MaxValue : ((d.x > 0f ? xMax : xMin) - center.x) / d.x;
            float sy = Mathf.Abs(d.y) < 0.0001f ? float.MaxValue : ((d.y > 0f ? yMax : yMin) - center.y) / d.y;
            float s = Mathf.Min(sx, sy);

            position = center + d * s;
            angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - 90f;
        }

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, position, null, out Vector2 local))
            arrowRoot.anchoredPosition = local;

        arrowRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
        arrowRoot.localScale = Vector3.one * arrowScale;

        if (arrowImage != null)
            arrowImage.anchoredPosition = new Vector2(0f, Mathf.Sin(Time.unscaledTime * arrowBobSpeed) * arrowBobAmount);
    }

    // ---------------------------------------------------------------- KAYIT

    private static bool IsSeen(string id)
    {
        return PlayerPrefs.GetInt(PrefsPrefix + id, 0) == 1;
    }

    private static void MarkSeen(string id)
    {
        PlayerPrefs.SetInt(PrefsPrefix + id, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Tüm ipuçlarını yeniden gösterilecek hâle getirir (test ve "öğreticiyi tekrar göster" için).</summary>
    public static void ResetProgress()
    {
        foreach (string id in AllIds) PlayerPrefs.DeleteKey(PrefsPrefix + id);
        PlayerPrefs.Save();
    }

    [ContextMenu("İpucu ilerlemesini sıfırla")]
    private void ResetProgressFromMenu()
    {
        ResetProgress();
    }
}
