using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Modüler seviye parçalarını (Yapılacaklar 4.3) üretir: zemin, çizgili park yerleri (dik / çapraz, rahat / dar),
/// kaldırım, çit, tuğla duvar, koni, bariyer ve dar geçit.
///
/// Menü: Parking School > Level > Build Modular Pieces
///
/// Park yeri, geçit ve koridor ölçüleri LevelMetrics asset'inden (Vanto'ya göre) okunur. Ölçüler değişirse menüyü
/// yeniden çalıştırmak yeterlidir: prefab'lar aynı yolda ve aynı GUID ile güncellenir, seviyeler bozulmaz.
/// Malzemeler yalnızca yoksa oluşturulur; elle yapılan renk ayarları yeniden üretimde ezilmez.
/// Çıktı: Assets/Prefabs/Level/Pieces/... ve Assets/Materials/Level/...
///
/// Not: Parça şekilleri (duvar, çit, kaldırım, bariyer) basit kutu geometrisinden üretilir. RetroUrbanKit meshleri
/// kendi doku atlaslarına göre UV'lendiği için başka paketin renk paletiyle kaplanamaz; bu yüzden tuğla duvar için
/// basit bir tuğla dokusu üretilir (Assets/Materials/Level/Tex_Brick.png).
/// </summary>
public static class LevelPieceBuilder
{
    private const string PieceRoot = "Assets/Prefabs/Level/Pieces";
    private const string MeshRoot = PieceRoot + "/Meshes";
    private const string MatRoot = "Assets/Materials/Level";
    private const string MetricsPath = "Assets/ScriptableObjects/LevelMetrics.asset";
    private const string AsphaltTexturePath = "Assets/ThirdParty/Kenney/RoadTextures/PNG/Default/roadTexture_38.png";
    private const string ConeModelPath = "Assets/ThirdParty/Kenney/CarKit/Models/FBX format/cone.fbx";

    /// <summary>Park çizgisi kalınlığı (m).</summary>
    private const float LineWidth = 0.12f;

    /// <summary>Çizgilerin zeminden yüksekliği (m); z-fighting olmasın.</summary>
    private const float LineHeight = 0.02f;

    private const float FloorThickness = 0.2f;

    private sealed class Mats
    {
        public Material asphalt, line, concrete, concreteTop, brick, stone, metal, red, white;
    }

    // ============================================================================================ MENÜ

    [MenuItem("Parking School/Level/Build Modular Pieces")]
    public static void BuildAll()
    {
        var metrics = AssetDatabase.LoadAssetAtPath<LevelMetrics>(MetricsPath);
        if (metrics == null)
        {
            Debug.LogError("LevelPieceBuilder: " + MetricsPath + " bulunamadı.");
            return;
        }

        Mats mats = CreateMaterials();
        var created = new List<string>();

        // --- Zemin
        foreach (float size in new[] { 5f, 10f, 20f })
            created.Add(BuildFloor(mats, size));

        // --- Park yerleri
        foreach (MetricTolerance tol in new[] { MetricTolerance.Comfortable, MetricTolerance.Tight })
        {
            foreach (int count in new[] { 1, 3, 5 })
                created.Add(BuildPerpendicularRow(metrics, mats, count, tol));

            foreach (int count in new[] { 1, 3 })
            {
                created.Add(BuildAngledRow(metrics, mats, count, tol, false));
                created.Add(BuildAngledRow(metrics, mats, count, tol, true));
            }
        }

        // --- Paralel park yerleri
        foreach (MetricTolerance tol in new[] { MetricTolerance.Comfortable, MetricTolerance.Tight })
            foreach (int count in new[] { 1, 3 })
                created.Add(BuildParallelRow(metrics, mats, count, tol));

        
// --- Kaldırım
        created.Add(BuildCurb(mats, "Curb_Straight_5m", 5f, 0.6f, 0.15f));
        created.Add(BuildCurb(mats, "Sidewalk_Slab_5x2", 5f, 2f, 0.15f));

        // --- Çit
        created.Add(BuildFence(mats, "Fence_Metal_5m", 5f));

        // --- Duvar
        GameObject wall25 = null;
        created.Add(BuildWall(mats, "Wall_Brick_5m", 5f, out _));
        created.Add(BuildWall(mats, "Wall_Brick_2_5m", 2.5f, out wall25));
        created.Add(BuildPillar(mats));

        // --- Bariyer
        created.Add(BuildBarrier(mats, "Barrier_Striped_2m", 2f));
        created.Add(BuildBarrier(mats, "Barrier_Striped_3m", 3f));

        // --- Koni
        created.Add(BuildCone());

        // --- Dar geçit (2.5 m'lik duvar parçalarından)
        created.Add(BuildPassage(metrics, MetricTolerance.Comfortable, wall25));
        created.Add(BuildPassage(metrics, MetricTolerance.Tight, wall25));

        BlobShadowBuilder.Apply(); // 4.5: yeniden uretilen prefab'lara sahte golge ekle

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("LevelPieceBuilder: " + created.Count + " parça üretildi:\n" + string.Join("\n", created));
    }

