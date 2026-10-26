using UnityEngine;

/// <summary>
/// Oyuncu aracının yerde bıraktığı lastik izleri (game feel cilalaması).
///
/// Arka tekerlekler (isteğe bağlı olarak ön tekerlekler de) kayarken, el freniyle kilitlenirken ya da sert frenlemede
/// yerde koyu bir iz bırakır; iz bir süre sonra solar ve kaybolur. Her tekerlek için bir <see cref="TrailRenderer"/> kullanılır.
///
/// Ne zaman iz bırakılır: <see cref="CarSkidAudio.Intensity"/> eşiği geçince. Lastik sesi ve lastik dumanı
/// (<see cref="CarSkidSmoke"/>) aynı değeri kullanır; böylece ses, duman ve iz her zaman birlikte başlar ve birlikte biter.
/// Başlama ve bırakma eşiği ayrıdır (histerezis), şiddet eşiğin etrafında salınınca iz kesik kesik olmaz.
///
/// Konum: İz, her karede tekerleğin altındaki zemine raycast ile oturtulur (zemin yüzeyinin 2-3 cm üstü, yüzeyin eğimine hizalı).
/// Tekerlek pivotunun süspansiyonla oynamasından etkilenmez, rampada da yere yapışık kalır; havadayken iz bırakılmaz.
///
/// Materyal: <see cref="ParticleLibrary"/> içindeki duman materyalinin kopyası (shader build'de hazır), doku kodla üretilir.
/// İzlerin kendisi araç nesnesinin çocuğudur, araç yok edilince (seviye yeniden başlayınca) izler de silinir.
/// Araç ışınlanırsa (devam et, yeniden doğma) eski izler temizlenir, eski ve yeni nokta arasında çizgi çekilmez.
///
/// Araç prefab'larında CarSkidAudio ile aynı nesnede durur. Menü araç önizlemesi bütün script'leri sildiği için bu bileşen orada çalışmaz.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarSkidAudio))]
public class CarSkidMarks : MonoBehaviour
{
    [Header("Ne zaman iz bırakır")]
    [Tooltip("Lastik kayma şiddeti (0-1, ses ve dumanla aynı değer) bunu geçince iz bırakmaya başlar. El freni ve yanal kayma bunu rahat aşar; hafif frenleme aşmaz.")]
    [Range(0.05f, 0.9f)] [SerializeField] private float startIntensity = 0.2f;

    [Tooltip("Şiddet bunun altına inince iz kesilir. Başlama eşiğinden küçük tutulur; iz kesik kesik olmasın.")]
    [Range(0.02f, 0.8f)] [SerializeField] private float stopIntensity = 0.12f;

    [Tooltip("Ön tekerlekler de iz bıraksın mı? Kapalıyken yalnızca arka tekerlekler (lastik dumanıyla aynı).")]
    [SerializeField] private bool includeFrontWheels;

    [Header("Görünüm")]
    [Tooltip("İzin genişliği (m). Lastik genişliğine yakın tutulur.")]
    [Min(0.02f)] [SerializeField] private float width = 0.17f;

    [Tooltip("İzin tamamen kaybolması için geçen süre (sn). İlk yarısında tam koyuluktadır, ikinci yarısında solar.")]
    [Min(1f)] [SerializeField] private float lifetimeSeconds = 8f;

    [Tooltip("İzin en koyu halindeki opaklığı (0-1).")]
    [Range(0.05f, 1f)] [SerializeField] private float maxOpacity = 0.5f;

    [Tooltip("İzin rengi.")]
    [SerializeField] private Color markColor = new Color(0.04f, 0.04f, 0.04f, 1f);

    [Tooltip("İz noktaları arasındaki en küçük mesafe (m). Büyük değer = daha az köşe, daha hafif (WebGL için); çok büyükse kıvrımlar köşeli görünür.")]
    [Min(0.05f)] [SerializeField] private float minVertexDistance = 0.15f;

    [Tooltip("İzin zeminden yüksekliği (m). Zeminle çakışıp titrememesi (z-fighting) için küçük bir pay.")]
    [Min(0.005f)] [SerializeField] private float heightAboveGround = 0.025f;

    [Header("Zemin")]
    [Tooltip("Zemin sayılan katmanlar. Trigger collider'lar her zaman yok sayılır.")]
    [SerializeField] private LayerMask groundMask = ~0;

    // Tekerlek merkezinden aşağıya bakılan en büyük mesafe (m). Bundan yüksekteki araç havada sayılır, iz bırakmaz.
    private const float MaxGroundDistance = 0.8f;
    private const float RayStartLift = 0.15f;

    private sealed class Mark
    {
        public Transform wheel;
        public Transform anchor;
        public TrailRenderer trail;
    }

    private readonly RaycastHit[] hitBuffer = new RaycastHit[8];

    private CarSkidAudio skid;
    private CarController car;
    private Rigidbody body;
    private Mark[] marks = new Mark[0];

    private bool marking;
    private Vector3 lastPosition;
    private bool hasLastPosition;

    private void Awake()
    {
        skid = GetComponent<CarSkidAudio>();
        car = GetComponent<CarController>();
        body = GetComponent<Rigidbody>();

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SmokeMaterial == null) return;

        Material material = GetMaterial(lib);
        if (material == null) return;

