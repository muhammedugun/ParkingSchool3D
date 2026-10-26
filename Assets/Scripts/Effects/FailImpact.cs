using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Çarpma yüzünden başarısızlığın vuruş anı (game feel). Kısa ve sert tutulur, oyuncuyu bekletmez:
///
///  1) Hit stop: oyun ~0,12 sn neredeyse durur, sonra hızla normale döner (ağır çekim ve kamera yakınlaşması yoktur;
///     bunlar park başarısındaki <see cref="ParkCelebration"/> diline aittir).
///  2) Sert sarsıntı + ani FOV vuruşu: <see cref="CameraShake"/> üzerinden, çarpmanın kendi sarsıntısına eklenir.
///  3) Çarpma noktası işareti: çarpılan yerin üstünde kırmızı bir nişan halkası "kilitlenir" ve başarısızlık ekranının
///     arkasında nabız atar. Oyuncu neden kaybettiğini görür. Çarpılan nesnenin yanıp sönmesi (<see cref="CollisionFeedback"/>)
///     bununla birlikte çalışır.
///  4) ~0,45 sn sonra başarısızlık ekranı açılır (onFinished çağrılır).
///
/// - Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur.
/// - Çarpma noktasını <see cref="CollisionFeedback.ParticlesRequested"/> olayından öğrenir (aynı çarpmada, başarısızlıktan
///   hemen önce tetiklenir).
/// - Süre dolması gibi çarpma dışı başarısızlıklarda kullanılmaz (<see cref="LevelFailedController"/> karar verir).
/// - Hit stop yalnızca Time.timeScale'i geçici düşürür. Oyuncu o sırada duraklatmışsa (timeScale 0) dokunmaz.
///   Zaman tam 0 yapılmaz (motor sesi 0'ı duraklatma sayar).
/// - İşaret arayüz katmanıdır (Screen Space Overlay), HUD'un ve başarısızlık panelinin ARKASINDA çizilir, tıklamayı engellemez.
///   <see cref="Cancel"/> (R, tekrar dene, devam et) işareti siler ve zamanı normale döndürür.
/// </summary>
[DefaultExecutionOrder(200)] // Kameralar ve CameraShake'ten sonra: işaret son kamera konumuna göre yerleşir.
[DisallowMultipleComponent]
public class FailImpact : MonoBehaviour
{
    private static FailImpact _instance;

    // Vuruş ayarları (gerçek süre, sn)
    private const float FreezeScale = 0.08f;         // HitStop'un 0,05 değerinden farklı: iki sistem birbirini bozmasın.
    private const float FreezeSeconds = 0.12f;       // Donma süresi.
    private const float RampBackSeconds = 0.08f;     // Donmadan normal hıza dönüş.
    private const float ScreenDelaySeconds = 0.45f;  // Başarısızlık ekranına kadar toplam süre.
    private const float ExtraShake = 0.6f;           // Çarpmanın kendi sarsıntısına eklenen güç (0..1, toplam 1'de sınırlanır).
    private const float ExtraShakeSeconds = 0.5f;

    // Çarpma noktası işareti
    private const int MarkerSortingOrder = -50;      // HUD (0) ve başarısızlık panelinin arkasında, vignette'in (-100) önünde.
    private const float MarkerSizeFactor = 0.16f;    // Ekranın kısa kenarına oranı.
    private const float MarkerLockInSeconds = 0.18f; // Büyükten küçüğe "kilitlenme" süresi.
    private const float MarkerFreshSeconds = 0.5f;   // Çarpma bilgisi bundan eskiyse işaret gösterilmez.
    private static readonly Color MarkerTint = new Color(1f, 0.16f, 0.12f, 1f);

    private Coroutine routine;
    private Action finished;
    private bool slowActive;

    // Son sayılan çarpmanın noktası
    private bool hasImpact;
    private Vector3 impactPoint;
    private float impactTime;

