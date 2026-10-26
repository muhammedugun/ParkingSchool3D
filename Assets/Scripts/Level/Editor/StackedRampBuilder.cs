#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// E4 (üst üste binen katlar): zikzak rampalı, tüm katları aynı boyda çok katlı otopark üretir.
///
/// Neden ayrı sınıf: RampBuilder 12 m'lik, 1,2 m yükselen rampa içindir ve eski seviyelerin sonuçları ona bağlıdır. Burada kat yüksekliği 3 m,
/// rampa uzun ve parametrelidir. Adlandırma LevelLayoutChecker'ın çok katlı moduyla uyumludur:
///   Floor/Ramp_N (Ramp_Seg0.., Ramp_Support.., Deck), Obstacles/Ramp_N_Rails, Slabs (grup işareti), Obstacles/Slab_Rails, Obstacles/Column_N.
///
/// Yerleşim (seviye yerel metre, +Z yapının ilerleme yönü):
///   - Tüm katların döşemesi aynı boydadır: x slabX0..slabX1, z slabZ0..slabZ1 (varsayılan 60 m). Kat sayısı artınca yapı uzamaz, yalnızca yükselir.
///   - İki rampa şeridi vardır: A şeridi x = rampX (koridor ekseni), B şeridi x = rampX - laneSpacing. Rampalar sırayla A, B, A diye zikzak yapar.
///   - Çift numaralı rampa (A): rampZ'den rampZ+rampLength'e KUZEYE (+Z) çıkar. Tek numaralı rampa (B): rampZ+rampLength'ten rampZ'ye GÜNEYE çıkar.
///   - Her rampa kendi üstündeki döşemede açılan boşluktan (rampa şeridi + voidMargin, z rampZ..rampZ+rampLength) üst kata çıkar.
///     Boşluğun kenarlarında korkuluk vardır; rampanın çıkış ucu açıktır.
///   - Rampa çıkışında deckLength (3 m) düz platform (Deck) vardır; sonrasında araç laneSpacing / 2 yarıçaplı U dönüşüyle öbür şeride geçer
///     (kuzey ucunda z = rampZ+rampLength+deckLength .. +6, güney ucunda z = rampZ-deckLength .. -6). U dönüşü döşemenin üstünde serbest alandır.
///   - Üst kat döşemesinin altı, alt katın tavanlı salonudur (net yükseklik floorHeight - 0,3).
///   - Korkuluklar yalnızca üst katın engelidir (yükseklikleri floorHeight üstünde).
///   - raiseMinZ ve üstündeki slot nesneleri, hedef ve park halindeki arabalar en üst kat yüksekliğine alınır.
/// </summary>
internal static class StackedRampBuilder
{
    public sealed class Params
    {
        public float rampX = 10f, rampZ = 12f, rampLength = 21f, rampHalfWidth = 2f;
        public float laneSpacing = 12f;               // A ve B şeritleri arası (= 2 x U dönüş yarıçapı)
        public float floorHeight = 3f;
        public float transition = 3f;                 // rampanın alt ve üst ucundaki yumuşama uzunluğu
        public float deckHalfWidth = 2.3f, deckLength = 3f;   // rampa çıkışındaki düz platform (Deck)
        public float voidMargin = 0.3f;               // döşeme boşluğunun rampa kenarından payı
        public float slabX0 = -5f, slabX1 = 15f, slabZ0 = 0f, slabZ1 = 60f;
        public float raiseMinZ = 51f;                 // bu z'den ileride kalan slot nesneleri ve park halindeki araçlar üst kattır
        public float[] columnX = new float[0];
        public float columnZ = 49f;
        public Vector2 origin = Vector2.zero;         // yapı çerçevesinin (0,0) noktasının seviye yerel koordinatı (x, z)
        public float yaw = 0f;                        // çerçevenin seviye içindeki yönü (0/90/180/270); çerçevede +Z yapının ilerleme yönüdür
        public int floors = 2;                        // kat sayisi (2-4)
    }

    /// <summary>Prototip ve generator'in ortak olculeri (2 kat, 30 m genislik).</summary>
    public static Params StandardParams(Vector2 origin, float yaw)
    {
        return StandardParams(origin, yaw, 2, 30f);
    }

