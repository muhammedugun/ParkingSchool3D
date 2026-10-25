#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Ana menü arka plan sahnesini kurar: okul otoparkı + cadde + okul binası, öğle vakti ışığı, akan trafik, bulutlar,
/// rüzgârda sallanan ağaçlar/bayraklar, havada uçuşan toz parçacıkları ve hafif post-process.
/// Menü: Tools/UI/Build Main Menu Background (açık olan MainMenu sahnesinde çalıştırın). Yeniden çalıştırılabilir.
/// </summary>
public static class MainMenuBackgroundBuilder
{
    private const string RootName = "MenuEnvironment";
    private const string LevelPrefabs = "Assets/Prefabs/Level/";

    private static Transform root;
    private static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();

    [MenuItem("Tools/UI/Build Main Menu Background")]
    public static void Build()
    {
        var existing = GameObject.Find(RootName);
        if (existing != null) Object.DestroyImmediate(existing);
        cache.Clear();

        Random.InitState(20261025);

        root = new GameObject(RootName).transform;

        BuildLighting();
        BuildGround();
        BuildStreet();
        BuildParking();
        BuildProps();
        BuildVegetation();
        BuildSchool();
        BuildTraffic();
        BuildSky();
        BuildEffects();
        BuildPostProcessing();
        ApplyBrighterAsphalt();

        var cam = GameObject.Find("Main Camera");
        if (cam != null)
        {
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.Skybox;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[MainMenuBackgroundBuilder] Ana menü arka planı kuruldu.");
    }

    // ------------------------------------------------------------------ yardımcılar

    private static Transform Group(string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        return t;
    }

    private static GameObject Load(string relPath)
    {
        GameObject go;
        if (cache.TryGetValue(relPath, out go)) return go;
        go = AssetDatabase.LoadAssetAtPath<GameObject>(LevelPrefabs + relPath + ".prefab");
        if (go == null) Debug.LogWarning("[MainMenuBackgroundBuilder] Prefab bulunamadı: " + relPath);
        cache[relPath] = go;
        return go;
    }

    /// <summary>Prefab'ın yalnızca görsel kopyasını yerleştirir (script/collider silinir).</summary>
    private static GameObject Place(string relPath, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f)
    {
        GameObject prefab = Load(relPath);
        if (prefab == null) return null;

        var holder = new GameObject("TmpHolder");
        holder.SetActive(false);
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder.transform);
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        MenuCarDisplay.StripToVisual(inst);
        inst.transform.SetParent(parent, false);
        Object.DestroyImmediate(holder);

        inst.name = prefab.name;
        inst.transform.localPosition = pos;
        inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        inst.transform.localScale = Vector3.one * scale;
        return inst;
    }

    private static Material Mat(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    private static T AddSway<T>(GameObject go, Vector3 amp, float speed) where T : MonoBehaviour
    {
        var comp = go.AddComponent<T>();
        var so = new SerializedObject(comp);
        var a = so.FindProperty("axisAmplitudeDegrees");
        var s = so.FindProperty("speed");
        if (a != null) a.vector3Value = amp;
        if (s != null) s.floatValue = speed;
        so.ApplyModifiedPropertiesWithoutUndo();
        return comp;
    }

    // ------------------------------------------------------------------ ışık / gökyüzü

    private static void BuildLighting()
    {
        // Gökyüzü: oyundaki Sky_Day'e dokunmadan menüye özel malzeme.
        const string skyPath = "Assets/Materials/Environment/Sky_Menu.mat";
        var sky = Mat(skyPath);
        if (sky == null)
        {
            sky = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(sky, skyPath);
        }
        sky.SetFloat("_SunSize", 0.045f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 1.0f);
        sky.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
        sky.SetColor("_GroundColor", new Color(0.66f, 0.73f, 0.83f));
        sky.SetFloat("_Exposure", 1.3f);
        EditorUtility.SetDirty(sky);

        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.70f, 0.95f);
        RenderSettings.ambientEquatorColor = new Color(0.76f, 0.79f, 0.82f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.41f, 0.38f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0035f;
        RenderSettings.fogColor = new Color(0.78f, 0.87f, 0.97f);

        var sunGo = GameObject.Find("Sun");
        if (sunGo != null)
        {
            var l = sunGo.GetComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.97f, 0.92f);
            l.intensity = 1.3f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.85f;
            sunGo.transform.rotation = Quaternion.Euler(62f, 322f, 0f);
            RenderSettings.sun = l;
        }
    }

