using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Çarpma geri bildirimi (Yapılacaklar 3.4). <see cref="CarCollisionTracker"/> bir çarpmayı saydığında:
///  1) Çarpılan nesne kısa süre yanıp söner (renk tonu, MaterialPropertyBlock ile; materyal dosyalarına dokunulmaz).
///  2) Kamera, çarpma şiddetine göre sarsılır (<see cref="CameraShake"/>).
///  3) Ses ve parçacık sistemleri için yer tutucu olaylar tetiklenir (<see cref="SoundRequested"/>, <see cref="ParticlesRequested"/>).
///
/// Araç kökünde, CarCollisionTracker ile aynı nesnede durmalıdır.
///
/// Yanıp sönme hangi renderer'lara uygulanır:
///  - Çarpılan collider'ın Rigidbody'si varsa onun altındaki, yoksa collider'ın kendi altındaki MeshRenderer'lar.
///  - Hiç renderer yoksa (collider ayrı bir alt nesnedeyse) en fazla 3 üst seviyeye çıkılır.
///  - Bulunan renderer sayısı maxFlashRenderers'ı aşarsa (ör. tüm seviye kökü) yanıp sönme atlanır; yanlışlıkla bütün seviye kırmızıya dönmesin.
///
/// URP için _BaseColor, built-in shader'lar için _Color özelliği kullanılır. İkisini de taşımayan materyaller atlanır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarCollisionTracker))]
public class CollisionFeedback : MonoBehaviour
{
    [Header("Kamera sarsıntısı")]
    [SerializeField] private bool shakeCamera = true;

    [Tooltip("Boş bırakılırsa sahnedeki ilk CameraShake otomatik bulunur.")]
    [SerializeField] private CameraShake cameraShake;

    [Tooltip("Hafif çarpmada sarsıntı gücü (0..1).")]
    [Range(0f, 1f)] [SerializeField] private float lightShake = 0.25f;

    [Tooltip("Orta çarpmada sarsıntı gücü (0..1).")]
    [Range(0f, 1f)] [SerializeField] private float mediumShake = 0.5f;

    [Tooltip("Şiddetli çarpmada sarsıntı gücü (0..1).")]
    [Range(0f, 1f)] [SerializeField] private float heavyShake = 0.9f;

    [Tooltip("Sarsıntının sönme süresi (sn).")]
    [Min(0.05f)] [SerializeField] private float shakeDuration = 0.35f;

    [Header("Çarpılan nesnenin yanıp sönmesi")]
    [SerializeField] private bool flashHitObject = true;

    [Tooltip("Yanıp sönerken nesnenin geçeceği renk.")]
    [SerializeField] private Color flashColor = new Color(1f, 0.15f, 0.15f, 1f);

    [Tooltip("Yanıp sönme renginin ne kadar baskın olacağı (0 = hiç, 1 = tamamen flashColor).")]
    [Range(0f, 1f)] [SerializeField] private float flashStrength = 0.85f;

    [Tooltip("Kaç kez yanıp söneceği.")]
    [Min(1)] [SerializeField] private int blinkCount = 3;

    [Tooltip("Yanık ve normal hâlin her birinin süresi (sn). Toplam süre = blinkCount x 2 x bu değer. Çarpma bekleme süresinden (1 sn) kısa kalmalı.")]
    [Min(0.02f)] [SerializeField] private float blinkInterval = 0.08f;

    [Tooltip("Bir nesne için bundan fazla renderer bulunursa yanıp sönme uygulanmaz.")]
    [Min(1)] [SerializeField] private int maxFlashRenderers = 24;

    // --- Yer tutucu olaylar -------------------------------------------------------------------

    /// <summary>
    /// Sayılan her çarpmada tetiklenir. Ses sistemi (Aşama 7.3) buna abone olur: info.severity ve info.other ile
    /// şiddete ve nesne türüne göre çarpma sesi seçilir. Şimdilik dinleyen yoktur.
    /// </summary>
    public static event Action<CarCollisionInfo> SoundRequested;

    /// <summary>
    /// Sayılan her çarpmada tetiklenir. Parçacık sistemi (<see cref="ParticleEffects"/>, 7.5) buna abone olur: info.point ve
    /// info.normal ile çarpma kıvılcımı ve tozu oluşturulur.
    /// </summary>
    public static event Action<CarCollisionInfo> ParticlesRequested;

