using UnityEngine;

/// <summary>
/// Ortak direksiyon süzgeci: klavye (-1/0/+1) ve dokunmatik (düğme veya kaydırıcı) ham direksiyon girişini
/// tek bir "his"e çevirir. CarInput üzerinde durur; Inspector'dan ayarlanır. Böylece iki girdi türü de aynı hissi verir.
///
/// Sıra: ham hedef -> rampa (basınca açılma / bırakınca merkeze dönme) -> hassasiyet eğrisi -> hıza bağlı sınır.
/// Varsayılan rampa değerleri eski CarController direksiyon yumuşatmasıyla aynıdır (3 / 5 / 5).
/// </summary>
[System.Serializable]
public class SteeringFilter
{
    [Header("Tepki hızı (tam kilit / saniye)")]
    [Tooltip("Direksiyonun tuşa basılıyken tam kilide ulaşma hızı. 3 = ~0.33 sn.")]
    [Min(0.1f)] public float riseSpeed = 3f;

    [Tooltip("Tuş bırakılınca (veya girdi azalınca) direksiyonun merkeze dönme hızı. 5 = ~0.2 sn.")]
    [Min(0.1f)] public float centerReturnSpeed = 5f;

    [Tooltip("Direksiyon bir yöndeyken ters yöne basınca geçiş hızı.")]
    [Min(0.1f)] public float crossSpeed = 5f;

    [Header("Hassasiyet eğrisi")]
    [Tooltip("1 = doğrusal. Büyük değer = merkez civarında daha hassas (ince park manevrası), tam kilide doğru hızlı artar.")]
    [Range(1f, 2.5f)] public float responseExponent = 1.25f;

    [Header("Hıza bağlı direksiyon sınırı")]
    [Tooltip("Bu hızın (km/s) altında direksiyon sınırı yoktur (tam kilit).")]
    [Min(0f)] public float limitStartKmh = 15f;

    [Tooltip("Bu hızda (km/s) ve üstünde sınır tam güce ulaşır.")]
    [Min(1f)] public float limitFullKmh = 50f;

    [Tooltip("Tam sınırda ulaşılabilen en büyük direksiyon oranı (1 = sınır yok). Yüksek hızda ani dönüşü önler.")]
    [Range(0.2f, 1f)] public float highSpeedLimit = 0.6f;

    private float value;

    /// <summary>Rampa sonrası, eğri ve sınır öncesi direksiyon değeri (-1..1).</summary>
    public float RampedValue => value;

    /// <summary>Durumu sıfırlar (araç sürülemezken veya seviye yeniden başlarken).</summary>
    public void Reset()
    {
        value = 0f;
    }

    /// <summary>Hıza bağlı sınır çarpanı (1 = sınır yok, highSpeedLimit = tam sınır).</summary>
    public float SpeedLimitFactor(float speedKmh)
    {
        float t = Mathf.InverseLerp(limitStartKmh, Mathf.Max(limitFullKmh, limitStartKmh + 1f), Mathf.Abs(speedKmh));
        t = t * t * (3f - 2f * t);
        return Mathf.Lerp(1f, highSpeedLimit, t);
    }

    /// <summary>
    /// Bir adım ilerletir.
    /// </summary>
    /// <param name="target">Ham hedef direksiyon (-1 sol, +1 sağ).</param>
    /// <param name="speedKmh">Araç hızı (km/s).</param>
    /// <param name="dt">Süre (sn).</param>
    /// <returns>CarController'a verilecek direksiyon (-1..1).</returns>
    public float Step(float target, float speedKmh, float dt)
    {
        target = Mathf.Clamp(target, -1f, 1f);

        float rate;
        if (Mathf.Abs(target) < 0.01f) rate = centerReturnSpeed;
        else if (value * target < 0f) rate = crossSpeed;
        else if (Mathf.Abs(target) < Mathf.Abs(value)) rate = centerReturnSpeed; // kaydırıcıda parmak merkeze gelirken
        else rate = riseSpeed;

        value = Mathf.MoveTowards(value, target, rate * Mathf.Max(0f, dt));

        float shaped = Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), responseExponent);
        return shaped * SpeedLimitFactor(speedKmh);
    }
}
