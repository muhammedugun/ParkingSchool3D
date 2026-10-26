using UnityEngine;

/// <summary>
/// Aracın görsel gövde hareketi (cilalama / game feel). FİZİĞE DOKUNMAZ: collider, Rigidbody ve tekerlekler olduğu gibi kalır;
/// yalnızca gövde mesh'leri, kendilerini taşıyan "BodyPivot" adlı bir nesne üzerinden hafifçe oynatılır.
///
/// Ne yapar:
///  1) Yatma ve eğilme: Dönüşte gövde dışa yatar (roll), frende öne dalar, gazda arkaya çöker (pitch).
///     İvme, Rigidbody hızındaki değişimden okunur; hedef açı yay-sönüm sistemine verilir, bu yüzden hareket yumuşak başlar,
///     hafifçe aşar ve oturur.
///  2) Çarpma sıçraması: Sayılan her çarpmada (<see cref="CarCollisionTracker.CollisionCounted"/>) gövdeye çarpma yönünde
///     kısa bir yay-sönüm sarsıntısı verilir (öne çarpınca öne dalar, yandan çarpınca yana sallanır).
///  3) İniş / rampa sonu: Aracın aşağı yöndeki dikey hızı yere değince aniden kesilirse süspansiyon "çöker"; gövde çöküp geri
///     yaylanır, kamera hafifçe vurulur (<see cref="CameraShake"/>), tekerlek diplerinden toz çıkar ve alçak bir tok ses çalar.
///     Ek olarak dikey ivme her karede gövdeyi hafifçe aşağı/yukarı oynatır (tümsek, rampa geçişi).
///
/// Kurulum: Araç prefab'ının köküne eklenir (CarController ile aynı nesne). Gövde mesh'leri çalışma anında (Start) bir
/// "BodyPivot" altına alınır: "Wheels", collider'lı ve parçacık sistemli nesneler hariç, kökün altındaki tüm mesh'li çocuklar
/// (Body, Door, vb.) taşınır. Dünya konumları korunur, görünüm değişmez. Prefab dosyası değiştirilmez.
///
/// Menü araç önizlemesi (MenuCarDisplay) bütün script'leri siler; bu bileşen o durumda Start'a hiç ulaşmaz, zararsızdır.
/// </summary>
[DisallowMultipleComponent]
public class CarBodyMotion : MonoBehaviour
{
    [Header("Yatma ve eğilme")]
    [Tooltip("Dönüşte gövdenin dışa yatması: 1 g yanal ivmede kaç derece. 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float rollPerG = 4.5f;

    [Tooltip("Frende gövdenin öne dalması: 1 g yavaşlamada kaç derece. 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float pitchBrakePerG = 3.5f;

    [Tooltip("Gazda gövdenin arkaya çökmesi: 1 g ivmede kaç derece. Fren dalmasından daha hafif tutulur.")]
    [Min(0f)] [SerializeField] private float pitchAccelPerG = 2.2f;

    [Tooltip("Yatmanın üst sınırı (derece).")]
    [Min(0f)] [SerializeField] private float maxRoll = 4f;

    [Tooltip("Eğilmenin üst sınırı (derece).")]
    [Min(0f)] [SerializeField] private float maxPitch = 3.5f;

    [Tooltip("Gövdenin döndüğü eksenin araç kökünden yüksekliği (m). Düşük = tekerlek hizasında döner, çatı daha çok kayar.")]
    [SerializeField] private float pivotHeight = 0.25f;

    [Tooltip("Dikey ivmenin gövdeyi oynatma miktarı (m / (m/s²)). 0 = kapalı. Tümsek ve rampa geçişinde gövde hafifçe çöker.")]
    [Min(0f)] [SerializeField] private float heavePerAccel = 0.003f;

    [Tooltip("Gövdenin en fazla ne kadar aşağı inebileceği (m). Zemine ya da tekerlek kuyusuna gömülmesin.")]
    [Min(0.005f)] [SerializeField] private float maxDrop = 0.06f;

    [Tooltip("Gövdenin en fazla ne kadar yukarı çıkabileceği (m).")]
    [Min(0.005f)] [SerializeField] private float maxRise = 0.04f;

    [Header("Yay / sönüm")]
    [Tooltip("Yatma yayının frekansı (Hz). Büyük = daha sert ve hızlı.")]
    [Min(0.5f)] [SerializeField] private float rollFrequency = 2.4f;

    [Tooltip("Yatma sönümü. 1 = aşmaz, 0.3-0.5 = hafif yaylanır.")]
    [Range(0.1f, 1.2f)] [SerializeField] private float rollDamping = 0.42f;

    [Min(0.5f)] [SerializeField] private float pitchFrequency = 2.1f;
    [Range(0.1f, 1.2f)] [SerializeField] private float pitchDamping = 0.4f;

    [Min(0.5f)] [SerializeField] private float heaveFrequency = 3f;
    [Range(0.1f, 1.2f)] [SerializeField] private float heaveDamping = 0.35f;

    [Tooltip("Ivmenin yumuşatma süresi (sn). Fizik adımı gürültüsünü ve tek karelik sıçramaları (örn. durma kilidi) süzer.")]
    [Min(0.01f)] [SerializeField] private float accelSmoothing = 0.07f;

    [Tooltip("Hesaba katılan en büyük yanal / boyuna ivme (g).")]
    [Min(0.2f)] [SerializeField] private float maxAccelG = 1.2f;

    [Header("Çarpma sıçraması")]
    [Tooltip("Çarpma şiddeti 1 iken gövdeye verilen dönme hızı (derece/sn).")]
    [Min(0f)] [SerializeField] private float collisionAngleKick = 50f;

    [Tooltip("Çarpmada gövdenin çarpma yönünün tersine kayma hızı (m/sn). Gövde atalet yüzünden geride kalır.")]
    [Min(0f)] [SerializeField] private float collisionShove = 0.35f;

    [Tooltip("Çarpmada gövdenin aşağı çökme hızı (m/sn).")]
    [Min(0f)] [SerializeField] private float collisionHop = 0.3f;

    [Tooltip("Bu çarpma hızında (m/s) sıçrama tam güce ulaşır.")]
    [Min(0.5f)] [SerializeField] private float collisionFullSpeed = 5f;

    [Header("İniş (rampa sonu / sıçrama)")]
    [Tooltip("İniş sayılması için aşağı yöndeki dikey hızın en az bu kadar (m/s) olması gerekir.")]
    [Min(0.3f)] [SerializeField] private float landMinSpeed = 1.2f;

    [Tooltip("İniş sayılması için dikey hızın yere değince en az bu kadar (m/s) toparlanması (kesilmesi) gerekir.")]
    [Min(0.2f)] [SerializeField] private float landRecoverSpeed = 1f;

    [Tooltip("Bu iniş hızında (m/s) efektler tam güce ulaşır.")]
    [Min(1f)] [SerializeField] private float landFullSpeed = 6.5f;

    [Tooltip("Aşağı hız hafızasının sıfıra sönme hızı (m/s²). Büyük değer = eski düşüşler çabuk unutulur.")]
    [Min(0.5f)] [SerializeField] private float downSpeedRelax = 5f;

    [Tooltip("İniş hızına göre gövdenin aşağı çökme hızı (m/s başına). Üst sınır 1,1 m/s.")]
    [Min(0f)] [SerializeField] private float landHeaveKick = 0.14f;

    [Tooltip("İniş hızına göre burnun öne dalma hızı (derece/sn, m/s başına).")]
    [Min(0f)] [SerializeField] private float landPitchKick = 3f;

    [Tooltip("En hafif ve en sert inişte kamera sarsıntı gücü (0-1).")]
    [SerializeField] private Vector2 landCameraShake = new Vector2(0.05f, 0.45f);

    [Tooltip("İniş sesinin ses seviyesi çarpanı. Çarpma kliplerinden alçak pitch ile çalınır. 0 = sessiz.")]
    [Range(0f, 1f)] [SerializeField] private float landSoundVolume = 0.6f;

    [Tooltip("Tekerlek diplerinden toz çıksın mı?")]
    [SerializeField] private bool landDust = true;

    [Tooltip("Seviye başlarken / araç ışınlanınca bu kadar saniye iniş sayılmaz (doğma anındaki küçük düşüş sahte iniş üretmesin).")]
    [Min(0f)] [SerializeField] private float landGraceSeconds = 1f;

    [Header("Park oturması")]
    [Tooltip("Park tamamlanınca burnun öne dalma hızı (derece/sn). Mevcut yay burnu geri yaylandırıp oturtur. 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float settlePitchKick = 34f;

    [Tooltip("Park tamamlanınca süspansiyonun çökme hızı (m/sn).")]
    [Min(0f)] [SerializeField] private float settleHeaveKick = 0.6f;

    [Tooltip("Oturma sırasında gövdeye verilen rastgele yan sallanma hızı (derece/sn). Hep aynı yöne yaylanmasın diye çok küçük tutulur.")]
    [Min(0f)] [SerializeField] private float settleRollKick = 6f;

    [Header("Doğma animasyonu (seviye başı / yeniden başlatma)")]
    [Tooltip("Araç doğarken gövdenin başlangıç yüksekliği (m). 0 = doğma animasyonu kapalı.")]
    [Min(0f)] [SerializeField] private float spawnDropHeight = 0.45f;

    [Tooltip("Gövdenin düşmeden önce havada beklediği süre (sn). Ekran açılırken (SceneFader.Dip) düşüş görünsün diye kısa bir bekleme.")]
    [Min(0f)] [SerializeField] private float spawnHoverSeconds = 0.1f;

    [Tooltip("Düşüş süresi (sn).")]
    [Min(0.05f)] [SerializeField] private float spawnDropSeconds = 0.26f;

    [Tooltip("Düşerken burnun başlangıç eğimi (derece). Eksi değer = burun yukarıda; yere inerken düzelir.")]
    [SerializeField] private float spawnNosePitch = -5f;

    [Tooltip("Yere değince süspansiyonun çökme hızı (m/sn). Yaylar gövdeyi birkaç küçük salınımla oturtur.")]
    [Min(0f)] [SerializeField] private float spawnLandHeaveKick = 0.5f;

    [Tooltip("Yere değince burnun öne dalma hızı (derece/sn).")]
    [Min(0f)] [SerializeField] private float spawnLandPitchKick = 10f;

    [Tooltip("Yere değince kamera sarsıntı gücü (0-1). 0 = yok.")]
    [Range(0f, 1f)] [SerializeField] private float spawnLandShake = 0.05f;

    [Header("Motor titreşimi (rölanti)")]
    [Tooltip("Rölantide (araç dururken, motor çalışırken) gövdenin mikro titreşim genliği, MİLİMETRE olarak (merkezden uca). 0 = kapalı. Not: oyun kamerasından bakınca ekranda 1 piksel yaklaşık 5-6 mm eder; 0,5 mm piksel altında kalır ve gözle seçilmeyebilir. Hissedilsin istersen 2-4 mm dene.")]
    [Min(0f)] [SerializeField] private float idleVibrationMm = 0.5f;

    [Tooltip("Titreşimin ana frekansı (Hz). Rölanti motoru kabaca 15-25 Hz'lik bir sarsıntı verir. Çok yüksek değerler 30-60 fps'te titreşimi göstermez.")]
    [Range(4f, 30f)] [SerializeField] private float idleVibrationHz = 17f;

    [Tooltip("Araç bu hızın (m/s) altındaysa titreşim tam güçtedir.")]
    [Min(0f)] [SerializeField] private float idleFullBelowSpeed = 0.5f;

    [Tooltip("Araç bu hızın (m/s) üstündeyse titreşim tamamen kesilir. Arada yumuşakça söner; hareket halinde gövdeyi yaylar yönetir.")]
    [Min(0.1f)] [SerializeField] private float idleFadeOutAboveSpeed = 3f;

    [Tooltip("Titreşimin açılma / kapanma hızı (1/sn). Park sonrası motor kapanınca ya da araç hareketlenince titreşim bu hızla söner.")]
    [Min(0.5f)] [SerializeField] private float idleVibrationBlendRate = 6f;

    private float idleWeight;      // 0-1, titreşimin anlık gücü (yumuşatılmış)
    private float idlePhaseA;      // faz sayaçları (0-2π); üç ayrı frekans titreşimi canlı ve tekrarsız yapar
    private float idlePhaseB;
    private float idlePhaseC;
    private Vector3 idleOffset;    // gövde pivotuna eklenen anlık titreşim (m)

    
private const float Gravity = 9.81f;
    private const float TeleportDistanceSqr = 2.25f; // 1,5 m
    private const string PivotName = "BodyPivot";

    private struct Spring
    {
        public float x;
        public float v;

        public void Step(float target, float frequency, float damping, float dt)
        {
            float w = 2f * Mathf.PI * frequency;
            v += (w * w * (target - x) - 2f * damping * w * v) * dt;
            x += v * dt;
        }

        public void Reset() { x = 0f; v = 0f; }
    }

    private Rigidbody rb;
    private CarController car;
    private CarCollisionTracker tracker;
    private Transform pivot;
    private Vector3 pivotRestLocal;

    private Spring roll;
    private Spring pitch;
    private Spring posX;
    private Spring posY;
    private Spring posZ;

    // Süzülmüş ivmeler (aracın yerel ekseninde, m/s²)
    private float accelRight;
    private float accelForward;
    private float accelUp;

    private Vector3 lastVelocity;
    private Vector3 lastPosition;
    private bool hasLast;

    private float downSpeed;           // son zamanlardaki en hızlı iniş (negatif dikey hız), zamanla sıfıra söner
    private float landingGraceUntil;
    private float nextLandTime;

    private readonly Vector3[] wheelLocal = new Vector3[4];
    private int wheelCount;
    private ParticleSystem dust;
    private CameraShake cameraShake;

    private bool spawning;
    private float spawnTime;
    private float spawnY;
    private float spawnPitchOffset;

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        car = GetComponent<CarController>();
    }

    private void OnEnable()
    {
        landingGraceUntil = Time.time + landGraceSeconds;
        hasLast = false;

        tracker = GetComponent<CarCollisionTracker>();
        if (tracker != null) tracker.CollisionCounted += OnCollisionCounted;
    }

    private void OnDisable()
    {
        if (tracker != null) tracker.CollisionCounted -= OnCollisionCounted;
        tracker = null;
    }

    private void Start()
    {
        BuildPivot();
        CacheWheelPoints();
    }

    /// <summary>Tüm yay durumunu ve ivme hafızasını sıfırlar (araç ışınlandığında kendiliğinden çağrılır).</summary>
    public void ResetMotion()
    {
        roll.Reset(); pitch.Reset();
        posX.Reset(); posY.Reset(); posZ.Reset();
        accelRight = accelForward = accelUp = 0f;
        downSpeed = 0f;
        landingGraceUntil = Time.time + landGraceSeconds;
        hasLast = false;
        ApplyPivot();
    }

// ---------------------------------------------------------------- DOĞMA

    /// <summary>
    /// Doğma animasyonunun toplam süresi (sn). LevelManager bu süre boyunca sürüş girişini ve süre sayacını bekletir.
    /// Animasyon kapalıysa (spawnDropHeight = 0) 0 döner.
    /// </summary>
    public float SpawnDuration => spawnDropHeight > 0f ? spawnHoverSeconds + spawnDropSeconds + 0.08f : 0f;

    /// <summary>Doğma animasyonu sürüyor mu?</summary>
    public bool IsSpawning => spawning;

    /// <summary>
    /// Doğma animasyonunu başlatır: gövde havada başlar, kısa bekler, düşer ve yere değince süspansiyon yayları oturtur.
    /// Yalnızca görseldir; Rigidbody, collider ve fizik doğma noktasında sabit kalır. Araç oluşturulur oluşturulmaz çağrılabilir
    /// (gövde pivotu Start'ı beklemeden kurulur, böylece ilk karede araç yerde görünüp zıplamaz).
    /// </summary>
    public void PlaySpawn()
    {
        if (spawnDropHeight <= 0f) return;

        BuildPivot();
        if (wheelCount == 0) CacheWheelPoints();

        roll.Reset(); pitch.Reset();
        posX.Reset(); posY.Reset(); posZ.Reset();

        spawning = true;
        spawnTime = 0f;
        spawnY = spawnDropHeight;
        spawnPitchOffset = spawnNosePitch;
        ApplyPivot();
    }

    private void UpdateSpawn(float dt)
    {
        if (!spawning) return;

        spawnTime += dt;
        if (spawnTime < spawnHoverSeconds)
        {
            spawnY = spawnDropHeight;
            spawnPitchOffset = spawnNosePitch;
            return;
        }

        float k = Mathf.Clamp01((spawnTime - spawnHoverSeconds) / spawnDropSeconds);
        spawnY = spawnDropHeight * (1f - k * k); // yerçekimi gibi: yavaş başlar, hızlanır
        spawnPitchOffset = spawnNosePitch * (1f - k);

        if (k >= 1f)
        {
            spawning = false;
            spawnY = 0f;
            spawnPitchOffset = 0f;
            OnSpawnLanded();
        }
    }

    private void OnSpawnLanded()
    {
        posY.v -= spawnLandHeaveKick;
        pitch.v += spawnLandPitchKick;

        if (spawnLandShake > 0f)
        {
            if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
            if (cameraShake != null) cameraShake.Shake(spawnLandShake, 0.2f);
        }

        if (landDust) EmitLandingDust(0.3f);
        PlayLandingSound(3f);
    }

// ---------------------------------------------------------------- PARK OTURMASI

    /// <summary>
    /// Park tamamlandığında gövdeye "oturma" vuruşu verir: süspansiyon çöker, burun hafifçe dalar; mevcut yay-sönüm sistemi
    /// gövdeyi birkaç küçük salınımla geri yaylandırıp durultur. Fiziğe dokunmaz. strength: 0 = hiç, 1 = varsayılan, 1.5'e kadar.
    /// </summary>
    public void PlaySettle(float strength = 1f)
    {
        if (pivot == null || strength <= 0f) return;
        strength = Mathf.Min(strength, 1.5f);

        pitch.v += settlePitchKick * strength;
        posY.v -= settleHeaveKick * strength;
        roll.v += Random.Range(-1f, 1f) * settleRollKick * strength;
    }


    // ---------------------------------------------------------------- KURULUM

    /// <summary>Gövde mesh'lerini tek bir pivot altında toplar. Dünya pozları değişmez.</summary>
    private void BuildPivot()
    {
        if (pivot != null) return;

        var go = new GameObject(PivotName);
        pivot = go.transform;
        pivot.SetParent(transform, false);
        pivotRestLocal = new Vector3(0f, pivotHeight, 0f);
        pivot.localPosition = pivotRestLocal;
        pivot.localRotation = Quaternion.identity;

        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Transform child = transform.GetChild(i);
            if (child == pivot) continue;
            if (!IsBodyVisual(child)) continue;
            child.SetParent(pivot, true);
        }
    }

    /// <summary>Gövde parçası mı? Mesh'i olmalı; tekerlek, collider ve parçacık sistemi içeren nesneler hariçtir.</summary>
    private static bool IsBodyVisual(Transform t)
    {
        if (t.name == "Wheels") return false;
        if (t.GetComponentInChildren<Collider>(true) != null) return false;
        if (t.GetComponentInChildren<ParticleSystem>(true) != null) return false;
        return t.GetComponentInChildren<MeshRenderer>(true) != null || t.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
    }

    private void CacheWheelPoints()
    {
        string[] ids = { "FL", "FR", "RL", "RR" };
        wheelCount = 0;
        for (int i = 0; i < ids.Length; i++)
        {
            Transform w = transform.Find("Wheels/Wheel_" + ids[i]);
            if (w == null) continue;
            Vector3 local = transform.InverseTransformPoint(w.position);
            local.y = 0.05f; // yere değdikleri nokta (kök tabanı)
            wheelLocal[wheelCount++] = local;
        }
    }

    // ---------------------------------------------------------------- FİZİK ADIMI (İVME OKUMA, İNİŞ ALGILAMA)

    private void FixedUpdate()
    {
        if (rb == null) return;
        float dt = Time.fixedDeltaTime;
        if (dt <= 0f) return;

        Vector3 position = rb.position;
        Vector3 velocity = rb.linearVelocity;

        // İlk adım ya da ışınlanma (devam et, yeniden doğma): hafızayı sıfırla.
        if (!hasLast || (position - lastPosition).sqrMagnitude > TeleportDistanceSqr)
        {
            roll.Reset(); pitch.Reset();
            posX.Reset(); posY.Reset(); posZ.Reset();
            accelRight = accelForward = accelUp = 0f;
            downSpeed = 0f;
            if (hasLast) landingGraceUntil = Time.time + landGraceSeconds;
            lastPosition = position;
            lastVelocity = velocity;
            hasLast = true;
            return;
        }

        Vector3 worldAccel = (velocity - lastVelocity) / dt;
        lastPosition = position;
        lastVelocity = velocity;

        Quaternion rot = rb.rotation;
        float limit = maxAccelG * Gravity;
        float aRight = Mathf.Clamp(Vector3.Dot(worldAccel, rot * Vector3.right), -limit, limit);
        float aForward = Mathf.Clamp(Vector3.Dot(worldAccel, rot * Vector3.forward), -limit, limit);
        float aUp = Mathf.Clamp(worldAccel.y, -Gravity, 2f * Gravity);

        float k = 1f - Mathf.Exp(-dt / accelSmoothing);
        accelRight = Mathf.Lerp(accelRight, aRight, k);
        accelForward = Mathf.Lerp(accelForward, aForward, k);
        accelUp = Mathf.Lerp(accelUp, aUp, k);

        DetectLanding(velocity.y, dt);
    }

    private void DetectLanding(float verticalSpeed, float dt)
    {
        // En hızlı yakın zamanlı iniş hızı; her adımda biraz unutulur.
        downSpeed = Mathf.Min(verticalSpeed, Mathf.MoveTowards(downSpeed, 0f, downSpeedRelax * dt));

        if (Time.time < landingGraceUntil)
        {
            downSpeed = 0f;
            return;
        }

        bool grounded = car != null && car.GroundedWheelCount >= 2;
        if (!grounded) return;
        if (Time.time < nextLandTime) return;
        if (downSpeed > -landMinSpeed) return;
        if (verticalSpeed - downSpeed < landRecoverSpeed) return;

        float impact = -downSpeed;
        downSpeed = 0f;
        nextLandTime = Time.time + 0.4f;
        OnLanded(impact);
    }

    // ---------------------------------------------------------------- GÖRSEL GÜNCELLEME

    private void Update()
    {
        if (pivot == null) return;

        float frameDt = Mathf.Min(Time.deltaTime, 0.05f);
        if (frameDt <= 0f) return;

        float rollTarget = Mathf.Clamp(accelRight / Gravity * rollPerG, -maxRoll, maxRoll);

        // ivmeForward < 0 (yavaşlama): burun öne diner (Unity'de +X dönüşü burnu aşağı indirir). > 0 (hızlanma): burun kalkar.
        float pitchG = accelForward / Gravity;
        float pitchTarget = pitchG < 0f ? -pitchG * pitchBrakePerG : -pitchG * pitchAccelPerG;
        pitchTarget = Mathf.Clamp(pitchTarget, -maxPitch, maxPitch);

        // Yukarı ivme gövdeyi aşağı bastırır, serbest düşüşte gövde süspansiyonda hafifçe yükselir.
        float heaveTarget = Mathf.Clamp(-accelUp * heavePerAccel, -maxDrop, maxRise);

        // Küçük alt adımlar: yay kararlı kalsın.
        int steps = Mathf.Max(1, Mathf.CeilToInt(frameDt / 0.008f));
        float h = frameDt / steps;
        for (int i = 0; i < steps; i++)
        {
            roll.Step(rollTarget, rollFrequency, rollDamping, h);
            pitch.Step(pitchTarget, pitchFrequency, pitchDamping, h);
            posY.Step(heaveTarget, heaveFrequency, heaveDamping, h);
            posX.Step(0f, heaveFrequency, heaveDamping, h);
            posZ.Step(0f, heaveFrequency, heaveDamping, h);
        }

        // Sınırlar: gövde zemine / tekerlek kuyusuna gömülmesin.
        if (posY.x < -maxDrop) { posY.x = -maxDrop; if (posY.v < 0f) posY.v = 0f; }
        if (posY.x > maxRise) { posY.x = maxRise; if (posY.v > 0f) posY.v = 0f; }

        UpdateIdleVibration(frameDt);
        UpdateSpawn(frameDt);
        ApplyPivot();
    }

private void ApplyPivot()
    {
        if (pivot == null) return;
        pivot.localPosition = pivotRestLocal + new Vector3(posX.x, posY.x + spawnY, posZ.x) + idleOffset;
        pivot.localRotation = Quaternion.Euler(pitch.x + spawnPitchOffset, 0f, roll.x);
    }

    // ---------------------------------------------------------------- MOTOR TİTREŞİMİ

    /// <summary>
    /// Rölantide gövdeye çok hafif, sürekli bir mikro titreşim verir. Yalnızca görseldir (yay sisteminden ayrı, pivota eklenen küçük ofset).
    /// Motor çalışıyorken (seviye oynanıyor) ve araç yavaşken var, hareketlenince ya da motor kapanınca (park, başarısızlık) söner.
    /// Üç farklı frekansta sinüs, her eksende farklı karışır: ritim tek düze sallanma gibi değil, motor titreşimi gibi hisseder.
    /// Dikey eksen baskındır. Duraklatılınca (kare süresi 0) ilerlemez.
    /// </summary>
    private void UpdateIdleVibration(float dt)
    {
        if (idleVibrationMm <= 0f)
        {
            idleWeight = 0f;
            idleOffset = Vector3.zero;
            return;
        }

        // Motor çalışıyor mu? Seviye oynanırken evet; park ya da başarısızlıktan sonra motor kapanır (CarEngineAudio ile aynı kural).
        LevelManager manager = LevelManager.Current;
        bool engineOn = (manager == null || manager.State == LevelState.Playing) && !spawning;

        float speed = rb != null ? rb.linearVelocity.magnitude : 0f;
        float idle = 0f;
        if (engineOn)
            idle = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(idleFullBelowSpeed, Mathf.Max(idleFullBelowSpeed + 0.1f, idleFadeOutAboveSpeed), speed));

        idleWeight = Mathf.MoveTowards(idleWeight, idle, idleVibrationBlendRate * dt);
        if (idleWeight <= 0f)
        {
            idleOffset = Vector3.zero;
            return;
        }

        const float TwoPi = Mathf.PI * 2f;
        float w = TwoPi * idleVibrationHz;
        idlePhaseA = Mathf.Repeat(idlePhaseA + dt * w, TwoPi);
        idlePhaseB = Mathf.Repeat(idlePhaseB + dt * w * 1.37f, TwoPi);
        idlePhaseC = Mathf.Repeat(idlePhaseC + dt * w * 0.61f, TwoPi);

        float a = Mathf.Sin(idlePhaseA);
        float b = Mathf.Sin(idlePhaseB + 1.1f);
        float c = Mathf.Sin(idlePhaseC + 2.3f);

        float amplitude = idleVibrationMm * 0.001f * idleWeight;
        idleOffset = new Vector3(b * 0.45f, a * (0.85f + 0.15f * c), c * 0.35f) * amplitude;
    }

    // ---------------------------------------------------------------- ÇARPMA

    private void OnCollisionCounted(CarCollisionInfo info)
    {
        float s = Mathf.Clamp(info.impactSpeed / collisionFullSpeed, 0.3f, 1.4f);

        // Normal, çarpılan yüzeyden araca doğrudur (aracın itildiği yön). Aracın yerelinde: x = sağ, z = ileri.
        Vector3 n = transform.InverseTransformDirection(info.normal);
        n.y = 0f;
        if (n.sqrMagnitude > 0.0001f) n.Normalize();

        // Gövde ataleti yüzünden itilme yönünün tersine geride kalır: öne çarpınca burun dalar, sağdan çarpınca sağa yatar.
        pitch.v += -n.z * collisionAngleKick * s;
        roll.v += n.x * collisionAngleKick * s;

        posX.v += -n.x * collisionShove * s;
        posZ.v += -n.z * collisionShove * s;
        posY.v -= collisionHop * s;
    }

    // ---------------------------------------------------------------- İNİŞ

    private void OnLanded(float impact)
    {
        float t = Mathf.InverseLerp(landMinSpeed, landFullSpeed, impact);

        // Süspansiyon çöker, burun hafifçe dalar; yaylar geri toparlar.
        posY.v -= Mathf.Min(impact * landHeaveKick, 1.1f);
        pitch.v += impact * landPitchKick;

        // Kamera vuruşu.
        if (landCameraShake.y > 0f)
        {
            if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
            if (cameraShake != null) cameraShake.Shake(Mathf.Lerp(landCameraShake.x, landCameraShake.y, t), 0.28f);
        }

        if (landDust) EmitLandingDust(t);
        PlayLandingSound(impact);
    }

    private void EmitLandingDust(float t)
    {
        if (!EnsureDust()) return;

        int perWheel = Mathf.RoundToInt(Mathf.Lerp(2f, 5f, t));
        float power = 0.6f + t;
        var emit = new ParticleSystem.EmitParams();

        for (int w = 0; w < wheelCount; w++)
        {
            Vector3 point = transform.TransformPoint(wheelLocal[w]);
            Vector3 outward = transform.TransformDirection(new Vector3(wheelLocal[w].x, 0f, wheelLocal[w].z * 0.35f));
            outward.y = 0f;
            outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : transform.right;

            for (int i = 0; i < perWheel; i++)
            {
                emit.position = point + Random.insideUnitSphere * 0.08f;
                emit.velocity = outward * Random.Range(0.8f, 1.8f) * power + Vector3.up * Random.Range(0.3f, 0.7f) + Random.insideUnitSphere * 0.25f;
                emit.startLifetime = Random.Range(0.5f, 0.9f);
                emit.startSize = Random.Range(0.35f, 0.6f);
                emit.rotation = Random.Range(0f, 360f);
                dust.Emit(emit, 1);
            }
        }
    }

    private bool EnsureDust()
    {
        if (dust != null) return true;

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SmokeMaterial == null) return false;

        dust = ParticleFactory.Create("LandingDust", transform, Vector3.zero, lib.SmokeMaterial);

        var main = dust.main;
        main.maxParticles = 60;
        main.startLifetime = 0.7f;
        main.startSpeed = 0f;
        main.startSize = 0.5f;
        main.gravityModifier = -0.02f;
        main.startColor = new Color(0.82f, 0.8f, 0.76f, 1f);

        var emission = dust.emission;
        emission.enabled = false; // Yalnızca elle Emit.

        var color = dust.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(0.5f, 0.1f));

        var size = dust.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));

        var rot = dust.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        dust.Play();
        return true;
    }

    private void PlayLandingSound(float impact)
    {
        if (landSoundVolume <= 0f) return;

        SfxLibrary lib = GameSfx.Library;
        if (lib == null) return;

        CollisionSoundSet set = lib.GetImpactSet(CollisionSurface.Default);
        if (set == null) return;

        CollisionSeverity severity = impact >= landFullSpeed * 0.75f ? CollisionSeverity.Medium : CollisionSeverity.Light;
        AudioClip[] clips = set.GetClips(severity, out CollisionSeverity used);
        if (clips == null || clips.Length == 0) return;

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip == null) return;

        // Çarpmadan farkı: daha alçak (tok) ve daha kısık, iniş şiddetiyle büyür.
        float volume = Mathf.Clamp01(lib.GetImpactVolume(used) * landSoundVolume * Mathf.Lerp(0.5f, 1f, Mathf.InverseLerp(landMinSpeed, landFullSpeed, impact)));
        float pitch = Random.Range(0.68f, 0.8f);
        AudioManager.PlaySfx(clip, volume, pitch);
    }
}
