#if UNITY_EDITOR
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Prosedürel seviye üretici (çekirdek). ClassOneEnvBuilder'ın "area" tabanlı metin tanımını (Level_Spec_Kilavuzu.md)
/// rastgele ama kurallı üretir. Sahneye dokunmaz; yalnızca metin döndürür. Pencere: ProceduralLevelWindow.
///
/// Mantık:
///  1) 10 m genişliğinde koridorlardan oluşan bir yol (2..5 segment, 90 derece dönüşler) çizilir, kendine yaklaşmaz.
///  2) Park düzeni seçilir: END3 (uçta dik 3 yer), BAY (yan cepte dik 3/5 yer), HALL (geniş uçta çapraz 3 yer), LOT (açık sahanın ortasında yan dönük 3 yer).
///  3) Zorluğa göre engeller yerleştirilir: park halinde araçlar, koni kolları, şikanlar, bariyerler, hareketli bariyer kapıları.
///  4) Basit bir erişilebilirlik testi (0,5 m ızgara, 1,5 m araç yarıçapı) başlangıçtan park yerinin önüne ulaşılabilirliği doğrular.
///  5) Kaldırım, okul, lamba/bank/saksı ve ağaç dekoru eklenir.
/// Aynı seed ve zorluk her zaman aynı seviyeyi üretir.
/// </summary>
public static class ProceduralLevelGenerator
{
    public sealed class Result
    {
        public bool ok;
        public string spec = "";
        public string info = "";
        public int seed;
        public int difficulty;
        public Bounds bounds;
        public int attempts;
        public string layout = "";
    }

    /// <summary>Üreteç seçenekleri. Hepsi kapalıyken çıktı eski seed'lerle birebir aynıdır.</summary>
    public sealed class Options
    {
        /// <summary>Düz çizgi üzerinde gidip gelen hareketli araba engeli (zorluk 5+).</summary>
        public bool movingLine;
        /// <summary>Daire üzerinde dönen hareketli araba engeli (zorluk 8+).</summary>
        public bool movingCircle;
        /// <summary>Gerçek seviye numarası. 1-40 için sabit düzen tablosunu seçer; 0 ise eski davranış.</summary>
        public int layoutLevel;
    }

    public static Result Generate(int levelNo, int difficulty, int seed)
    {
        return Generate(levelNo, difficulty, seed, null);
    }

    public static Result Generate(int levelNo, int difficulty, int seed, Options options)
    {
        difficulty = Mathf.Clamp(difficulty, 1, 10);
        for (int i = 0; i < 400; i++)
        {
            var g = new Gen(levelNo, difficulty, unchecked(seed * 7919 + i * 104729 + 13), options ?? new Options());
            if (!g.TryBuild()) continue;
            Result r = g.Finish();
            r.seed = seed;
            r.difficulty = difficulty;
            r.attempts = i + 1;
            r.spec = "# Prosedürel seviye | seed=" + seed + " | zorluk=" + difficulty + "\n" + r.spec;
            return r;
        }
        return new Result
        {
            ok = false, seed = seed, difficulty = difficulty,
            info = "400 denemede geçerli bir yerleşim bulunamadı. Başka bir seed deneyin."
        };
    }

    private sealed class Gen
    {
        // 0 = N (+Z), 1 = E (+X), 2 = S, 3 = W
        private static readonly int[] DX = { 0, 1, 0, -1 };
        private static readonly int[] DZ = { 1, 0, -1, 0 };
        private static readonly char[] DC = { 'N', 'E', 'S', 'W' };

        private sealed class Seg
        {
            public int dir;
            public float len;
            public Vector2 start;
            public readonly HashSet<int> cells = new HashSet<int>();
            public readonly List<float[]> reserved = new List<float[]>();
            public Vector2 D { get { return new Vector2(DX[dir], DZ[dir]); } }
            public Vector2 R { get { int k = (dir + 1) % 4; return new Vector2(DX[k], DZ[k]); } }
            /// <summary>a: başlangıçtan ilerleme (m), t: sağa doğru yanal kayma (m).</summary>
            public Vector2 Pt(float a, float t) { return start + D * a + R * t; }
        }

        private sealed class Obst { public bool circle; public float x, z, r, hx, hz, yaw; }
        private sealed class Run { public int k; public float coord, a, b; public bool walk, school; }

        private readonly System.Random rng;
        private readonly int levelNo, d;
        private readonly int designNo;   // tempo, hız, davranış ve tema için gerçek seviye numarası (önizlemede levelNo 99 olur)
        private readonly List<Seg> segs = new List<Seg>();
        private readonly HashSet<int> cells = new HashSet<int>();
        private readonly List<int[]> areas = new List<int[]>();
        private readonly List<string> walks = new List<string>();
        private readonly List<string> body = new List<string>();
        private readonly List<string> decor = new List<string>();
        private readonly List<Obst> obs = new List<Obst>();
        private readonly List<string> featNames = new List<string>();
        private string slotLine = "";
        private string parkDesc = "";
        private Vector2 spawn, approach;
        private float spawnYaw;
        // Seviye araligina gore zemin temasi: 1-10 cim, 11-20 asfalt, 21-30 kum, 31-40 kar.
    private static int ThemeFor(int level) { return Mathf.Clamp((level - 1) / 10, 0, 3); }
    
private int minGears;
        private bool hasGate;
        private int bonusMoving;   // meydandaki dairelerin ek hakkı
        private int pairCount;   // karşılıklı hareketli çift sayısı (seviye başına en fazla 1)
        private int movCount, movLine;   // hareketli araba sayaçları (toplam, çizgi)
        private int lastCircleBehavior = -1;   // daire arabasının son davranışı (art arda aynısı gelmesin)
        private int lastMoveBehavior = -1;   // hareketli arabanın son davranışı (art arda aynısı gelmesin)
        private readonly Options opt;
        private readonly int layoutLevel;
        private readonly int tempo;   // 0 normal, 1 dinlenme, 2 patron
        private Layout layout;
        private Bounds bounds;

        public Gen(int levelNo, int d, int seed, Options options)
        {
            this.levelNo = levelNo;
            designNo = (options != null && options.layoutLevel >= 1) ? options.layoutLevel : levelNo;
            // Tempo (testere dişi): her 10. seviye patron (+2 zorluk), 8. seviyeden sonra 4, 9, 14, 19... dinlenme (-3 zorluk).
            int tempoKind = 0;
            if (options != null && options.layoutLevel >= 1)
            {
                if (designNo % 10 == 0) tempoKind = 2;
                else if (designNo >= 8 && designNo % 5 == 4) tempoKind = 1;
            }
            tempo = tempoKind;
            this.d = tempoKind == 2 ? Mathf.Min(10, d + 2) : (tempoKind == 1 ? Mathf.Max(1, d - 3) : d);
            opt = options;
            layoutLevel = options.layoutLevel;
            rng = new System.Random(seed);
        }

        // ------------------------------------------------------------ yardımcılar

        private int Ri(int lo, int hiIncl) { return rng.Next(lo, hiIncl + 1); }
        private float Rf(float lo, float hi) { return lo + (float)rng.NextDouble() * (hi - lo); }
        private bool Chance(float p) { return rng.NextDouble() < p; }
        private static int Key(int ix, int iz) { return (ix + 500) * 1000 + (iz + 500); }
        private static Vector2 Dir(int k) { return new Vector2(DX[k], DZ[k]); }
        private static float YawOf(int k) { return k * 90f; }

