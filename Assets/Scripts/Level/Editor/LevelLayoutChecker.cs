#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Seviye yerleşimi çözülebilir mi? (Yapılacaklar 10.x seviye üretimi için yardımcı araç)
///
/// GDD Bölüm 5: her seviye en büyük/en zor araçla (Vanto) tamamlanabilmelidir. Bu araç seviye prefab'ındaki sabit engelleri
/// (çitler, duvarlar, koniler, bariyerler, park halindeki araçlar) okur ve Vanto ölçülerinde, bisiklet modeliyle
/// (arka aks referanslı) bir A* arama yapar. Hedef: araç gövdesinin dört köşesi park hedefinin içinde ve açı sınırı içinde.
///
/// Çıktı: çözülebilir mi, yol uzunluğu, vites değiştirme sayısı (zorluk göstergesi). Kontrol, oyundaki fiziğin birebir
/// benzetimi değildir; kasıtlı olarak biraz temkinlidir (direksiyon açısı kısılır, engeller şişirilir, koniler sabit sayılır).
/// Menü: Parking School > Level > Check Selected Level Prefab(s)
/// </summary>
public static class LevelLayoutChecker
{
    // ---- Araç modeli (Vanto, LevelMetrics ile aynı) ----
    private const float Wheelbase = 1.62f;
    private const float RearToFront = 2.235f;           // arka aks -> ön tampon
    private const float RearOverhang = 3.25f - 2.235f;  // arka aks -> arka tampon
    private static float HalfWidth = 0.78f;              // 0.75 gövde + küçük güvenlik
    private const float EndPad = 0.03f;
    private static float SteerDegrees = 20f;
    private static float GearPenalty = 4f;               // vites değişimi maliyeti (zorluk analizinde yükseltilir)
    private static float HeurWeight = 1.3f;              // A* sezgisel ağırlığı (1 = en iyi çözüm)
    private static bool NoReverse;                   // yalnızca ileri gidilerek çözülebilir mi? (geri manevra zorunluluğu testi)
    private static bool SkipCones;                    // zorluk analizinde tüm konileri birlikte yok say
    private static Transform SkipRoot;                   // zorluk analizinde geçici olarak yok sayılan engel kökü             // oyundaki 23 dereceden biraz kısık: temkinli

    // ---- Arama ----
    private const float StepLength = 0.6f;
    private const float SampleLength = 0.15f;
    private const float CellSize = 0.25f;
    private const int AngleBins = 72;
    private static float MinX = -26f, MaxX = 26f, MinZ = -20f, MaxZ = 36f; // CheckContents içinde seviyenin zemin boyutuna göre genişler (büyük arenalar için)
    private static int MaxExpansions = 400000;

    private struct Obb
    {
        public float cx, cz;       // merkez
        public float ax, az;       // birinci eksen (birim)
        public float hx, hz;       // yarı boyutlar (birinci eksen, ona dik eksen)
        public float minX, maxX, minZ, maxZ; // AABB
    }

    private struct Node
    {
        public float x, z, th;
        public float g;
        public int parent;
        public sbyte dir;
        public sbyte steer;
    }

    public sealed class Result
    {
        public bool solvable;
        public float pathLength;
        public int gearChanges;
        public int expansions;
        public float cost;
        public string message;
        public List<Vector3> path = new List<Vector3>(); // x, z, yaw(derece)
    }

    [MenuItem("Parking School/Level/Check Selected Level Prefab(s)")]
    private static void CheckSelected()
    {
        var sb = new StringBuilder();
        foreach (UnityEngine.Object o in Selection.objects)
        {
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab")) continue;
            sb.AppendLine(Describe(path));
        }
        Debug.Log(sb.Length > 0 ? sb.ToString() : "Seviye prefab'ı seçilmedi.");
    }

