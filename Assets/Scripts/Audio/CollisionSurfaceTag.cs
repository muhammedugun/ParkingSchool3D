using UnityEngine;

/// <summary>
/// Bir nesnenin çarpma sesinde hangi yüzey türü sayılacağını elle belirler (Yapılacaklar 7.3).
/// Çoğu nesnede gerekmez: tür, <see cref="LevelPiece"/> türünden ve nesne adından otomatik bulunur
/// (bkz. <see cref="CollisionSurfaces"/>). Otomatik sonuç yanlışsa collider'ın kendisine ya da herhangi bir
/// üst nesnesine bu bileşeni koyup türü seçmek yeterlidir; otomatik tahminden önce bu okunur.
/// </summary>
[DisallowMultipleComponent]
public class CollisionSurfaceTag : MonoBehaviour
{
    [SerializeField] private CollisionSurface surface = CollisionSurface.Default;

    public CollisionSurface Surface => surface;
}
