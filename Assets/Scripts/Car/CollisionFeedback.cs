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

    [Tooltip("Çarpma hızı (m/s) bu değere ulaşınca hız çarpanı en yüksek olur.")]
    [Min(0.1f)] [SerializeField] private float speedForMaxShake = 8f;

    [Tooltip("Sarsıntı gücü, şiddet sınıfı içinde çarpma hızına göre bu aralıkta çarpılır (x = yavaş, y = hızlı).")]
    [SerializeField] private Vector2 shakeSpeedScale = new Vector2(0.8f, 1.2f);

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

    [Header("Vuruş hissi (hit stop)")]
    [Tooltip("Orta/ağır çarpmada zamanı gerçek zamanla çok kısa süre neredeyse durdurur.")]
    [SerializeField] private bool hitStop = true;

    [Tooltip("Orta çarpmada donma süresi (ms, gerçek zaman). 0 = bu şiddette hit stop yok.")]
    [Range(0f, 150f)] [SerializeField] private float mediumHitStopMs = 40f;

    [Tooltip("Ağır çarpmada donma süresi (ms, gerçek zaman).")]
    [Range(0f, 150f)] [SerializeField] private float heavyHitStopMs = 70f;

    [Tooltip("Donma sırasındaki timeScale. Tam 0 yapma: motor sesi 0'ı duraklatma sayar.")]
    [Range(0.01f, 0.5f)] [SerializeField] private float hitStopTimeScale = 0.05f;

    [Header("Çarpma vignette'i")]
    [Tooltip("Çarpmada ekran kenarlarında kısa kırmızı nabız (hafif/orta/ağır şiddete göre).")]
    [SerializeField] private bool impactVignette = true;

    [Header("Çarpılan nesneyi itme")]
    [Tooltip("Koni gibi hafif dinamik nesneler çarpma yönünde ek bir itme, hafif sıçrama ve devrilme alır.")]
    [SerializeField] private bool pushHitObjects = true;

    [Tooltip("Bu hızın (m/s) altındaki temaslarda itme ve sallanma olmaz.")]
    [Min(0f)] [SerializeField] private float reactMinImpactSpeed = 0.7f;

    [Tooltip("Bu kütleden (kg) ağır dinamik nesneler itilmez (başka araç, ağır engel).")]
    [Min(0.1f)] [SerializeField] private float pushMaxMass = 20f;

    [Tooltip("Nesneye eklenen hız = çarpma hızı x bu çarpan (m/s); aşağıdaki aralıkla sınırlanır.")]
    [Min(0f)] [SerializeField] private float pushSpeedFactor = 0.4f;

    [Tooltip("Eklenen hızın alt ve üst sınırı (m/s).")]
    [SerializeField] private Vector2 pushSpeedRange = new Vector2(0.6f, 3.5f);

    [Tooltip("Eklenen hızın ne kadarı yukarı doğru (hafif sıçrama).")]
    [Range(0f, 1f)] [SerializeField] private float pushHop = 0.35f;

    [Tooltip("Devirme: eklenen hız başına açısal hız (rad/sn). Büyük değer = daha çabuk devrilir.")]
    [Min(0f)] [SerializeField] private float pushTopple = 2.2f;

    [Tooltip("Aynı nesneye iki itme arasındaki en kısa süre (sn). Sürtünürken sürekli itmeyi önler.")]
    [Min(0f)] [SerializeField] private float pushCooldown = 0.35f;

    [Header("Yumuşak dekor (çalı, çiçek)")]
    [Tooltip("Statik ve ceza vermeyen çalı/çiçek, çarpmada eğilip yaylanır (yalnızca görsel).")]
    [SerializeField] private bool wobbleSoftDecor = true;

    [Tooltip("Adında bu sözcüklerden biri geçen dekorlar yaylanır.")]
    [SerializeField] private string[] softDecorKeywords = { "Bush", "Flowers" };

    [Tooltip("Adında bu sözcüklerden biri geçen dekorlar yaylanmaz (ör. çalı + kaya).")]
    [SerializeField] private string[] softDecorExclude = { "Rock" };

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
    private readonly Dictionary<int, float> lastPush = new Dictionary<int, float>();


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
        HitStop.Cancel(); // Araç kapanırken zaman donuk kalmasın.
    }

