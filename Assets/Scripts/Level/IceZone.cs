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
