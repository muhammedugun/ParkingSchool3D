using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Liderlik tablosu ekranı prefab'ını kurar: Assets/Prefabs/UI/LeaderboardScreen.prefab
/// Menü: Parking School > Menu > Build Leaderboard Screen (prefab only)
///
/// Prefab'ı üretir, metinleri yerelleştirme tablosuna yazar ve prefab'ı MainMenuScreen prefab'ındaki
/// MainMenuController.leaderboardScreen alanına bağlar. Tekrar çalıştırılabilir.
/// </summary>
public static class LeaderboardScreenBuilder
{
    public const string PrefabPath = "Assets/Prefabs/UI/LeaderboardScreen.prefab";
    private const string MainMenuPrefabPath = "Assets/Prefabs/UI/MainMenuScreen.prefab";
    private const string LocalizationTablePath = "Assets/Resources/Localization/LocalizationTable.asset";

    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string FontDir = "Assets/Fonts/";

    private static readonly Color DimColor = new Color(0.04f, 0.07f, 0.14f, 1f);
    private static readonly Color RowColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);
    private static readonly Color GoldColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color MutedText = new Color(0.78f, 0.84f, 0.95f, 1f);

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/Menu/Build Leaderboard Screen (prefab only)")]
    public static void BuildMenuItem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[LeaderboardScreenBuilder] Oyun çalışırken kurulamaz.");
            return;
        }

        BuildPrefab();
        AttachToMainMenuPrefab();
    }

    public static void BuildPrefab()
    {
        EnsureLocalization();
        LoadFonts();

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
        Debug.Log("[LeaderboardScreenBuilder] Liderlik ekranı hazır: " + PrefabPath);
    }

    /// <summary>Hazır prefab'ı MainMenuScreen prefab'ının içine koyar ve MainMenuController.leaderboardScreen alanına bağlar.</summary>
    public static void AttachToMainMenuPrefab()
    {
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (screenPrefab == null)
        {
            Debug.LogError("[LeaderboardScreenBuilder] Liderlik prefab'ı bulunamadı: " + PrefabPath);
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(MainMenuPrefabPath);
        try
        {
            var controller = contents.GetComponent<MainMenuController>();
            if (controller == null)
            {
                Debug.LogError("[LeaderboardScreenBuilder] MainMenuScreen prefab'ında MainMenuController bulunamadı.");
                return;
            }

            Transform old = contents.transform.Find("LeaderboardScreen");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(screenPrefab, contents.transform);
            instance.name = "LeaderboardScreen";
            Stretch((RectTransform)instance.transform);
            instance.SetActive(false);

            var so = new SerializedObject(controller);
            so.FindProperty("leaderboardScreen").objectReferenceValue = instance;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, MainMenuPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[LeaderboardScreenBuilder] Liderlik ekranı MainMenuScreen prefab'ına bağlandı.");
    }

    private static void LoadFonts()
    {
        _fontExtraBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-ExtraBold SDF.asset");
        _fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Bold SDF.asset");
        _fontMedium = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Medium SDF.asset");
    }

    // ───────────────────────── Yerelleştirme ─────────────────────────

    private static void EnsureLocalization()
    {
        var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(LocalizationTablePath);
        if (table == null)
        {
            Debug.LogError("[LeaderboardScreenBuilder] Yerelleştirme tablosu bulunamadı: " + LocalizationTablePath);
            return;
        }

        // Rusça metinler onaylandı.
        Add(table, "ui.leaderboard.login_prompt", "Liderlik tablosuna eklenmeniz için giriş yapın", "Sign in to be added to the leaderboard", "Войдите, чтобы попасть в таблицу лидеров");
        Add(table, "ui.leaderboard.login_button", "Giriş yap", "Sign in", "Войти");
        Add(table, "ui.leaderboard.loading", "Yükleniyor...", "Loading...", "Загрузка...");
        Add(table, "ui.leaderboard.unavailable", "Liderlik tablosu şu an kullanılamıyor", "The leaderboard is unavailable right now", "Таблица лидеров сейчас недоступна");
        Add(table, "ui.leaderboard.empty", "Henüz kayıt yok", "No entries yet", "Записей пока нет");
        Add(table, "ui.leaderboard.anonymous", "Gizli oyuncu", "Anonymous player", "Скрытый игрок");
        Add(table, "ui.leaderboard.you", "Sen", "You", "Вы");

        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    private static void Add(LocalizationTable table, string key, string tr, string en, string ru)
    {
        foreach (LocalizationTable.Entry e in table.entries)
        {
            if (e != null && e.key == key)
            {
                e.tr = tr;
                e.en = en;
                e.ru = ru;
                return;
            }
        }

        table.entries.Add(new LocalizationTable.Entry { key = key, tr = tr, en = en, ru = ru });
    }

    // ───────────────────────── Ekran ─────────────────────────

    private static void BuildScreen()
    {
        GameObject root = NewObject("LeaderboardScreen", null);
        Stretch(Rect(root));

        var dim = root.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;

        var screen = root.AddComponent<LeaderboardScreen>();

        // ── Üst çubuk: geri, başlık ──
        Button back = AddBackButton(root.transform);

        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Leaderboard",
            40, 68, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 100f));
        title.gameObject.AddComponent<Localize>().SetKey("ui.leaderboard");

        // ── Orta: kaydırılabilir liste ──
        GameObject scrollObject = NewObject("Scroll", root.transform);
        RectTransform scrollRectTransform = Rect(scrollObject);
        scrollRectTransform.anchorMin = new Vector2(0.5f, 0f);
        scrollRectTransform.anchorMax = new Vector2(0.5f, 1f);
        scrollRectTransform.pivot = new Vector2(0.5f, 0.5f);
        scrollRectTransform.sizeDelta = new Vector2(1100f, -400f);   // üstten 190, alttan 210 boşluk
        scrollRectTransform.anchoredPosition = new Vector2(0f, 10f);

        var scrollSurface = scrollObject.AddComponent<Image>();
        scrollSurface.color = new Color(0f, 0f, 0f, 0f);
        scrollSurface.raycastTarget = true;

        GameObject viewport = NewObject("Viewport", scrollObject.transform);
        Stretch(Rect(viewport));
        viewport.AddComponent<RectMask2D>();

        GameObject content = NewObject("Content", viewport.transform);
        RectTransform contentRect = Rect(content);
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;

        var contentLayout = content.AddComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 12;
        contentLayout.padding = new RectOffset(0, 0, 4, 4);
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;
        var contentFitter = content.AddComponent<ContentSizeFitter>();
        contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        LeaderboardRowView rowTemplate = BuildRowTemplate(content.transform);

        var scrollRect = scrollObject.AddComponent<ScrollRect>();
        scrollRect.viewport = Rect(viewport);
        scrollRect.content = contentRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.135f;
        scrollRect.scrollSensitivity = 45f;

        // Durum metni (yükleniyor / kullanılamıyor / boş): listenin ortasında.
        TextMeshProUGUI status = AddText(scrollObject.transform, "StatusText", _fontMedium, "Loading...",
            22, 34, true, MutedText, TextAlignmentOptions.Center, true);
        Stretch(status.rectTransform);
        status.rectTransform.offsetMin = new Vector2(40f, 40f);
        status.rectTransform.offsetMax = new Vector2(-40f, -40f);

        // ── Alt: giriş uyarısı ve "Giriş yap" butonu ──
        GameObject loginPanel = NewObject("LoginPanel", root.transform);
        Anchor(Rect(loginPanel), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(1100f, 120f));
        var loginPanelImage = loginPanel.AddComponent<Image>();
        loginPanelImage.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        loginPanelImage.type = Image.Type.Sliced;
        loginPanelImage.color = RowColor;
        loginPanelImage.pixelsPerUnitMultiplier = 1f;
        loginPanelImage.raycastTarget = false;

        var loginLayout = loginPanel.AddComponent<HorizontalLayoutGroup>();
        loginLayout.padding = new RectOffset(30, 20, 14, 18);
        loginLayout.spacing = 24;
        loginLayout.childAlignment = TextAnchor.MiddleLeft;
        loginLayout.childControlWidth = true;
        loginLayout.childControlHeight = true;
        loginLayout.childForceExpandWidth = false;
        loginLayout.childForceExpandHeight = false;

        TextMeshProUGUI loginText = AddText(loginPanel.transform, "LoginText", _fontBold, "Sign in to be added to the leaderboard",
            18, 26, true, Color.white, TextAlignmentOptions.MidlineLeft, true);
        var loginTextLe = loginText.gameObject.AddComponent<LayoutElement>();
        loginTextLe.flexibleWidth = 1;
        loginTextLe.minHeight = loginTextLe.preferredHeight = 80;
        loginText.gameObject.AddComponent<Localize>().SetKey("ui.leaderboard.login_prompt");

        GameObject loginButtonObject = Instantiate(UIDir + "Button_Green.prefab", loginPanel.transform);
        loginButtonObject.name = "LoginButton";
        var loginButtonLe = loginButtonObject.GetComponent<LayoutElement>();
        if (loginButtonLe == null) loginButtonLe = loginButtonObject.AddComponent<LayoutElement>();
        loginButtonLe.minWidth = 300;
        loginButtonLe.preferredWidth = 340;
        loginButtonLe.minHeight = loginButtonLe.preferredHeight = 84;
        loginButtonLe.flexibleWidth = 0;
        Transform loginLabelTransform = loginButtonObject.transform.Find("Content/Label");
        var loginLocalize = loginLabelTransform.GetComponent<Localize>();
        if (loginLocalize == null) loginLocalize = loginLabelTransform.gameObject.AddComponent<Localize>();
        loginLocalize.SetKey("ui.leaderboard.login_button");
        Transform loginIconTransform = loginButtonObject.transform.Find("Content/Icon");
        if (loginIconTransform != null) loginIconTransform.gameObject.SetActive(false);

        // ── Referansları bağla ──
        var so = new SerializedObject(screen);
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("scrollRect").objectReferenceValue = scrollRect;
        so.FindProperty("rowContainer").objectReferenceValue = contentRect;
        so.FindProperty("rowTemplate").objectReferenceValue = rowTemplate;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("loginPanel").objectReferenceValue = loginPanel;
        so.FindProperty("loginButton").objectReferenceValue = loginButtonObject.GetComponent<Button>();
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Parçalar ─────────────────────────

    /// <summary>Satır şablonu: sıra, oyuncu adı, yıldız ikonu ve yıldız sayısı.</summary>
    private static LeaderboardRowView BuildRowTemplate(Transform parent)
    {
        GameObject row = NewObject("RowTemplate", parent);

        var background = row.AddComponent<Image>();
        background.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        background.type = Image.Type.Sliced;
        background.color = RowColor;
        background.pixelsPerUnitMultiplier = 1f;
        background.raycastTarget = true; // fare tekerleği ve sürükleme listeye iletilsin

        var rowLe = row.AddComponent<LayoutElement>();
        rowLe.minHeight = rowLe.preferredHeight = 88;

        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.padding = new RectOffset(32, 32, 10, 14);
        rowLayout.spacing = 20;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        TextMeshProUGUI rankText = AddText(row.transform, "Rank", _fontExtraBold, "1",
            20, 34, true, GoldColor, TextAlignmentOptions.MidlineLeft, false);
        var rankLe = rankText.gameObject.AddComponent<LayoutElement>();
        rankLe.minWidth = rankLe.preferredWidth = 90;
        rankLe.minHeight = rankLe.preferredHeight = 56;

        TextMeshProUGUI nameText = AddText(row.transform, "Name", _fontBold, "Player",
            18, 30, true, Color.white, TextAlignmentOptions.MidlineLeft, false);
        var nameLe = nameText.gameObject.AddComponent<LayoutElement>();
        nameLe.flexibleWidth = 1;
        nameLe.minWidth = 200;
        nameLe.minHeight = nameLe.preferredHeight = 56;

        GameObject star = NewObject("Star", row.transform);
        var starImage = star.AddComponent<Image>();
        starImage.sprite = LoadSprite(Icons + "star.png");
        starImage.color = GoldColor;
        starImage.preserveAspect = true;
        starImage.raycastTarget = false;
        var starLe = star.AddComponent<LayoutElement>();
        starLe.minWidth = starLe.minHeight = 44;
        starLe.preferredWidth = starLe.preferredHeight = 44;

        TextMeshProUGUI scoreText = AddText(row.transform, "Score", _fontExtraBold, "0",
            20, 34, true, Color.white, TextAlignmentOptions.MidlineRight, false);
        var scoreLe = scoreText.gameObject.AddComponent<LayoutElement>();
        scoreLe.minWidth = scoreLe.preferredWidth = 120;
        scoreLe.minHeight = scoreLe.preferredHeight = 56;

        var view = row.AddComponent<LeaderboardRowView>();
        var so = new SerializedObject(view);
        so.FindProperty("background").objectReferenceValue = background;
        so.FindProperty("rankText").objectReferenceValue = rankText;
        so.FindProperty("nameText").objectReferenceValue = nameText;
        so.FindProperty("scoreText").objectReferenceValue = scoreText;
        so.FindProperty("starIcon").objectReferenceValue = star;
        so.ApplyModifiedPropertiesWithoutUndo();

        row.SetActive(false);
        return view;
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

    // ───────────────────────── Yardımcılar ─────────────────────────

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
        if (sprite == null) Debug.LogWarning("[LeaderboardScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
