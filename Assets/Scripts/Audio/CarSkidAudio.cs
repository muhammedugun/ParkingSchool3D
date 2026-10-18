using UnityEngine;

/// <summary>
/// Oyuncu aracının el freni ve lastik sesleri (Yapılacaklar 7.3).
///
/// Ne yapar:
///  - El freni (Space) çekilince tık sesi çalar. Seviye bittikten sonra oyunun kendi koyduğu el freni
///    (araç yerinde kalsın diye) ses çıkarmaz.
///  - Lastik sesi tek bir AudioSource ile sürekli çalınır; şiddeti (0-1) üç kaynaktan gelir ve en güçlüsü geçerlidir:
///      1) Yanal kayma: aracın yan yönündeki hızı (savrulma, dar dönüşte lastiğin kayması).
///      2) El freni ile giderken arka tekerleklerin kilitlenmesi.
///      3) Sert frenleme: hızlıyken fren yapınca, hız düştükçe sönen kısa bir ciyaklama.
///    Ses seviyesi ve pitch bu şiddete göre değişir; şiddet yumuşatılır, böylece ses aniden başlayıp kesilmez.
///    Sürekli kaymada uzun klip, sert frenlemede kısa klip kullanılır.
///  - Oyun duraklatılınca ya da seviye bitince susar.
///
/// Klipler <see cref="SfxLibrary"/> içindedir. Efekt kanalı kapalıyken ses çıkmaz (her karede kanal çarpanı uygulanır).
/// Araç prefab'larında CarController ile aynı nesnede durur.
///
/// Değerler aracın hız aralığına (yaklaşık 10 m/s ≈ 36 km/h) göre ayarlıdır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarController))]
public class CarSkidAudio : MonoBehaviour
{
    [Header("Yanal kayma")]
    [Tooltip("Aracın yan yönündeki hız (m/s) bunu geçince lastik sesi başlar.")]
    [Min(0f)] [SerializeField] private float slipStartSpeed = 1.2f;

    [Tooltip("Yan hız bu değere ulaşınca lastik sesi tam şiddette olur (m/s).")]
    [Min(0.1f)] [SerializeField] private float slipFullSpeed = 4f;

    [Tooltip("Araç bu hızın (m/s) altındayken kayma sesi çıkmaz. Yerinde dönerken ses olmasın.")]
    [Min(0f)] [SerializeField] private float minSkidSpeed = 2f;

    [Header("El freni")]
    [Tooltip("El freniyle lastik sesinin başladığı hız (m/s).")]
    [Min(0f)] [SerializeField] private float handbrakeSkidMinSpeed = 2f;

    [Tooltip("El freniyle lastik sesinin tam şiddete ulaştığı hız (m/s).")]
    [Min(0.1f)] [SerializeField] private float handbrakeSkidFullSpeed = 7f;

