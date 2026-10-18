using UnityEngine;

/// <summary>
/// Oyuncu aracının lastik dumanı (Yapılacaklar 7.5). İki arka tekerleğin yerinden duman çıkar.
///
/// Duman şiddeti, lastik sesiyle aynı kaynaktan gelir: <see cref="CarSkidAudio.Intensity"/> (yanal kayma, el freni
/// kilitlenmesi, sert frenleme; 0-1, yumuşatılmış). Böylece ses ve görüntü her zaman birlikte başlar ve biter.
/// Seviye dururken, duraklatılmışken ya da bitmişken şiddet 0'dır, duman çıkmaz.
///
/// Parçacık sistemleri kodla kurulur (prefab'a sistem eklenmez), materyal <see cref="ParticleLibrary"/> içindendir.
/// Araç prefab'larında CarSkidAudio ile aynı nesnede durur.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarSkidAudio))]
public class CarSkidSmoke : MonoBehaviour
{
    [Tooltip("Tam şiddette saniyede çıkan parçacık sayısı (her tekerlek için).")]
    [Min(1f)] [SerializeField] private float maxRate = 26f;

    [Tooltip("Şiddet bunun altındaysa duman çıkmaz.")]
    [Range(0f, 0.5f)] [SerializeField] private float minIntensity = 0.12f;

    [Tooltip("Duman kaynağı tekerlek merkezinden bu kadar aşağıdadır (m). Tekerleğin yere değdiği nokta.")]
    [Min(0f)] [SerializeField] private float groundOffset = 0.28f;

    [Tooltip("Duman parçacığının başlangıç boyutu (m).")]
    [Min(0.05f)] [SerializeField] private float startSize = 0.45f;

    private CarSkidAudio skid;
    private ParticleSystem[] systems = new ParticleSystem[0];

    private void Awake()
    {
        skid = GetComponent<CarSkidAudio>();

        ParticleLibrary lib = ParticleEffects.Library;
        if (lib == null || lib.SmokeMaterial == null) return;

        Transform left = transform.Find("Wheels/Wheel_RL");
        Transform right = transform.Find("Wheels/Wheel_RR");

        if (left == null && right == null)
        {
            systems = new[] { Build(transform, lib.SmokeMaterial, Vector3.zero) };
            return;
        }

        var list = new System.Collections.Generic.List<ParticleSystem>(2);
        if (left != null) list.Add(Build(left, lib.SmokeMaterial, Vector3.down * groundOffset));
        if (right != null) list.Add(Build(right, lib.SmokeMaterial, Vector3.down * groundOffset));
        systems = list.ToArray();
    }

    private void OnDisable()
    {
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null) continue;
            var emission = systems[i].emission;
            emission.rateOverTime = 0f;
        }
    }

    private void Update()
    {
        float intensity = skid != null ? skid.Intensity : 0f;
        float rate = intensity > minIntensity ? intensity * maxRate : 0f;

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null) continue;
            var emission = systems[i].emission;
            emission.rateOverTime = rate;
        }
    }

    private ParticleSystem Build(Transform parent, Material material, Vector3 localOffset)
    {
        ParticleSystem ps = ParticleFactory.Create("SkidSmoke", parent, localOffset, material);

        var main = ps.main;
        main.maxParticles = 60;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(startSize * 0.7f, startSize);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        main.gravityModifier = -0.03f; // Hafifçe yükselir.

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.08f;

        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(ParticleFactory.FadeGradient(0.55f, 0.15f));

        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.7f));

        var rot = ps.rotationOverLifetime;
        rot.enabled = true;
        rot.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);

        ps.Play();
        return ps;
    }
}