        private static string F(float v)
        {
            if (Mathf.Abs(v) < 0.005f) return "0";
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static void AddRect(HashSet<int> set, int x0, int z0, int x1, int z1)
        {
            for (int ix = x0 / 5; ix < x1 / 5; ix++)
                for (int iz = z0 / 5; iz < z1 / 5; iz++) set.Add(Key(ix, iz));
        }

        private static bool Near(HashSet<int> a, HashSet<int> b, int r)
        {
            foreach (int k in a)
            {
                int ix = k / 1000 - 500, iz = k % 1000 - 500;
                for (int dx = -r; dx <= r; dx++)
                    for (int dz = -r; dz <= r; dz++)
                        if (b.Contains(Key(ix + dx, iz + dz))) return true;
            }
            return false;
        }

        private void AddCircle(float x, float z, float r) { obs.Add(new Obst { circle = true, x = x, z = z, r = r }); }
        private void AddBox(float x, float z, float hx, float hz, float yaw) { obs.Add(new Obst { x = x, z = z, hx = hx, hz = hz, yaw = yaw }); }

        private void ParkedCar(Vector2 p, float yaw)
        {
            body.Add("car " + F(p.x) + " " + F(p.y) + " " + F(yaw));
            AddBox(p.x, p.y, 1.1f, 2.0f, yaw);
        }

        // ------------------------------------------------------------ ana akış

        public bool TryBuild()
        {
            layout = ChooseLayout();
            string park = ChoosePark();
            if (!BuildPath(park)) return false;
            if (!BuildParking(park)) return false;
            if (!BuildLayout()) return false;
            ComputeBounds();
            if (cells.Count * 25 < 450 + 150 * d) return false;   // alan zorlukla büyür
            PlaceFeatures();
            if (!Solvable()) return false;
            BuildEnvironment();
            return true;
        }

                private enum Layout { Snake, Plaza, Open, Branch, Ring, Cross, Hook }

        // Seviye 1-40 için sabit düzen tablosu (indeks = seviye - 1). Aynı düzen arka arda en fazla 2 kez gelir.
        // 19-40 arası girişler önceki sürümle aynıdır.
        private static readonly Layout[] LayoutTable =
        {
            Layout.Snake,  Layout.Snake,  Layout.Open,   Layout.Cross,  Layout.Plaza,  Layout.Branch,   // 1-6
            Layout.Hook,   Layout.Cross,  Layout.Ring,   Layout.Plaza,  Layout.Hook,    Layout.Branch,   // 7-12
            Layout.Cross,  Layout.Ring,   Layout.Plaza,  Layout.Hook,   Layout.Cross,   Layout.Open,     // 13-18
            Layout.Branch, Layout.Hook,   Layout.Plaza,  Layout.Ring,   Layout.Branch,  Layout.Hook,     // 19-24
            Layout.Ring,   Layout.Plaza,  Layout.Open,   Layout.Hook,   Layout.Ring,                     // 25-29
            Layout.Branch, Layout.Plaza,  Layout.Cross,  Layout.Hook,                                    // 30-33
            Layout.Open,   Layout.Cross,  Layout.Ring,   Layout.Plaza,                                   // 34-37
            Layout.Hook,   Layout.Open,   Layout.Ring                                                    // 38-40
        };

        // Hedefin açık sahanın ortasında olduğu (LOT) seviyeler. Hook düzenleriyle çakışmaz.
        private static readonly int[] LotLevels = { 5, 10, 15, 18, 21, 26, 31, 35, 39 };

        /// <summary>Rastgele sayı tüketmez; layoutLevel 0 (veya 40 üstü) eski (yılan) davranışta kalır.</summary>
        private Layout ChooseLayout()
        {
            int i = layoutLevel - 1;
            if (i < 0 || i >= LayoutTable.Length) return Layout.Snake;
            return LayoutTable[i];
        }

        private string ChoosePark()
        {
            double r = rng.NextDouble();
            if (layoutLevel >= 1 && System.Array.IndexOf(LotLevels, layoutLevel) >= 0) return "LOT";
            if ((layout == Layout.Ring || layout == Layout.Branch) && opt.movingCircle && d >= 8) return "HALL";   // halka ve dalli duzende daire garantisi
            if (opt.movingCircle && d >= 8) return r < 0.1 ? "END3" : (r < 0.3 ? "BAY" : "HALL");
            if (d <= 2) return "END3";
            if (d <= 5) return r < 0.5 ? "END3" : "BAY";
            if (d <= 8) return r < 0.2 ? "END3" : (r < 0.6 ? "BAY" : "HALL");
            return r < 0.2 ? "END3" : (r < 0.55 ? "BAY" : "HALL");
        }

        // ------------------------------------------------------------ yol

        private bool BuildPath(string park)
        {
            int n = 2 + (d + 1) / 3;                // 2..5 segment
            if (layoutLevel >= 1 && layout != Layout.Snake && n < 4) n = 4;   // yılan dışı düzenler en az 4 segment ister
            if (tempo == 2 && n < 5) n++;           // patron: bir segment daha
            bool hook = layout == Layout.Hook;
            if (hook) n = 4;
            int dir = rng.Next(4);
            int hookTurn = 1;
            int[] hookLen = null;
            if (hook)
            {
                // Spiral: hedef başlangıcın 30 m gerisinde biter, ama oraya tüm halka dolaşılarak varılır.
                hookTurn = Chance(0.5f) ? 1 : 3;
                int l0 = 5 * Ri(6, 8), l1 = 5 * Ri(6, 9);
                hookLen = new[] { l0, l1, l0 + 30, l1 };
            }
            Vector2 p = Vector2.zero;
            int minLen = 20 + (d / 3) * 5;
            int maxLen = Mathf.Min(minLen + 10 + d, 45);   // uzun koridorlar kısaltıldı (en fazla 45 m)
            if (tempo == 1) { minLen = Mathf.Min(minLen, 20); maxLen = Mathf.Min(maxLen, 30); }   // dinlenme: kısa koridorlar
            for (int i = 0; i < n; i++)
            {
                int len = hook ? hookLen[i] : 5 * Ri(minLen / 5, maxLen / 5);
                if (i == 0) len = Mathf.Max(len, 30);
                if (layoutLevel >= 1)   // Open/Ring/Cross düzenleri kısa koridora (dinlenme, düşük zorluk) sığmaz: gerekli taban uzunluk
                {
                    if (layout == Layout.Open && (i == 1 || i == 2)) len = Mathf.Max(len, 45);
                    else if (layout == Layout.Ring && i == 0) len = Mathf.Max(len, 45);
                    else if (layout == Layout.Cross && i >= 1 && i <= n - 2) len = Mathf.Max(len, 35);
                }
                if (i == n - 1) len = Mathf.Max(len, park == "END3" ? 25 : 30);
                var s = new Seg { dir = dir, len = len, start = p };
                Vector2 e = p + s.D * len;
                int x0 = Mathf.RoundToInt(Mathf.Min(p.x, e.x)) - 5;
                int x1 = Mathf.RoundToInt(Mathf.Max(p.x, e.x)) + 5;
                int z0 = Mathf.RoundToInt(Mathf.Min(p.y, e.y)) - 5;
                int z1 = Mathf.RoundToInt(Mathf.Max(p.y, e.y)) + 5;
                AddRect(s.cells, x0, z0, x1, z1);
                for (int j = 0; j < i - 1; j++)
                    if (Near(s.cells, segs[j].cells, 2)) return false;   // en az 10 m boşluk
                segs.Add(s);
                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in s.cells) cells.Add(k);
                p = e;
                dir = (dir + (hook ? hookTurn : (rng.Next(2) == 0 ? 1 : 3))) % 4;
            }
            segs[0].reserved.Add(new[] { -6f, 9f });
            spawn = segs[0].start - segs[0].D * 1f;
            spawnYaw = YawOf(segs[0].dir);
            return true;
        }

        // ------------------------------------------------------------ park düzeni

        private void PerpObstacles(Vector2 c, int f, int count, int target)
        {
            Vector2 axis = Dir((f + 1) % 4);
            for (int i = 1; i <= count; i++)
            {
                if (i == target) continue;
                float off = (i - 1 - (count - 1) / 2f) * 2.5f;
                Vector2 p = c + axis * off;
                AddBox(p.x, p.y, 1.1f, 2.0f, YawOf(f));
            }
        }

        private bool BuildParking(string park)
        {
            Seg L = segs[segs.Count - 1];
            int f = L.dir;

            if (park == "END3")
            {
                int target = d <= 3 ? 2 : (d <= 6 ? Ri(1, 3) : (Chance(0.5f) ? 1 : 3));
                Vector2 c = L.Pt(L.len + 2f, 0f);
                slotLine = "slot perp 3 " + F(c.x) + " " + F(c.y) + " " + F(YawOf(f)) + " target=" + target;
                PerpObstacles(c, f, 3, target);
                approach = c - Dir(f) * 5f;
                minGears = target == 2 ? 0 : 1;
                L.reserved.Add(new[] { L.len - 12f, L.len + 5f });
                parkDesc = "uçta dik park (3 yer, hedef " + target + ")";
                return true;
            }

            if (park == "BAY")
            {
                int side = Chance(0.5f) ? 1 : -1;
                int count = d >= 6 ? 5 : 3;
                int alc = count == 5 ? 15 : 10;
                int aMax = Mathf.RoundToInt(L.len) - alc;
                if (aMax < 15) return false;
                int a0 = 5 * Ri(3, aMax / 5);
                Vector2 pA = L.Pt(a0, side * 5f), pB = L.Pt(a0 + alc, side * 10f);
                int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
                int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
                var ac = new HashSet<int>();
                AddRect(ac, x0, z0, x1, z1);
                for (int j = 0; j < segs.Count - 1; j++)
                    if (Near(ac, segs[j].cells, 2)) return false;
                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in ac) cells.Add(k);

                int outIdx = side > 0 ? (L.dir + 1) % 4 : (L.dir + 3) % 4;
                Vector2 c = L.Pt(a0 + alc / 2f, side * 7f);
                int target = Ri(1, count);
                slotLine = "slot perp " + count + " " + F(c.x) + " " + F(c.y) + " " + F(YawOf(outIdx)) + " target=" + target;
                PerpObstacles(c, outIdx, count, target);
                approach = c - Dir(outIdx) * 5f;
                minGears = 1;
                L.reserved.Add(new[] { a0 - 6f, a0 + alc + 6f });
                parkDesc = "yan cepte dik park (" + count + " yer, hedef " + target + ")";
                return true;
            }

