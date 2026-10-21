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
///  2) Park düzeni seçilir: END3 (uçta dik 3 yer), BAY (yan cepte dik 3/5 yer), HALL (geniş uçta çapraz 3 yer).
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
    }

    public static Result Generate(int levelNo, int difficulty, int seed)
    {
        difficulty = Mathf.Clamp(difficulty, 1, 10);
        for (int i = 0; i < 400; i++)
        {
            var g = new Gen(levelNo, difficulty, unchecked(seed * 7919 + i * 104729 + 13));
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
        private int minGears;
        private bool hasGate;
        private Bounds bounds;

        public Gen(int levelNo, int d, int seed)
        {
            this.levelNo = levelNo;
            this.d = d;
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
            string park = ChoosePark();
            if (!BuildPath(park)) return false;
            if (!BuildParking(park)) return false;
            ComputeBounds();
            if (cells.Count * 25 < 450 + 150 * d) return false;   // alan zorlukla büyür
            PlaceFeatures();
            if (!Solvable()) return false;
            BuildEnvironment();
            return true;
        }

        private string ChoosePark()
        {
            double r = rng.NextDouble();
            if (d <= 2) return "END3";
            if (d <= 5) return r < 0.5 ? "END3" : "BAY";
            if (d <= 8) return r < 0.2 ? "END3" : (r < 0.6 ? "BAY" : "HALL");
            return r < 0.2 ? "END3" : (r < 0.55 ? "BAY" : "HALL");
        }

        // ------------------------------------------------------------ yol

        private bool BuildPath(string park)
        {
            int n = 2 + (d + 1) / 3;                // 2..5 segment
            int dir = rng.Next(4);
            Vector2 p = Vector2.zero;
            int minLen = 20 + (d / 3) * 5;
            int maxLen = minLen + 10 + d;
            for (int i = 0; i < n; i++)
            {
                int len = 5 * Ri(minLen / 5, maxLen / 5);
                if (i == 0) len = Mathf.Max(len, 30);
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
                dir = (dir + (rng.Next(2) == 0 ? 1 : 3)) % 4;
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
                if (d >= 5)
                {
                    ParkedCar(L.Pt(L.len - 8f, -7.5f), YawOf(f));
                    ParkedCar(L.Pt(L.len - 8f, 7.5f), YawOf(f));
                }
                parkDesc = "salonda çapraz park (" + kind + ", hedef " + target + ")";
                return true;
            }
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
            return w[rng.Next(w.Count)];
        }

        private void PlaceFeatures()
        {
            int target = 2 + d / 2;
            int placed = 0;
            for (int guard = 0; guard < 120 && placed < target; guard++)
                if (TryPlace(PickFeature())) placed++;
            if (d >= 8 && !hasGate)
                for (int g = 0; g < 20 && !hasGate; g++) TryPlace(d >= 9 ? "doubleGate" : "gate");
        }

        private static bool Free(Seg s, float a0, float a1)
        {
            foreach (float[] r in s.reserved)
                if (a0 < r[1] && a1 > r[0]) return false;
            return true;
        }

        private bool TryPlace(string t)
        {
            int n = segs.Count;
            int count = 1;
            float pre = 3f, post = 3f;
            switch (t)
            {
                case "cars": count = Ri(1, d >= 7 ? 4 : 3); post = (count - 1) * 5.5f + 3f; break;
                case "coneChicane":
                case "wallChicane": post = 13f; break;
                case "barriers": post = 9f; break;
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
            r.info = "Zorluk " + d + " | " + segs.Count + " segment | alan " + (cells.Count * 25) + " m² | " + parkDesc
                   + "\nEngeller: " + (feat.Length > 0 ? feat.ToString() : "yok");
            return r;
        }
    }
}
#endif
