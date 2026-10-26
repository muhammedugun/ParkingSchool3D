using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Park başarısı kutlaması (cilalama): aracın iki yanından konfeti patlar, oyun kısa süre ağır çekimde akar,
/// kamera hafifçe vurulur. Bitince seviye sonu ekranı açılır.
///
/// - Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur (ParticleEffects gibi).
/// - Konfeti tek bir parçacık sistemiyle çıkar (Emit); materyal ParticleLibrary'deki duman materyalinin kopyasıdır,
///   dokusu düz beyazdır, bu yüzden renkli dikdörtgen kâğıt parçaları görünür. Ekstra asset gerekmez.
/// - Ağır çekim yalnızca Time.timeScale'i geçici düşürür. Oyuncu o sırada duraklatmışsa (timeScale 0) dokunmaz.
/// - <see cref="Cancel"/> ile (R ile yeniden başlatma, ekran kapanması) zaman normale döner ve konfeti silinir.
/// </summary>
[DisallowMultipleComponent]
public class ParkCelebration : MonoBehaviour
{
    private static ParkCelebration _instance;

    // Ayarlar
    private const float SlowScale = 0.2f;
    private const float SlowHoldSeconds = 0.5f;   // Gerçek süre (sn): bu kadar ağır çekimde kalınır.
    private const float RampBackSeconds = 0.35f;  // Gerçek süre (sn): sonra normal hıza yumuşakça dönülür.
    private const int ConfettiBase = 30;
    private const int ConfettiPerStar = 25;
    private const float PerfectExtraSeconds = 0.55f;   // Gerçek süre (sn): mükemmel parkta "Mükemmel!" afişi tek başına görünsün.
    private const float PerfectConfettiScale = 1.6f;
    private static readonly Color GoldColor = new Color(1f, 0.84f, 0.25f, 1f);

    private static readonly Color[] Palette =
    {
        new Color(1f, 0.30f, 0.35f, 1f),
        new Color(1f, 0.85f, 0.25f, 1f),
        new Color(0.35f, 0.90f, 0.45f, 1f),
        new Color(0.35f, 0.65f, 1f, 1f),
        new Color(0.75f, 0.45f, 1f, 1f),
        new Color(1f, 0.60f, 0.25f, 1f)
    };

