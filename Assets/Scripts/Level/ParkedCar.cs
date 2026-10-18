using UnityEngine;

/// <summary>
/// Park halindeki araç (Yapılacaklar 4.6). Aracın kaporta rengini <see cref="ParkedCarPalette"/> içinden rastgele seçer.
///
/// Rastgelelik "konuma bağlı ve tekrarlanabilir"dir: renk, aracın seviye köküne (LevelRoot) göre yerel konumundan
/// ve <see cref="seed"/> değerinden üretilir. Böylece R ile seviye yeniden başladığında ya da seviye tekrar
/// yüklendiğinde aynı arabalar aynı renkte kalır; farklı konumdaki arabalar ise farklı renk alır.
/// Aynı seviyenin görünümünü değiştirmek için seed değerini değiştirmek yeterlidir.
///
/// Renk, aracın tüm MeshRenderer'larının materyali değiştirilerek uygulanır (sharedMaterial; materyal kopyası oluşmaz).
/// Çarpma yanıp sönmesi (CollisionFeedback) MaterialPropertyBlock kullandığı için bununla çakışmaz.
///
/// randomizePaint kapalıysa FBX'in kendi rengi korunur (taksi hep sarı kalır).
/// Araç bir <see cref="ParkedCarSpawner"/>'ın çocuğuysa rengi spawner seçer; bu bileşen kendi başına renk seçmez.
///
/// Prefab'lar "Parking School > Level > Build Parked Cars" menüsüyle üretilir.
/// </summary>
[DisallowMultipleComponent]
public class ParkedCar : MonoBehaviour
{
    [SerializeField] private ParkedCarPalette palette;

    [Tooltip("Kapalıysa aracın FBX'teki orijinal rengi korunur (ör. taksi).")]
    [SerializeField] private bool randomizePaint = true;

    [Tooltip("Rastgeleliğin anahtarı. 0 = yalnızca konuma göre. Seviyenin araç renklerini değiştirmek için farklı bir sayı yazın.")]
    [SerializeField] private int seed;

    private MeshRenderer[] paintRenderers;
    private int paintIndex = -1;

    public bool RandomizePaint => randomizePaint;
    public ParkedCarPalette Palette => palette;

    /// <summary>Şu an uygulanan renk indeksi (palet içinde). Hiç uygulanmadıysa -1.</summary>
    public int PaintIndex => paintIndex;

    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void Configure(ParkedCarPalette newPalette, bool randomize)
    {
        palette = newPalette;
        randomizePaint = randomize;
    }

    private void Awake()
    {
        // Spawner tarafından oluşturulduysa rengi o seçer.
        if (transform.parent != null && transform.parent.GetComponent<ParkedCarSpawner>() != null) return;

        if (randomizePaint) ApplyRandomPaint();
    }

    /// <summary>Konuma ve seed'e göre rastgele bir renk seçip uygular. Seçilen indeksi döndürür (palet boşsa -1).</summary>
    public int ApplyRandomPaint(int avoidIndex = -1)
    {
        if (palette == null) return -1;

        var rng = new System.Random(SeedFor(transform, seed));
        int index = palette.PickIndex(rng, avoidIndex);
        if (index >= 0) ApplyPaint(palette, index);
        return index;
    }

    /// <summary>Kendi paletindeki belirli bir rengi uygular.</summary>
    public void ApplyPaint(int index)
    {
        ApplyPaint(palette, index);
    }

    /// <summary>Verilen paletteki belirli bir rengi uygular (spawner kendi setinin paletini kullanır).</summary>
    public void ApplyPaint(ParkedCarPalette source, int index)
    {
        if (source == null) return;

        Material material = source.GetMaterial(index);
        if (material == null) return;

        if (paintRenderers == null) paintRenderers = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < paintRenderers.Length; i++)
        {
            if (paintRenderers[i] != null) paintRenderers[i].sharedMaterial = material;
        }

        paintIndex = index;
    }

    /// <summary>
    /// Bir nesnenin seviye köküne göre yerel konumundan ve extraSeed'den tekrarlanabilir bir tohum üretir.
    /// Yakın konumlar benzer rastgele diziler vermesin diye değer karıştırılır (hash).
    /// </summary>
    public static int SeedFor(Transform target, int extraSeed)
    {
        var root = target.GetComponentInParent<LevelRoot>();
        Vector3 p = root != null ? root.transform.InverseTransformPoint(target.position) : target.position;

        unchecked
        {
            int h = 17 + extraSeed * 7919;
            h = h * 31 + Mathf.RoundToInt(p.x * 10f);
            h = h * 31 + Mathf.RoundToInt(p.z * 10f);
            return Mix(h);
        }
    }

    private static int Mix(int value)
    {
        unchecked
        {
            uint h = (uint)value;
            h ^= h >> 16;
            h *= 0x85ebca6bu;
            h ^= h >> 13;
            h *= 0xc2b2ae35u;
            h ^= h >> 16;
            return (int)h;
        }
    }
}
