#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sınıf 1 seviye üretici, 2. sürüm (Yapılacaklar 10.1 / 10.2). ClassOneLevelBuilder sabit 30x25 arenada çalışır;
/// bu üretici arenanın şeklini, park sırasının konumunu ve yönünü, çapraz park yerlerini ve okul binasının yerini
/// seviyeden seviyeye değiştirebilir (Yapılacaklar 10: ÇEVRE TASARIMI KURALLARI).
///
/// Taban: LevelBase prefab'ının kopyası (LevelRoot, doğma noktası, park hedefi korunur). Zemin, kaldırım, çit ve dekor
/// baştan kurulur. Koordinatlar seviye yerel metre, yaw derece (araç +Z'ye bakar, kuş bakışında +Z yukarı).
///
/// Komutlar:
///   level N spawn=x,z,yaw minGears=k
///   area x0 z0 x1 z1                  5 m ızgaraya oturan asfalt dikdörtgeni (birleşimi arena olur)
///   walk N|E|S|W kenarKoordinat a b [school]
///                                     dış kenarda kaldırım (+ çit +2 m ötede); school: ortasına okul binası
///   slot perp|angL|angR|par adet x z yaw target=i [empty=i,j]
///                                     park yeri sırası (x z: perp için sıra merkezi, çapraz için koridor kenarının ortası)
///                                     target = hedef yer (1..adet), diğer yerlere park halindeki araç gelir (empty hariç)
///                                     reverse (isteğe bağlı) = zorunlu geri girişli park: hedefin yön kuralı ReverseOnly olur, araç burnu slotun dışına bakarak park etmeli.
///                                     Yalnızca dik slotlarda (perp) anlamlıdır ve slotun önünde dönüş/geri manevra alanı olmalıdır (yan cep ya da açık saha; uç koridor değil).
///   wallh z x0 x1 | wallv x z0 z1     tuğla duvar hattı (uç çite değmiyorsa sütun)
///   coneh z x0 x1 [adım] | conev x z0 z1 [adım]
///   cone x z | car x z [yaw] | pillar x z | barrier2/barrier3/barrier_construction x z yaw
///   barrier_moving x z yaw [closed=2 open=2 move=0.8 offset=0]
///                                     hareketli bariyer (süreler sn; offset = döngü başlangıç kayması)
///   car_moving x z yaw length [speed=3] [delay=2] [delaymax=N seed=N | waits=a;b;c]   (delaymax/waits: düzensiz bekleme)
///                                     düz çizgide gidip gelen hareketli araba (x z = çizginin başı, yaw = gidiş yönü, length m)
///   car_moving_circle x z radius [speed=3] [dir=cw|ccw] [mode=stopgo move=N stop=N | mode=surge min=N max=N period=N]
///                                     daire üzerinde dönen hareketli araba (x z = daire merkezi, radius m)

///   decor slab|curb x z yaw          kaldırım plakası / bordür parçası (5 m, walk ile aynı prefab)
///   laneline x0 z0 x1 z1 [adım]     kesik şerit çizgisi (yatay ya da dikey hat, adım varsayılan 4 m)
///   decor tür x z [yaw]               school gate crosswalk tree_oak tree tree_simple tree_small bush bush_large bush_small
///                                     light_modern light_square flag_red flag_green bench dumpster planter container_red container_blue container_green
///                                     sign_noparking sign_stop sign_street sign_warning
/// '#' ile başlayan satırlar yorumdur.
/// </summary>
public static class ClassOneEnvBuilder
{
    private const string LevelsFolder = "Assets/Prefabs/Level/Levels";
    private const string DataFolder = "Assets/ScriptableObjects/Levels";
    private const string BasePrefab = "Assets/Prefabs/Level/LevelBase.prefab";
    private const string PiecesRoot = "Assets/Prefabs/Level/Pieces";
    private const string DecorRoot = "Assets/Prefabs/Level/Decor";
    private const float Cell = 5f;

    private sealed class Rect { public float x0, z0, x1, z1; }
    private sealed class Walk { public char dir; public float coord, a, b; public bool school; }
    private sealed class SlotSpec
    {
        public string kind; public int count; public float x, z, yaw; public int target = 1;
        public bool reverse;   // true: hedef ParkingDirectionRule.ReverseOnly (araç geri geri girmek zorunda)
        public readonly HashSet<int> empty = new HashSet<int>();
    }
    private sealed class Item
    {
        public string kind; public float x, z, yaw, sx = 1f;
        // Yalnızca barrier_moving: -1 = prefab varsayılanı
        public float closed = -1f, open = -1f, move = -1f, offset;
        // Yalnızca hareketli araba: 0 = yok, 1 = çizgi, 2 = daire. movSize: çizgi uzunluğu ya da daire yarıçapı (m)
        public int movType; public float movSize, movSpeed = 3f, movDelay = 2f; public bool movCw = true; public float movDelayMax = -1f; public int movSeed = 1; public float[] movWaits; public int movMode; public float movP1 = -1f, movP2 = -1f, movP3 = -1f; public float movStartDelay;
    }

    // Seviye temasi: 0 cim (varsayilan, dokunulmaz), 1 asfalt, 2 kum, 3 kar. Zemin icin tema materyali uretilir ve atanir.
private static void ApplyGroundTheme(Transform ground, int theme)
    {
        if (ground == null) return;
        Renderer r = ground.GetComponentInChildren<Renderer>();
        if (r == null) return;

        const string grassPath = "Assets/Materials/Level/Level_Grass.mat";
        Material grass = AssetDatabase.LoadAssetAtPath<Material>(grassPath);

        // Tema 0 (cim): zemini her uretimde acikca cim materyaline geri al (onceki temadan kalan renk kalmasin).
        if (theme <= 0 || theme > 3)
        {
            if (grass != null) r.sharedMaterial = grass;
            return;
        }

        Color c;
        switch (theme)
        {
            case 1: c = new Color(0.24f, 0.25f, 0.27f); break;
            case 2: c = new Color(0.84f, 0.72f, 0.48f); break;
            default: c = new Color(0.90f, 0.94f, 0.98f); break;
        }
        const string dir = "Assets/Materials/LevelThemes";
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Materials", "LevelThemes");
        string path = dir + "/Ground_Theme" + theme + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(grass != null ? grass : r.sharedMaterial);
            AssetDatabase.CreateAsset(m, path);
        }
        // Materyal onceden varsa da doku ve renk her seferinde zorlanir (eski renk onbellekte kalmasin).
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
        r.sharedMaterial = m;
    }

