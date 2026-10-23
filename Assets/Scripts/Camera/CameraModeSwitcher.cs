using UnityEngine;

/// <summary>
/// İki kamera (3. kişi / kuş bakışı) arasında geçişi yönetir.
///
/// - C tuşu (GameInput.CameraTogglePressed) modu değiştirir.
/// - Seçim PlayerPrefs'e yazılır ve oyun açıldığında geri yüklenir (varsayılan: 3. kişi).
/// - Aynı kamera objesindeki FollowCamera ve TopDownCamera'dan yalnızca biri aktif olur.
/// - Hedef (araç) LevelManager tarafından <see cref="SetTarget"/> ile verilir, iki kameraya birden iletilir.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(1000)] // Kameralar konumlarını LateUpdate'te hesaplar; geçiş harmanı onlardan sonra çalışır.
[RequireComponent(typeof(FollowCamera))]
[RequireComponent(typeof(TopDownCamera))]
public class CameraModeSwitcher : MonoBehaviour
{
    public enum Mode
    {
        ThirdPerson = 0,
        TopDown = 1
    }

    /// <summary>PlayerPrefs anahtarı. Kayıt sistemi (8.1) bu anahtarı okuyabilir.</summary>
    public const string PrefsKey = "CameraMode";

    [Tooltip("Kayıtlı seçim yokken kullanılacak kamera.")]
    [SerializeField] private Mode defaultMode = Mode.ThirdPerson;

    [Tooltip("3. kişi ve kuş bakışı arasındaki yumuşak geçişin süresi (sn). 0 = anında geçiş.")]
    [Min(0f)] [SerializeField] private float transitionDuration = 0.35f;

    private bool blending;
    private float blendTime;
    private Vector3 blendStartPosition;
    private Quaternion blendStartRotation;


    private FollowCamera followCamera;
    private TopDownCamera topDownCamera;
    private Mode currentMode;
    private bool acquired;

    public Mode CurrentMode => currentMode;

    /// <summary>Kamera modu değiştiğinde (UI / ayarlar ekranı için).</summary>
    public event System.Action<Mode> ModeChanged;

    private void Awake()
    {
        followCamera = GetComponent<FollowCamera>();
        topDownCamera = GetComponent<TopDownCamera>();
        currentMode = LoadMode();
    }

    private void OnEnable()
    {
        if (!acquired)
        {
            GameInput.Acquire();
            acquired = true;
        }
        GameInput.CameraTogglePressed += Toggle;
        ApplyMode(false);
    }

    private void OnDisable()
    {
        GameInput.CameraTogglePressed -= Toggle;
        blending = false;
        if (acquired)
        {
            GameInput.Release();
            acquired = false;
        }
    }

    /// <summary>Hedef aracı iki kameraya da verir.</summary>
public void SetTarget(Transform newTarget, bool snap = true)
    {
        blending = false; // Yeni araç doğdu: geçişi iptal et, kamera yeni araca anında otursun.
        followCamera.SetTarget(newTarget, snap && currentMode == Mode.ThirdPerson);
        topDownCamera.SetTarget(newTarget, snap && currentMode == Mode.TopDown);
    }

    public void Toggle()
    {
        SetMode(currentMode == Mode.ThirdPerson ? Mode.TopDown : Mode.ThirdPerson);
    }

public void SetMode(Mode mode)
    {
        if (mode == currentMode) return;

        // Yeni kamera etkinleşince konumu anında kendi yerine koyar; bu yüzden eski konum ÖNCE kaydedilir.
        Vector3 startPosition = transform.position;
        Quaternion startRotation = transform.rotation;

        currentMode = mode;
        PlayerPrefs.SetInt(PrefsKey, (int)currentMode);
        PlayerPrefs.Save();
        ApplyMode(true);

        if (transitionDuration > 0.001f)
        {
            blendStartPosition = startPosition;
            blendStartRotation = startRotation;
            blendTime = 0f;
            blending = true;
        }

        ModeChanged?.Invoke(currentMode);
    }

private void LateUpdate()
    {
        if (!blending) return;

        // Aktif kamera bu karede hedef konumu zaten hesapladı; eski konumdan oraya yumuşakça geçilir.
        blendTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(blendTime / transitionDuration);
        if (t >= 1f) { blending = false; return; }

        float eased = t * t * (3f - 2f * t); // smoothstep
        transform.SetPositionAndRotation(
            Vector3.Lerp(blendStartPosition, transform.position, eased),
            Quaternion.Slerp(blendStartRotation, transform.rotation, eased));
    }


    /// <summary>Kayıtlı modu okur, geçersizse varsayılanı döner (ayarlar ekranı da kullanabilir).</summary>
    public Mode LoadMode()
    {
        int saved = PlayerPrefs.GetInt(PrefsKey, (int)defaultMode);
        return System.Enum.IsDefined(typeof(Mode), saved) ? (Mode)saved : defaultMode;
    }

    private void ApplyMode(bool snapToTarget)
    {
        bool third = currentMode == Mode.ThirdPerson;

        // Hedef iki kamerada da aynı olsun: aktif olanın hedefini diğerine kopyala.
        Transform target = followCamera.Target != null ? followCamera.Target : topDownCamera.Target;
        if (target != null)
        {
            if (followCamera.Target != target) followCamera.SetTarget(target, false);
            if (topDownCamera.Target != target) topDownCamera.SetTarget(target, false);
        }

        followCamera.enabled = third;
        topDownCamera.enabled = !third;

        // enabled = true olunca OnEnable içinde Snap çalışır; kamera yeni modda anında yerine oturur.
        if (snapToTarget && target != null)
        {
            if (third) followCamera.Snap(); else topDownCamera.Snap();
        }
    }
}