    [Tooltip("El freniyle kilitlenmede lastik sesinin en yüksek şiddeti (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float handbrakeSkidStrength = 0.9f;

    [Header("Sert fren")]
    [Tooltip("Bu hızın (m/s) üstündeyken frene basmak lastik sesi çıkarır.")]
    [Min(0f)] [SerializeField] private float hardBrakeMinSpeed = 4f;

    [Tooltip("Sert frenlemede sesin tam şiddete ulaştığı hız (m/s).")]
    [Min(0.1f)] [SerializeField] private float hardBrakeFullSpeed = 10f;

    [Tooltip("Sert frenlemede lastik sesinin en yüksek şiddeti (0-1). Düşük tutulur; fren sürtünmesi kayma kadar bağırmasın.")]
    [Range(0f, 1f)] [SerializeField] private float hardBrakeStrength = 0.45f;

    [Header("Ses")]
    [Tooltip("Tam şiddette lastik sesinin ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float maxVolume = 0.7f;

    [Tooltip("Düşük şiddette lastik sesinin pitch değeri.")]
    [Range(0.5f, 2f)] [SerializeField] private float minPitch = 0.92f;

    [Tooltip("Tam şiddette lastik sesinin pitch değeri.")]
    [Range(0.5f, 2f)] [SerializeField] private float maxPitch = 1.12f;

    [Tooltip("Şiddet yükselirken yumuşatma hızı (1/sn).")]
    [Min(0.1f)] [SerializeField] private float riseRate = 8f;

    [Tooltip("Şiddet düşerken yumuşatma hızı (1/sn).")]
    [Min(0.1f)] [SerializeField] private float fallRate = 6f;

    private const float StopThreshold = 0.02f;

    private CarController car;
    private Rigidbody body;
    private AudioSource screechSource;

    private float intensity;
    private bool prevHandbrake;

    /// <summary>Şu anki lastik kayma şiddeti (0-1, yumuşatılmış). Lastik dumanı (<see cref="CarSkidSmoke"/>) bunu kullanır.</summary>
    public float Intensity => intensity;

    private void Awake()
    {
        car = GetComponent<CarController>();
        body = GetComponent<Rigidbody>();

        var child = new GameObject("SkidAudio");
        child.transform.SetParent(transform, false);

        screechSource = child.AddComponent<AudioSource>();
        screechSource.playOnAwake = false;
        screechSource.loop = false;       // Döngüyü biz yönetiriz (her başlangıçta klibin rastgele yerinden).
        screechSource.spatialBlend = 0f;  // Oyuncu aracı: kamera hep yakında, 2D yeterli.
        screechSource.dopplerLevel = 0f;
        screechSource.volume = 0f;
    }

    private void OnEnable()
    {
        intensity = 0f;
        // Etkinleşirken el freni zaten basılıysa (ör. "devam et") tık çalmasın.
        prevHandbrake = car != null && car.HandbrakeActive;
    }

    private void OnDisable()
    {
        if (screechSource != null)
        {
            screechSource.Stop();
            screechSource.volume = 0f;
        }
        intensity = 0f;
    }

    private void Update()
    {
        SfxLibrary lib = GameSfx.Library;
        bool live = lib != null && Time.timeScale > 0f && IsLevelLive();

        UpdateHandbrakeClick(live);

        float slipPart, handbrakePart, brakePart;
        MeasureSkid(out slipPart, out handbrakePart, out brakePart);

        float target = live && car.IsGrounded ? Mathf.Max(slipPart, Mathf.Max(handbrakePart, brakePart)) : 0f;

        // Gerçek zamanlı: yumuşatma Time.timeScale 0 iken de ilerlesin ve ses duraklatmada temiz sönsün.
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        float rate = target > intensity ? riseRate : fallRate;
        intensity = Mathf.MoveTowards(intensity, target, rate * dt);

        if (lib == null) return;

        if (intensity > StopThreshold)
        {
            if (!screechSource.isPlaying)
            {
                // Fren baskınsa kısa klip, kayma / el freni baskınsa uzun klip.
                bool braking = brakePart > Mathf.Max(slipPart, handbrakePart);
                StartScreech(PickClip(lib, braking));
            }

            screechSource.pitch = Mathf.Lerp(minPitch, maxPitch, intensity);
            screechSource.volume = intensity * maxVolume * AudioManager.GetChannelGain(AudioChannel.Sfx);
        }
        else if (screechSource.isPlaying)
        {
            screechSource.Stop();
            screechSource.volume = 0f;
        }
    }

    // ---------------------------------------------------------------- EL FRENİ TIKI

    private void UpdateHandbrakeClick(bool live)
    {
        bool handbrake = car.HandbrakeActive;

        // Yalnızca oyuncunun çektiği el freni: seviye bitince oyunun koyduğu el freni (live = false) ses çıkarmaz.
        if (handbrake && !prevHandbrake && live && car.IsGrounded)
            GameSfx.PlayHandbrake();

        prevHandbrake = handbrake;
    }

    // ---------------------------------------------------------------- ÖLÇÜM

    /// <summary>Üç kaynağın şiddetini (hepsi 0-1) hesaplar.</summary>
    private void MeasureSkid(out float slip, out float handbrake, out float brake)
    {
        Vector3 velocity = body.linearVelocity;
        float planarSpeed = Vector3.ProjectOnPlane(velocity, transform.up).magnitude;
        float lateralSpeed = Mathf.Abs(Vector3.Dot(velocity, transform.right));

        // Yerinde dönerken ya da çok yavaşken yanal hız anlamsızdır; hız arttıkça kayma sesi devreye girer.
        float speedGate = Mathf.Clamp01((planarSpeed - minSkidSpeed) / 1.5f);
        slip = Mathf.InverseLerp(slipStartSpeed, slipFullSpeed, lateralSpeed) * speedGate;

        handbrake = car.HandbrakeActive
            ? Mathf.InverseLerp(handbrakeSkidMinSpeed, handbrakeSkidFullSpeed, planarSpeed) * handbrakeSkidStrength
            : 0f;

        // Sert fren: ileri giderken fren (el freni hariç). Hız düştükçe ses de sönmeli.
        bool hardBraking = !car.HandbrakeActive && car.IsBraking && car.ForwardSpeed > hardBrakeMinSpeed;
        brake = hardBraking
            ? Mathf.InverseLerp(hardBrakeMinSpeed, hardBrakeFullSpeed, car.ForwardSpeed) * hardBrakeStrength
            : 0f;
    }

    // ---------------------------------------------------------------- ÇALMA

    private static AudioClip PickClip(SfxLibrary lib, bool preferShort)
    {
        AudioClip first = preferShort ? lib.TireScreechShort : lib.TireScreechLong;
        AudioClip second = preferShort ? lib.TireScreechLong : lib.TireScreechShort;
        return first != null ? first : second;
    }

    private void StartScreech(AudioClip clip)
    {
        if (clip == null) return;

        screechSource.clip = clip;
        // Her başlangıçta aynı yerden başlamasın (hep aynı "atak" duyulmasın). Klibin ilk %40'ından rastgele bir yer.
        screechSource.time = Random.Range(0f, clip.length * 0.4f);
        screechSource.Play();
    }

    private static bool IsLevelLive()
    {
        // Yönetici yoksa (araç tek başına test ediliyorsa) canlı say.
        LevelManager manager = LevelManager.Current;
        return manager == null || manager.State == LevelState.Playing;
    }
}
