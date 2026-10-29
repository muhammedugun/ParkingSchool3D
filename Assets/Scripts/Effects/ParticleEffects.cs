using UnityEngine;

/// <summary>
/// Çarpma efektlerinin merkezi (Yapılacaklar 7.5). Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden
/// kurulur (AudioManager ve GameSfx gibi) ve <see cref="ParticleLibrary"/> asset'ini Resources'tan yükler.
///
/// Ne yapar:
///  - <see cref="CollisionFeedback.ParticlesRequested"/> olayını dinler (3.4'te bırakılan yer tutucu).
///    Çarpma noktasında, yüzey normali yönünde kıvılcım ve toz bulutu çıkarır. Şiddet arttıkça parçacık sayısı ve hız artar.
///    Yumuşak yüzeylerde (koni, çalı) kıvılcım çıkmaz, yalnızca toz çıkar.
///  - Tek bir kıvılcım ve tek bir toz sistemi kullanılır (parçacıklar Emit ile eklenir); çarpma başına nesne üretilmez.
///
/// Lastik dumanı araca bağlıdır: <see cref="CarSkidSmoke"/>. Yıldız parlaması arayüzdedir: <see cref="UiStarSparkle"/>.
/// </summary>
[DisallowMultipleComponent]
public class ParticleEffects : MonoBehaviour
{
    private const string LibraryResourcePath = "ParticleLibrary";

    private static ParticleEffects _instance;
    private static ParticleLibrary _library;
    private static bool _libraryLoaded;

    /// <summary>Efekt kütüphanesi. Asset yoksa null döner (uyarı bir kez yazılır) ve efektler sessizce atlanır.</summary>
    public static ParticleLibrary Library
    {
        get
        {
            if (!_libraryLoaded)
            {
                _libraryLoaded = true;
                _library = Resources.Load<ParticleLibrary>(LibraryResourcePath);
                if (_library == null)
                {
                    Debug.LogWarning("ParticleEffects: Resources/" + LibraryResourcePath + " bulunamadı. " +
                                     "\"Parking School > Effects > Build Particle Library\" menüsüyle üretin.");
                }
            }
            return _library;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _instance = null;
        _library = null;
        _libraryLoaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("ParticleEffects");
        DontDestroyOnLoad(go);
        go.AddComponent<ParticleEffects>();
    }

    // ---------------------------------------------------------------- AYARLAR

    private const int SparkCountLight = 5;
    private const int SparkCountMedium = 10;
    private const int SparkCountHeavy = 18;

    private const int DustCountLight = 2;
    private const int DustCountMedium = 3;
    private const int DustCountHeavy = 5;

    private ParticleSystem sparks;
    private ParticleSystem dust;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

private void Start()
    {
        StartCoroutine(PrewarmRoutine());
    }

    /// <summary>
    /// Partikül sistemlerini ve shader'larını ilk çarpmadan önce hazırlar (WebGL'de ilk çizimde shader derlenir ve takılma yapar).
    /// Kamera görünür olunca, görünmeyecek kadar küçük ve kısa ömürlü birer partikül çıkarılır. Yalnızca bir kez çalışır.
    /// </summary>
    private System.Collections.IEnumerator PrewarmRoutine()
    {
        var wait = new WaitForSeconds(0.5f);
        Camera cam = Camera.main;
        while (cam == null || !EnsureSystems())
        {
            yield return wait;
            cam = Camera.main;
        }

        // Kameranın görüş alanında olsun ki shader gerçekten çizilip derlensin.
        Vector3 pos = cam.transform.position + cam.transform.forward * 2f;

        var emit = new ParticleSystem.EmitParams();
        emit.position = pos;
        emit.velocity = Vector3.zero;
        emit.startLifetime = 0.1f;
        emit.startSize = 0.001f;
        sparks.Emit(emit, 1);
        dust.Emit(emit, 1);
    }


    private void OnEnable()
    {
        CollisionFeedback.ParticlesRequested += OnParticlesRequested;
    }

    private void OnDisable()
    {
        CollisionFeedback.ParticlesRequested -= OnParticlesRequested;
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // ---------------------------------------------------------------- ÇARPMA

    private void OnParticlesRequested(CarCollisionInfo info)
    {
        if (!EnsureSystems()) return;

        CollisionSurface surface = CollisionSurfaces.Resolve(info.other);
        Vector3 normal = info.normal.sqrMagnitude > 0.001f ? info.normal.normalized : Vector3.up;

        int sparkCount, dustCount;
        float speed;
        switch (info.severity)
        {
            case CollisionSeverity.Heavy: sparkCount = SparkCountHeavy; dustCount = DustCountHeavy; speed = 5.5f; break;
            case CollisionSeverity.Medium: sparkCount = SparkCountMedium; dustCount = DustCountMedium; speed = 4f; break;
            default: sparkCount = SparkCountLight; dustCount = DustCountLight; speed = 2.8f; break;
        }

        // Yumuşak yüzeyde kıvılcım olmaz (koni, çalı).
        if (surface != CollisionSurface.Soft) EmitSparks(info.point, normal, sparkCount, speed);
        EmitDust(info.point, normal, dustCount);
    }

    private void EmitSparks(Vector3 point, Vector3 normal, int count, float speed)
    {
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            // Normal etrafında dağılan koni; biraz da yukarı doğru, sonra yerçekimiyle düşerler.
            Vector3 dir = (normal + Random.insideUnitSphere * 0.9f + Vector3.up * 0.35f).normalized;
            emit.position = point + normal * 0.05f;
            emit.velocity = dir * speed * Random.Range(0.5f, 1.2f);
            emit.startLifetime = Random.Range(0.25f, 0.5f);
            emit.startSize = Random.Range(0.12f, 0.26f);
            emit.rotation = Random.Range(0f, 360f);
            sparks.Emit(emit, 1);
        }
    }

    private void EmitDust(Vector3 point, Vector3 normal, int count)
    {
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            emit.position = point + normal * 0.1f + Random.insideUnitSphere * 0.1f;
            emit.velocity = (normal * 0.8f + Random.insideUnitSphere * 0.5f + Vector3.up * 0.4f);
            emit.startLifetime = Random.Range(0.5f, 0.9f);
            emit.startSize = Random.Range(0.35f, 0.65f);
            emit.rotation = Random.Range(0f, 360f);
            dust.Emit(emit, 1);
        }
    }

