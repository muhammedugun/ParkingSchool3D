using UnityEngine;

/// <summary>
/// Seviye prefab'ının kökünde durur. <see cref="LevelManager"/> seviyeyi yüklerken buradan iki şeyi okur:
///  - Oyuncu aracının doğacağı nokta ve yön (carSpawnPoint; mavi ok aracın baktığı yönü gösterir).
///  - Seviyeyi bitiren park hedefi (<see cref="ParkingTarget"/>). Atanmazsa alt nesnelerde otomatik aranır.
/// </summary>
[DisallowMultipleComponent]
public class LevelRoot : MonoBehaviour
{
    [Tooltip("Aracın doğacağı nokta. Boşsa seviye kökü kullanılır. Z ekseni (mavi ok) aracın ön yönüdür.")]
    [SerializeField] private Transform carSpawnPoint;

    [Tooltip("Seviyeyi bitiren park hedefi. Boşsa alt nesnelerde ilk ParkingTarget bulunur.")]
    [SerializeField] private ParkingTarget target;

    public Transform CarSpawnPoint => carSpawnPoint != null ? carSpawnPoint : transform;

    public ParkingTarget Target
    {
        get
        {
            if (target == null) target = GetComponentInChildren<ParkingTarget>(true);
            return target;
        }
    }

    private void OnDrawGizmos()
    {
        Transform p = CarSpawnPoint;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
        Gizmos.matrix = Matrix4x4.TRS(p.position, p.rotation, Vector3.one);
        // Neredeyse saydam dolu küp: sahne görünümünde tıklayıp seçmeyi sağlar.
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.03f);
        Gizmos.DrawCube(new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 3f));
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
        
Gizmos.DrawWireCube(new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 3f));
        Gizmos.DrawLine(new Vector3(0f, 0.6f, 0f), new Vector3(0f, 0.6f, 2.2f));
    }
}
