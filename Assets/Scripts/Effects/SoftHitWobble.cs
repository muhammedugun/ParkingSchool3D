using UnityEngine;

/// <summary>
/// Yumuşak statik dekorun (çalı, çiçek) çarpmada yaylanması: araçtan uzağa doğru eğilir, hafifçe ezilir (squash),
/// sönümlü bir yay ile eski hâline döner. Çarpma fiziği değişmez; yalnızca görseldir.
///
/// - Collider'a ve kök nesneye dokunmaz. Yalnızca "Model" çocuğunu (yoksa ilk MeshRenderer'ın nesnesini) oynatır,
///   bu yüzden araç fiziğinde titreme olmaz. Model kökün kendisiyse hiçbir şey yapılmaz.
/// - Bileşen ilk çarpmada çalışma anında eklenir (prefab'lara dokunulmaz). Hareket bitince kendini kapatır, bekleme maliyeti yoktur.
/// - Zaman olarak Time.deltaTime kullanır: hit stop sırasında donar, sonra devam eder.
///
/// Kullanım: <c>SoftHitWobble.Bump(kök, araçtanUzakYön, çarpmaHızı)</c>.
/// </summary>
[DisallowMultipleComponent]
public class SoftHitWobble : MonoBehaviour
{
    private const float Frequency = 3.2f;     // Hz
    private const float DampingRatio = 0.16f; // < 1: birkaç kez yaylanıp durur.
    private const float MaxStep = 0.008f;     // Yay adımı üst sınırı (sn): kararlı kalsın.
    private const float MaxImpactSpeed = 6f;

    private Transform model;
    private bool resolved;
    private Quaternion baseLocalRotation;
    private Vector3 baseLocalScale;

    private Vector3 axis = Vector3.right; // Dünya ekseni: etrafında + açı, üst kısmı uzağa devirir.
    private float tilt, tiltVelocity;     // derece, derece/sn
    private float squash, squashVelocity; // 0 = normal, + = yassı (Y küçülür, XZ büyür)

    /// <summary>kök altındaki yumuşak dekoru araçtan uzağa doğru sallar. Gerekirse bileşeni ekler.</summary>
    public static void Bump(Transform root, Vector3 awayDirection, float impactSpeed)
    {
        if (root == null) return;

        var wobble = root.GetComponent<SoftHitWobble>();
        if (wobble == null) wobble = root.gameObject.AddComponent<SoftHitWobble>();
        wobble.Kick(awayDirection, impactSpeed);
    }

    private void Kick(Vector3 awayDirection, float impactSpeed)
    {
        if (!Resolve()) return;

        Vector3 flat = new Vector3(awayDirection.x, 0f, awayDirection.z);
        if (flat.sqrMagnitude < 1e-4f) return;

        Vector3 newAxis = Vector3.Cross(Vector3.up, flat.normalized);

        // Başka yönden yeni bir darbe geldiyse eski eğimi sıfırla; yön aniden dönüp zıplamasın.
        if (Vector3.Dot(newAxis, axis) < 0.5f)
        {
            tilt = 0f;
            tiltVelocity = 0f;
        }
        axis = newAxis;

        float s = Mathf.Clamp01(impactSpeed / MaxImpactSpeed);
        tiltVelocity += Mathf.Lerp(90f, 190f, s);   // Tepe eğim ~ hız / açısal frekans: yaklaşık 4-9 derece.
        squashVelocity += Mathf.Lerp(0.9f, 2.0f, s); // Tepe ezilme ~ yüzde 4-10.

        enabled = true;
    }

    private bool Resolve()
    {
        if (resolved) return model != null;

        resolved = true;
        Transform m = transform.Find("Model");
        if (m == null)
        {
            var r = GetComponentInChildren<MeshRenderer>();
            if (r != null) m = r.transform;
        }

        // Model kökün kendisiyse oynatma: collider'la birlikte hareket eder, fizik bozulur.
        if (m == null || m == transform) return false;

        model = m;
        baseLocalRotation = model.localRotation;
        baseLocalScale = model.localScale;
        return true;
    }

    private void Update()
    {
        if (model == null)
        {
            enabled = false;
            return;
        }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / MaxStep));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            Step(ref tilt, ref tiltVelocity, h);
            Step(ref squash, ref squashVelocity, h);
        }

        Apply();

        if (Mathf.Abs(tilt) < 0.02f && Mathf.Abs(tiltVelocity) < 0.5f &&
            Mathf.Abs(squash) < 0.0005f && Mathf.Abs(squashVelocity) < 0.005f)
        {
            tilt = tiltVelocity = squash = squashVelocity = 0f;
            Apply();
            enabled = false;
        }
    }

    private static void Step(ref float x, ref float v, float h)
    {
        float omega = 2f * Mathf.PI * Frequency;
        float accel = -omega * omega * x - 2f * DampingRatio * omega * v;
        v += accel * h;
        x += v * h;
    }

    private void Apply()
    {
        Transform parent = model.parent;
        Quaternion parentRot = parent != null ? parent.rotation : Quaternion.identity;

        // Dünya ekseni etrafında eğ: yerel dönüşe çevir.
        Quaternion tiltWorld = Quaternion.AngleAxis(tilt, axis);
        model.localRotation = Quaternion.Inverse(parentRot) * tiltWorld * parentRot * baseLocalRotation;

        model.localScale = new Vector3(
            baseLocalScale.x * (1f + 0.5f * squash),
            baseLocalScale.y * (1f - squash),
            baseLocalScale.z * (1f + 0.5f * squash));
    }

    private void OnDisable()
    {
        // Kapanırken (hareket bitti ya da nesne kapandı) model eski hâline dönsün.
        if (model == null) return;
        model.localRotation = baseLocalRotation;
        model.localScale = baseLocalScale;
    }
}
