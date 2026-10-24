#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// E4 (üst üste binen katlar): düz rampa + zemin katın üstünde 'Slabs' döşemesi üretir.
///
/// Neden ayrı sınıf: RampBuilder 12 m'lik, 1,2 m yükselen rampa içindir ve eski seviyelerin sonuçları ona bağlıdır. Burada kat yüksekliği 3 m,
/// rampa uzun ve parametrelidir. Adlandırma LevelLayoutChecker'ın çok katlı moduyla uyumludur:
///   Floor/Ramp_0 (Ramp_Seg0.., Ramp_Support.., Deck), Obstacles/Ramp_0_Rails, Slabs (grup işareti), Obstacles/Slab_Rails, Obstacles/Column_N.
///
/// Yerleşim (seviye yerel metre, +Z yukarı):
///   - Rampa (rampX, rampZ) noktasından +Z'ye çıkar, rampLength uzunluğunda, floorHeight kadar yükselir. Eğim uçlarda yumuşar, ortada sabit (varsayılan ~9,5°).
///   - Rampanın bitişinde Deck (dolu blok) başlar; Deck'in üst yüzeyi floorHeight'tadır. Kat yüksekliğinin kendisi buradan okunur.
///   - Üst kat döşemesi (Slabs/Slab_Upper) rampanın bittiği z'den slabZ1'e, slabX0..slabX1 arasında zemin katın tam üstündedir.
///     Döşemenin altı, zemin katın tavanlı salonudur (net yükseklik floorHeight - 0,3).
///   - Döşeme kenarlarında korkuluk vardır (rampa ağzı hariç). Korkuluklar yalnızca üst katın engelidir (yükseklikleri floorHeight üstünde).
///   - raiseMinZ ve üstündeki slot nesneleri, hedef ve park halindeki arabalar floorHeight kadar yukarı alınır.
/// </summary>
internal static class StackedRampBuilder
{
    public sealed class Params
    {
        public float rampX = 10f, rampZ = 9f, rampLength = 21f, rampHalfWidth = 2f;
        public float floorHeight = 3f;
        public float transition = 3f;                 // rampanın alt ve üst ucundaki yumuşama uzunluğu
        public float deckHalfWidth = 5f, deckLength = 8f;
        public float slabX0 = -15f, slabX1 = 15f, slabZ1 = 55f;
        public float raiseMinZ = 46f;                 // bu z'den ileride kalan slot nesneleri ve park halindeki araçlar üst kattır
        public float[] columnX = new float[0];
        public float columnZ = 44f;
        public Vector2 origin = Vector2.zero;         // yapı çerçevesinin (0,0) noktasının seviye yerel koordinatı (x, z)
        public float yaw = 0f;                        // çerçevenin seviye içindeki yönü (0/90/180/270); çerçevede +Z yapının ilerleme yönüdür
    }

    /// <summary>Prototip ve generator'ın ortak ölçüleri. origin ve yaw seviyedeki yerleşimi verir.</summary>
    public static Params StandardParams(Vector2 origin, float yaw)
    {
        return new Params
        {
            rampX = 10f, rampZ = 9f, rampLength = 21f, floorHeight = 3f,
            slabX0 = -15f, slabX1 = 15f, slabZ1 = 55f,
            raiseMinZ = 46f,
            columnX = new[] { -8f, 0f, 8f }, columnZ = 44f,
            origin = origin, yaw = yaw
        };
    }

    private const float Thickness = 0.3f;
    private const float RailHeight = 0.5f;
    private const float SlabRailHeight = 0.7f;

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
        float slabZ0 = p.rampZ + L;
        if (p.slabZ1 - slabZ0 < p.deckLength + 4f) return "üst kat döşemesi çok kısa";

        // --- Gruplar (varsa temizle) ---
        Transform slabs = Fresh(root, "Slabs");
        Transform ramp = Fresh(floor, "Ramp_0");
        Transform rampRails = Fresh(obstacles, "Ramp_0_Rails");
        Transform slabRails = Fresh(obstacles, "Slab_Rails");
        for (int i = obstacles.childCount - 1; i >= 0; i--)
            if (obstacles.GetChild(i).name.StartsWith("Column_")) Object.DestroyImmediate(obstacles.GetChild(i).gameObject);
        // Yapı çerçevesi: çerçeve noktası (x, y, z) -> seviye yerel = o + q * (x, y, z). Gruplar çerçevenin kökünde durur, içerikleri çerçeve koordinatındadır.
        Quaternion q = Quaternion.Euler(0f, p.yaw, 0f);
        Vector3 o = new Vector3(p.origin.x, 0f, p.origin.y);
        slabs.localPosition = o; slabs.localRotation = q;
        slabRails.localPosition = o; slabRails.localRotation = q;
        ramp.localPosition = o + q * new Vector3(p.rampX, 0f, p.rampZ); ramp.localRotation = q;
        rampRails.localPosition = o + q * new Vector3(p.rampX, 0f, p.rampZ); rampRails.localRotation = q;

        // --- Rampa parçaları ---
        List<float> zs = ProfileStations(L, p.transition);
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