/// <summary>
    /// Kaldırım teması (C4): Curb_Straight ve Sidewalk_Slab örneklerindeki Level_Concrete (yan) ve Level_ConcreteTop (üst)
    /// materyallerini tema materyalleriyle değiştirir. Tema 0 (çim) dokunulmaz, eski gri beton kalır.
    /// Materyaller Assets/Materials/LevelThemes altında üretilir; renk her üretimde yeniden yazılır (eski renk kalmasın).
    /// 1 asfalt: açık beton. 2 kum: kumtaşı. 3 kar: soğuk gri-mavi yan, buzlu açık üst.
    /// </summary>
    private static void ApplyCurbTheme(GameObject piece, int theme)
    {
        if (piece == null || theme < 1 || theme > 3) return;
        Color side, top;
        switch (theme)
        {
            case 1: side = new Color(0.74f, 0.74f, 0.76f); top = new Color(0.86f, 0.86f, 0.88f); break;
            case 2: side = new Color(0.66f, 0.46f, 0.30f); top = new Color(0.80f, 0.62f, 0.42f); break;
            default: side = new Color(0.38f, 0.43f, 0.52f); top = new Color(0.68f, 0.75f, 0.86f); break;
        }
        Material sideMat = ThemeCurbMaterial(theme, "Side", "Assets/Materials/Level/Level_Concrete.mat", side);
        Material topMat = ThemeCurbMaterial(theme, "Top", "Assets/Materials/Level/Level_ConcreteTop.mat", top);
        if (sideMat == null || topMat == null) return;
        foreach (Renderer r in piece.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                if (mats[i].name == "Level_Concrete") mats[i] = sideMat;
                else if (mats[i].name == "Level_ConcreteTop") mats[i] = topMat;
            }
            r.sharedMaterials = mats;
        }
    }

    private static Material ThemeCurbMaterial(int theme, string part, string sourcePath, Color c)
    {
        const string dir = "Assets/Materials/LevelThemes";
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Materials", "LevelThemes");
        string path = dir + "/Curb_Theme" + theme + "_" + part + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Material src = AssetDatabase.LoadAssetAtPath<Material>(sourcePath);
            if (src == null) return null;
            m = new Material(src);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
        return m;
    }


    
