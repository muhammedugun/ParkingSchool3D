using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// E4 kamera adımı: çok katlı otoparkta araç alt kattayken üst katı (döşeme, korkuluk, üstteki park halindeki araçlar)
/// görünmez yapar. Böylece kuş bakışı ve takip kamerası tavanın arkasında kalmaz.
///
/// - Yalnızca Renderer kapanır; collider'lar yerinde kalır, fizik ve LevelLayoutChecker etkilenmez.
/// - "Slabs" grubu yoksa hiçbir şey yapmaz (tek katlı seviyelerde maliyet yok).
/// - Hedef (oyuncu aracı) TopDownCamera.Target'tan okunur; araç hangi kattaysa ona göre karar verilir.
/// - Üst kattaki araçlar çalışma zamanında doğduğu için aday listesi periyodik yenilenir.
/// - Araç üst kata çıkınca (Y, döşeme üst yüzeyine yakın) her şey geri görünür.
/// </summary>
[DisallowMultipleComponent]
public class UpperFloorOcclusion : MonoBehaviour
{
    [Tooltip("Araç, döşeme üst yüzeyinin bu kadar altına (m) çıkınca 'üst kattayım' sayılır.")]
    [Min(0f)] [SerializeField] private float enterUpperMargin = 0.6f;

    [Tooltip("Araç üst kattayken bu kadar (m) aşağı inince tekrar 'alt kattayım' sayılır (titreşimi önler).")]
    [Min(0f)] [SerializeField] private float exitUpperMargin = 1.2f;

    [Tooltip("Alt kattaki araç, döşemenin plandaki sınırından bu kadar (m) uzaktayken de üst kat gizlenir (kamera ileriye bakar).")]
    [Min(0f)] [SerializeField] private float horizontalMargin = 10f;

    [Tooltip("Aday listesini yenileme aralığı (sn). Üst kattaki araçlar çalışma zamanında doğabilir.")]
    [Min(0.1f)] [SerializeField] private float rescanInterval = 0.5f;

    private TopDownCamera cameraRig;
    private Bounds slabBounds;
    private bool hasSlabs;
    private bool upstairs;
    private bool hidden;
    private float nextScan;

    private readonly List<Renderer> candidates = new List<Renderer>();
    private readonly HashSet<Renderer> hiddenSet = new HashSet<Renderer>();

    private void OnEnable()
    {
        hasSlabs = ComputeSlabBounds();
        hidden = false;
        upstairs = false;
        nextScan = 0f;
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    private void OnDestroy()
    {
        RestoreAll();
    }

    private bool ComputeSlabBounds()
    {
        Transform slabs = transform.Find("Slabs");
        if (slabs == null) return false;
        Renderer[] rs = slabs.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return false;
        slabBounds = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) slabBounds.Encapsulate(rs[i].bounds);
        return true;
    }

    private void Rescan(Transform player)
    {
        candidates.Clear();
        float bottom = slabBounds.min.y - 0.05f;
        Renderer[] all = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (player != null && r.transform.IsChildOf(player)) continue;
            Bounds b = r.bounds;
            // Üst kat: tamamı döşemenin altından yukarıda ve planda döşemenin içinde (rampa ve zemin kat böylece dışarıda kalır).
            bool above = b.min.y >= bottom;
            bool inside = b.center.x >= slabBounds.min.x && b.center.x <= slabBounds.max.x
                       && b.center.z >= slabBounds.min.z && b.center.z <= slabBounds.max.z;
            if (above && inside) candidates.Add(r);
        }
    }

    private void LateUpdate()
    {
        if (!hasSlabs) return;

        if (cameraRig == null) cameraRig = FindObjectOfType<TopDownCamera>(true);
        Transform player = cameraRig != null ? cameraRig.Target : null;
        if (player == null) return;

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + rescanInterval;
            Rescan(player);
        }

        float slabTop = slabBounds.max.y;
        float y = player.position.y;
        if (upstairs) { if (y < slabTop - exitUpperMargin) upstairs = false; }
        else { if (y > slabTop - enterUpperMargin) upstairs = true; }

        Vector3 p = player.position;
        bool nearX = p.x >= slabBounds.min.x - horizontalMargin && p.x <= slabBounds.max.x + horizontalMargin;
        bool nearZ = p.z >= slabBounds.min.z - horizontalMargin && p.z <= slabBounds.max.z + horizontalMargin;
        bool wantHidden = !upstairs && nearX && nearZ;

        if (wantHidden)
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                Renderer r = candidates[i];
                if (r != null && r.enabled) { r.enabled = false; hiddenSet.Add(r); }
            }
            hidden = true;
        }
        else if (hidden)
        {
            RestoreAll();
        }
    }

    private void RestoreAll()
    {
        foreach (Renderer r in hiddenSet)
            if (r != null) r.enabled = true;
        hiddenSet.Clear();
        hidden = false;
    }
}
