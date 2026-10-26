using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Buz üstünde sürerken görsel geri bildirim (cilalama).
///
///  - Arka tekerleklerden buz sisi ve küçük parlak kristal kırıntıları çıkar. Şiddet, buz tutuşu ve araç hızıyla artar.
///  - Araç buz üstünde kayarken ekranın altında küçük bir kar tanesi ikonu belirir ve hafifçe nabız atar.
///
/// Bu bileşen sahneye ya da araç prefab'ına elle konmaz: <see cref="IceZone"/>, araç ilk kez buza girince ekler.
/// Buz algısı <see cref="CarController.SurfaceGrip"/> değerinden gelir (1 = normal zemin, küçük = buz).
/// Parçacık materyalleri <see cref="ParticleLibrary"/> içindendir; ikon kodla çizilir, ek dosya gerekmez.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarController))]
public class CarIceEffects : MonoBehaviour
{
    [Header("Buz algısı")]
    [Tooltip("Tutuş bunun altına inince buz sayılır (1 = normal zemin).")]
    [Range(0.5f, 1f)] [SerializeField] private float iceStartGrip = 0.97f;

    [Tooltip("Tutuş bu değere inince buz etkisi tam sayılır.")]
    [Range(0.1f, 0.95f)] [SerializeField] private float iceFullGrip = 0.8f;

    [Tooltip("Araç bu hızın (m/s) altındayken kırıntı çıkmaz ve ikon görünmez.")]
    [Min(0f)] [SerializeField] private float minSpeed = 1f;

    [Tooltip("Kırıntının tam şiddete ulaştığı hız (m/s).")]
    [Min(0.5f)] [SerializeField] private float fullSpeed = 8f;

    [Header("Parçacıklar")]
    [Tooltip("Tam şiddette saniyede çıkan sis parçacığı (her tekerlek için).")]
    [Min(1f)] [SerializeField] private float mistRate = 18f;

    [Tooltip("Tam şiddette saniyede çıkan kristal parçacığı (her tekerlek için).")]
    [Min(1f)] [SerializeField] private float crystalRate = 26f;

    [Tooltip("Parçacık kaynağı tekerlek merkezinden bu kadar aşağıdadır (m).")]
    [Min(0f)] [SerializeField] private float groundOffset = 0.28f;

    [Header("Ekran ikonu")]
    [Tooltip("İkonun ekranın altından yüksekliği (referans çözünürlükte piksel).")]
    [SerializeField] private float iconHeight = 150f;

    [Tooltip("İkon kutusunun boyutu (referans çözünürlükte piksel).")]
    [Min(32f)] [SerializeField] private float iconSize = 96f;

    private static readonly Color MistColor = new Color(0.84f, 0.95f, 1f, 1f);
    private static readonly Color CrystalColor = new Color(0.92f, 0.98f, 1f, 1f);
    private static readonly Color BadgeColor = new Color(0.05f, 0.14f, 0.24f, 0.75f);
    private static readonly Color FlakeColor = new Color(0.78f, 0.94f, 1f, 1f);

    private static Sprite circleSprite;
    private static Sprite flakeSprite;

    private CarController car;
    private Rigidbody body;
    private ParticleSystem[] mist = new ParticleSystem[0];
    private ParticleSystem[] crystals = new ParticleSystem[0];

    private GameObject iconRoot;
    private CanvasGroup iconGroup;
    private RectTransform iconRect;

    private float intensity;     // 0-1, yumuşatılmış (parçacıklar)
    private float iconAlpha;

    private void Awake()
    {
        car = GetComponent<CarController>();
        body = GetComponent<Rigidbody>();

        BuildParticles();
        BuildIcon();
    }

    private void OnDisable()
    {
        SetRates(0f, 0f);
        if (iconGroup != null) iconGroup.alpha = 0f;
        intensity = 0f;
        iconAlpha = 0f;
    }