    // ------------------------------------------------------------------ zemin

    private static void BuildGround()
    {
        var g = Group("Ground");

        var grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
        grass.name = "GrassPlane";
        Object.DestroyImmediate(grass.GetComponent<Collider>());
        grass.transform.SetParent(g, false);
        grass.transform.localPosition = new Vector3(0f, -0.06f, 100f);
        grass.transform.localScale = new Vector3(70f, 1f, 70f);
        grass.GetComponent<MeshRenderer>().sharedMaterial = Mat("Assets/Materials/Level/Level_Grass.mat");

        // Uzak tepeler (derinlik hissi için).
        var hills = Group("Hills");
        hills.SetParent(g, false);
        var hillMat = Mat("Assets/Materials/Level/Level_Grass.mat");
        for (int i = 0; i < 9; i++)
        {
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            h.name = "Hill_" + i;
            Object.DestroyImmediate(h.GetComponent<Collider>());
            h.transform.SetParent(hills, false);
            float x = -260f + i * 65f + Random.Range(-15f, 15f);
            float w = Random.Range(110f, 190f);
            float hgt = Random.Range(26f, 52f);
            h.transform.localPosition = new Vector3(x, -hgt * 0.35f, Random.Range(185f, 230f));
            h.transform.localScale = new Vector3(w, hgt, Random.Range(60f, 90f));
            var r = h.GetComponent<MeshRenderer>();
            r.sharedMaterial = hillMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // ------------------------------------------------------------------ otopark zemini + cadde

    private static void BuildStreet()
    {
        var lot = Group("Lot");
        for (int ix = -4; ix <= 4; ix++)
        {
            for (int iz = -1; iz <= 1; iz++)
            {
                Place("Pieces/Floors/Floor_Asphalt_10x10", lot, new Vector3(ix * 10f, 0f, iz * 10f - 5f + 10f * 0f + 10f * 1f - 10f));
            }
        }
        // Yukarıdaki döngü z = -10, 0, 10 merkezlerini üretir (-15..15); cadde için fazlası kaldırılır, otopark z<10 olarak kalır.

        var street = Group("Street");

        // Yol: z 14..24
        for (int ix = -6; ix <= 6; ix++)
        {
            Place("Pieces/Floors/Floor_Asphalt_10x10", street, new Vector3(ix * 10f, 0f, 19f));
        }

        // Orta şerit çizgileri
        for (float x = -58f; x <= 58f; x += 4f)
        {
            Place("Decor/Markings/Decor_LaneDash", street, new Vector3(x, 0.01f, 19f), 90f);
        }
        // Yaya geçidi
        Place("Decor/Markings/Decor_Crosswalk", street, new Vector3(9f, 0.01f, 16.6f), 90f);
        Place("Decor/Markings/Decor_Crosswalk", street, new Vector3(9f, 0.01f, 21.4f), 90f);

        // Bordürler ve kaldırımlar
        for (float x = -57.5f; x <= 57.5f; x += 5f)
        {
            Place("Pieces/Curbs/Curb_Straight_5m", street, new Vector3(x, 0f, 13.7f));
            Place("Pieces/Curbs/Curb_Straight_5m", street, new Vector3(x, 0f, 24.3f));
            Place("Pieces/Curbs/Sidewalk_Slab_5x2", street, new Vector3(x, 0f, 11.6f));
            Place("Pieces/Curbs/Sidewalk_Slab_5x2", street, new Vector3(x, 0f, 25.6f));
        }
        for (float x = -42.5f; x <= 42.5f; x += 5f)
        {
            Place("Pieces/Curbs/Curb_Straight_5m", street, new Vector3(x, 0f, 10.3f));
        }
        // Okul girişine giden yürüme yolu
        for (int i = 0; i < 3; i++)
        {
            Place("Pieces/Curbs/Sidewalk_Slab_5x2", street, new Vector3(6f, 0f, 27.6f + i * 2f));
        }
    }

    // ------------------------------------------------------------------ park yerleri + park halindeki araçlar

    private static void BuildParking()
    {
        var g = Group("Parking");
        string[] cars =
        {
            "ParkedCars/Parked_Taxi", "ParkedCars/Parked_Sedan", "ParkedCars/Parked_SedanSports", "ParkedCars/Parked_Suv",
            "ParkedCars/Parked_SuvLuxury", "ParkedCars/Parked_Van", "ParkedCars/Parked_HatchbackSports", "ParkedCars/Parked_Delivery"
        };

        float[] slotCenters = { -23.2f, -10.6f, 2f, 14.6f, 27.2f };
        float rowZ = 7.2f;
        foreach (float cx in slotCenters)
        {
            Place("Pieces/Slots/Slot_Perp_x5_Comfortable", g, new Vector3(cx, 0.01f, rowZ));
            for (int i = 0; i < 5; i++)
            {
                if (Random.value < 0.4f) continue;
                string car = cars[Random.Range(0, cars.Length)];
                float jitterYaw = Random.Range(-2.5f, 2.5f);
                Place(car, g, new Vector3(cx + (i - 2) * 2.5f, 0f, rowZ + 0.1f), 180f + jitterYaw);
            }
        }
    }

    // ------------------------------------------------------------------ dekor (lamba, bank, tabela, bayrak, konilar)

    private static void BuildProps()
    {
        var g = Group("Props");

        for (float x = -36f; x <= 36f; x += 12f)
        {
            Place("Decor/Lights/Decor_LightPost_Modern", g, new Vector3(x, 0f, 12.3f), 180f);
            Place("Decor/Lights/Decor_LightPost_Modern", g, new Vector3(x + 6f, 0f, 26.3f), 0f);
        }

        Place("Decor/Props/Decor_Bench", g, new Vector3(-6f, 0f, 11.4f), 180f);
        Place("Decor/Props/Decor_Bench", g, new Vector3(18f, 0f, 11.4f), 180f);
        Place("Decor/Props/Decor_Planter", g, new Vector3(-3f, 0f, 11.9f));
        Place("Decor/Signs/Decor_Sign_Street", g, new Vector3(12f, 0f, 10.9f), 180f);
        Place("Decor/Signs/Decor_Sign_NoParking", g, new Vector3(-16f, 0f, 10.9f), 180f);
        Place("Decor/Signs/Decor_Sign_Stop", g, new Vector3(-12f, 0f, 24.9f), 0f);

        // Menü aracının yanında birkaç huni (otopark okulu hissi)
        Place("Pieces/Cones/Cone", g, new Vector3(6.2f, 0f, -0.8f));
        Place("Pieces/Cones/Cone", g, new Vector3(6.9f, 0f, 1.3f));
        Place("Pieces/Cones/Cone", g, new Vector3(5.2f, 0f, 3.3f));

        // Okul önü bayrak direkleri (bayrak dalgalanır)
        var flagA = Place("Decor/Flags/Decor_FlagPole_Green", g, new Vector3(-9f, 0f, 30f));
        var flagB = Place("Decor/Flags/Decor_FlagPole_Red", g, new Vector3(-12.5f, 0f, 30f));
        foreach (var f in new[] { flagA, flagB })
        {
            if (f == null) continue;
            foreach (Transform t in f.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Group") AddSway<MenuSway>(t.gameObject, new Vector3(0f, 14f, 3f), 0.55f);
            }
        }

        // Yan taraftaki konteynerler/çöp kutusu
        Place("Decor/Props/Decor_Container_Blue", g, new Vector3(-30f, 0f, 36f), 90f);
        Place("Decor/Props/Decor_Dumpster", g, new Vector3(-26f, 0f, 29f), 20f);
    }

    // ------------------------------------------------------------------ bitki örtüsü

    private static void BuildVegetation()
    {
        var g = Group("Vegetation");
        string[] trees =
        {
            "Decor/Trees/Decor_Tree_Oak", "Decor/Trees/Decor_Tree_Default", "Decor/Trees/Decor_Tree_Simple", "Decor/Trees/Decor_Tree_Small"
        };
        string[] bushes =
        {
            "Decor/Bushes/Decor_Bush", "Decor/Bushes/Decor_Bush_Large", "Decor/Bushes/Decor_Bush_Small"
        };
        string[] flowers = { "Decor/Extras/Decor_Extra_Flowers", "Decor/Extras/Decor_Extra_FlowersTall" };

        // Otopark ile cadde arasındaki yeşil şerit: ağaçlar + çalılar + çiçekler
        for (float x = -44f; x <= 44f; x += 8.5f)
        {
            float jx = x + Random.Range(-1.5f, 1.5f);
            var t = Place(trees[Random.Range(0, trees.Length)], g, new Vector3(jx, 0f, 13.0f), Random.Range(0f, 360f), Random.Range(0.95f, 1.35f));
            SwayTree(t);
        }
        for (float x = -46f; x <= 46f; x += 3.2f)
        {
            if (Random.value < 0.25f) continue;
            string b = Random.value < 0.75f ? bushes[Random.Range(0, bushes.Length)] : flowers[Random.Range(0, flowers.Length)];
            Place(b, g, new Vector3(x + Random.Range(-0.6f, 0.6f), 0f, 12.95f + Random.Range(-0.2f, 0.2f)), Random.Range(0f, 360f), Random.Range(0.9f, 1.3f));
        }

        // Caddenin karşı tarafı ve okul bahçesi: daha büyük ağaçlar
        for (float x = -48f; x <= 48f; x += 7.5f)
        {
            if (Mathf.Abs(x - 6f) < 4f) continue; // giriş yolu açık kalsın
            var t = Place(trees[Random.Range(0, trees.Length)], g, new Vector3(x + Random.Range(-1.5f, 1.5f), 0f, 28.8f + Random.Range(-0.8f, 1.2f)), Random.Range(0f, 360f), Random.Range(1.1f, 1.6f));
            SwayTree(t);
        }
        for (float x = -30f; x <= 40f; x += 3.4f)
        {
            if (Mathf.Abs(x - 6f) < 3f) continue;
            if (Random.value < 0.3f) continue;
            Place(bushes[Random.Range(0, bushes.Length)], g, new Vector3(x, 0f, 31.4f), Random.Range(0f, 360f), Random.Range(1f, 1.4f));
        }

        // Arka plan: yoğun ağaç sırası (okulun arkası + yanlar)
        for (int i = 0; i < 26; i++)
        {
            float x = Random.Range(-90f, 90f);
            float z = Random.Range(44f, 95f);
            var t = Place(trees[Random.Range(0, trees.Length)], g, new Vector3(x, 0f, z), Random.Range(0f, 360f), Random.Range(1.5f, 2.4f));
            SwayTree(t);
        }
    }

    private static void SwayTree(GameObject tree)
    {
        if (tree == null) return;
        Transform model = tree.transform.childCount > 0 ? tree.transform.GetChild(0) : tree.transform;
        AddSway<MenuSway>(model.gameObject, new Vector3(0.9f, 0.6f, 1.4f), Random.Range(0.22f, 0.4f));
    }

    // ------------------------------------------------------------------ okul binası

    private static void BuildSchool()
    {
        var g = Group("School");
        Place("Decor/Buildings/Decor_School", g, new Vector3(6f, 0f, 34f), 0f, 1.35f);
    }

    // ------------------------------------------------------------------ trafik

    private static void BuildTraffic()
    {
        var go = new GameObject("Traffic");
        go.transform.SetParent(root, false);
        go.SetActive(false); // referanslar atanana kadar OnEnable çalışmasın
        var traffic = go.AddComponent<MenuTraffic>();

        string[] names =
        {
            "ParkedCars/Parked_Taxi", "ParkedCars/Parked_Sedan", "ParkedCars/Parked_SedanSports", "ParkedCars/Parked_Suv",
            "ParkedCars/Parked_SuvLuxury", "ParkedCars/Parked_Van", "ParkedCars/Parked_HatchbackSports", "ParkedCars/Parked_Delivery"
        };
        var list = new List<GameObject>();
        foreach (var n in names)
        {
            var p = Load(n);
            if (p != null) list.Add(p);
        }

        var so = new SerializedObject(traffic);
        var arr = so.FindProperty("carPrefabs");
        arr.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        go.SetActive(true);
    }

    // ------------------------------------------------------------------ bulutlar

    private static void BuildSky()
    {
        const string cloudMatPath = "Assets/Materials/Environment/Menu_Cloud.mat";
        var cloudMat = Mat(cloudMatPath);
        if (cloudMat == null)
        {
            cloudMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(cloudMat, cloudMatPath);
        }
        cloudMat.SetColor("_BaseColor", new Color(1f, 0.97f, 0.93f));
        cloudMat.SetFloat("_Smoothness", 0f);
        cloudMat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(cloudMat);

        var clouds = new GameObject("Clouds").transform;
        clouds.SetParent(root, false);
        clouds.gameObject.AddComponent<MenuCloudDrift>();

        for (int i = 0; i < 16; i++)
        {
            var cluster = new GameObject("Cloud_" + i).transform;
            cluster.SetParent(clouds, false);
            float s = Random.Range(0.8f, 1.5f);
            cluster.localPosition = new Vector3(Random.Range(-200f, 200f), Random.Range(55f, 95f), Random.Range(110f, 210f));
            cluster.localScale = Vector3.one * s;
            int puffs = Random.Range(3, 6);
            for (int p = 0; p < puffs; p++)
            {
                var sph = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sph.name = "Puff";
                Object.DestroyImmediate(sph.GetComponent<Collider>());
                sph.transform.SetParent(cluster, false);
                float w = Random.Range(18f, 34f);
                sph.transform.localPosition = new Vector3((p - puffs * 0.5f) * 16f, Random.Range(-1.5f, 3f), Random.Range(-5f, 5f));
                sph.transform.localScale = new Vector3(w, w * 0.5f, w * 0.7f);
                var r = sph.GetComponent<MeshRenderer>();
                r.sharedMaterial = cloudMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }
    }

    // ------------------------------------------------------------------ parçacıklar

    private static void BuildEffects()
    {
        var go = new GameObject("AirDust");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(2f, 3f, 8f);

        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.duration = 10f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 0.95f, 0.45f), new Color(1f, 1f, 1f, 0.2f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 220;
        main.gravityModifier = -0.004f;

        var emission = ps.emission;
        emission.rateOverTime = 16f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(46f, 9f, 34f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.15f;
        noise.scrollSpeed = 0.1f;

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.06f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.1f);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(grad);

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = Mat("Assets/Materials/Particles/Particle_Spark.mat");
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
    }

    // ------------------------------------------------------------------ post-process

    private static void BuildPostProcessing()
    {
        const string profilePath = "Assets/Settings/MenuPostFX.asset";
        var old = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
        if (old != null) AssetDatabase.DeleteAsset(profilePath);

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, profilePath);

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.35f);
        bloom.scatter.Override(0.6f);
        bloom.tint.Override(new Color(1f, 0.98f, 0.94f));

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.1f);
        color.contrast.Override(10f);
        color.saturation.Override(14f);
        color.colorFilter.Override(new Color(1f, 0.99f, 0.97f));

        var vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.22f);
        vig.smoothness.Override(0.5f);

        foreach (var comp in profile.components)
        {
            if (comp != null && !AssetDatabase.Contains(comp)) AssetDatabase.AddObjectToAsset(comp, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var volGo = new GameObject("MenuPostFX");
        volGo.transform.SetParent(root, false);
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 10f;
        vol.sharedProfile = profile;
    }

    /// <summary>Menüdeki asfaltı oyundakinden biraz aydınlatır (öğle vakti ışığında siyaha kaçmasın).</summary>
    private static void ApplyBrighterAsphalt()
    {
        const string path = "Assets/Materials/Environment/Menu_Asphalt.mat";
        var m = Mat(path);
        if (m == null)
        {
            m = new Material(Mat("Assets/Materials/Level/Level_Asphalt.mat"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", new Color(2.3f, 2.2f, 2.15f, 1f));
        m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (r.name == "Floor_Asphalt_10x10") r.sharedMaterial = m;
        }
    }
}
#endif
