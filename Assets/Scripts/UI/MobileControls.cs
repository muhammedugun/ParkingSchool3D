using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Mobil dokunmatik sürüş kontrolleri: direksiyon (sol/sağ), gaz, fren/geri, el freni, kamera.
/// Arayüzü çalışma anında kendisi kurar (sprite bağımlılığı yok) ve GameInput.Touch* alanlarına yazar;
/// klavye girişi aynen çalışmaya devam eder. Yalnızca mobil cihazda (Yandex deviceType) ve araç sürülebilirken görünür.
/// HUD prefab'ında "MobileControls" çocuğu olarak durur.
/// </summary>
[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public class MobileControls : MonoBehaviour
{
    [Header("Yerleşim (1920x1080 referans birimi)")]
    [SerializeField] private float margin = 60f;
    [SerializeField] private float gap = 40f;
    [SerializeField] private float steerSize = 220f;
    [SerializeField] private float gasSize = 250f;
    [SerializeField] private float brakeSize = 220f;
    [SerializeField] private float handbrakeSize = 170f;
    [SerializeField] private float cameraSize = 130f;

    private static readonly Color Neutral = new Color(1f, 1f, 1f, 0.30f);
    private static readonly Color GasTint = new Color(0.30f, 0.85f, 0.45f, 0.38f);
    private static readonly Color BrakeTint = new Color(0.95f, 0.32f, 0.32f, 0.38f);
    private static readonly Color HandTint = new Color(1f, 0.72f, 0.20f, 0.38f);
    private static readonly Color IconColor = new Color(1f, 1f, 1f, 0.92f);

    private static Sprite circleSprite;
    private static Sprite triangleSprite;

    private CanvasGroup group;
    private Hold left, right, gas, brake, handbrake;
    private bool shown;
    private bool isMobile;
    private float nextDeviceCheck;

    private void Awake()
    {
        Build();
        SetShown(false);
    }

    private void OnDisable()
    {
        ClearOutputs();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextDeviceCheck)
        {
            // Bridge geç hazır olabilir; cihaz türü periyodik olarak yeniden okunur.
            isMobile = PlatformService.Current.IsMobileDevice;
            nextDeviceCheck = Time.unscaledTime + 0.5f;
        }

        bool want = isMobile && GameInput.DrivingActive;
        if (want != shown) SetShown(want);
        if (!shown) return;

        // Ham direksiyon (-1/0/+1). Rampa, hassasiyet eğrisi ve hıza bağlı sınır ortak girdi katmanında (CarInput > SteeringFilter).
        GameInput.TouchSteer = (right.Held ? 1f : 0f) - (left.Held ? 1f : 0f);
        GameInput.TouchThrottle = Mathf.Clamp((gas.Held ? 1f : 0f) - (brake.Held ? 1f : 0f), -1f, 1f);
        GameInput.TouchHandbrake = handbrake.Held;
    }

    private void SetShown(bool value)
    {
        shown = value;
        group.alpha = value ? 1f : 0f;
        group.blocksRaycasts = value;
        group.interactable = value;
        if (!value)
        {
            left.Release(); right.Release(); gas.Release(); brake.Release(); handbrake.Release();
            ClearOutputs();
        }
    }

    private void ClearOutputs()
    {
        GameInput.TouchSteer = 0f;
        GameInput.TouchThrottle = 0f;
        GameInput.TouchHandbrake = false;
    }

    // ------------------------------------------------------------------ arayüz kurulumu

    private void Build()
    {
        EnsureSprites();

        var rootRt = (RectTransform)transform;
        rootRt.anchorMin = Vector2.zero;
        rootRt.anchorMax = Vector2.one;
        rootRt.offsetMin = rootRt.offsetMax = Vector2.zero;

        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();

        // Güvenli alan paneli: tüm düğmeler bunun içinde, çentiklerden uzak durur.
        var safe = NewRect("SafeArea", transform);
        safe.anchorMin = Vector2.zero;
        safe.anchorMax = Vector2.one;
        safe.offsetMin = safe.offsetMax = Vector2.zero;
        safe.gameObject.AddComponent<SafeAreaFitter>();

        // Sol alt: direksiyon
        left = MakeButton("SteerLeft", safe, new Vector2(0f, 0f), new Vector2(margin, margin), steerSize, Neutral, 90f, null);
        right = MakeButton("SteerRight", safe, new Vector2(0f, 0f), new Vector2(margin + steerSize + gap, margin), steerSize, Neutral, -90f, null);

        // Sağ alt: gaz, fren/geri, el freni, kamera
        gas = MakeButton("Gas", safe, new Vector2(1f, 0f), new Vector2(-margin, margin), gasSize, GasTint, 0f, null);
        brake = MakeButton("BrakeReverse", safe, new Vector2(1f, 0f), new Vector2(-(margin + gasSize + gap), margin), brakeSize, BrakeTint, 180f, null);
        handbrake = MakeButton("Handbrake", safe, new Vector2(1f, 0f),
            new Vector2(-(margin + gasSize + gap + (brakeSize - handbrakeSize) * 0.5f), margin + brakeSize + gap), handbrakeSize, HandTint, 0f, "P");
        var cam = MakeButton("CameraToggle", safe, new Vector2(1f, 0f), new Vector2(-margin, margin + gasSize + gap), cameraSize, Neutral, 0f, "C");
        cam.Pressed += GameInput.RaiseCameraToggle;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    /// <param name="corner">Çapa ve pivot (0,0 = sol alt, 1,0 = sağ alt).</param>
    /// <param name="iconRotation">Üçgen simgenin Z dönüşü (0 yukarı, 90 sola, -90 sağa, 180 aşağı). label verilirse üçgen yerine yazı.</param>
    private Hold MakeButton(string name, Transform parent, Vector2 corner, Vector2 pos, float size, Color tint, float iconRotation, string label)
    {
        var rt = NewRect(name, parent);
        rt.anchorMin = rt.anchorMax = rt.pivot = corner;
        rt.sizeDelta = new Vector2(size, size);
        rt.anchoredPosition = pos;

        var bg = rt.gameObject.AddComponent<Image>();
        bg.sprite = circleSprite;
        bg.color = tint;
        bg.raycastTarget = true;

        if (label == null)
        {
            var icon = NewRect("Icon", rt);
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 0.5f);
            icon.sizeDelta = new Vector2(size * 0.55f, size * 0.55f);
            icon.localRotation = Quaternion.Euler(0f, 0f, iconRotation);
            var img = icon.gameObject.AddComponent<Image>();
            img.sprite = triangleSprite;
            img.color = IconColor;
            img.raycastTarget = false;
        }
        else
        {
            var t = NewRect("Label", rt);
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = t.offsetMax = Vector2.zero;
            var tmp = t.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = size * 0.5f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = IconColor;
            tmp.raycastTarget = false;
        }

        var hold = rt.gameObject.AddComponent<Hold>();
        hold.Init(bg, tint);
        return hold;
    }

    // ------------------------------------------------------------------ yardımcı sprite'lar

    private static void EnsureSprites()
    {
        if (circleSprite == null) circleSprite = MakeSprite(128, InCircle);
        if (triangleSprite == null) triangleSprite = MakeSprite(128, InTriangle);
    }

    private delegate bool Shape(float x, float y); // 0..1 normalize, sol-alt orijin

    private static bool InCircle(float x, float y)
    {
        float dx = x - 0.5f, dy = y - 0.5f;
        return dx * dx + dy * dy <= 0.25f;
    }

    private static bool InTriangle(float x, float y)
    {
        // Tepe (0.5, 0.82), taban y=0.22, x 0.15..0.85
        if (y < 0.22f || y > 0.82f) return false;
        float halfWidth = (0.82f - y) * (0.35f / 0.60f);
        return Mathf.Abs(x - 0.5f) <= halfWidth;
    }

    private static Sprite MakeSprite(int size, Shape shape)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var px = new Color32[size * size];
        const int ss = 3; // 3x3 süper örnekleme: kenarlar yumuşak
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < ss; sy++)
                    for (int sx = 0; sx < ss; sx++)
                        if (shape((x + (sx + 0.5f) / ss) / size, (y + (sy + 0.5f) / ss) / size)) hit++;
                px[y * size + x] = new Color32(255, 255, 255, (byte)(255 * hit / (ss * ss)));
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        circleSprite = null;
        triangleSprite = null;
    }

    // ------------------------------------------------------------------ basılı tutma düğmesi

    /// <summary>Çoklu dokunuşa uygun basılı-tut düğmesi. Parmak düğmeden kayınca da, parmak kalkana dek basılı sayılır.</summary>
    private class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public bool Held { get; private set; }
        public event System.Action Pressed;

        private Image bg;
        private Color baseColor;
        private int pointerId = int.MinValue;

        public void Init(Image image, Color tint)
        {
            bg = image;
            baseColor = tint;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (Held) return;
            Held = true;
            pointerId = e.pointerId;
            Visual(true);
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (Held && e.pointerId == pointerId) Release();
        }

        public void Release()
        {
            Held = false;
            pointerId = int.MinValue;
            Visual(false);
        }

        private void OnDisable()
        {
            if (Held) Release();
        }

        private void Visual(bool pressed)
        {
            if (bg == null) return;
            var c = baseColor;
            if (pressed) c.a = Mathf.Min(1f, c.a + 0.30f);
            bg.color = c;
            transform.localScale = pressed ? new Vector3(0.93f, 0.93f, 1f) : Vector3.one;
        }
    }
}
