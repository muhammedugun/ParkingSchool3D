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
    public static bool DisableReachPrefilter; // hata ayıklama: ön elemeyi kapatıp tam aramayı zorlar (ön elemenin doğruluğunu sınamak için)
    private static float MaxSeconds = 45f; // tek arama için duvar saati sınırı (editörün donmasını önler)

    // ---- Çarpışma ızgarası (geniş faz): engeller 2 m'lik hücrelere kaydedilir, araç yalnızca kaplediği hücreleri tarar ----
    private const float GridCell = 2f;
    private sealed class Grid
    {
        public List<Obb> obs;
        public List<int>[] cells;
        public int[] stamp;
        public int counter;
    }
    private static Grid[] grids;   // kat başına çarpışma ızgarası (çok katlı olmayan seviyede tek eleman)
    private static int gridW, gridH;

    // ---- Çok katlı mod: seviyede 'Slabs' grubu varsa açılır ----
    private sealed class RampLink { public float px, pz, yaw, W, L, DW, DL; public int a, b; }
    private static List<RampLink> links;
    private static float[] levels;                 // kat yükseklikleri (0 = zemin kat)
    private const string MultiFloorMarker = "Slabs";
    private const float FloorTolerance = 0.6f;
    private const float SpanBottom = 0.12f;        // aracın taban payı: bundan alçak engeller geçilir
    private const float SpanTop = 1.9f;            // araç + pay yüksekliği: tavan/döşeme bunun altındaysa engeldir
    private static float gridMinX, gridMinZ;

    private struct Obb
    {
        public float cx, cz;       // merkez
        public float ax, az;       // birinci eksen (birim)
        public float hx, hz;       // yarı boyutlar (birinci eksen, ona dik eksen)
        public float minX, maxX, minZ, maxZ; public float yMin, yMax; // AABB
    }

    private struct Node
    {
        public float x, z, th;
        public float g;
        public int parent;
        public sbyte dir;
        public sbyte steer;
        public byte fl;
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
        public int rampCount;        // seviyedeki rampa sayisi (E3)
        public bool goalOnDeck;      // hedef rampa platformunda mi
        public float seconds;        // arama süresi (sn)
        public int obstacleCount;    // aramadaki engel sayısı
        public bool timedOut;
        public int floorCount;       // çok katlı modda kat sayısı (1 = düz seviye)        // zaman sınırına takıldı mı
    }

    // ------------------------------------------------------------------ ÇOK KATLI MOD
    //
    // Seviyede 'Slabs' grubu varsa katlar üst üste olabilir. Kat yükseklikleri rampa platformlarının üst yüzeyinden çıkarılır (0 her zaman var).
    // Her kat için ayrı engel ızgarası kurulur: bir engel, aracın o kattaki dikey aralığıyla [kat+0,12 , kat+1,9] kesişiyorsa o katın engelidir.
    // Üst katın döşemesi alt kat için, alt katın duvarları üst kat için engel olmaz (yalnızca yükseklik aralığı belirler).
    // Rampa yüzeyi sürülebilir kabul edilir; rampa alanında kat, rampanın orta noktasında değişir (yukarı çıkarken a -> b, inerken b -> a).
    // Rampa alanında araç iki katın engellerine birlikte bakılır (rampa korkulukları iki kata da taşar).

    private static bool IsMultiFloor(GameObject root)
    {
        return root.transform.Find(MultiFloorMarker) != null;
    }

    private static int NearestLevel(float y)
    {
        int best = -1;
        float bd = FloorTolerance;
        for (int i = 0; i < levels.Length; i++)
        {
            float d = Mathf.Abs(levels[i] - y);
            if (d <= bd) { bd = d; best = i; }
        }
        return best;
    }

    private static string SetupFloors(GameObject root, LevelRoot levelRoot, out int spawnFloor, out int goalFloor, Result result)
    {
        spawnFloor = 0; goalFloor = 0;
        Transform floor = root.transform.Find("Floor");
        var ramps = new List<Transform>();
        var tops = new List<float>();
        if (floor != null)
        {
            for (int i = 0; i < floor.childCount; i++)
            {
                Transform g = floor.GetChild(i);
                if (!IsRampRootName(g.name)) continue;
                Transform deck = g.Find("Deck"), seg0 = g.Find("Ramp_Seg0");
                if (deck == null || seg0 == null || deck.GetComponent<Collider>() == null) return "çok katlı doğrulama: " + g.name + " altında Deck (collider'lı) ya da Ramp_Seg0 yok";
                ramps.Add(g);
                tops.Add(deck.GetComponent<Collider>().bounds.max.y);
            }
        }
        tops.Sort();
        var lv = new List<float> { 0f };
        foreach (float t in tops) if (Mathf.Abs(t - lv[lv.Count - 1]) > 0.35f) lv.Add(t);
        levels = lv.ToArray();

        links = new List<RampLink>();
        foreach (Transform g in ramps)
        {
            Transform deck = g.Find("Deck"), seg0 = g.Find("Ramp_Seg0");
            Collider sc = seg0.GetComponent<Collider>();
            int b = NearestLevel(deck.GetComponent<Collider>().bounds.max.y);
            int a = sc != null ? NearestLevel(sc.bounds.max.y) : -1;
            if (a < 0 || b < 0 || a == b) return "rampa katlara oturmuyor: " + g.name + " (alt kat " + a + ", üst kat " + b + ")";
            Vector3 dl = g.InverseTransformPoint(deck.position);
            links.Add(new RampLink
            {
                px = g.position.x, pz = g.position.z, yaw = g.eulerAngles.y * Mathf.Deg2Rad,
                W = seg0.lossyScale.x * 0.5f, DW = deck.lossyScale.x * 0.5f, DL = deck.lossyScale.z,
                L = dl.z - deck.lossyScale.z * 0.5f, a = a, b = b
            });
        }

        spawnFloor = NearestLevel(levelRoot.CarSpawnPoint.position.y);
        goalFloor = NearestLevel(levelRoot.Target.transform.position.y);
        if (spawnFloor < 0) return "doğma noktası hiçbir kata oturmuyor (y=" + levelRoot.CarSpawnPoint.position.y.ToString("0.00") + ")";
        if (goalFloor < 0) return "hedef hiçbir kata oturmuyor (y=" + levelRoot.Target.transform.position.y.ToString("0.00") + ")";

        result.rampCount = links.Count;
        result.floorCount = levels.Length;
        result.goalOnDeck = goalFloor > 0;
        return null;
    }

    /// <summary>Rampa yüzeyi ve zemin sürülebilir sayılır (engel değildir). Rampa dolgu blokları ve platform (Deck) engel kalır.</summary>
    private static bool IsDrivableSurface(Transform t, Transform root)
    {
        bool inRamp = false;
        for (Transform p = t; p != null && p != root; p = p.parent)
        {
            if (p.name.StartsWith("Ramp_Seg")) return true;
            if (IsRampRootName(p.name)) inRamp = true;
            if (p.name == "Floor" || p.name == "Ground_Grass") return !inRamp;
        }
        return false;
    }

    private static List<Obb>[] CollectObstaclesMulti(GameObject root)
    {
        var all = new List<Obb>();
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger || !c.gameObject.activeInHierarchy) continue;
            if (SkipRoot != null && c.transform.IsChildOf(SkipRoot) && !IsRampStructure(c.transform)) continue;
            if (SkipCones && c.name.StartsWith("Cone")) continue;
            if (c.GetComponentInParent<ParkingTarget>() != null) continue;
            if (IsDrivableSurface(c.transform, root.transform)) continue;
            // Rampa yüzeyinin altındaki dolgu: araç rampa üstünde sürerken içinden geçer, engel sayılmaz. Altına yandan girilmesini rampa korkuluk tabanları (Rail_Base) engeller.
            if (c.name.StartsWith("Ramp_Support")) continue;


            Bounds wb = c.bounds;
            Obb o = ColliderObb(c);
            o.yMin = wb.min.y; o.yMax = wb.max.y;
            all.Add(o);
        }

        foreach (ParkedCarSpawner s in root.GetComponentsInChildren<ParkedCarSpawner>(true))
        {
            if (SkipRoot != null && s.transform.IsChildOf(SkipRoot)) continue;
            Transform t = s.transform;
            Vector3 fwd = t.forward; fwd.y = 0f; fwd.Normalize();
            Obb o = MakeObb(t.position.x, t.position.z, fwd.z, -fwd.x, 0.75f, 1.625f);
            o.yMin = t.position.y; o.yMax = t.position.y + 1.7f;
            all.Add(o);
        }

        var lists = new List<Obb>[levels.Length];
        for (int f = 0; f < levels.Length; f++)
        {
            lists[f] = new List<Obb>();
            for (int i = 0; i < all.Count; i++)
                if (all[i].yMax > levels[f] + SpanBottom && all[i].yMin < levels[f] + SpanTop) lists[f].Add(all[i]);
        }
        return lists;
    }

    /// <summary>Araç (arka aks) rampa alanındaysa katı günceller: orta noktanın altı alt kat, üstü üst kat.</summary>
    private static int NextFloor(float x, float z, int f)
    {
        if (links == null) return f;
        for (int i = 0; i < links.Count; i++)
        {
            RampLink k = links[i];
            if (f != k.a && f != k.b) continue;
            Vector2 l = RampToLocal(k.px, k.pz, k.yaw, x, z);
            if (Mathf.Abs(l.x) > k.W || l.y < 0f || l.y >= k.L) continue;
            return l.y >= k.L * 0.5f ? k.b : k.a;
        }
        return f;
    }

    /// <summary>Rampa alanındaysa (iki katın korkuluklarına birlikte bakmak için) rampanın öbür katı, değilse -1. Platform kısmı hariç tutulur.</summary>
    private static int OtherFloor(float x, float z, int f)
    {
        if (links == null) return -1;
        for (int i = 0; i < links.Count; i++)
        {
            RampLink k = links[i];
            if (f != k.a && f != k.b) continue;
            Vector2 l = RampToLocal(k.px, k.pz, k.yaw, x, z);
            if (Mathf.Abs(l.x) <= k.W + 0.8f && l.y >= 2f && l.y <= k.L - 2.5f) return f == k.a ? k.b : k.a;   // E4 zikzak: üst katın boşluk korkuluğu (rampa başlangıcının hemen arkasında, 3 m yukarıda) rampa girişini kapatmasın diye alt sınır -1 yerine 2 m
        }
        return -1;
    }