/// <summary>D0: 'mechanic &lt;tür&gt; x z [yaw] [anahtar=değer ...]' satırı. Türe özgü parametreler args içinde tutulur.</summary>
    private sealed class MechItem
    {
        public string kind; public float x, z, yaw;
        public readonly Dictionary<string, string> args = new Dictionary<string, string>();
    }

    private sealed class Spec
    {
        public int levelNo, minGears, theme;
        public float spawnX, spawnZ, spawnYaw;
        public readonly List<Rect> areas = new List<Rect>();
        public readonly List<Walk> walks = new List<Walk>();
        public readonly List<SlotSpec> slots = new List<SlotSpec>();
        public readonly List<Item> items = new List<Item>();
        public readonly List<Item> decor = new List<Item>();
        public readonly List<MechItem> mechanics = new List<MechItem>();
        public readonly List<RampItem> ramps = new List<RampItem>();
        public bool hasStacked;                       // E4: üst üste binen çok katlı otopark
        public float stackedX, stackedZ, stackedYaw;
        public int stackedFloors; public float stackedWidth;   // 0 = varsayilan (2 kat, 30 m)  // yapı çerçevesinin başlangıcı ve yönü
    }

    private struct Edge { public char dir; public float coord, mid; }

    // ------------------------------------------------------------------ GİRİŞ NOKTALARI

    /// <summary>Metin tanımındaki tüm seviyeleri üretir. register: LevelData ve katalog güncellenir. Rapor döndürür.</summary>
    public static string Build(string specText, bool register, int onlyLevel = -1)
    {
        var report = new StringBuilder();
        foreach (Spec spec in Parse(specText))
        {
            if (onlyLevel >= 0 && spec.levelNo != onlyLevel) continue;
            string path = BuildPrefab(spec);
            if (register) Register(spec, path);
            report.AppendLine(System.IO.Path.GetFileNameWithoutExtension(path) + ": üretildi");
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return report.ToString();
    }

    private static string PathFor(int levelNo)
    {
        return LevelsFolder + "/Level_1_" + levelNo.ToString("00") + ".prefab";
    }

    // ------------------------------------------------------------------ AYRIŞTIRMA

    private static float F(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    private static List<Spec> Parse(string text)
    {
        var list = new List<Spec>();
        Spec cur = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#")) continue;
            string[] t = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);

            if (t[0] == "level")
            {
                cur = new Spec { levelNo = int.Parse(t[1], CultureInfo.InvariantCulture) };
                for (int i = 2; i < t.Length; i++)
                {
                    string[] kv = t[i].Split('=');
                    if (kv.Length != 2) continue;
                    if (kv[0] == "minGears") cur.minGears = int.Parse(kv[1], CultureInfo.InvariantCulture);
                    else if (kv[0] == "spawn")
                    {
                        string[] s = kv[1].Split(',');
                        cur.spawnX = F(s[0]); cur.spawnZ = F(s[1]); cur.spawnYaw = s.Length > 2 ? F(s[2]) : 0f;
                    }
                }
                list.Add(cur);
                continue;
            }
            if (cur == null) throw new InvalidOperationException("'level' satırından önce öğe: " + line);

            switch (t[0])
            {
                case "theme": cur.theme = int.Parse(t[1], CultureInfo.InvariantCulture); break;
                case "area":
                    cur.areas.Add(new Rect { x0 = F(t[1]), z0 = F(t[2]), x1 = F(t[3]), z1 = F(t[4]) });
                    break;
                case "walk":
                {
                    float a = F(t[3]), b = F(t[4]);
                    if (a > b) { float tmp = a; a = b; b = tmp; }
                    cur.walks.Add(new Walk { dir = t[1][0], coord = F(t[2]), a = a, b = b, school = t.Length > 5 && t[5] == "school" });
                    break;
                }
                case "slot":
                {
                    var s = new SlotSpec { kind = t[1], count = int.Parse(t[2], CultureInfo.InvariantCulture), x = F(t[3]), z = F(t[4]), yaw = F(t[5]) };
                    for (int i = 6; i < t.Length; i++)
                    {
                        string[] kv = t[i].Split('=');
                        if (kv[0] == "target") s.target = int.Parse(kv[1], CultureInfo.InvariantCulture);
                        else if (kv[0] == "reverse") s.reverse = true;
                        else if (kv[0] == "empty") foreach (string e in kv[1].Split(',')) s.empty.Add(int.Parse(e, CultureInfo.InvariantCulture));
                    }
                    cur.slots.Add(s);
                    break;
                }
                case "wallh": AddWallLine(cur, true, F(t[1]), F(t[2]), F(t[3])); break;
                case "wallv": AddWallLine(cur, false, F(t[1]), F(t[2]), F(t[3])); break;
                case "coneh": AddConeLine(cur, true, F(t[1]), F(t[2]), F(t[3]), t.Length > 4 ? F(t[4]) : 1.5f); break;
                case "conev": AddConeLine(cur, false, F(t[1]), F(t[2]), F(t[3]), t.Length > 4 ? F(t[4]) : 1.5f); break;
                case "laneline":
                    AddLaneLine(cur, F(t[1]), F(t[2]), F(t[3]), F(t[4]), t.Length > 5 ? F(t[5]) : 4f);
                    break;
                case "car_moving":
                case "car_moving_circle":
                {
                    // car_moving x z yaw length [speed=3] [delay=2]
                    // car_moving_circle x z radius [speed=3] [dir=cw|ccw]   (x z = daire merkezi)
                    bool circ = t[0] == "car_moving_circle";
                    if (t.Length < (circ ? 4 : 5)) throw new InvalidOperationException("Eksik parametre: " + line);
                    var mv = new Item { kind = "car", x = F(t[1]), z = F(t[2]), movType = circ ? 2 : 1 };
                    int k = 3;
                    if (!circ) mv.yaw = F(t[k++]);
                    mv.movSize = F(t[k++]);
                    for (; k < t.Length; k++)
                    {
                        string[] mkv = t[k].Split('=');
                        if (mkv.Length != 2) continue;
                        switch (mkv[0])
                        {
                            case "speed": mv.movSpeed = F(mkv[1]); break;
                            case "delay": mv.movDelay = F(mkv[1]); break;
                            case "dir": mv.movCw = mkv[1] != "ccw"; break;
                            case "delaymax": mv.movDelayMax = F(mkv[1]); break;
                            case "seed": mv.movSeed = (int)F(mkv[1]); break;
                            case "startdelay": mv.movStartDelay = F(mkv[1]); break;
                            case "mode": mv.movMode = mkv[1] == "stopgo" ? 1 : (mkv[1] == "surge" ? 2 : 0); break;
                            case "move": case "min": mv.movP1 = F(mkv[1]); break;
                            case "stop": case "max": mv.movP2 = F(mkv[1]); break;
                            case "period": mv.movP3 = F(mkv[1]); break;
                            case "waits":
                            {
                                string[] ws = mkv[1].Split(';');
                                mv.movWaits = new float[ws.Length];
                                for (int wi = 0; wi < ws.Length; wi++) mv.movWaits[wi] = F(ws[wi]);
                                break;
                            }
                        }
                    }
                    cur.items.Add(mv);
                    break;
                }
                case "mechanic":
                {
                    // mechanic <tür> x z [yaw] [anahtar=değer ...]
                    if (t.Length < 4) throw new InvalidOperationException("Eksik parametre: " + line);
                    var mech = new MechItem { kind = t[1], x = F(t[2]), z = F(t[3]) };
                    int mi = 4;
                    if (t.Length > 4 && t[4].IndexOf('=') < 0) { mech.yaw = F(t[4]); mi = 5; }
                    for (; mi < t.Length; mi++)
                    {
                        string[] mkv2 = t[mi].Split('=');
                        if (mkv2.Length == 2) mech.args[mkv2[0]] = mkv2[1];
                    }
                    cur.mechanics.Add(mech);
                    break;
                }
                case "ramp":
                {
                    // ramp x z [yaw] [h=1.2] [y0=0]  (E3/E4: geometriyi RampBuilder üretir; y0 > 0 üst kat rampasıdır)
                    if (t.Length < 3) throw new InvalidOperationException("Eksik parametre: " + line);
                    var ramp = new RampItem { x = F(t[1]), z = F(t[2]) };
                    int ri = 3;
                    if (t.Length > 3 && t[3].IndexOf('=') < 0) { ramp.yaw = F(t[3]); ri = 4; }
                    for (; ri < t.Length; ri++)
                    {
                        string[] rkv = t[ri].Split('=');
                        if (rkv.Length == 2 && rkv[0] == "h") ramp.h = Mathf.Clamp(F(rkv[1]), RampItem.MinHeight, RampItem.MaxHeight);
                        else if (rkv.Length == 2 && rkv[0] == "y0") ramp.y0 = Mathf.Clamp(F(rkv[1]), 0f, RampItem.MaxBase);   // E4: üst kat rampasının alt ucu yüksekliği
                    }
                    float yawMod = ((ramp.yaw % 360f) + 360f) % 360f;
                    if (Mathf.Abs(yawMod % 90f) > 0.01f && Mathf.Abs(yawMod % 90f - 90f) > 0.01f) throw new InvalidOperationException("ramp yaw 0/90/180/270 olmalı: " + line);
                    ramp.yaw = Mathf.Round(yawMod / 90f) * 90f % 360f;
                    cur.ramps.Add(ramp);
                    break;
                }
                case "stacked":
                {
                    // stacked x z yaw  (E4: üst üste binen katlar; çerçeve başlangıcı ve yönü. Geometriyi StackedRampBuilder üretir)
                    if (t.Length < 4) throw new InvalidOperationException("Eksik parametre: " + line);
                    float sy = ((F(t[3]) % 360f) + 360f) % 360f;
                    if (Mathf.Abs(sy % 90f) > 0.01f && Mathf.Abs(sy % 90f - 90f) > 0.01f) throw new InvalidOperationException("stacked yaw 0/90/180/270 olmalı: " + line);
                    cur.hasStacked = true;
                    cur.stackedX = F(t[1]); cur.stackedZ = F(t[2]); cur.stackedYaw = Mathf.Round(sy / 90f) * 90f % 360f;
                    cur.stackedFloors = t.Length > 4 ? Mathf.Clamp(int.Parse(t[4], CultureInfo.InvariantCulture), 2, 4) : 2;
                    cur.stackedWidth = t.Length > 5 ? Mathf.Clamp(F(t[5]), 20f, 40f) : 30f;
                    break;
                }
                case "decor":
                    cur.decor.Add(new Item { kind = t[1], x = F(t[2]), z = F(t[3]), yaw = t.Length > 4 ? F(t[4]) : 0f });
                    break;
                default:
                    var item = new Item { kind = t[0], x = F(t[1]), z = F(t[2]) };
                    for (int i = 3; i < t.Length; i++)
                    {
                        string[] kv = t[i].Split('=');
                        if (kv.Length == 2)
                        {
                            switch (kv[0])
                            {
                                case "closed": item.closed = F(kv[1]); break;
                                case "open": item.open = F(kv[1]); break;
                                case "move": item.move = F(kv[1]); break;
                                case "offset": item.offset = F(kv[1]); break;
                            }
                        }
                        else if (i == 3) item.yaw = F(t[i]);
                    }
                    cur.items.Add(item);
                    break;
            }
        }
        return list;
    }

    private static void AddWall(Spec spec, string kind, bool horizontal, float fixedCoord, float along, float scaleX)
    {
        spec.items.Add(new Item
        {
            kind = kind,
            x = horizontal ? along : fixedCoord,
            z = horizontal ? fixedCoord : along,
            yaw = horizontal ? 0f : 90f,
            sx = scaleX
        });
    }

    private static void AddWallLine(Spec spec, bool horizontal, float fixedCoord, float a, float b)
    {
        if (a > b) { float tmp = a; a = b; b = tmp; }
        float len = b - a;
        if (len < 0.3f) return;

        if (len <= 2.6f) AddWall(spec, "wall25", horizontal, fixedCoord, (a + b) * 0.5f, len / 2.6f);
        else
        {
            int n = Mathf.CeilToInt(len / 5f - 0.001f);
            float seg = len / n;
            for (int i = 0; i < n; i++) AddWall(spec, "wall5", horizontal, fixedCoord, a + seg * (i + 0.5f), seg / 5f * 1.01f);
        }
        // Sütunlar BuildPrefab içinde (uç çite değiyor mu bilgisi orada).
        spec.items.Add(new Item { kind = "pillar?", x = horizontal ? a : fixedCoord, z = horizontal ? fixedCoord : a });
        spec.items.Add(new Item { kind = "pillar?", x = horizontal ? b : fixedCoord, z = horizontal ? fixedCoord : b });
    }

    private static void AddLaneLine(Spec spec, float x0, float z0, float x1, float z1, float step)
    {
        bool horizontal = Mathf.Abs(z0 - z1) < 0.001f;
        bool vertical = Mathf.Abs(x0 - x1) < 0.001f;
        if (horizontal == vertical) throw new InvalidOperationException("laneline yatay (z0=z1) ya da dikey (x0=x1) olmalı: " + x0 + " " + z0 + " " + x1 + " " + z1);
        if (step < 2.5f) throw new InvalidOperationException("laneline adım en az 2.5 m olmalı");
        float a = horizontal ? Mathf.Min(x0, x1) : Mathf.Min(z0, z1);
        float b = horizontal ? Mathf.Max(x0, x1) : Mathf.Max(z0, z1);
        int n = Mathf.FloorToInt((b - a) / step + 0.001f);
        float start = a + ((b - a) - n * step) * 0.5f + step * 0.5f;
        for (int i = 0; i < n; i++)
        {
            float p = start + i * step;
            spec.decor.Add(new Item { kind = "lanedash", x = horizontal ? p : x0, z = horizontal ? z0 : p, yaw = horizontal ? 90f : 0f });
        }
    }

    private static void AddConeLine(Spec spec, bool horizontal, float fixedCoord, float a, float b, float step)
    {
        if (a > b) { float tmp = a; a = b; b = tmp; }
        float len = b - a;
        int n = Mathf.Max(1, Mathf.RoundToInt(len / Mathf.Max(0.5f, step)));
        for (int i = 0; i <= n; i++)
        {
            float p = a + len * i / n;
            spec.items.Add(new Item { kind = "cone", x = horizontal ? p : fixedCoord, z = horizontal ? fixedCoord : p });
        }
    }

    // ------------------------------------------------------------------ PREFAB YOLLARI

    private static string PrefabFor(string kind)
    {
        switch (kind)
        {
            case "cone": return PiecesRoot + "/Cones/Cone.prefab";
            case "car": return "Assets/Prefabs/Level/ParkedCars/ParkedSpot_Random.prefab";
            case "wall5": return PiecesRoot + "/Walls/Wall_Brick_5m.prefab";
            case "wall25": return PiecesRoot + "/Walls/Wall_Brick_2_5m.prefab";
            case "pillar": return PiecesRoot + "/Walls/Wall_Pillar.prefab";
            case "barrier2": return PiecesRoot + "/Barriers/Barrier_Striped_2m.prefab";
            case "barrier3": return PiecesRoot + "/Barriers/Barrier_Striped_3m.prefab";
            case "barrier_construction": return PiecesRoot + "/Barriers/Barrier_Construction.prefab";
            case "barrier_moving": return PiecesRoot + "/Barriers/Barrier_Moving_Striped_3m.prefab";
            default: return null;
        }
    }

    private const string CityKitRoot = "Assets/ThirdParty/Kenney/kenney_city-kit-commercial_2.1";
    private const float CityBuildingScale = 8f;   // Kenney modelleri ~1-2 birim, oyun ölçeğinde 8-17 m genişlik / 7-44 m yükseklik

    /// <summary>"building_skyscraper_a" -> ".../building-skyscraper-a.fbx"</summary>
    private static string CityBuildingPath(string kind)
    {
        return CityKitRoot + "/" + kind.Replace('_', '-') + ".fbx";
    }

    private static string DecorPath(string kind)
    {
        switch (kind)
        {
            case "school": return DecorRoot + "/Buildings/Decor_School.prefab";
            case "tree_oak": return DecorRoot + "/Trees/Decor_Tree_Oak.prefab";
            case "tree": return DecorRoot + "/Trees/Decor_Tree_Default.prefab";
            case "tree_simple": return DecorRoot + "/Trees/Decor_Tree_Simple.prefab";
            case "tree_small": return DecorRoot + "/Trees/Decor_Tree_Small.prefab";
            case "bush": return DecorRoot + "/Bushes/Decor_Bush.prefab";
            case "bush_large": return DecorRoot + "/Bushes/Decor_Bush_Large.prefab";
            case "bush_small": return DecorRoot + "/Bushes/Decor_Bush_Small.prefab";
            case "light_modern": return DecorRoot + "/Lights/Decor_LightPost_Modern.prefab";
            case "light_square": return DecorRoot + "/Lights/Decor_LightPost_Square.prefab";
            case "flag_red": return DecorRoot + "/Flags/Decor_FlagPole_Red.prefab";
            case "flag_green": return DecorRoot + "/Flags/Decor_FlagPole_Green.prefab";
            case "bench": return DecorRoot + "/Props/Decor_Bench.prefab";
            case "dumpster": return DecorRoot + "/Props/Decor_Dumpster.prefab";
            case "planter": return DecorRoot + "/Props/Decor_Planter.prefab";
            case "gate": return DecorRoot + "/Gates/Decor_Gate.prefab";
            case "crosswalk": return DecorRoot + "/Markings/Decor_Crosswalk.prefab";
            case "lanedash": return DecorRoot + "/Markings/Decor_LaneDash.prefab";
            case "slab": return PiecesRoot + "/Curbs/Sidewalk_Slab_5x2.prefab";
            case "curb": return PiecesRoot + "/Curbs/Curb_Straight_5m.prefab";
            case "container_red": return DecorRoot + "/Props/Decor_Container_Red.prefab";
            case "container_blue": return DecorRoot + "/Props/Decor_Container_Blue.prefab";
            case "container_green": return DecorRoot + "/Props/Decor_Container_Green.prefab";
            case "sign_noparking": return DecorRoot + "/Signs/Decor_Sign_NoParking.prefab";
            case "sign_stop": return DecorRoot + "/Signs/Decor_Sign_Stop.prefab";
            case "sign_street": return DecorRoot + "/Signs/Decor_Sign_Street.prefab";
            case "sign_warning": return DecorRoot + "/Signs/Decor_Sign_Warning.prefab";
            default: return null;
        }
    }