    // Domain reload kapalıyken eski abonelikler sızmasın.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SoundRequested = null;
        ParticlesRequested = null;
    }

    // --- İç yapı --------------------------------------------------------------------------------

    private const int MaxClimbLevels = 3;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private sealed class FlashEntry
    {
        public Renderer renderer;
        public int materialIndex;
        public int colorId;
        public Color baseColor;
        public MaterialPropertyBlock original;
    }

    private sealed class ActiveFlash
    {
        public List<FlashEntry> entries;
        public Coroutine routine;
    }

    private readonly Dictionary<Transform, ActiveFlash> activeFlashes = new Dictionary<Transform, ActiveFlash>();
    private readonly List<Renderer> rendererBuffer = new List<Renderer>();
    private MaterialPropertyBlock scratch;
    private CarCollisionTracker tracker;

    private void Awake()
    {
        tracker = GetComponent<CarCollisionTracker>();
        scratch = new MaterialPropertyBlock();
    }

    private void OnEnable()
    {
        if (tracker == null) tracker = GetComponent<CarCollisionTracker>();
        tracker.CollisionCounted += OnCollisionCounted;
    }

    private void OnDisable()
    {
        if (tracker != null) tracker.CollisionCounted -= OnCollisionCounted;
        RestoreAll();
    }

    private void OnCollisionCounted(CarCollisionInfo info)
    {
        if (shakeCamera) DoShake(info.severity);
        if (flashHitObject && info.other != null) StartFlash(info.other);

        SoundRequested?.Invoke(info);
        ParticlesRequested?.Invoke(info);
    }

    // --- Kamera sarsıntısı -------------------------------------------------------------------------

    private void DoShake(CollisionSeverity severity)
    {
        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake == null) return;

        float strength;
        switch (severity)
        {
            case CollisionSeverity.Heavy: strength = heavyShake; break;
            case CollisionSeverity.Medium: strength = mediumShake; break;
            default: strength = lightShake; break;
        }

        cameraShake.Shake(strength, shakeDuration);
    }

    // --- Yanıp sönme ---------------------------------------------------------------------------------

    private void StartFlash(Collider other)
    {
        Transform root = CollectFlashRenderers(other);
        if (root == null) return;

        // Aynı nesne zaten yanıp sönüyorsa önce onu orijinal hâline döndür, sonra baştan başlat.
        if (activeFlashes.TryGetValue(root, out ActiveFlash existing))
        {
            StopFlash(root, existing);
        }

        List<FlashEntry> entries = BuildEntries(rendererBuffer);
        if (entries.Count == 0) return;

        var flash = new ActiveFlash { entries = entries };
        activeFlashes[root] = flash;
        flash.routine = StartCoroutine(FlashRoutine(root, flash));
    }

    private IEnumerator FlashRoutine(Transform root, ActiveFlash flash)
    {
        var wait = new WaitForSeconds(blinkInterval);
        for (int i = 0; i < blinkCount; i++)
        {
            ApplyFlashColor(flash.entries);
            yield return wait;
            Restore(flash.entries);
            yield return wait;
        }

        activeFlashes.Remove(root);
    }

    private void StopFlash(Transform root, ActiveFlash flash)
    {
        if (flash.routine != null) StopCoroutine(flash.routine);
        Restore(flash.entries);
        activeFlashes.Remove(root);
    }

    private void RestoreAll()
    {
        foreach (KeyValuePair<Transform, ActiveFlash> pair in activeFlashes)
        {
            if (pair.Value.routine != null) StopCoroutine(pair.Value.routine);
            Restore(pair.Value.entries);
        }
        activeFlashes.Clear();
    }

    /// <summary>Çarpılan collider'a ait renderer'ları rendererBuffer'a doldurur ve ait oldukları kök Transform'u döndürür.</summary>
    private Transform CollectFlashRenderers(Collider other)
    {
        rendererBuffer.Clear();

        Transform t = other.attachedRigidbody != null ? other.attachedRigidbody.transform : other.transform;
        for (int depth = 0; t != null && depth < MaxClimbLevels; depth++, t = t.parent)
        {
            rendererBuffer.Clear();
            t.GetComponentsInChildren(false, rendererBuffer);

            // Yalnızca mesh renderer'lar: parçacık, trail, line renderer'ları dışarıda bırak.
            for (int i = rendererBuffer.Count - 1; i >= 0; i--)
            {
                Renderer r = rendererBuffer[i];
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) rendererBuffer.RemoveAt(i);
            }

            if (rendererBuffer.Count == 0) continue;

            if (rendererBuffer.Count > maxFlashRenderers)
            {
                rendererBuffer.Clear();
                return null;
            }

            return t;
        }

        rendererBuffer.Clear();
        return null;
    }

    private List<FlashEntry> BuildEntries(List<Renderer> renderers)
    {
        var entries = new List<FlashEntry>();
        for (int r = 0; r < renderers.Count; r++)
        {
            Renderer renderer = renderers[r];
            if (renderer == null) continue;

            Material[] mats = renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material mat = mats[i];
                if (mat == null) continue;

                int colorId;
                if (mat.HasProperty(BaseColorId)) colorId = BaseColorId;
                else if (mat.HasProperty(ColorId)) colorId = ColorId;
                else continue;

                var original = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(original, i);

                entries.Add(new FlashEntry
                {
                    renderer = renderer,
                    materialIndex = i,
                    colorId = colorId,
                    baseColor = original.HasColor(colorId) ? original.GetColor(colorId) : mat.GetColor(colorId),
                    original = original
                });
            }
        }
        return entries;
    }

    private void ApplyFlashColor(List<FlashEntry> entries)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            FlashEntry e = entries[i];
            if (e.renderer == null) continue;

            // Mevcut property block'taki diğer değerleri koru, yalnızca rengi değiştir.
            e.renderer.GetPropertyBlock(scratch, e.materialIndex);
            scratch.SetColor(e.colorId, Color.Lerp(e.baseColor, flashColor, flashStrength));
            e.renderer.SetPropertyBlock(scratch, e.materialIndex);
        }
    }

    private static void Restore(List<FlashEntry> entries)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            FlashEntry e = entries[i];
            if (e.renderer == null) continue;
            e.renderer.SetPropertyBlock(e.original, e.materialIndex);
        }
    }
}