    /// <summary>Prefab yolunu kontrol eder, tek satırlık özet döndürür.</summary>
    public static string Describe(string prefabPath)
    {
        Result r = Check(prefabPath);
        string name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        if (!r.solvable) return name + ": ÇÖZÜLEMEDİ (" + r.message + ")";
        return name + ": çözülebilir | yol " + r.pathLength.ToString("F1") + " m | vites değişimi " + r.gearChanges + " | düğüm " + r.expansions;
    }

    /// <summary>
    /// Manevra payı: araç yarı genişliği 0,1 m'lik adımlarla şişirilerek seviye hâlâ çözülüyor mu bakılır.
    /// Pay ne kadar büyükse seviye o kadar rahat (hata affeder). Kolay seviyeler 0,5+ ; çok dar seviyeler 0,1 civarı çıkar.
    /// 0,6 üstü anlamsızdır (park hedefinin kendisi sınır koyar). Temel çözüm (pay 0) çözülemezse -1 döner.
    /// </summary>
    public static string DescribeWithMargin(string prefabPath)
    {
        float baseHalf = 0.78f;
        float lastOk = -1f;
        Result first = null;
        try
        {
            for (int i = 0; i <= 6; i++)
            {
                float pad = i * 0.1f;
                HalfWidth = baseHalf + pad;
                Result r = Check(prefabPath);
                if (first == null) first = r;
                if (!r.solvable) break;
                lastOk = pad;
            }
        }
        finally
        {
            HalfWidth = baseHalf;
        }

        string name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        if (lastOk < 0f) return name + ": ÇÖZÜLEMEDİ (" + (first != null ? first.message : "?") + ")";
        return name + ": çözülebilir | yol " + first.pathLength.ToString("F1") + " m | vites " + first.gearChanges
            + " | düğüm " + first.expansions + " | manevra payı +" + lastOk.ToString("F1") + " m";
    }

    /// <summary>
    /// Gereken direksiyon: araç yarı genişliği +0,2 m şişirilmiş halde, direksiyon açısı kademeli kısılarak seviye hâlâ çözülüyor mu bakılır.
    /// Dönen sayı seviyeyi çözmek için gereken en küçük direksiyon açısıdır (derece). Küçük sayı = rahat (az dönüşle çözülür),
    /// 20'ye yakın sayı = keskin dönüş gerekir (sıkışık). Ayrıca vites sayısı ve düğüm sayısı birlikte zorluk göstergesidir.
    /// </summary>
    public static string DescribeRobust(string prefabPath)
    {
        float baseHalf = 0.78f, baseSteer = 20f;
        float[] steers = { 20f, 16f, 13f, 10f, 8f, 6f };
        float lowest = -1f;
        Result first = null;
        try
        {
            HalfWidth = baseHalf + 0.2f;
            for (int i = 0; i < steers.Length; i++)
            {
                SteerDegrees = steers[i];
                Result r = Check(prefabPath);
                if (first == null) first = r;
                if (!r.solvable) break;
                lowest = steers[i];
            }
        }
        finally
        {
            HalfWidth = baseHalf;
            SteerDegrees = baseSteer;
        }

        string name = System.IO.Path.GetFileNameWithoutExtension(prefabPath);
        if (lowest < 0f) return name + ": +0,2 m payla ÇÖZÜLEMEDİ (" + (first != null ? first.message : "?") + ")";
        return name + ": +0.2 m payla en az " + lowest.ToString("F0") + "° direksiyonla çözülür | yol " + first.pathLength.ToString("F1")
            + " m | vites " + first.gearChanges + " | düğüm " + first.expansions;
    }

