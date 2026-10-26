using System;
using UnityEngine;

/// <summary>
/// Park sonrası kamera "nefes verme" eğrisi (game feel). Kameranın kendisini oynatmaz; yalnızca 0..1 arası bir
/// "zoom-in miktarı" üretir. Kamera bunu kendi birimine çevirir (3. kişi kamerada FOV derecesi, kuş bakışında yükseklik metresi).
///
/// Eğri üç evreden oluşur ve her evre yumuşak (smoothstep) başlar ve biter, yani hızda sıçrama olmaz:
///  1) Zoom-in:  0 → 1, yavaşça. Gerilim bırakılır, kamera hafifçe araca yaklaşır.
///  2) Bekleme:  1'de kısa süre durur.
///  3) Bırakma:  1 → 0, yavaşça normal görüşe döner.
///
/// Gerçek zamanlıdır (unscaled): park kutlamasının ağır çekiminde de süre değişmez. Kamera, oyun duraklatıldığında
/// (Time.timeScale = 0) <see cref="Tick"/> çağırmaz, bu yüzden nefes de duraklar.
/// </summary>
[Serializable]
public class ParkBreath
{
    [Tooltip("Zoom-in'in tepeye çıkış süresi (sn). Büyük değer = daha yavaş, daha 'derin' nefes.")]
    [Min(0.05f)] [SerializeField] private float zoomInSeconds = 0.9f;

    [Tooltip("Zoom-in tepesinde bekleme süresi (sn).")]
    [Min(0f)] [SerializeField] private float holdSeconds = 0.25f;

    [Tooltip("Kameranın normal görüşe geri dönme süresi (sn).")]
    [Min(0.05f)] [SerializeField] private float releaseSeconds = 1.5f;

    private float timer = -1f;

    /// <summary>Anlık zoom-in miktarı: 0 = normal görüş, 1 = tam zoom-in.</summary>
    public float Amount { get; private set; }

    /// <summary>Nefes şu an sürüyor mu?</summary>
    public bool IsPlaying => timer >= 0f;

    /// <summary>Nefesi baştan başlatır.</summary>
    public void Play()
    {
        timer = 0f;
        Amount = 0f;
    }

    /// <summary>Nefesi hemen keser ve kamerayı normal görüşe döndürür (seviye yeniden başlarken, mod değişirken).</summary>
    public void Cancel()
    {
        timer = -1f;
        Amount = 0f;
    }

    /// <summary>Eğriyi dt saniye ilerletir. Kamera her karede çağırır.</summary>
    public void Tick(float dt)
    {
        if (timer < 0f) return;

        timer += dt;
        float t = timer;

        if (t < zoomInSeconds)
        {
            Amount = Smooth(t / zoomInSeconds);
            return;
        }
        t -= zoomInSeconds;

        if (t < holdSeconds)
        {
            Amount = 1f;
            return;
        }
        t -= holdSeconds;

        if (t < releaseSeconds)
        {
            Amount = 1f - Smooth(t / releaseSeconds);
            return;
        }

        Cancel();
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }
}