            if (park == "LOT")
            {
                // 30x30 m açık otopark sahası: hedef sahanın ortasında, yana dönük. Oyuncu girişten sonra dönüp park eder.
                Vector2 lA = L.Pt(L.len - 5f, -15f), lB = L.Pt(L.len + 25f, 15f);
                int lx0 = Mathf.RoundToInt(Mathf.Min(lA.x, lB.x)), lx1 = Mathf.RoundToInt(Mathf.Max(lA.x, lB.x));
                int lz0 = Mathf.RoundToInt(Mathf.Min(lA.y, lB.y)), lz1 = Mathf.RoundToInt(Mathf.Max(lA.y, lB.y));
                var lc = new HashSet<int>();
                AddRect(lc, lx0, lz0, lx1, lz1);
                for (int j = 0; j < segs.Count - 1; j++)
                    if (Near(lc, segs[j].cells, 2)) return false;
                areas.Add(new[] { lx0, lz0, lx1, lz1 });
                foreach (int k in lc) cells.Add(k);

                int sd = Chance(0.5f) ? 1 : -1;
                int outIdx = sd > 0 ? (f + 1) % 4 : (f + 3) % 4;
                Vector2 c = L.Pt(L.len + 12f, sd * 3f);
                int target = d <= 3 ? 2 : Ri(1, 3);
                slotLine = "slot perp 3 " + F(c.x) + " " + F(c.y) + " " + F(YawOf(outIdx)) + " target=" + target;
                PerpObstacles(c, outIdx, 3, target);
                approach = c - Dir(outIdx) * 5f;
                minGears = 1;
                L.reserved.Add(new[] { L.len - 12f, L.len + 5f });
                if (d >= 3)
                {
                    ParkedCar(L.Pt(L.len + 19f, sd * 11f), YawOf(f));
                    ParkedCar(L.Pt(L.len + 4f, -sd * 11f), YawOf(f));
                    featNames.Add("park halinde araç");
                    featNames.Add("park halinde araç");
                }
                parkDesc = "açık sahanın ortasında yan dönük dik park (3 yer, hedef " + target + ")";
                return true;
            }

            // HALL: 20 m genişliğinde uç salonu, çapraz park
            {
                Vector2 pA = L.Pt(L.len - 10f, -10f), pB = L.Pt(L.len + 5f, 10f);
                int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
                int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
                var hc = new HashSet<int>();
                AddRect(hc, x0, z0, x1, z1);
                for (int j = 0; j < segs.Count - 1; j++)
                    if (Near(hc, segs[j].cells, 2)) return false;
                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in hc) cells.Add(k);

                int target = Ri(1, 3);
                string kind = Chance(0.5f) ? "angL" : "angR";
                Vector2 c = L.Pt(L.len - 0.6f, 0f);
                slotLine = "slot " + kind + " 3 " + F(c.x) + " " + F(c.y) + " " + F(YawOf(f)) + " target=" + target;
                Vector2 axis = Dir((f + 1) % 4);
                for (int i = 1; i <= 3; i++)
                {
                    if (i == target) continue;
                    Vector2 p = c + axis * ((i - 2) * 3.6f);
                    AddCircle(p.x, p.y, 2.2f);
                }
                approach = c - Dir(f) * 5.5f;
                minGears = 2;
                L.reserved.Add(new[] { L.len - 18f, L.len + 5f });
                int circleSide = (opt.movingCircle && d >= 8 && layout != Layout.Plaza && layout != Layout.Open) ? (Chance(0.5f) ? 1 : -1) : 0;
                if (d >= 5)
                {
                    if (circleSide != -1) ParkedCar(L.Pt(L.len - 8f, -7.5f), YawOf(f));
                    if (circleSide != 1) ParkedCar(L.Pt(L.len - 8f, 7.5f), YawOf(f));
                }
                if (circleSide != 0) AddMovingCircle(L, circleSide);
                parkDesc = "salonda çapraz park (" + kind + ", hedef " + target + ")";
                return true;
            }
        }

        // ------------------------------------------------------------ düzen: meydan

private bool BuildLayout()
        {
            if (layout == Layout.Plaza) return BuildPlaza();
            if (layout == Layout.Open) return BuildOpen();
            if (layout == Layout.Branch) return BuildBranch();
            if (layout == Layout.Ring) return BuildRing();
            if (layout == Layout.Cross) return BuildCross();
            return true;
        }

        /// <summary>
        /// Daire üzerindeki arabanın davranışı. 0 sabit dönen, 1 aralıklı duran (12. seviyeden), 2 hızlanıp yavaşlayan (16. seviyeden).
        /// Art arda aynı davranış gelmez. Havuzda tek seçenek varken rastgele sayı harcanmaz, eski seviyeler aynı kalır.
        /// </summary>
        private string PickCircleBehavior()
        {
            var pool = new List<int> { 0 };
            if (designNo >= 12) pool.Add(1);
            if (designNo >= 16) pool.Add(2);
            if (pool.Count > 1) pool.Remove(lastCircleBehavior);
            int pick = pool.Count == 1 ? pool[0] : pool[Ri(0, pool.Count - 1)];
            lastCircleBehavior = pick;
            if (pick == 1) return " mode=stopgo move=" + F(Rf(2.5f, 3.5f)) + " stop=" + F(Rf(1.2f, 2.0f));
            if (pick == 2) return " mode=surge min=" + F(Rf(0.3f, 0.45f)) + " max=" + F(Rf(1.5f, 1.8f)) + " period=" + F(Rf(3.5f, 5.0f));
            return "";
        }

        private void PlazaCircle(Vector2 c, float r, List<Vector3> list)
        {
            bool cw = Chance(0.5f);
            body.Add("car_moving_circle " + F(c.x) + " " + F(c.y) + " " + F(r)
                     + " speed=" + F(MovingSpeed(5)) + " dir=" + (cw ? "cw" : "ccw") + PickCircleBehavior());
            AddCircle(c.x, c.y, r + 1.2f);
            list.Add(new Vector3(c.x, c.y, r + 1.2f));
            movCount++;
            bonusMoving++;
            featNames.Add("daire üzerinde hareketli araba");
        }

        /// <summary>
        /// Orta segmentin bir bölümü 30x30 m'lik açık meydana dönüşür. Meydanda daire üzerinde hareketli araba
        /// (zorluk 8+ için iki tane) ve park halinde araç adaları bulunur. Daire alanı sabit engel sayıldığı için
        /// çözülebilirlik testi yan geçidin var olduğunu doğrular.
        /// </summary>
        private bool BuildPlaza()
        {
            int n = segs.Count;
            if (n < 4) return true;                          // yol çok kısa: meydan sığmaz, düz yolla devam
            int si = Ri(1, n - 3);                           // ilk ve son segment ile komşusu dışında
            Seg s = segs[si];
            int aMaxI = (Mathf.RoundToInt(s.len) - 25) / 5;
            if (aMaxI < 1) return false;
            float a0 = 5f * Ri(1, aMaxI);

            Vector2 pA = s.Pt(a0, -15f), pB = s.Pt(a0 + 30f, 15f);
            int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
            int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
            var pc = new HashSet<int>();
            AddRect(pc, x0, z0, x1, z1);
            for (int j = 0; j < n; j++)
                if (Mathf.Abs(j - si) > 1 && Near(pc, segs[j].cells, 2)) return false;   // diğer yollardan en az 10 m
            areas.Add(new[] { x0, z0, x1, z1 });
            foreach (int k in pc) cells.Add(k);
            s.reserved.Add(new[] { a0 - 3f, a0 + 33f });      // rastgele engeller meydana girmesin

            var cs = new List<Vector3>();
            if (opt.movingCircle)
            {
                if (d >= 8)
                {
                    int sd = Chance(0.5f) ? 1 : -1;
                    PlazaCircle(s.Pt(a0 + 9f, sd * 5f), Rf(3f, 3.6f), cs);
                    PlazaCircle(s.Pt(a0 + 21f, -sd * 5f), Rf(3f, 3.6f), cs);
                }
                else
                {
                    PlazaCircle(s.Pt(a0 + 15f, Rf(-3f, 3f)), Rf(3f, 4f), cs);
                }
            }

            var cars = new List<Vector2>();
            for (int k = 0; k < 2; k++)
            {
                float a = a0 + Mathf.Round(Rf(5f, 25f));
                float t = (Chance(0.5f) ? 1 : -1) * Rf(8f, 11f);
                Vector2 p = s.Pt(a, t);
                bool clash = false;
                foreach (Vector3 c in cs)
                    if (Vector2.Distance(p, new Vector2(c.x, c.y)) < c.z + 3.2f) { clash = true; break; }
                foreach (Vector2 o in cars)
                    if (Vector2.Distance(p, o) < 5f) { clash = true; break; }
                if (clash) continue;
                cars.Add(p);
                ParkedCar(p, YawOf(s.dir));
                featNames.Add("park halinde araç");
            }
            return true;
        }

