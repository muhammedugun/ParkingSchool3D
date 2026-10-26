using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Çarpma anında ekran kenarlarında kısa süren kırmızı vignette nabzı.
///
/// Neden post-process Volume değil, arayüz katmanı:
///  - Game sahnesinde Volume yok ve kamerada post-processing kapalı. Açmak, WebGL'de çarpma olsun olmasın her karede
///    tam ekran ek bir geçiş demek. Bu katman yalnızca nabız sürerken çizilir, bekleyen hâlde hiçbir maliyeti yoktur.
///  - Kod ile üretilen küçük (128x128) bir radyal doku kullanır. Ekstra asset gerekmez.
///
/// Kurulum: sahneye bir şey koymak gerekmez, oyun başlarken kendiliğinden kurulur (<see cref="ParkCelebration"/> gibi).
/// Katman HUD'un ARKASINDA çizilir (sorting order negatif), butonları ve yazıları kırmızıya boğmaz, tıklamayı engellemez.
/// Gerçek zamanlıdır: hit stop sırasında (timeScale düşükken) de akar.
///
/// Kullanım: <c>ImpactVignette.Pulse(severity)</c>. Hafif çarpma kısa ve zayıf, ağır çarpma güçlü ve iki vuruşlu (kalp atışı gibi).
/// </summary>
[DisallowMultipleComponent]
public class ImpactVignette : MonoBehaviour
{
    private static ImpactVignette _instance;

    // Ayarlar
    private const int SortingOrder = -100;       // HUD (0) arkasında.
    private const float Attack = 0.05f;          // Yükselme süresi (sn).
    private const float SecondBeatDelay = 0.22f; // Ağır çarpmada ikinci vuruşun gecikmesi.
    private const float SecondBeatScale = 0.55f; // İkinci vuruşun ilkine oranı.
    private static readonly Color Tint = new Color(0.90f, 0.05f, 0.05f, 1f);

    private RawImage image;
    private Texture2D texture;
    private Color color = Tint;

    private bool playing;
    private float time;
    private float peak;
    private float duration;
    private bool doubleBeat;
    private float total;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("ImpactVignette");
        DontDestroyOnLoad(go);
        go.AddComponent<ImpactVignette>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        BuildCanvas();
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    private void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnSceneChanged;
        if (_instance == this) _instance = null;
        if (texture != null) Destroy(texture);
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>Çarpma şiddetine göre bir vignette nabzı başlatır. Sürmekte olan nabız varsa baştan başlar.</summary>
    public static void Pulse(CollisionSeverity severity)
    {
        if (_instance == null || _instance.image == null) return;
        _instance.Begin(severity);
    }

    /// <summary>Sürmekte olan nabzı hemen siler.</summary>
    public static void Cancel()
    {
        if (_instance != null) _instance.Stop();
    }

    // ---------------------------------------------------------------- AKIŞ

    private void Begin(CollisionSeverity severity)
    {
        switch (severity)
        {
            case CollisionSeverity.Heavy:
                peak = 0.80f; duration = 0.60f; doubleBeat = true;
                break;
            case CollisionSeverity.Medium:
                peak = 0.55f; duration = 0.45f; doubleBeat = false;
                break;
            default:
                peak = 0.32f; duration = 0.30f; doubleBeat = false;
                break;
        }

        total = doubleBeat ? SecondBeatDelay + duration * 0.8f : duration;
        time = 0f;
        playing = true;
        image.enabled = true;
    }

    private void Stop()
    {
        playing = false;
        if (image != null) image.enabled = false;
    }

    private void OnSceneChanged(Scene from, Scene to)
    {
        Stop();
    }

    private void Update()
    {
        if (!playing) return;

        time += Time.unscaledDeltaTime;
        if (time >= total)
        {
            Stop();
            return;
        }

        float a = Beat(time, 0f, duration);
        if (doubleBeat) a = Mathf.Max(a, SecondBeatScale * Beat(time, SecondBeatDelay, duration * 0.8f));

        color.a = a * peak;
        image.color = color;
    }

    /// <summary>Hızlı yükselen, sonra yumuşakça sönen tek bir vuruşun 0..1 şiddeti.</summary>
    private static float Beat(float t, float start, float length)
    {
        float x = t - start;
        if (x <= 0f) return 0f;
        if (x < Attack) return x / Attack;

        float k = (x - Attack) / Mathf.Max(0.01f, length - Attack);
        if (k >= 1f) return 0f;

        float inv = 1f - k;
        return inv * inv;
    }

    // ---------------------------------------------------------------- KURULUM

    private void BuildCanvas()
    {
        var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
        canvasGo.transform.SetParent(transform, false);

        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        // GraphicRaycaster bilerek eklenmedi: bu katman tıklamayı hiç yakalamaz.

        var imageGo = new GameObject("Vignette", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        var rt = (RectTransform)imageGo.transform;
        rt.SetParent(canvasGo.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        texture = BuildTexture();

        image = imageGo.GetComponent<RawImage>();
        image.texture = texture;
        image.raycastTarget = false;
        color.a = 0f;
        image.color = color;
        image.enabled = false; // Nabız yokken hiç çizilmez.
    }

    /// <summary>Ortası şeffaf, kenarları dolu radyal doku (yalnızca alfa kanalı anlamlı, renk beyaz).</summary>
    private static Texture2D BuildTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ImpactVignette (runtime)",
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
                float r = Mathf.Sqrt(nx * nx + ny * ny); // 0 orta, 1 kenar ortaları, ~1.41 köşeler.
                float a = Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.40f, 1.30f, r)), 1.2f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true); // Okunamaz yap: CPU kopyası tutulmasın.
        return tex;
    }
}