/// <summary>Hedefe kalan mesafe tahmini. Tek katlı modda kuş uçuşu mesafe. Çok katlı modda araç hedef katında değilse rampa girişine gidip rampayı çıkar, çıkıştan hedefe gider (kat zincirleri için özyinelemeli). Aksi halde arama, hedefin altındaki alt katı boşuna tarar.</summary>
    private static float FloorHeuristic(float x, float z, int f, int goalFloor, float goalX, float goalZ)
    {
        if (links == null || f == goalFloor) return Mathf.Sqrt((x - goalX) * (x - goalX) + (z - goalZ) * (z - goalZ));
        return FloorHeuristicStep(x, z, f, goalFloor, goalX, goalZ, 1 << f);
    }

    private static float FloorHeuristicStep(float x, float z, int f, int goalFloor, float goalX, float goalZ, int visited)
    {
        float direct = Mathf.Sqrt((x - goalX) * (x - goalX) + (z - goalZ) * (z - goalZ));
        if (f == goalFloor) return direct;
        float best = float.MaxValue;
        for (int i = 0; i < links.Count; i++)
        {
            RampLink k = links[i];
            if (f != k.a && f != k.b) continue;
            int g = f == k.a ? k.b : k.a;
            if (g < 0 || g > 30 || (visited & (1 << g)) != 0) continue;
            float deckMid = k.L + k.DL * 0.5f;
            Vector2 entry = RampToWorld(k.px, k.pz, k.yaw, 0f, f == k.a ? 0f : deckMid);
            Vector2 exit = RampToWorld(k.px, k.pz, k.yaw, 0f, f == k.a ? deckMid : 0f);
            float c = Mathf.Sqrt((x - entry.x) * (x - entry.x) + (z - entry.y) * (z - entry.y)) + k.L
                + FloorHeuristicStep(exit.x, exit.y, g, goalFloor, goalX, goalZ, visited | (1 << g));
            if (c < best) best = c;
        }
        return best == float.MaxValue ? direct : best;
    }


    private static bool CollidesFloor(float x, float z, float th, int f)
    {
        if (Collides(x, z, th, grids[f])) return true;
        int o = OtherFloor(x, z, f);
        return o >= 0 && Collides(x, z, th, grids[o]);
    }

    private static int TotalObstacles()
    {
        int n = 0;
        if (grids != null) for (int i = 0; i < grids.Length; i++) n += grids[i].obs.Count;
        return n;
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
        string rampInfo = r.rampCount > 0 ? " | rampa " + r.rampCount + (r.goalOnDeck ? " (hedef platformda)" : " (hedef yerde)") : "";
        return name + ": çözülebilir | yol " + r.pathLength.ToString("F1") + " m | vites değişimi " + r.gearChanges + " | düğüm " + r.expansions + rampInfo;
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

        int spawnFloor = 0, goalFloor = 0;
        List<Obb>[] floorObstacles;
        links = null; levels = null;
        if (IsMultiFloor(root))
        {
            string floorError = SetupFloors(root, levelRoot, out spawnFloor, out goalFloor, result);
            if (floorError != null)
            {
                links = null; levels = null;
                result.message = floorError;
                return result;
            }
            floorObstacles = CollectObstaclesMulti(root);
        }
        else
        {
            List<Obb> obstacles = CollectObstacles(root);
            string rampError = ValidateRamps(root, obstacles, levelRoot, result);
            if (rampError != null)
            {
                result.message = rampError;
                return result;
            }
            floorObstacles = new[] { obstacles };
            result.floorCount = 1;
        }

        Obb goalRect = TargetRect(levelRoot.Target);
        float goalYaw = levelRoot.Target.transform.eulerAngles.y * Mathf.Deg2Rad;

        Transform spawn = levelRoot.CarSpawnPoint;
        float startYaw = spawn.eulerAngles.y * Mathf.Deg2Rad;
        Vector3 sp = spawn.position;

        // Spawn noktası gövde ortası kabul edilir; arama arka aks referanslı olduğundan arka aksı geriye kaydırırız.
        BuildGrids(floorObstacles);
        float centerToRear = (RearToFront - RearOverhang) * 0.5f;
        float rx = sp.x - Mathf.Sin(startYaw) * centerToRear;
        float rz = sp.z - Mathf.Cos(startYaw) * centerToRear;

        try
        {
            if (CollidesFloor(rx, rz, startYaw, spawnFloor))
            {
                result.message = "başlangıç noktasında çakışma";
                return result;
            }

            // Tutucu ön eleme (yalnızca tek katlı seviyelerde): gövdenin içine sığan daire bile hedefe ulaşamiyorsa araç da ulaşamaz.
            if (!DisableReachPrefilter && !GoalReachable(sp.x, sp.z, goalRect))
            {
                result.obstacleCount = TotalObstacles();
                result.message = "hedefe giden yol yok";
                return result;
            }
            return Search(rx, rz, startYaw, goalRect, goalYaw, spawnFloor, goalFloor, result);
        }
        finally { grids = null; links = null; levels = null; }
    }

    // ------------------------------------------------------------------ ENGELLER

    private static List<Obb> CollectObstacles(GameObject root)
    {
        var list = new List<Obb>();

        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c.isTrigger) continue;
            if (!c.gameObject.activeInHierarchy) continue;
            if (SkipRoot != null && c.transform.IsChildOf(SkipRoot) && !IsRampStructure(c.transform)) continue;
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
        var o = new Obb { cx = cx, cz = cz, ax = ax, az = az, hx = hx, hz = hz, yMin = float.NegativeInfinity, yMax = float.PositiveInfinity };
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

    // ------------------------------------------------------------------ RAMPA (E3)
    //
    // Kontrol 2D calisir: rampa ve platform 'Floor' altinda oldugu icin engel sayilmaz, korkuluklar ('Obstacles/Ramp_N_Rails') engeldir.
    // Platforma yalnizca rampadan girilebilmesi bu korkuluklarin bosluksuz olmasina baglidir; asagidaki dogrulama bunu ve
    // rampa/platform alaninda baska engel, hedef ya da dogma noktasi olmadigini onceden denetler. Sorun varsa arama yapilmaz.

    private static bool IsRampRootName(string n)
    {
        if (n == null || n.Length <= 5 || !n.StartsWith("Ramp_")) return false;
        for (int i = 5; i < n.Length; i++) if (!char.IsDigit(n[i])) return false;
        return true;
    }

    /// <summary>Rampa korkuluklari yapisaldir: zorluk analizinde engel sayilmaz ve hicbir analizde yok sayilmaz.</summary>
    private static bool IsRampStructure(Transform t)
    {
        while (t != null)
        {
            if (t.name.StartsWith("Ramp_") && t.name.EndsWith("_Rails")) return true;
            t = t.parent;
        }
        return false;
    }

    private static Vector2 RampToWorld(float px, float pz, float yaw, float lx, float lz)
    {
        float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
        return new Vector2(px + lx * c + lz * s, pz - lx * s + lz * c);
    }

    private static Vector2 RampToLocal(float px, float pz, float yaw, float wx, float wz)
    {
        float c = Mathf.Cos(yaw), s = Mathf.Sin(yaw);
        float dx = wx - px, dz = wz - pz;
        return new Vector2(dx * c - dz * s, dx * s + dz * c);
    }

    private static Obb RampRect(float px, float pz, float yaw, float lz0, float lz1, float halfW)
    {
        Vector2 c = RampToWorld(px, pz, yaw, 0f, (lz0 + lz1) * 0.5f);
        return MakeObb(c.x, c.y, Mathf.Cos(yaw), -Mathf.Sin(yaw), halfW, (lz1 - lz0) * 0.5f);
    }

    private static bool PointInObb(Obb o, float x, float z, float pad)
    {
        float dx = x - o.cx, dz = z - o.cz;
        float u = dx * o.ax + dz * o.az;
        float v = -dx * o.az + dz * o.ax;
        return Mathf.Abs(u) <= o.hx + pad && Mathf.Abs(v) <= o.hz + pad;
    }

    private static bool RailCovered(List<Obb> obstacles, float px, float pz, float yaw, float lx, float lz)
    {
        Vector2 w = RampToWorld(px, pz, yaw, lx, lz);
        for (int i = 0; i < obstacles.Count; i++) if (PointInObb(obstacles[i], w.x, w.y, 0.05f)) return true;
        return false;
    }

    private static string GapMessage(Transform g, float lx, float lz)
    {
        return "rampa korkuluğunda boşluk: " + g.name + " (yerel x=" + lx.ToString("0.0") + " z=" + lz.ToString("0.0") + ")";
    }

    private static string FindRailGap(List<Obb> obstacles, Transform g, float px, float pz, float yaw, bool hasChild)
    {
        float W = RampBuilder.RampHalfWidth, L = RampBuilder.RampLength, DW = RampBuilder.DeckHalfWidth, DL = RampBuilder.DeckLength;
        for (int side = -1; side <= 1; side += 2)
            for (float lz = 0.25f; lz < L; lz += 0.5f)
                if (!RailCovered(obstacles, px, pz, yaw, side * (W + 0.15f), lz)) return GapMessage(g, side * (W + 0.15f), lz);
        for (float lx = -DW + 0.25f; lx < DW; lx += 0.5f)
        {
            if (hasChild && Mathf.Abs(lx) < W) continue;   // E4: arkada üst kat rampası başlıyor; bu aralığı o rampanın korkulukları kapatır
            if (!RailCovered(obstacles, px, pz, yaw, lx, L + DL - 0.15f)) return GapMessage(g, lx, L + DL - 0.15f);
        }
        for (int side = -1; side <= 1; side += 2)
            for (float lz = L + 0.25f; lz < L + DL; lz += 0.5f)
                if (!RailCovered(obstacles, px, pz, yaw, side * (DW - 0.15f), lz)) return GapMessage(g, side * (DW - 0.15f), lz);
        for (int side = -1; side <= 1; side += 2)
            for (float ax = W + 0.25f; ax < DW; ax += 0.5f)
                if (!RailCovered(obstacles, px, pz, yaw, side * ax, L + 0.15f)) return GapMessage(g, side * ax, L + 0.15f);
        return null;
    }

    /// <summary>E4: g rampasının platformunun arka kenarından (aynı yön, platform yüksekliğinde) başlayan bir üst kat rampası var mı?</summary>
    private static bool HasChildRamp(Transform floor, Transform g, float px, float pz, float yaw)
    {
        Transform deck = g.Find("Deck");
        if (deck == null) return false;
        float top = deck.lossyScale.y;
        Vector2 e = RampToWorld(px, pz, yaw, 0f, RampBuilder.RampLength + RampBuilder.DeckLength);
        for (int i = 0; i < floor.childCount; i++)
        {
            Transform c = floor.GetChild(i);
            if (c == g || !IsRampRootName(c.name)) continue;
            if (Mathf.Abs(Mathf.DeltaAngle(g.eulerAngles.y, c.eulerAngles.y)) > 0.5f) continue;
            if (Mathf.Abs(c.position.x - e.x) > 0.15f || Mathf.Abs(c.position.z - e.y) > 0.15f) continue;
            Transform cs = c.Find("Ramp_Seg0");
            if (cs == null || Mathf.Abs(cs.position.y - top) > 0.5f) continue;   // alt ucu bu platformun yüksekliğinde olmalı
            return true;
        }
        return false;
    }

    private static Obb ColliderObb(Collider c)
    {
        BoxCollider box = c as BoxCollider;
        if (box != null)
        {
            Transform t = box.transform;
            Vector3 centerW = t.TransformPoint(box.center);
            Vector3 ls = t.lossyScale;
            Vector3 axisX = t.right; axisX.y = 0f;
            if (axisX.sqrMagnitude >= 1e-4f)
            {
                axisX.Normalize();
                return MakeObb(centerW.x, centerW.z, axisX.x, axisX.z, Mathf.Abs(box.size.x * ls.x) * 0.5f, Mathf.Abs(box.size.z * ls.z) * 0.5f);
            }
        }
        return FromAabb(c.bounds);
    }

    /// <summary>Rampali seviyelerde 2D kontrolun dayandigi varsayimlari denetler. Sorun varsa aciklama dondurur, yoksa null.</summary>
    private static string ValidateRamps(GameObject root, List<Obb> obstacles, LevelRoot levelRoot, Result result)
    {
        Transform floor = root.transform.Find("Floor");
        if (floor == null) return null;

        float W = RampBuilder.RampHalfWidth, L = RampBuilder.RampLength, DW = RampBuilder.DeckHalfWidth, DL = RampBuilder.DeckLength;
        Vector3 tp = levelRoot.Target.transform.position;
        Vector3 sp = levelRoot.CarSpawnPoint.position;

        for (int gi = 0; gi < floor.childCount; gi++)
        {
            Transform g = floor.GetChild(gi);
            if (!IsRampRootName(g.name)) continue;
            result.rampCount++;

            Transform deck = g.Find("Deck");
            if (deck == null) return "rampa doğrulaması: " + g.name + " altında Deck yok";
            float h = deck.lossyScale.y;
            float px = g.position.x, pz = g.position.z, yaw = g.eulerAngles.y * Mathf.Deg2Rad;

            // 1) Korkuluk butunlugu: platforma yalnizca rampadan girilebilmeli.
            bool hasChild = HasChildRamp(floor, g, px, pz, yaw);
            string gap = FindRailGap(obstacles, g, px, pz, yaw, hasChild);
            if (gap != null) return gap;

            // 2) Hedef ve dogma noktasi.
            Vector2 tl = RampToLocal(px, pz, yaw, tp.x, tp.z);
            if (Mathf.Abs(tl.x) <= W + 0.3f && tl.y >= 0f && tl.y < L) return "hedef rampanın üzerinde: " + g.name;
            if (Mathf.Abs(tl.x) <= DW && tl.y >= L && tl.y <= L + DL)
            {
                if (tp.y < h - 0.15f) return "hedef platform alanında ama yükseltilmemiş (y=" + tp.y.ToString("0.00") + ", platform " + h.ToString("0.00") + ")";
                result.goalOnDeck = true;
            }
            Vector2 sl = RampToLocal(px, pz, yaw, sp.x, sp.z);
            if (Mathf.Abs(sl.x) <= DW && sl.y >= 0f && sl.y <= L + DL) return "doğma noktası rampa/platform alanında: " + g.name;

            // 3) Rampa ve platform alaninda baska engel olmamali (platformdakiler h kadar yukseltilmis olmali).
            Obb rampRect = RampRect(px, pz, yaw, 0.2f, L - 0.2f, W - 0.2f);
            Obb deckRect = RampRect(px, pz, yaw, L + 0.2f, L + DL - 0.2f, DW - 0.2f);

            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                if (c.GetComponentInParent<ParkingTarget>() != null) continue;
                if (IsRampStructure(c.transform)) continue;

                bool underFloor = false;
                Transform p = c.transform;
                while (p != null && p != root.transform)
                {
                    if (p.name == "Floor" || p.name == "Ground_Grass") { underFloor = true; break; }
                    p = p.parent;
                }
                if (underFloor) continue;

                Bounds wb = c.bounds;
                if (wb.max.y < 0.12f) continue;

                Obb o = ColliderObb(c);
                if (Overlap(o, rampRect)) return "rampa üzerinde engel: " + c.name + " (" + g.name + ")";
                if (Overlap(o, deckRect) && wb.min.y < h - 0.15f) return "platformda yerde kalmış engel: " + c.name + " (" + g.name + ", yükseltilmemiş)";
            }

            foreach (ParkedCarSpawner s in root.GetComponentsInChildren<ParkedCarSpawner>(true))
            {
                Transform t = s.transform;
                Vector3 fwd = t.forward; fwd.y = 0f; fwd.Normalize();
                Obb o = MakeObb(t.position.x, t.position.z, fwd.z, -fwd.x, 0.75f, 1.625f);
                if (Overlap(o, rampRect)) return "rampa üzerinde park halindeki araç: " + t.name + " (" + g.name + ")";
                if (Overlap(o, deckRect) && t.position.y < h - 0.15f) return "platformda yerde kalmış park halindeki araç: " + t.name + " (" + g.name + ", yükseltilmemiş)";
            }
        }
        return null;
    }

    