    /// <summary>Kat sayisi (2-4) ve genislik (20-40 m). Sag kenar koridora sabit (x = 15); genislik sola dogru acilir. Yapi uzunlugu kat sayisindan bagimsiz 60 m'dir.</summary>
    public static Params StandardParams(Vector2 origin, float yaw, int floors, float width)
    {
        int nF = Mathf.Clamp(floors, 2, 4);
        float wd = Mathf.Clamp(Mathf.Round(width / 5f) * 5f, 20f, 40f);   // 5 m izgarasina oturur
        const float zEnd = 60f;
        float x0 = 15f - wd;
        float c = (x0 + 15f) * 0.5f;
        float sp = Mathf.Min(8f, wd * 0.27f);
        return new Params
        {
            rampX = 10f, rampZ = 12f, rampLength = 21f, floorHeight = 3f, laneSpacing = 12f,
            slabX0 = x0, slabX1 = 15f, slabZ0 = 0f, slabZ1 = zEnd,
            raiseMinZ = zEnd - 9f,
            columnX = new[] { c - sp, c, c + sp }, columnZ = zEnd - 11f,
            floors = nF,
            origin = origin, yaw = yaw
        };
    }

    private const float Thickness = 0.3f;
    private const float RailHeight = 0.5f;
    private const float SlabRailHeight = 0.7f;

    /// <summary>j. rampanin şerit ekseni: çift = A (rampX), tek = B (rampX - laneSpacing).</summary>
    private static float LaneX(int j, Params p)
    {
        return (j % 2 == 0) ? p.rampX : p.rampX - p.laneSpacing;
    }