/// <summary>
        /// Orta segmentin bir bölümü 40x40 m'lik geniş otopark sahasına dönüşür. İçinde dönüşümlü iki koni kolu (slalom),
        /// iki daire üzerinde hareketli araba ve köşelerde park halinde araçlar bulunur.
        /// </summary>
        private bool BuildOpen()
        {
            int n = segs.Count;
            if (n < 4) return true;
            int si = Ri(1, n - 3);
            Seg s = segs[si];
            int aMaxI = (Mathf.RoundToInt(s.len) - 35) / 5;
            if (aMaxI < 1) return false;
            float a0 = 5f * Ri(1, aMaxI);

            Vector2 pA = s.Pt(a0, -20f), pB = s.Pt(a0 + 40f, 20f);
            int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
            int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
            var pc = new HashSet<int>();
            AddRect(pc, x0, z0, x1, z1);
            for (int j = 0; j < n; j++)
                if (Mathf.Abs(j - si) > 1 && Near(pc, segs[j].cells, 2)) return false;
            areas.Add(new[] { x0, z0, x1, z1 });
            foreach (int k in pc) cells.Add(k);
            s.reserved.Add(new[] { a0 - 3f, a0 + 43f });

            int sd = Chance(0.5f) ? 1 : -1;
            ConeArm(s, a0 + 8f, sd * 3f, sd * 13f);
            ConeArm(s, a0 + 26f, -sd * 3f, -sd * 13f);
            featNames.Add("koni kolu");
            featNames.Add("koni kolu");

            var cs = new List<Vector3>();
            if (opt.movingCircle)
            {
                PlazaCircle(s.Pt(a0 + 17f, -sd * 7f), Rf(3f, 3.6f), cs);
                PlazaCircle(s.Pt(a0 + 34f, sd * 7f), Rf(3f, 3.6f), cs);
            }

            var cars = new List<Vector2>();
            for (int k = 0; k < 3; k++)
            {
                float a = a0 + Mathf.Round(Rf(4f, 36f));
                float t = (Chance(0.5f) ? 1 : -1) * Rf(15f, 17.5f);
                Vector2 p = s.Pt(a, t);
                bool clash = false;
                foreach (Vector3 c in cs)
                    if (Vector2.Distance(p, new Vector2(c.x, c.y)) < c.z + 3.2f) { clash = true; break; }
                foreach (Vector2 o in cars)
                    if (Vector2.Distance(p, o) < 5f) { clash = true; break; }
                if (clash) continue;
                cars.Add(p);
                ParkedCar(p, YawOf(s.dir));
                featNames.Add("park halinde araç");
            }
            return true;
        }

/// <summary>
        /// Ana yoldan çıkan 20-30 m'lik çıkmaz yan kollar (zorluk 8+ için iki tane). Kolun ucunda park halinde iki araç
        /// ve ortasında bir bariyer durur; oyuncuyu yanlış yöne çeken yem görevi görür.
        /// </summary>
        private bool BuildBranch()
        {
            int n = segs.Count;
            if (n < 4) return true;
            int want = d >= 8 ? 2 : 1;
            var used = new List<int>();
            var all = new HashSet<int>();
            int built = 0;
            string[] kinds = { "barrier2", "barrier3", "barrier_construction" };
            for (int attempt = 0; attempt < 10 && built < want; attempt++)
            {
                int si = Ri(1, n - 2);
                if (used.Contains(si)) continue;
                Seg s = segs[si];
                int aMaxI = (Mathf.RoundToInt(s.len) - 15) / 5;
                if (aMaxI < 2) continue;
                float a0 = 5f * Ri(2, aMaxI);
                int sd = Chance(0.5f) ? 1 : -1;
                int L = 5 * Ri(4, 6);

                Vector2 pA = s.Pt(a0 - 5f, sd * 5f), pB = s.Pt(a0 + 5f, sd * (5f + L));
                int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
                int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
                var pc = new HashSet<int>();
                AddRect(pc, x0, z0, x1, z1);
                bool bad = false;
                for (int j = 0; j < n; j++)
                    if (j != si && Near(pc, segs[j].cells, Mathf.Abs(j - si) == 1 ? 1 : 2)) { bad = true; break; }
                if (bad || Near(pc, all, 2)) continue;

                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in pc) { cells.Add(k); all.Add(k); }
                s.reserved.Add(new[] { a0 - 8f, a0 + 8f });
                used.Add(si);
                built++;

                float yaw = YawOf(sd > 0 ? (s.dir + 1) % 4 : (s.dir + 3) % 4);
                Vector2 c1 = s.Pt(a0 - 2.6f, sd * (L + 0.5f)), c2 = s.Pt(a0 + 2.6f, sd * (L + 0.5f));
                ParkedCar(c1, yaw);
                ParkedCar(c2, yaw);
                featNames.Add("park halinde araç");
                featNames.Add("park halinde araç");

                string kind = kinds[rng.Next(kinds.Length)];
                float r = kind == "barrier2" ? 1.3f : (kind == "barrier3" ? 1.8f : 1.4f);
                Vector2 bp = s.Pt(a0 + (Chance(0.5f) ? 2.5f : -2.5f), sd * (5f + L * 0.5f));
                body.Add(kind + " " + F(bp.x) + " " + F(bp.y) + " " + F(yaw));
                AddCircle(bp.x, bp.y, r);
                featNames.Add("bariyer");
            }
            return built > 0;
        }
        /// <summary>
        /// Halka: yolun iki paralel segmenti (i ve i+2, U bicimi) kisa bir koprüyle baglanir. Oyuncu ya koprüdeki
        /// engelleri (park halinde arac + bariyer) asip kisa yoldan gider ya da uzun yoldan dolasir.
        /// </summary>
        private bool BuildRing()
        {
            int n = segs.Count;
            if (n < 4) return true;
            var cand = new List<int>();
            for (int i = 0; i + 2 < n; i++)
                if ((segs[i].dir + 2) % 4 == segs[i + 2].dir) cand.Add(i);
            if (cand.Count == 0) return false;

            var segCells = new HashSet<int>();
            foreach (Seg q in segs) foreach (int k in q.cells) segCells.Add(k);
            var others = new HashSet<int>();
            foreach (int k in cells) if (!segCells.Contains(k)) others.Add(k);

            for (int attempt = 0; attempt < 8; attempt++)
            {
                int i = cand[rng.Next(cand.Count)];
                Seg s = segs[i], u = segs[i + 1], w = segs[i + 2];
                float lo = Mathf.Max(s.len - w.len + 5f + (i + 2 == n - 1 ? 25f : 0f), 15f);
                float hi = s.len - 25f;
                int loI = Mathf.CeilToInt(lo / 5f), hiI = Mathf.FloorToInt(hi / 5f);
                if (hiI < loI) continue;
                float ab = 5f * Ri(loI, hiI);
                int sd = u.dir == (s.dir + 1) % 4 ? 1 : -1;
                float M = u.len;

                Vector2 pA = s.Pt(ab - 5f, 0f), pB = s.Pt(ab + 5f, sd * M);
                int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
                int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
                var pc = new HashSet<int>();
                AddRect(pc, x0, z0, x1, z1);
                bool bad = false;
                for (int j = 0; j < n; j++)
                    if ((j < i || j > i + 2) && Near(pc, segs[j].cells, 2)) { bad = true; break; }
                if (bad || Near(pc, others, 1)) continue;

                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in pc) cells.Add(k);
                s.reserved.Add(new[] { ab - 8f, ab + 8f });
                Vector2 pm = s.Pt(ab, 0f);
                float aw = Vector2.Dot(pm - w.start, w.D);
                w.reserved.Add(new[] { aw - 8f, aw + 8f });

                float yaw = YawOf(u.dir);
                float side = Chance(0.5f) ? 1f : -1f;
                ParkedCar(s.Pt(ab - side * 3f, sd * M * 0.35f), yaw);
                featNames.Add("park halinde araç");

                string[] kinds = { "barrier2", "barrier3", "barrier_construction" };
                string kind = kinds[rng.Next(kinds.Length)];
                float r = kind == "barrier2" ? 1.3f : (kind == "barrier3" ? 1.8f : 1.4f);
                Vector2 bp = s.Pt(ab + side * 2.5f, sd * M * 0.65f);
                body.Add(kind + " " + F(bp.x) + " " + F(bp.y) + " " + F(yaw));
                AddCircle(bp.x, bp.y, r);
                featNames.Add("bariyer");
                featNames.Add("halka köprü (kısa yol)");
                return true;
            }
            return false;
        }

