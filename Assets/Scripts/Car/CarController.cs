using UnityEngine;

/// <summary>
/// Arcade-gerçekçi, kararlılık öncelikli araç fiziği (WheelCollider KULLANMAZ).
///
/// Model:
///  - Her tekerlekte raycast tabanlı yay + damper süspansiyon (yük dağılımı kütle merkezine göre hesaplanır).
///  - Lastik kuvvetleri "hız eşleme" yöntemiyle hesaplanır: yanal kayma her adımda tamamen yok edilmeye çalışılır,
///    sonuç μ × tekerlek yükü ile sınırlanır (sürtünme çemberi). Bu, düşük hızda titreşimsiz ve tam geometrik
///    dönüş (R = aks mesafesi / tan(açı)) verir; limit aşılınca araç doğal olarak kayar.
///  - Ackermann direksiyon, hıza bağlı direksiyon sınırı (araç savrulmasın diye).
///  - Gaz/fren/geri vites tek eksende: ileri giderken S = fren, durunca S = geri.
///  - Durma kilidi: giriş yokken ve çok yavaşken araç tamamen durur (sürünme/titreme yok).
/// Görsel tekerlekler (Wheels/Wheel_XX/Mesh) Update'te süspansiyona, direksiyona ve yuvarlanmaya göre güncellenir.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [Header("Veri")]
    [SerializeField] private CarData carData;

    [Header("Süspansiyon")]
    [Tooltip("Toplam süspansiyon yolu (m). Dinlenme konumu yolun ortasıdır.")]
    [Range(0.05f, 0.4f)] [SerializeField] private float suspensionTravel = 0.15f;

    [Tooltip("Sönümleme oranı. 1 = kritik sönümleme. 0.6-0.7 hızlı oturur, hafif yaylanır.")]
    [Range(0.2f, 1.2f)] [SerializeField] private float dampingRatio = 0.65f;

    [Tooltip("Zemin sayılan katmanlar. Trigger collider'lar her zaman yok sayılır.")]
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Lastik")]
    [Tooltip("Tutuş katsayısı (μ). Yanal ve boyuna kuvvetin bileşkesi μ × tekerlek yükünü aşamaz.")]
    [Range(0.3f, 2f)] [SerializeField] private float tireGrip = 1.0f;

    // Zemin tutuşu çarpanı (D4: buz). 1 = normal zemin. IceZone ayarlar; geçiş yumuşatılır, böylece sınırda sıçrama olmaz.
    private const float SurfaceGripBlendRate = 5f;   // 1/sn: normal <-> buz geçişi ~0,15 sn
    private float surfaceGripTarget = 1f;
    private float surfaceGrip = 1f;

    [Tooltip("Yanal kaymayı yok etme gücü. 1 = bir adımda tamamen. Düşürmek aracı daha 'kaygan' yapar.")]
    [Range(0.1f, 1f)] [SerializeField] private float lateralGripGain = 1.0f;

    [Tooltip("Lastik kuvvetlerinin uygulandığı yükseklik. 0 = kütle merkezi yüksekliği (yatma/devrilme yok), 1 = zemin (gerçekçi ama devrilmeye yatkın).")]
    [Range(0f, 1f)] [SerializeField] private float rollTorqueFactor = 0.15f;

    [Header("Direksiyon")]
    [Tooltip("Direksiyon tam kilide dönme hızı (tam kilit / saniye).")]
    [SerializeField] private float steerSpeed = 3f;

    [Tooltip("Direksiyonun merkeze dönme / ters yöne çevirme hızı (tam kilit / saniye).")]
    [SerializeField] private float steerReturnSpeed = 5f;

    [Tooltip("Hıza bağlı direksiyon sınırı: yanal ivme en fazla bu oranda μ·g olacak şekilde açı kısılır. Aracın savrulmasını önler.")]
    [Range(0.3f, 1f)] [SerializeField] private float maxLateralAccelFraction = 0.8f;
    [Tooltip("Hıza bağlı direksiyon sınırını gevşetir (1 = eski sınır). Büyük değer = yüksek hızda da daha fazla dönüş açısı.")]
    [Range(1f, 2.5f)] [SerializeField] private float steerLimitBoost = 1.4f;


    [Header("Gaz / Fren / Geri vites")]
    [Tooltip("Geri vites azami hızı = azami ileri hız × bu oran.")]
    [Range(0.1f, 1f)] [SerializeField] private float reverseSpeedRatio = 0.4f;

    [Tooltip("Geri vites ivmesi = ileri ivme × bu oran.")]
    [Range(0.1f, 1f)] [SerializeField] private float reverseAccelRatio = 0.8f;

    [Tooltip("Bu hızın (m/s) üzerinde ters yöne basmak fren sayılır; altında vites değiştirir.")]
    [SerializeField] private float directionSwitchSpeed = 0.5f;

    [Tooltip("Gaz bırakıldığında kendiliğinden yavaşlama (m/s²).")]
    [SerializeField] private float rollingResistance = 1.2f;

    [Tooltip("Giriş yokken bu hızın (m/s) altında araç tamamen sabitlenir.")]
    [SerializeField] private float holdSpeedThreshold = 0.3f;

    [Tooltip("Gaz pedalının dolma/boşalma hızı (1/s).")]
    [SerializeField] private float throttleRate = 6f;

    [Tooltip("Fren pedalının dolma/boşalma hızı (1/s).")]
    [SerializeField] private float brakeRate = 10f;

    [Header("El freni")]
    [Tooltip("El freni basılıyken arka tekerlek tutuşu bu oranla çarpılır (kayma için).")]
    [Range(0.1f, 1f)] [SerializeField] private float handbrakeGripMultiplier = 0.45f;

    [Tooltip("El freni yavaşlaması = fren yavaşlaması × bu oran (arka tekerlekler üzerinden).")]
    [Range(0.1f, 2f)] [SerializeField] private float handbrakeBrakeFactor = 0.8f;

    private const float InputDeadzone = 0.05f;
    private const float StoppedLinearSpeed = 0.08f;
    private const float StoppedAngularSpeed = 0.08f;
    private const float BumpStopStiffness = 6f;

    private sealed class Wheel
    {
        public Transform pivot;
        public Transform mesh;
        public bool isFront;
        public Vector3 localRest;        // aracın yerelinde tekerlek merkezi (fizik)
        public Vector3 pivotRestLocal;   // pivot.localPosition (görsel)
        public float radius;
        public float loadShare;          // toplam kütlenin bu tekerleğe düşen payı (toplam = 1)
        public float spring;
        public float damper;
        public bool grounded;
        public float compression;
        public float visualCompression;
        public float rollSpeed;
        public float spin;
        public float steerAngle;
    }

    private Rigidbody rb;
    private readonly Wheel[] wheels = new Wheel[4]; // FL, FR, RL, RR
    private readonly RaycastHit[] hitBuffer = new RaycastHit[8];
    private bool ready;

    private float wheelbase;
    private float track;
    private float frontFraction;

    // Girişler
    private float throttleInput;
    private float steerInput;
    private bool handbrakeInput;
    private bool steerPreSmoothed;

    // Durum
    private float driveSmoothed;   // -1..1
    private float brakeSmoothed;   // 0..1
    private float steerSmoothed;   // -1..1
    private float bicycleSteerAngle;
    private float forwardSpeed;
    private float planarSpeed;
    private int groundedCount;

    public CarData Data => carData;
    public float ForwardSpeed => forwardSpeed;

    /// <summary>Şu anki etkin zemin tutuş çarpanı (1 = normal, küçük = kaygan).</summary>
    public float SurfaceGrip => surfaceGrip;

    /// <summary>Zemin tutuşunu çarpanla düşürür (0,1-1). Zemin bölgesi aracı terk edince ClearSurfaceGrip çağrılmalı.</summary>
    public void SetSurfaceGrip(float multiplier) { surfaceGripTarget = Mathf.Clamp(multiplier, 0.1f, 1f); }

    /// <summary>Zemin tutuşunu normale döndürür.</summary>
    public void ClearSurfaceGrip() { surfaceGripTarget = 1f; }
    public float SpeedKmh => planarSpeed * 3.6f;
    public float SteerAngle => bicycleSteerAngle;
    public bool IsGrounded => groundedCount > 0;
    public int GroundedWheelCount => groundedCount;
    public bool IsReversing => forwardSpeed < -0.3f;
    public bool HandbrakeActive => handbrakeInput;
    public bool IsBraking => brakeSmoothed > 0.05f || handbrakeInput;

    /// <summary>Uygulanan gaz miktarı, 0-1 (ileri ya da geri fark etmez). Motor sesi gibi geri bildirimler kullanır.</summary>
    public float DriveAmount => Mathf.Abs(driveSmoothed);
    public float Wheelbase => wheelbase;
    public float TrackWidth => track;

    /// <summary>Araç durmuş sayılır mı? (park tamamlama kontrolü için)</summary>
    public bool IsStopped
    {
        get
        {
            if (rb == null) return true;
            return rb.linearVelocity.magnitude < StoppedLinearSpeed && rb.angularVelocity.magnitude < StoppedAngularSpeed;
        }
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (carData == null)
        {
            Debug.LogError("CarController: CarData atanmamış.", this);
            enabled = false;
            return;
        }
        ready = BuildWheels();
        if (!ready) { enabled = false; return; }
        ApplyCarData();
    }

    /// <summary>Spawn sırasında farklı bir CarData ile yeniden yapılandırır.</summary>
    public void Initialize(CarData data)
    {
        carData = data;
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (!ready) ready = BuildWheels();
        if (ready) { ApplyCarData(); enabled = true; }
    }

    /// <summary>
    /// Gaz: -1..1 (+ ileri, - geri/fren), direksiyon: -1..1 (+ sağ), el freni.
    /// steerPreSmoothed = true ise direksiyon girdi katmanında (SteeringFilter) zaten yumuşatılmıştır; burada tekrar yumuşatılmaz (çift gecikme olmaz).
    /// </summary>
    public void SetInput(float throttle, float steer, bool handbrake, bool steerPreSmoothed = false)
    {
        throttleInput = Mathf.Clamp(throttle, -1f, 1f);
        steerInput = Mathf.Clamp(steer, -1f, 1f);
        handbrakeInput = handbrake;
        this.steerPreSmoothed = steerPreSmoothed;
    }

    /// <summary>Hız ve yumuşatma durumunu sıfırlar (seviye yeniden başlatma için).</summary>
    public void ResetState()
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        throttleInput = steerInput = 0f;
        handbrakeInput = false;
        steerPreSmoothed = false;
        surfaceGrip = surfaceGripTarget = 1f;
        driveSmoothed = brakeSmoothed = steerSmoothed = bicycleSteerAngle = 0f;
        if (!ready) return;
        foreach (var w in wheels) { w.rollSpeed = 0f; w.steerAngle = 0f; }
    }

    private void ApplyCarData()
    {
        rb.mass = carData.Mass;
        RecalculateSuspension();
    }

    private bool BuildWheels()
    {
        string[] ids = { "FL", "FR", "RL", "RR" };
        for (int i = 0; i < 4; i++)
        {
            var pivot = transform.Find("Wheels/Wheel_" + ids[i]);
            if (pivot == null)
            {
                Debug.LogError("CarController: 'Wheels/Wheel_" + ids[i] + "' bulunamadı.", this);
                return false;
            }
            var mesh = pivot.Find("Mesh");
            var w = new Wheel
            {
                pivot = pivot,
                mesh = mesh,
                isFront = i < 2,
                pivotRestLocal = pivot.localPosition,
                localRest = transform.InverseTransformPoint(pivot.position),
                radius = 0.3f
            };
            if (mesh != null)
            {
                var mf = mesh.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    w.radius = mf.sharedMesh.bounds.size.y * 0.5f * Mathf.Abs(mesh.lossyScale.y);
            }
            w.compression = w.visualCompression = suspensionTravel * 0.5f;
            wheels[i] = w;
        }

        float frontZ = (wheels[0].localRest.z + wheels[1].localRest.z) * 0.5f;
        float rearZ = (wheels[2].localRest.z + wheels[3].localRest.z) * 0.5f;
        wheelbase = Mathf.Max(0.5f, frontZ - rearZ);
        track = Mathf.Max(0.3f, Mathf.Abs(wheels[1].localRest.x - wheels[0].localRest.x));

        // Yük dağılımı: kütle merkezi hangi aksa yakınsa o aks daha az yük taşır.
        float comZ = rb.centerOfMass.z;
        frontFraction = Mathf.Clamp((comZ - rearZ) / wheelbase, 0.2f, 0.8f);
        for (int i = 0; i < 4; i++)
            wheels[i].loadShare = (wheels[i].isFront ? frontFraction : 1f - frontFraction) * 0.5f;
        return true;
    }

    private void RecalculateSuspension()
    {
        float h = suspensionTravel * 0.5f;
        float g = Physics.gravity.magnitude;
        foreach (var w in wheels)
        {
            float m = w.loadShare * rb.mass;
            w.spring = m * g / h;                                   // dinlenmede sıkışma = yolun yarısı
            w.damper = 2f * dampingRatio * Mathf.Sqrt(w.spring * m);
        }
    }

    // ------------------------------------------------------------------ FİZİK

    private void FixedUpdate()
    {
        if (!ready) return;

        float dt = Time.fixedDeltaTime;
        surfaceGrip = Mathf.MoveTowards(surfaceGrip, surfaceGripTarget, SurfaceGripBlendRate * dt);
        Vector3 up = transform.up;
        Vector3 vel = rb.linearVelocity;
        forwardSpeed = Vector3.Dot(vel, transform.forward);
        planarSpeed = Vector3.ProjectOnPlane(vel, up).magnitude;

        ResolvePedals(dt);
        UpdateSteering(dt);

        float mass = rb.mass;
        float maxSpeed = carData.MaxSpeedMs;
        float driveForceTotal = 0f;
        if (driveSmoothed > 0f)
        {
            float lim = 1f - Sq(Mathf.Max(0f, forwardSpeed) / maxSpeed);
            driveForceTotal = mass * carData.Acceleration * driveSmoothed * Mathf.Clamp01(lim);
        }
        else if (driveSmoothed < 0f)
        {
            float maxRev = maxSpeed * reverseSpeedRatio;
            float lim = 1f - Sq(Mathf.Max(0f, -forwardSpeed) / maxRev);
            driveForceTotal = mass * carData.Acceleration * reverseAccelRatio * driveSmoothed * Mathf.Clamp01(lim);
        }

        bool noPedal = Mathf.Abs(driveSmoothed) < 0.02f && brakeSmoothed < 0.02f;
        bool holding = noPedal && Mathf.Abs(forwardSpeed) < holdSpeedThreshold;

        groundedCount = 0;
        for (int i = 0; i < 4; i++)
        {
            SimulateWheel(wheels[i], dt, up, mass, driveForceTotal, noPedal, holding);
            if (wheels[i].grounded) groundedCount++;
        }
    }

    private void ResolvePedals(float dt)
    {
        float wantDrive = 0f;
        float wantBrake = 0f;
        if (throttleInput > InputDeadzone)
        {
            if (forwardSpeed < -directionSwitchSpeed) wantBrake = throttleInput;
            else wantDrive = throttleInput;
        }
        else if (throttleInput < -InputDeadzone)
        {
            if (forwardSpeed > directionSwitchSpeed) wantBrake = -throttleInput;
            else wantDrive = throttleInput;
        }
        driveSmoothed = Mathf.MoveTowards(driveSmoothed, wantDrive, throttleRate * dt);
        brakeSmoothed = Mathf.MoveTowards(brakeSmoothed, wantBrake, brakeRate * dt);
    }

    private void UpdateSteering(float dt)
    {
        if (steerPreSmoothed)
        {
            steerSmoothed = steerInput;
        }
        else
        {
            float rate = steerSpeed;
            if (Mathf.Abs(steerInput) < InputDeadzone) rate = steerReturnSpeed;
            else if (steerSmoothed * steerInput < 0f) rate = steerReturnSpeed;
            steerSmoothed = Mathf.MoveTowards(steerSmoothed, steerInput, rate * dt);
        }

        // Hıza bağlı sınır: v²/R = a_lat,max  =>  δ = atan(L · a_lat / v²)
        float maxLatAccel = tireGrip * surfaceGrip * Physics.gravity.magnitude * maxLateralAccelFraction * steerLimitBoost;
        float limitDeg = Mathf.Atan(wheelbase * maxLatAccel / Mathf.Max(planarSpeed * planarSpeed, 0.01f)) * Mathf.Rad2Deg;
        float maxAngle = Mathf.Min(carData.MaxSteerAngle, limitDeg);
        bicycleSteerAngle = steerSmoothed * maxAngle;

        // Ackermann: iç tekerlek daha fazla döner.
        float absRad = Mathf.Abs(bicycleSteerAngle) * Mathf.Deg2Rad;
        float fl = 0f, fr = 0f;
        if (absRad > 1e-4f)
        {
            float radius = wheelbase / Mathf.Tan(absRad);
            float half = track * 0.5f;
            float inner = Mathf.Atan(wheelbase / Mathf.Max(radius - half, 0.05f)) * Mathf.Rad2Deg;
            float outer = Mathf.Atan(wheelbase / (radius + half)) * Mathf.Rad2Deg;
            if (bicycleSteerAngle > 0f) { fl = outer; fr = inner; }
            else { fl = -inner; fr = -outer; }
        }
        wheels[0].steerAngle = fl;
        wheels[1].steerAngle = fr;
        wheels[2].steerAngle = 0f;
        wheels[3].steerAngle = 0f;
    }

    private void SimulateWheel(Wheel w, float dt, Vector3 up, float mass, float driveForceTotal, bool noPedal, bool holding)
    {
        float travel = suspensionTravel;
        float half = travel * 0.5f;
        float rayLength = travel + w.radius;
        Vector3 origin = transform.TransformPoint(w.localRest + Vector3.up * half);

        // En yakın "kendi dışı" zemin çarpışması
        int count = Physics.RaycastNonAlloc(origin, -up, hitBuffer, rayLength, groundMask, QueryTriggerInteraction.Ignore);
        int best = -1;
        float bestDist = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            var col = hitBuffer[i].collider;
            if (col == null || col.attachedRigidbody == rb) continue;
            if (hitBuffer[i].distance < bestDist) { bestDist = hitBuffer[i].distance; best = i; }
        }

        if (best < 0)
        {
            w.grounded = false;
            w.compression = 0f;
            w.rollSpeed *= 0.995f;
            return;
        }

        RaycastHit hit = hitBuffer[best];
        w.grounded = true;

        // --- Süspansiyon ---
        float rawCompression = rayLength - hit.distance;
        float c = Mathf.Clamp(rawCompression, 0f, travel);
        w.compression = c;

        Vector3 contact = hit.point;
        Vector3 pointVel = rb.GetPointVelocity(contact);
        float vUp = Vector3.Dot(pointVel, up);
        float load = w.spring * c - w.damper * vUp;
        if (rawCompression > travel) load += w.spring * BumpStopStiffness * (rawCompression - travel);
        if (load < 0f) load = 0f;

        // Kuvvetin uygulanacağı nokta: gövde yatmasını azaltmak için kütle merkezi yüksekliğine yaklaştırılır.
        Vector3 com = rb.worldCenterOfMass;
        float dy = Vector3.Dot(com - contact, up);
        Vector3 tirePoint = contact + up * (dy * (1f - rollTorqueFactor));

        rb.AddForceAtPosition(up * load, contact);

        // --- Lastik ---
        Vector3 heading = transform.forward;
        if (w.isFront && Mathf.Abs(w.steerAngle) > 1e-3f)
            heading = Quaternion.AngleAxis(w.steerAngle, up) * heading;
        Vector3 fwd = Vector3.ProjectOnPlane(heading, hit.normal).normalized;
        Vector3 right = Vector3.Cross(hit.normal, fwd);

        float vLong = Vector3.Dot(pointVel, fwd);
        float vLat = Vector3.Dot(pointVel, right);
        w.rollSpeed = vLong;

        float mw = w.loadShare * mass;
        bool rear = !w.isFront;
        bool handbrakeOnThisWheel = handbrakeInput && rear;

        // Boyuna kuvvet
        float fLong = driveForceTotal * w.loadShare;

        float resist = 0f;
        resist += brakeSmoothed * carData.BrakeDeceleration * mw;
        if (handbrakeOnThisWheel) resist += carData.BrakeDeceleration * handbrakeBrakeFactor * mw;
        if (Mathf.Abs(driveSmoothed) < 0.05f) resist += rollingResistance * mw;
        if (holding) resist = float.MaxValue;

        float resistLimit = Mathf.Abs(vLong) * mw / dt;   // hızı sıfırı geçecek şekilde ters çevirme
        resist = Mathf.Min(resist, resistLimit);
        if (Mathf.Abs(vLong) > 1e-4f) fLong -= Mathf.Sign(vLong) * resist;

        // Yanal kuvvet: kaymayı yok et
        float fLat = -mw * vLat / dt * lateralGripGain;

        // Sürtünme çemberi
        float mu = tireGrip * surfaceGrip * (handbrakeOnThisWheel ? handbrakeGripMultiplier : 1f);
        float fMax = mu * load;
        float mag = Mathf.Sqrt(fLong * fLong + fLat * fLat);
        if (mag > fMax && mag > 1e-4f)
        {
            float s = fMax / mag;
            fLong *= s;
            fLat *= s;
        }

        rb.AddForceAtPosition(fwd * fLong + right * fLat, tirePoint);

        if (handbrakeOnThisWheel) w.rollSpeed = 0f; // kilitli tekerlek (görsel)
    }

    // ------------------------------------------------------------------ GÖRSEL

    private void Update()
    {
        if (!ready) return;
        float dt = Time.deltaTime;
        float half = suspensionTravel * 0.5f;
        float k = 1f - Mathf.Exp(-30f * dt);

        foreach (var w in wheels)
        {
            w.visualCompression = Mathf.Lerp(w.visualCompression, w.compression, k);
            w.pivot.localPosition = w.pivotRestLocal + Vector3.up * (w.visualCompression - half);
            w.pivot.localRotation = Quaternion.Euler(0f, w.isFront ? w.steerAngle : 0f, 0f);

            if (w.mesh != null)
            {
                w.spin = Mathf.Repeat(w.spin + w.rollSpeed / w.radius * Mathf.Rad2Deg * dt, 360f);
                w.mesh.localRotation = Quaternion.Euler(w.spin, 0f, 0f);
            }
        }
    }

    private static float Sq(float x) => x * x;
}