        var list = new System.Collections.Generic.List<Mark>(4);
        TryAdd(list, "Wheels/Wheel_RL", material);
        TryAdd(list, "Wheels/Wheel_RR", material);
        if (includeFrontWheels)
        {
            TryAdd(list, "Wheels/Wheel_FL", material);
            TryAdd(list, "Wheels/Wheel_FR", material);
        }
        marks = list.ToArray();
    }

    private void OnDisable()
    {
        marking = false;
        for (int i = 0; i < marks.Length; i++)
        {
            if (marks[i].trail != null) marks[i].trail.emitting = false;
        }
    }

    private void LateUpdate()
    {
        if (marks.Length == 0) return;

        DetectTeleport();

        float intensity = skid != null ? skid.Intensity : 0f;
        if (marking)
        {
            if (intensity < stopIntensity) marking = false;
        }
        else if (intensity > startIntensity)
        {
            marking = true;
        }

        bool canMark = marking && car != null && car.IsGrounded && Time.timeScale > 0f;

        for (int i = 0; i < marks.Length; i++)
        {
            Mark mark = marks[i];
            if (mark.trail == null) continue;

            bool emit = false;
            if (canMark && TryFindGround(mark.wheel, out Vector3 point, out Vector3 normal))
            {
                // Şerit yüzeye yatık dursun: Z ekseni yüzey normali, "yukarı" ekseni aracın ileri yönü.
                mark.anchor.SetPositionAndRotation(
                    point + normal * heightAboveGround,
                    Quaternion.LookRotation(normal, transform.forward));
                emit = true;
            }

            if (mark.trail.emitting != emit) mark.trail.emitting = emit;
        }
    }

    // ---------------------------------------------------------------- IŞINLANMA

    /// <summary>
    /// Araç tek karede beklenenden çok uzağa gittiyse (ışınlanma) eski izleri siler. Beklenen yol hıza ve kare süresine
    /// göre hesaplanır, böylece kare takılması (uzun kare) ışınlanma sanılmaz.
    /// </summary>
    private void DetectTeleport()
    {
        Vector3 position = transform.position;
        float dt = Time.deltaTime;

        if (hasLastPosition && dt > 0f)
        {
            float expected = body != null ? body.linearVelocity.magnitude * dt : 0f;
            if ((position - lastPosition).magnitude > expected * 3f + 1.5f)
            {
                ClearAll();
                marking = false;
            }
        }

        lastPosition = position;
        hasLastPosition = true;
    }

    private void ClearAll()
    {
        for (int i = 0; i < marks.Length; i++)
        {
            if (marks[i].trail == null) continue;
            marks[i].trail.emitting = false;
            marks[i].trail.Clear();
        }
    }

    // ---------------------------------------------------------------- ZEMİN

    private bool TryFindGround(Transform wheel, out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.up;

        Vector3 origin = wheel.position + Vector3.up * RayStartLift;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hitBuffer, MaxGroundDistance + RayStartLift, groundMask, QueryTriggerInteraction.Ignore);

        int best = -1;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider col = hitBuffer[i].collider;
            if (col == null || col.attachedRigidbody == body) continue; // aracın kendi collider'ı
            if (hitBuffer[i].distance < bestDistance)
            {
                bestDistance = hitBuffer[i].distance;
                best = i;
            }
        }

        if (best < 0) return false;

        point = hitBuffer[best].point;
        normal = hitBuffer[best].normal;
        return true;
    }

    // ---------------------------------------------------------------- KURULUM

    private void TryAdd(System.Collections.Generic.List<Mark> list, string wheelPath, Material material)
    {
        Transform wheel = transform.Find(wheelPath);
        if (wheel == null) return;

        // Çapa araç nesnesinin çocuğudur (tekerleğin değil): konumunu biz her karede zemine koyarız.
        var anchorObject = new GameObject("SkidMark_" + wheel.name);
        anchorObject.transform.SetParent(transform, false);
        anchorObject.transform.position = wheel.position;

        var trail = anchorObject.AddComponent<TrailRenderer>();
        trail.time = lifetimeSeconds;
        trail.minVertexDistance = minVertexDistance;
        trail.widthMultiplier = width;
        trail.alignment = LineAlignment.TransformZ;
        trail.textureMode = LineTextureMode.Stretch;
        trail.numCapVertices = 0;
        trail.numCornerVertices = 0;
        trail.autodestruct = false;
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.generateLightingData = false;
        trail.sharedMaterial = material;
        trail.colorGradient = BuildGradient();
        trail.emitting = false;

        list.Add(new Mark { wheel = wheel, anchor = anchorObject.transform, trail = trail });
    }

    /// <summary>
    /// Gradyan izin YAŞINA göre uygulanır (0 = en yeni nokta, 1 = en eski nokta). Başta kısa bir yumuşak açılış,
    /// ilk yarıda tam koyuluk, sonra sönüş: iz zamanla uçtan uca solar.
    /// </summary>
    private Gradient BuildGradient()
    {
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(markColor, 0f), new GradientColorKey(markColor, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(maxOpacity, 0.01f),
                new GradientAlphaKey(maxOpacity, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });
        return gradient;
    }

    // Tüm araçlar ve tekerlekler aynı materyali paylaşır (bir kez üretilir).
    private static Material sharedMaterial;

private static Material GetMaterial(ParticleLibrary lib)
    {
        if (sharedMaterial == null)
        {
            sharedMaterial = EffectMaterials.CreateFrom(lib.SmokeMaterial, EffectMaterials.SkidStrip, "SkidMark (runtime)");

            // Şerit yere yatık durur ve yönü araç hareketiyle değişir; duman materyali arka yüzleri çizmez (Cull Back).
            // Şeridin hangi yüzünün kameraya baktığı garanti olmadığı için iki yüz de çizilir, yoksa iz görünmez kalabilir.
            if (sharedMaterial != null && sharedMaterial.HasProperty("_Cull"))
                sharedMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        }
        return sharedMaterial;
    }
}