    // ---------------------------------------------------------------- SİSTEM KURULUMU

    private bool EnsureSystems()
    {
        if (sparks != null && dust != null) return true;

        ParticleLibrary lib = Library;
        if (lib == null || lib.SparkMaterial == null || lib.SmokeMaterial == null) return false;

        sparks = BuildSparks(lib.SparkMaterial);
        dust = BuildDust(lib.SmokeMaterial);
        return true;
    }

    private ParticleSystem BuildSparks(Material material)
    {
        ParticleSystem ps = ParticleFactory.Create("CollisionSparks", transform, Vector3.zero, material);

        var main = ps.main;
        main.maxParticles = 200;
        main.startLifetime = 0.4f;
        main.startSpeed = 0f;
        main.startSize = 0.2f;
        main.gravityModifier = 1.6f;
        main.startColor = new Color(1f, 0.82f, 0.4f, 1f);

        var emission = ps.emission;
        emission.enabled = false; // Yalnızca elle Emit.

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(1f, 0.05f));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));

        ps.Play();
        return ps;
    }

    private ParticleSystem BuildDust(Material material)
    {
        ParticleSystem ps = ParticleFactory.Create("CollisionDust", transform, Vector3.zero, material);

        var main = ps.main;
        main.maxParticles = 80;
        main.startLifetime = 0.7f;
        main.startSpeed = 0f;
        main.startSize = 0.5f;
        main.gravityModifier = -0.02f;
        main.startColor = new Color(0.82f, 0.8f, 0.76f, 1f);

        var emission = ps.emission;
        emission.enabled = false;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(0.5f, 0.1f));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.6f));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        ps.Play();
        return ps;
    }
}
