using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ana menü arka planında akan trafik: iki şeritte (+x ve -x yönünde) araçlar geçer, tekerlekler döner.
/// Araçlar sadece görsel kopyalardır (script/collider yok). Zaman <see cref="Time.unscaledTime"/> ile ilerler.
/// </summary>
[DisallowMultipleComponent]
public class MenuTraffic : MonoBehaviour
{
    [Tooltip("Trafikte kullanılacak araç prefab'ları (görsel kısmı kullanılır).")]
    [SerializeField] private GameObject[] carPrefabs;

    [Tooltip("+x yönünde akan şeridin z konumu.")]
    [SerializeField] private float laneForwardZ = 17.2f;

    [Tooltip("-x yönünde akan şeridin z konumu.")]
    [SerializeField] private float laneBackwardZ = 20.8f;

    [SerializeField] private float roadHalfLength = 60f;
    [SerializeField] private Vector2 speedRange = new Vector2(6f, 11f);
    [SerializeField] private Vector2 gapRange = new Vector2(14f, 34f);
    [SerializeField] private float wheelRadius = 0.3f;

    private class Vehicle
    {
        public Transform root;
        public Transform[] wheels;
        public float speed;
        public int dir; // +1 veya -1
    }

    private readonly List<Vehicle> vehicles = new List<Vehicle>();
    private readonly List<GameObject> spawned = new List<GameObject>();

    private void OnEnable()
    {
        if (carPrefabs == null || carPrefabs.Length == 0) return;
        Populate(laneForwardZ, +1);
        Populate(laneBackwardZ, -1);
    }

    private void OnDisable()
    {
        for (int i = 0; i < spawned.Count; i++)
        {
            if (spawned[i] != null) Destroy(spawned[i]);
        }
        spawned.Clear();
        vehicles.Clear();
    }

    private void Populate(float laneZ, int dir)
    {
        float x = -roadHalfLength + Random.Range(0f, gapRange.y);
        while (x < roadHalfLength)
        {
            Spawn(laneZ, dir, x);
            x += Random.Range(gapRange.x, gapRange.y);
        }
    }

    private void Spawn(float laneZ, int dir, float x)
    {
        GameObject prefab = carPrefabs[Random.Range(0, carPrefabs.Length)];
        if (prefab == null) return;

        var holder = new GameObject("TrafficHolder");
        holder.SetActive(false);
        GameObject car = Instantiate(prefab, holder.transform);
        MenuCarDisplay.StripToVisual(car, true);
        car.transform.SetParent(transform, false);
        Destroy(holder);

        car.name = prefab.name;
        car.transform.localPosition = new Vector3(x, 0f, laneZ);
        car.transform.localRotation = Quaternion.Euler(0f, dir > 0 ? 90f : -90f, 0f);
        BlobShadow carShadow = car.GetComponent<BlobShadow>();
        if (carShadow != null)
        {
            carShadow.Build();
            carShadow.SetFollowing(true);
        }
        spawned.Add(car);

        var wheels = new List<Transform>();
        foreach (Transform t in car.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("wheel")) wheels.Add(t);
        }

        vehicles.Add(new Vehicle
        {
            root = car.transform,
            wheels = wheels.ToArray(),
            speed = Random.Range(speedRange.x, speedRange.y),
            dir = dir
        });
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < vehicles.Count; i++)
        {
            Vehicle v = vehicles[i];
            if (v.root == null) continue;

            Vector3 p = v.root.localPosition;
            p.x += v.dir * v.speed * dt;
            if (v.dir > 0 && p.x > roadHalfLength) p.x = -roadHalfLength;
            else if (v.dir < 0 && p.x < -roadHalfLength) p.x = roadHalfLength;
            v.root.localPosition = p;

            float spin = (v.speed * dt / wheelRadius) * Mathf.Rad2Deg;
            for (int w = 0; w < v.wheels.Length; w++)
            {
                if (v.wheels[w] != null) v.wheels[w].Rotate(spin, 0f, 0f, Space.Self);
            }
        }
    }
}
