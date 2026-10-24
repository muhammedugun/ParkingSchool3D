#if UNITY_EDITOR
/// <summary>E3: 'ramp x z [yaw] [h=1.2] [y0=0]' satırı. (x, z) rampanın alt ucunun orta noktası, yaw 0/90/180/270 (0 = +Z yönüne çıkar).
/// Rampa 4 m genişliğinde, 12 m uzunluğunda; ardından 10 m genişliğinde, 8 m uzunluğunda platform gelir. h = rampanın çıktığı yükseklik (m).
/// E4: y0 = rampanın alt ucunun zeminden yüksekliği (varsayılan 0). Çok katlı otoparkta 2. kat rampası, 1. kat platformunun arka kenarından
/// y0 = 1. kat yüksekliği ile başlar; platformun üst yüzeyi y0 + h olur.</summary>
internal sealed class RampItem
{
    public const float DefaultHeight = 1.2f;
    public const float MinHeight = 0.6f;
    public const float MaxHeight = 1.2f;   // 9.4° ana eğim bu yükseklikte; daha yükseği eğimi 10°'nin üstüne çıkarır (E2 testi: 9.5° tüm araçlarla geçildi)
    public const float MaxBase = 2.4f;     // E4: en üst katın alt sınırı
    public float x, z, yaw, h = DefaultHeight;
    public float y0;                       // E4: rampanın alt ucunun yüksekliği
    public bool next;                      // E4: platformun arkasında devam eden bir rampa var (RampBuilder doldurur)

    /// <summary>Platformun üst yüzeyinin yüksekliği.</summary>
    public float Top { get { return y0 + h; } }
}
#endif
