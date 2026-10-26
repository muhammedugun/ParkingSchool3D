using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// E4 kamera adımı: çok katlı otoparkta kamera ile araç (ve aracın önü) arasına giren üst kat parçalarını
/// (döşeme, korkuluk, üstteki park halindeki araçlar) yumuşakça yarı saydam yapar.
///
/// - Yalnızca gerçekten görüşü kapatan parçalar saydamlaşır: kamera -> araç ve kamera -> aracın önü doğruları
///   parçanın sınırlarıyla (AABB) kesişiyorsa. Araç otoparka girmeden ya da rampadan çıkarken üst kat bu yüzden gereksiz yere solmaz.
/// - Gizlemek yerine alfa düşürülür (fadeAlpha) ve geçişler yumuşaktır (fadeSpeed). Ortak tek bir saydam URP materyali
///   kullanılır; orijinal renk/doku MaterialPropertyBlock ile aktarılır (build'de shader varyantı eksik kalmaz).
/// - Collider'lara dokunulmaz; fizik ve LevelLayoutChecker etkilenmez.
/// - "Slabs" grubu yoksa hiçbir şey yapmaz (tek katlı seviyelerde maliyet yok).
/// - Hedef (oyuncu aracı) TopDownCamera.Target'tan okunur; aday listesi periyodik yenilenir (üst kattaki araçlar çalışma zamanında doğar).
/// </summary>
[DisallowMultipleComponent]
public class UpperFloorOcclusion : MonoBehaviour
{
    [Header("Kat algılama")]
    [Tooltip("Araç, döşeme üst yüzeyinin bu kadar altına (m) çıkınca 'üst kattayım' sayılır.")]
    [Min(0f)] [SerializeField] private float enterUpperMargin = 0.6f;

    [Tooltip("Araç üst kattayken bu kadar (m) aşağı inince tekrar 'alt kattayım' sayılır (titreşimi önler).")]
    [Min(0f)] [SerializeField] private float exitUpperMargin = 1.2f;

    [Tooltip("Aday listesini yenileme aralığı (sn). Üst kattaki araçlar çalışma zamanında doğabilir.")]
    [Min(0.1f)] [SerializeField] private float rescanInterval = 0.5f;

    [Header("Saydamlık")]
    [Tooltip("Görüşü kapatan parçaların saydamlaşınca ulaştığı alfa (0 = görünmez, 1 = opak).")]
    [Range(0.05f, 0.9f)] [SerializeField] private float fadeAlpha = 0.25f;

    [Tooltip("Saydamlaşma / geri opaklaşma hızı (alfa/sn). Büyük değer = daha hızlı geçiş.")]
    [Min(0.5f)] [SerializeField] private float fadeSpeed = 5f;

    [Tooltip("Parça sınırlarına yatayda eklenen pay (m). Parça görüşü kapatmadan hemen önce solmaya başlar.")]
    [Min(0f)] [SerializeField] private float edgePadding = 0.8f;

    [Tooltip("Aracın bu kadar (m) önündeki noktalar da kontrol edilir; böylece araç girerken önü de görünür.")]
    [Min(0f)] [SerializeField] private float lookAheadDistance = 8f;

    [Tooltip("Ortak saydam materyal (URP/Lit, Surface = Transparent). Boşsa çalışma zamanında oluşturulur; build'de shader varyantı garanti olsun diye atanması önerilir.")]
    [SerializeField] private Material fadeMaterial;

    private struct Candidate
    {
        public Renderer renderer;
        public Bounds bounds;
    }

    private struct SlotData
    {
        public Color color;
        public Texture texture;
        public Vector4 textureST;
        public bool hasSmoothness;
        public float smoothness;
        public bool hasMetallic;
        public float metallic;
    }

    private sealed class FadeState
    {
        public Renderer renderer;
        public Material[] originals;
        public Material[] fades;
        public SlotData[] slots;
        public float alpha = 1f;
        public bool applied;
    }

    private static Material runtimeFallbackMaterial;

    private TopDownCamera cameraRig;
    private Camera cam;
    private Bounds slabBounds;                                   // tum doseme katlarinin plan sinirlari
    private readonly List<float> slabTops = new List<float>();   // doseme ust yuzeyleri (artan)
    private readonly List<float> slabBottoms = new List<float>();
    private bool hasSlabs;
    private int ceilIdx;                                         // aracin hemen ustundeki doseme (slabTops.Count = en ust kattayiz)
    private float nextScan;