            // Rampanın altı dolu: araç altına giremesin.
            float low = Mathf.Min(a.y, b.y) - Thickness - 0.01f;
            if (low > 0.05f) Box(ramp, "Ramp_Support" + i, new Vector3(0f, low * 0.5f, (a.x + b.x) * 0.5f), Quaternion.identity, new Vector3(W * 2f, low, dz), floorMat);

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = mid + n * (RailHeight * 0.5f) + Vector3.right * side * (W + 0.15f);
                Box(rampRails, "Rail_Ramp_" + i + (side < 0 ? "L" : "R"), pos, rot, new Vector3(0.3f, RailHeight, len), railMat);

                // Korkuluğun altı yere kadar dolu: alt kattaki araç rampanın altına yandan giremesin (checker için de gerçek engel).
                float baseH = Mathf.Min(a.y, b.y);
                if (baseH > 0.05f)
                    Box(rampRails, "Rail_Base_" + i + (side < 0 ? "L" : "R"), new Vector3(side * (W + 0.15f), baseH * 0.5f, (a.x + b.x) * 0.5f), Quaternion.identity, new Vector3(0.3f, baseH, dz), railMat);

            }
        }

        // --- Platform (dolu blok) ---
        Box(ramp, "Deck", new Vector3(0f, H * 0.5f, L + p.deckLength * 0.5f), Quaternion.identity, new Vector3(p.deckHalfWidth * 2f, H, p.deckLength), floorMat);

        // --- Üst kat döşemesi: zemin katın tam üstünde (üst yüzey Deck'in 1 cm altında, üst üste z-fight olmasın) ---
        float sw = p.slabX1 - p.slabX0, sd = p.slabZ1 - slabZ0;
        Box(slabs, "Slab_Upper", new Vector3((p.slabX0 + p.slabX1) * 0.5f, H - 0.01f - Thickness * 0.5f, (slabZ0 + p.slabZ1) * 0.5f), Quaternion.identity, new Vector3(sw, Thickness, sd), floorMat);

        // --- Üst kat korkulukları (rampa ağzı hariç) ---
        float ry = H + SlabRailHeight * 0.5f;
        float leftEnd = p.rampX - W;     // rampanın sol kenarı
        float rightStart = p.rampX + W;  // rampanın sağ kenarı
        Box(slabRails, "Rail_South_L", new Vector3((p.slabX0 + leftEnd) * 0.5f, ry, slabZ0 + 0.15f), Quaternion.identity, new Vector3(leftEnd - p.slabX0, SlabRailHeight, 0.3f), railMat);
        Box(slabRails, "Rail_South_R", new Vector3((rightStart + p.slabX1) * 0.5f, ry, slabZ0 + 0.15f), Quaternion.identity, new Vector3(p.slabX1 - rightStart, SlabRailHeight, 0.3f), railMat);
        Box(slabRails, "Rail_West", new Vector3(p.slabX0 + 0.15f, ry, (slabZ0 + p.slabZ1) * 0.5f), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, sd), railMat);
        Box(slabRails, "Rail_East", new Vector3(p.slabX1 - 0.15f, ry, (slabZ0 + p.slabZ1) * 0.5f), Quaternion.identity, new Vector3(0.3f, SlabRailHeight, sd), railMat);
        Box(slabRails, "Rail_North", new Vector3((p.slabX0 + p.slabX1) * 0.5f, ry, p.slabZ1 - 0.15f), Quaternion.identity, new Vector3(sw, SlabRailHeight, 0.3f), railMat);

        // --- Zemin kat salonundaki kolonlar (döşemeyi taşır; yalnızca zemin katın engeli) ---
        for (int i = 0; i < p.columnX.Length; i++)
            Box(obstacles, "Column_" + i, o + q * new Vector3(p.columnX[i], (H - Thickness) * 0.5f, p.columnZ), q, new Vector3(0.7f, H - Thickness, 0.7f), railMat);

        // --- Üst kattaki slot nesneleri, hedef ve park halindeki arabalar yukarı alınır ---
        int raised = 0;
        if (slotGroup != null)
        {
            for (int i = 0; i < slotGroup.childCount; i++)
            {
                Transform c = slotGroup.GetChild(i);
                Vector3 lp = root.InverseTransformPoint(c.position);
                if (OnUpperFloor(lp, o, q, p)) { c.position = root.TransformPoint(new Vector3(lp.x, H, lp.z)); raised++; }
            }
        }
        for (int i = 0; i < obstacles.childCount; i++)
        {
            Transform c = obstacles.GetChild(i);
            if (!c.name.StartsWith("ParkedSpot_")) continue;
            Vector3 lp = root.InverseTransformPoint(c.position);
            if (OnUpperFloor(lp, o, q, p)) { c.position = root.TransformPoint(new Vector3(lp.x, lp.y + H, lp.z)); raised++; }
        }
        // Kamera: araç alt kattayken üst kat gizlensin (yalnızca Renderer'lar; collider'lar yerinde).
        if (root.GetComponent<UpperFloorOcclusion>() == null) root.gameObject.AddComponent<UpperFloorOcclusion>();
        return "rampa " + L.ToString("0.#") + " m, kat " + H.ToString("0.#") + " m, döşeme " + sw.ToString("0.#") + "x" + sd.ToString("0.#") + " m, yükseltilen nesne " + raised;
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

    private static Transform Fresh(Transform parent, string name)
    {
        Transform old = parent.Find(name);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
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
