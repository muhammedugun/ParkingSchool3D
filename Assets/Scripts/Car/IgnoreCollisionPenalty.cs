using UnityEngine;

/// <summary>
/// Üzerine konulan nesneye çarpmak ceza sayılmaz (ör. araçtan kopan parçalar, rampa, yumuşak dekor).
/// Collider'ın kendisinde ya da herhangi bir üst nesnesinde olabilir.
/// </summary>
[DisallowMultipleComponent]
public class IgnoreCollisionPenalty : MonoBehaviour
{
}
