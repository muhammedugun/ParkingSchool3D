using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 8.2: Ana menüyü kurar. Menü: Parking School > Menu > Build Main Menu (all)
///
/// Yaptıkları (hepsi tekrar çalıştırılabilir):
///  1) Yerelleştirme tablosuna eksik menü metinlerini ekler.
///  2) Resources/LevelCatalog ve Resources/CarCatalog asset'lerini üretir (tüm LevelData / CarData'dan).
///  3) UI prefab'ını üretir: Assets/Prefabs/UI/MainMenuScreen.prefab (UIPrefabBuilder prefab'ları hazır olmalı).
///  4) Game sahnesindeki LevelManager'a seviye kataloğunu bağlar.
///  5) MainMenu sahnesini kurar: Game sahnesinin kopyası (ışık, gökyüzü, kamera ayarı aynı) + oyun nesneleri çıkarılır;
///     seviye prefab'ı arka plan olur, seçili araç gösterilir, kamera süzülür, UI eklenir.
///  6) Bootstrap sahnesini kurar (BootstrapLoader).
/// Bittiğinde Game sahnesi açık bırakılır.
/// </summary>
public static class MainMenuBuilder
{
    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string CoinIconPath = "Assets/ThirdParty/Kenney/GameIconsExpansion/PNG/White/2x/coin.png";
    private const string FontDir = "Assets/Fonts/";

    private const string BootstrapScenePath = "Assets/Scenes/Bootstrap.unity";
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";
    private const string GameScenePath = "Assets/Scenes/Game.unity";

    private const string LevelCatalogPath = "Assets/Resources/LevelCatalog.asset";
    private const string CarCatalogPath = "Assets/Resources/CarCatalog.asset";
    private const string BackdropLevelPath = "Assets/Prefabs/Level/Levels/Level_1_03.prefab";
    private const string ScreenPrefabPath = UIDir + "MainMenuScreen.prefab";

