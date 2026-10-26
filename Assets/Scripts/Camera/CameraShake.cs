using UnityEngine;

/// <summary>
/// Kamera sarsıntısı. Çarpma sisteminden (3.3 / 3.4) <see cref="Shake"/> ile tetiklenecek.
///
/// - Hangi kamera modu aktif olursa olsun çalışır (3. kişi veya kuş bakışı).
/// - Kameralar her karede transformu mutlak olarak hesaplayıp yazar. Bu script daha SONRA çalışır
///   (DefaultExecutionOrder) ve üstüne küçük bir ofset ekler. Ofset birikmez, sarsıntı bitince kamera kendiliğinden eski yerinde olur.
/// - "Trauma" modeli: şiddet 0..1 arası eklenir, zamanla azalır. Sarsıntı şiddeti trauma^2 ile artar,
///   yani hafif temas hafif, sert çarpma belirgin sarsar. Perlin noise ile yumuşak, titremeyen hareket verir.
/// - Time.timeScale = 0 iken sarsıntı durur (ofset uygulanmaz).
/// </summary>
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class CameraShake : MonoBehaviour
{
    [Header("Sarsıntı gücü (trauma = 1 iken)")]
    [Tooltip("En büyük konum sapması (m).")]
    [Min(0f)] [SerializeField] private float maxPositionOffset = 0.35f;

    [Tooltip("En büyük yatay eksen dönmesi (derece).")]
    [Min(0f)] [SerializeField] private float maxRollAngle = 2.5f;

    [Tooltip("Sarsıntının titreşim hızı (Hz civarı). Büyük değer = daha sert titreme.")]
    [Min(0.1f)] [SerializeField] private float frequency = 22f;

    [Header("Varsayılan")]
    [Tooltip("Shake() süre vermeden çağrılırsa kullanılacak süre (sn).")]
    [Min(0.05f)] [SerializeField] private float defaultDuration = 0.35f;

    [Header("FOV vuruşu (3. kişi kamerada)")]
    [Tooltip("Shake(1.0) çağrısında görüş açısına geçici eklenen en büyük derece. 0 = kapalı.")]
    [Min(0f)] [SerializeField] private float maxFovPunch = 3.5f;

    [Tooltip("FOV vuruşunun sönme hızı (1/sn). Büyük değer = daha çabuk söner.")]
    [Min(0.1f)] [SerializeField] private float fovPunchDecay = 7f;

    private float fovPunch;

    /// <summary>Kameranın o an eklemesi gereken geçici FOV (derece). FollowCamera okur.</summary>
    public float FovPunch => fovPunch;

    private float trauma;
    private float decayPerSecond;
    private float seed;

    /// <summary>Şu an sarsıntı var mı.</summary>
    public bool IsShaking => trauma > 0.001f;

    private void Awake()
    {
        seed = Random.value * 100f;
    }

    /// <summary>
    /// Kamerayı sarsar.
    /// strength: 0..1 (0.2 hafif temas, 0.5 orta, 1.0 sert çarpma).
    /// duration: sarsıntının sönme süresi (sn). Negatifse varsayılan süre kullanılır.
    /// Sarsıntı sürerken tekrar çağrılırsa güçler birikir (üst sınır 1).
    /// </summary>
    public void Shake(float strength, float duration = -1f)
    {
        if (duration <= 0f) duration = defaultDuration;
        strength = Mathf.Clamp01(strength);
        if (strength <= 0f) return;

        trauma = Mathf.Clamp01(trauma + strength);
        fovPunch = Mathf.Max(fovPunch, strength * maxFovPunch);
        // Mevcut trauma'yı verilen sürede sıfıra indirecek hız; yeni çağrı daha hızlı sönmeyi gerektiriyorsa onu al.
        decayPerSecond = Mathf.Max(decayPerSecond, trauma / duration);
    }

    /// <summary>Sarsıntıyı hemen durdurur (seviye yeniden başlarken vb.).</summary>
    public void Stop()
    {
        trauma = 0f;
        decayPerSecond = 0f;
        fovPunch = 0f;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        if (fovPunch > 0.001f) fovPunch *= Mathf.Exp(-fovPunchDecay * dt); else fovPunch = 0f;
        if (trauma <= 0f) return;

        float intensity = trauma * trauma;
        float t = Time.time * frequency;

        // Perlin 0..1 döner; -1..1'e çevir. Her eksen için farklı kayma.
        float x = (Mathf.PerlinNoise(seed, t) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(seed + 10f, t) - 0.5f) * 2f;
        float z = (Mathf.PerlinNoise(seed + 20f, t) - 0.5f) * 2f;
        float roll = (Mathf.PerlinNoise(seed + 30f, t) - 0.5f) * 2f;

        Vector3 localOffset = new Vector3(x, y, z) * (maxPositionOffset * intensity);
        transform.position += transform.TransformDirection(localOffset);
        transform.rotation *= Quaternion.Euler(0f, 0f, roll * maxRollAngle * intensity);

        trauma = Mathf.Max(0f, trauma - decayPerSecond * dt);
        if (trauma <= 0f) decayPerSecond = 0f;
    }
}
