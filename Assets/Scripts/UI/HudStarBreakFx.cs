using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD'daki bir yıldız çarpmada kaybolurken oynanan efekt:
///  1) Darbe anında beyaz parlar, büyür ve sert sallanır; rengi kırmızıya kayar.
///  2) Üzerinde koyu çatlak çizgileri belirir.
///  3) Patlar: yıldız sönük renge geçer, yaylanarak yerine oturur ve küçük parçalar etrafa saçılıp düşerek söner.
///
/// Kurulum: <see cref="HudController"/> kendisiyle aynı nesneye çalışma anında ekler. Prefab'a ya da HudPrefabBuilder'a
/// dokunmak gerekmez. Yıldız satırının (layout) düzenini bozmaz: yalnızca yıldızın dönüşü, ölçeği ve rengi oynanır,
/// çatlaklar yıldızın çocuğudur, parçalar ayrı bir kapsayıcıda uçar.
///
/// Gerçek zamanlıdır (Time.unscaledDeltaTime): hit stop sırasında da akar. Boşta kapalıdır, maliyeti yoktur.
/// </summary>
[DisallowMultipleComponent]
public class HudStarBreakFx : MonoBehaviour
{
    // Süreler (gerçek zaman, sn)
    private const float ShakeSeconds = 0.34f;  // Sallanma + çatlama evresi.
    private const float PopSeconds = 0.42f;    // Patlamadan sonra yaylanma evresi.
    private const float CrackStart = 0.06f;
    private const float CrackGrowSeconds = 0.14f;

    // Parçalar (canvas birimi = 1920x1080 referans pikseli)
    private const int ShardCount = 9;
    private const float ShardGravity = 1500f;

    private static readonly Color HotColor = new Color(1f, 0.28f, 0.22f, 1f);
    private static readonly Color CrackColor = new Color(0.20f, 0.03f, 0.03f, 0.95f);

    // Çatlak, 64 piksellik yıldızın yerel uzayında kırık bir çizgi.
    private static readonly Vector2[] CrackPoints =
    {
        new Vector2(-3f, 26f), new Vector2(6f, 10f), new Vector2(-6f, -1f), new Vector2(5f, -12f), new Vector2(-2f, -26f)
    };

    private sealed class StarState
    {
        public Image star;
        public RectTransform rt;
        public Color on;
        public Color off;
        public float t;
        public bool playing;
        public bool burst;
        public Image[] cracks;
    }

    private sealed class Shard
    {
        public RectTransform rt;
        public Image img;
        public Vector2 pos;
        public Vector2 vel;
        public float rot;
        public float rotVel;
        public float age;
        public float life;
        public Color color;
        public bool active;
    }

    private readonly List<StarState> states = new List<StarState>(3);
    private readonly List<Shard> shards = new List<Shard>(24);
    private RectTransform container;

    private void Awake()
    {
        enabled = false; // Efekt yokken Update çalışmasın.
    }

    private void OnDestroy()
    {
        // Yıldızlar HUD ile birlikte gider; ayrıca temizlemeye gerek yok.
        states.Clear();
        shards.Clear();
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>
    /// Kaybedilen yıldızın efektini baştan oynatır. onColor: yıldızın dolu rengi, offColor: kaybedilmiş sönük rengi.
    /// Efekt bitince yıldız offColor'da, ölçeği 1 ve dönüşü 0 olarak kalır.
    /// </summary>
    public void Play(Image star, Color onColor, Color offColor)
    {
        if (star == null) return;

        EnsureContainer();

        StarState s = Find(star);
        if (s == null)
        {
            s = new StarState { star = star, rt = star.rectTransform };
            states.Add(s);
        }

        ResetVisual(s);
        s.on = onColor;
        s.off = offColor;
        s.t = 0f;
        s.playing = true;
        s.burst = false;

        star.color = Color.white; // Darbe anı: beyaz parlama.
        enabled = true;
    }

    /// <summary>Sürmekte olan tüm efektleri keser, yıldızların dönüş ve ölçeğini sıfırlar, parçaları gizler.</summary>
    public void CancelAll()
    {
        for (int i = 0; i < states.Count; i++)
        {
            states[i].playing = false;
            ResetVisual(states[i]);
        }
        for (int i = 0; i < shards.Count; i++) Deactivate(shards[i]);
        enabled = false;
    }

    // ---------------------------------------------------------------- GÜNCELLEME

    private void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool any = false;

        for (int i = 0; i < states.Count; i++)
        {
            StarState s = states[i];
            if (s.playing && TickStar(s, dt)) any = true;
        }

        for (int i = 0; i < shards.Count; i++)
        {
            Shard sh = shards[i];
            if (sh.active && TickShard(sh, dt)) any = true;
        }

        if (!any) enabled = false;
    }

