#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// E3: spec'teki 'ramp x z [yaw] [h=1.2]' satırlarından rampa + platform geometrisi üretir (ClassOneEnvBuilder.BuildPrefab çağırır).
///
/// Yerel çerçeve (rampa başlangıcı = (0,0), rampa +Z yönüne çıkar; yaw ile döner):
///   - Rampa: x -2..2, z 0..12 (7 parça). Eğim: 1.5°, 4.5°, 7.5°, 9.4° (ana), 6°, 3°, 1.7° (h=1.2'de; h küçüldükçe eğimler orantılı azalır).
///   - Platform: x -5..5, z 12..20, yükseklik h (dolu blok).
///   - Rampa ve platform 'Floor' grubunun altındadır: LevelLayoutChecker zemin altındaki collider'ları engel saymaz.
///   - Rampa korkulukları ve platform kenar duvarları 'Obstacles' altındadır: düz (2D) kontrol platforma yalnızca rampadan girilebildiğini görür.
///   - Platform üzerine düşen park hedefi, slot çizgileri ve park halindeki arabalar h kadar yukarı alınır (slot nesnesinin merkezi platformda olmalı).
/// Rampa + platform alanı seviye alanının (area) içinde kalmalıdır; taşarsa hata verilir.
/// </summary>
internal static class RampBuilder
{
    public const float RampHalfWidth = 2f;
    public const float RampLength = 12f;
    public const float DeckHalfWidth = 5f;
    public const float DeckLength = 8f;
    private const float Thickness = 0.3f;
    private const float RailHeight = 0.5f;
    private const float DeckRailHeight = 0.7f;

    // Rampa profili (yerel z, y) h = RampItem.DefaultHeight için.
    private static readonly Vector2[] BaseProfile =
    {
        new Vector2(0f, 0f), new Vector2(1.5f, 0.039f), new Vector2(3f, 0.157f), new Vector2(4.5f, 0.354f),
        new Vector2(8f, 0.934f), new Vector2(9.5f, 1.092f), new Vector2(11f, 1.171f), new Vector2(12f, RampItem.DefaultHeight)
    };

public static void Apply(Transform root, Transform floor, Transform obstacles, Transform slotGroup, List<RampItem> ramps, Func<float, float, bool> inArea)
    {
        if (ramps == null || ramps.Count == 0) return;

        Material floorMat = null;
        GameObject floorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Level/Pieces/Floors/Floor_Asphalt_5x5.prefab");
        if (floorPrefab != null)
        {
            Renderer fr = floorPrefab.GetComponentInChildren<Renderer>();
            if (fr != null) floorMat = fr.sharedMaterial;
        }
        Material railMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Level/Level_Concrete.mat");

        // E4: zincir. Bir rampanın platformunun arka kenarından, aynı yönde ve platform yüksekliğinde başka bir rampa başlıyorsa (üst kat) platformun arka korkuluğunda rampa genişliğinde boşluk bırakılır.
        for (int i = 0; i < ramps.Count; i++)
        {
            ramps[i].next = false;
            for (int j = 0; j < ramps.Count; j++)
                if (i != j && IsChild(ramps[i], ramps[j])) ramps[i].next = true;
        }

        for (int i = 0; i < ramps.Count; i++)
        {
            RampItem r = ramps[i];
            CheckArea(r, inArea);
            Build(r, i, floor, obstacles, floorMat, railMat);
            Raise(root, r, obstacles, slotGroup);
        }
    }

/// <summary>E4: c rampası, p rampasının platformunun arka kenarından (aynı yön, p'nin üst yüzey yüksekliğinde) başlıyor mu?</summary>
    public static bool IsChild(RampItem p, RampItem c)
    {
        if (Mathf.Abs(Mathf.DeltaAngle(p.yaw, c.yaw)) > 0.5f) return false;
        Vector2 e = ToWorld(p, 0f, RampLength + DeckLength);
        return Mathf.Abs(e.x - c.x) < 0.1f && Mathf.Abs(e.y - c.z) < 0.1f && Mathf.Abs(c.y0 - p.Top) < 0.01f;
    }