/// <summary>
    /// Tema 1-3'te ağaç ve çalı türlerini temaya uygun prefaba çevirir (C3). Tema 0 ve eşlenmeyen türler için null döner (DecorPath kullanılır).
    /// Eşleme builder'da yapıldığı için generator'ın rastgele sayı dizisi ve eski seed'ler değişmez.
    /// 1 asfalt: direk ve tabela. 2 kum: kaya ve kuru ağaç, çalı yerine kaya. 3 kar: karlı çam, çalı yerine kar yığını.
    /// </summary>
    private static string ThemedDecorPath(string kind, int theme)
    {
        switch (theme)
        {
            case 1:
                switch (kind)
                {
                    case "tree_oak": return DecorRoot + "/Lights/Decor_LightPost_Modern.prefab";
                    case "tree": return DecorRoot + "/Lights/Decor_LightPost_Square.prefab";
                    case "tree_simple":
                    case "tree_small": return DecorRoot + "/Signs/Decor_Sign_Street.prefab";
                }
                break;
            case 2:
                switch (kind)
                {
                    case "tree_oak": return DecorRoot + "/Trees/Decor_Tree_Rock.prefab";
                    case "tree": return DecorRoot + "/Trees/Decor_Tree_DryLong.prefab";
                    case "tree_simple":
                    case "tree_small": return DecorRoot + "/Trees/Decor_Tree_DryShort.prefab";
                    case "bush_small": return DecorRoot + "/Bushes/Decor_Bush_Rock_Small.prefab";
                    case "bush": return DecorRoot + "/Bushes/Decor_Bush_Rock.prefab";
                    case "bush_large": return DecorRoot + "/Bushes/Decor_Bush_Rock_Large.prefab";
                }
                break;
            case 3:
                switch (kind)
                {
                    case "tree_oak":
                    case "tree": return DecorRoot + "/Trees/Decor_Tree_SnowTall.prefab";
                    case "tree_simple":
                    case "tree_small": return DecorRoot + "/Trees/Decor_Tree_SnowShort.prefab";
                    case "bush_small": return DecorRoot + "/Bushes/Decor_Bush_Snow_Small.prefab";
                    case "bush": return DecorRoot + "/Bushes/Decor_Bush_Snow.prefab";
                    case "bush_large": return DecorRoot + "/Bushes/Decor_Bush_Snow_Large.prefab";
                }
                break;
        }
        return null;
    }

    // ------------------------------------------------------------------ C5: EK DEKOR

    private struct ExtraDef
    {
        public string name; public float weight;
        public ExtraDef(string name, float weight) { this.name = name; this.weight = weight; }
    }

    // Tema başına ek dekor havuzu (indeks = tema: 0 çim, 1 asfalt, 2 kum, 3 kar). weight: havuz içinde göreceli seçilme ağırlığı.
    // "Kısa" havuz çalı noktalarının, "uzun" havuz ağaç noktalarının yerine geçer. Prefablar LevelDecorBuilder.BuildThemeExtraSet ile üretilir.
    private static readonly ExtraDef[][] ExtraShort =
    {
        new[] { new ExtraDef("Decor_Extra_Box", 1f), new ExtraDef("Decor_Extra_Flowers", 2f), new ExtraDef("Decor_Extra_FlowersTall", 2f) },
        new[] { new ExtraDef("Decor_Extra_Parasol", 1f), new ExtraDef("Decor_Extra_Awning", 1f) },
        new[] { new ExtraDef("Decor_Extra_Stones", 3f), new ExtraDef("Decor_Extra_Log", 2f), new ExtraDef("Decor_Extra_CactusShort", 2f) },
        new[] { new ExtraDef("Decor_Extra_RocksMedium", 2f), new ExtraDef("Decor_Extra_RocksSmall", 2f), new ExtraDef("Decor_Extra_SnowFlat", 3f) }
    };
    private static readonly ExtraDef[][] ExtraTall =
    {
        null,
        null,
        new[] { new ExtraDef("Decor_Extra_CactusTall", 2f), new ExtraDef("Decor_Extra_PalmTall", 1f), new ExtraDef("Decor_Extra_PalmShort", 1f) },
        null
    };
    // Seçilme oranı: ilgili türdeki bir noktanın ek dekora dönme olasılığı (0 = hiç).
    private static readonly float[] ExtraShortRate = { 0.35f, 0.5f, 0.45f, 0.45f };
    private static readonly float[] ExtraTallRate = { 0f, 0f, 0.3f, 0f };

    private static float Hash01(float x, float z, float salt)
    {
        float h = Mathf.Sin(x * 12.9898f + z * 78.233f + salt * 37.719f) * 43758.5453f;
        return h - Mathf.Floor(h);
    }

    /// <summary>
    /// Çalı ve ağaç türlerindeki bir dekor noktası için ek dekor prefab yolu; seçilmediyse (ya da prefab henüz üretilmediyse) null.
    /// Karar konumdan türetilen sabit bir hash'tir: generator'ın rastgele sayı dizisi ve eski seed'ler değişmez, aynı seviye hep aynı çıkar.
    /// </summary>
    private static string ExtraDecorPath(string kind, int theme, float x, float z)
    {
        if (theme < 0 || theme > 3) return null;
        bool isBush = kind == "bush" || kind == "bush_large" || kind == "bush_small";
        bool isTree = kind == "tree_oak" || kind == "tree" || kind == "tree_simple" || kind == "tree_small";
        if (!isBush && !isTree) return null;

        ExtraDef[] pool = isBush ? ExtraShort[theme] : ExtraTall[theme];
        float rate = isBush ? ExtraShortRate[theme] : ExtraTallRate[theme];
        if (pool == null || rate <= 0f) return null;
        if (Hash01(x, z, 1.7f) >= rate) return null;

        float total = 0f;
        foreach (ExtraDef e in pool) total += e.weight;
        float pick = Hash01(x, z, 5.3f) * total;
        foreach (ExtraDef e in pool)
        {
            pick -= e.weight;
            if (pick > 0f) continue;
            string path = DecorRoot + "/Extras/" + e.name + ".prefab";
            return AssetDatabase.LoadAssetAtPath<GameObject>(path) != null ? path : null;
        }
        return null;
    }

    /// <summary>Temalı dekorda konumdan türetilen sabit (tohumsuz, tekrarlanabilir) rastgele yön: direkler ve kayalar hep aynı yöne bakmasın.</summary>
    private static float ThemedYaw(float x, float z)
    {
        float h = Mathf.Sin(x * 12.9898f + z * 78.233f) * 43758.5453f;
        return Mathf.Round((h - Mathf.Floor(h)) * 24f) * 15f;
    }


    // ------------------------------------------------------------------ MEKANİKLER (D0)

    private static string MechanicPrefabFor(string kind)
    {
        switch (kind)
        {
            case "oneway": return PiecesRoot + "/Mechanics/OneWayGate.prefab";   // D2 (prefab yoksa OneWayGatePrefabBuilder üretir)
            case "ice": return PiecesRoot + "/Mechanics/IcePatch.prefab";   // D4 (prefab yoksa IcePatchPrefabBuilder üretir)
            default: return null;
        }
    }

    private static float MechArg(MechItem m, string key, float def)
    {
        string v;
        return m.args.TryGetValue(key, out v) ? F(v) : def;
    }

    /// <summary>Mekanik yerleştirme giriş noktası. Prefabı henüz tanımlı olmayan tür atlanır (uyarı verilir), seviye üretimi bozulmaz.</summary>
    private static GameObject PlaceMechanic(MechItem m, Transform group, List<Edge> edges)
    {
        if (m.kind == "cone") return PlaceConeCluster(m, group);   // D1: yeni prefab gerekmez, mevcut Cone.prefab kümelenir
        string p = MechanicPrefabFor(m.kind);
        if (m.kind == "oneway" && p != null && AssetDatabase.LoadAssetAtPath<GameObject>(p) == null) Debug.Log(OneWayGatePrefabBuilder.Build());
        if (m.kind == "ice" && p != null && AssetDatabase.LoadAssetAtPath<GameObject>(p) == null) Debug.Log(IcePatchPrefabBuilder.Build());
        if (p == null)
        {
            Debug.LogWarning("Mekanik atlandı (prefab tanımlı değil): " + m.kind);
            return null;
        }
        GameObject inst = Place(p, group, m.x, m.z, m.yaw);
        inst.name = "Mechanic_" + m.kind + "_" + m.x.ToString("0.0", CultureInfo.InvariantCulture) + "_" + m.z.ToString("0.0", CultureInfo.InvariantCulture);
        ConfigureMechanic(inst, m);
        return inst;
    }

    /// <summary>
    /// D1: koni kümesi. Mevcut fizikli Cone.prefab (Rigidbody, sert çarpmada ceza sayılır, hafif temas sayılmaz) 3-6 adet kümelenir:
    /// ilk koni merkezde, kalanlar spacing*0.9 yarıçaplı halkada. Parametreler: n (3-6), spacing (m, varsayılan 1,2).
    /// </summary>
    private static GameObject PlaceConeCluster(MechItem m, Transform group)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(MechArg(m, "n", 3f)), 1, 6);
        float spacing = Mathf.Clamp(MechArg(m, "spacing", 1.2f), 0.8f, 2f);
        var root = new GameObject("Mechanic_cone_" + m.x.ToString("0.0", CultureInfo.InvariantCulture) + "_" + m.z.ToString("0.0", CultureInfo.InvariantCulture));
        root.transform.SetParent(group, false);
        root.transform.localPosition = new Vector3(m.x, 0f, m.z);
        root.transform.localRotation = Quaternion.Euler(0f, m.yaw, 0f);
        for (int i = 0; i < n; i++)
        {
            float ang = n <= 1 ? 0f : (i - 1) * 2f * Mathf.PI / (n - 1);
            float r = i == 0 ? 0f : spacing * 0.9f;
            Place(PrefabFor("cone"), root.transform, Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, i * 37f);
        }
        return root;
    }

    /// <summary>Her mekaniğin bileşen ayarı (D1-D4). Parametreler MechArg ile okunur.</summary>
    private static void ConfigureMechanic(GameObject inst, MechItem m)
    {
        if (m.kind == "ice")
        {
            // Boyut kökün ölçeğiyle verilir (x = koridor genişliği, z = akış yönündeki uzunluk); prefab birim boyutludur.
            float iceW = Mathf.Clamp(MechArg(m, "w", 8.6f), 2f, 14f);
            float iceLen = Mathf.Clamp(MechArg(m, "len", 6f), 2f, 14f);
            inst.transform.localScale = new Vector3(iceW, 1f, iceLen);
            TileIceVisual(inst.transform, iceW, iceLen);
            var ice = inst.GetComponent<IceZone>();
            if (ice != null)
            {
                var iso = new SerializedObject(ice);
                iso.FindProperty("gripMultiplier").floatValue = Mathf.Clamp(MechArg(m, "grip", 0.45f), 0.15f, 0.9f);
                iso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
        if (m.kind == "oneway")
        {
            var gate = inst.GetComponent<OneWayGate>();
            if (gate != null)
            {
                var gso = new SerializedObject(gate);
                gso.FindProperty("allowedDirection").floatValue = MechArg(m, "dir", 1f) < 0f ? -1f : 1f;
                gso.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

/// <summary>
    /// Buz şeridinin görseli: Kenney snow-tile-wide-straight karoları (2 x 1 m) şeridi kaplayacak şekilde döşenir.
    /// Kök, ölçeği (w, 1, len) olan tetikleyicidir; karolar bu ölçeği ters çarpanla dengeler, böylece bozulmadan görünürler.
    /// Karolar şeride tam oturması için hafifçe esnetilir, yükseklik ~5 cm tutulur (araç tekerlekleri gömülmesin, collider yok).
    /// </summary>
    private const string IceTilePath = "Assets/ThirdParty/Kenney/kenney_tower-defense-kit/snow-tile-wide-straight.fbx";
private static void TileIceVisual(Transform root, float w, float len)
    {
        GameObject tile = AssetDatabase.LoadAssetAtPath<GameObject>(IceTilePath);
        if (tile == null) { Debug.LogWarning("Buz karosu bulunamadı: " + IceTilePath); return; }

        // Tek büyük karo: kök ölçeği (w, 1, len) olduğundan yerel ölçek ters çarpanla dengelenir (karo 2 x 1 m).
        var t = (GameObject)PrefabUtility.InstantiatePrefab(tile, root);
        t.name = "IceVisual";
        foreach (var c in t.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(c);
        foreach (var r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        t.transform.localPosition = new Vector3(0f, 0.005f, 0f);
        t.transform.localRotation = Quaternion.identity;
        t.transform.localScale = new Vector3(0.5f, 0.25f, 1f);   // dünya boyutu: 2*0.5*w = w, 1*1*len = len, yükseklik ~5 cm
    }


    private static GameObject Load(string path)
    {
        GameObject go = path != null ? AssetDatabase.LoadAssetAtPath<GameObject>(path) : null;
        if (go == null) throw new InvalidOperationException("Prefab yok: " + path);
        return go;
    }

    private static GameObject Place(string prefabPath, Transform parent, float x, float z, float yaw, float sx = 1f)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(Load(prefabPath), parent);
        inst.transform.localPosition = new Vector3(x, 0f, z);
        inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.localScale = new Vector3(sx, 1f, 1f);
        return inst;
    }

    private static void ClearChildren(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) UnityEngine.Object.DestroyImmediate(t.GetChild(i).gameObject);
    }

    private static Transform Group(Transform root, string name)
    {
        Transform g = root.Find(name);
        if (g == null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            g = go.transform;
        }
        return g;
    }

    // ------------------------------------------------------------------ ARENA

    private static int Key(int ix, int iz) { return (ix + 500) * 1000 + (iz + 500); }

    private static float OutX(char d) { return d == 'E' ? 1f : d == 'W' ? -1f : 0f; }
    private static float OutZ(char d) { return d == 'N' ? 1f : d == 'S' ? -1f : 0f; }
    private static float OutYaw(char d) { return d == 'N' ? 0f : d == 'E' ? 90f : d == 'S' ? 180f : 270f; }

    private static HashSet<int> CellsOf(Spec spec)
    {
        var cells = new HashSet<int>();
        foreach (Rect r in spec.areas)
        {
            int ix0 = Mathf.RoundToInt(r.x0 / Cell), ix1 = Mathf.RoundToInt(r.x1 / Cell);
            int iz0 = Mathf.RoundToInt(r.z0 / Cell), iz1 = Mathf.RoundToInt(r.z1 / Cell);
            if (Mathf.Abs(ix0 * Cell - r.x0) > 0.01f || Mathf.Abs(ix1 * Cell - r.x1) > 0.01f ||
                Mathf.Abs(iz0 * Cell - r.z0) > 0.01f || Mathf.Abs(iz1 * Cell - r.z1) > 0.01f)
                throw new InvalidOperationException("area 5 m ızgarasına oturmalı: " + r.x0 + " " + r.z0 + " " + r.x1 + " " + r.z1);
            for (int ix = ix0; ix < ix1; ix++)
                for (int iz = iz0; iz < iz1; iz++) cells.Add(Key(ix, iz));
        }
        return cells;
    }

    private static List<Edge> ExposedEdges(HashSet<int> cells)
    {
        var edges = new List<Edge>();
        foreach (int k in cells)
        {
            int ix = k / 1000 - 500, iz = k % 1000 - 500;
            float cx = (ix + 0.5f) * Cell, cz = (iz + 0.5f) * Cell;
            if (!cells.Contains(Key(ix, iz + 1))) edges.Add(new Edge { dir = 'N', coord = (iz + 1) * Cell, mid = cx });
            if (!cells.Contains(Key(ix, iz - 1))) edges.Add(new Edge { dir = 'S', coord = iz * Cell, mid = cx });
            if (!cells.Contains(Key(ix + 1, iz))) edges.Add(new Edge { dir = 'E', coord = (ix + 1) * Cell, mid = cz });
            if (!cells.Contains(Key(ix - 1, iz))) edges.Add(new Edge { dir = 'W', coord = ix * Cell, mid = cz });
        }
        return edges;
    }

    private static bool OnBoundary(List<Edge> edges, float x, float z)
    {
        foreach (Edge e in edges)
        {
            bool horizontal = e.dir == 'N' || e.dir == 'S';
            float along = horizontal ? x : z, across = horizontal ? z : x;
            if (Mathf.Abs(across - e.coord) < 0.3f && Mathf.Abs(along - e.mid) <= Cell * 0.5f + 0.05f) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ PREFAB ÜRETİMİ

    private static string BuildPrefab(Spec spec)
    {
        string name = "Level_1_" + spec.levelNo.ToString("00");
        string path = PathFor(spec.levelNo);

        AssetDatabase.DeleteAsset(path);
        if (!AssetDatabase.CopyAsset(BasePrefab, path)) throw new InvalidOperationException("Taban prefab kopyalanamadı: " + BasePrefab);

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            root.name = name;

            HashSet<int> cells = CellsOf(spec);
            List<Edge> edges = ExposedEdges(cells);

            // Zemin
            Transform floor = Group(root.transform, "Floor"); ClearChildren(floor);
            foreach (int k in cells)
            {
                int ix = k / 1000 - 500, iz = k % 1000 - 500;
                Place(PiecesRoot + "/Floors/Floor_Asphalt_5x5.prefab", floor, (ix + 0.5f) * Cell, (iz + 0.5f) * Cell, 0f);
            }

            // Zemin çimi: arena büyüdükçe çim düzlemi de büyür (taban 120x120, merkez (0,8))
            Transform grass = root.transform.Find("Ground_Grass");
            if (grass != null && cells.Count > 0)
            {
                float gx0 = float.MaxValue, gx1 = float.MinValue, gz0 = float.MaxValue, gz1 = float.MinValue;
                foreach (int k in cells)
                {
                    int ix = k / 1000 - 500, iz = k % 1000 - 500;
                    gx0 = Mathf.Min(gx0, ix * Cell); gx1 = Mathf.Max(gx1, (ix + 1) * Cell);
                    gz0 = Mathf.Min(gz0, iz * Cell); gz1 = Mathf.Max(gz1, (iz + 1) * Cell);
                }
                float span = Mathf.Max(gx1 - gx0, gz1 - gz0) + 100f; // her yana 50 m çim
                float scale = Mathf.Max(12f, span / 10f);
                grass.localPosition = new Vector3((gx0 + gx1) * 0.5f, grass.localPosition.y, (gz0 + gz1) * 0.5f);
                grass.localScale = new Vector3(scale, 1f, scale);
                ApplyGroundTheme(grass, spec.theme);
            }

            // Kaldırım ve çit
            Transform curb = Group(root.transform, "Curb_Sidewalk"); ClearChildren(curb);
            Transform boundary = Group(root.transform, "Boundary"); ClearChildren(boundary);
            Transform decor = Group(root.transform, "Decor"); ClearChildren(decor);

            foreach (Edge e in edges)
            {
                bool horizontal = e.dir == 'N' || e.dir == 'S';
                float ox = OutX(e.dir), oz = OutZ(e.dir);
                Walk walk = null;
                foreach (Walk w in spec.walks)
                    if (w.dir == e.dir && Mathf.Abs(w.coord - e.coord) < 0.01f && e.mid >= w.a - 0.01f && e.mid <= w.b + 0.01f) { walk = w; break; }

                float ex = horizontal ? e.mid : e.coord, ez = horizontal ? e.coord : e.mid;
                float fenceYaw = horizontal ? 0f : 90f;
                if (walk != null)
                {
                    float yaw = OutYaw(e.dir);
                    ApplyCurbTheme(Place(PiecesRoot + "/Curbs/Curb_Straight_5m.prefab", curb, ex - ox * 0.6f, ez - oz * 0.6f, yaw), spec.theme);
                    ApplyCurbTheme(Place(PiecesRoot + "/Curbs/Sidewalk_Slab_5x2.prefab", curb, ex + ox * 0.7f, ez + oz * 0.7f, yaw), spec.theme);
                    Place(PiecesRoot + "/Fences/Fence_Metal_5m.prefab", boundary, ex + ox * 2.0f, ez + oz * 2.0f, fenceYaw);
                }
                else
                {
                    Place(PiecesRoot + "/Fences/Fence_Metal_5m.prefab", boundary, ex + ox * 0.1f, ez + oz * 0.1f, fenceYaw);
                }
            }

            foreach (Walk w in spec.walks)
            {
                if (!w.school) continue;
                bool horizontal = w.dir == 'N' || w.dir == 'S';
                float mid = (w.a + w.b) * 0.5f;
                float px = horizontal ? mid : w.coord + OutX(w.dir) * 3.2f;
                float pz = horizontal ? w.coord + OutZ(w.dir) * 3.2f : mid;
                Place(DecorPath("school"), decor, px, pz, OutYaw(w.dir));
            }
            foreach (Item d in spec.decor)
            {
                if (d.kind.StartsWith("building_"))   // tema 1 şehir arka planı: Kenney binaları (çarpışmasız, yalnızca görsel)
                {
                    GameObject bld = Place(CityBuildingPath(d.kind), decor, d.x, d.z, d.yaw);
                    bld.transform.localScale = Vector3.one * CityBuildingScale;
                    continue;
                }
                string extra = ExtraDecorPath(d.kind, spec.theme, d.x, d.z);   // C5: çalı ve ağaç noktalarının bir kısmı ek dekora döner
                if (extra != null) { Place(extra, decor, d.x, d.z, ThemedYaw(d.x, d.z)); continue; }
                string themed = ThemedDecorPath(d.kind, spec.theme);
                if (themed != null) Place(themed, decor, d.x, d.z, ThemedYaw(d.x, d.z));
                else Place(DecorPath(d.kind), decor, d.x, d.z, d.yaw);
            }

            // Park yerleri ve hedef
            Transform slotGroup = root.transform.Find("ParkingSlot");
            for (int i = slotGroup.childCount - 1; i >= 0; i--)
            {
                Transform c = slotGroup.GetChild(i);
                if (c.GetComponent<ParkingTarget>() == null) UnityEngine.Object.DestroyImmediate(c.gameObject);
            }

            Transform obstacles = Group(root.transform, "Obstacles");
            ClearChildren(obstacles);

            ParkingTarget target = slotGroup.GetComponentInChildren<ParkingTarget>(true);
            bool targetPlaced = false;
            int slotNo = 0;
            foreach (SlotSpec s in spec.slots)
            {
                slotNo++;
                string prefabName = s.kind == "perp"
                    ? "Slot_Perp_x" + s.count + "_Comfortable"
                    : s.kind == "par"
                        ? "Slot_Parallel_x" + s.count + "_Comfortable"
                        : "Slot_Angled45_x" + s.count + "_Comfortable_" + (s.kind == "angL" ? "L" : "R");
                GameObject slot = Place(PiecesRoot + "/Slots/" + prefabName + ".prefab", slotGroup, s.x, s.z, s.yaw);

                for (int i = 1; i <= s.count; i++)
                {
                    Transform child = slot.transform.Find("Slot_" + i);
                    if (child == null) throw new InvalidOperationException("Slot_" + i + " yok: " + prefabName);
                    Vector3 p = root.transform.InverseTransformPoint(child.position);
                    float yaw = child.eulerAngles.y;

                    if (i == s.target && !targetPlaced)
                    {
                        target.transform.localPosition = new Vector3(p.x, 0f, p.z);
                        target.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        if (s.kind == "par")
                        {
                            var lm = AssetDatabase.LoadAssetAtPath<LevelMetrics>("Assets/ScriptableObjects/LevelMetrics.asset");
                            if (lm != null) target.SetSize(lm.ParallelSlotWidth(MetricTolerance.Comfortable), lm.ParallelSlotLength(MetricTolerance.Comfortable));
                        }
                        if (s.reverse) target.SetDirectionRule(ParkingDirectionRule.ReverseOnly);   // yalnızca geri geri park (burun slotun dışına bakar)
                        targetPlaced = true;
                    }
                    else if (i != s.target && !s.empty.Contains(i))
                    {
                        GameObject car = Place(PrefabFor("car"), obstacles, p.x, p.z, yaw);
                        car.name = "ParkedSpot_Slot" + slotNo + "_" + i;
                    }
                }
            }
            if (!targetPlaced) throw new InvalidOperationException("Hedef park yeri tanımlanmadı (slot ... target=i)");

            // Engeller
            foreach (Item item in spec.items)
            {
                if (item.kind == "pillar?")
                {
                    if (OnBoundary(edges, item.x, item.z)) continue;
                    var pil = Place(PrefabFor("pillar"), obstacles, item.x, item.z, 0f);
                    pil.name = "Wall_Pillar";
                    continue;
                }
                string p = PrefabFor(item.kind);
                GameObject inst = Place(p, obstacles, item.x, item.z, item.yaw, item.sx);
                inst.name = item.kind == "car"
                    ? "ParkedSpot_" + item.x.ToString("0.0", CultureInfo.InvariantCulture) + "_" + item.z.ToString("0.0", CultureInfo.InvariantCulture)
                    : Load(p).name;

                if (item.movType != 0)
                {
                    inst.name = (item.movType == 2 ? "MovingCarCircle_" : "MovingCarLine_")
                        + item.x.ToString("0.0", CultureInfo.InvariantCulture) + "_" + item.z.ToString("0.0", CultureInfo.InvariantCulture);
                    var mcp = inst.GetComponent<MovingCarPath>();
                    if (mcp == null) mcp = inst.AddComponent<MovingCarPath>();
                    if (item.movType == 2)
                    {
                        mcp.ConfigureCircle(Vector2.zero, item.movSize, 180f, item.movSpeed, item.movCw);
                        if (item.movMode != 0) mcp.ConfigureCircleBehavior(item.movMode, item.movP1, item.movP2, item.movP3);
                    }
                    else
                    {
                        mcp.ConfigureLine(Vector2.zero, new Vector2(0f, item.movSize), item.movSpeed, item.movDelay);
                        if (item.movDelayMax >= 0f || (item.movWaits != null && item.movWaits.Length > 0))
                            mcp.ConfigureIrregularWait(item.movDelay, item.movDelayMax >= 0f ? item.movDelayMax : item.movDelay, item.movSeed, item.movWaits);
                        if (item.movStartDelay > 0f) mcp.ConfigureStartDelay(item.movStartDelay);
                    }
                }

                if (item.kind == "barrier_moving")
                {
                    var mb = inst.GetComponent<MovingBarrier>();
                    if (mb != null)
                    {
                        var mso = new SerializedObject(mb);
                        if (item.closed >= 0f) mso.FindProperty("closedHold").floatValue = item.closed;
                        if (item.open >= 0f) mso.FindProperty("openHold").floatValue = item.open;
                        if (item.move > 0f) mso.FindProperty("moveTime").floatValue = item.move;
                        mso.FindProperty("startOffset").floatValue = item.offset;
                        mso.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            // Mekanikler (D0): her tür PlaceMechanic içinde kendi yerleştirmesini yapar
            Transform mechGroup = Group(root.transform, "Mechanics"); ClearChildren(mechGroup);
            foreach (MechItem mechItem in spec.mechanics) PlaceMechanic(mechItem, mechGroup, edges);

            // Rampa ve platform (E3): hedef ve slotlar platformdaysa yukarı alınır
            RampBuilder.Apply(root.transform, floor, obstacles, slotGroup, spec.ramps, (qx, qz) => cells.Contains(Key(Mathf.FloorToInt(qx / Cell), Mathf.FloorToInt(qz / Cell))));

            // Çok katlı otopark (E4): rampa, üst kat döşemesi, korkuluk, kolon; üst kattaki hedef ve araçlar yukarı alınır
            if (spec.hasStacked)
                Debug.Log("Çok katlı otopark: " + StackedRampBuilder.Apply(root.transform, StackedRampBuilder.StandardParams(new Vector2(spec.stackedX, spec.stackedZ), spec.stackedYaw, spec.stackedFloors >= 2 ? spec.stackedFloors : 2, spec.stackedWidth > 0f ? spec.stackedWidth : 30f)));

            // Doğma noktası
            Transform spawn = root.transform.Find("CarSpawnPoint");
            spawn.localPosition = new Vector3(spec.spawnX, 0f, spec.spawnZ);
            spawn.localRotation = Quaternion.Euler(0f, spec.spawnYaw, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return path;
    }

    // ------------------------------------------------------------------ KAYIT

    private static void Register(Spec spec, string prefabPath)
    {
        string name = "Level_1_" + spec.levelNo.ToString("00");
        string dataPath = DataFolder + "/" + name + ".asset";

        LevelData data = AssetDatabase.LoadAssetAtPath<LevelData>(dataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<LevelData>();
            AssetDatabase.CreateAsset(data, dataPath);
        }

        var so = new SerializedObject(data);
        so.FindProperty("classNo").intValue = 1;
        so.FindProperty("levelNo").intValue = spec.levelNo;
        so.FindProperty("levelPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        so.FindProperty("isTimed").boolValue = false;
        so.FindProperty("isExam").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);

        LevelCatalog catalog = LevelCatalog.Load();
        var cs = new SerializedObject(catalog);
        SerializedProperty levels = cs.FindProperty("levels");
        for (int i = 0; i < levels.arraySize; i++)
            if (levels.GetArrayElementAtIndex(i).objectReferenceValue == data) return;
        levels.arraySize++;
        levels.GetArrayElementAtIndex(levels.arraySize - 1).objectReferenceValue = data;
        cs.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(catalog);
    }
}
#endif