/// <summary>
        /// Çapraz kavşak: orta bir segmenti iki yandan kesen 10 m genişliğinde çapraz yol. İki kolun da ucu çıkmazdır, ucunda park halinde iki araç durur,
        /// kollardan birinin ortasında bariyer vardır. Oyuncuyu yanlış yöne çeken yem görevi görür.
        /// </summary>
        private bool BuildCross()
        {
            int n = segs.Count;
            if (n < 3) return true;

            var segCells = new HashSet<int>();
            foreach (Seg q in segs) foreach (int k in q.cells) segCells.Add(k);
            var others = new HashSet<int>();
            foreach (int k in cells) if (!segCells.Contains(k)) others.Add(k);

            string[] kinds = { "barrier2", "barrier3", "barrier_construction" };
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int si = Ri(1, n - 2);
                Seg s = segs[si];
                int aMaxI = (Mathf.RoundToInt(s.len) - 15) / 5;
                if (aMaxI < 2) continue;
                float a0 = 5f * Ri(2, aMaxI);
                int L1 = 5 * Ri(3, 5), L2 = 5 * Ri(3, 5);

                Vector2 pA = s.Pt(a0 - 5f, -(5f + L1)), pB = s.Pt(a0 + 5f, 5f + L2);
                int x0 = Mathf.RoundToInt(Mathf.Min(pA.x, pB.x)), x1 = Mathf.RoundToInt(Mathf.Max(pA.x, pB.x));
                int z0 = Mathf.RoundToInt(Mathf.Min(pA.y, pB.y)), z1 = Mathf.RoundToInt(Mathf.Max(pA.y, pB.y));
                var pc = new HashSet<int>();
                AddRect(pc, x0, z0, x1, z1);
                bool bad = false;
                for (int j = 0; j < n; j++)
                    if (j != si && Near(pc, segs[j].cells, Mathf.Abs(j - si) == 1 ? 1 : 2)) { bad = true; break; }
                if (bad || Near(pc, others, 1)) continue;

                areas.Add(new[] { x0, z0, x1, z1 });
                foreach (int k in pc) cells.Add(k);
                s.reserved.Add(new[] { a0 - 8f, a0 + 8f });

                int barrierSide = Chance(0.5f) ? 1 : -1;
                for (int arm = 0; arm < 2; arm++)
                {
                    int sd = arm == 0 ? 1 : -1;
                    int L = sd > 0 ? L2 : L1;
                    float yaw = YawOf(sd > 0 ? (s.dir + 1) % 4 : (s.dir + 3) % 4);
                    ParkedCar(s.Pt(a0 - 2.6f, sd * (L + 0.5f)), yaw);
                    ParkedCar(s.Pt(a0 + 2.6f, sd * (L + 0.5f)), yaw);
                    featNames.Add("park halinde araç");
                    featNames.Add("park halinde araç");
                    if (sd == barrierSide)
                    {
                        string kind = kinds[rng.Next(kinds.Length)];
                        float r = kind == "barrier2" ? 1.3f : (kind == "barrier3" ? 1.8f : 1.4f);
                        Vector2 bp = s.Pt(a0 + (Chance(0.5f) ? 2.5f : -2.5f), sd * (5f + L * 0.5f));
                        body.Add(kind + " " + F(bp.x) + " " + F(bp.y) + " " + F(yaw));
                        AddCircle(bp.x, bp.y, r);
                        featNames.Add("bariyer");
                    }
                }
                featNames.Add("çapraz kavşak");
                return true;
            }
            return false;
        }





        private void ComputeBounds()
        {
            int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
            foreach (int key in cells)
            {
                int ix = key / 1000 - 500, iz = key % 1000 - 500;
                if (ix < minX) minX = ix;
                if (ix > maxX) maxX = ix;
                if (iz < minZ) minZ = iz;
                if (iz > maxZ) maxZ = iz;
            }
            bounds = new Bounds(
                new Vector3((minX + maxX + 1) * 2.5f, 0f, (minZ + maxZ + 1) * 2.5f),
                new Vector3((maxX - minX + 1) * 5f, 0f, (maxZ - minZ + 1) * 5f));
        }

        // ------------------------------------------------------------ engeller

        private string PickFeature()
        {
            var w = new List<string>();
            for (int i = 0; i < 3; i++) w.Add("cars");
            for (int i = 0; i < 2; i++) w.Add("cones");
            if (d >= 2) { w.Add("coneChicane"); w.Add("coneChicane"); w.Add("barriers"); w.Add("barriers"); }
            if (d >= 3) { w.Add("wallChicane"); w.Add("wallChicane"); w.Add("wallChicane"); }
            if (d >= 4) { w.Add("gate"); w.Add("gate"); w.Add("gate"); }
            if (d >= 7) { w.Add("doubleGate"); w.Add("doubleGate"); }
            if (opt.movingLine && d >= 5 && movCount < MaxMoving()) { w.Add("movingLine"); w.Add("movingLine"); w.Add("movingLine"); }
            return w[rng.Next(w.Count)];
        }

        private void PlaceFeatures()
        {
            int target = 2 + d / 2;
            int placed = 0;
            // Karşılıklı çift: yalnızca yüksek seviyelerde, seviye başına en fazla bir tane; slot dolmadan önce denenir.
            if (opt.movingLine && designNo >= 20 && Chance(0.5f))
                for (int g = 0; g < 20 && pairCount == 0; g++) TryPlace("movingPair");
            for (int guard = 0; guard < 120 && placed < target; guard++)
                if (TryPlace(PickFeature())) placed++;
            if (d >= 8 && !hasGate)
                for (int g = 0; g < 20 && !hasGate; g++) TryPlace(d >= 9 ? "doubleGate" : "gate");
            if (opt.movingLine && d >= 5 && movLine == 0)
                for (int g = 0; g < 20 && movLine == 0; g++) TryPlace("movingLine");
        }

        private static bool Free(Seg s, float a0, float a1)
        {
            foreach (float[] r in s.reserved)
                if (a0 < r[1] && a1 > r[0]) return false;
            return true;
        }

        private bool TryPlace(string t)
        {
            if (t == "movingLine" && movCount >= MaxMoving()) return false;
            if (t == "movingPair" && (pairCount > 0 || movCount + 2 > MaxMoving())) return false;
            int n = segs.Count;
            int count = 1;
            float pre = 3f, post = 3f;
            switch (t)
            {
                case "cars": count = Ri(1, d >= 7 ? 4 : 3); post = (count - 1) * 5.5f + 3f; break;
                case "coneChicane":
                case "wallChicane": post = 13f; break;
                case "barriers": post = 9f; break;
                case "movingPair": post = 8f; break;
                case "doubleGate": post = 15f; break;
            }
            for (int attempt = 0; attempt < 14; attempt++)
            {
                int si = Ri(0, n - 1);
                Seg s = segs[si];
                float lo = si == 0 ? 9f : 5f;
                float hi = si == n - 1 ? s.len + 5f : s.len - 5f;
                float aMin = lo + pre, aMax = hi - post;
                if (aMax < aMin) continue;
                float a = Mathf.Round(Rf(aMin, aMax) * 2f) / 2f;
                if (!Free(s, a - pre, a + post)) continue;
                s.reserved.Add(new[] { a - pre, a + post });

                string name;
                switch (t)
                {
                    case "cars": ApplyCars(s, a, count); name = "park halinde araç"; break;
                    case "cones": ApplyCones(s, a); name = "koni kolu"; break;
                    case "coneChicane": ApplyChicane(s, a, true); name = "koni şikanı"; break;
                    case "wallChicane": ApplyChicane(s, a, false); name = "duvar şikanı"; break;
                    case "barriers": ApplyBarriers(s, a); name = "bariyer"; break;
                    case "gate": ApplyGate(s, a, 0); hasGate = true; name = "hareketli bariyer kapısı"; break;
                    case "movingLine": ApplyMovingLine(s, a); name = "çizgi üzerinde hareketli araba"; break;
                    case "movingPair": ApplyMovingPair(s, a); name = "karşılıklı hareketli araba çifti"; break;
                    default: ApplyGate(s, a, 0); ApplyGate(s, a + 12f, 1); hasGate = true; name = "çift hareketli bariyer kapısı"; break;
                }
                featNames.Add(name);
                return true;
            }
            return false;
        }

        private void ApplyCars(Seg s, float a, int count)
        {
            int side = Chance(0.5f) ? 1 : -1;
            for (int i = 0; i < count; i++)
                ParkedCar(s.Pt(a + i * 5.5f, side * 2.5f), YawOf(s.dir));
        }

        private void WallArm(Seg s, float a, float t0, float t1)
        {
            if (t1 - t0 < 0.4f) return;
            Vector2 p0 = s.Pt(a, t0), p1 = s.Pt(a, t1);
            if (s.dir % 2 == 1)   // E/W: koridor x boyunca, duvar dikey
            {
                float zlo = Mathf.Min(p0.y, p1.y), zhi = Mathf.Max(p0.y, p1.y);
                body.Add("wallv " + F(p0.x) + " " + F(zlo) + " " + F(zhi));
                AddBox(p0.x, (zlo + zhi) / 2f, 0.7f, (zhi - zlo) / 2f, 0f);
            }
            else                  // N/S: koridor z boyunca, duvar yatay
            {
                float xlo = Mathf.Min(p0.x, p1.x), xhi = Mathf.Max(p0.x, p1.x);
                body.Add("wallh " + F(p0.y) + " " + F(xlo) + " " + F(xhi));
                AddBox((xlo + xhi) / 2f, p0.y, (xhi - xlo) / 2f, 0.7f, 0f);
            }
        }

        private void ConeArm(Seg s, float a, float t0, float t1)
        {
            if (t1 - t0 < 0.4f) return;
            Vector2 p0 = s.Pt(a, t0), p1 = s.Pt(a, t1);
            if (s.dir % 2 == 1)
            {
                float zlo = Mathf.Min(p0.y, p1.y), zhi = Mathf.Max(p0.y, p1.y);
                body.Add("conev " + F(p0.x) + " " + F(zlo) + " " + F(zhi) + " 1.5");
                AddBox(p0.x, (zlo + zhi) / 2f, 0.5f, (zhi - zlo) / 2f, 0f);
            }
            else
            {
                float xlo = Mathf.Min(p0.x, p1.x), xhi = Mathf.Max(p0.x, p1.x);
                body.Add("coneh " + F(p0.y) + " " + F(xlo) + " " + F(xhi) + " 1.5");
                AddBox((xlo + xhi) / 2f, p0.y, (xhi - xlo) / 2f, 0.5f, 0f);
            }
        }

        private void Arm(Seg s, float a, int side, float arm, bool cones)
        {
            float t0 = side > 0 ? 5f - arm : -5f;
            float t1 = side > 0 ? 5f : -5f + arm;
            if (cones) ConeArm(s, a, t0, t1); else WallArm(s, a, t0, t1);
        }

        private void ApplyCones(Seg s, float a)
        {
            Arm(s, a, Chance(0.5f) ? 1 : -1, Rf(5f, 6f), true);
        }

        private void ApplyChicane(Seg s, float a, bool cones)
        {
            float arm = d < 5 ? 5f : 6f;
            int sd = Chance(0.5f) ? 1 : -1;
            Arm(s, a, sd, arm, cones);
            Arm(s, a + 10f, -sd, arm, cones);
        }

        private void ApplyBarriers(Seg s, float a)
        {
            string[] kinds = { "barrier2", "barrier3", "barrier_construction" };
            int side = Chance(0.5f) ? 1 : -1;
            for (int i = 0; i < 2; i++)
            {
                string kind = kinds[rng.Next(kinds.Length)];
                Vector2 p = s.Pt(a + i * 6f, (i == 0 ? side : -side) * 3.8f);
                float r = kind == "barrier2" ? 1.3f : (kind == "barrier3" ? 1.8f : 1.4f);
                body.Add(kind + " " + F(p.x) + " " + F(p.y) + " " + F(YawOf(s.dir)));
                AddCircle(p.x, p.y, r);
            }
        }

        /// <summary>Toplam hareketli araba üst sınırı: zorluk 5-7'de 1, 8 ve üstünde 2.</summary>
        private int MaxMoving() { return (d >= 8 ? 2 : 1) + bonusMoving; }