    private void OnDestroy()
    {
        if (iconRoot != null) Destroy(iconRoot);
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        float ice = Mathf.InverseLerp(iceStartGrip, iceFullGrip, car.SurfaceGrip);
        float speed = body != null ? Vector3.ProjectOnPlane(body.linearVelocity, transform.up).magnitude : 0f;
        bool moving = speed > minSpeed && car.IsGrounded && Time.timeScale > 0f;

        float speedFactor = Mathf.InverseLerp(minSpeed, fullSpeed, speed);
        float target = moving ? ice * Mathf.Lerp(0.35f, 1f, speedFactor) : 0f;
        intensity = Mathf.MoveTowards(intensity, target, 5f * dt);

        SetRates(intensity * mistRate, intensity * crystalRate);
        UpdateIcon(dt, moving && ice > 0.3f);
    }

    // ---------------------------------------------------------------- PARÇACIKLAR

    private void BuildParticles()
    {
        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null) return;

        Transform left = transform.Find("Wheels/Wheel_RL");
        Transform right = transform.Find("Wheels/Wheel_RR");

        var mistList = new System.Collections.Generic.List<ParticleSystem>(2);
        var crystalList = new System.Collections.Generic.List<ParticleSystem>(2);

        if (left == null && right == null)
        {
            AddSystems(transform, Vector3.zero, lib, mistList, crystalList);
        }
        else
        {
            Vector3 offset = Vector3.down * groundOffset;
            if (left != null) AddSystems(left, offset, lib, mistList, crystalList);
            if (right != null) AddSystems(right, offset, lib, mistList, crystalList);
        }

