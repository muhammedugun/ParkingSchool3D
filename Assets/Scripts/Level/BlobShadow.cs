using UnityEngine;

/// <summary>Sahte gölgenin şekli: yuvarlak (ağaç, çalı, koni) ya da yumuşak köşeli dikdörtgen (araç, bina, duvar).</summary>
public enum BlobShadowShape
{
    Round = 0,
    Box = 1
}

/// <summary>
/// Sahte (blob) gölge (Yapılacaklar 4.5). Nesnenin altına, zemine yatık, yumuşak kenarlı koyu bir kare koyar.
/// Gerçek zamanlı gölge yerine kullanılır: WebGL'de ucuzdur ve seviye prefab olarak yüklendiği için pişirilmiş
/// (baked) ışık haritası kullanılamaz.
///
/// Nasıl çalışır:
///  - Gölge nesnenin çocuğu DEĞİLDİR. Çalışma anında "BlobShadows" adlı ortak bir kapsayıcının altında oluşur;
///    prefab'a kaydedilmez. Böylece LevelPiece sınırları, CollisionFeedback'in yanıp sönme listesi ve
///    seviye parçalarının kendi renderer sayımı etkilenmez.
///  - Boyut, nesnenin mesh'lerinin yerel uzaydaki tabanından (X ve Z) hesaplanır. Bu yüzden araç dönük doğsa bile
///    gölge şişmez. Gölge yalnızca nesnenin yönüne (yaw) uyar; araç yatsa ya da ön kısmı kalksa da zeminde düz kalır.
///  - Rigidbody'si olan (kinematik olmayan) nesnelerde gölge nesneyi takip eder (araç, koni). Rigidbody uyuyorsa
///    güncelleme yapılmaz. Diğerlerinde gölge bir kez yerleştirilir.
///  - Gölge, sahnedeki güneşin (RenderSettings.sun) yatay yönüne doğru nesne yüksekliğiyle orantılı hafifçe kayar.
///  - Nesne kapanırsa (SetActive(false), seviye silinirken) gölge de kapanır; nesne yok olunca gölge de yok olur.
///
/// Materyaller Resources/BlobShadow/ altındadır. Menü: Parking School > Level > Build Blob Shadows.
/// </summary>
[DisallowMultipleComponent]
public class BlobShadow : MonoBehaviour
{
    private const string ResourceFolder = "BlobShadow/";
    private const string ContainerName = "BlobShadows";

    [SerializeField] private BlobShadowShape shape = BlobShadowShape.Box;

    [Tooltip("Gölge boyutu = nesnenin taban boyutu x bu çarpan.")]
    [Min(0.1f)] [SerializeField] private float sizeScale = 1.25f;

    [Tooltip("Gölgenin zeminden yüksekliği (metre). Zemin ve çizgilerle titreşmemesi için küçük bir değer.")]
    [Min(0f)] [SerializeField] private float groundHeight = 0.02f;

    [Tooltip("Gölgenin güneşin tersi yönünde kayması = nesne yüksekliği x bu değer.")]
    [Range(0f, 1f)] [SerializeField] private float sunOffset = 0.2f;

    [Tooltip("Güneş kaymasının üst sınırı (metre).")]
    [Min(0f)] [SerializeField] private float maxSunOffset = 1.5f;

    private static readonly RaycastHit[] groundHits = new RaycastHit[16];
    private const float RayStartAboveCenter = 0.4f;
    private const float RayLength = 12f;
    
private static Mesh sharedQuad;
    private static Transform container;
    private static Material roundMaterial;
    private static Material boxMaterial;

    private Transform shadow;
    private Rigidbody body;
    private bool follows;
    private Vector3 localCenter;
    private Vector2 worldSize;
    private Vector3 shift;
    private bool hiddenByOwner;
    private bool hasXRange;
    private float xMin;
    private float xMax;


    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void Configure(BlobShadowShape newShape, float newSizeScale)
    {
        shape = newShape;
        sizeScale = Mathf.Max(0.1f, newSizeScale);
    }

    /// <summary>Rigidbody'si olmayan ya da kinematik olan ama çalışma anında hareket eden nesneler (ör. MovingCarPath) için:
    /// gölge her karede nesneyi takip eder.</summary>
    public void SetFollowing(bool value)
    {
        follows = value;
        if (value) body = null;
        if (follows && shadow != null) Place();
    }

    /// <summary>Nesne görünmez olduğunda (renderer'lar kapalıyken) gölgeyi de gizler ya da gösterir.</summary>
    public void SetShadowVisible(bool visible)
    {
        hiddenByOwner = !visible;
        if (shadow == null) return;
        if (visible && follows) Place();
        shadow.gameObject.SetActive(visible && isActiveAndEnabled);
    }

/// <summary>Gölgenin yerel X aralığını (nesne uzayı) çalışma anında geçersiz kılar. Hareketli parçası olan nesneler (örn. MovingBarrier) gölgesini parçayla birlikte büyütüp küçültmek için kullanır.</summary>
    public void SetLocalXRange(float minX, float maxX)
    {
        hasXRange = true;
        xMin = Mathf.Min(minX, maxX);
        xMax = Mathf.Max(minX, maxX);
        if (shadow == null) return;
        ApplyXRange();
        Place();
    }

