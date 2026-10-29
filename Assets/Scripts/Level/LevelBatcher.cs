using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Seviye prefab'ı oluşturulduktan sonra hareket etmeyen çevre geometrisini çalışma anında birleştirir
/// (<see cref="StaticBatchingUtility.Combine(GameObject[], GameObject)"/>). Yüzlerce ayrı draw call, materyal sayısı
/// kadar batch'e iner. Seviyeler çalışma anında Instantiate edildiği için editördeki "Static" işareti işe yaramaz.
///
/// Birleştirilmeyenler (konumu, materyali ya da görünürlüğü çalışma anında değişebilenler):
///  - Rigidbody'li nesneler ve altındakiler (koni, bariyer, park halindeki araç, kutu).
///  - MovingCarPath, ConePath, ParkedCarSpawner, MovingBarrier, IceZone, MenuSway altındakiler.
///  - Kapalı renderer'lar (ör. CurbWallFeedback glow'u, temas anında açılır).
///  - BlobShadow gölgeleri ("Shadow_" adlı nesneler).
///  - Okunamayan (Read/Write kapalı) mesh'ler; çalışma anında birleştirilemezler.
///  - Çok katlı otoparkta UpperFloorOcclusion'ın saydamlaştırabileceği nesneler (üst katlar), çünkü materyalleri değişiyor.
///
/// Çarpışma, fizik ve collider'lar etkilenmez.
/// </summary>
public static class LevelBatcher
{
    /// <summary>Birleştirilen renderer sayısını döndürür (birleştirilecek bir şey yoksa ya da hata olursa 0).</summary>
    public static int Combine(GameObject levelRoot)
    {
        if (levelRoot == null) return 0;

        var excluded = new HashSet<Renderer>();
        MarkDescendants<Rigidbody>(levelRoot, excluded);
        MarkDescendants<MovingCarPath>(levelRoot, excluded);
        MarkDescendants<ConePath>(levelRoot, excluded);
        MarkDescendants<ParkedCarSpawner>(levelRoot, excluded);
        MarkDescendants<MovingBarrier>(levelRoot, excluded);
        MarkDescendants<IceZone>(levelRoot, excluded);
        MarkDescendants<MenuSway>(levelRoot, excluded);

        // Çok katlı otopark: UpperFloorOcclusion'ın aday sayabileceği bölgeyi ayır.
        bool hasSlabs = false;
        Bounds slabBounds = default;
        float lowestSlabBottom = 0f;
        Transform slabs = levelRoot.transform.Find("Slabs");
        if (slabs != null)
        {
            Renderer[] slabRenderers = slabs.GetComponentsInChildren<Renderer>(true);
            if (slabRenderers.Length > 0)
            {
                hasSlabs = true;
                slabBounds = slabRenderers[0].bounds;
                lowestSlabBottom = slabRenderers[0].bounds.min.y;
                for (int i = 1; i < slabRenderers.Length; i++)
                {
                    Bounds b = slabRenderers[i].bounds;
                    slabBounds.Encapsulate(b);
                    if (b.min.y < lowestSlabBottom) lowestSlabBottom = b.min.y;
                }
            }
        }

        var list = new List<GameObject>(512);
        MeshRenderer[] all = levelRoot.GetComponentsInChildren<MeshRenderer>(false);
        for (int i = 0; i < all.Length; i++)
        {
            MeshRenderer r = all[i];
            if (r == null || !r.enabled || r.isPartOfStaticBatch) continue;
            if (excluded.Contains(r)) continue;
            if (r.gameObject.name.StartsWith("Shadow_")) continue;

            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;

            if (hasSlabs)
            {
                Bounds b = r.bounds;
                bool above = b.min.y >= lowestSlabBottom - 0.05f;
                bool inside = b.center.x >= slabBounds.min.x && b.center.x <= slabBounds.max.x
                           && b.center.z >= slabBounds.min.z && b.center.z <= slabBounds.max.z;
                if (above && inside) continue;
            }

            list.Add(r.gameObject);
        }

        if (list.Count < 2) return 0;

        try
        {
            StaticBatchingUtility.Combine(list.ToArray(), levelRoot);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("LevelBatcher: birleştirme başarısız, seviye birleştirilmeden devam ediyor. " + e.Message);
            return 0;
        }

        return list.Count;
    }

    private static void MarkDescendants<T>(GameObject root, HashSet<Renderer> excluded) where T : Component
    {
        T[] owners = root.GetComponentsInChildren<T>(true);
        for (int i = 0; i < owners.Length; i++)
        {
            Renderer[] rs = owners[i].GetComponentsInChildren<Renderer>(true);
            for (int j = 0; j < rs.Length; j++) excluded.Add(rs[j]);
        }
    }
}