    /// <summary>Yıldızı bir kare ilerletir. Efekt sürüyorsa true.</summary>
    private bool TickStar(StarState s, float dt)
    {
        if (s.star == null)
        {
            s.playing = false;
            return false;
        }

        s.t += dt;

        if (!s.burst)
        {
            float k = Mathf.Clamp01(s.t / ShakeSeconds);

            // Sert sallanma: genlik zamanla azalır ama sönmez.
            float rot = Mathf.Sin(s.t * 75f) * 16f * (0.35f + 0.65f * (1f - k));
            s.rt.localRotation = Quaternion.Euler(0f, 0f, rot);

            // Darbede hızla şişer, sonra patlamadan önce biraz toplanır.
            float scale = s.t < 0.06f
                ? Mathf.Lerp(1f, 1.35f, s.t / 0.06f)
                : Mathf.Lerp(1.35f, 1.15f, (s.t - 0.06f) / (ShakeSeconds - 0.06f));
            s.rt.localScale = new Vector3(scale, scale, 1f);

            // Beyaz parlama → sıcak kırmızı.
            s.star.color = Color.Lerp(Color.white, HotColor, Mathf.Clamp01((s.t - 0.05f) / 0.20f));

            UpdateCracks(s);

            if (s.t >= ShakeSeconds) Burst(s);
            return true;
        }

        float u = s.t - ShakeSeconds;

        // Patlama sonrası: küçülüp yaylanarak yerine oturur.
        float spring = 1f - 0.25f * Mathf.Exp(-9f * u) * Mathf.Cos(22f * u);
        s.rt.localScale = new Vector3(spring, spring, 1f);
        s.rt.localRotation = Quaternion.identity;
        s.star.color = Color.Lerp(Color.white, s.off, Mathf.Clamp01(u / 0.12f));

        if (u >= PopSeconds)
        {
            s.rt.localScale = Vector3.one;
            s.star.color = s.off;
            s.playing = false;
            return false;
        }
        return true;
    }

    private bool TickShard(Shard sh, float dt)
    {
        sh.age += dt;
        if (sh.age >= sh.life)
        {
            Deactivate(sh);
            return false;
        }

        sh.vel.y -= ShardGravity * dt;
        sh.vel.x *= Mathf.Max(0f, 1f - 1.2f * dt);
        sh.pos += sh.vel * dt;
        sh.rot += sh.rotVel * dt;

        float k = sh.age / sh.life;
        float alpha = k < 0.5f ? 1f : 1f - (k - 0.5f) / 0.5f;
        float scale = Mathf.Lerp(1f, 0.45f, k);

        Color c = sh.color;
        c.a = alpha;
        sh.img.color = c;
        sh.rt.localScale = new Vector3(scale, scale, 1f);
        sh.rt.localPosition = new Vector3(sh.pos.x, sh.pos.y, 0f);
        sh.rt.localRotation = Quaternion.Euler(0f, 0f, sh.rot);
        return true;
    }

    // ---------------------------------------------------------------- ÇATLAK

    private void UpdateCracks(StarState s)
    {
        if (s.t < CrackStart) return;
        EnsureCracks(s);

        // Yıldız 64 pikselden farklı boyutluysa çatlaklar da ölçeklensin.
        float f = s.rt.rect.width > 1f ? s.rt.rect.width / 64f : 1f;
        int segments = s.cracks.Length;
        float perSegment = CrackGrowSeconds / segments;

        for (int i = 0; i < segments; i++)
        {
            float p = Mathf.Clamp01((s.t - CrackStart - i * perSegment) / perSegment);
            Image crack = s.cracks[i];
            if (p <= 0f)
            {
                if (crack.gameObject.activeSelf) crack.gameObject.SetActive(false);
                continue;
            }

            Vector2 a = CrackPoints[i] * f;
            Vector2 b = CrackPoints[i + 1] * f;
            Vector2 end = Vector2.Lerp(a, b, p);
            Vector2 d = b - a;

            var r = crack.rectTransform;
            r.anchoredPosition = (a + end) * 0.5f;
            r.sizeDelta = new Vector2(d.magnitude * p, 3.5f * f);
            r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            if (!crack.gameObject.activeSelf) crack.gameObject.SetActive(true);
        }
    }

