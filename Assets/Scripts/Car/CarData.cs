using UnityEngine;

public enum CarReleaseStage
{
    Launch = 0,   // İlk sürüm
    Update1 = 1,  // Güncelleme 1 (Sınıf 3 ile birlikte)
    Update2 = 2   // Güncelleme 2
}

/// <summary>
/// Bir oyuncu aracının tüm tasarım verisi. Sürüş "hissi" burada tanımlanır.
/// Araçlar "daha iyi" değil "farklı" hissettirmelidir (GDD Bölüm 5).
/// </summary>
[CreateAssetMenu(fileName = "CarData_", menuName = "Parking School/Car Data", order = 0)]
public class CarData : ScriptableObject
{
    [Header("Kimlik")]
    [Tooltip("Kayıt dosyasında ve kod içinde kullanılan sabit anahtar (ör. \"pixi\"). Yayından sonra değiştirilmemeli.")]
    [SerializeField] private string id;

    [Tooltip("Oyuncuya gösterilen isim. Kurgusal model adı olduğu için TR/EN/RU'da aynıdır.")]
    [SerializeField] private string displayName;

    [Tooltip("Aracın görsel + fizik prefab'ı.")]
    [SerializeField] private GameObject model;

    [Tooltip("Aracın hangi sürümde çıkacağı. Launch dışındakiler henüz oyunda gösterilmemeli.")]
    [SerializeField] private CarReleaseStage releaseStage = CarReleaseStage.Launch;

    [Header("Sürüş")]
    [Tooltip("Maksimum ileri hız (km/h).")]
    [Min(1f)] [SerializeField] private float maxSpeedKmh = 40f;

    [Tooltip("Gaz tam basılıyken hedef ivme (m/s²). Kütleden bağımsızdır; sürücü script'i gerekli kuvveti kütleye göre hesaplar.")]
    [Min(0.1f)] [SerializeField] private float acceleration = 4f;

    [Tooltip("Ön tekerleklerin maksimum direksiyon açısı (derece). Dönüş yarıçapını belirler.")]
    [Range(5f, 60f)] [SerializeField] private float maxSteerAngle = 32f;

    [Tooltip("Fren tam basılıyken hedef yavaşlama (m/s²). Kütleden bağımsızdır.")]
    [Min(0.1f)] [SerializeField] private float brakeDeceleration = 9f;

    [Tooltip("Rigidbody kütlesi (kg). Spawn sırasında prefab'daki değerin üzerine yazılır.")]
    [Min(100f)] [SerializeField] private float mass = 1000f;

    [Header("Motor sesi")]
    [Tooltip("Motor döngüsü (loop). Hıza göre pitch ve volume değişir. Araca göre farklı karakter için farklı klip atanır.")]
    [SerializeField] private AudioClip engineLoop;

    [Tooltip("Seviye başında (ve 'devam et' ile) çalan motor çalıştırma sesi.")]
    [SerializeField] private AudioClip engineStartClip;

    [Tooltip("Park tamamlanınca çalan motor kapatma sesi.")]
    [SerializeField] private AudioClip engineStopClip;

    [Tooltip("Araç duruyorken gaza basılınca bir kez çalan ara gaz (rev) sesi. Boş bırakılırsa çalmaz.")]
    [SerializeField] private AudioClip engineRevClip;


    [Tooltip("Rölantideki (duran araç) döngü pitch değeri.")]
    [Range(0.3f, 2f)] [SerializeField] private float engineIdlePitch = 0.9f;

    [Tooltip("Azami hızdaki döngü pitch değeri. Yüksek devirli araçlarda büyük, ağır araçlarda küçük tutulur.")]
    [Range(0.5f, 4f)] [SerializeField] private float engineMaxPitch = 2f;

    [Tooltip("Rölantideki döngü ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float engineIdleVolume = 0.3f;

    [Tooltip("Azami hızdaki döngü ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float engineMaxVolume = 0.6f;

    [Tooltip("Döngünün başı ile sonu birleşirken tık sesi duyuluyorsa, bu kadar saniyelik çapraz geçişle gizlenir. 0 = düz döngü (dikişi temiz klipler için).")]
    [Range(0f, 0.5f)] [SerializeField] private float engineLoopCrossfade;

    [Header("Ekonomi")]
    [Tooltip("Yedek fiyat. Asıl fiyat EconomyConfig asset'inden okunur (carId eşleşirse bu değer kullanılmaz). 0 = başlangıç aracı (ücretsiz).")]
    [Min(0)] [SerializeField] private int price;

    [Header("Görsel")]
    [Tooltip("Bildirim gibi 2B arayüzlerde gösterilen araç resmi. Garajda 3B önizleme kullanıldığı için orada gerekmez.")]
    [SerializeField] private Sprite icon;

    public string Id => id;
    public string DisplayName => displayName;
    public GameObject Model => model;
    public CarReleaseStage ReleaseStage => releaseStage;
    public float MaxSpeedKmh => maxSpeedKmh;
    public float MaxSpeedMs => maxSpeedKmh / 3.6f;
    public float Acceleration => acceleration;
    public float MaxSteerAngle => maxSteerAngle;
    public float BrakeDeceleration => brakeDeceleration;
    public float Mass => mass;
    public int Price => EconomyConfig.Instance.GetCarPrice(id, price);
    public Sprite Icon => icon;

    public AudioClip EngineLoop => engineLoop;
    public AudioClip EngineStartClip => engineStartClip;
    public AudioClip EngineStopClip => engineStopClip;
    public AudioClip EngineRevClip => engineRevClip;

    public float EngineIdlePitch => engineIdlePitch;
    public float EngineMaxPitch => engineMaxPitch;
    public float EngineIdleVolume => engineIdleVolume;
    public float EngineMaxVolume => engineMaxVolume;
    public float EngineLoopCrossfade => engineLoopCrossfade;
    public bool IsAvailableInCurrentRelease => releaseStage == CarReleaseStage.Launch;
}
