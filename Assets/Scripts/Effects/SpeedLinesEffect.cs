using UnityEngine;

/// <summary>
/// Hızlı sürüşte ekranın kenarlarından geçen hafif rüzgar / hız çizgileri (game feel cilalaması).
///
/// Bu oyunda hızlar düşüktür; bu yüzden etki bilerek çekingen tutulur: yalnızca <see cref="startKmh"/> (38 km/s) üstünde başlar, 44-46 km/s civarında ilk çizgiler belirir,
/// <see cref="fullKmh"/> civarında en güçlü olur (varsayılan 58 km/s) ve en güçlü
/// halinde bile az sayıda, şeffaf çizgi gösterir. Şiddet hızın karesiyle artar, düşük hızlarda neredeyse hiç görünmez.
///
/// Nasıl çalışır: Kameranın çocuğu olan, yerel uzayda çalışan tek bir parçacık sistemi. Çizgiler kameranın önünde, ekran
/// kenarına yakın bir halkada doğar ve kameraya doğru uçar; perspektif yüzünden ekran kenarından dışarı kayıp kaybolurlar
/// (rüzgarın aracı sıyırıp geçmesi hissi). Halka yarıçapı kameranın görüş açısından (FOV, hızla genişler) ve ekran oranından
/// hesaplanır, bu yüzden ekran boyutu ya da FOV değişse de çizgiler kenarda kalır.
///
/// Yalnızca 3. kişi kamerada çalışır (FollowCamera etkinken). Kuş bakışı kamerada yön anlamsız olur, efekt kapalıdır.
/// Hız, takip edilen aracın Rigidbody'sinden okunur (yatay hız; geri giderken de çalışır, çünkü kamera da geriye bakar).
/// Doku kodla üretilir, materyal <see cref="ParticleLibrary"/> içindeki duman materyalinin kopyasıdır (<see cref="EffectMaterials"/>).
///
/// Ana kamerada FollowCamera ile aynı nesnede durur.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[RequireComponent(typeof(FollowCamera))]
public class SpeedLinesEffect : MonoBehaviour
{
    [Header("Hız aralığı")]
    [Tooltip("Çizgilerin görünmeye başladığı hız (km/s). Bunun altında hiç çizgi yoktur.")]
    [Min(0f)] [SerializeField] private float startKmh = 38f;

    [Tooltip("Çizgilerin en güçlü olduğu hız (km/s).")]
    [Min(1f)] [SerializeField] private float fullKmh = 58f;

    [Tooltip("Şiddetin yumuşatma hızı (1/sn). Küçük değer = çizgiler yavaş belirir ve yavaş kaybolur.")]
    [Min(0.5f)] [SerializeField] private float blendRate = 3f;

    [Header("Görünüm")]
    [Tooltip("Tam şiddette saniyede doğan çizgi sayısı. Küçük tutulur; ekranda aynı anda birkaç çizgi görünür.")]
    [Min(1f)] [SerializeField] private float maxRate = 28f;

    [Tooltip("Tam şiddette çizgilerin en koyu opaklığı (0-1). Hafif kalması için düşük tutulur.")]
    [Range(0.02f, 1f)] [SerializeField] private float maxOpacity = 0.35f;

    [Tooltip("Çizgi kalınlığı (m, dünya birimi).")]
    [SerializeField] private Vector2 thickness = new Vector2(0.05f, 0.09f);

    [Tooltip("Çizgilerin ekranda uzunluğunu belirler (hızın çarpanı). Büyük değer = daha uzun çizgi.")]
    [Min(0.005f)] [SerializeField] private float lengthPerSpeed = 0.09f;

    [Tooltip("Çizgilerin kameraya doğru uçuş hızı (m/sn), en az ve en çok.")]
    [SerializeField] private Vector2 flySpeed = new Vector2(28f, 40f);

    [Tooltip("Çizgilerin doğduğu uzaklık (kameranın önünde, m).")]
    [Min(3f)] [SerializeField] private float spawnDistance = 12f;

    [Tooltip("Çizgilerin doğduğu halkanın iç ve dış sınırı: o uzaklıktaki ekran yarı boyunun oranı (0 = ortası, 1 = ekran kenarı). Çizgiler kameraya yaklaşırken dışa kayıp kenardan çıkar, bu yüzden doğma halkası kenarın içinde kalır.")]
    [SerializeField] private Vector2 spawnBand = new Vector2(0.36f, 0.62f);

    private const int MaxParticles = 48;

    private static Material sharedMaterial;

    private Camera cam;
    private FollowCamera follow;
    private ParticleSystem lines;
    private Transform cachedTarget;
    private Rigidbody cachedBody;

