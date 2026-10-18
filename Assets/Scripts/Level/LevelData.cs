using UnityEngine;

/// <summary>
/// Bir seviyenin tanımı (Yapılacaklar 4.2). Seviye listesi (<see cref="LevelManager"/>) bu asset'lerden oluşur.
///
/// Seviye prefab'ının kökünde <see cref="LevelRoot"/> bulunmalıdır; aracın doğacağı nokta ve park hedefi orada tanımlanır.
/// Oyuncunun aracı seviyeye bağlı değildir (garajdan seçilen araç doğar), böylece her seviye tüm araçlarla oynanır.
///
/// Oluşturmak için: Project penceresinde sağ tık > Create > Parking School > Level Data.
/// </summary>
[CreateAssetMenu(fileName = "Level_1_01", menuName = "Parking School/Level Data", order = 10)]
public class LevelData : ScriptableObject
{
    [Header("Kimlik")]
    [Tooltip("Sınıf numarası (1'den başlar). Her sınıfta 20 seviye vardır.")]
    [Min(1)] [SerializeField] private int classNo = 1;

    [Tooltip("Sınıf içindeki seviye numarası (1-20).")]
    [Min(1)] [SerializeField] private int levelNo = 1;

    [Header("İçerik")]
    [Tooltip("Seviye prefab'ı. Kökünde LevelRoot bulunmalı (araç doğma noktası ve park hedefi).")]
    [SerializeField] private GameObject levelPrefab;

    [Header("Kurallar")]
    [Tooltip("Süreli seviye mi? Süre dolarsa seviye başarısız olur (yıldızlar yalnızca çarpmaya bağlıdır).")]
    [SerializeField] private bool isTimed = false;

    [Tooltip("Süreli seviyelerde süre sınırı (sn).")]
    [Min(5f)] [SerializeField] private float timeLimitSeconds = 60f;

    [Tooltip("Sınıfın sınav seviyesi mi? Bitirilince sınıf rozeti verilir.")]
    [SerializeField] private bool isExam = false;

    public int ClassNo => classNo;
    public int LevelNo => levelNo;
    public GameObject LevelPrefab => levelPrefab;
    public bool IsTimed => isTimed;
    public float TimeLimitSeconds => timeLimitSeconds;
    public bool IsExam => isExam;

    /// <summary>İnsan okunur kimlik, ör. "2-14".</summary>
    public string DisplayId => classNo + "-" + levelNo;

    /// <summary>Kayıt sistemi için kararlı anahtar, ör. "c2_l14".</summary>
    public string SaveKey => "c" + classNo + "_l" + levelNo;
}
