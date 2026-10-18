using System;
using UnityEngine;

/// <summary>
/// Çarpılan collider'ın yüzey türünü bulur (Yapılacaklar 7.3). Sıra:
///  1) <see cref="CollisionSurfaceTag"/> varsa o kazanır.
///  2) Park halindeki araç (<see cref="ParkedCar"/>) ise Vehicle.
///  3) <see cref="LevelPiece"/> türüne göre: Koni = Soft, Korkuluk = Metal, Bariyer = Wood, Duvar/Kaldırım = Default.
///     Dekorda tür yetmez; prefab adındaki anahtar kelimeye bakılır (Bench = Wood, Bush = Soft, LightPost = Metal, ...).
///  4) Hiçbiri yoksa collider ve üst nesnelerinin adındaki anahtar kelimelere bakılır; bulunamazsa Default.
/// </summary>
public static class CollisionSurfaces
{
    private const int MaxNameClimb = 4;

    public static CollisionSurface Resolve(Collider collider)
    {
        if (collider == null) return CollisionSurface.Default;

        var tag = collider.GetComponentInParent<CollisionSurfaceTag>();
        if (tag != null) return tag.Surface;

        if (collider.GetComponentInParent<ParkedCar>() != null) return CollisionSurface.Vehicle;

        var piece = collider.GetComponentInParent<LevelPiece>();
        if (piece != null)
        {
            switch (piece.PieceType)
            {
                case LevelPieceType.ParkedCar: return CollisionSurface.Vehicle;
                case LevelPieceType.Cone: return CollisionSurface.Soft;
                case LevelPieceType.Fence: return CollisionSurface.Metal;
                case LevelPieceType.Barrier: return CollisionSurface.Wood;
                case LevelPieceType.Decor: return FromName(piece.name, CollisionSurface.Default);
                default: return CollisionSurface.Default;
            }
        }

        // Seviye parçası olmayan nesne: adlara bak.
        Transform t = collider.transform;
        for (int depth = 0; t != null && depth < MaxNameClimb; depth++, t = t.parent)
        {
            CollisionSurface found = FromName(t.name, CollisionSurface.Default);
            if (found != CollisionSurface.Default) return found;
        }

        return CollisionSurface.Default;
    }

    private static CollisionSurface FromName(string objectName, CollisionSurface fallback)
    {
        if (string.IsNullOrEmpty(objectName)) return fallback;

        if (Has(objectName, "cone") || Has(objectName, "bush") || Has(objectName, "plant")) return CollisionSurface.Soft;
        if (Has(objectName, "bench") || Has(objectName, "tree") || Has(objectName, "pallet") ||
            Has(objectName, "plank") || Has(objectName, "wood") || Has(objectName, "barrier")) return CollisionSurface.Wood;
        if (Has(objectName, "fence") || Has(objectName, "rail") || Has(objectName, "light") ||
            Has(objectName, "flag") || Has(objectName, "sign") || Has(objectName, "dumpster") ||
            Has(objectName, "pole") || Has(objectName, "post")) return CollisionSurface.Metal;
        if (Has(objectName, "taxi") || Has(objectName, "sedan") || Has(objectName, "suv") ||
            Has(objectName, "hatchback") || Has(objectName, "delivery") || Has(objectName, "van") ||
            Has(objectName, "car")) return CollisionSurface.Vehicle;

        return fallback;
    }

    private static bool Has(string text, string keyword)
    {
        return text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