    public static string Apply(Transform root, Params p)
    {
        Transform floor = root.Find("Floor");
        Transform obstacles = root.Find("Obstacles");
        Transform slotGroup = root.Find("ParkingSlot");
        if (floor == null || obstacles == null) return "Floor ya da Obstacles grubu yok";

        Material floorMat = null;
        GameObject floorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Level/Pieces/Floors/Floor_Asphalt_5x5.prefab");
        if (floorPrefab != null)
        {
            Renderer fr = floorPrefab.GetComponentInChildren<Renderer>();
            if (fr != null) floorMat = fr.sharedMaterial;
        }
        Material railMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Level/Level_Concrete.mat");

        float H = p.floorHeight, L = p.rampLength, W = p.rampHalfWidth;
        int nF = Mathf.Clamp(p.floors, 2, 4);
        float turnR = p.laneSpacing * 0.5f;
        float vw = W + p.voidMargin;                  // boşluğun yarı genişliği
        float vz0 = p.rampZ, vz1 = p.rampZ + L;       // boşluğun z aralığı
        float sw = p.slabX1 - p.slabX0;
        float sd = p.slabZ1 - p.slabZ0;

        // --- Ölçü denetimi ---
        if (p.slabZ1 < vz1 + p.deckLength + turnR + 4f) return "doseme cok kisa: kuzey U donusu sigmiyor";
        if (p.rampZ - p.deckLength - turnR < p.slabZ0 + 1.5f) return "doseme cok kisa: guney U donusu sigmiyor";
        if (p.rampX - p.laneSpacing - vw < p.slabX0 - 0.01f || p.rampX + vw > p.slabX1 + 0.01f) return "doseme cok dar: iki rampa seridi sigmiyor";

        // --- Gruplar (varsa temizle) ---
        Transform slabs = Fresh(root, "Slabs");
        Transform slabRails = Fresh(obstacles, "Slab_Rails");
        for (int j = 0; j < 4; j++) { DestroyChild(floor, "Ramp_" + j); DestroyChild(obstacles, "Ramp_" + j + "_Rails"); }
        for (int i = obstacles.childCount - 1; i >= 0; i--)
            if (obstacles.GetChild(i).name.StartsWith("Column_")) Object.DestroyImmediate(obstacles.GetChild(i).gameObject);
        // Yapi cercevesi: cerceve noktasi (x, y, z) -> seviye yerel = o + q * (x, y, z).
        Quaternion q = Quaternion.Euler(0f, p.yaw, 0f);
        Vector3 o = new Vector3(p.origin.x, 0f, p.origin.y);
        slabs.localPosition = o; slabs.localRotation = q;
        slabRails.localPosition = o; slabRails.localRotation = q;

        // --- Rampalar: kat j -> j+1. Rampa j, j. katin dosemesinden baslar (grup y = j * kat yuksekligi). Cift = A seridi kuzeye, tek = B seridi guneye. ---
        List<float> zs = ProfileStations(L, p.transition);
        for (int j = 0; j < nF - 1; j++)
        {
            bool north = (j % 2 == 0);
            float lx = LaneX(j, p);
            float startZ = north ? vz0 : vz1;
            Transform ramp = Fresh(floor, "Ramp_" + j);
            Transform rampRails = Fresh(obstacles, "Ramp_" + j + "_Rails");
            Vector3 gp = o + q * new Vector3(lx, j * H, startZ);
            Quaternion gr = q * Quaternion.Euler(0f, north ? 0f : 180f, 0f);
            ramp.localPosition = gp; ramp.localRotation = gr;
            rampRails.localPosition = gp; rampRails.localRotation = gr;

            for (int i = 0; i < zs.Count - 1; i++)
            {
                Vector2 a = new Vector2(zs[i], Height(zs[i], L, H, p.transition));
                Vector2 b = new Vector2(zs[i + 1], Height(zs[i + 1], L, H, p.transition));
                float dz = b.x - a.x, dy = b.y - a.y;
                float len = Mathf.Sqrt(dz * dz + dy * dy);
                float ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
                float rad = ang * Mathf.Deg2Rad;
                Vector3 n = new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad));
                Vector3 mid = new Vector3(0f, (a.y + b.y) * 0.5f, (a.x + b.x) * 0.5f);
                Quaternion rot = Quaternion.Euler(-ang, 0f, 0f);

                Box(ramp, "Ramp_Seg" + i, mid - n * (Thickness * 0.5f), rot, new Vector3(W * 2f, Thickness, len), floorMat);

                // Rampanin alti dolu: arac altina giremesin.
                float low = Mathf.Min(a.y, b.y) - Thickness - 0.01f;
                if (low > 0.05f) Box(ramp, "Ramp_Support" + i, new Vector3(0f, low * 0.5f, (a.x + b.x) * 0.5f), Quaternion.identity, new Vector3(W * 2f, low, dz), floorMat);

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 pos = mid + n * (RailHeight * 0.5f) + Vector3.right * side * (W + 0.15f);
                    Box(rampRails, "Rail_Ramp_" + i + (side < 0 ? "L" : "R"), pos, rot, new Vector3(0.3f, RailHeight, len), railMat);

                    // Korkulugun alti dolu: alt kattaki arac rampanin altina yandan giremesin.
                    float baseH = Mathf.Min(a.y, b.y);
                    if (baseH > 0.05f)
                        Box(rampRails, "Rail_Base_" + i + (side < 0 ? "L" : "R"), new Vector3(side * (W + 0.15f), baseH * 0.5f, (a.x + b.x) * 0.5f), Quaternion.identity, new Vector3(0.3f, baseH, dz), railMat);
                }
            }

            // --- Platform (dolu blok): ust yuzeyi (j + 1). kat yuksekligindedir. Kat yuksekligi buradan okunur. ---
            Box(ramp, "Deck", new Vector3(0f, H * 0.5f, L + p.deckLength * 0.5f), Quaternion.identity, new Vector3(p.deckHalfWidth * 2f, H, p.deckLength), floorMat);
        }

        // --- Kat dosemeleri ve korkuluklari: hepsi ayni boyda. k. dosemenin boslugu (k-1). rampanin ustundedir. ---
        for (int k = 1; k < nF; k++)
        {
            int j = k - 1;
            bool north = (j % 2 == 0);
            float vx = LaneX(j, p);
            float yTop = k * H;
            string sfx = "F" + k;

            // Doseme: bosluk disinda dort parca
            Slab(slabs, "Slab_" + sfx + "_S", p.slabX0, p.slabX1, p.slabZ0, vz0, yTop, floorMat);
            Slab(slabs, "Slab_" + sfx + "_N", p.slabX0, p.slabX1, vz1, p.slabZ1, yTop, floorMat);
            Slab(slabs, "Slab_" + sfx + "_W", p.slabX0, vx - vw, vz0, vz1, yTop, floorMat);
            Slab(slabs, "Slab_" + sfx + "_E", vx + vw, p.slabX1, vz0, vz1, yTop, floorMat);

            float ry = yTop + SlabRailHeight * 0.5f;
            float cx = (p.slabX0 + p.slabX1) * 0.5f, cz = (p.slabZ0 + p.slabZ1) * 0.5f;

            // Dis korkuluklar (dort kenar)
            Box(slabRails, "Rail_South_" + sfx, new Vector3(cx, ry, p.slabZ0 + 0.15f), Quaternion.identity, new Vector3(sw, SlabRailHeight, 0.3f), railMat);
            Box(slabRails, "Rail_North_" + sfx, new Vector3(cx, ry, p.slabZ1 - 0.15f), Quaternion.identity, new Vector3(sw, SlabRailHeight, 0.3f), railMat);
            Box(slabRails, "Rail_West_" + sfx, new Vector3(p.slabX0 + 0.15f, ry, cz), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, sd), railMat);
            Box(slabRails, "Rail_East_" + sfx, new Vector3(p.slabX1 - 0.15f, ry, cz), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, sd), railMat);

            // Bosluk korkuluklari: iki uzun kenar + rampanin cikis ucunun karsisindaki kapali uc
            float vzMid = (vz0 + vz1) * 0.5f, vLen = vz1 - vz0;
            if ((vx - vw) - p.slabX0 >= 1.2f)   // sol kenar dis korkuluga cok yakinsa ayrica gerekmez
                Box(slabRails, "Rail_Void_L_" + sfx, new Vector3(vx - vw - 0.15f, ry, vzMid), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, vLen), railMat);
            Box(slabRails, "Rail_Void_R_" + sfx, new Vector3(vx + vw + 0.15f, ry, vzMid), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, vLen), railMat);
            float endZ = north ? vz0 - 0.15f : vz1 + 0.15f;   // A rampasi kuzeye cikar: guney uc kapali. B guneye cikar: kuzey uc kapali.
            Box(slabRails, "Rail_Void_End_" + sfx, new Vector3(vx, ry, endZ), Quaternion.identity, new Vector3(vw * 2f + 0.6f, SlabRailHeight, 0.3f), railMat);

            // --- Kolonlar: kat k dosemesini tasir (k-1. katin engeli) ---
            for (int i = 0; i < p.columnX.Length; i++)
                Box(obstacles, "Column_" + (k == 1 ? "" : k + "_") + i, o + q * new Vector3(p.columnX[i], (k - 1) * H + (H - Thickness) * 0.5f, p.columnZ), q, new Vector3(0.7f, H - Thickness, 0.7f), railMat);
        }

        // --- Hedef kat (en ust): slot nesneleri, hedef ve park halindeki arabalar yukari alinir ---
        float topH = (nF - 1) * H;
        int raised = 0;
        if (slotGroup != null)
        {
            for (int i = 0; i < slotGroup.childCount; i++)
            {
                Transform c = slotGroup.GetChild(i);
                Vector3 lp = root.InverseTransformPoint(c.position);
                if (OnUpperFloor(lp, o, q, p)) { c.position = root.TransformPoint(new Vector3(lp.x, topH, lp.z)); raised++; }
            }
        }
        for (int i = 0; i < obstacles.childCount; i++)
        {
            Transform c = obstacles.GetChild(i);
            if (!c.name.StartsWith("ParkedSpot_")) continue;
            Vector3 lp = root.InverseTransformPoint(c.position);
            if (OnUpperFloor(lp, o, q, p)) { c.position = root.TransformPoint(new Vector3(lp.x, lp.y + topH, lp.z)); raised++; }
        }
        // Kamera: arac alt kattayken ust katlar gizlensin (yalnizca Renderer'lar; collider'lar yerinde).
        if (root.GetComponent<UpperFloorOcclusion>() == null) root.gameObject.AddComponent<UpperFloorOcclusion>();
        return "rampa " + L.ToString("0.#") + " m, " + nF + " kat, kat yuksekligi " + H.ToString("0.#") + " m, doseme " + sw.ToString("0.#") + "x" + sd.ToString("0.#") + " m (zikzak, " + (nF - 1) + " rampa), yukseltilen nesne " + raised;
    }

    /// <summary>Seviye yerel bir nokta üst kat döşemesinin planında mı (çerçeve koordinatında raiseMinZ..slabZ1, slabX0..slabX1)? Yapının dışındaki nesneler yükselmez.</summary>
    private static bool OnUpperFloor(Vector3 levelLocal, Vector3 origin, Quaternion q, Params p)
    {
        Vector3 f = Quaternion.Inverse(q) * (levelLocal - origin);
        return f.z >= p.raiseMinZ && f.z <= p.slabZ1 && f.x >= p.slabX0 && f.x <= p.slabX1;
    }

    /// <summary>Rampa profili: ilk ve son 'transition' metrede eğim 0'dan (ya da 0'a) doğrusal değişir, ortada sabittir.</summary>
    private static float Height(float z, float L, float H, float t)
    {
        float s = H / (L - t);
        if (z <= t) return s * z * z / (2f * t);
        if (z >= L - t) { float u = L - z; return H - s * u * u / (2f * t); }
        return s * t * 0.5f + s * (z - t);
    }

    private static List<float> ProfileStations(float L, float t)
    {
        var l = new List<float> { 0f, t * 0.5f, t };
        for (float z = t + 3f; z < L - t - 0.01f; z += 3f) l.Add(z);
        l.Add(L - t);
        l.Add(L - t * 0.5f);
        l.Add(L);
        return l;
    }

    private static void DestroyChild(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
    }

    private static Transform Fresh(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    /// <summary>Dosemenin bir parcasi: x0..x1, z0..z1 dikdortgeni, ust yuzeyi yTop - 0,01. Genisligi ya da boyu ihmal edilebilirse uretilmez.</summary>
    private static void Slab(Transform parent, string name, float x0, float x1, float z0, float z1, float yTop, Material mat)
    {
        if (x1 - x0 < 0.05f || z1 - z0 < 0.05f) return;
        Box(parent, name, new Vector3((x0 + x1) * 0.5f, yTop - 0.01f - Thickness * 0.5f, (z0 + z1) * 0.5f), Quaternion.identity, new Vector3(x1 - x0, Thickness, z1 - z0), mat);
    }

    private static GameObject Box(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = size;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        if (mr != null && mat != null) mr.sharedMaterial = mat;
        return go;
    }
}
#endif
