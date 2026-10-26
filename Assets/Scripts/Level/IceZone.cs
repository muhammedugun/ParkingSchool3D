using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Buz zemini (D4): koridoru boydan boya kaplayan kaygan şerit.
///
/// Yapı: kökte bir BoxCollider (trigger) ve "Visual" adlı düz bir görsel yüzey. Bölgenin boyutu kökün ölçeğiyle belirlenir
/// (x = koridor genişliği, z = akış yönündeki uzunluk); prefab birim boyutludur.
///
/// Kural: araç bölgeye girince CarController.SetSurfaceGrip(gripMultiplier) çağrılır, çıkınca ClearSurfaceGrip.
/// Aynı araca ait birden çok collider (gövde, tekerlek vb.) sayılır; araç, tüm colliderları bölgeyi terk edince normale döner.
/// Buz geçidi daraltmaz, yalnızca tutuşu (frenleme, ivmelenme, yanal tutuş ve direksiyon sınırı) düşürür;
/// bu yüzden çözülebilirlik testinde engel sayılmaz, zorluğu sürüş hissi belirler.
/// </summary>
[DisallowMultipleComponent]
public class IceZone : MonoBehaviour
{
    [Header("Zemin")]
    [Tooltip("Tutuş çarpanı. 1 = normal zemin, küçük değer = daha kaygan. Yeni oyuncu için ~0,55, sonraki seviyelerde 0,35-0,5.")]
    [Range(0.15f, 0.9f)] [SerializeField] private float gripMultiplier = 0.45f;

    private readonly Dictionary<CarController, int> contacts = new Dictionary<CarController, int>();
    [Header("Görsel")]
    [Tooltip("Buz şeridinin karolarına (IceVisual) uygulanan parlak buz materyali. Boşsa karolar olduğu gibi kalır.")]
    [SerializeField] private Material iceMaterial;

    private void Awake()
    {
        if (iceMaterial == null) return;
        Transform visual = transform.Find("IceVisual");
        if (visual == null) visual = BuildSurface();

        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Material[] mats = renderers[i].sharedMaterials;
            for (int m = 0; m < mats.Length; m++) mats[m] = iceMaterial;
            renderers[i].sharedMaterials = mats;
        }
    }


    /// <summary>
    /// Seviyede hiç buz görseli yoksa (eski üretilmiş seviyeler) bölgeyi kaplayan düz bir yüzey kurar.
    /// Kökün ölçeği (x = genişlik, z = uzunluk) yüzeye geçer; zeminle çakışmasın diye 3 cm yukarıdadır.
    /// </summary>
    private Transform BuildSurface()
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "IceVisual";

        Collider col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer r = quad.GetComponent<Renderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = true;

        Transform t = quad.transform;
        t.SetParent(transform, false);
        t.localPosition = new Vector3(0f, 0.03f, 0f);
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);   // Quad'ın ön yüzü yukarı bakar.
        t.localScale = Vector3.one;
        return t;
    }

    public float GripMultiplier { get { return gripMultiplier; } }

    /// <summary>Seviye kurucu tutuş çarpanını ayarlar.</summary>
    public void SetGripMultiplier(float multiplier)
    {
        gripMultiplier = Mathf.Clamp(multiplier, 0.15f, 0.9f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;
        CarController car = other.GetComponentInParent<CarController>();
        if (car == null) return;

        int count;
        contacts.TryGetValue(car, out count);
        contacts[car] = count + 1;
        car.SetSurfaceGrip(gripMultiplier);

        // Buz efektleri (tekerlek kırıntısı + ekran ikonu) araç ilk kez buza girince kendiliğinden eklenir.
        if (car.GetComponent<CarIceEffects>() == null) car.gameObject.AddComponent<CarIceEffects>();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.isTrigger) return;
        CarController car = other.GetComponentInParent<CarController>();
        if (car == null) return;

        int count;
        if (!contacts.TryGetValue(car, out count)) return;
        count--;
        if (count > 0)
        {
            contacts[car] = count;
            return;
        }
        contacts.Remove(car);
        car.ClearSurfaceGrip();
    }

    private void OnDisable()
    {
        // Bölge kapanırsa (seviye bitişi, nesne devre dışı) içerideki araçların tutuşu takılı kalmasın.
        foreach (KeyValuePair<CarController, int> pair in contacts)
            if (pair.Key != null) pair.Key.ClearSurfaceGrip();
        contacts.Clear();
    }
}