private float MovingSpeed(int fromDifficulty)
        {
            // Seviye numarasına bağlı eğri (zorluk 5-10 aralığına sıkışmasın diye): 2,0 m/s'den 40. seviyede 5,6 m/s'ye.
            // fromDifficulty 5 = çizgi ve meydan arabaları (6. seviyeden), 8 = salon arabaları (10. seviyeden).
            float startLevel = fromDifficulty <= 5 ? 6f : 10f;
            float t = Mathf.Clamp01((designNo - startLevel) / (40f - startLevel));
            return Mathf.Lerp(2.0f, 5.6f, t) * Rf(0.92f, 1.08f);   // her araba biraz farklı hızda
        }

/// <summary>
        /// Çizgi üzerindeki arabanın davranışı. 0 sabit tempolu, 1 bekleyen (uzun bekleyip hızlı geçer),
        /// 2 ani atak (çok hızlı), 3 sık trafik (yavaş ama sık), 4 düzensiz (bekleme süresi turdan tura değişir, 16. seviyeden). Seviye ilerledikçe yeni davranışlar açılır,
        /// art arda aynı davranış gelmez.
        /// </summary>
private void PickLineBehavior(out float speed, out float delay, out string extra)
        {
            float baseSpeed = MovingSpeed(5);
            extra = "";
            var pool = new List<int> { 0 };
            if (designNo >= 12) pool.Add(1);
            if (designNo >= 16) pool.Add(4);   // düzensiz ritim
            if (designNo >= 20) pool.Add(2);
            if (designNo >= 28) pool.Add(3);
            if (pool.Count > 1) pool.Remove(lastMoveBehavior);
            int pick = pool[Ri(0, pool.Count - 1)];
            lastMoveBehavior = pick;
            switch (pick)
            {
                case 1:  speed = baseSpeed * 1.2f; delay = Rf(3.6f, 4.4f); break;
                case 2:  speed = Mathf.Min(baseSpeed * 1.45f, 6.5f); delay = Rf(2.8f, 3.4f); break;
                case 3:  speed = baseSpeed * 0.85f; delay = Rf(1.0f, 1.4f); break;
                case 4:
                    // Düzensiz: her uçta bekleme [delay, delaymax] aralığında turdan tura değişir (tohumlu, seviye her açıldığında aynı).
                    speed = baseSpeed * 1.1f;
                    delay = Rf(0.8f, 1.2f);
                    extra = " delaymax=" + F(Rf(4.2f, 5.0f)) + " seed=" + Ri(1, 9999);
                    break;
                default: speed = baseSpeed; delay = Rf(2.0f, 2.6f); break;
            }
        }


        /// <summary>
        /// Koridoru enine kesen çizgide ilerleyen araba. Çizgi sonunda yok olur, 2 sn sonra başlangıçta yeniden doğar.
        /// Çözülebilirlik testine sabit engel olarak eklenmez (hareketli bariyer kapısıyla aynı mantık): yol zaten engelsiz kalır.
        /// </summary>