    public static Result Check(string prefabPath)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            return CheckContents(contents);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>Arama ızgarasını seviyenin zemin boyutuna göre genişletir (varsayılan -26..26 x -20..36 sınırının altına inmez). Büyük arenalar için.</summary>
    private static void FitBoundsToFloor(GameObject root)
    {
        MinX = -26f; MaxX = 26f; MinZ = -20f; MaxZ = 36f; MaxExpansions = 400000;
        Transform floor = root.transform.Find("Floor");
        if (floor == null) return;
        bool has = false; Bounds b = new Bounds();
        foreach (Renderer r in floor.GetComponentsInChildren<Renderer>(true))
        {
            if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
        }
        if (!has) return;
        MinX = Mathf.Min(MinX, b.min.x - 3f); MaxX = Mathf.Max(MaxX, b.max.x + 3f);
        MinZ = Mathf.Min(MinZ, b.min.z - 3f); MaxZ = Mathf.Max(MaxZ, b.max.z + 3f);
        if ((MaxX - MinX) * (MaxZ - MinZ) > 3500f) MaxExpansions = 1200000;
    }

    private static Result CheckContents(GameObject root)
    {
        var result = new Result();

        LevelRoot levelRoot = root.GetComponent<LevelRoot>();
        if (levelRoot == null || levelRoot.Target == null)
        {
            result.message = "LevelRoot ya da ParkingTarget yok";
            return result;
        }

        FitBoundsToFloor(root);
        List<Obb> obstacles = CollectObstacles(root);
        Obb goalRect = TargetRect(levelRoot.Target);
        float goalYaw = levelRoot.Target.transform.eulerAngles.y * Mathf.Deg2Rad;

        Transform spawn = levelRoot.CarSpawnPoint;
        float startYaw = spawn.eulerAngles.y * Mathf.Deg2Rad;
        Vector3 sp = spawn.position;

        // Spawn noktası gövde ortası kabul edilir; arama arka aks referanslı olduğundan arka aksı geriye kaydırırız.
        float centerToRear = (RearToFront - RearOverhang) * 0.5f;
        float rx = sp.x - Mathf.Sin(startYaw) * centerToRear;
        float rz = sp.z - Mathf.Cos(startYaw) * centerToRear;

        if (Collides(rx, rz, startYaw, obstacles))
        {
            result.message = "başlangıç noktasında çakışma";
            return result;
        }

        return Search(rx, rz, startYaw, goalRect, goalYaw, obstacles, result);
    }

    // ------------------------------------------------------------------ ENGELLER

    private static List<Obb> CollectObstacles(GameObject root)
    {
        var list = new List<Obb>();

        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger) continue;
            if (!c.gameObject.activeInHierarchy) continue;
            if (SkipRoot != null && c.transform.IsChildOf(SkipRoot)) continue;
            if (SkipCones && c.name.StartsWith("Cone")) continue;
            if (c.GetComponentInParent<ParkingTarget>() != null) continue;

            bool underFloor = false;
            Transform p = c.transform;
            while (p != null && p != root.transform)
            {
                if (p.name == "Floor" || p.name == "Ground_Grass") { underFloor = true; break; }
                p = p.parent;
            }
            if (underFloor) continue;

            Bounds wb = c.bounds;
            if (wb.max.y < 0.12f) continue; // araç üzerinden geçebileceği kadar alçak