private void OnCollisionCounted(CarCollisionInfo info)
    {
        if (shakeCamera) DoShake(info);
        if (flashHitObject && info.other != null) StartFlash(info.other);
        if (impactVignette) ImpactVignette.Pulse(info.severity);

        SoundRequested?.Invoke(info);
        ParticlesRequested?.Invoke(info);

        // Hit stop en sona: olay dinleyicileri normal zaman ölçeğini görsün.
        if (hitStop) DoHitStop(info);
    }

    // --- Hit stop ----------------------------------------------------------------------------------

    private void DoHitStop(CarCollisionInfo info)
    {
        float ms;
        switch (info.severity)
        {
            case CollisionSeverity.Heavy: ms = heavyHitStopMs; break;
            case CollisionSeverity.Medium: ms = mediumHitStopMs; break;
            default: return; // Hafif çarpmada donma yok.
        }

        HitStop.Trigger(ms / 1000f, hitStopTimeScale);
    }

    // --- Çarpılan nesnenin tepkisi (itme, yaylanma) -----------------------------------------------
    // Ceza sayılan çarpmalardan bağımsızdır: çalı gibi ceza vermeyen nesneler de tepki verir.

    private void OnCollisionEnter(Collision collision)
    {
        if (!pushHitObjects && !wobbleSoftDecor) return;
        if (collision.contactCount == 0) return;

        Collider other = collision.collider;
        if (other == null || other.transform.IsChildOf(transform)) return;

        ContactPoint contact = collision.GetContact(0);
        Vector3 normal = contact.normal;
        if (Mathf.Abs(normal.y) > 0.7f) return; // Zemin ve eğim: tepki yok.

        float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
        if (impact < reactMinImpactSpeed) return;

        // İtme yönü: araçtan nesneye, yatay. Normalin işareti iki yönde de gelebilir; nesne tarafına bakanı seç.
        Vector3 toOther = other.bounds.center - transform.position;
        toOther.y = 0f;
        Vector3 dir = new Vector3(normal.x, 0f, normal.z);
        if (dir.sqrMagnitude < 1e-4f) dir = toOther;
        if (Vector3.Dot(dir, toOther) < 0f) dir = -dir;
        if (dir.sqrMagnitude < 1e-4f) return;
        dir.Normalize();

        Rigidbody body = other.attachedRigidbody;
        if (body != null)
        {
            if (pushHitObjects) PushBody(body, dir, impact);
        }
        else if (wobbleSoftDecor)
        {
            WobbleSoftDecor(other, dir, impact);
        }
    }

    /// <summary>Hafif dinamik nesneye (koni) çarpma yönünde ek hız, hafif sıçrama ve devrilme verir.</summary>
    private void PushBody(Rigidbody body, Vector3 dir, float impact)
    {
        if (body.isKinematic || body.mass > pushMaxMass) return;

        int id = body.GetInstanceID();
        float now = Time.time;
        if (lastPush.TryGetValue(id, out float last) && now - last < pushCooldown) return;
        if (lastPush.Count > 64) lastPush.Clear();
        lastPush[id] = now;

        float dv = Mathf.Clamp(impact * pushSpeedFactor, pushSpeedRange.x, pushSpeedRange.y);
        body.AddForce(dir * dv + Vector3.up * (dv * pushHop), ForceMode.VelocityChange);

        // Devirme: üst kısım itme yönüne doğru yatar (eksen = yukarı x yön). Hafif rastgele dönüş doğallık katar.
        Vector3 axis = Vector3.Cross(Vector3.up, dir);
        body.AddTorque(axis * (dv * pushTopple) + Vector3.up * UnityEngine.Random.Range(-1.5f, 1.5f), ForceMode.VelocityChange);
    }

    /// <summary>Statik, ceza vermeyen yumuşak dekoru (çalı, çiçek) görsel olarak yaylandırır.</summary>
    private void WobbleSoftDecor(Collider other, Vector3 dir, float impact)
    {
        if (other.GetComponentInParent<IgnoreCollisionPenalty>() == null) return;

        LevelPiece piece = other.GetComponentInParent<LevelPiece>();
        Transform root = piece != null ? piece.transform : other.transform;
        if (!IsSoftDecor(root.name)) return;

        SoftHitWobble.Bump(root, dir, impact);
    }

    private bool IsSoftDecor(string objectName)
    {
        if (softDecorExclude != null)
        {
            for (int i = 0; i < softDecorExclude.Length; i++)
            {
                string k = softDecorExclude[i];
                if (!string.IsNullOrEmpty(k) && objectName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return false;
            }
        }

        if (softDecorKeywords != null)
        {
            for (int i = 0; i < softDecorKeywords.Length; i++)
            {
                string k = softDecorKeywords[i];
                if (!string.IsNullOrEmpty(k) && objectName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
        }

        return false;
    }

    // --- Kamera sarsıntısı -------------------------------------------------------------------------

    private void DoShake(CarCollisionInfo info)
    {
        if (cameraShake == null) cameraShake = FindFirstObjectByType<CameraShake>();
        if (cameraShake == null) return;

        float strength;
        switch (info.severity)
        {
            case CollisionSeverity.Heavy: strength = heavyShake; break;
            case CollisionSeverity.Medium: strength = mediumShake; break;
            default: strength = lightShake; break;
        }

        strength *= Mathf.Lerp(shakeSpeedScale.x, shakeSpeedScale.y, Mathf.Clamp01(info.impactSpeed / speedForMaxShake));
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