    /// <summary>Dünya (seviye yerel) noktası -> rampanın yerel çerçevesi (x, z).</summary>
    public static Vector2 ToLocal(RampItem r, float wx, float wz)
    {
        float a = r.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        float dx = wx - r.x, dz = wz - r.z;
        return new Vector2(dx * c - dz * s, dx * s + dz * c);
    }

    /// <summary>Rampanın yerel çerçevesi -> seviye yerel (x, z).</summary>
    public static Vector2 ToWorld(RampItem r, float lx, float lz)
    {
        float a = r.yaw * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(r.x + lx * c + lz * s, r.z - lx * s + lz * c);
    }

    private static void CheckArea(RampItem r, Func<float, float, bool> inArea)
    {
        if (inArea == null) return;
        int nz = Mathf.RoundToInt(RampLength + DeckLength);
        for (int iz = 0; iz <= nz; iz++)
        {
            float lz = Mathf.Clamp(iz, 0.01f, RampLength + DeckLength - 0.01f);
            float half = lz < RampLength ? RampHalfWidth : DeckHalfWidth;
            int nx = Mathf.RoundToInt(half * 2f);
            for (int ix = 0; ix <= nx; ix++)
            {
                float lx = Mathf.Clamp(-half + ix, -half + 0.01f, half - 0.01f);
                Vector2 w = ToWorld(r, lx, lz);
                if (!inArea(w.x, w.y))
                    throw new InvalidOperationException("ramp alanın dışına taşıyor: ramp " + r.x + " " + r.z + " yaw=" + r.yaw + " (nokta " + w.x.ToString("0.0") + "," + w.y.ToString("0.0") + ")");
            }
        }
    }

private static void Build(RampItem r, int index, Transform floor, Transform obstacles, Material floorMat, Material railMat)
    {
        Transform g = new GameObject("Ramp_" + index).transform;
        g.SetParent(floor, false);
        g.localPosition = new Vector3(r.x, 0f, r.z);
        g.localRotation = Quaternion.Euler(0f, r.yaw, 0f);

        Transform rails = new GameObject("Ramp_" + index + "_Rails").transform;
        rails.SetParent(obstacles, false);
        rails.localPosition = new Vector3(r.x, 0f, r.z);
        rails.localRotation = Quaternion.Euler(0f, r.yaw, 0f);

        float k = r.h / RampItem.DefaultHeight;
        float y0 = r.y0;      // E4: üst kat rampasının alt ucu yüksekliği
        float top = r.Top;    // platformun üst yüzeyi

        // --- Rampa parçaları ---
        for (int i = 0; i < BaseProfile.Length - 1; i++)
        {
            Vector2 a = new Vector2(BaseProfile[i].x, BaseProfile[i].y * k + y0), b = new Vector2(BaseProfile[i + 1].x, BaseProfile[i + 1].y * k + y0);
            float dz = b.x - a.x, dy = b.y - a.y;
            float len = Mathf.Sqrt(dz * dz + dy * dy);
            float ang = Mathf.Atan2(dy, dz) * Mathf.Rad2Deg;
            float rad = ang * Mathf.Deg2Rad;
            Vector3 n = new Vector3(0f, Mathf.Cos(rad), -Mathf.Sin(rad));
            Vector3 mid = new Vector3(0f, (a.y + b.y) * 0.5f, (a.x + b.x) * 0.5f);
            Quaternion rot = Quaternion.Euler(-ang, 0f, 0f);

            Box(g, "Ramp_Seg" + i, mid - n * (Thickness * 0.5f), rot, new Vector3(RampHalfWidth * 2f, Thickness, len), floorMat);

            // E4: yüksekte başlayan rampanın altı boş kalmasın (araç 1,65 m; altında 1 m'den fazla boşluk olursa içeri girebilir). Parçanın alt ucunun altına kadar dolu blok.
            if (y0 > 0.01f)
            {
                float low = Mathf.Min(a.y, b.y) - Thickness - 0.01f;
                if (low > 0.05f) Box(g, "Ramp_Support" + i, new Vector3(0f, low * 0.5f, (a.x + b.x) * 0.5f), Quaternion.identity, new Vector3(RampHalfWidth * 2f, low, dz), floorMat);
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pos = mid + n * (RailHeight * 0.5f) + Vector3.right * side * (RampHalfWidth + 0.15f);
                Box(rails, "Rail_Ramp_" + i + (side < 0 ? "L" : "R"), pos, rot, new Vector3(0.3f, RailHeight, len), railMat);
            }
        }

        // --- Platform (dolu blok, zeminden üst yüzeye kadar) ---
        float z0 = RampLength, z1 = RampLength + DeckLength, zMid = (z0 + z1) * 0.5f;
        Box(g, "Deck", new Vector3(0f, top * 0.5f, zMid), Quaternion.identity, new Vector3(DeckHalfWidth * 2f, top, DeckLength), floorMat);

        // --- Platform kenar duvarları ---
        float ry = top + DeckRailHeight * 0.5f;
        float frontW = DeckHalfWidth - RampHalfWidth;
        if (r.next)
        {
            // E4: arkada üst kat rampası başlıyor; korkuluk yalnızca rampa genişliği dışında (rampanın kendi korkulukları boşluğu kapatır)
            Box(rails, "Rail_Deck_BackL", new Vector3(-(RampHalfWidth + frontW * 0.5f), ry, z1 - 0.15f), Quaternion.identity, new Vector3(frontW, DeckRailHeight, 0.3f), railMat);
            Box(rails, "Rail_Deck_BackR", new Vector3(RampHalfWidth + frontW * 0.5f, ry, z1 - 0.15f), Quaternion.identity, new Vector3(frontW, DeckRailHeight, 0.3f), railMat);
        }
        else
        {
            Box(rails, "Rail_Deck_Back", new Vector3(0f, ry, z1 - 0.15f), Quaternion.identity, new Vector3(DeckHalfWidth * 2f, DeckRailHeight, 0.3f), railMat);
        }
        Box(rails, "Rail_Deck_Left", new Vector3(-(DeckHalfWidth - 0.15f), ry, zMid), Quaternion.identity, new Vector3(0.3f, DeckRailHeight, DeckLength), railMat);
        Box(rails, "Rail_Deck_Right", new Vector3(DeckHalfWidth - 0.15f, ry, zMid), Quaternion.identity, new Vector3(0.3f, DeckRailHeight, DeckLength), railMat);
        Box(rails, "Rail_Deck_FrontL", new Vector3(-(RampHalfWidth + frontW * 0.5f), ry, z0 + 0.15f), Quaternion.identity, new Vector3(frontW, DeckRailHeight, 0.3f), railMat);
        Box(rails, "Rail_Deck_FrontR", new Vector3(RampHalfWidth + frontW * 0.5f, ry, z0 + 0.15f), Quaternion.identity, new Vector3(frontW, DeckRailHeight, 0.3f), railMat);
    }

