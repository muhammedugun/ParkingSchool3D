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

    [Header("Ekonomi")]
    [Tooltip("Oyun içi para fiyatı. 0 = başlangıç aracı (ücretsiz).")]
    [Min(0)] [SerializeField] private int price;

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
    public int Price => price;
    public bool IsAvailableInCurrentRelease => releaseStage == CarReleaseStage.Launch;
}