    private ParticleSystem confetti;
    private ParticleSystem sparkles;
    private float extraSeconds;
    private Material confettiMaterial;
    private Coroutine routine;
    private Action finished;
    private bool slowActive;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("ParkCelebration");
        DontDestroyOnLoad(go);
        go.AddComponent<ParkCelebration>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            CancelInternal();
            _instance = null;
        }
        if (confettiMaterial != null) Destroy(confettiMaterial);
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>
    /// Kutlamayı başlatır. Bitince onFinished çağrılır (kutlama kurulamazsa hemen çağrılır).
    /// car: konfetinin çıkacağı araç (null olabilir). stars: kazanılan yıldız, konfeti miktarını belirler.
    /// </summary>
    public static void Play(Transform car, int stars, Action onFinished)
    {
        Play(car, stars, false, 0, onFinished);
    }

    /// <summary>
    /// Mükemmel park destekli sürüm. perfect true ise: daha çok (kısmen altın) konfeti, ekstra parıltı,
    /// güçlü kamera vuruşu ve "Mükemmel!" afişi (<see cref="ParkFeedback"/>); sonuç ekranı afişten sonra açılır.
    /// perfectBonus afişte para bonusu olarak gösterilir (0 ise gösterilmez).
    /// </summary>
    public static void Play(Transform car, int stars, bool perfect, int perfectBonus, Action onFinished)
    {
        if (_instance == null)
        {
            if (onFinished != null) onFinished();
            return;
        }
        _instance.Begin(car, stars, perfect, perfectBonus, onFinished);
    }

    /// <summary>Kutlamayı iptal eder: zaman normale döner, konfeti silinir, bekleyen olay çağrılmaz.</summary>
    public static void Cancel()
    {
        if (_instance != null) _instance.CancelInternal();
    }

    // ---------------------------------------------------------------- AKIŞ

    private void Begin(Transform car, int stars, bool perfect, int perfectBonus, Action onFinished)
    {
        CancelInternal();
        finished = onFinished;
        extraSeconds = perfect ? PerfectExtraSeconds : 0f;

        if (car != null)
        {
            EmitConfetti(car, stars, perfect);
            if (perfect) EmitPerfectSparkles(car);
            ShakeCamera(perfect);
        }

        if (perfect) ParkFeedback.ShowPerfect(perfectBonus);

        if (Time.timeScale > 0f)
        {
            Time.timeScale = SlowScale;
            slowActive = true;
        }

        routine = StartCoroutine(CelebrationRoutine());
    }

    private IEnumerator CelebrationRoutine()
    {
        float total = SlowHoldSeconds + RampBackSeconds + extraSeconds;
        float t = 0f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;

            // Oyuncu duraklattıysa (timeScale 0) dokunma; devam edince kaldığımız yerden sürer.
            if (slowActive && Time.timeScale > 0f)
            {
                float k = t <= SlowHoldSeconds ? 0f : Mathf.Clamp01((t - SlowHoldSeconds) / RampBackSeconds);
                k = k * k * (3f - 2f * k);
                Time.timeScale = Mathf.Lerp(SlowScale, 1f, k);
            }
            yield return null;
        }

        if (slowActive && Time.timeScale > 0f) Time.timeScale = 1f;
        slowActive = false;
        routine = null;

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

        if (slowActive)
        {
            if (Time.timeScale > 0f) Time.timeScale = 1f;
            slowActive = false;
        }

        finished = null;
        if (confetti != null) confetti.Clear(true);
        if (sparkles != null) sparkles.Clear(true);
        extraSeconds = 0f;
    }

    private static void ShakeCamera(bool perfect)
    {
        CameraShake shake = FindFirstObjectByType<CameraShake>();
        if (shake != null) shake.Shake(perfect ? 0.18f : 0.12f, perfect ? 0.4f : 0.3f);
    }

    // ---------------------------------------------------------------- KONFETİ

    private void EmitConfetti(Transform car, int stars, bool perfect)
    {
        if (!EnsureConfetti()) return;

        int count = ConfettiBase + ConfettiPerStar * Mathf.Clamp(stars, 1, 3);
        if (perfect) count = Mathf.RoundToInt(count * PerfectConfettiScale);
        Vector3 center = car.position + Vector3.up * 1.2f;
        Vector3 right = Vector3.ProjectOnPlane(car.right, Vector3.up).normalized;
        Vector3 forward = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
        if (right.sqrMagnitude < 0.01f) right = Vector3.right;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;

        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float side = (i % 2 == 0) ? -1f : 1f;
            Vector3 origin = center + right * side * 1.4f + UnityEngine.Random.insideUnitSphere * 0.3f;
            Vector3 dir = (Vector3.up
                           + right * side * UnityEngine.Random.Range(0.1f, 0.7f)
                           + forward * UnityEngine.Random.Range(-0.4f, 0.4f)).normalized;

            float w = UnityEngine.Random.Range(0.14f, 0.24f);
            emit.position = origin;
            emit.velocity = dir * UnityEngine.Random.Range(6f, 11f);
            emit.startLifetime = UnityEngine.Random.Range(2.2f, 3.4f);
            emit.startSize3D = new Vector3(w, w * 0.55f, 1f);
            emit.startColor = perfect && i % 3 == 0 ? GoldColor : Palette[UnityEngine.Random.Range(0, Palette.Length)];
            emit.rotation = UnityEngine.Random.Range(0f, 360f);
            confetti.Emit(emit, 1);
        }
    }

    /// <summary>Mükemmel parkta aracın çevresinden yukarı süzülen altın parıltılar (toplamalı karışım).</summary>
    private void EmitPerfectSparkles(Transform car)
    {
        if (!EnsureSparkles()) return;

        const int count = 44;
        Vector3 center = car.position + Vector3.up * 0.15f;
        var emit = new ParticleSystem.EmitParams();
        for (int i = 0; i < count; i++)
        {
            float angle = (i + UnityEngine.Random.value) / count * Mathf.PI * 2f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            emit.position = center + radial * UnityEngine.Random.Range(1.2f, 2.4f);
            emit.velocity = radial * UnityEngine.Random.Range(0.3f, 1.2f) + Vector3.up * UnityEngine.Random.Range(1.5f, 4f);
            emit.startLifetime = UnityEngine.Random.Range(0.9f, 1.5f);
            emit.startSize = UnityEngine.Random.Range(0.18f, 0.38f);
            emit.startColor = UnityEngine.Random.value < 0.3f ? Color.white : GoldColor;
            sparkles.Emit(emit, 1);
        }
    }

    private bool EnsureSparkles()
    {
        if (sparkles != null) return true;

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SparkMaterial == null) return false;

        sparkles = ParticleFactory.Create("PerfectSparkles", transform, Vector3.zero, lib.SparkMaterial);

        var main = sparkles.main;
        main.maxParticles = 150;
        main.startLifetime = 1.2f;
        main.startSpeed = 0f;
        main.startSize = 0.3f;
        main.gravityModifier = -0.1f; // Hafifçe yukarı süzülür.
        main.startColor = Color.white;

        var emission = sparkles.emission;
        emission.enabled = false; // Yalnızca elle Emit.

        // Önce büyür, sonra küçülüp söner.
        var size = sparkles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0f)));

        var color = sparkles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(1f, 0.1f));

        sparkles.Play();
        return true;
    }

    private bool EnsureConfetti()
    {
        if (confetti != null) return true;

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SmokeMaterial == null) return false;

        if (confettiMaterial == null)
        {
            confettiMaterial = new Material(lib.SmokeMaterial) { name = "Confetti (runtime)" };
            confettiMaterial.mainTexture = Texture2D.whiteTexture;
        }

        confetti = ParticleFactory.Create("ParkConfetti", transform, Vector3.zero, confettiMaterial);

        var main = confetti.main;
        main.maxParticles = 250;
        main.startLifetime = 3f;
        main.startSpeed = 0f;
        main.startSize3D = true;
        main.startSizeX = 0.2f;
        main.startSizeY = 0.11f;
        main.startSizeZ = 1f;
        main.gravityModifier = 1f;
        main.startColor = Color.white;

        var emission = confetti.emission;
        emission.enabled = false; // Yalnızca elle Emit.

        // Hızlı fırlar, sonra yavaş yavaş süzülür (en çok hız zamanla düşer).
        var limit = confetti.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, 14f), new Keyframe(0.25f, 4f), new Keyframe(1f, 2f)));
        limit.dampen = 0.12f;

        // Kâğıt gibi dönerken kenarından görünme (genişlik periyodik küçülüp büyür).
        var size = confetti.sizeOverLifetime;
        size.enabled = true;
        size.separateAxes = true;
        size.x = new ParticleSystem.MinMaxCurve(1f, FlipCurve(0.4f), FlipCurve(0.27f));
        size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
        size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));

        var rot = confetti.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-5f, 5f);

        var color = confetti.colorOverLifetime;
        color.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(g);

        confetti.Play();
        return true;
    }

    private static AnimationCurve FlipCurve(float period)
    {
        var curve = new AnimationCurve();
        float half = period * 0.5f;
        bool open = true;
        for (float t = 0f; t <= 1.0001f; t += half)
        {
            curve.AddKey(new Keyframe(Mathf.Min(t, 1f), open ? 1f : 0.12f));
            open = !open;
        }
        return curve;
    }
}