    private void EnsureCracks(StarState s)
    {
        if (s.cracks != null) return;

        s.cracks = new Image[CrackPoints.Length - 1];
        for (int i = 0; i < s.cracks.Length; i++)
        {
            var go = new GameObject("Crack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var r = (RectTransform)go.transform;
            r.SetParent(s.rt, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);

            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            img.color = CrackColor;

            go.SetActive(false);
            s.cracks[i] = img;
        }
    }

    // ---------------------------------------------------------------- PATLAMA / PARÇALAR

    private void Burst(StarState s)
    {
        s.burst = true;

        if (s.cracks != null)
        {
            for (int i = 0; i < s.cracks.Length; i++) s.cracks[i].gameObject.SetActive(false);
        }

        SpawnShards(s);
    }

    private void SpawnShards(StarState s)
    {
        EnsureContainer();

        Vector3 center3 = container.InverseTransformPoint(s.rt.position);
        var center = new Vector2(center3.x, center3.y);

        for (int i = 0; i < ShardCount; i++)
        {
            Shard sh = GetShard();

            float angle = (i + Random.Range(-0.35f, 0.35f)) / ShardCount * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            // Yarısı minik yıldız, yarısı düz kırık parça.
            bool mini = (i % 2) == 0;
            float size = mini ? Random.Range(16f, 24f) : Random.Range(7f, 12f);

            sh.pos = center + dir * 8f;
            sh.vel = dir * Random.Range(220f, 520f) + Vector2.up * Random.Range(80f, 220f);
            sh.rot = Random.Range(0f, 360f);
            sh.rotVel = Random.Range(-720f, 720f);
            sh.age = 0f;
            sh.life = Random.Range(0.50f, 0.80f);
            sh.color = mini ? s.on : Color.Lerp(s.on, Color.white, 0.45f);

            sh.img.sprite = mini ? s.star.sprite : null;
            sh.rt.sizeDelta = mini ? new Vector2(size, size) : new Vector2(size, size * Random.Range(0.6f, 1.6f));
            sh.rt.localScale = new Vector3(1f, 1f, 1f);
            sh.rt.localPosition = new Vector3(sh.pos.x, sh.pos.y, 0f);
            sh.rt.localRotation = Quaternion.Euler(0f, 0f, sh.rot);
            sh.img.color = sh.color;

            sh.active = true;
            sh.rt.gameObject.SetActive(true);
        }
    }

    private Shard GetShard()
    {
        for (int i = 0; i < shards.Count; i++)
        {
            if (!shards[i].active) return shards[i];
        }

        var go = new GameObject("Shard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var r = (RectTransform)go.transform;
        r.SetParent(container, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);

        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        go.SetActive(false);

        var shard = new Shard { rt = r, img = img };
        shards.Add(shard);
        return shard;
    }

    private static void Deactivate(Shard sh)
    {
        sh.active = false;
        if (sh.rt != null) sh.rt.gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------- YARDIMCI

    private StarState Find(Image star)
    {
        for (int i = 0; i < states.Count; i++)
        {
            if (states[i].star == star) return states[i];
        }
        return null;
    }

    private static void ResetVisual(StarState s)
    {
        if (s.star != null)
        {
            s.rt.localRotation = Quaternion.identity;
            s.rt.localScale = Vector3.one;
        }

        if (s.cracks != null)
        {
            for (int i = 0; i < s.cracks.Length; i++)
            {
                if (s.cracks[i] != null) s.cracks[i].gameObject.SetActive(false);
            }
        }
    }

    private void EnsureContainer()
    {
        if (container != null) return;

        var go = new GameObject("StarFx", typeof(RectTransform));
        container = (RectTransform)go.transform;
        container.SetParent(transform, false);
        container.anchorMin = Vector2.zero;
        container.anchorMax = Vector2.one;
        container.offsetMin = Vector2.zero;
        container.offsetMax = Vector2.zero;
        container.SetAsLastSibling();
    }
}