    private readonly List<Candidate> candidates = new List<Candidate>();
    private readonly Dictionary<Renderer, FadeState> states = new Dictionary<Renderer, FadeState>();
    private readonly HashSet<Renderer> blocked = new HashSet<Renderer>();
    private readonly List<Renderer> removeList = new List<Renderer>();
    private readonly Vector3[] samples = new Vector3[3];
    private MaterialPropertyBlock block;
    private bool warnedNoMaterial;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
    private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

    private void OnEnable()
    {
        hasSlabs = ComputeSlabBounds();
        ceilIdx = 0;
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
        slabTops.Clear();
        slabBottoms.Clear();
        Transform slabs = transform.Find("Slabs");
        if (slabs == null) return false;
        Renderer[] rs = slabs.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return false;
        slabBounds = rs[0].bounds;
        var tmp = new List<Renderer>(rs);
        tmp.Sort((x, y) => x.bounds.max.y.CompareTo(y.bounds.max.y));
        for (int i = 0; i < tmp.Count; i++)
        {
            slabBounds.Encapsulate(tmp[i].bounds);
            slabTops.Add(tmp[i].bounds.max.y);
            slabBottoms.Add(tmp[i].bounds.min.y);
        }
        return true;
    }

    /// <summary>Aracin hemen ustundeki doseme ve onun uzerindeki her sey aday olur (rampa ve arac katindaki nesneler disarida kalir).</summary>
    private void Rescan(Transform player, int idx)
    {
        candidates.Clear();
        if (idx >= slabTops.Count) return;
        float bottom = slabBottoms[idx] - 0.05f;
        Renderer[] all = GetComponentsInChildren<Renderer>(false);
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || !r.enabled) continue;
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (player != null && r.transform.IsChildOf(player)) continue;
            Bounds b = r.bounds;
            bool above = b.min.y >= bottom;
            bool inside = b.center.x >= slabBounds.min.x && b.center.x <= slabBounds.max.x
                       && b.center.z >= slabBounds.min.z && b.center.z <= slabBounds.max.z;
            if (above && inside) candidates.Add(new Candidate { renderer = r, bounds = b });
        }
    }

    private void LateUpdate()
    {
        if (!hasSlabs) return;

        if (cameraRig == null) cameraRig = FindFirstObjectByType<TopDownCamera>(FindObjectsInactive.Include);
        Transform player = cameraRig != null ? cameraRig.Target : null;
        if (player == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        Vector3 p = player.position;
        int idx = slabTops.Count;
        for (int s = 0; s < slabTops.Count; s++)
        {
            float margin = ceilIdx > s ? exitUpperMargin : enterUpperMargin;   // zaten uzerindeysek geri inmek icin daha fazla inmek gerekir (titresimi onler)
            if (p.y < slabTops[s] - margin) { idx = s; break; }
        }
        if (idx != ceilIdx)
        {
            ceilIdx = idx;
            nextScan = 0f;
        }

        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + rescanInterval;
            Rescan(player, ceilIdx);
        }

        ComputeBlocked(p, player);
        UpdateFades();
    }

    /// <summary>Kamera -> arac ve kamera -> aracin onu dogrulari ile kesisen adaylari bulur.</summary>
    private void ComputeBlocked(Vector3 p, Transform player)
    {
        blocked.Clear();
        if (ceilIdx >= slabTops.Count || candidates.Count == 0) return;

        Vector3 camPos = cam.transform.position;
        Vector3 fwd = cam.transform.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.01f) { fwd = player.forward; fwd.y = 0f; }
        fwd.Normalize();

        Vector3 basePt = p + Vector3.up * 0.6f;
        samples[0] = basePt;
        samples[1] = basePt + fwd * (lookAheadDistance * 0.5f);
        samples[2] = basePt + fwd * lookAheadDistance;

        Vector3 pad = new Vector3(edgePadding * 2f, 0.3f, edgePadding * 2f);
        for (int i = 0; i < candidates.Count; i++)
        {
            Candidate c = candidates[i];
            if (c.renderer == null) continue;
            Bounds b = c.bounds;
            b.Expand(pad);
            for (int s = 0; s < samples.Length; s++)
            {
                if (SegmentHits(camPos, samples[s], b)) { blocked.Add(c.renderer); break; }
            }
        }
    }

    private static bool SegmentHits(Vector3 a, Vector3 b, Bounds box)
    {
        if (box.Contains(a)) return true;
        Vector3 d = b - a;
        float len = d.magnitude;
        if (len < 0.0001f) return false;
        float dist;
        return box.IntersectRay(new Ray(a, d / len), out dist) && dist <= len;
    }

    private void UpdateFades()
    {
        foreach (Renderer r in blocked)
        {
            if (states.ContainsKey(r)) continue;
            FadeState created = CreateState(r);
            if (created != null) states[r] = created;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        removeList.Clear();
        foreach (KeyValuePair<Renderer, FadeState> kv in states)
        {
            FadeState st = kv.Value;
            if (kv.Key == null || st.renderer == null) { removeList.Add(kv.Key); continue; }
            float target = blocked.Contains(kv.Key) ? fadeAlpha : 1f;
            st.alpha = Mathf.MoveTowards(st.alpha, target, fadeSpeed * dt);
            if (target >= 1f && st.alpha >= 0.999f)
            {
                Restore(st);
                removeList.Add(kv.Key);
            }
            else
            {
                Apply(st);
            }
        }
        for (int i = 0; i < removeList.Count; i++) states.Remove(removeList[i]);
    }

    private Material GetFadeMaterial()
    {
        if (fadeMaterial != null) return fadeMaterial;
        if (runtimeFallbackMaterial != null) return runtimeFallbackMaterial;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null)
        {
            if (!warnedNoMaterial) { warnedNoMaterial = true; Debug.LogWarning("[UpperFloorOcclusion] Saydam materyal bulunamadi; fadeMaterial alanini atayin."); }
            return null;
        }
        var m = new Material(sh) { name = "UpperFloor_FadeFallback", hideFlags = HideFlags.HideAndDontSave };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", 5f);
        m.SetFloat("_DstBlend", 10f);
        m.SetFloat("_SrcBlendAlpha", 1f);
        m.SetFloat("_DstBlendAlpha", 10f);
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHATEST_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetShaderPassEnabled("DepthOnly", false);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        runtimeFallbackMaterial = m;
        return m;
    }

    private FadeState CreateState(Renderer r)
    {
        Material fade = GetFadeMaterial();
        if (fade == null || r == null) return null;
        Material[] originals = r.sharedMaterials;
        if (originals == null || originals.Length == 0) return null;

        var st = new FadeState
        {
            renderer = r,
            originals = originals,
            fades = new Material[originals.Length],
            slots = new SlotData[originals.Length],
            alpha = 1f
        };
        for (int i = 0; i < originals.Length; i++)
        {
            Material src = originals[i];
            st.fades[i] = src != null ? fade : null;
            if (src == null) continue;

            SlotData d = new SlotData();
            d.color = src.HasProperty(BaseColorId) ? src.GetColor(BaseColorId) : (src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
            if (src.HasProperty(BaseMapId))
            {
                d.texture = src.GetTexture(BaseMapId);
                Vector2 sc = src.GetTextureScale(BaseMapId);
                Vector2 of = src.GetTextureOffset(BaseMapId);
                d.textureST = new Vector4(sc.x, sc.y, of.x, of.y);
            }
            d.hasSmoothness = src.HasProperty(SmoothnessId);
            if (d.hasSmoothness) d.smoothness = src.GetFloat(SmoothnessId);
            d.hasMetallic = src.HasProperty(MetallicId);
            if (d.hasMetallic) d.metallic = src.GetFloat(MetallicId);
            st.slots[i] = d;
        }
        return st;
    }

    private void Apply(FadeState st)
    {
        Renderer r = st.renderer;
        if (r == null) return;
        if (!st.applied)
        {
            r.sharedMaterials = st.fades;
            st.applied = true;
        }
        if (block == null) block = new MaterialPropertyBlock();
        for (int i = 0; i < st.fades.Length; i++)
        {
            if (st.fades[i] == null) continue;
            SlotData d = st.slots[i];
            block.Clear();
            Color c = d.color;
            c.a *= st.alpha;
            block.SetColor(BaseColorId, c);
            if (d.texture != null)
            {
                block.SetTexture(BaseMapId, d.texture);
                block.SetVector(BaseMapStId, d.textureST);
            }
            if (d.hasSmoothness) block.SetFloat(SmoothnessId, d.smoothness);
            if (d.hasMetallic) block.SetFloat(MetallicId, d.metallic);
            r.SetPropertyBlock(block, i);
        }
    }

    private void Restore(FadeState st)
    {
        Renderer r = st.renderer;
        if (r == null || !st.applied) return;
        r.sharedMaterials = st.originals;
        for (int i = 0; i < st.originals.Length; i++) r.SetPropertyBlock(null, i);
        st.applied = false;
    }

    private void RestoreAll()
    {
        foreach (KeyValuePair<Renderer, FadeState> kv in states) Restore(kv.Value);
        states.Clear();
        blocked.Clear();
    }
}