    private float intensity;
    private float shapeFov = -1f;
    private float shapeAspect = -1f;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        follow = GetComponent<FollowCamera>();
        BuildParticles();
    }

    private void OnDisable()
    {
        intensity = 0f;
        if (lines == null) return;

        var emission = lines.emission;
        emission.rateOverTime = 0f;
        lines.Clear(true);
    }

    private void LateUpdate()
    {
        if (lines == null) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        float target = follow != null && follow.enabled ? TargetIntensity() : 0f;
        intensity = Mathf.MoveTowards(intensity, target, blendRate * dt);

        // Opaklık da şiddetle artar: zayıf şiddette hem az hem soluk çizgi.
        var main = lines.main;
        main.startColor = new Color(1f, 1f, 1f, maxOpacity * Mathf.Lerp(0.4f, 1f, intensity));

        var emission = lines.emission;
        emission.rateOverTime = intensity * maxRate;

        UpdateRing();
    }

    // ---------------------------------------------------------------- HIZ

    private float TargetIntensity()
    {
        Rigidbody body = GetTargetBody();
        if (body == null) return 0f;

        Vector3 velocity = body.linearVelocity;
        float kmh = Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude * 3.6f;

        float t = Mathf.InverseLerp(startKmh, Mathf.Max(startKmh + 1f, fullKmh), kmh);
        return t * t; // Düşük hızlarda neredeyse hiç, tam hıza yaklaşırken belirgin.
    }

    private Rigidbody GetTargetBody()
    {
        Transform target = follow != null ? follow.Target : null;
        if (target != cachedTarget)
        {
            cachedTarget = target;
            cachedBody = target != null ? target.GetComponent<Rigidbody>() : null;
        }
        return cachedBody;
    }

    // ---------------------------------------------------------------- PARÇACIK SİSTEMİ

    private void BuildParticles()
    {
        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SmokeMaterial == null) return;

        if (sharedMaterial == null)
            sharedMaterial = EffectMaterials.CreateFrom(lib.SmokeMaterial, EffectMaterials.SoftDot, "SpeedLine (runtime)");
        if (sharedMaterial == null) return;

        lines = ParticleFactory.Create("SpeedLines", transform, new Vector3(0f, 0f, spawnDistance), sharedMaterial);

        var main = lines.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local; // Kamerayla birlikte hareket eder.
        main.maxParticles = MaxParticles;
        main.startSpeed = 0f;                                        // Hızı aşağıdaki modül verir.
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.30f);
        main.startSize = new ParticleSystem.MinMaxCurve(thickness.x, thickness.y);
        main.startColor = new Color(1f, 1f, 1f, 0f);
        main.gravityModifier = 0f;

        var emission = lines.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = lines.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.arc = 360f;

        // Kameraya doğru uçuş (yerel -Z). x, y, z aynı modda olmalı (hepsi iki sabit arası).
        var velocity = lines.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.z = new ParticleSystem.MinMaxCurve(-flySpeed.y, -flySpeed.x);

        // Başta ve sonda sönen alfa: çizgi ortada görünür, doğma ve kaybolma anı belli olmaz.
        var color = lines.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(1f, 0.25f));

        var renderer = lines.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1f;
        renderer.velocityScale = lengthPerSpeed;
        renderer.cameraVelocityScale = 0f;
        renderer.sortingFudge = -10f; // Diğer saydam efektlerin (duman, toz) önünde çizilmesin.

        lines.Play();
        UpdateRing();
    }

    /// <summary>
    /// Doğma halkasını görüş açısına ve ekran oranına uydurur. Yalnızca FOV ya da oran değişince çalışır
    /// (hız arttıkça FOV genişler, pencere yeniden boyutlanabilir).
    /// </summary>
    private void UpdateRing()
    {
        if (lines == null || cam == null) return;

        float fov = cam.fieldOfView;
        float aspect = cam.aspect;
        if (Mathf.Abs(fov - shapeFov) < 0.25f && Mathf.Abs(aspect - shapeAspect) < 0.01f) return;

        shapeFov = fov;
        shapeAspect = aspect;

        // O uzaklıktaki ekranın yarı yüksekliği (m).
        float halfHeight = spawnDistance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

        float outer = Mathf.Clamp(spawnBand.y, 0.1f, 1f);
        float inner = Mathf.Clamp(spawnBand.x, 0f, outer - 0.02f);

        var shape = lines.shape;
        shape.radius = halfHeight * outer;
        shape.radiusThickness = 1f - inner / outer;      // 1 = dolu disk, 0 = yalnızca çember
        shape.scale = new Vector3(aspect, 1f, 1f);       // Elips: yanlarda da ekran genişliğine ulaşsın.
    }
}