        mist = mistList.ToArray();
        crystals = crystalList.ToArray();
    }

    private void AddSystems(Transform parent, Vector3 offset, ParticleLibrary lib,
        System.Collections.Generic.List<ParticleSystem> mistList, System.Collections.Generic.List<ParticleSystem> crystalList)
    {
        if (lib.SmokeMaterial != null) mistList.Add(BuildMist(parent, lib.SmokeMaterial, offset));
        Material sparkle = lib.SparkMaterial != null ? lib.SparkMaterial : lib.SmokeMaterial;
        if (sparkle != null) crystalList.Add(BuildCrystals(parent, sparkle, offset));
    }

    private static ParticleSystem BuildMist(Transform parent, Material material, Vector3 offset)
    {
        ParticleSystem ps = ParticleFactory.Create("IceMist", parent, offset, material);

        var main = ps.main;
        main.maxParticles = 40;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = MistColor;
        main.gravityModifier = -0.02f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.1f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(0.4f, 0.1f));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.5f));

        ps.Play();
        return ps;
    }

    private static ParticleSystem BuildCrystals(Transform parent, Material material, Vector3 offset)
    {
        ParticleSystem ps = ParticleFactory.Create("IceCrystals", parent, offset, material);

        var main = ps.main;
        main.maxParticles = 50;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = CrystalColor;
        main.gravityModifier = 0.8f;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 35f;
        shape.radius = 0.08f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // Yukarı doğru.

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(0.95f, 0.05f));

        ps.Play();
        return ps;
    }

    private void SetRates(float mistValue, float crystalValue)
    {
        for (int i = 0; i < mist.Length; i++)
        {
            if (mist[i] == null) continue;
            var emission = mist[i].emission;
            emission.rateOverTime = mistValue;
        }
        for (int i = 0; i < crystals.Length; i++)
        {
            if (crystals[i] == null) continue;
            var emission = crystals[i].emission;
            emission.rateOverTime = crystalValue;
        }
    }

    // ---------------------------------------------------------------- EKRAN İKONU

    private void BuildIcon()
    {
        iconRoot = new GameObject("IceIndicator");

        var canvas = iconRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = iconRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        iconGroup = iconRoot.AddComponent<CanvasGroup>();
        iconGroup.alpha = 0f;
        iconGroup.interactable = false;
        iconGroup.blocksRaycasts = false;

        var badge = new GameObject("Badge", typeof(RectTransform), typeof(Image));
        iconRect = (RectTransform)badge.transform;
        iconRect.SetParent(iconRoot.transform, false);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0f);
        iconRect.pivot = new Vector2(0.5f, 0.5f);
        iconRect.anchoredPosition = new Vector2(0f, iconHeight);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);

        var badgeImage = badge.GetComponent<Image>();
        badgeImage.sprite = GetCircleSprite();
        badgeImage.color = BadgeColor;
        badgeImage.raycastTarget = false;

        var flake = new GameObject("Snowflake", typeof(RectTransform), typeof(Image));
        var flakeRect = (RectTransform)flake.transform;
        flakeRect.SetParent(iconRect, false);
        flakeRect.anchorMin = flakeRect.anchorMax = new Vector2(0.5f, 0.5f);
        flakeRect.pivot = new Vector2(0.5f, 0.5f);
        flakeRect.anchoredPosition = Vector2.zero;
        flakeRect.sizeDelta = new Vector2(iconSize * 0.7f, iconSize * 0.7f);

        var flakeImage = flake.GetComponent<Image>();
        flakeImage.sprite = GetFlakeSprite();
        flakeImage.color = FlakeColor;
        flakeImage.raycastTarget = false;
    }

    private void UpdateIcon(float dt, bool show)
    {
        if (iconGroup == null) return;

        iconAlpha = Mathf.MoveTowards(iconAlpha, show ? 1f : 0f, 6f * dt);
        iconGroup.alpha = iconAlpha;

        if (iconAlpha > 0f)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 6f);
            float pop = Mathf.Lerp(0.8f, 1f, iconAlpha);   // Belirirken hafif büyür.
            iconRect.localScale = Vector3.one * (pulse * pop);
        }
    }

    // ---------------------------------------------------------------- İKON ÇİZİMİ (kodla)

    private static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;

        const int size = 96;
        var pixels = new Color32[size * size];
        float c = (size - 1) * 0.5f;
        float radius = size * 0.5f - 1f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                byte a = (byte)(Mathf.Clamp01(radius - d) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        circleSprite = MakeSprite(pixels, size);
        return circleSprite;
    }

    private static Sprite GetFlakeSprite()
    {
        if (flakeSprite != null) return flakeSprite;

        const int size = 96;
        float c = (size - 1) * 0.5f;
        float arm = size * 0.46f;
        const float halfWidth = 1.6f;

        // Altı kol; her kolda iki çift yan dal (kar tanesi).
        var segments = new System.Collections.Generic.List<Vector4>(30);
        for (int k = 0; k < 6; k++)
        {
            float ang = k * Mathf.PI / 3f;
            Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            segments.Add(new Vector4(c, c, c + dir.x * arm, c + dir.y * arm));

            float[] along = { 0.45f, 0.72f };
            float[] length = { 0.34f, 0.22f };
            for (int b = 0; b < along.Length; b++)
            {
                Vector2 basePoint = new Vector2(c, c) + dir * (arm * along[b]);
                for (int side = -1; side <= 1; side += 2)
                {
                    float bAng = ang + side * Mathf.PI / 3f;
                    Vector2 bDir = new Vector2(Mathf.Cos(bAng), Mathf.Sin(bAng));
                    Vector2 end = basePoint + bDir * (arm * length[b]);
                    segments.Add(new Vector4(basePoint.x, basePoint.y, end.x, end.y));
                }
            }
        }

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float best = float.MaxValue;
                for (int s = 0; s < segments.Count; s++)
                {
                    Vector4 seg = segments[s];
                    float d = DistanceToSegment(x, y, seg.x, seg.y, seg.z, seg.w);
                    if (d < best) best = d;
                }
                byte a = (byte)(Mathf.Clamp01(halfWidth + 0.75f - best) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        flakeSprite = MakeSprite(pixels, size);
        return flakeSprite;
    }

    private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax, aby = by - ay;
        float len2 = abx * abx + aby * aby;
        float t = len2 > 0f ? Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / len2) : 0f;
        float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static Sprite MakeSprite(Color32[] pixels, int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
