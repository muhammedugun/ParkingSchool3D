using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Ekranı kararttırarak yumuşak geçiş yapar (cilalama).
///
///  - <see cref="LoadScene"/>: karar, sahne yükle, aç. <see cref="SceneFlow"/> sahne geçişlerinde bunu kullanır.
///    İlk sahneden (Bootstrap) çıkarken ekran zaten siyah başlar ve açılır; gereksiz bekleme olmaz.
///  - <see cref="Dip"/>: kısa karar, ortada verilen işi yap (ör. sonraki seviyeyi kur), aç. Seviye "pop" etmesin diye.
///
/// Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur. Gerçek zamanlıdır (timeScale 0 olsa da çalışır).
/// Geçiş sürerken tıklamalar engellenir ve ikinci bir geçiş başlatılamaz (<see cref="IsBusy"/>).
/// </summary>
[DisallowMultipleComponent]
public class SceneFader : MonoBehaviour
{
    private const float SceneFadeOut = 0.22f;
    private const float SceneFadeIn = 0.35f;
    private const float DipFadeOut = 0.14f;
    private const float DipFadeIn = 0.25f;
    private static readonly Color FadeColor = new Color(0.04f, 0.05f, 0.08f, 1f);

    private static SceneFader _instance;

    private Canvas canvas;
    private Image overlay;
    private bool busy;

    /// <summary>Bir geçiş sürüyor mu? Sürüyorsa yeni geçiş istekleri yok sayılır.</summary>
    public static bool IsBusy => _instance != null && _instance.busy;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("SceneFader");
        DontDestroyOnLoad(go);
        go.AddComponent<SceneFader>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>Sahneyi karartarak yükler. Geçiş sürüyorsa yok sayılır.</summary>
    public static void LoadScene(string sceneName)
    {
        if (_instance == null)
        {
            SceneManager.LoadScene(sceneName);
            return;
        }
        if (_instance.busy) return;
        _instance.StartCoroutine(_instance.SceneRoutine(sceneName));
    }

    /// <summary>Kısa karartma: ortada midpoint çağrılır (ör. yeni seviye kurulur), sonra ekran açılır.</summary>
    public static void Dip(Action midpoint)
    {
        if (_instance == null)
        {
            if (midpoint != null) midpoint();
            return;
        }
        if (_instance.busy) return;
        _instance.StartCoroutine(_instance.DipRoutine(midpoint));
    }

    // ---------------------------------------------------------------- AKIŞ

    private IEnumerator SceneRoutine(string sceneName)
    {
        busy = true;
        SetVisible(true);

        // İlk sahneden çıkılıyorsa ekran zaten kapalı sayılır: bekletmeden siyaha geç.
        bool fromBootstrap = SceneManager.GetActiveScene().name == SceneFlow.BootstrapSceneName;
        if (fromBootstrap) SetAlpha(1f);
        else yield return Fade(0f, 1f, SceneFadeOut);

        SceneManager.LoadScene(sceneName);

        // Yeni sahne kurulurken (Start, seviye yükleme) ekran siyah kalır; kurulum bitince açılır.
        yield return null;
        yield return null;

        yield return Fade(1f, 0f, SceneFadeIn);

        SetVisible(false);
        busy = false;
    }

    private IEnumerator DipRoutine(Action midpoint)
    {
        busy = true;
        SetVisible(true);

        yield return Fade(0f, 1f, DipFadeOut);

        if (midpoint != null) midpoint();
        yield return null;

        yield return Fade(1f, 0f, DipFadeIn);

        SetVisible(false);
        busy = false;
    }

    private IEnumerator Fade(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            k = k * k * (3f - 2f * k); // smoothstep
            SetAlpha(Mathf.Lerp(from, to, k));
            yield return null;
        }
        SetAlpha(to);
    }

    // ---------------------------------------------------------------- GÖRÜNÜM

    private void BuildOverlay()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000; // Her şeyin üstünde.
        gameObject.AddComponent<GraphicRaycaster>(); // Geçiş sürerken tıklamaları engeller.

        var imageGo = new GameObject("Fade", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)imageGo.transform;
        rt.SetParent(transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        overlay = imageGo.GetComponent<Image>();
        overlay.raycastTarget = true;
        overlay.color = new Color(FadeColor.r, FadeColor.g, FadeColor.b, 0f);

        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (canvas != null) canvas.enabled = visible;
    }

    private void SetAlpha(float alpha)
    {
        if (overlay == null) return;
        Color c = FadeColor;
        c.a = alpha;
        overlay.color = c;
    }
}
