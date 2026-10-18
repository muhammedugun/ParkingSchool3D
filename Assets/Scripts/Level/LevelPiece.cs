using UnityEngine;

/// <summary>Modüler seviye parçasının türü.</summary>
public enum LevelPieceType
{
    Floor = 0,
    ParkingSlot = 1,
    Curb = 2,
    Fence = 3,
    Wall = 4,
    Cone = 5,
    Barrier = 6,
    Passage = 7,

    /// <summary>Dekor (Yapılacaklar 4.4): bina, ağaç, çalı, direk, tabela, konteyner, bank, saksı.</summary>
    Decor = 8,

    /// <summary>Park halindeki araç (Yapılacaklar 4.6): park halinde duran sabit engel araç.</summary>
    ParkedCar = 9
}

/// <summary>
/// Modüler seviye parçalarının (Yapılacaklar 4.3) kökünde durur. Parçanın ne olduğunu, kapladığı alanı ve
/// hangi LevelMetrics toleransıyla üretildiğini tutar. Seviye kurarken sahnede ölçü/yerleşim kontrolü için kullanılır.
///
/// Pivot kuralları (hepsi zemin seviyesindedir, Y = 0):
///  - Floor: karenin ortası. Üst yüzey Y = 0.
///  - ParkingSlot (dik): slot sırasının ortası. +Z araç park yönü (slotun arkası), -Z açık uç.
///  - ParkingSlot (çapraz): koridor kenarının ortası. +X koridor yönü, +Z slotların arkasına doğru.
///  - Curb / Fence / Wall / Barrier: parçanın taban ortası, uzun eksen X.
///  - Cone: taban ortası.
///  - Passage: geçiş aralığının ortası. Araç Z ekseni boyunca geçer.
///  - Decor: taban ortası (Y = 0). Okul binasında pivot ön cephenin ortasıdır, cephe -Z'ye bakar.
///    Direklerde (ışık, bayrak, tabela) pivot direğin kendisidir; ışık direğinin kolu -Z yönüne uzanır.
///  - ParkedCar: aracın taban ortası (Y = 0), aracın önü +Z.
///
/// Parçalar LevelMetrics'ten üretilen ölçüleri kullanıyorsa (usesMetrics) ölçü değişince
/// "Parking School > Level > Build Modular Pieces" menüsüyle yeniden üretilmelidir.
/// </summary>
[DisallowMultipleComponent]
public class LevelPiece : MonoBehaviour
{
    [SerializeField] private LevelPieceType pieceType;

    [Tooltip("Parçanın kapladığı alan (X genişlik, Y yükseklik, Z derinlik), metre.")]
    [SerializeField] private Vector3 footprint = Vector3.one;

    [Tooltip("Footprint kutusunun yerel merkezi (taban ortasına göre).")]
    [SerializeField] private Vector3 footprintCenter = Vector3.zero;

    [Tooltip("Ölçüleri LevelMetrics'ten mi üretildi?")]
    [SerializeField] private bool usesMetrics;

    [SerializeField] private MetricTolerance tolerance = MetricTolerance.Comfortable;

    public LevelPieceType PieceType => pieceType;
    public Vector3 Footprint => footprint;
    public Vector3 FootprintCenter => footprintCenter;
    public bool UsesMetrics => usesMetrics;
    public MetricTolerance Tolerance => tolerance;

    /// <summary>Editör üretici aracı ayarlar.</summary>
    public void Configure(LevelPieceType type, Vector3 size, Vector3 center, bool fromMetrics, MetricTolerance tol)
    {
        pieceType = type;
        footprint = size;
        footprintCenter = center;
        usesMetrics = fromMetrics;
        tolerance = tol;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireCube(footprintCenter, footprint);
    }
}