    // Menü sahnesi yerleşimi (sahne üzerinde ayarlanabilir; buradaki değerler başlangıç değeridir).
    private static readonly Vector3 CarPosition = new Vector3(2.2f, 0f, 0.5f);
    private const float CarYaw = 22f;
    private static readonly Vector3 CameraPosition = new Vector3(-4.2f, 2.3f, -7.5f);
    private static readonly Vector3 CameraLookAt = new Vector3(1.2f, 1.1f, 3.5f);

    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.85f);
    private static readonly Color GoldColor = new Color(1f, 0.82f, 0.20f, 1f);

    private static readonly string[] CarOrder = { "pixi", "sedra", "terra", "vanto", "flash" };

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    // ───────────────────────── Menü girişleri ─────────────────────────

    [MenuItem("Parking School/Menu/Build Main Menu (all)")]
    public static void BuildAll()
    {
        if (!CanRun()) return;

        EnsureLocalization();
        ClassSelectScreenBuilder.BuildPrefab();
        SettingsScreenBuilder.BuildPrefab();
        GarageScreenBuilder.BuildPrefab();
        AchievementsScreenBuilder.BuildPrefab();
        LeaderboardScreenBuilder.BuildPrefab();
        BuildCatalogs();
        BuildScreenPrefab();
        AchievementsScreenBuilder.AttachToMainMenuPrefab(); // 9.3: başarımlar ekranı + menü rozeti
        LeaderboardScreenBuilder.AttachToMainMenuPrefab(); // liderlik tablosu ekranı
        MigrateGameScene();
        BuildMenuScene();
        BuildBootstrapScene();

        EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        Debug.Log("[MainMenuBuilder] Ana menü hazır (Bootstrap, MainMenu, Katalog'lar).");
    }

    [MenuItem("Parking School/Menu/Rebuild Menu Scene Only")]
    public static void RebuildSceneOnly()
    {
        if (!CanRun()) return;

        BuildMenuScene();
        EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        Debug.Log("[MainMenuBuilder] MainMenu sahnesi yeniden kuruldu.");
    }

    private static bool CanRun()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[MainMenuBuilder] Oyun çalışırken kurulamaz.");
            return false;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                Debug.LogError("[MainMenuBuilder] Kaydedilmemiş sahne değişikliği var; önce kaydedin: " + SceneManager.GetSceneAt(i).name);
                return false;
            }
        }
        return true;
    }

    // ───────────────────────── 1) Yerelleştirme ─────────────────────────

    private static void EnsureLocalization()
    {
        var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>("Assets/Resources/Localization/LocalizationTable.asset");
        if (table == null)
        {
            Debug.LogError("[MainMenuBuilder] LocalizationTable bulunamadı.");
            return;
        }

        AddEntry(table, "ui.title", "Parking School 3D", "Parking School 3D", "Parking School 3D");
        AddEntry(table, "ui.main_menu", "Ana Menü", "Main Menu", "Главное меню");

        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    private static void AddEntry(LocalizationTable table, string key, string tr, string en, string ru)
    {
        foreach (var e in table.entries)
        {
            if (e != null && e.key == key) return;
        }
        table.entries.Add(new LocalizationTable.Entry { key = key, tr = tr, en = en, ru = ru });
    }

    // ───────────────────────── 2) Katalog'lar ─────────────────────────

    private static void BuildCatalogs()
    {
        // Seviyeler: sınıf no, sonra seviye no sırasıyla.
        var levels = new List<LevelData>();
        foreach (string guid in AssetDatabase.FindAssets("t:LevelData"))
            levels.Add(AssetDatabase.LoadAssetAtPath<LevelData>(AssetDatabase.GUIDToAssetPath(guid)));
        levels.Sort((a, b) => a.ClassNo != b.ClassNo ? a.ClassNo.CompareTo(b.ClassNo) : a.LevelNo.CompareTo(b.LevelNo));

        var levelCatalog = LoadOrCreate<LevelCatalog>(LevelCatalogPath);
        var levelSo = new SerializedObject(levelCatalog);
        SerializedProperty levelArray = levelSo.FindProperty("levels");
        levelArray.arraySize = levels.Count;
        for (int i = 0; i < levels.Count; i++) levelArray.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
        levelSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(levelCatalog);

        // Araçlar: GDD sırası (Pixi, Sedra, Terra, Vanto, Flash).
        var cars = new List<CarData>();
        foreach (string guid in AssetDatabase.FindAssets("t:CarData"))
            cars.Add(AssetDatabase.LoadAssetAtPath<CarData>(AssetDatabase.GUIDToAssetPath(guid)));
        cars.Sort((a, b) => OrderOf(a.Id).CompareTo(OrderOf(b.Id)));

        var carCatalog = LoadOrCreate<CarCatalog>(CarCatalogPath);
        var carSo = new SerializedObject(carCatalog);
        SerializedProperty carArray = carSo.FindProperty("cars");
        carArray.arraySize = cars.Count;
        for (int i = 0; i < cars.Count; i++) carArray.GetArrayElementAtIndex(i).objectReferenceValue = cars[i];
        carSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(carCatalog);

        AssetDatabase.SaveAssets();
        Debug.Log("[MainMenuBuilder] Katalog: " + levels.Count + " seviye, " + cars.Count + " araç.");
    }

    private static int OrderOf(string carId)
    {
        int index = System.Array.IndexOf(CarOrder, carId);
        return index >= 0 ? index : CarOrder.Length;
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        asset = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    // ───────────────────────── 3) UI prefab'ı ─────────────────────────

    private static void BuildScreenPrefab()
    {
        _fontExtraBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-ExtraBold SDF.asset");
        _fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Bold SDF.asset");
        _fontMedium = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Medium SDF.asset");

        _scene = EditorSceneManager.NewPreviewScene();
        try
        {
            BuildScreen();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    private static void BuildScreen()
    {
        GameObject root = NewObject("MainMenuScreen", null);
        Stretch(Rect(root));
        var controller = root.AddComponent<MainMenuController>();

        // ── Sağ üst: toplam yıldız ve para ──
        GameObject topRight = NewObject("TopRight", root.transform);
        Anchor(Rect(topRight), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -30), new Vector2(600, 80));
        var trl = topRight.AddComponent<HorizontalLayoutGroup>();
        trl.spacing = 16;
        trl.childAlignment = TextAnchor.MiddleRight;
        trl.childControlWidth = true;
        trl.childControlHeight = true;
        trl.childForceExpandWidth = false;
        trl.childForceExpandHeight = false;

        TextMeshProUGUI starsText = AddStatPill(topRight.transform, "StarsPill", Icons + "star.png");
        TextMeshProUGUI coinsText = AddStatPill(topRight.transform, "CoinsPill", CoinIconPath);

        // ── Sol: başlık ve butonlar ──
        GameObject left = NewObject("Left", root.transform);
        Anchor(Rect(left), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(100, 0), new Vector2(620, 100));
        var vlg = left.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 20;
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        var fitter = left.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject titlePanel = NewObject("TitlePanel", left.transform);
        AddPill(titlePanel);
        var titleLe = titlePanel.AddComponent<LayoutElement>();
        titleLe.minHeight = titleLe.preferredHeight = 170;
        TextMeshProUGUI title = AddText(titlePanel.transform, "Title", _fontExtraBold, "Parking School 3D",
            44, 72, true, Color.white, TextAlignmentOptions.Center, true);
        Stretch(title.rectTransform);
        title.rectTransform.offsetMin = new Vector2(24, 14);
        title.rectTransform.offsetMax = new Vector2(-24, -14);
        title.gameObject.AddComponent<Localize>().SetKey("ui.title");

        // Büyük Oyna butonu: menünün tek vurgusu.
        Button play = AddMenuButton(left.transform, "PlayButton", "Button_Green", "ui.play", "next.png", 150);
        var playLabel = play.transform.Find("Content/Label").GetComponent<TMP_Text>();
        playLabel.fontSizeMin = 40;
        playLabel.fontSizeMax = 64;
        var playIconLe = play.transform.Find("Content/Icon").GetComponent<LayoutElement>();
        playIconLe.minWidth = playIconLe.minHeight = playIconLe.preferredWidth = playIconLe.preferredHeight = 72;

        GameObject continuePill = NewObject("ContinuePill", left.transform);
        AddPill(continuePill);
        var contLe = continuePill.AddComponent<LayoutElement>();
        contLe.minHeight = contLe.preferredHeight = 44;
        TextMeshProUGUI continueLabel = AddText(continuePill.transform, "ContinueLabel", _fontMedium, "Class 1  •  Level 1",
            18, 26, true, new Color(0.90f, 0.93f, 0.97f), TextAlignmentOptions.Center, false);
        Stretch(continueLabel.rectTransform);
        continueLabel.rectTransform.offsetMin = new Vector2(16, 4);
        continueLabel.rectTransform.offsetMax = new Vector2(-16, -4);

        // Diğer ekranlar: tek satırda küçük yuvarlak ikon butonlar (isimler aynı kalır; rozet ve ekran bağlantıları ada göre bulunur).
        GameObject iconRow = NewObject("IconRow", left.transform);
        var iconRowLayout = iconRow.AddComponent<HorizontalLayoutGroup>();
        iconRowLayout.spacing = 16;
        iconRowLayout.childAlignment = TextAnchor.MiddleCenter;
        iconRowLayout.childControlWidth = true;
        iconRowLayout.childControlHeight = true;
        iconRowLayout.childForceExpandWidth = false;
        iconRowLayout.childForceExpandHeight = false;
        var iconRowLe = iconRow.AddComponent<LayoutElement>();
        iconRowLe.minHeight = iconRowLe.preferredHeight = 104;

        Button classes = AddIconMenuButton(iconRow.transform, "ClassesButton", "IconButton_Blue", "medal1.png", 104f);
        Button garage = AddIconMenuButton(iconRow.transform, "GarageButton", "IconButton_Yellow", "shoppingCart.png", 104f);
        Button achievements = AddIconMenuButton(iconRow.transform, "AchievementsButton", "IconButton_Blue", "trophy.png", 104f);
        Button leaderboard = AddIconMenuButton(iconRow.transform, "LeaderboardButton", "IconButton_Blue", "leaderboardsSimple.png", 104f);
        Button settings = AddIconMenuButton(iconRow.transform, "SettingsButton", "IconButton_Blue", "gear.png", 104f);

        // ── Alt orta: "Yakında" bildirimi ──
        GameObject toast = NewObject("Toast", root.transform);
        Anchor(Rect(toast), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 90), new Vector2(420, 84));
        AddPill(toast);
        var toastGroup = toast.AddComponent<CanvasGroup>();
        toastGroup.interactable = false;
        toastGroup.blocksRaycasts = false;
        TextMeshProUGUI toastText = AddText(toast.transform, "ToastText", _fontBold, "Coming Soon",
            24, 38, true, Color.white, TextAlignmentOptions.Center, false);
        Stretch(toastText.rectTransform);
        toastText.rectTransform.offsetMin = new Vector2(20, 8);
        toastText.rectTransform.offsetMax = new Vector2(-20, -8);
        toastText.gameObject.AddComponent<Localize>().SetKey("ui.coming_soon");

        // ── Sınıf ve seviye seçim ekranı (8.3): menünün üstünde durur, başta kapalıdır ──
        GameObject classesScreen = Instantiate(ClassSelectScreenBuilder.PrefabPath, root.transform);
        classesScreen.name = "ClassSelectScreen";
        Stretch(Rect(classesScreen));
        classesScreen.SetActive(false);

        // ── Ayarlar ekranı (8.4): menünün üstünde durur, başta kapalıdır ──
        GameObject settingsScreen = Instantiate(SettingsScreenBuilder.PrefabPath, root.transform);
        settingsScreen.name = "SettingsScreen";
        Stretch(Rect(settingsScreen));
        settingsScreen.SetActive(false);

        // ── Garaj ekranı (9.2): menünün üstünde durur, başta kapalıdır ──
        GameObject garageScreen = Instantiate(GarageScreenBuilder.PrefabPath, root.transform);
        garageScreen.name = "GarageScreen";
        Stretch(Rect(garageScreen));
        garageScreen.SetActive(false);

        // ── Referansları bağla ──
        var so = new SerializedObject(controller);
        so.FindProperty("playButton").objectReferenceValue = play;
        so.FindProperty("classesButton").objectReferenceValue = classes;
        so.FindProperty("garageButton").objectReferenceValue = garage;
        so.FindProperty("achievementsButton").objectReferenceValue = achievements;
        so.FindProperty("leaderboardButton").objectReferenceValue = leaderboard;
        so.FindProperty("settingsButton").objectReferenceValue = settings;
        so.FindProperty("classesScreen").objectReferenceValue = classesScreen;
        so.FindProperty("settingsScreen").objectReferenceValue = settingsScreen;
        so.FindProperty("garageScreen").objectReferenceValue = garageScreen;
        so.FindProperty("continueLabel").objectReferenceValue = continueLabel;
        so.FindProperty("starsText").objectReferenceValue = starsText;
        so.FindProperty("coinsText").objectReferenceValue = coinsText;
        so.FindProperty("toast").objectReferenceValue = toastGroup;
        so.ApplyModifiedPropertiesWithoutUndo();

        toast.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, ScreenPrefabPath);
        Object.DestroyImmediate(root);
    }

    private static TextMeshProUGUI AddStatPill(Transform parent, string name, string iconPath)
    {
        GameObject pill = NewObject(name, parent);
        AddPill(pill);
        var h = pill.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(22, 28, 10, 10);
        h.spacing = 12;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        GameObject icon = NewObject("Icon", pill.transform);
        var img = icon.AddComponent<Image>();
        img.sprite = LoadSprite(iconPath);
        img.color = GoldColor;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var iconLe = icon.AddComponent<LayoutElement>();
        iconLe.minWidth = iconLe.minHeight = 48;
        iconLe.preferredWidth = iconLe.preferredHeight = 48;

        TextMeshProUGUI text = AddText(pill.transform, "Value", _fontExtraBold, "0", 28, 38, false, Color.white,
            TextAlignmentOptions.MidlineLeft, false);
        var textLe = text.gameObject.AddComponent<LayoutElement>();
        textLe.minWidth = 60;
        textLe.minHeight = textLe.preferredHeight = 52;
        return text;
    }

    private static Button AddMenuButton(Transform parent, string name, string prefabName, string key, string iconFile, float height)
    {
        GameObject go = Instantiate(UIDir + prefabName + ".prefab", parent);
        go.name = name;

        var le = go.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;

        go.transform.Find("Content/Label").GetComponent<Localize>().SetKey(key);

        Transform iconTransform = go.transform.Find("Content/Icon");
        if (iconTransform != null && !string.IsNullOrEmpty(iconFile))
        {
            iconTransform.GetComponent<Image>().sprite = LoadSprite(Icons + iconFile);
            iconTransform.gameObject.SetActive(true);
        }

        return go.GetComponent<Button>();
    }

/// <summary>Yalnızca ikonlu yuvarlak buton (IconButton_*). Boyut ve ikon boyutu ayarlanır.</summary>
    private static Button AddIconMenuButton(Transform parent, string name, string prefabName, string iconFile, float size)
    {
        GameObject go = Instantiate(UIDir + prefabName + ".prefab", parent);
        go.name = name;

        Rect(go).sizeDelta = new Vector2(size, size);
        var le = go.GetComponent<LayoutElement>();
        le.minWidth = le.minHeight = size;
        le.preferredWidth = le.preferredHeight = size;

        Transform iconTransform = go.transform.Find("Icon");
        if (iconTransform != null)
        {
            iconTransform.GetComponent<Image>().sprite = LoadSprite(Icons + iconFile);
            Rect(iconTransform.gameObject).sizeDelta = new Vector2(size * 0.58f, size * 0.58f);
        }

        return go.GetComponent<Button>();
    }


    // ───────────────────────── 4) Game sahnesi ─────────────────────────

    private static void MigrateGameScene()
    {
        Scene game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        var manager = Object.FindFirstObjectByType<LevelManager>();
        if (manager == null)
        {
            Debug.LogError("[MainMenuBuilder] Game sahnesinde LevelManager bulunamadı.");
            return;
        }

        var so = new SerializedObject(manager);
        so.FindProperty("catalog").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LevelCatalog>(LevelCatalogPath);
        so.FindProperty("levels").arraySize = 0; // tek kaynak katalog
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(game);
        EditorSceneManager.SaveScene(game);
    }

    // ───────────────────────── 5) MainMenu sahnesi ─────────────────────────

    private static void BuildMenuScene()
    {
        // Game sahnesinin kopyası: ışık, gökyüzü, kamera ve URP ayarları birebir aynı kalır.
        Scene game = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(game, MenuScenePath, true);
        Scene menu = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);

        // Oyuna ait nesneleri çıkar.
        foreach (GameObject go in menu.GetRootGameObjects())
        {
            if (go.GetComponent<LevelManager>() != null || go.name == "UIRoot") Object.DestroyImmediate(go);
        }

        // Kamera: oyun kameraları kalkar, menü kamerası eklenir.
        Camera cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();

        var switcher = cam.GetComponent<CameraModeSwitcher>();
        if (switcher != null) Object.DestroyImmediate(switcher); // diğerlerini gerektirir, önce o gider
        var follow = cam.GetComponent<FollowCamera>();
        if (follow != null) Object.DestroyImmediate(follow);
        var topDown = cam.GetComponent<TopDownCamera>();
        if (topDown != null) Object.DestroyImmediate(topDown);
        var shake = cam.GetComponent<CameraShake>();
        if (shake != null) Object.DestroyImmediate(shake);

        cam.transform.position = CameraPosition;
        cam.transform.rotation = Quaternion.LookRotation(CameraLookAt - CameraPosition, Vector3.up);
        var rig = cam.gameObject.AddComponent<MenuCameraRig>();
        var rigSo = new SerializedObject(rig);
        rigSo.FindProperty("lookAtPoint").vector3Value = CameraLookAt;
        rigSo.ApplyModifiedPropertiesWithoutUndo();

        // Arka plan: oyun seviyesi (otopark, okul, ağaçlar, koniler, park halindeki araçlar).
        var backdropPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BackdropLevelPath);
        if (backdropPrefab == null)
        {
            Debug.LogError("[MainMenuBuilder] Arka plan seviyesi bulunamadı: " + BackdropLevelPath);
        }
        else
        {
            var backdrop = (GameObject)PrefabUtility.InstantiatePrefab(backdropPrefab, menu);
            backdrop.name = "MenuBackdrop";
        }

        // Seçili araç.
        var carObject = new GameObject("MenuCar");
        SceneManager.MoveGameObjectToScene(carObject, menu);
        carObject.transform.position = CarPosition;
        carObject.transform.rotation = Quaternion.Euler(0f, CarYaw, 0f);
        carObject.AddComponent<MenuCarDisplay>();

        // Arayüz.
        var uiRootPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(UIDir + "UIRoot.prefab");
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ScreenPrefabPath);
        if (uiRootPrefab == null || screenPrefab == null)
        {
            Debug.LogError("[MainMenuBuilder] UIRoot ya da MainMenuScreen prefab'ı bulunamadı.");
        }
        else
        {
            var uiRoot = (GameObject)PrefabUtility.InstantiatePrefab(uiRootPrefab, menu);
            var screen = (GameObject)PrefabUtility.InstantiatePrefab(screenPrefab, uiRoot.transform);
            Stretch((RectTransform)screen.transform);
        }

        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);
    }

    // ───────────────────────── 6) Bootstrap sahnesi ─────────────────────────

    private static void BuildBootstrapScene()
    {
        Scene bootstrap = EditorSceneManager.OpenScene(BootstrapScenePath, OpenSceneMode.Single);
        foreach (GameObject go in bootstrap.GetRootGameObjects()) Object.DestroyImmediate(go);

        // Yükleme anında siyah kare görünmesin: gökyüzü rengine yakın düz renkli kamera.
        var camObject = new GameObject("Main Camera") { tag = "MainCamera" };
        SceneManager.MoveGameObjectToScene(camObject, bootstrap);
        var cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.66f, 0.80f, 1f, 1f);
        cam.cullingMask = 0;
        camObject.AddComponent<UniversalAdditionalCameraData>();

        var loader = new GameObject("Bootstrap");
        SceneManager.MoveGameObjectToScene(loader, bootstrap);
        loader.AddComponent<BootstrapLoader>();

        EditorSceneManager.MarkSceneDirty(bootstrap);
        EditorSceneManager.SaveScene(bootstrap);
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    private static void AddPill(GameObject go)
    {
        var img = go.AddComponent<Image>();
        img.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        img.type = Image.Type.Sliced;
        img.color = PillColor;
        img.pixelsPerUnitMultiplier = 1f;
        img.raycastTarget = false;
    }

    private static GameObject Instantiate(string prefabPath, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new System.Exception("Prefab bulunamadı (önce UIPrefabBuilder çalışmalı): " + prefabPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(go, _scene);
        if (parent != null) go.transform.SetParent(parent, false);
        return go;
    }

    private static RectTransform Rect(GameObject go)
    {
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, TMP_FontAsset font, string text,
        float minSize, float maxSize, bool autoSize, Color color, TextAlignmentOptions alignment, bool wrap)
    {
        GameObject go = NewObject(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.raycastTarget = false;
        tmp.fontSize = maxSize;
        if (autoSize)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = minSize;
            tmp.fontSizeMax = maxSize;
        }
        return tmp;
    }

    private static Sprite LoadSprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[MainMenuBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