    // ============================================================================================ MALZEMELER

    private static Mats CreateMaterials()
    {
        EnsureFolder(MatRoot);
        var asphaltTex = AssetDatabase.LoadAssetAtPath<Texture2D>(AsphaltTexturePath);
        Texture2D brickTex = EnsureBrickTexture();

        return new Mats
        {
            // RoadTextures/roadTexture_38: düz koyu asfalt karosu. Hafif ısıtılarak nötr griye yaklaştırıldı.
            asphalt = GetMaterial("Level_Asphalt", new Color(1f, 0.88f, 0.86f), 0f, asphaltTex),
            line = GetMaterial("Level_ParkingLine", new Color(0.96f, 0.96f, 0.96f), 0f, null),
            concrete = GetMaterial("Level_Concrete", new Color(0.62f, 0.63f, 0.66f), 0.05f, null),
            concreteTop = GetMaterial("Level_ConcreteTop", new Color(0.80f, 0.80f, 0.83f), 0.05f, null),
            brick = GetMaterial("Level_Brick", Color.white, 0.05f, brickTex),
            stone = GetMaterial("Level_Stone", new Color(0.82f, 0.78f, 0.70f), 0.05f, null),
            metal = GetMaterial("Level_Metal", new Color(0.24f, 0.26f, 0.30f), 0.35f, null, 0.3f),
            red = GetMaterial("Level_Red", new Color(0.88f, 0.20f, 0.16f), 0.1f, null),
            white = GetMaterial("Level_White", new Color(0.96f, 0.96f, 0.96f), 0.1f, null)
        };
    }

    private static Material GetMaterial(string name, Color color, float smoothness, Texture2D map, float metallic = 0f)
    {
        string path = MatRoot + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        mat.SetColor("_BaseColor", color);
        if (map != null) mat.SetTexture("_BaseMap", map);
        mat.SetFloat("_Smoothness", smoothness);
        mat.SetFloat("_Metallic", metallic);
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    /// <summary>Basit, tekrarlanabilir bir tuğla dokusu üretir (128x128, 4 sıra, yarım tuğla kaydırmalı).</summary>
    private static Texture2D EnsureBrickTexture()
    {
        string path = MatRoot + "/Tex_Brick.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        const int size = 128;
        const int rows = 4;
        const int mortar = 3;
        int rowH = size / rows;
        int brickW = size / 2;

        var rng = new System.Random(1234);
        var variation = new float[rows, 2];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < 2; c++)
                variation[r, c] = ((float)rng.NextDouble() - 0.5f) * 0.14f;

        var mortarColor = new Color(0.83f, 0.79f, 0.73f);
        var brickColor = new Color(0.72f, 0.30f, 0.22f);
        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            int row = y / rowH;
            int offset = (row % 2 == 1) ? brickW / 2 : 0;
            for (int x = 0; x < size; x++)
            {
                int xx = (x + offset) % size;
                int idx = xx / brickW;
                int lx = xx % brickW;
                int ly = y % rowH;

                Color col;
                if (lx < mortar || ly < mortar)
                {
                    col = mortarColor;
                }
                else
                {
                    float v = variation[row, idx] + ((float)rng.NextDouble() - 0.5f) * 0.03f;
                    col = new Color(brickColor.r + v, brickColor.g + v * 0.6f, brickColor.b + v * 0.5f);
                }
                col.a = 1f;
                pixels[y * size + x] = col;
            }
        }

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        tex.Apply();