    private void ApplyXRange()
    {
        if (!hasXRange) return;
        float scaleX = Mathf.Abs(transform.lossyScale.x);
        localCenter.x = (xMin + xMax) * 0.5f;
        worldSize.x = Mathf.Max(0.01f, (xMax - xMin) * scaleX * sizeScale);
    }


    private void Awake()
    {
        Build();
    }

    private void OnEnable()
    {
        if (shadow == null) return;
        shadow.gameObject.SetActive(!hiddenByOwner);
        if (follows) Place();
    }

    private void OnDisable()
    {
        if (shadow != null) shadow.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        DestroyShadow();
    }

    private void LateUpdate()
    {
        if (!follows || shadow == null) return;
        if (body != null && body.IsSleeping()) return;
        Place();
    }

    /// <summary>Gölgeyi baştan kurar (boyut, şekil ya da nesne değiştiyse).</summary>
    public void Build()
    {
        DestroyShadow();

        if (!TryGetLocalBounds(out Bounds bounds)) return;

        Material material = LoadMaterial(shape);
        if (material == null)
        {
            Debug.LogWarning("BlobShadow: Materyal bulunamadı (Resources/" + ResourceFolder + "). " +
                             "Parking School > Level > Build Blob Shadows menüsünü çalıştır.", this);
            return;
        }

        Vector3 scale = transform.lossyScale;
        worldSize = new Vector2(Mathf.Abs(bounds.size.x * scale.x), Mathf.Abs(bounds.size.z * scale.z)) * sizeScale;
        localCenter = new Vector3(bounds.center.x, 0f, bounds.center.z);
        ApplyXRange();


        shift = Vector3.zero;
        Light sun = RenderSettings.sun;
        if (sun != null)
        {
            Vector3 dir = sun.transform.forward;
            var flat = new Vector3(dir.x, 0f, dir.z);
            if (flat.sqrMagnitude > 1e-4f)
            {
                float height = Mathf.Abs(bounds.size.y * scale.y);
                shift = flat.normalized * Mathf.Min(height * sunOffset, maxSunOffset);
            }
        }

        body = GetComponent<Rigidbody>();
        follows = body != null && !body.isKinematic;

        var go = new GameObject("Shadow_" + name);
        go.transform.SetParent(GetContainer(), false);
        go.AddComponent<MeshFilter>().sharedMesh = GetQuad();

        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

        shadow = go.transform;
        Place();
        shadow.gameObject.SetActive(isActiveAndEnabled && !hiddenByOwner);
    }

private void Place()
    {
        Vector3 center = transform.TransformPoint(localCenter);
        float y = FindGroundY(center) + groundHeight;
        shadow.SetPositionAndRotation(
            new Vector3(center.x + shift.x, y, center.z + shift.z),
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        shadow.localScale = new Vector3(worldSize.x, 1f, worldSize.y);
    }

    /// <summary>Nesnenin hemen altındaki zemin yüksekliği (üst kat, rampa vb.). Kendi collider'larını ve trigger'ları yok sayar; zemin bulunamazsa 0.</summary>
    private float FindGroundY(Vector3 center)
    {
        Vector3 origin = new Vector3(center.x, center.y + RayStartAboveCenter, center.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, RayLength,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        float groundY = 0f;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                groundY = hit.point.y;
            }
        }
        return groundY;
    }

    private void DestroyShadow()
    {
        if (shadow == null) return;
        if (Application.isPlaying) Destroy(shadow.gameObject);
        else DestroyImmediate(shadow.gameObject);
        shadow = null;
    }

    /// <summary>Nesnenin tüm mesh'lerinin yerel uzaydaki (dönüşten bağımsız) sınırı.</summary>
    private bool TryGetLocalBounds(out Bounds result)
    {
        result = new Bounds();
        bool found = false;
        Matrix4x4 toLocal = transform.worldToLocalMatrix;

        foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null || filter.GetComponent<MeshRenderer>() == null) continue;

            Bounds mb = filter.sharedMesh.bounds;
            Matrix4x4 m = toLocal * filter.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(
                    (i & 1) == 0 ? -1f : 1f,
                    (i & 2) == 0 ? -1f : 1f,
                    (i & 4) == 0 ? -1f : 1f));
                Vector3 p = m.MultiplyPoint3x4(corner);

                if (!found)
                {
                    result = new Bounds(p, Vector3.zero);
                    found = true;
                }
                else
                {
                    result.Encapsulate(p);
                }
            }
        }

        return found;
    }

    private static Material LoadMaterial(BlobShadowShape s)
    {
        if (s == BlobShadowShape.Round)
        {
            if (roundMaterial == null) roundMaterial = Resources.Load<Material>(ResourceFolder + "BlobShadow_Round");
            return roundMaterial;
        }

        if (boxMaterial == null) boxMaterial = Resources.Load<Material>(ResourceFolder + "BlobShadow_Box");
        return boxMaterial;
    }

    private static Transform GetContainer()
    {
        if (container == null) container = new GameObject(ContainerName).transform;
        return container;
    }

    /// <summary>1x1 metre, XZ düzleminde yatan, yüzü yukarı bakan kare.</summary>
    private static Mesh GetQuad()
    {
        if (sharedQuad != null) return sharedQuad;

        sharedQuad = new Mesh { name = "BlobShadowQuad" };
        sharedQuad.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f)
        };
        sharedQuad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        sharedQuad.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        sharedQuad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        sharedQuad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        sharedQuad.RecalculateBounds();
        return sharedQuad;
    }
}