private static Obb CarBox(float rx, float rz, float th)
    {
        float s = Mathf.Sin(th), c = Mathf.Cos(th);
        float centerOffset = (RearToFront - RearOverhang) * 0.5f;
        float halfLen = (RearToFront + RearOverhang) * 0.5f + EndPad;
        // Birinci eksen = sağ (cos, -sin) yarı genişlik; ikinci eksen = ileri (sin, cos) yarı uzunluk.
        return MakeObb(rx + s * centerOffset, rz + c * centerOffset, c, -s, HalfWidth, halfLen);
    }

private static bool Collides(float rx, float rz, float th, Grid g)
    {
        Obb car = CarBox(rx, rz, th);
        List<Obb> obstacles = g.obs;

        int x0 = Mathf.Clamp(Mathf.FloorToInt((car.minX - gridMinX) / GridCell), 0, gridW - 1);
        int x1 = Mathf.Clamp(Mathf.FloorToInt((car.maxX - gridMinX) / GridCell), 0, gridW - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((car.minZ - gridMinZ) / GridCell), 0, gridH - 1);
        int z1 = Mathf.Clamp(Mathf.FloorToInt((car.maxZ - gridMinZ) / GridCell), 0, gridH - 1);
        int stamp = ++g.counter;
        for (int iz = z0; iz <= z1; iz++)
        {
            for (int ix = x0; ix <= x1; ix++)
            {
                List<int> cell = g.cells[iz * gridW + ix];
                if (cell == null) continue;
                for (int k = 0; k < cell.Count; k++)
                {
                    int oi = cell[k];
                    if (g.stamp[oi] == stamp) continue;
                    g.stamp[oi] = stamp;
                    Obb o = obstacles[oi];
                    if (o.maxX < car.minX || o.minX > car.maxX || o.maxZ < car.minZ || o.minZ > car.maxZ) continue;
                    if (Overlap(car, o)) return true;
                }
            }
        }
        return false;
    }

