using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 8.3: Sınıf ve seviye seçim ekranı prefab'ını kurar: Assets/Prefabs/UI/ClassSelectScreen.prefab
/// Menü: Parking School > Menu > Build Class Select Screen (prefab only)
///
/// Ekran, ana menü prefab'ına <see cref="MainMenuBuilder"/> tarafından bağlanır (Build Main Menu (all) bunu çağırır);
/// bu menü komutu yalnızca prefab'ı yeniden üretir. Prefab'ın içi kodla doldurulan şablonlar içerir:
/// sınıf kartı ve seviye kutusu şablonları pasiftir, <see cref="ClassSelectScreen"/> bunları çoğaltır.
/// Tekrar çalıştırılabilir (hepsi baştan kurulur).
/// </summary>
public static class ClassSelectScreenBuilder
{
    public const string PrefabPath = "Assets/Prefabs/UI/ClassSelectScreen.prefab";

    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string FontDir = "Assets/Fonts/";
    private const string ButtonSpriteName = "Default/button_rectangle_depth_gradient.png";
    // Gri paketin gradient sprite'ı projede Sprite olarak import edilmemiş; projede zaten kullanılan düz gri sprite kullanılır (kilitli görünüm).
    private const string GreySpritePath = UIPack + "Grey/Default/button_rectangle_depth_flat.png";
    private const string TablePath = "Assets/Resources/Localization/LocalizationTable.asset";

