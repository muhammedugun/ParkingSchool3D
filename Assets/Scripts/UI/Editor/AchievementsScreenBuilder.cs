using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 9.3: Başarımlar ekranı prefab'ını kurar: Assets/Prefabs/UI/AchievementsScreen.prefab
/// Menü: Parking School > Menu > Build Achievements Screen (prefab only)
///
/// Bu menü komutu prefab'ı üretir, başarım metinlerini yerelleştirme tablosuna yazar ve prefab'ı mevcut MainMenuScreen
/// prefab'ına bağlar (varsa eskisinin yerine koyar); MainMenu sahnesini yeniden kurmaz. <see cref="MainMenuBuilder.BuildAll"/>
/// da "Build Main Menu (all)" sırasında aynı işi yapar. Tekrar çalıştırılabilir.
///
/// Ekran: koyu perde, sol üstte Geri, üstte başlık ve "x / y açıldı" özeti, sağ üstte para; ortada kaydırılabilir başarım
/// listesi (satır şablonundan çalışma anında üretilir), altta "Hepsini Al" butonu.
/// Ana menüdeki Başarımlar butonuna, ödülü alınmayı bekleyen başarım sayısını gösteren bir rozet eklenir.
/// </summary>
public static class AchievementsScreenBuilder
{
    public const string PrefabPath = "Assets/Prefabs/UI/AchievementsScreen.prefab";
    private const string MainMenuPrefabPath = "Assets/Prefabs/UI/MainMenuScreen.prefab";
    private const string LocalizationTablePath = "Assets/Resources/Localization/LocalizationTable.asset";

    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string CoinIconPath = "Assets/ThirdParty/Kenney/GameIconsExpansion/PNG/White/2x/coin.png";
    private const string FontDir = "Assets/Fonts/";
    private const string RoundSpriteName = "Default/button_round_depth_gradient.png";

