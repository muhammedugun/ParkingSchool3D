using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Garaj araç önizlemesi (Yapılacaklar 9.2): aracı menü sahnesinden uzakta, kendi kamerasıyla bir RenderTexture'a çizer
/// ve bu bileşenin bulunduğu RawImage'da gösterir. Araç kendiliğinden yavaşça döner; oyuncu sürükleyerek çevirebilir.
///
/// Araç, menüdeki gibi yalnızca görsel kısmına indirgenir (<see cref="MenuCarDisplay.StripToVisual"/>).
/// Önizleme kamerası ve araç yalnızca ekran açıkken vardır; ekran kapanınca hepsi (RenderTexture dahil) temizlenir.
/// Işık olarak menü sahnesindeki güneş kullanılır; arka plan saydamdır, bu yüzden ekranın arka planı görünür.
/// </summary>
[RequireComponent(typeof(RawImage))]
[DisallowMultipleComponent]
public class GaragePreview : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Önizleme sahnesinin dünya konumu. Menü sahnesinden uzakta olmalı.")]
    [SerializeField] private Vector3 rigOrigin = new Vector3(0f, -1000f, 0f);

    [Range(10f, 60f)] [SerializeField] private float fieldOfView = 28f;

    [Tooltip("Kameranın aracı yukarıdan görme açısı (derece).")]
    [Range(0f, 45f)] [SerializeField] private float cameraPitch = 14f;

    [Tooltip("Aracın görüntüye sığma payı (1 = sıkı).")]
    [Range(1f, 1.6f)] [SerializeField] private float fitMargin = 1.05f;

    [Tooltip("Kendiliğinden dönme hızı (derece/sn).")]
    [SerializeField] private float autoRotateSpeed = 20f;

    [Tooltip("Sürükleme duyarlılığı (derece/piksel).")]
    [SerializeField] private float dragSensitivity = 0.45f;

    [Tooltip("Sürüklemeden sonra kendiliğinden dönmeye geri dönme süresi (sn).")]
    [SerializeField] private float resumeDelay = 1.5f;

    [SerializeField] private float startYaw = 30f;

    private RawImage image;
    private RenderTexture texture;
    private GameObject rig;
    private Camera previewCamera;
    private Transform pivot;
    private GameObject car;
    private float yaw;
    private bool dragging;
    private float lastDragTime = -100f;

    private void Awake()
    {
        image = GetComponent<RawImage>();
    }

    private void OnDisable()
    {
        Cleanup();
    }

    /// <summary>Verilen aracı önizlemede gösterir (öncekinin yerine).</summary>
    public void Show(CarData data)
    {
        if (image == null) image = GetComponent<RawImage>();
        EnsureRig();
        pivot.rotation = Quaternion.identity; // sınırlar dönmemiş araç üzerinden hesaplansın

        if (car != null) DestroyImmediate(car);
        car = null;

        if (data == null || data.Model == null) return;

        // Pasif kap: araç aktifleşmeden temizlenir, oyun scriptleri hiç çalışmaz.
        var holder = new GameObject("CarHolder");
        holder.SetActive(false);
        holder.transform.SetParent(pivot, false);

        GameObject instance = Instantiate(data.Model, holder.transform);
        instance.name = data.Model.name;
        MenuCarDisplay.StripToVisual(instance);

        instance.transform.SetParent(pivot, false);
        instance.transform.localPosition = Vector3.zero;
        instance.transform.localRotation = Quaternion.identity;
        Destroy(holder);
        car = instance;

        // Aracı yatayda kendi merkezine göre döndür ve kamerayı sığacak şekilde yerleştir.
        if (!TryGetBounds(instance, out Bounds bounds)) return;

        Vector3 shift = new Vector3(bounds.center.x - pivot.position.x, 0f, bounds.center.z - pivot.position.z);
        instance.transform.localPosition = -shift;

        // Araç yatay bir daire içinde döndüğü için yatay yarıçapa göre sığdır; yükseklik ve derinlik payı eklenir.
        float radius = Mathf.Sqrt(bounds.extents.x * bounds.extents.x + bounds.extents.z * bounds.extents.z);
        float tanHalf = Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
        float aspect = texture != null ? (float)texture.width / texture.height : 1.2f;
        float neededHalfHeight = radius * Mathf.Sin(cameraPitch * Mathf.Deg2Rad) + bounds.extents.y;
        float distance = (Mathf.Max(neededHalfHeight / tanHalf, radius / (tanHalf * aspect)) + radius * 0.35f) * fitMargin;
        Vector3 target = new Vector3(pivot.position.x, bounds.center.y, pivot.position.z);
        Vector3 offset = Quaternion.Euler(cameraPitch, 0f, 0f) * (Vector3.back * distance);
        previewCamera.transform.position = target + offset;
        previewCamera.transform.rotation = Quaternion.LookRotation(target - previewCamera.transform.position, Vector3.up);

        yaw = startYaw;
        pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private void Update()
    {
        if (pivot == null || car == null) return;
        if (dragging || Time.unscaledTime - lastDragTime < resumeDelay) return;

        yaw += autoRotateSpeed * Time.unscaledDeltaTime;
        pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // ---------------------------------------------------------------- SÜRÜKLEME

    public void OnBeginDrag(PointerEventData eventData)
    {
        dragging = true;
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (pivot == null) return;
        yaw -= eventData.delta.x * dragSensitivity;
        pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        dragging = false;
        lastDragTime = Time.unscaledTime;
    }

    // ---------------------------------------------------------------- KURULUM

    private void EnsureRig()
    {
        if (rig != null) return;

        RectTransform rt = (RectTransform)transform;
        float aspect = rt.rect.height > 1f ? rt.rect.width / rt.rect.height : 4f / 3f;
        const int height = 720;
        int width = Mathf.Max(64, Mathf.RoundToInt(height * aspect));

        texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = "GaragePreviewTexture",
            antiAliasing = 4
        };
        texture.Create();
        image.texture = texture;
        image.color = Color.white;

        rig = new GameObject("GaragePreviewRig");
        rig.transform.position = rigOrigin;

        var pivotGo = new GameObject("Pivot");
        pivotGo.transform.SetParent(rig.transform, false);
        pivot = pivotGo.transform;

        var camGo = new GameObject("PreviewCamera");
        camGo.transform.SetParent(rig.transform, false);
        previewCamera = camGo.AddComponent<Camera>();
        previewCamera.clearFlags = CameraClearFlags.SolidColor;
        previewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        previewCamera.fieldOfView = fieldOfView;
        previewCamera.nearClipPlane = 0.1f;
        previewCamera.farClipPlane = 60f;
        previewCamera.allowHDR = false;
        previewCamera.targetTexture = texture;
    }

    private void Cleanup()
    {
        if (rig != null) Destroy(rig);
        rig = null;
        pivot = null;
        previewCamera = null;
        car = null;

        if (image != null) image.texture = null;
        if (texture != null)
        {
            texture.Release();
            Destroy(texture);
            texture = null;
        }
    }

    private static bool TryGetBounds(GameObject root, out Bounds bounds)
    {
        bounds = new Bounds();
        bool any = false;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }
}