    private static readonly Color DimColor = new Color(0.03f, 0.06f, 0.13f, 0.90f);
    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.85f);
    private static readonly Color GoldColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color DimGold = new Color(1f, 1f, 1f, 0.40f);

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/Menu/Build Class Select Screen (prefab only)")]
    public static void BuildMenuItem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[ClassSelectScreenBuilder] Oyun çalışırken kurulamaz.");
            return;
        }

        BuildPrefab();
    }

    /// <summary>Yerelleştirme anahtarlarını ekler ve prefab'ı üretir. <see cref="MainMenuBuilder.BuildAll"/> da bunu çağırır.</summary>
    public static void BuildPrefab()
    {
        EnsureLocalization();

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
        Debug.Log("[ClassSelectScreenBuilder] Sınıf seçim ekranı hazır: " + PrefabPath);
    }

    // ───────────────────────── Yerelleştirme ─────────────────────────

    private static void EnsureLocalization()
    {
        var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(TablePath);
        if (table == null)
        {
            Debug.LogError("[ClassSelectScreenBuilder] LocalizationTable bulunamadı.");
            return;
        }

        AddEntry(table, "ui.levels_done", "{0}/{1} seviye", "{0}/{1} levels", "{0}/{1} уровней");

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

    // ───────────────────────── Ekran ─────────────────────────

    private static void BuildScreen()
    {
        GameObject root = NewObject("ClassSelectScreen", null);
        Stretch(Rect(root));

        // Menünün üstünü kaplayan koyu perde; arkadaki butonlara tıklamayı da engeller.
        var dim = root.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;

        var screen = root.AddComponent<ClassSelectScreen>();

        // ── Üst çubuk: geri, başlık, özet ──
        Button back = AddBackButton(root.transform);

        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Classes",
            40, 68, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 100f));

        GameObject summary = NewObject("Summary", root.transform);
        Anchor(Rect(summary), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -35f), new Vector2(420f, 84f));
        AddPill(summary);
        var summaryLayout = summary.AddComponent<HorizontalLayoutGroup>();
        summaryLayout.padding = new RectOffset(24, 28, 10, 10);
        summaryLayout.spacing = 14;
        summaryLayout.childAlignment = TextAnchor.MiddleCenter;
        summaryLayout.childControlWidth = true;
        summaryLayout.childControlHeight = true;
        summaryLayout.childForceExpandWidth = false;
        summaryLayout.childForceExpandHeight = false;
        Image summaryBadge = AddLayoutIcon(summary.transform, "BadgeIcon", Icons + "medal1.png", DimGold, 56);
        AddLayoutIcon(summary.transform, "StarIcon", Icons + "star.png", GoldColor, 48);
        TextMeshProUGUI summaryStars = AddText(summary.transform, "StarsValue", _fontExtraBold, "0/60",
            26, 34, false, Color.white, TextAlignmentOptions.MidlineLeft, false);
        var summaryTextLe = summaryStars.gameObject.AddComponent<LayoutElement>();
        summaryTextLe.minWidth = 110;
        summaryTextLe.minHeight = summaryTextLe.preferredHeight = 52;

        // ── Sınıf listesi ──
        GameObject classView = NewObject("ClassView", root.transform);
        Stretch(Rect(classView));
        Rect(classView).offsetMin = new Vector2(80f, 60f);
        Rect(classView).offsetMax = new Vector2(-80f, -160f);

        GameObject classContainer = NewObject("ClassContainer", classView.transform);
        Stretch(Rect(classContainer));
        var classLayout = classContainer.AddComponent<HorizontalLayoutGroup>();
        classLayout.spacing = 30;
        classLayout.childAlignment = TextAnchor.MiddleCenter;
        classLayout.childControlWidth = true;
        classLayout.childControlHeight = true;
        classLayout.childForceExpandWidth = false;
        classLayout.childForceExpandHeight = false;

        // ── Seviye listesi ──
        GameObject levelView = NewObject("LevelView", root.transform);
        Stretch(Rect(levelView));
        Rect(levelView).offsetMin = new Vector2(80f, 60f);
        Rect(levelView).offsetMax = new Vector2(-80f, -160f);

        GameObject levelContainer = NewObject("LevelContainer", levelView.transform);
        Anchor(Rect(levelContainer), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1292f, 800f));
        var grid = levelContainer.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(236f, 180f);
        grid.spacing = new Vector2(28f, 24f);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;

        // ── Şablonlar (pasif) ──
        ClassCardView cardTemplate = BuildClassCardTemplate(root.transform);
        LevelSlotView slotTemplate = BuildLevelSlotTemplate(root.transform);

        // ── Referansları bağla ──
        var so = new SerializedObject(screen);
        so.FindProperty("classView").objectReferenceValue = classView;
        so.FindProperty("classContainer").objectReferenceValue = classContainer.transform;
        so.FindProperty("levelView").objectReferenceValue = levelView;
        so.FindProperty("levelContainer").objectReferenceValue = levelContainer.transform;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("summary").objectReferenceValue = summary;
        so.FindProperty("summaryBadgeIcon").objectReferenceValue = summaryBadge;
        so.FindProperty("summaryStarsText").objectReferenceValue = summaryStars;
        so.FindProperty("classCardTemplate").objectReferenceValue = cardTemplate;
        so.FindProperty("levelSlotTemplate").objectReferenceValue = slotTemplate;
        so.FindProperty("spriteBlue").objectReferenceValue = LoadSprite(UIPack + "Blue/" + ButtonSpriteName);
        so.FindProperty("spriteGreen").objectReferenceValue = LoadSprite(UIPack + "Green/" + ButtonSpriteName);
        so.FindProperty("spriteYellow").objectReferenceValue = LoadSprite(UIPack + "Yellow/" + ButtonSpriteName);
        so.FindProperty("spriteGrey").objectReferenceValue = LoadSprite(GreySpritePath);
        so.ApplyModifiedPropertiesWithoutUndo();

        cardTemplate.gameObject.SetActive(false);
        slotTemplate.gameObject.SetActive(false);
        levelView.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }

    private static Button AddBackButton(Transform parent)
    {
        GameObject go = Instantiate(UIDir + "Button_Blue.prefab", parent);
        go.name = "BackButton";
        Anchor(Rect(go), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -35f), new Vector2(280f, 84f));

        go.transform.Find("Content/Label").GetComponent<Localize>().SetKey("ui.back");

        Transform iconTransform = go.transform.Find("Content/Icon");
        if (iconTransform != null)
        {
            iconTransform.GetComponent<Image>().sprite = LoadSprite(Icons + "previous.png");
            iconTransform.gameObject.SetActive(true);
        }

        return go.GetComponent<Button>();
    }

    // ───────────────────────── Sınıf kartı şablonu ─────────────────────────

    private static ClassCardView BuildClassCardTemplate(Transform parent)
    {
        GameObject go = NewObject("ClassCardTemplate", parent);
        Rect(go).sizeDelta = new Vector2(320f, 520f);

        Image bg = AddButtonBackground(go);
        Button button = go.AddComponent<Button>();
        ConfigureButton(button, bg);
        var le = go.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = 320;
        le.minHeight = le.preferredHeight = 520;

        var view = go.AddComponent<ClassCardView>();

        // Başlık
        TextMeshProUGUI title = AddText(go.transform, "Title", _fontExtraBold, "Class 1",
            34, 52, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(0f, 76f));
        title.rectTransform.anchorMin = new Vector2(0f, 1f);
        title.rectTransform.anchorMax = new Vector2(1f, 1f);
        title.rectTransform.offsetMin = new Vector2(16f, -98f);
        title.rectTransform.offsetMax = new Vector2(-16f, -22f);

        // Rozet (madalya) ve üstündeki kilit
        Image badge = AddIcon(go.transform, "BadgeIcon", Icons + "medal1.png", DimGold);
        Anchor(badge.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 190f));

        Image lockIcon = AddIcon(go.transform, "LockIcon", Icons + "locked.png", Color.white);
        Anchor(lockIcon.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));

        // Biten seviye sayısı
        TextMeshProUGUI progress = AddText(go.transform, "Progress", _fontMedium, "0/20",
            22, 32, true, new Color(0.92f, 0.95f, 1f), TextAlignmentOptions.Center, false);
        Stretch(progress.rectTransform);
        progress.rectTransform.anchorMin = new Vector2(0f, 0.15f);
        progress.rectTransform.anchorMax = new Vector2(1f, 0.26f);
        progress.rectTransform.offsetMin = new Vector2(16f, 0f);
        progress.rectTransform.offsetMax = new Vector2(-16f, 0f);

        // Yıldız satırı
        GameObject starsRow = NewObject("StarsRow", go.transform);
        Stretch(Rect(starsRow));
        Rect(starsRow).anchorMin = new Vector2(0f, 0.03f);
        Rect(starsRow).anchorMax = new Vector2(1f, 0.14f);
        Rect(starsRow).offsetMin = new Vector2(16f, 0f);
        Rect(starsRow).offsetMax = new Vector2(-16f, 0f);
        var rowLayout = starsRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 10;
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;
        AddLayoutIcon(starsRow.transform, "StarIcon", Icons + "star.png", GoldColor, 40);
        TextMeshProUGUI starsText = AddText(starsRow.transform, "StarsValue", _fontBold, "0/60",
            24, 32, false, Color.white, TextAlignmentOptions.MidlineLeft, false);
        var starsTextLe = starsText.gameObject.AddComponent<LayoutElement>();
        starsTextLe.minWidth = 90;
        starsTextLe.minHeight = starsTextLe.preferredHeight = 44;

        // "Yakında" yazısı (içeriği olmayan sınıf)
        TextMeshProUGUI soon = AddText(go.transform, "SoonText", _fontBold, "Coming Soon",
            24, 36, true, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Center, true);
        soon.rectTransform.anchorMin = new Vector2(0f, 0.03f);
        soon.rectTransform.anchorMax = new Vector2(1f, 0.26f);
        soon.rectTransform.offsetMin = new Vector2(16f, 0f);
        soon.rectTransform.offsetMax = new Vector2(-16f, 0f);
        soon.gameObject.AddComponent<Localize>().SetKey("ui.coming_soon");

        var so = new SerializedObject(view);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("background").objectReferenceValue = bg;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("badgeIcon").objectReferenceValue = badge;
        so.FindProperty("lockIcon").objectReferenceValue = lockIcon;
        so.FindProperty("progressText").objectReferenceValue = progress;
        so.FindProperty("starsRow").objectReferenceValue = starsRow;
        so.FindProperty("starsText").objectReferenceValue = starsText;
        so.FindProperty("soonText").objectReferenceValue = soon.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();

        return view;
    }

    // ───────────────────────── Seviye kutusu şablonu ─────────────────────────

    private static LevelSlotView BuildLevelSlotTemplate(Transform parent)
    {
        GameObject go = NewObject("LevelSlotTemplate", parent);
        Rect(go).sizeDelta = new Vector2(236f, 180f);

        Image bg = AddButtonBackground(go);
        Button button = go.AddComponent<Button>();
        ConfigureButton(button, bg);

        var view = go.AddComponent<LevelSlotView>();

        // Numara
        TextMeshProUGUI number = AddText(go.transform, "Number", _fontExtraBold, "1",
            40, 76, true, Color.white, TextAlignmentOptions.Center, false);
        number.rectTransform.anchorMin = new Vector2(0f, 0.36f);
        number.rectTransform.anchorMax = new Vector2(1f, 1f);
        number.rectTransform.offsetMin = new Vector2(48f, 0f);
        number.rectTransform.offsetMax = new Vector2(-48f, -8f);

        // Yıldızlar (alt orta)
        GameObject starsRow = NewObject("Stars", go.transform);
        Anchor(Rect(starsRow), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(180f, 52f));
        var layout = starsRow.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var starImages = new Image[3];
        for (int i = 0; i < 3; i++)
            starImages[i] = AddLayoutIcon(starsRow.transform, "Star" + (i + 1), Icons + "star.png", GoldColor, 48);

        // Kilit (sağ üst) ve sınav kupası (sol üst)
        Image lockIcon = AddIcon(go.transform, "LockIcon", Icons + "locked.png", Color.white);
        Anchor(lockIcon.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(44f, 44f));

        Image examIcon = AddIcon(go.transform, "ExamIcon", Icons + "trophy.png", GoldColor);
        Anchor(examIcon.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(46f, 46f));

        var so = new SerializedObject(view);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("background").objectReferenceValue = bg;
        so.FindProperty("numberText").objectReferenceValue = number;
        so.FindProperty("lockIcon").objectReferenceValue = lockIcon;
        so.FindProperty("examIcon").objectReferenceValue = examIcon;
        SerializedProperty starsProp = so.FindProperty("stars");
        starsProp.arraySize = 3;
        for (int i = 0; i < 3; i++) starsProp.GetArrayElementAtIndex(i).objectReferenceValue = starImages[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        return view;
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    private static Image AddButtonBackground(GameObject go)
    {
        var img = go.AddComponent<Image>();
        img.sprite = LoadSprite(GreySpritePath);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.pixelsPerUnitMultiplier = 1f;
        img.raycastTarget = true;
        return img;
    }

    private static void ConfigureButton(Button button, Graphic target)
    {
        button.targetGraphic = target;
        button.transition = Selectable.Transition.ColorTint;

        var navigation = new Navigation { mode = Navigation.Mode.None };
        button.navigation = navigation;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.selectedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        colors.disabledColor = Color.white; // Kilitli kutu zaten gri sprite ile çiziliyor, ayrıca solmasın.
        colors.fadeDuration = 0.1f;
        button.colors = colors;
    }

    private static Image AddIcon(Transform parent, string name, string spritePath, Color color)
    {
        GameObject go = NewObject(name, parent);
        var img = go.AddComponent<Image>();
        img.sprite = LoadSprite(spritePath);
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private static Image AddLayoutIcon(Transform parent, string name, string spritePath, Color color, float size)
    {
        Image img = AddIcon(parent, name, spritePath, color);
        var le = img.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.minHeight = size;
        le.preferredWidth = le.preferredHeight = size;
        return img;
    }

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
        if (sprite == null) Debug.LogWarning("[ClassSelectScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
