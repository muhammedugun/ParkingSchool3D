using UnityEngine;

/// <summary>
/// CarSpawnPoint nesnesine konur. Sahne görünümünde neredeyse saydam dolu bir küp çizer;
/// böylece mavi kutuya tıklayınca doğrudan CarSpawnPoint seçilir. Oyunu etkilemez.
/// Çerçeve ve ok LevelRoot tarafından çizilmeye devam eder.
/// </summary>
[DisallowMultipleComponent]
public class CarSpawnMarker : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.03f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
        Gizmos.DrawCube(new Vector3(0f, 0.6f, 0f), new Vector3(1.6f, 1.2f, 3f));
    }
}