            BoxCollider box = c as BoxCollider;
            if (box != null)
            {
                Transform t = box.transform;
                Vector3 centerW = t.TransformPoint(box.center);
                Vector3 ls = t.lossyScale;
                Vector3 axisX = t.right; axisX.y = 0f;
                if (axisX.sqrMagnitude < 1e-4f) { list.Add(FromAabb(wb)); continue; }
                axisX.Normalize();
                list.Add(MakeObb(centerW.x, centerW.z, axisX.x, axisX.z,
                    Mathf.Abs(box.size.x * ls.x) * 0.5f, Mathf.Abs(box.size.z * ls.z) * 0.5f));
            }
            else
            {
                list.Add(FromAabb(wb));
            }
        }

        // Park halindeki araçlar oyun başlayınca doğar; editörde spawner yerlerine kutu koyarız.
        // En büyük park araç modeli (Delivery) 1.5 x 3.25 m: temkinli olarak hepsi o ölçüde alınır.
        foreach (ParkedCarSpawner s in root.GetComponentsInChildren<ParkedCarSpawner>(true))
        {
            if (SkipRoot != null && s.transform.IsChildOf(SkipRoot)) continue;
            Transform t = s.transform;
            Vector3 fwd = t.forward; fwd.y = 0f; fwd.Normalize();
            list.Add(MakeObb(t.position.x, t.position.z, fwd.z, -fwd.x, 0.75f, 1.625f));
        }

        return list;
    }

    private static Obb FromAabb(Bounds b)
    {
        return MakeObb(b.center.x, b.center.z, 1f, 0f, b.extents.x, b.extents.z);
    }

    private static Obb MakeObb(float cx, float cz, float ax, float az, float hx, float hz)
    {
        var o = new Obb { cx = cx, cz = cz, ax = ax, az = az, hx = hx, hz = hz };
        float ex = Mathf.Abs(ax) * hx + Mathf.Abs(az) * hz;
        float ez = Mathf.Abs(az) * hx + Mathf.Abs(ax) * hz;
        o.minX = cx - ex; o.maxX = cx + ex; o.minZ = cz - ez; o.maxZ = cz + ez;
        return o;
    }

    private static Obb TargetRect(ParkingTarget target)
    {
        BoxCollider box = target.GetComponent<BoxCollider>();
        if (box == null) box = target.GetComponentInChildren<BoxCollider>();
        Transform t = target.transform;
        float yaw = t.eulerAngles.y * Mathf.Deg2Rad;
        // ParkingTarget: alan boyutu + kenar toleransı (0.15) kadar taşmaya izin.
        float w = box != null ? box.size.x * 0.5f : 1.25f;
        float l = box != null ? box.size.z * 0.5f : 2f;
        return MakeObb(t.position.x, t.position.z, Mathf.Cos(yaw), -Mathf.Sin(yaw), w + 0.15f, l + 0.15f);
    }

    // ------------------------------------------------------------------ ÇARPIŞMA

    private static Obb CarBox(float rx, float rz, float th)
    {
        float s = Mathf.Sin(th), c = Mathf.Cos(th);
        float centerOffset = (RearToFront - RearOverhang) * 0.5f;
        float halfLen = (RearToFront + RearOverhang) * 0.5f + EndPad;
        // Birinci eksen = sağ (cos, -sin) yarı genişlik; ikinci eksen = ileri (sin, cos) yarı uzunluk.
        return MakeObb(rx + s * centerOffset, rz + c * centerOffset, c, -s, HalfWidth, halfLen);
    }

    private static bool Collides(float rx, float rz, float th, List<Obb> obstacles)
    {
        Obb car = CarBox(rx, rz, th);

        for (int i = 0; i < obstacles.Count; i++)
        {
            Obb o = obstacles[i];
            if (o.maxX < car.minX || o.minX > car.maxX || o.maxZ < car.minZ || o.minZ > car.maxZ) continue;
            if (Overlap(car, o)) return true;
        }
        return false;
    }

    private static bool Overlap(Obb a, Obb b)
    {
        float dx = b.cx - a.cx, dz = b.cz - a.cz;
        if (Separated(a.ax, a.az, dx, dz, a, b)) return false;
        if (Separated(-a.az, a.ax, dx, dz, a, b)) return false;
        if (Separated(b.ax, b.az, dx, dz, a, b)) return false;
        if (Separated(-b.az, b.ax, dx, dz, a, b)) return false;
        return true;
    }

    private static bool Separated(float ux, float uz, float dx, float dz, Obb a, Obb b)
    {
        float dist = Mathf.Abs(dx * ux + dz * uz);
        float ra = a.hx * Mathf.Abs(a.ax * ux + a.az * uz) + a.hz * Mathf.Abs(-a.az * ux + a.ax * uz);
        float rb = b.hx * Mathf.Abs(b.ax * ux + b.az * uz) + b.hz * Mathf.Abs(-b.az * ux + b.ax * uz);
        return dist > ra + rb;
    }

    // ------------------------------------------------------------------ HEDEF

    private static bool InGoal(float rx, float rz, float th, Obb goal, float goalYaw)
    {
        float diff = Mathf.Abs(Mathf.DeltaAngle(th * Mathf.Rad2Deg, goalYaw * Mathf.Rad2Deg));
        diff = Mathf.Min(diff, 180f - diff);
        if (diff > 11f) return false; // oyundaki sınır 12 derece, 1 derece güvenlik

        Obb car = CarBox(rx, rz, th);
        float halfLen = (RearToFront + RearOverhang) * 0.5f;
        float fx = -car.az, fz = car.ax; // ileri yön
        for (int sx = -1; sx <= 1; sx += 2)
        {
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float px = car.cx + car.ax * HalfWidth * 0.96f * sx + fx * halfLen * sz;
                float pz = car.cz + car.az * HalfWidth * 0.96f * sx + fz * halfLen * sz;
                float lx = px - goal.cx, lz = pz - goal.cz;
                float u = lx * goal.ax + lz * goal.az;
                float v = -lx * goal.az + lz * goal.ax;
                if (Mathf.Abs(u) > goal.hx || Mathf.Abs(v) > goal.hz) return false;
            }
        }
        return true;
    }

    // ------------------------------------------------------------------ ARAMA

    private static Result Search(float sx, float sz, float sth, Obb goal, float goalYaw, List<Obb> obstacles, Result result)
    {
        int nx = Mathf.CeilToInt((MaxX - MinX) / CellSize);
        int nz = Mathf.CeilToInt((MaxZ - MinZ) / CellSize);
        float[] best = new float[nx * nz * AngleBins * 2];
        for (int i = 0; i < best.Length; i++) best[i] = float.MaxValue;

        var nodes = new List<Node>(1 << 16);
        var heap = new List<KeyValuePair<float, int>>(1 << 16);

        float[] steers = { -SteerDegrees, -SteerDegrees * 0.5f, 0f, SteerDegrees * 0.5f, SteerDegrees };
        float goalX = goal.cx, goalZ = goal.cz;

        nodes.Add(new Node { x = sx, z = sz, th = NormalizeAngle(sth), g = 0f, parent = -1, dir = 0, steer = 2 });
        HeapPush(heap, 0f, 0);

        int goalNode = -1;
        int expansions = 0;
        int samples = Mathf.CeilToInt(StepLength / SampleLength);

        while (heap.Count > 0 && expansions < MaxExpansions && goalNode < 0)
        {
            int idx = HeapPop(heap);
            Node cur = nodes[idx];

            int key = StateKey(cur.x, cur.z, cur.th, cur.dir, nx, nz);
            if (key < 0) continue;
            if (cur.g > best[key] + 1e-4f) continue;
            expansions++;

            for (int d = -1; d <= 1 && goalNode < 0; d += 2)
            {
                if (NoReverse && d < 0) continue;
                for (int si = 0; si < steers.Length && goalNode < 0; si++)
                {
                    float tanD = Mathf.Tan(steers[si] * Mathf.Deg2Rad);
                    float x = cur.x, z = cur.z, th = cur.th;
                    bool blocked = false;
                    bool reachedGoal = false;
                    float travelled = 0f;

                    for (int s = 1; s <= samples; s++)
                    {
                        Advance(ref x, ref z, ref th, d * SampleLength, tanD);
                        travelled += SampleLength;
                        if (x < MinX + 1f || x > MaxX - 1f || z < MinZ + 1f || z > MaxZ - 1f) { blocked = true; break; }
                        if (Collides(x, z, th, obstacles)) { blocked = true; break; }
                        if (InGoal(x, z, th, goal, goalYaw)) { reachedGoal = true; break; }
                    }

                    if (blocked) continue;

                    float nth = NormalizeAngle(th);
                    float cost = cur.g + travelled * (d < 0 ? 1.25f : 1f);
                    if (cur.dir != 0 && cur.dir != d) cost += GearPenalty;
                    if (si != cur.steer) cost += 0.15f;

                    Node child = new Node { x = x, z = z, th = nth, g = cost, parent = idx, dir = (sbyte)d, steer = (sbyte)si };

                    if (reachedGoal)
                    {
                        nodes.Add(child);
                        goalNode = nodes.Count - 1;
                        continue;
                    }

                    int ck = StateKey(x, z, nth, d, nx, nz);
                    if (ck < 0) continue;
                    if (cost >= best[ck] - 1e-4f) continue;
                    best[ck] = cost;

                    nodes.Add(child);
                    float h = Mathf.Sqrt((x - goalX) * (x - goalX) + (z - goalZ) * (z - goalZ));
                    HeapPush(heap, cost + h * HeurWeight, nodes.Count - 1);
                }
            }
        }

        result.expansions = expansions;

        if (goalNode < 0)
        {
            result.message = expansions >= MaxExpansions ? "arama sınırına ulaşıldı" : "hedefe giden yol yok";
            return result;
        }

        var rev = new List<Node>();
        for (int i = goalNode; i >= 0; i = nodes[i].parent) rev.Add(nodes[i]);
        rev.Reverse();

        int lastDir = 0;
        float length = 0f;
        for (int i = 1; i < rev.Count; i++)
        {
            Node a = rev[i - 1], b = rev[i];
            length += Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.z - a.z) * (b.z - a.z));
            if (lastDir != 0 && b.dir != lastDir) result.gearChanges++;
            lastDir = b.dir;
        }
        for (int i = 0; i < rev.Count; i++) result.path.Add(new Vector3(rev[i].x, rev[i].z, rev[i].th * Mathf.Rad2Deg));

        result.solvable = true;
        result.cost = nodes[goalNode].g;
        result.pathLength = length;
        return result;
    }

    private static void Advance(ref float x, ref float z, ref float th, float s, float tanDelta)
    {
        if (Mathf.Abs(tanDelta) < 1e-4f)
        {
            x += s * Mathf.Sin(th);
            z += s * Mathf.Cos(th);
            return;
        }

        float r = Wheelbase / tanDelta;
        float th2 = th + s / r;
        float nx = x + r * (Mathf.Cos(th) - Mathf.Cos(th2));
        float nz = z + r * (Mathf.Sin(th2) - Mathf.Sin(th));
        x = nx; z = nz; th = th2;
    }

    private static float NormalizeAngle(float a)
    {
        float twoPi = Mathf.PI * 2f;
        a %= twoPi;
        if (a < 0f) a += twoPi;
        return a;
    }

    private static int StateKey(float x, float z, float th, int dir, int nx, int nz)
    {
        int ix = Mathf.FloorToInt((x - MinX) / CellSize);
        int iz = Mathf.FloorToInt((z - MinZ) / CellSize);
        if (ix < 0 || iz < 0 || ix >= nx || iz >= nz) return -1;
        int it = Mathf.Clamp((int)(NormalizeAngle(th) / (Mathf.PI * 2f) * AngleBins), 0, AngleBins - 1);
        int di = dir < 0 ? 1 : 0;
        return (((ix * nz + iz) * AngleBins) + it) * 2 + di;
    }

    // ------------------------------------------------------------------ ZORLUK ANALİZİ

    /// <summary>Bir seviyenin zorluk ölçütleri (Analyze sonucu).</summary>
    public sealed class DifficultyInfo
    {
        public string name;
        public bool solvable;
        public string message;
        public float pathLength;          // en az vitesli çözümün yol uzunluğu (m)
        public int minGears;              // en az vites değişimi
        public bool requiresReverse;      // yalnızca ileri gidilerek çözülemiyorsa true: geri manevra zorunlu
        public float margin = -1f;        // manevra payı: araç yarı genişliği bu kadar şişirilince hâlâ çözülür (m)
        public float openPathLength;      // tüm Obstacles kaldırılınca yol uzunluğu (m)
        public int openGears;             // tüm Obstacles kaldırılınca vites değişimi
        public float baseCost;
        public float coneDelta = -1f;      // tüm koniler kaldırılınca çözüm maliyetine etkisi (-1: koni yok)
        public readonly List<KeyValuePair<string, float>> effects = new List<KeyValuePair<string, float>>(); // engel -> çözüm maliyetine etkisi
    }

    /// <summary>
    /// Zorluk analizi: en az vites değişimi, manevra payı (en dar geçiş), engelsiz yola göre sapma ve her engel grubunun çözümü gerçekten
    /// değiştirip değiştirmediği (etkisiz engel = dekor/ada). Obstacles altındaki her çocuk bir engel grubudur.
    /// </summary>
    public static DifficultyInfo Analyze(string prefabPath, bool effects = true)
    {
        var info = new DifficultyInfo { name = System.IO.Path.GetFileNameWithoutExtension(prefabPath) };
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        float baseHalf = 0.78f, baseSteer = 20f;
        try
        {
            SkipRoot = null; GearPenalty = 4f; HeurWeight = 1.3f; HalfWidth = baseHalf; SteerDegrees = baseSteer;
            Result basic = CheckContents(root);
            if (!basic.solvable) { info.message = basic.message; return info; }
            info.solvable = true;

            // Geri manevra zorunlu mu? Geri vites yasaklanınca çözüm kalmıyorsa evet.
            NoReverse = true;
            Result fwdOnly = CheckContents(root);
            NoReverse = false;
            info.requiresReverse = !fwdOnly.solvable;

            // En az vitesli çözüm (vites maliyeti yüksek, sezgisel ağırlık 1)
            GearPenalty = 30f; HeurWeight = 1f;
            Result minG = CheckContents(root);
            if (!minG.solvable) minG = basic;
            info.pathLength = minG.pathLength;
            info.minGears = minG.gearChanges;
            info.baseCost = minG.cost;

            // Manevra payı
            GearPenalty = 4f; HeurWeight = 1.3f;
            float lastOk = -1f;
            for (int i = 0; i <= 6; i++)
            {
                HalfWidth = baseHalf + i * 0.1f;
                Result r = CheckContents(root);
                if (!r.solvable) break;
                lastOk = i * 0.1f;
            }
            HalfWidth = baseHalf;
            info.margin = lastOk;

            // Engel etkileri (en az vites modunda, karşılaştırma tutarlı olsun)
            GearPenalty = 30f; HeurWeight = 1f;
            Transform obstacles = root.transform.Find("Obstacles");
            if (obstacles != null)
            {
                for (int i = 0; i < obstacles.childCount; i++)
                {
                    Transform child = obstacles.GetChild(i);
                    if (!effects || child.name.StartsWith("Cone") || child.name.StartsWith("ParkedSpot") || child.name.StartsWith("Wall_Pillar")) continue;
                    SkipRoot = child;
                    Result r = CheckContents(root);
                    float delta = r.solvable ? info.baseCost - r.cost : 999f;
                    info.effects.Add(new KeyValuePair<string, float>(child.name, delta));
                }

                SkipRoot = null;
                bool hasCones = false;
                for (int ci = 0; ci < obstacles.childCount; ci++) if (obstacles.GetChild(ci).name.StartsWith("Cone")) { hasCones = true; break; }
                if (hasCones)
                {
                    SkipCones = true;
                    Result noCones = CheckContents(root);
                    SkipCones = false;
                    info.coneDelta = noCones.solvable ? info.baseCost - noCones.cost : 999f;
                }

                SkipRoot = obstacles;
                Result open = CheckContents(root);
                if (open.solvable) { info.openPathLength = open.pathLength; info.openGears = open.gearChanges; }
            }
        }
        finally
        {
            SkipRoot = null; SkipCones = false; NoReverse = false; GearPenalty = 4f; HeurWeight = 1.3f; HalfWidth = baseHalf; SteerDegrees = baseSteer;
            PrefabUtility.UnloadPrefabContents(root);
        }
        return info;
    }

    /// <summary>Analyze sonucunu okunur rapor olarak döndürür. Etkisiz engeller (maliyet farkı eşiğin altında) ayrıca listelenir.</summary>
    public static string DescribeDifficulty(string prefabPath, float ineffectiveBelow = 2f)
    {
        DifficultyInfo d = Analyze(prefabPath);
        if (!d.solvable) return d.name + ": ÇÖZÜLEMEDİ (" + d.message + ")";
        var sb = new StringBuilder();
        sb.Append(d.name + ": yol " + d.pathLength.ToString("F1") + " m (engelsiz " + d.openPathLength.ToString("F1") + " m, vites " + d.openGears + ")"
            + " | en az vites " + d.minGears + " | manevra payı +" + d.margin.ToString("F1") + " m");
        var dead = new List<string>();
        foreach (var e in d.effects) if (e.Value < ineffectiveBelow) dead.Add(e.Key + "(Δ" + (e.Value >= 999f ? "∞" : e.Value.ToString("F1")) + ")");
        sb.Append(" | etkisiz engel: " + (dead.Count == 0 ? "yok" : string.Join(", ", dead.ToArray())));
        return sb.ToString();
    }

    /// <summary>Her engel grubunun etkisini satır satır listeler (hata ayıklama).</summary>
    public static string DescribeEffects(string prefabPath)
    {
        DifficultyInfo d = Analyze(prefabPath);
        var sb = new StringBuilder(d.name + " engel etkileri (maliyet farkı):\n");
        foreach (var e in d.effects) sb.AppendLine("  " + e.Key + ": " + (e.Value >= 999f ? "∞" : e.Value.ToString("F1")));
        return sb.ToString();
    }

    [MenuItem("Parking School/Level/Difficulty Report For Selected Level Prefab(s)")]
    private static void DifficultySelected()
    {
        var sb = new StringBuilder();
        foreach (UnityEngine.Object o in Selection.objects)
        {
            string p = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(p) || !p.EndsWith(".prefab")) continue;
            sb.AppendLine(DescribeDifficulty(p));
        }
        Debug.Log(sb.Length > 0 ? sb.ToString() : "Seviye prefab'ı seçilmedi.");
    }


    // ------------------------------------------------------------------ YIĞIN

    private static void HeapPush(List<KeyValuePair<float, int>> heap, float key, int value)
    {
        heap.Add(new KeyValuePair<float, int>(key, value));
        int i = heap.Count - 1;
        while (i > 0)
        {
            int p = (i - 1) / 2;
            if (heap[p].Key <= heap[i].Key) break;
            KeyValuePair<float, int> tmp = heap[p]; heap[p] = heap[i]; heap[i] = tmp;
            i = p;
        }
    }

    private static int HeapPop(List<KeyValuePair<float, int>> heap)
    {
        int result = heap[0].Value;
        int last = heap.Count - 1;
        heap[0] = heap[last];
        heap.RemoveAt(last);
        int i = 0;
        while (true)
        {
            int l = i * 2 + 1, r = l + 1, m = i;
            if (l < heap.Count && heap[l].Key < heap[m].Key) m = l;
            if (r < heap.Count && heap[r].Key < heap[m].Key) m = r;
            if (m == i) break;
            KeyValuePair<float, int> tmp = heap[m]; heap[m] = heap[i]; heap[i] = tmp;
            i = m;
        }
        return result;
    }
}
#endif