    private static readonly Color DimColor = new Color(0.04f, 0.07f, 0.14f, 1f);
    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.85f);
    private static readonly Color RowColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);
    private static readonly Color GoldColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color BarBackColor = new Color(0.04f, 0.07f, 0.14f, 0.95f);
    private static readonly Color BarFillColor = new Color(0.30f, 0.85f, 0.45f, 1f);
    private static readonly Color MutedText = new Color(0.78f, 0.84f, 0.95f, 1f);

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/Menu/Build Achievements Screen (prefab only)")]
    public static void BuildMenuItem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[AchievementsScreenBuilder] Oyun çalışırken kurulamaz.");
            return;
        }

        BuildPrefab();
        AttachToMainMenuPrefab();
    }

    /// <summary>Başarımlar ekranı prefab'ını üretir. <see cref="MainMenuBuilder.BuildAll"/> da bunu çağırır.</summary>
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
        Debug.Log("[AchievementsScreenBuilder] Başarımlar ekranı hazır: " + PrefabPath);
    }

    /// <summary>
    /// Hazır prefab'ı mevcut MainMenuScreen prefab'ının içine koyar, MainMenuController.achievementsScreen alanına bağlar
    /// ve Başarımlar butonuna ödül rozetini ekler.
    /// </summary>
    public static void AttachToMainMenuPrefab()
    {
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (screenPrefab == null)
        {
            Debug.LogError("[AchievementsScreenBuilder] Başarımlar prefab'ı bulunamadı: " + PrefabPath);
            return;
        }

        LoadFonts();

        GameObject contents = PrefabUtility.LoadPrefabContents(MainMenuPrefabPath);
        try
        {
            var controller = contents.GetComponent<MainMenuController>();
            if (controller == null)
            {
                Debug.LogError("[AchievementsScreenBuilder] MainMenuScreen prefab'ında MainMenuController bulunamadı.");
                return;
            }

            Transform old = contents.transform.Find("AchievementsScreen");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(screenPrefab, contents.transform);
            instance.name = "AchievementsScreen";
            Stretch((RectTransform)instance.transform);
            instance.SetActive(false);

            // Rozet: Başarımlar butonunun sağ üst köşesinde, ödülü alınmayı bekleyen başarım sayısı.
            GameObject badge = null;
            TextMeshProUGUI badgeText = null;
            Transform button = FindDeep(contents.transform, "AchievementsButton");
            if (button != null)
            {
                Transform oldBadge = button.Find("Badge");
                if (oldBadge != null) Object.DestroyImmediate(oldBadge.gameObject);

                badge = new GameObject("Badge", typeof(RectTransform));
                badge.transform.SetParent(button, false);
                var badgeRect = (RectTransform)badge.transform;
                Anchor(badgeRect, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-18f, -6f), new Vector2(54f, 54f));

                var badgeImage = badge.AddComponent<Image>();
                badgeImage.sprite = LoadSprite(UIPack + "Red/" + RoundSpriteName);
                badgeImage.raycastTarget = false;

                GameObject textObject = new GameObject("Count", typeof(RectTransform));
                textObject.transform.SetParent(badge.transform, false);
                badgeText = textObject.AddComponent<TextMeshProUGUI>();
                badgeText.font = _fontExtraBold;
                badgeText.text = "1";
                badgeText.color = Color.white;
                badgeText.alignment = TextAlignmentOptions.Center;
                badgeText.raycastTarget = false;
                badgeText.textWrappingMode = TextWrappingModes.NoWrap;
                badgeText.enableAutoSizing = true;
                badgeText.fontSizeMin = 16f;
                badgeText.fontSizeMax = 30f;
                Stretch(badgeText.rectTransform);
                badgeText.rectTransform.offsetMin = new Vector2(4f, 8f);
                badgeText.rectTransform.offsetMax = new Vector2(-4f, 0f);

                badge.SetActive(false);
            }
            else
            {
                Debug.LogWarning("[AchievementsScreenBuilder] AchievementsButton bulunamadı; rozet eklenmedi.");
            }

            var so = new SerializedObject(controller);
            so.FindProperty("achievementsScreen").objectReferenceValue = instance;
            so.FindProperty("achievementsBadge").objectReferenceValue = badge;
            so.FindProperty("achievementsBadgeText").objectReferenceValue = badgeText;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, MainMenuPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[AchievementsScreenBuilder] Başarımlar ekranı MainMenuScreen prefab'ına bağlandı.");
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
            Debug.LogError("[AchievementsScreenBuilder] Yerelleştirme tablosu bulunamadı: " + LocalizationTablePath);
            return;
        }

        // Ekran metinleri
        Add(table, "ui.achievements.unlocked_count", "{0} / {1} başarım açıldı", "{0} / {1} unlocked", "Открыто: {0} / {1}");
        Add(table, "ui.achievements.claim_reward", "Al  +{0}", "Claim  +{0}", "Забрать  +{0}");
        Add(table, "ui.achievements.claimed", "Alındı", "Claimed", "Получено");
        Add(table, "ui.achievements.claim_all", "Hepsini Al", "Claim All", "Забрать всё");
        Add(table, "ui.achievements.claim_all_reward", "Hepsini Al  +{0}", "Claim All  +{0}", "Забрать всё  +{0}");

        // Başarım adları ve açıklamaları (kimlikler Achievements.Build ile aynı olmalı)
        AddAchievement(table, "levels_1",
            "İlk Park", "First Park", "Первая парковка",
            "Bir seviyeyi tamamla", "Complete a level", "Пройди один уровень");
        AddAchievement(table, "levels_10",
            "Çırak Sürücü", "Apprentice Driver", "Ученик-водитель",
            "10 seviye tamamla", "Complete 10 levels", "Пройди 10 уровней");
        AddAchievement(table, "levels_25",
            "Deneyimli Sürücü", "Experienced Driver", "Опытный водитель",
            "25 seviye tamamla", "Complete 25 levels", "Пройди 25 уровней");

        AddAchievement(table, "flawless_1",
            "Tertemiz Park", "Spotless Park", "Чистая парковка",
            "Bir seviyeyi hiç çarpmadan bitir", "Finish a level without a single collision", "Пройди уровень без единого столкновения");
        AddAchievement(table, "flawless_10",
            "Kusursuz Sürücü", "Flawless Driver", "Безупречный водитель",
            "10 seviyeyi hiç çarpmadan bitir", "Finish 10 levels without a single collision", "Пройди 10 уровней без единого столкновения");
        AddAchievement(table, "flawless_25",
            "Park Ustası", "Parking Master", "Мастер парковки",
            "25 seviyeyi hiç çarpmadan bitir", "Finish 25 levels without a single collision", "Пройди 25 уровней без единого столкновения");

        AddAchievement(table, "stars_30",
            "Yıldız Avcısı", "Star Hunter", "Охотник за звёздами",
            "Toplam 30 yıldız topla", "Collect 30 stars in total", "Собери 30 звёзд");
        AddAchievement(table, "stars_75",
            "Yıldız Koleksiyoncusu", "Star Collector", "Коллекционер звёзд",
            "Toplam 75 yıldız topla", "Collect 75 stars in total", "Собери 75 звёзд");

        AddAchievement(table, "cars_2",
            "Garaj Sahibi", "Garage Owner", "Владелец гаража",
            "2 araca sahip ol", "Own 2 cars", "Владей двумя машинами");
        AddAchievement(table, "cars_3",
            "Araç Koleksiyoncusu", "Car Collector", "Коллекционер машин",
            "3 araca sahip ol", "Own 3 cars", "Владей тремя машинами");

        for (int c = 1; c <= Achievements.MaxClasses; c++)
        {
            AddAchievement(table, "class_" + c,
                "Sınıf " + c + " Rozeti", "Class " + c + " Badge", "Значок класса " + c,
                "Sınıf " + c + " sınavını geç", "Pass the Class " + c + " exam", "Сдай экзамен класса " + c);
        }

        EditorUtility.SetDirty(table);
        AssetDatabase.SaveAssets();
    }

    private static void AddAchievement(LocalizationTable table, string id,
        string nameTr, string nameEn, string nameRu, string descTr, string descEn, string descRu)
    {
        Add(table, "ach." + id + ".name", nameTr, nameEn, nameRu);
        Add(table, "ach." + id + ".desc", descTr, descEn, descRu);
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
        GameObject root = NewObject("AchievementsScreen", null);
        Stretch(Rect(root));

        // Menünün üstünü kaplayan koyu perde; arkadaki butonlara tıklamayı da engeller.
        var dim = root.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;

        var screen = root.AddComponent<AchievementsScreen>();

        // ── Üst çubuk: geri, başlık, özet, para ──
        Button back = AddBackButton(root.transform);

        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Achievements",
            40, 68, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 100f));
        title.gameObject.AddComponent<Localize>().SetKey("ui.achievements");

        TextMeshProUGUI summary = AddText(root.transform, "Summary", _fontMedium, "0 / 0",
            18, 26, true, MutedText, TextAlignmentOptions.Center, false);
        Anchor(summary.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(700f, 40f));

        TextMeshProUGUI coinsText = AddCoinPill(root.transform);

        // ── Orta: kaydırılabilir liste ──
        GameObject scrollObject = NewObject("Scroll", root.transform);
        RectTransform scrollRectTransform = Rect(scrollObject);
        scrollRectTransform.anchorMin = new Vector2(0.5f, 0f);
        scrollRectTransform.anchorMax = new Vector2(0.5f, 1f);
        scrollRectTransform.pivot = new Vector2(0.5f, 0.5f);
        scrollRectTransform.sizeDelta = new Vector2(1560f, -340f);   // üstten 190, alttan 150 boşluk
        scrollRectTransform.anchoredPosition = new Vector2(0f, -20f);

        // Boş alanda da sürüklemeyi ve fare tekerleğini yakalayan görünmez yüzey.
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
        contentLayout.spacing = 14;
        contentLayout.padding = new RectOffset(0, 0, 4, 4);
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;
        var contentFitter = content.AddComponent<ContentSizeFitter>();
        contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        AchievementRowView rowTemplate = BuildRowTemplate(content.transform);

        // Fare kullananlar için kaydırma çubuğu (dar, sağda).
        GameObject scrollbarObject = NewObject("Scrollbar", scrollObject.transform);
        RectTransform scrollbarRect = Rect(scrollbarObject);
        scrollbarRect.anchorMin = new Vector2(1f, 0f);
        scrollbarRect.anchorMax = new Vector2(1f, 1f);
        scrollbarRect.pivot = new Vector2(1f, 0.5f);
        scrollbarRect.sizeDelta = new Vector2(16f, 0f);
        scrollbarRect.anchoredPosition = new Vector2(38f, 0f);
        var track = scrollbarObject.AddComponent<Image>();
        track.color = new Color(0.12f, 0.16f, 0.25f, 0.85f);

        GameObject slidingArea = NewObject("Sliding Area", scrollbarObject.transform);
        Stretch(Rect(slidingArea));

        GameObject handle = NewObject("Handle", slidingArea.transform);
        Stretch(Rect(handle));
        var handleImage = handle.AddComponent<Image>();
        handleImage.color = new Color(0.55f, 0.68f, 0.92f, 0.95f);

        var scrollbar = scrollbarObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = Rect(handle);
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

        var scrollRect = scrollObject.AddComponent<ScrollRect>();
        scrollRect.viewport = Rect(viewport);
        scrollRect.content = contentRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.decelerationRate = 0.135f;
        scrollRect.scrollSensitivity = 45f;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
        scrollRect.verticalScrollbarSpacing = 0f;

        // ── Alt orta: Hepsini Al ──
        GameObject claimAll = Instantiate(UIDir + "Button_Green.prefab", root.transform);
        claimAll.name = "ClaimAllButton";
        Anchor(Rect(claimAll), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(520f, 92f));
        Transform claimAllLabelTransform = claimAll.transform.Find("Content/Label");
        var claimAllLocalize = claimAllLabelTransform.GetComponent<Localize>();
        if (claimAllLocalize != null) Object.DestroyImmediate(claimAllLocalize); // metin AchievementsScreen'den gelir
        var claimAllLabel = claimAllLabelTransform.GetComponent<TMP_Text>();
        claimAllLabel.text = "Claim All";
        claimAll.transform.Find("Content/Icon").gameObject.SetActive(false);

        // ── Referansları bağla ──
        var so = new SerializedObject(screen);
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("coinsText").objectReferenceValue = coinsText;
        so.FindProperty("summaryText").objectReferenceValue = summary;
        so.FindProperty("scrollRect").objectReferenceValue = scrollRect;
        so.FindProperty("rowContainer").objectReferenceValue = contentRect;
        so.FindProperty("rowTemplate").objectReferenceValue = rowTemplate;
        so.FindProperty("claimAllButton").objectReferenceValue = claimAll.GetComponent<Button>();
        so.FindProperty("claimAllLabel").objectReferenceValue = claimAllLabel;

        so.FindProperty("iconLevels").objectReferenceValue = LoadSprite(Icons + "checkmark.png");
        so.FindProperty("iconFlawless").objectReferenceValue = LoadSprite(Icons + "trophy.png");
        so.FindProperty("iconStars").objectReferenceValue = LoadSprite(Icons + "star.png");
        so.FindProperty("iconCars").objectReferenceValue = LoadSprite(Icons + "shoppingCart.png");
        so.FindProperty("iconClassBadge").objectReferenceValue = LoadSprite(Icons + "medal1.png");

        so.FindProperty("iconBackgroundNormal").objectReferenceValue = LoadSprite(UIPack + "Blue/" + RoundSpriteName);
        so.FindProperty("iconBackgroundReady").objectReferenceValue = LoadSprite(UIPack + "Yellow/" + RoundSpriteName);
        so.FindProperty("iconBackgroundDone").objectReferenceValue = LoadSprite(UIPack + "Green/" + RoundSpriteName);
        so.FindProperty("coinSprite").objectReferenceValue = LoadSprite(CoinIconPath);
        so.FindProperty("checkSprite").objectReferenceValue = LoadSprite(Icons + "checkmark.png");
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Parçalar ─────────────────────────

    /// <summary>Başarım satırı şablonu: tür ikonu, ad, açıklama, ilerleme çubuğu ve ödül butonu.</summary>
    private static AchievementRowView BuildRowTemplate(Transform parent)
    {
        GameObject row = NewObject("RowTemplate", parent);

        var background = row.AddComponent<Image>();
        background.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        background.type = Image.Type.Sliced;
        background.color = RowColor;
        background.pixelsPerUnitMultiplier = 1f;
        background.raycastTarget = true; // fare tekerleği ve sürükleme listeye iletilsin

        var rowLe = row.AddComponent<LayoutElement>();
        rowLe.minHeight = rowLe.preferredHeight = 140;

        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.padding = new RectOffset(28, 28, 14, 18);
        rowLayout.spacing = 26;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = false;

        // Tür ikonu (yuvarlak zemin üstünde)
        GameObject iconBack = NewObject("IconBack", row.transform);
        var iconBackImage = iconBack.AddComponent<Image>();
        iconBackImage.sprite = LoadSprite(UIPack + "Blue/" + RoundSpriteName);
        iconBackImage.raycastTarget = false;
        var iconBackLe = iconBack.AddComponent<LayoutElement>();
        iconBackLe.minWidth = iconBackLe.minHeight = 96;
        iconBackLe.preferredWidth = iconBackLe.preferredHeight = 96;

        GameObject iconObject = NewObject("Icon", iconBack.transform);
        var iconImage = iconObject.AddComponent<Image>();
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
        iconImage.color = Color.white;
        Anchor(Rect(iconObject), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 3f), new Vector2(52f, 52f));

        // Metin sütunu
        GameObject column = NewObject("TextColumn", row.transform);
        var columnLayout = column.AddComponent<VerticalLayoutGroup>();
        columnLayout.spacing = 4;
        columnLayout.childAlignment = TextAnchor.MiddleLeft;
        columnLayout.childControlWidth = true;
        columnLayout.childControlHeight = true;
        columnLayout.childForceExpandWidth = true;
        columnLayout.childForceExpandHeight = false;
        var columnLe = column.AddComponent<LayoutElement>();
        columnLe.flexibleWidth = 1;
        columnLe.minWidth = 300;

        TextMeshProUGUI nameText = AddText(column.transform, "Name", _fontExtraBold, "Achievement",
            22, 32, true, Color.white, TextAlignmentOptions.MidlineLeft, false);
        var nameLe = nameText.gameObject.AddComponent<LayoutElement>();
        nameLe.minHeight = nameLe.preferredHeight = 40;

        TextMeshProUGUI descText = AddText(column.transform, "Description", _fontMedium, "Description",
            16, 22, true, MutedText, TextAlignmentOptions.MidlineLeft, false);
        var descLe = descText.gameObject.AddComponent<LayoutElement>();
        descLe.minHeight = descLe.preferredHeight = 30;

        GameObject progressRow = NewObject("ProgressRow", column.transform);
        var progressLayout = progressRow.AddComponent<HorizontalLayoutGroup>();
        progressLayout.spacing = 16;
        progressLayout.childAlignment = TextAnchor.MiddleLeft;
        progressLayout.childControlWidth = true;
        progressLayout.childControlHeight = true;
        progressLayout.childForceExpandWidth = false;
        progressLayout.childForceExpandHeight = false;
        var progressRowLe = progressRow.AddComponent<LayoutElement>();
        progressRowLe.minHeight = progressRowLe.preferredHeight = 32;

        GameObject barBack = NewObject("BarBack", progressRow.transform);
        var barBackImage = barBack.AddComponent<Image>();
        barBackImage.color = BarBackColor;
        barBackImage.raycastTarget = false;
        var barBackLe = barBack.AddComponent<LayoutElement>();
        barBackLe.flexibleWidth = 1;
        barBackLe.minHeight = barBackLe.preferredHeight = 22;

        GameObject fill = NewObject("Fill", barBack.transform);
        var fillImage = fill.AddComponent<Image>();
        fillImage.color = BarFillColor;
        fillImage.raycastTarget = false;
        var fillRect = Rect(fill);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        TextMeshProUGUI progressText = AddText(progressRow.transform, "ProgressText", _fontBold, "0 / 0",
            16, 22, true, new Color(0.92f, 0.95f, 1f), TextAlignmentOptions.MidlineRight, false);
        var progressTextLe = progressText.gameObject.AddComponent<LayoutElement>();
        progressTextLe.minWidth = progressTextLe.preferredWidth = 120;
        progressTextLe.minHeight = progressTextLe.preferredHeight = 30;

        // Ödül butonu: etiket ve ikon koddan ayarlanır.
        GameObject claim = Instantiate(UIDir + "Button_Green.prefab", row.transform);
        claim.name = "ClaimButton";
        var claimLe = claim.GetComponent<LayoutElement>();
        claimLe.minWidth = 260;
        claimLe.preferredWidth = 300;
        claimLe.minHeight = claimLe.preferredHeight = 88;
        claimLe.flexibleWidth = 0;
        Transform claimLabelTransform = claim.transform.Find("Content/Label");
        var claimLocalize = claimLabelTransform.GetComponent<Localize>();
        if (claimLocalize != null) Object.DestroyImmediate(claimLocalize);
        var claimLabel = claimLabelTransform.GetComponent<TMP_Text>();
        claimLabel.text = "Claim";
        Transform claimIconTransform = claim.transform.Find("Content/Icon");
        var claimIcon = claimIconTransform.GetComponent<Image>();
        claimIconTransform.gameObject.SetActive(false);

        var view = row.AddComponent<AchievementRowView>();
        var so = new SerializedObject(view);
        so.FindProperty("background").objectReferenceValue = background;
        so.FindProperty("iconBackground").objectReferenceValue = iconBackImage;
        so.FindProperty("icon").objectReferenceValue = iconImage;
        so.FindProperty("nameText").objectReferenceValue = nameText;
        so.FindProperty("descriptionText").objectReferenceValue = descText;
        so.FindProperty("barFill").objectReferenceValue = fillRect;
        so.FindProperty("progressText").objectReferenceValue = progressText;
        so.FindProperty("claimButton").objectReferenceValue = claim.GetComponent<Button>();
        so.FindProperty("claimLabel").objectReferenceValue = claimLabel;
        so.FindProperty("claimIcon").objectReferenceValue = claimIcon;
        so.ApplyModifiedPropertiesWithoutUndo();

        row.SetActive(false);
        return view;
    }

    private static TextMeshProUGUI AddCoinPill(Transform parent)
    {
        GameObject pill = NewObject("CoinsPill", parent);
        Anchor(Rect(pill), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -35f), new Vector2(100f, 84f));
        var img = pill.AddComponent<Image>();
        img.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        img.type = Image.Type.Sliced;
        img.color = PillColor;
        img.pixelsPerUnitMultiplier = 1f;
        img.raycastTarget = false;

        var h = pill.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(22, 28, 10, 10);
        h.spacing = 12;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        var fitter = pill.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        GameObject icon = NewObject("Icon", pill.transform);
        var iconImage = icon.AddComponent<Image>();
        iconImage.sprite = LoadSprite(CoinIconPath);
        iconImage.color = GoldColor;
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;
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

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindDeep(root.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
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
        if (sprite == null) Debug.LogWarning("[AchievementsScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