    private static bool InDeck(RampItem r, Vector3 p, float margin)
    {
        Vector2 l = ToLocal(r, p.x, p.z);
        return Mathf.Abs(l.x) <= DeckHalfWidth + margin && l.y >= RampLength - margin && l.y <= RampLength + DeckLength + margin;
    }

    /// <summary>Platforma düşen slot nesnelerini, hedefi ve park halindeki arabaları platform yüksekliğine alır.</summary>
private static void Raise(Transform root, RampItem r, Transform obstacles, Transform slotGroup)
    {
        float top = r.Top;   // E4: üst kat platformunda yükseklik y0 + h
        if (slotGroup != null)
        {
            for (int i = 0; i < slotGroup.childCount; i++)
            {
                Transform c = slotGroup.GetChild(i);
                Vector3 p = root.InverseTransformPoint(c.position);
                if (InDeck(r, p, 0.3f)) c.position = root.TransformPoint(new Vector3(p.x, top, p.z));
            }
        }
        for (int i = 0; i < obstacles.childCount; i++)
        {
            Transform c = obstacles.GetChild(i);
            if (!c.name.StartsWith("ParkedSpot_")) continue;
            Vector3 p = root.InverseTransformPoint(c.position);
            if (InDeck(r, p, 0.3f)) c.position = root.TransformPoint(new Vector3(p.x, p.y + top, p.z));
        }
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