private static void BuildGrids(List<Obb>[] lists)
    {
        gridMinX = MinX; gridMinZ = MinZ;
        gridW = Mathf.Max(1, Mathf.CeilToInt((MaxX - MinX) / GridCell));
        gridH = Mathf.Max(1, Mathf.CeilToInt((MaxZ - MinZ) / GridCell));
        grids = new Grid[lists.Length];
        for (int k = 0; k < lists.Length; k++) grids[k] = BuildGrid(lists[k]);
    }

    private static Grid BuildGrid(List<Obb> obstacles)
    {
        var cells = new List<int>[gridW * gridH];
        float half = GridCell * 0.5f + 0.01f; // küçük pay: hücre sınırına değen engel kaçmasın
        for (int i = 0; i < obstacles.Count; i++)
        {
            Obb o = obstacles[i];
            int x0 = Mathf.Clamp(Mathf.FloorToInt((o.minX - gridMinX) / GridCell), 0, gridW - 1);
            int x1 = Mathf.Clamp(Mathf.FloorToInt((o.maxX - gridMinX) / GridCell), 0, gridW - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((o.minZ - gridMinZ) / GridCell), 0, gridH - 1);
            int z1 = Mathf.Clamp(Mathf.FloorToInt((o.maxZ - gridMinZ) / GridCell), 0, gridH - 1);
            for (int iz = z0; iz <= z1; iz++)
            {
                for (int ix = x0; ix <= x1; ix++)
                {
                    Obb cell = MakeObb(gridMinX + (ix + 0.5f) * GridCell, gridMinZ + (iz + 0.5f) * GridCell, 1f, 0f, half, half);
                    if (!Overlap(cell, o)) continue;
                    int ci = iz * gridW + ix;
                    if (cells[ci] == null) cells[ci] = new List<int>(4);
                    cells[ci].Add(i);
                }
            }
        }
        return new Grid { obs = obstacles, cells = cells, stamp = new int[obstacles.Count], counter = 0 };
    }

