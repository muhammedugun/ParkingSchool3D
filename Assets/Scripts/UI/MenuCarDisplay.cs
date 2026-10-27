using UnityEngine;

/// <summary>
/// Ana menü sahnesinde kayıttaki seçili aracı gösterir (Yapılacaklar 8.2). Garajda seçim değişince (<see cref="SaveManager.SelectedCarChanged"/>)
/// yeni araç gösterilir.
///
/// Araç prefab'ı oyun için hazırlanmıştır (sürücü, giriş, ses, fizik). Menüde yalnızca görünür kısmı gerekir; bu yüzden prefab pasif bir
/// kabın altında kurulur (hiçbir script Awake çalıştırmaz), script/collider/rigidbody silinir ve geriye mesh'ler kalır.
/// </summary>
[DisallowMultipleComponent]
public class MenuCarDisplay : MonoBehaviour
{
    private GameObject current;

    private void OnEnable()
    {
        SaveManager.SelectedCarChanged += OnSelectedCarChanged;
        Show();
    }

    private void OnDisable()
    {
        SaveManager.SelectedCarChanged -= OnSelectedCarChanged;
        Clear();
    }

    private void OnSelectedCarChanged(string carId)
    {
        Show();
    }

    private void Show()
    {
        Clear();

        CarCatalog catalog = CarCatalog.Load();
        CarData data = catalog != null ? catalog.GetSelected() : null;
        if (data == null || data.Model == null) return;

        // Pasif kap: altındaki prefab örneği aktifleşmeden temizlenir, böylece oyun scriptleri hiç çalışmaz.
        var holder = new GameObject("CarHolder");
        holder.SetActive(false);
        holder.transform.SetParent(transform, false);

        GameObject car = Instantiate(data.Model, holder.transform);
        car.name = data.Model.name;
        StripToVisual(car, true);

        car.transform.SetParent(transform, false);
        car.transform.localPosition = Vector3.zero;
        car.transform.localRotation = Quaternion.identity;
        BlobShadow carShadow = car.GetComponent<BlobShadow>();
        if (carShadow != null) carShadow.Build();
        Destroy(holder);

        current = car;
    }

    private void Clear()
    {
        if (current != null) Destroy(current);
        current = null;
    }

    /// <summary>Scriptleri, collider'ları ve rigidbody'yi siler. Önce sonradan eklenenler silinir (RequireComponent bağımlılıkları için).</summary>
    public static void StripToVisual(GameObject car, bool keepBlobShadow = false)
    {
        MonoBehaviour[] scripts = car.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = scripts.Length - 1; i >= 0; i--)
        {
            if (scripts[i] != null && !(keepBlobShadow && scripts[i] is BlobShadow)) DestroyImmediate(scripts[i]);
        }

        AudioSource[] sources = car.GetComponentsInChildren<AudioSource>(true);
        for (int i = sources.Length - 1; i >= 0; i--)
        {
            if (sources[i] != null) DestroyImmediate(sources[i]);
        }

        Collider[] colliders = car.GetComponentsInChildren<Collider>(true);
        for (int i = colliders.Length - 1; i >= 0; i--)
        {
            if (colliders[i] != null) DestroyImmediate(colliders[i]);
        }

        Rigidbody[] bodies = car.GetComponentsInChildren<Rigidbody>(true);
        for (int i = bodies.Length - 1; i >= 0; i--)
        {
            if (bodies[i] != null) DestroyImmediate(bodies[i]);
        }
    }
}
