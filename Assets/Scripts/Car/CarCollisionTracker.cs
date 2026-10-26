using System;
using UnityEngine;

/// <summary>Çarpmanın şiddet sınıfı (geri bildirim, ses ve parça kopması bunu kullanır).</summary>
public enum CollisionSeverity
{
    Light = 0,
    Medium = 1,
    Heavy = 2
}

/// <summary>Sayılan bir çarpmanın bilgisi. Geri bildirim sistemleri (yanıp sönme, sarsıntı, ses, parça) bunu dinler.</summary>
public struct CarCollisionInfo
{
    /// <summary>Çarpılan collider.</summary>
    public Collider other;

    /// <summary>Çarpma noktası (dünya).</summary>
    public Vector3 point;

    /// <summary>Çarpma yüzeyi normali (dünya).</summary>
    public Vector3 normal;

    /// <summary>Yüzeye dik bağıl çarpma hızı (m/s).</summary>
    public float impactSpeed;

    public CollisionSeverity severity;

    /// <summary>Bu seviyedeki kaçıncı sayılan çarpma (1'den başlar).</summary>
    public int collisionNumber;

    /// <summary>Bu çarpma seviyeyi başarısız yaptı mı?</summary>
    public bool causedFailure;
}

/// <summary>
/// Oyuncu aracının çarpmalarını sayar (GDD Bölüm 2):
///  0 çarpma = 3 yıldız, 1 = 2 yıldız, 2 = 1 yıldız, 3. çarpmada seviye başarısız.
///
/// Kurallar:
///  - Hız eşiği yoktur: yavaş çarpmalar da sayılır. Sayım yeni bir temas başladığında (OnCollisionEnter) yapılır,
///    bu yüzden duvara temas ederek sürtünerek ilerlemek ek çarpma üretmez.
///  - Bir çarpma sayıldıktan sonra cooldownSeconds (yaklaşık 1 sn) boyunca yeni çarpma sayılmaz.
///  - Zemine ve eğime (normali çoğunlukla yukarı bakan yüzeyler) çarpmak sayılmaz.
///  - IgnoreCollisionPenalty bileşenli nesneler ve ignoredLayers katmanları sayılmaz.
///  - Kaldırım parçaları (LevelPiece türü Curb: kaldırım şeridi ve kaldırım plakası) sayılmaz (ignoreCurbs açıkken).
///
/// Araç kökündeki Rigidbody ile aynı nesnede durmalıdır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class CarCollisionTracker : MonoBehaviour
{
    [Header("Sayım")]
    [Tooltip("Seviyenin başarısız olduğu çarpma sayısı. Yıldız = bu sayı - çarpma sayısı (en az 0).")]
    [Min(1)] [SerializeField] private int maxCollisions = 3;

    [Tooltip("Bir çarpma sayıldıktan sonra yeni çarpmanın sayılmayacağı süre (sn).")]
    [Min(0f)] [SerializeField] private float cooldownSeconds = 1f;

    [Header("Şiddet sınıfları (yüzeye dik hız, m/s)")]
    [Min(0f)] [SerializeField] private float mediumImpactSpeed = 2.5f;
    [Min(0f)] [SerializeField] private float heavyImpactSpeed = 5f;

    [Header("Filtre")]
    [Tooltip("Bu katmanlardaki nesnelere çarpmak sayılmaz.")]
    [SerializeField] private LayerMask ignoredLayers = 0;

    [Tooltip("Temas normalinin |Y| bileşeni bundan büyükse yüzey zemin/eğim sayılır ve çarpma yok sayılır.")]
    [Range(0.3f, 1f)] [SerializeField] private float groundNormalY = 0.7f;

    [Tooltip("Açıksa kaldırım parçalarına (LevelPieceType.Curb: kaldırım şeridi ve kaldırım plakası) çarpmak sayılmaz, yıldız düşürmez.")]
    [SerializeField] private bool ignoreCurbs = true;

    /// <summary>Sayılan her çarpmada tetiklenir.</summary>
    public event Action<CarCollisionInfo> CollisionCounted;

    /// <summary>Çarpma sayısı sınıra ulaşınca bir kez tetiklenir.</summary>
    public event Action Failed;

    private int collisionCount;
    private float nextAllowedTime;
    private bool counting = true;

    public int CollisionCount => collisionCount;
    public int MaxCollisions => maxCollisions;
    public bool HasFailed => collisionCount >= maxCollisions;

    /// <summary>Şu anki yıldız sayısı (başarısızsa 0).</summary>
    public int Stars => Mathf.Max(0, maxCollisions - collisionCount);

    /// <summary>Çarpmalar şu an sayılıyor mu?</summary>
    public bool IsCounting => counting && !HasFailed;

    /// <summary>Seviye bittiğinde (park tamamlandı vb.) sayımı kapatmak/açmak için.</summary>
    public void SetCounting(bool value)
    {
        counting = value;
    }

    /// <summary>Seviye yeniden başlarken sayacı ve bekleme süresini sıfırlar, sayımı açar.</summary>
    public void ResetTracker()
    {
        collisionCount = 0;
        nextAllowedTime = 0f;
        counting = true;
    }

    /// <summary>Verilen bir yüzeye dik hızın şiddet sınıfı.</summary>
    public CollisionSeverity ClassifySeverity(float impactSpeed)
    {
        if (impactSpeed >= heavyImpactSpeed) return CollisionSeverity.Heavy;
        if (impactSpeed >= mediumImpactSpeed) return CollisionSeverity.Medium;
        return CollisionSeverity.Light;
    }

/// <summary>Çarpılan collider bir kaldırım parçasına (şerit ya da plaka) ait mi?</summary>
    private static bool IsCurb(Collider other)
    {
        LevelPiece piece = other.GetComponentInParent<LevelPiece>();
        return piece != null && piece.PieceType == LevelPieceType.Curb;
    }


    private void OnCollisionEnter(Collision collision)
    {
        if (!IsCounting) return;

        Collider other = collision.collider;
        if (other == null || other.transform.IsChildOf(transform)) return;
        if ((ignoredLayers.value & (1 << other.gameObject.layer)) != 0) return;
        if (collision.contactCount == 0) return;

        ContactPoint contact = collision.GetContact(0);
        Vector3 normal = contact.normal;
        if (Mathf.Abs(normal.y) > groundNormalY) return;

        float impact = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
        if (Time.time < nextAllowedTime) return;
        if (other.GetComponentInParent<IgnoreCollisionPenalty>() != null) return;
        if (ignoreCurbs && IsCurb(other)) return;

        collisionCount++;
        nextAllowedTime = Time.time + cooldownSeconds;

        bool failedNow = HasFailed;
        var info = new CarCollisionInfo
        {
            other = other,
            point = contact.point,
            normal = normal,
            impactSpeed = impact,
            severity = ClassifySeverity(impact),
            collisionNumber = collisionCount,
            causedFailure = failedNow
        };

        CollisionCounted?.Invoke(info);
        if (failedNow) Failed?.Invoke();
    }
}
