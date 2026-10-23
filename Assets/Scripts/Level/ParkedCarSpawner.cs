using UnityEngine;

/// <summary>
/// Park halindeki araç yeri (Yapılacaklar 4.6). Seviye prefab'ına boş bir nokta olarak konur; seviye yüklenince
/// (Awake) bu noktada <see cref="ParkedCarSet"/> havuzundan rastgele bir araç oluşturur ve rastgele boyar.
/// Her park yerine tek tek araç prefab'ı yerleştirmek yerine bu noktayı kullanmak, seviyelere çeşitlilik katar.
///
/// Çeşitleme: model (havuz ağırlıklarına göre), boya rengi (palet ağırlıklarına göre) ve çok küçük bir yön/konum sapması.
/// Sapma bilerek küçüktür (varsayılan 2 derece, 3 cm); park yeri ve geçiş ölçülerini bozmaz. 0 yapılırsa kapanır.
///
/// Tekrarlanabilirlik: tüm seçimler spawner'ın seviye köküne (LevelRoot) göre yerel konumundan ve seed'inden üretilir.
/// R ile yeniden başlatınca ya da seviye yeniden yüklenince aynı noktada aynı araç, aynı renkte çıkar.
/// Seviyenin görünümünü değiştirmek için seed'i değiştirin.
///
/// Araç, spawner'ın çocuğu olarak oluşur; seviye silinince birlikte silinir.
/// Pivot: aracın taban ortası, aracın önü +Z. Sahne görünümünde turuncu kutu ve ok yerleşimi gösterir.
/// </summary>
[DisallowMultipleComponent]
public class ParkedCarSpawner : MonoBehaviour
{
    [SerializeField] private ParkedCarSet set;

    [Tooltip("Rastgeleliğin anahtarı. 0 = yalnızca konuma göre. Seviyenin araçlarını değiştirmek için farklı bir sayı yazın.")]
    [SerializeField] private int seed;

    [Tooltip("Kapalıysa araç otomatik oluşmaz; Spawn() elle çağrılır.")]
    [SerializeField] private bool spawnOnAwake = true;

    [Header("Çeşitleme")]
    [Tooltip("Araç yönüne eklenen rastgele sapma (derece, + ve -). 0 = kapalı.")]
    [Range(0f, 10f)] [SerializeField] private float yawJitter = 2f;

    [Tooltip("Araç konumuna eklenen rastgele sapma (metre, X ve Z). 0 = kapalı.")]
    [Range(0f, 0.2f)] [SerializeField] private float positionJitter = 0.03f;

    private ParkedCar spawned;

    /// <summary>Oluşturulan araç. Henüz oluşmadıysa null.</summary>
    public ParkedCar Spawned => spawned;

    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void Configure(ParkedCarSet newSet)
    {
        set = newSet;
    }

    private void Awake()
    {
        if (spawnOnAwake) Spawn();
    }

    /// <summary>Aracı (yeniden) oluşturur. Aynı seed ve konumda her seferinde aynı sonucu verir.</summary>
    public ParkedCar Spawn()
    {
        Clear();

        if (set == null)
        {
            Debug.LogWarning("ParkedCarSpawner: ParkedCarSet atanmamış.", this);
            return null;
        }

        var rng = new System.Random(ParkedCar.SeedFor(transform, seed));

        // Çekiliş sırası sabit: model, renk, yön, konum. Böylece bir değişiklik (ör. taksi sabit renk) diğer seçimleri kaydırmaz.
        ParkedCar prefab = set.PickPrefab(rng);
        int paintIndex = set.Palette != null ? set.Palette.PickIndex(rng) : -1;
        float yaw = (float)(rng.NextDouble() * 2.0 - 1.0) * yawJitter;
        float offsetX = (float)(rng.NextDouble() * 2.0 - 1.0) * positionJitter;
        float offsetZ = (float)(rng.NextDouble() * 2.0 - 1.0) * positionJitter;

        if (prefab == null)
        {
            Debug.LogWarning("ParkedCarSpawner: Havuzda seçilebilir araç yok: " + set.name, this);
            return null;
        }

        Vector3 position = transform.TransformPoint(new Vector3(offsetX, 0f, offsetZ));
        Quaternion rotation = transform.rotation * Quaternion.Euler(0f, yaw, 0f);

        GameObject instance = Instantiate(prefab.gameObject, position, rotation, transform);
        instance.name = prefab.name;

        spawned = instance.GetComponent<ParkedCar>();
        if (spawned != null && spawned.RandomizePaint && paintIndex >= 0)
        {
            spawned.ApplyPaint(set.Palette, paintIndex);
        }

        return spawned;
    }

    /// <summary>Oluşturulan aracı siler.</summary>
    public void Clear()
    {
        if (spawned == null) return;

        if (Application.isPlaying) Destroy(spawned.gameObject);
        else DestroyImmediate(spawned.gameObject);
        spawned = null;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        // Neredeyse saydam dolu küp: sahne görünümünde tıklayıp seçmeyi sağlar.
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.03f);
        Gizmos.DrawCube(new Vector3(0f, 0.65f, 0f), new Vector3(1.5f, 1.3f, 2.8f));
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.9f);
        
Gizmos.DrawWireCube(new Vector3(0f, 0.65f, 0f), new Vector3(1.5f, 1.3f, 2.8f));
        Gizmos.DrawLine(new Vector3(0f, 0.65f, 0f), new Vector3(0f, 0.65f, 2.2f));
    }
}