private void ApplyMovingLine(Seg s, float a)
        {
            const float len = 6.4f;                       // başlangıç ve bitiş koridor eksenine ±3,2 m
            int from = Chance(0.5f) ? -1 : 1;             // doğduğu yan
            Vector2 p = s.Pt(a, from * (len / 2f));
            float yaw = YawOf(from < 0 ? (s.dir + 1) % 4 : (s.dir + 3) % 4);   // karşı yana doğru
            float speed, delay;
            string extra;
            PickLineBehavior(out speed, out delay, out extra);
            body.Add("car_moving " + F(p.x) + " " + F(p.y) + " " + F(yaw) + " " + F(len)
                     + " speed=" + F(speed) + " delay=" + F(delay) + extra);
            movCount++;
            movLine++;
        }

/// <summary>
        /// Karşılıklı çift: aynı koridorda 5 m arayla iki araba, zıt yanlardan doğar (zıt yönlerde gider).
        /// İkisi aynı anda başlar ve ayna hareket eder: biri koridoru soldan sağa keserken diğeri sağdan sola keser (zıt yönler).
        /// Aynı hız ve aynı bekleme kullanıldığı için iki araba da aynı anda uçlarda bekler: güvenli geçiş penceresi tek arabadakiyle aynı kalır, Solvable() değişmez.
        /// </summary>
        private void ApplyMovingPair(Seg s, float a)
        {
            const float len = 6.4f;
            const float gap = 5f;

            float speed = MovingSpeed(5);
            float delay = Rf(1.2f, 2.0f);

            int from = Chance(0.5f) ? -1 : 1;
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? from : -from;
                Vector2 p = s.Pt(a + k * gap, side * (len / 2f));
                float yaw = YawOf(side < 0 ? (s.dir + 1) % 4 : (s.dir + 3) % 4);
                body.Add("car_moving " + F(p.x) + " " + F(p.y) + " " + F(yaw) + " " + F(len)
                         + " speed=" + F(speed) + " delay=" + F(delay) );
            }
            movCount += 2;
            movLine++;
            pairCount++;
        }


        /// <summary>
        /// Salonun (HALL) bir yanında dönen araba. Dairenin kapladığı alan (yarıçap + 1,2 m araç payı) sabit engel sayılır,
        /// böylece oyuncunun yanından geçen güvenli bir yol her zaman vardır.
        /// </summary>
        private void AddMovingCircle(Seg L, int side)
        {
            float r = Rf(2.0f, 2.5f);
            Vector2 c = L.Pt(L.len - 6.5f, side * 6f);
            bool cw = Chance(0.5f);
            body.Add("car_moving_circle " + F(c.x) + " " + F(c.y) + " " + F(r)
                     + " speed=" + F(MovingSpeed(8)) + " dir=" + (cw ? "cw" : "ccw") + PickCircleBehavior());
            AddCircle(c.x, c.y, r + 1.2f);
            movCount++;
            featNames.Add("daire üzerinde hareketli araba");
        }

        private string GateTiming(int idx)
        {
            float closed = d >= 10 ? 2.4f : (d >= 7 ? 2.2f : 2.0f);
            float open = d >= 10 ? 1.8f : (d >= 7 ? 2.0f : 2.5f);
            float offset = idx == 0 ? (Chance(0.5f) ? 0f : 1f) : (Chance(0.5f) ? closed : 1.5f);
            return "closed=" + F(closed) + " open=" + F(open) + " move=0.8 offset=" + F(offset);
        }

        /// <summary>
        /// Koridoru kapatan duvar + 4 m açıklık; açıklığın üstüne hareketli bariyer. Çubuk kapalıyken açıklığın 1 m'si boş kalır
        /// (araç sığmaz), açıkken 3,6 m geçit olur. Hareketli bariyer erişilebilirlik testinde geçilebilir sayılır.
        /// </summary>
        private void ApplyGate(Seg s, float a, int idx)
        {
            int o = Ri(-3, -1);
            int m = Chance(0.5f) ? 1 : -1;      // yanal ayna
            bool flip = Chance(0.5f);           // gövde açıklığın hangi ucunda
            float l0 = -5f, l1 = o, r0 = o + 4f, r1 = 5f;
            if (m > 0) { WallArm(s, a, l0, l1); WallArm(s, a, r0, r1); }
            else { WallArm(s, a, -r1, -r0); WallArm(s, a, -l1, -l0); }

            float tc = flip ? o + 2.5f : o + 1.5f;
            int sign = (flip ? -1 : 1) * m;
            int extIdx = sign > 0 ? (s.dir + 1) % 4 : (s.dir + 3) % 4;
            float yaw = ((extIdx + 3) % 4) * 90f;   // yaw = çubuğun uzama yönü (0 = doğu, 90 = güney, 180 = batı, 270 = kuzey)
            Vector2 p = s.Pt(a, m * tc);
            body.Add("barrier_moving " + F(p.x) + " " + F(p.y) + " " + F(yaw) + " " + GateTiming(idx));
        }

        // ------------------------------------------------------------ erişilebilirlik testi

        private static bool Inside(Obst o, float x, float z)
        {
            float dx = x - o.x, dz = z - o.z;
            if (o.circle) return dx * dx + dz * dz <= o.r * o.r;
            float th = o.yaw * Mathf.Deg2Rad;
            float s = Mathf.Sin(th), c = Mathf.Cos(th);
            float u = dx * c - dz * s;     // sağ eksen
            float v = dx * s + dz * c;     // ileri eksen
            return Mathf.Abs(u) <= o.hx && Mathf.Abs(v) <= o.hz;
        }

        private bool Solvable()
        {
            const float res = 0.5f;
            const float need = 3.0f;       // 1,5 m / 0,5 m
            float minX = bounds.min.x - 1f, minZ = bounds.min.z - 1f;
            int W = Mathf.CeilToInt((bounds.size.x + 2f) / res) + 1;
            int H = Mathf.CeilToInt((bounds.size.z + 2f) / res) + 1;
            var dist = new float[W * H];

            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float x = minX + (i + 0.5f) * res, z = minZ + (j + 0.5f) * res;
                    bool inArena = cells.Contains(Key(Mathf.FloorToInt(x / 5f), Mathf.FloorToInt(z / 5f)));
                    dist[j * W + i] = inArena ? 1e6f : 0f;
                }

            foreach (Obst o in obs)
            {
                float rad = o.circle ? o.r : Mathf.Sqrt(o.hx * o.hx + o.hz * o.hz);
                int i0 = Mathf.Max(0, Mathf.FloorToInt((o.x - rad - minX) / res));
                int i1 = Mathf.Min(W - 1, Mathf.CeilToInt((o.x + rad - minX) / res));
                int j0 = Mathf.Max(0, Mathf.FloorToInt((o.z - rad - minZ) / res));
                int j1 = Mathf.Min(H - 1, Mathf.CeilToInt((o.z + rad - minZ) / res));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                        if (Inside(o, minX + (i + 0.5f) * res, minZ + (j + 0.5f) * res)) dist[j * W + i] = 0f;
            }

            // Mesafe dönüşümü (chamfer)
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    int idx = j * W + i;
                    float v = dist[idx];
                    if (v == 0f) continue;
                    if (i > 0) v = Mathf.Min(v, dist[idx - 1] + 1f);
                    if (j > 0)
                    {
                        v = Mathf.Min(v, dist[idx - W] + 1f);
                        if (i > 0) v = Mathf.Min(v, dist[idx - W - 1] + 1.414f);
                        if (i < W - 1) v = Mathf.Min(v, dist[idx - W + 1] + 1.414f);
                    }
                    dist[idx] = v;
                }
            for (int j = H - 1; j >= 0; j--)
                for (int i = W - 1; i >= 0; i--)
                {
                    int idx = j * W + i;
                    float v = dist[idx];
                    if (v == 0f) continue;
                    if (i < W - 1) v = Mathf.Min(v, dist[idx + 1] + 1f);
                    if (j < H - 1)
                    {
                        v = Mathf.Min(v, dist[idx + W] + 1f);
                        if (i < W - 1) v = Mathf.Min(v, dist[idx + W + 1] + 1.414f);
                        if (i > 0) v = Mathf.Min(v, dist[idx + W - 1] + 1.414f);
                    }
                    dist[idx] = v;
                }

            int si = CellIndex(spawn, minX, minZ, res, W, H);
            int gi = CellIndex(approach, minX, minZ, res, W, H);
            if (dist[si] < need || dist[gi] < need) return false;

            var seen = new bool[W * H];
            var q = new Queue<int>();
            q.Enqueue(si);
            seen[si] = true;
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                if (cur == gi) return true;
                int ci = cur % W, cj = cur / W;
                if (ci > 0) Visit(cur - 1, dist, seen, q, need);
                if (ci < W - 1) Visit(cur + 1, dist, seen, q, need);
                if (cj > 0) Visit(cur - W, dist, seen, q, need);
                if (cj < H - 1) Visit(cur + W, dist, seen, q, need);
            }
            return seen[gi];
        }

        private static void Visit(int idx, float[] dist, bool[] seen, Queue<int> q, float need)
        {
            if (seen[idx] || dist[idx] < need) return;
            seen[idx] = true;
            q.Enqueue(idx);
        }

        private static int CellIndex(Vector2 p, float minX, float minZ, float res, int W, int H)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt((p.x - minX) / res), 0, W - 1);
            int j = Mathf.Clamp(Mathf.FloorToInt((p.y - minZ) / res), 0, H - 1);
            return j * W + i;
        }

        // ------------------------------------------------------------ çevre (kaldırım, okul, dekor)

        private static void Push(Dictionary<int, List<int>> map, int k, int coord, int along)
        {
            int key = k * 10000 + (coord + 500);
            List<int> list;
            if (!map.TryGetValue(key, out list)) { list = new List<int>(); map[key] = list; }
            list.Add(along);
        }

        private List<Run> BuildRuns()
        {
            var map = new Dictionary<int, List<int>>();
            foreach (int key in cells)
            {
                int ix = key / 1000 - 500, iz = key % 1000 - 500;
                if (!cells.Contains(Key(ix, iz + 1))) Push(map, 0, iz + 1, ix);
                if (!cells.Contains(Key(ix + 1, iz))) Push(map, 1, ix + 1, iz);
                if (!cells.Contains(Key(ix, iz - 1))) Push(map, 2, iz, ix);
                if (!cells.Contains(Key(ix - 1, iz))) Push(map, 3, ix, iz);
            }
            var runs = new List<Run>();
            foreach (KeyValuePair<int, List<int>> kv in map)
            {
                int k = kv.Key / 10000;
                int coord = kv.Key % 10000 - 500;
                List<int> list = kv.Value;
                list.Sort();
                int start = list[0], prev = list[0];
                for (int i = 1; i <= list.Count; i++)
                {
                    if (i < list.Count && list[i] == prev + 1) { prev = list[i]; continue; }
                    runs.Add(new Run { k = k, coord = coord * 5f, a = start * 5f, b = (prev + 1) * 5f });
                    if (i < list.Count) { start = list[i]; prev = list[i]; }
                }
            }
            return runs;
        }

        private static Vector2 EdgePoint(Run r, float along, float outward)
        {
            switch (r.k)
            {
                case 0: return new Vector2(along, r.coord + outward);
                case 1: return new Vector2(r.coord + outward, along);
                case 2: return new Vector2(along, r.coord - outward);
                default: return new Vector2(r.coord - outward, along);
            }
        }

        private float DistToArena(float x, float z)
        {
            int ix0 = Mathf.FloorToInt(x / 5f), iz0 = Mathf.FloorToInt(z / 5f);
            float best = 99f;
            for (int dx = -3; dx <= 3; dx++)
                for (int dz = -3; dz <= 3; dz++)
                {
                    int ix = ix0 + dx, iz = iz0 + dz;
                    if (!cells.Contains(Key(ix, iz))) continue;
                    float cx0 = ix * 5f, cz0 = iz * 5f;
                    float ex = Mathf.Max(Mathf.Max(cx0 - x, 0f), x - (cx0 + 5f));
                    float ez = Mathf.Max(Mathf.Max(cz0 - z, 0f), z - (cz0 + 5f));
                    best = Mathf.Min(best, Mathf.Sqrt(ex * ex + ez * ez));
                }
            return best;
        }

        private void BuildEnvironment()
        {
            List<Run> runs = BuildRuns();
            Run school = null;
            foreach (Run r in runs)
            {
                float len = r.b - r.a;
                if (len >= 10f && Chance(0.8f)) r.walk = true;
            }
            foreach (Run r in runs)
                if (r.walk && (school == null || (r.b - r.a) > (school.b - school.a))) school = r;
            if (school == null)
            {
                foreach (Run r in runs)
                    if (r.b - r.a >= 10f && (school == null || (r.b - r.a) > (school.b - school.a))) school = r;
                if (school != null) school.walk = true;
            }
            if (school != null) school.school = true;

            foreach (Run r in runs)
            {
                if (!r.walk) continue;
                walks.Add("walk " + DC[r.k] + " " + F(r.coord) + " " + F(r.a) + " " + F(r.b) + (r.school ? " school" : ""));
            }

            // Kenar dekoru: lamba, saksı, bank
            int li = 0;
            foreach (Run r in runs)
            {
                if (!r.walk) continue;
                float mid = (r.a + r.b) / 2f;
                int idx = 0;
                for (float p = r.a + 2.5f; p < r.b; p += 5f, idx++)
                {
                    if (r.school && Mathf.Abs(p - mid) < 6f) continue;
                    Vector2 pos = EdgePoint(r, p, 0.9f);
                    float yaw = r.k * 90f;
                    if (idx % 2 == 0)
                    {
                        decor.Add("decor " + ((li++ % 2 == 0) ? "light_modern" : "light_square") + " " + F(pos.x) + " " + F(pos.y) + " " + F(yaw));
                    }
                    else
                    {
                        double q = rng.NextDouble();
                        if (q < 0.4) decor.Add("decor planter " + F(pos.x) + " " + F(pos.y) + " " + F(yaw));
                        else if (q < 0.6) decor.Add("decor bench " + F(pos.x) + " " + F(pos.y) + " " + F(yaw));
                    }
                }
            }

            // Ağaç ve çalılar (çitin 5-13 m ötesi, okuldan uzak)
            Vector2 schoolAnchor = Vector2.zero;
            bool hasSchool = school != null;
            if (hasSchool) schoolAnchor = EdgePoint(school, (school.a + school.b) / 2f, 8f);
            string[] kinds = { "tree_oak", "tree", "tree_simple", "tree_small", "bush", "bush_large", "bush_small" };
            int treeCount = Mathf.Clamp(12 + cells.Count / 3, 14, 70);
            var placed = new List<Vector2>();
            for (int tries = 0; tries < treeCount * 12 && placed.Count < treeCount; tries++)
            {
                float x = Rf(bounds.min.x - 14f, bounds.max.x + 14f);
                float z = Rf(bounds.min.z - 14f, bounds.max.z + 14f);
                float dd = DistToArena(x, z);
                if (dd < 5f || dd > 13f) continue;
                var pt = new Vector2(x, z);
                if (hasSchool && Vector2.Distance(pt, schoolAnchor) < 14f) continue;
                bool tooClose = false;
                foreach (Vector2 o in placed) if ((o - pt).sqrMagnitude < 6.25f) { tooClose = true; break; }
                if (tooClose) continue;
                placed.Add(pt);
                decor.Add("decor " + kinds[rng.Next(kinds.Length)] + " " + F(x) + " " + F(z));
            }
        }

        // ------------------------------------------------------------ çıktı

        public Result Finish()
        {
            if (d >= 6) minGears += 1;
            var sb = new StringBuilder();
            sb.Append("level " + levelNo + " spawn=" + F(spawn.x) + "," + F(spawn.y) + "," + F(spawnYaw) + " minGears=" + minGears + "\n");
        sb.Append("theme " + ThemeFor(designNo) + "\n");
            foreach (int[] a in areas) sb.Append("area " + a[0] + " " + a[1] + " " + a[2] + " " + a[3] + "\n");
            foreach (string w in walks) sb.Append(w + "\n");
            sb.Append(slotLine + "\n");
            foreach (string s in body) sb.Append(s + "\n");
            foreach (string s in decor) sb.Append(s + "\n");

            var counts = new Dictionary<string, int>();
            foreach (string n in featNames) { int c; counts.TryGetValue(n, out c); counts[n] = c + 1; }
            var feat = new StringBuilder();
            foreach (KeyValuePair<string, int> kv in counts)
            {
                if (feat.Length > 0) feat.Append(", ");
                feat.Append(kv.Value + " " + kv.Key);
            }

            var r = new Result();
            r.ok = true;
            r.spec = sb.ToString();
            r.bounds = bounds;
            r.layout = layout.ToString();
            r.info = "Zorluk " + d + (tempo == 2 ? " (patron)" : (tempo == 1 ? " (dinlenme)" : "")) + " | " + segs.Count + " segment | alan " + (cells.Count * 25) + " m² | " + parkDesc
                   + (layoutLevel >= 1 ? " | düzen " + layout : "")
                   + "\nEngeller: " + (feat.Length > 0 ? feat.ToString() : "yok");
            return r;
        }
    }
}
#endif