        string full = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
        File.WriteAllBytes(full, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ============================================================================================ MESH ÜRETİCİ

    private sealed class MeshBuilder
    {
        private readonly List<Vector3> verts = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<List<int>> subs = new List<List<int>>();
        private readonly Material[] palette;

        /// <param name="palette">Alt mesh sırasına göre malzemeler. Kullanılmayan malzemeler çıktıdan atılır.</param>
        public MeshBuilder(Material[] palette)
        {
            this.palette = palette;
            for (int i = 0; i < palette.Length; i++) subs.Add(new List<int>());
        }

        private void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 normal,
            Vector2 u0, Vector2 u1, Vector2 u2, Vector2 u3, int sub)
        {
            int i = verts.Count;
            verts.Add(p0); verts.Add(p1); verts.Add(p2); verts.Add(p3);
            for (int k = 0; k < 4; k++) normals.Add(normal);
            uvs.Add(u0); uvs.Add(u1); uvs.Add(u2); uvs.Add(u3);

            List<int> t = subs[sub];
            bool flip = Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), normal) < 0f;
            if (!flip)
            {
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
                t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }
            else
            {
                t.Add(i); t.Add(i + 2); t.Add(i + 1);
                t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
        }

        /// <summary>Eksen hizalı kutu (alt yüz yok). UV'ler dünya ölçüsüne göre, tile metrede bir tekrar.</summary>
        public void Box(Vector3 center, Vector3 size, int sideSub, int topSub, float tile)
        {
            Vector3 h = size * 0.5f;
            float x0 = center.x - h.x, x1 = center.x + h.x;
            float y0 = center.y - h.y, y1 = center.y + h.y;
            float z0 = center.z - h.z, z1 = center.z + h.z;

            // +Z
            Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1), Vector3.forward,
                UV(x0, y0, tile), UV(x0, y1, tile), UV(x1, y1, tile), UV(x1, y0, tile), sideSub);
            // -Z
            Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0), Vector3.back,
                UV(x1, y0, tile), UV(x1, y1, tile), UV(x0, y1, tile), UV(x0, y0, tile), sideSub);
            // +X
            Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0), Vector3.right,
                UV(z1, y0, tile), UV(z1, y1, tile), UV(z0, y1, tile), UV(z0, y0, tile), sideSub);
            // -X
            Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1), Vector3.left,
                UV(z0, y0, tile), UV(z0, y1, tile), UV(z1, y1, tile), UV(z1, y0, tile), sideSub);
            // +Y (üst)
            Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up,
                UV(x0, z0, tile), UV(x0, z1, tile), UV(x1, z1, tile), UV(x1, z0, tile), topSub);
        }

        /// <summary>
        /// Zemine yatık, yukarı bakan dikdörtgen. length: yön boyunca, width: yöne dik. yaw: Y ekseni etrafında derece
        /// (0 = +Z yönü, 90 = +X yönü).
        /// </summary>
        public void FlatRect(Vector3 center, float length, float width, float yawDegrees, int sub)
        {
            float yaw = yawDegrees * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
            Vector3 right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 a = center - dir * (length * 0.5f) - right * (width * 0.5f);
            Quad(a, a + dir * length, a + dir * length + right * width, a + right * width, Vector3.up,
                new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), sub);
        }

        public Mesh Build(string name, out Material[] used)
        {
            var usedMats = new List<Material>();
            var usedIdx = new List<List<int>>();
            for (int i = 0; i < subs.Count; i++)
            {
                if (subs[i].Count == 0) continue;
                usedMats.Add(palette[i]);
                usedIdx.Add(subs[i]);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = usedIdx.Count;
            for (int i = 0; i < usedIdx.Count; i++) mesh.SetTriangles(usedIdx[i], i);
            mesh.RecalculateBounds();
            used = usedMats.ToArray();
            return mesh;
        }

        private static Vector2 UV(float a, float b, float tile)
        {
            return new Vector2(a / tile, b / tile);
        }
    }

    // ============================================================================================ ORTAK YARDIMCILAR

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static Mesh SaveMesh(Mesh mesh)
    {
        EnsureFolder(MeshRoot);
        string path = MeshRoot + "/" + mesh.name + ".asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject CreatePieceObject(string name, MeshBuilder builder, bool castShadows)
    {
        Mesh mesh = builder.Build(name, out Material[] used);
        mesh = SaveMesh(mesh);

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = used;
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return go;
    }

    private static GameObject SavePrefab(GameObject go, string folderName, LevelPieceType type,
        Vector3 footprint, Vector3 footprintCenter, bool usesMetrics, MetricTolerance tolerance)
    {
        go.AddComponent<LevelPiece>().Configure(type, footprint, footprintCenter, usesMetrics, tolerance);

        string folder = PieceRoot + "/" + folderName;
        EnsureFolder(folder);
        string path = folder + "/" + go.name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static BoxCollider AddBox(GameObject go, Vector3 center, Vector3 size)
    {
        var box = go.AddComponent<BoxCollider>();
        box.center = center;
        box.size = size;
        return box;
    }

    private static string Report(string folder, GameObject prefab)
    {
        return folder + "/" + prefab.name;
    }

    // ============================================================================================ ZEMİN

    private static string BuildFloor(Mats mats, float size)
    {
        string name = "Floor_Asphalt_" + size.ToString("0") + "x" + size.ToString("0");
        var mb = new MeshBuilder(new[] { mats.asphalt });
        mb.Box(new Vector3(0f, -FloorThickness * 0.5f, 0f), new Vector3(size, FloorThickness, size), 0, 0, 5f);

        GameObject go = CreatePieceObject(name, mb, false);
        AddBox(go, new Vector3(0f, -FloorThickness * 0.5f, 0f), new Vector3(size, FloorThickness, size));
        GameObject prefab = SavePrefab(go, "Floors", LevelPieceType.Floor,
            new Vector3(size, 0f, size), Vector3.zero, false, MetricTolerance.Comfortable);
        return Report("Floors", prefab);
    }

    // ============================================================================================ PARK YERLERİ

    /// <summary>
    /// Dik park yeri sırası. Pivot: sıranın ortası (slot merkezi hizası). +Z park yönü, arka çizgi +Z tarafında.
    /// Slot_1..N boş nesneleri her slotun merkezidir; ParkingTarget buraya yerleştirilir.
    /// </summary>
    private static string BuildPerpendicularRow(LevelMetrics metrics, Mats mats, int count, MetricTolerance tol)
    {
        float w = metrics.PerpendicularSlotWidth(tol);
        float L = metrics.PerpendicularSlotDepth(tol);
        string name = "Slot_Perp_x" + count + "_" + tol;

        var mb = new MeshBuilder(new[] { mats.line });
        for (int j = 0; j <= count; j++)
        {
            float x = (j - count * 0.5f) * w;
            mb.FlatRect(new Vector3(x, LineHeight, 0f), L + LineWidth, LineWidth, 0f, 0);
        }
        mb.FlatRect(new Vector3(0f, LineHeight, L * 0.5f), count * w + LineWidth, LineWidth, 90f, 0);

        GameObject go = CreatePieceObject(name, mb, false);
        for (int i = 0; i < count; i++)
        {
            var anchor = new GameObject("Slot_" + (i + 1)).transform;
            anchor.SetParent(go.transform, false);
            anchor.localPosition = new Vector3((i - (count - 1) * 0.5f) * w, 0f, 0f);
        }

        GameObject prefab = SavePrefab(go, "Slots", LevelPieceType.ParkingSlot,
            new Vector3(count * w + LineWidth, 0.1f, L + LineWidth), new Vector3(0f, 0.05f, 0f), true, tol);
        return Report("Slots", prefab);
    }

    /// <summary>
    /// Çapraz park yeri sırası. Pivot: koridor kenarının ortası (Z = 0 koridor kenarı), slotlar +Z tarafında.
    /// Bölme çizgileri birbirine paraleldir; hepsi koridor kenarından başlar ve aynı derinlikte (AngledSlotDepth) biter.
    /// Her slot dikdörtgenin (ParkingTarget ile aynı boyut) tüm kenarlarını kapsar. Arka çizgi yoktur, arkaya duvar/kaldırım konur.
    /// leanLeft: slotlar sola yatık (aynalı). Slot_1..N boş nesneleri slot merkezidir ve araç park yönüne bakar.
    /// </summary>
    private static string BuildAngledRow(LevelMetrics metrics, Mats mats, int count, MetricTolerance tol, bool leanLeft)
    {
        float angle = metrics.AngledSlotAngle;
        float theta = 90f - angle;
        float thetaRad = theta * Mathf.Deg2Rad;
        float w = metrics.PerpendicularSlotWidth(tol);
        float L = metrics.PerpendicularSlotDepth(tol);
        float D = metrics.AngledSlotDepth(tol);
        float spacing = metrics.AngledSlotSpacing(tol);
        float stagger = w * Mathf.Tan(thetaRad);
        float len = L + stagger;
        float s = leanLeft ? -1f : 1f;

        string name = "Slot_Angled" + angle.ToString("0") + "_x" + count + "_" + tol + (leanLeft ? "_L" : "_R");
        var mb = new MeshBuilder(new[] { mats.line });

        float firstSlotX = -(count - 1) * 0.5f * spacing;
        float baseX = firstSlotX + w * 0.5f * Mathf.Cos(thetaRad) - L * 0.5f * Mathf.Sin(thetaRad) - spacing;
        Vector3 dir = new Vector3(Mathf.Sin(thetaRad), 0f, Mathf.Cos(thetaRad));

        float minX = float.MaxValue, maxX = float.MinValue;
        for (int j = 0; j <= count; j++)
        {
            Vector3 start = new Vector3(baseX + j * spacing, 0f, 0f);
            Vector3 end = start + dir * len;
            Vector3 center = (start + end) * 0.5f;
            mb.FlatRect(new Vector3(s * center.x, LineHeight, center.z), len, LineWidth, s * theta, 0);
            minX = Mathf.Min(minX, s * start.x, s * end.x);
            maxX = Mathf.Max(maxX, s * start.x, s * end.x);
        }

        GameObject go = CreatePieceObject(name, mb, false);
        for (int i = 0; i < count; i++)
        {
            var anchor = new GameObject("Slot_" + (i + 1)).transform;
            anchor.SetParent(go.transform, false);
            anchor.localPosition = new Vector3(s * (firstSlotX + i * spacing), 0f, D * 0.5f);
            anchor.localRotation = Quaternion.Euler(0f, s * theta, 0f);
        }

        GameObject prefab = SavePrefab(go, "Slots", LevelPieceType.ParkingSlot,
            new Vector3(maxX - minX, 0.1f, D), new Vector3((minX + maxX) * 0.5f, 0.05f, D * 0.5f), true, tol);
        return Report("Slots", prefab);
    }

    /// <summary>
    /// Paralel park yeri sırası. Pivot: koridor kenarının ortası (Z = 0 koridor kenarı), slotlar +Z tarafında, sıra X boyunca uzanır.
    /// Slot_1..N boş nesneleri slot merkezidir ve araç sıra boyunca +X'e bakar (yaw 90). Arka çizgi +Z tarafındadır.
    /// Slot boyutu: uzunluk = ParallelSlotLength (X), genişlik = ParallelSlotWidth (Z).
    /// </summary>
    private static string BuildParallelRow(LevelMetrics metrics, Mats mats, int count, MetricTolerance tol)
    {
        float len = metrics.ParallelSlotLength(tol);
        float wid = metrics.ParallelSlotWidth(tol);
        string name = "Slot_Parallel_x" + count + "_" + tol;

        var mb = new MeshBuilder(new[] { mats.line });
        for (int j = 0; j <= count; j++)
        {
            float x = (j - count * 0.5f) * len;
            mb.FlatRect(new Vector3(x, LineHeight, wid * 0.5f), wid + LineWidth, LineWidth, 0f, 0);
        }
        mb.FlatRect(new Vector3(0f, LineHeight, wid), count * len + LineWidth, LineWidth, 90f, 0);

        GameObject go = CreatePieceObject(name, mb, false);
        for (int i = 0; i < count; i++)
        {
            var anchor = new GameObject("Slot_" + (i + 1)).transform;
            anchor.SetParent(go.transform, false);
            anchor.localPosition = new Vector3((i - (count - 1) * 0.5f) * len, 0f, wid * 0.5f);
            anchor.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        GameObject prefab = SavePrefab(go, "Slots", LevelPieceType.ParkingSlot,
            new Vector3(count * len + LineWidth, 0.1f, wid + LineWidth), new Vector3(0f, 0.05f, wid * 0.5f), true, tol);
        return Report("Slots", prefab);
    }


    // ============================================================================================ KALDIRIM

    private static string BuildCurb(Mats mats, string name, float length, float width, float height)
    {
        var mb = new MeshBuilder(new[] { mats.concrete, mats.concreteTop });
        mb.Box(new Vector3(0f, height * 0.5f, 0f), new Vector3(length, height, width), 0, 1, 1f);

        GameObject go = CreatePieceObject(name, mb, true);
        AddBox(go, new Vector3(0f, height * 0.5f, 0f), new Vector3(length, height, width));
        if (name.StartsWith("Curb_")) AddCurbWall(go, length, width);
        GameObject prefab = SavePrefab(go, "Curbs", LevelPieceType.Curb,
            new Vector3(length, height, width), new Vector3(0f, height * 0.5f, 0f), false, MetricTolerance.Comfortable);
        return Report("Curbs", prefab);
    }

    // Kaldırıma çıkılmasını engelleyen görünmez duvar: yüksek, sürtünmesiz collider + çarpınca beliren saydam duvar.
    // Değerler Curb_Straight_5m prefab'ındaki elle ayarlanmış hâlle aynıdır (WallGlow ölçüsü ve rengi dahil).
    private const float CurbWallHeight = 1f;
    private const string CurbSlideMaterialPath = PieceRoot + "/Curbs/CurbWall_Slide.asset";
    private const string CurbGlowMaterialPath = PieceRoot + "/Curbs/CurbWall_Glow.mat";

    private static void AddCurbWall(GameObject go, float length, float width)
    {
        var box = go.GetComponent<BoxCollider>();
        box.center = new Vector3(0f, CurbWallHeight * 0.5f, 0f);
        box.size = new Vector3(length, CurbWallHeight, width);
        box.sharedMaterial = EnsureCurbSlideMaterial();

        GameObject glowGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        glowGo.name = "WallGlow";
        Object.DestroyImmediate(glowGo.GetComponent<Collider>());
        glowGo.transform.SetParent(go.transform, false);
        glowGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        glowGo.transform.localScale = new Vector3(length, 2.5f, 0.15f);

        var glow = glowGo.GetComponent<MeshRenderer>();
        glow.sharedMaterial = EnsureCurbGlowMaterial();
        glow.shadowCastingMode = ShadowCastingMode.Off;
        glow.receiveShadows = false;
        glow.enabled = false;

        var feedback = go.AddComponent<CurbWallFeedback>();
        var so = new SerializedObject(feedback);
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("color").colorValue = new Color(0.557f, 0.557f, 0.557f, 1f);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static PhysicsMaterial EnsureCurbSlideMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(CurbSlideMaterialPath);
        if (mat != null) return mat;
        mat = new PhysicsMaterial("CurbWall_Slide")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        AssetDatabase.CreateAsset(mat, CurbSlideMaterialPath);
        return mat;
    }

    private static Material EnsureCurbGlowMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(CurbGlowMaterialPath);
        if (mat != null) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "CurbWall_Glow" };
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", 5f);
        mat.SetFloat("_DstBlend", 10f);
        mat.SetFloat("_SrcBlendAlpha", 1f);
        mat.SetFloat("_DstBlendAlpha", 10f);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_Cull", 2f);
        mat.SetColor("_BaseColor", new Color(0.25f, 0.85f, 1f, 0.45f));
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetShaderPassEnabled("ShadowCaster", false);
        mat.renderQueue = 3000;
        AssetDatabase.CreateAsset(mat, CurbGlowMaterialPath);
        return mat;
    }

    // ============================================================================================ ÇİT

    /// <summary>Metal çit: direkler, iki yatay çubuk ve dikey parmaklıklar. Tek mesh, tek collider.</summary>
    private static string BuildFence(Mats mats, string name, float length)
    {
        const float height = 1.1f;
        var mb = new MeshBuilder(new[] { mats.metal });

        int segments = Mathf.Max(1, Mathf.RoundToInt(length / 2.5f));
        for (int i = 0; i <= segments; i++)
        {
            float x = -length * 0.5f + i * length / segments;
            mb.Box(new Vector3(x, height * 0.5f, 0f), new Vector3(0.1f, height, 0.1f), 0, 0, 1f);
        }

        mb.Box(new Vector3(0f, 1.0f, 0f), new Vector3(length, 0.06f, 0.06f), 0, 0, 1f);
        mb.Box(new Vector3(0f, 0.18f, 0f), new Vector3(length, 0.05f, 0.05f), 0, 0, 1f);

        int bars = Mathf.FloorToInt(length / 0.16f);
        for (int b = 0; b < bars; b++)
        {
            float x = -length * 0.5f + (b + 0.5f) * length / bars;
            mb.Box(new Vector3(x, 0.58f, 0f), new Vector3(0.03f, 0.88f, 0.03f), 0, 0, 1f);
        }

        GameObject go = CreatePieceObject(name, mb, true);
        AddBox(go, new Vector3(0f, height * 0.5f, 0f), new Vector3(length, height, 0.12f));
        // Çite çarpmak ceza sayılmaz; menü yeniden çalışınca bileşen kaybolmasın.
        go.AddComponent<IgnoreCollisionPenalty>();
        GameObject prefab = SavePrefab(go, "Fences", LevelPieceType.Fence,
            new Vector3(length, height, 0.12f), new Vector3(0f, height * 0.5f, 0f), false, MetricTolerance.Comfortable);
        return Report("Fences", prefab);
    }

    // ============================================================================================ DUVAR

    /// <summary>Tuğla duvar: tuğla gövde ve taş başlık. Uzun eksen X.</summary>
    private static string BuildWall(Mats mats, string name, float length, out GameObject prefabOut)
    {
        const float bodyHeight = 0.9f;
        const float bodyThick = 0.45f;
        const float capHeight = 0.12f;
        const float capThick = 0.6f;

        var mb = new MeshBuilder(new[] { mats.brick, mats.stone });
        mb.Box(new Vector3(0f, bodyHeight * 0.5f, 0f), new Vector3(length, bodyHeight, bodyThick), 0, 0, 0.6f);
        mb.Box(new Vector3(0f, bodyHeight + capHeight * 0.5f, 0f), new Vector3(length + 0.1f, capHeight, capThick), 1, 1, 1f);

        float total = bodyHeight + capHeight;
        GameObject go = CreatePieceObject(name, mb, true);
        AddBox(go, new Vector3(0f, total * 0.5f, 0f), new Vector3(length + 0.1f, total, capThick));
        GameObject prefab = SavePrefab(go, "Walls", LevelPieceType.Wall,
            new Vector3(length + 0.1f, total, capThick), new Vector3(0f, total * 0.5f, 0f), false, MetricTolerance.Comfortable);
        prefabOut = prefab;
        return Report("Walls", prefab);
    }

    private static string BuildPillar(Mats mats)
    {
        const float bodyHeight = 1.1f;
        const float capHeight = 0.14f;

        var mb = new MeshBuilder(new[] { mats.brick, mats.stone });
        mb.Box(new Vector3(0f, bodyHeight * 0.5f, 0f), new Vector3(0.6f, bodyHeight, 0.6f), 0, 0, 0.6f);
        mb.Box(new Vector3(0f, bodyHeight + capHeight * 0.5f, 0f), new Vector3(0.76f, capHeight, 0.76f), 1, 1, 1f);

        float total = bodyHeight + capHeight;
        GameObject go = CreatePieceObject("Wall_Pillar", mb, true);
        AddBox(go, new Vector3(0f, total * 0.5f, 0f), new Vector3(0.76f, total, 0.76f));
        GameObject prefab = SavePrefab(go, "Walls", LevelPieceType.Wall,
            new Vector3(0.76f, total, 0.76f), new Vector3(0f, total * 0.5f, 0f), false, MetricTolerance.Comfortable);
        return Report("Walls", prefab);
    }

    // ============================================================================================ BARİYER

    /// <summary>Kırmızı-beyaz şeritli bariyer: iki ayak ve şeritli tahta.</summary>
    private static string BuildBarrier(Mats mats, string name, float length)
    {
        const float plankY = 0.72f;
        const float plankH = 0.28f;
        const float plankThick = 0.1f;
        const float postH = 0.9f;

        var mb = new MeshBuilder(new[] { mats.red, mats.white, mats.metal });

        int segments = Mathf.Max(2, Mathf.RoundToInt(length / 0.3f));
        if (segments % 2 == 1) segments++;
        float segLen = length / segments;
        for (int i = 0; i < segments; i++)
        {
            float x = -length * 0.5f + (i + 0.5f) * segLen;
            int sub = (i % 2 == 0) ? 0 : 1;
            mb.Box(new Vector3(x, plankY, 0f), new Vector3(segLen, plankH, plankThick), sub, sub, 1f);
        }

        float postX = length * 0.5f - 0.2f;
        for (int side = -1; side <= 1; side += 2)
        {
            mb.Box(new Vector3(side * postX, postH * 0.5f, 0f), new Vector3(0.1f, postH, 0.1f), 2, 2, 1f);
            mb.Box(new Vector3(side * postX, 0.03f, 0f), new Vector3(0.1f, 0.06f, 0.5f), 2, 2, 1f);
        }

        GameObject go = CreatePieceObject(name, mb, true);
        AddBox(go, new Vector3(0f, plankY, 0f), new Vector3(length, plankH, plankThick));
        for (int side = -1; side <= 1; side += 2)
            AddBox(go, new Vector3(side * postX, postH * 0.5f, 0f), new Vector3(0.1f, postH, 0.1f));

        GameObject prefab = SavePrefab(go, "Barriers", LevelPieceType.Barrier,
            new Vector3(length, postH, 0.5f), new Vector3(0f, postH * 0.5f, 0f), false, MetricTolerance.Comfortable);
        return Report("Barriers", prefab);
    }

    // ============================================================================================ KONİ

    /// <summary>
    /// Koni: CarKit cone modeli, dinamik Rigidbody (araç çarpınca devrilir). Çarpma sayılır (IgnoreCollisionPenalty yok).
    /// </summary>
    private static string BuildCone()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ConeModelPath);
        if (model == null)
        {
            Debug.LogError("LevelPieceBuilder: koni modeli bulunamadı: " + ConeModelPath);
            return "Cones/(model yok)";
        }

        var root = new GameObject("Cone");
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        visual.name = "Model";

        AddBox(root, new Vector3(0f, 0.3f, 0f), new Vector3(0.4f, 0.6f, 0.4f));
        var body = root.AddComponent<Rigidbody>();
        body.mass = 1.5f;
        body.linearDamping = 0.2f;
        body.angularDamping = 0.5f;
        body.interpolation = RigidbodyInterpolation.None;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;

        GameObject prefab = SavePrefab(root, "Cones", LevelPieceType.Cone,
            new Vector3(0.48f, 0.6f, 0.48f), new Vector3(0f, 0.3f, 0f), false, MetricTolerance.Comfortable);
        return Report("Cones", prefab);
    }

    // ============================================================================================ DAR GEÇİT

    /// <summary>
    /// İki tuğla duvarın arasında LevelMetrics.PassageWidth kadar boşluk bırakılan geçit. Pivot: aralığın ortası,
    /// araç Z ekseni boyunca geçer. Duvar parçaları Wall_Brick_2_5m prefab örnekleridir.
    /// </summary>
    private static string BuildPassage(LevelMetrics metrics, MetricTolerance tol, GameObject wallPrefab)
    {
        const float wallThick = 0.6f;
        const float wallLen = 2.6f;
        const float wallHeight = 1.02f;

        float gap = metrics.PassageWidth(tol);
        var root = new GameObject("Passage_" + tol);
        for (int side = -1; side <= 1; side += 2)
        {
            var wall = (GameObject)PrefabUtility.InstantiatePrefab(wallPrefab, root.transform);
            wall.name = side < 0 ? "Wall_Left" : "Wall_Right";
            wall.transform.localPosition = new Vector3(side * (gap * 0.5f + wallThick * 0.5f), 0f, 0f);
            wall.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        }

        GameObject prefab = SavePrefab(root, "Passages", LevelPieceType.Passage,
            new Vector3(gap + 2f * wallThick, wallHeight, wallLen), new Vector3(0f, wallHeight * 0.5f, 0f), true, tol);
        return Report("Passages", prefab);
    }
}