    // İşaret
    private RectTransform markerRect;
    private RawImage markerImage;
    private Texture2D markerTexture;
    private Color markerColor = MarkerTint;
    private Camera markerCamera;
    private bool markerActive;
    private Vector3 markerWorld;
    private float markerTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("FailImpact");
        DontDestroyOnLoad(go);
        go.AddComponent<FailImpact>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        BuildMarker();
        CollisionFeedback.ParticlesRequested += OnImpactInfo;
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            CollisionFeedback.ParticlesRequested -= OnImpactInfo;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            StopTime();
            _instance = null;
        }

        if (markerTexture != null) Destroy(markerTexture);
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>Vuruş anını başlatır; bitince onFinished çağrılır (kurulamazsa hemen çağrılır).</summary>
    public static void Play(Action onFinished)
    {
        if (_instance == null)
        {
            if (onFinished != null) onFinished();
            return;
        }
        _instance.Begin(onFinished);
    }

    /// <summary>İptal eder: zaman normale döner, işaret silinir, bekleyen olay çağrılmaz.</summary>
    public static void Cancel()
    {
        if (_instance != null) _instance.CancelInternal();
    }

    // ---------------------------------------------------------------- AKIŞ

    private void OnImpactInfo(CarCollisionInfo info)
    {
        hasImpact = true;
        impactPoint = info.point;
        impactTime = Time.unscaledTime;
    }

    private void OnSceneChanged(Scene from, Scene to)
    {
        CancelInternal();
    }

    private void Begin(Action onFinished)
    {
        CancelInternal();
        finished = onFinished;

        // Çarpmanın kendi hit stop'u sürüyorsa onu bitir; donmayı bu sistem yönetir.
        HitStop.Cancel();
        if (Time.timeScale > 0f)
        {
            Time.timeScale = FreezeScale;
            slowActive = true;
        }

        // Çarpmanın kendi sarsıntısının üstüne bir vuruş daha (aynı çağrı ani FOV vuruşunu da verir).
        CameraShake shake = FindFirstObjectByType<CameraShake>();
        if (shake != null) shake.Shake(ExtraShake, ExtraShakeSeconds);

        // Çarpma noktasına nişan halkası.
        if (hasImpact && Time.unscaledTime - impactTime < MarkerFreshSeconds) ShowMarker(impactPoint);

        routine = StartCoroutine(ImpactRoutine());
    }

    private IEnumerator ImpactRoutine()
    {
        float t = 0f;
        while (t < ScreenDelaySeconds)
        {
            t += Time.unscaledDeltaTime;

            // Oyuncu duraklattıysa (timeScale 0) dokunma; devam edince kaldığımız yerden sürer.
            if (slowActive && Time.timeScale > 0f)
            {
                float k = t <= FreezeSeconds ? 0f : Mathf.Clamp01((t - FreezeSeconds) / RampBackSeconds);
                k = k * k * (3f - 2f * k);
                Time.timeScale = Mathf.Lerp(FreezeScale, 1f, k);
            }
            yield return null;
        }

        StopTime();
        routine = null;

        // İşaret burada silinmez: başarısızlık ekranının arkasında nabız atmaya devam eder (Cancel ile silinir).
        Action callback = finished;
        finished = null;
        if (callback != null) callback();
    }

    private void CancelInternal()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        StopTime();
        finished = null;
        HideMarker();
    }

    private void StopTime()
    {
        if (slowActive && Time.timeScale > 0f) Time.timeScale = 1f;
        slowActive = false;
    }

    // ---------------------------------------------------------------- ÇARPMA NOKTASI İŞARETİ

    private void ShowMarker(Vector3 world)
    {
        if (markerImage == null) return;

        markerWorld = world;
        markerTime = 0f;
        markerActive = true;
        markerColor.a = 0f;
        markerImage.color = markerColor;
        markerImage.enabled = false; // İlk karede konum hesaplanınca açılır.
    }

    private void HideMarker()
    {
        markerActive = false;
        if (markerImage != null) markerImage.enabled = false;
    }

    private Camera GetCamera()
    {
        if (markerCamera != null && markerCamera.isActiveAndEnabled) return markerCamera;

        markerCamera = Camera.main;
        if (markerCamera == null) markerCamera = FindFirstObjectByType<Camera>();
        return markerCamera;
    }

    private void LateUpdate()
    {
        if (!markerActive || markerImage == null) return;

        markerTime += Time.unscaledDeltaTime;

        Camera cam = GetCamera();
        if (cam == null)
        {
            markerImage.enabled = false;
            return;
        }

        Vector3 sp = cam.WorldToScreenPoint(markerWorld);
        if (sp.z <= 0f)
        {
            markerImage.enabled = false; // Nokta kameranın arkasında.
            return;
        }

        // Büyükten küçüğe kilitlenir ve hafif dönerek oturur, sonra yavaşça nabız atar.
        float k = Mathf.Clamp01(markerTime / MarkerLockInSeconds);
        float lockIn = 1f - (1f - k) * (1f - k) * (1f - k);
        float scale = Mathf.Lerp(2.4f, 1f, lockIn);
        float pulse = 0f;
        if (markerTime > MarkerLockInSeconds) pulse = Mathf.Sin((markerTime - MarkerLockInSeconds) * 7f);
        scale *= 1f + 0.07f * pulse;

        float size = Mathf.Min(Screen.width, Screen.height) * MarkerSizeFactor * scale;

        markerRect.position = new Vector3(sp.x, sp.y, 0f);
        markerRect.sizeDelta = new Vector2(size, size);
        markerRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(45f, 0f, lockIn));

        markerColor.a = Mathf.Clamp01(markerTime / 0.06f) * (0.9f + 0.1f * pulse);
        markerImage.color = markerColor;
        markerImage.enabled = true;
    }

    private void BuildMarker()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = MarkerSortingOrder;
        // GraphicRaycaster bilerek eklenmedi: bu katman tıklamayı hiç yakalamaz.

        var imageGo = new GameObject("ImpactMarker", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        markerRect = (RectTransform)imageGo.transform;
        markerRect.SetParent(canvasGo.transform, false);
        markerRect.anchorMin = new Vector2(0.5f, 0.5f);
        markerRect.anchorMax = new Vector2(0.5f, 0.5f);
        markerRect.pivot = new Vector2(0.5f, 0.5f);
        markerRect.sizeDelta = new Vector2(100f, 100f);

        markerTexture = BuildMarkerTexture();

        markerImage = imageGo.GetComponent<RawImage>();
        markerImage.texture = markerTexture;
        markerImage.raycastTarget = false;
        markerColor.a = 0f;
        markerImage.color = markerColor;
        markerImage.enabled = false; // İşaret yokken hiç çizilmez.
    }

    /// <summary>Nişan dokusu: ince halka, ortada nokta, dört yönde kısa çentik. Yalnızca alfa kanalı anlamlı (renk beyaz).</summary>
    private static Texture2D BuildMarkerTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "FailImpactMarker (runtime)",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            float ny = (y + 0.5f) / size * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny); // 0 orta, 1 kenar ortaları.

                float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.82f) / 0.07f);
                ring = ring * ring * (3f - 2f * ring);

                float dot = Mathf.Clamp01(1f - r / 0.10f);
                dot = dot * dot * (3f - 2f * dot);

                float tick = 0f;
                if (r > 0.58f && r < 0.98f)
                {
                    float d = Mathf.Min(Mathf.Abs(nx), Mathf.Abs(ny));
                    tick = Mathf.Clamp01(1f - d / 0.04f);
                    tick = tick * tick * (3f - 2f * tick);
                }

                float a = Mathf.Max(ring, Mathf.Max(dot, tick));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true); // Okunamaz yap: CPU kopyası tutulmasın.
        return tex;
    }
}