private static bool DiscHits(float x, float z, float r)
    {
        Grid g = grids[0];
        int x0 = Mathf.Clamp(Mathf.FloorToInt((x - r - gridMinX) / GridCell), 0, gridW - 1);
        int x1 = Mathf.Clamp(Mathf.FloorToInt((x + r - gridMinX) / GridCell), 0, gridW - 1);
        int z0 = Mathf.Clamp(Mathf.FloorToInt((z - r - gridMinZ) / GridCell), 0, gridH - 1);
        int z1 = Mathf.Clamp(Mathf.FloorToInt((z + r - gridMinZ) / GridCell), 0, gridH - 1);
        float r2 = r * r;
        for (int iz = z0; iz <= z1; iz++)
        {
            for (int ix = x0; ix <= x1; ix++)
            {
                List<int> cell = g.cells[iz * gridW + ix];
                if (cell == null) continue;
                for (int k = 0; k < cell.Count; k++)
                {
                    Obb o = g.obs[cell[k]];
                    float dx = x - o.cx, dz = z - o.cz;
                    float u = dx * o.ax + dz * o.az;
                    float v = -dx * o.az + dz * o.ax;
                    float qu = Mathf.Max(Mathf.Abs(u) - o.hx, 0f);
                    float qv = Mathf.Max(Mathf.Abs(v) - o.hz, 0f);
                    if (qu * qu + qv * qv < r2) return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Hızlı "yol yok" ön elemesi: gövde ortası için, yarıçapı HalfWidth-0,18 m olan bir daireyle (gövdenin içinde kalır; 0,18 = 0,25 m'lik hücrenin yarı köşegeni)
    /// 8 komşuluklu taşırma yapar. Hedefe ulaşılamıyorsa araç da ulaşamaz. Ulaşılıyorsa bir şey söylemez, tam arama çalışır.
    /// </summary>
    private static bool GoalReachable(float startX, float startZ, Obb goal)
    {
        if (grids == null || grids.Length != 1) return true; // çok katlı modda ön eleme yok
        const float rc = 0.25f;
        int nx = Mathf.CeilToInt((MaxX - MinX) / rc);
        int nz = Mathf.CeilToInt((MaxZ - MinZ) / rc);
        float r = Mathf.Max(0.05f, HalfWidth - 0.18f);
        var state = new byte[nx * nz]; // 0 bilinmiyor, 1 serbest/ziyaret edildi, 2 engelli
        var queue = new Queue<int>(4096);
        int sx = Mathf.Clamp(Mathf.FloorToInt((startX - MinX) / rc), 0, nx - 1);
        int sz = Mathf.Clamp(Mathf.FloorToInt((startZ - MinZ) / rc), 0, nz - 1);
        state[sx * nz + sz] = 1;
        queue.Enqueue(sx * nz + sz);
        while (queue.Count > 0)
        {
            int idx = queue.Dequeue();
            int ix = idx / nz, iz = idx % nz;
            float cx = MinX + (ix + 0.5f) * rc, cz = MinZ + (iz + 0.5f) * rc;
            if (PointInObb(goal, cx, cz, 0.2f)) return true;
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int jx = ix + dx, jz = iz + dz;
                    if (jx < 0 || jz < 0 || jx >= nx || jz >= nz) continue;
                    int j = jx * nz + jz;
                    if (state[j] != 0) continue;
                    float px = MinX + (jx + 0.5f) * rc, pz = MinZ + (jz + 0.5f) * rc;
                    if (DiscHits(px, pz, r)) { state[j] = 2; continue; }
                    state[j] = 1;
                    queue.Enqueue(j);
                }
            }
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

    private static Result Search(float sx, float sz, float sth, Obb goal, float goalYaw, int spawnFloor, int goalFloor, Result result)
    {
        int floors = grids.Length;
        int nx = Mathf.CeilToInt((MaxX - MinX) / CellSize);
        int nz = Mathf.CeilToInt((MaxZ - MinZ) / CellSize);
        float[] best = new float[nx * nz * AngleBins * 2 * floors];
        for (int i = 0; i < best.Length; i++) best[i] = float.MaxValue;

        var nodes = new List<Node>(1 << 16);
        var heap = new List<KeyValuePair<float, int>>(1 << 16);

        float[] steers = { -SteerDegrees, -SteerDegrees * 0.5f, 0f, SteerDegrees * 0.5f, SteerDegrees };
        float goalX = goal.cx, goalZ = goal.cz;

        nodes.Add(new Node { x = sx, z = sz, th = NormalizeAngle(sth), g = 0f, parent = -1, dir = 0, steer = 2, fl = (byte)spawnFloor });
        HeapPush(heap, 0f, 0);

        int goalNode = -1;
        int expansions = 0;
        int samples = Mathf.CeilToInt(StepLength / SampleLength);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        bool timedOut = false;

        while (heap.Count > 0 && expansions < MaxExpansions && goalNode < 0 && !timedOut)
        {
            int idx = HeapPop(heap);
            Node cur = nodes[idx];

            int key = StateKey(cur.x, cur.z, cur.th, cur.dir, cur.fl, floors, nx, nz);
            if (key < 0) continue;
            if (cur.g > best[key] + 1e-4f) continue;
            expansions++;
            if ((expansions & 255) == 0 && sw.Elapsed.TotalSeconds > MaxSeconds) { timedOut = true; break; }

            for (int d = -1; d <= 1 && goalNode < 0; d += 2)
            {
                if (NoReverse && d < 0) continue;
                for (int si = 0; si < steers.Length && goalNode < 0; si++)
                {
                    float tanD = Mathf.Tan(steers[si] * Mathf.Deg2Rad);
                    float x = cur.x, z = cur.z, th = cur.th;
                    int fl = cur.fl;
                    bool blocked = false;
                    bool reachedGoal = false;
                    float travelled = 0f;

                    for (int s = 1; s <= samples; s++)
                    {
                        Advance(ref x, ref z, ref th, d * SampleLength, tanD);
                        travelled += SampleLength;
                        if (x < MinX + 1f || x > MaxX - 1f || z < MinZ + 1f || z > MaxZ - 1f) { blocked = true; break; }
                        fl = NextFloor(x, z, fl);
                        if (CollidesFloor(x, z, th, fl)) { blocked = true; break; }
                        if (fl == goalFloor && InGoal(x, z, th, goal, goalYaw)) { reachedGoal = true; break; }
                    }

                    if (blocked) continue;

                    float nth = NormalizeAngle(th);
                    float cost = cur.g + travelled * (d < 0 ? 1.25f : 1f);
                    if (cur.dir != 0 && cur.dir != d) cost += GearPenalty;
                    if (si != cur.steer) cost += 0.15f;

                    Node child = new Node { x = x, z = z, th = nth, g = cost, parent = idx, dir = (sbyte)d, steer = (sbyte)si, fl = (byte)fl };

                    if (reachedGoal)
                    {
                        nodes.Add(child);
                        goalNode = nodes.Count - 1;
                        continue;
                    }

                    int ck = StateKey(x, z, nth, d, fl, floors, nx, nz);
                    if (ck < 0) continue;
                    if (cost >= best[ck] - 1e-4f) continue;
                    best[ck] = cost;

                    nodes.Add(child);
                    float h = FloorHeuristic(x, z, fl, goalFloor, goalX, goalZ);
                    HeapPush(heap, cost + h * HeurWeight, nodes.Count - 1);
                }
            }
        }

        result.expansions = expansions;
        result.seconds = (float)sw.Elapsed.TotalSeconds;
        result.obstacleCount = TotalObstacles();
        result.timedOut = timedOut;

        if (goalNode < 0)
        {
            result.message = timedOut ? "zaman sınırına ulaşıldı (" + result.seconds.ToString("F0") + " sn, " + expansions + " düğüm, " + result.obstacleCount + " engel)"
                : expansions >= MaxExpansions ? "arama sınırına ulaşıldı (" + result.seconds.ToString("F0") + " sn, " + result.obstacleCount + " engel)"
                : "hedefe giden yol yok";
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

private static int StateKey(float x, float z, float th, int dir, int fl, int floors, int nx, int nz)
    {
        int ix = Mathf.FloorToInt((x - MinX) / CellSize);
        int iz = Mathf.FloorToInt((z - MinZ) / CellSize);
        if (ix < 0 || iz < 0 || ix >= nx || iz >= nz) return -1;
        int it = Mathf.Clamp((int)(NormalizeAngle(th) / (Mathf.PI * 2f) * AngleBins), 0, AngleBins - 1);
        int di = dir < 0 ? 1 : 0;
        return ((((ix * nz + iz) * AngleBins) + it) * 2 + di) * floors + fl;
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
                    if (!effects || child.name.StartsWith("Cone") || child.name.StartsWith("ParkedSpot") || child.name.StartsWith("Wall_Pillar") || IsRampStructure(child)) continue;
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
