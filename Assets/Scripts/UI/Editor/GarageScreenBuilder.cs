using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 9.2: Garaj ekranı prefab'ını kurar: Assets/Prefabs/UI/GarageScreen.prefab
/// Menü: Parking School > Menu > Build Garage Screen (prefab only)
///
/// Bu menü komutu prefab'ı üretir, gerekli yerelleştirme satırlarını ekler ve prefab'ı mevcut MainMenuScreen prefab'ına bağlar
/// (varsa eskisinin yerine koyar); MainMenu sahnesini yeniden kurmaz. <see cref="MainMenuBuilder"/> da "Build Main Menu (all)"
/// sırasında bu prefab'ı üretip yeni menü prefab'ına bağlar. Tekrar çalıştırılabilir.
///
/// Ekran: koyu perde, sol üstte Geri, üstte başlık, sağ üstte para; solda araç listesi (kart şablonundan çalışma anında
/// katalogdan üretilir), ortada döndürülebilir önizleme, sağda özellik çubukları ve eylem butonu.
/// </summary>
public static class GarageScreenBuilder
{
    public const string PrefabPath = "Assets/Prefabs/UI/GarageScreen.prefab";
    private const string MainMenuPrefabPath = "Assets/Prefabs/UI/MainMenuScreen.prefab";
    private const string LocalizationTablePath = "Assets/Resources/Localization/LocalizationTable.asset";

    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string CoinIconPath = "Assets/ThirdParty/Kenney/GameIconsExpansion/PNG/White/2x/coin.png";
    private const string FontDir = "Assets/Fonts/";
    private const string ButtonSpriteName = "Default/button_rectangle_depth_gradient.png";

    private static readonly Color DimColor = new Color(0.04f, 0.07f, 0.14f, 1f);
    private static readonly Color PanelColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);
    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.85f);
    private static readonly Color GoldColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color BarBackColor = new Color(0.04f, 0.07f, 0.14f, 0.95f);
    private static readonly Color BarFillColor = new Color(0.30f, 0.85f, 0.45f, 1f);

    // Sıra GarageScreen'deki özellik sırasıyla aynıdır: hız, ivme, direksiyon, fren, ağırlık.
    private static readonly string[] StatKeys =
    {
        "ui.garage.stat.speed", "ui.garage.stat.accel", "ui.garage.stat.steer", "ui.garage.stat.brake", "ui.garage.stat.weight"
    };

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/Menu/Build Garage Screen (prefab only)")]
    public static void BuildMenuItem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[GarageScreenBuilder] Oyun çalışırken kurulamaz.");
            return;
        }

        BuildPrefab();
        AttachToMainMenuPrefab();
    }

    /// <summary>Garaj ekranı prefab'ını üretir. <see cref="MainMenuBuilder.BuildAll"/> da bunu çağırır.</summary>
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
        Debug.Log("[GarageScreenBuilder] Garaj ekranı hazır: " + PrefabPath);
    }

    /// <summary>Hazır prefab'ı mevcut MainMenuScreen prefab'ının içine koyar ve MainMenuController.garageScreen alanına bağlar.</summary>
    public static void AttachToMainMenuPrefab()
    {
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (screenPrefab == null)
        {
            Debug.LogError("[GarageScreenBuilder] Garaj prefab'ı bulunamadı: " + PrefabPath);
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(MainMenuPrefabPath);
        try
        {
            var controller = contents.GetComponent<MainMenuController>();
            if (controller == null)
            {
                Debug.LogError("[GarageScreenBuilder] MainMenuScreen prefab'ında MainMenuController bulunamadı.");
                return;
            }

            Transform old = contents.transform.Find("GarageScreen");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(screenPrefab, contents.transform);
            instance.name = "GarageScreen";
            Stretch((RectTransform)instance.transform);
            instance.SetActive(false);

            var so = new SerializedObject(controller);
            so.FindProperty("garageScreen").objectReferenceValue = instance;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, MainMenuPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[GarageScreenBuilder] Garaj ekranı MainMenuScreen prefab'ına bağlandı.");
    }

    // ───────────────────────── Yerelleştirme ─────────────────────────

    private static void EnsureLocalization()
    {
        var table = AssetDatabase.LoadAssetAtPath<LocalizationTable>(LocalizationTablePath);
        if (table == null)
        {
            Debug.LogError("[GarageScreenBuilder] Yerelleştirme tablosu bulunamadı: " + LocalizationTablePath);
            return;
        }

        Add(table, "ui.garage.select", "Seç", "Select", "Выбрать");
        Add(table, "ui.garage.equipped", "Seçili", "Selected", "Выбрано");
        Add(table, "ui.garage.owned", "Sahip", "Owned", "Куплено");
        Add(table, "ui.garage.buy_price", "Satın Al  {0}", "Buy  {0}", "Купить  {0}");
        Add(table, "ui.garage.need_coins", "{0} para daha gerekli", "{0} more coins needed", "Не хватает {0} монет");
        Add(table, "ui.garage.stat.speed", "Hız", "Speed", "Скорость");
        Add(table, "ui.garage.stat.accel", "İvme", "Acceleration", "Ускорение");
        Add(table, "ui.garage.stat.steer", "Direksiyon", "Steering", "Руль");
        Add(table, "ui.garage.stat.brake", "Fren", "Braking", "Торможение");
        Add(table, "ui.garage.stat.weight", "Ağırlık", "Weight", "Масса");
        Add(table, "ui.garage.compare_hint", "Beyaz çizgi: seçili araç", "White line: selected car", "Белая линия: выбранная машина");
        Add(table, "ui.garage.drag_hint", "Döndürmek için sürükle", "Drag to rotate", "Потяните, чтобы повернуть");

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
        GameObject root = NewObject("GarageScreen", null);
        Stretch(Rect(root));

        // Menünün üstünü kaplayan koyu perde; arkadaki butonlara tıklamayı da engeller.
        var dim = root.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;

        var screen = root.AddComponent<GarageScreen>();

        // ── Üst çubuk: geri, başlık, para ──
        Button back = AddBackButton(root.transform);

        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Garage",
            40, 68, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 100f));
        title.gameObject.AddComponent<Localize>().SetKey("ui.garage");

        TextMeshProUGUI coinsText = AddCoinPill(root.transform);

        // ── Sol: araç listesi ──
        GameObject list = NewObject("CarList", root.transform);
        Anchor(Rect(list), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(60f, -50f), new Vector2(460f, 100f));
        var listLayout = list.AddComponent<VerticalLayoutGroup>();
        listLayout.spacing = 14;
        listLayout.childAlignment = TextAnchor.UpperCenter;
        listLayout.childControlWidth = true;
        listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;
        var listFitter = list.AddComponent<ContentSizeFitter>();
        listFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        listFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GarageCarCard cardTemplate = BuildCardTemplate(list.transform);

        // ── Orta: önizleme ──
        GameObject previewObject = NewObject("Preview", root.transform);
        Anchor(Rect(previewObject), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, -20f), new Vector2(780f, 640f));
        var raw = previewObject.AddComponent<RawImage>();
        raw.color = new Color(1f, 1f, 1f, 0f); // doku atanınca beyaz olur
        raw.raycastTarget = true;
        var preview = previewObject.AddComponent<GaragePreview>();

        TextMeshProUGUI hint = AddText(root.transform, "DragHint", _fontMedium, "Drag to rotate",
            16, 24, true, new Color(0.75f, 0.80f, 0.90f), TextAlignmentOptions.Center, false);
        Anchor(hint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, -365f), new Vector2(780f, 40f));
        hint.gameObject.AddComponent<Localize>().SetKey("ui.garage.drag_hint");

        // ── Sağ: detay paneli ──
        GameObject panel = NewObject("DetailPanel", root.transform);
        Anchor(Rect(panel), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-60f, -50f), new Vector2(520f, 100f));
        var panelImage = panel.AddComponent<Image>();
        panelImage.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        panelImage.type = Image.Type.Sliced;
        panelImage.color = PanelColor;
        panelImage.pixelsPerUnitMultiplier = 1f;
        panelImage.raycastTarget = false;

        var panelLayout = panel.AddComponent<VerticalLayoutGroup>();
        panelLayout.padding = new RectOffset(36, 36, 32, 32);
        panelLayout.spacing = 14;
        panelLayout.childAlignment = TextAnchor.UpperCenter;
        panelLayout.childControlWidth = true;
        panelLayout.childControlHeight = true;
        panelLayout.childForceExpandWidth = true;
        panelLayout.childForceExpandHeight = false;
        var panelFitter = panel.AddComponent<ContentSizeFitter>();
        panelFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        panelFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TextMeshProUGUI carName = AddText(panel.transform, "CarName", _fontExtraBold, "Car",
            32, 54, true, Color.white, TextAlignmentOptions.Center, false);
        var nameLe = carName.gameObject.AddComponent<LayoutElement>();
        nameLe.minHeight = nameLe.preferredHeight = 70;

        var rows = new RectTransform[StatKeys.Length][];
        for (int i = 0; i < StatKeys.Length; i++) rows[i] = AddStatRow(panel.transform, i, StatKeys[i]);

        TextMeshProUGUI legend = AddText(panel.transform, "CompareLegend", _fontMedium, "White line: selected car",
            14, 22, true, new Color(0.85f, 0.90f, 1f), TextAlignmentOptions.Center, false);
        legend.gameObject.AddComponent<Localize>().SetKey("ui.garage.compare_hint");
        var legendLe = legend.gameObject.AddComponent<LayoutElement>();
        legendLe.minHeight = legendLe.preferredHeight = 30;

        TextMeshProUGUI note = AddText(panel.transform, "Note", _fontBold, string.Empty,
            16, 24, true, new Color(1f, 0.55f, 0.50f), TextAlignmentOptions.Center, false);
        var noteLe = note.gameObject.AddComponent<LayoutElement>();
        noteLe.minHeight = noteLe.preferredHeight = 34;

        // Eylem butonu: Satın Al / Seç / Seçili / Yakında. Metin ve ikon koddan ayarlanır.
        GameObject action = Instantiate(UIDir + "Button_Green.prefab", panel.transform);
        action.name = "ActionButton";
        var actionLe = action.GetComponent<LayoutElement>();
        actionLe.minHeight = actionLe.preferredHeight = 100;
        Transform labelTransform = action.transform.Find("Content/Label");
        var existingLocalize = labelTransform.GetComponent<Localize>();
        if (existingLocalize != null) Object.DestroyImmediate(existingLocalize); // metin GarageScreen'den gelir
        var actionLabel = labelTransform.GetComponent<TMP_Text>();
        actionLabel.text = "Select";
        Transform actionIconTransform = action.transform.Find("Content/Icon");
        var actionIcon = actionIconTransform.GetComponent<Image>();
        actionIconTransform.gameObject.SetActive(false);

        // ── Referansları bağla ──
        var so = new SerializedObject(screen);
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("coinsText").objectReferenceValue = coinsText;
        so.FindProperty("cardContainer").objectReferenceValue = (RectTransform)list.transform;
        so.FindProperty("cardTemplate").objectReferenceValue = cardTemplate;
        so.FindProperty("preview").objectReferenceValue = preview;
        so.FindProperty("carNameText").objectReferenceValue = carName;
        so.FindProperty("compareLegend").objectReferenceValue = legend.gameObject;
        so.FindProperty("actionButton").objectReferenceValue = action.GetComponent<Button>();
        so.FindProperty("actionLabel").objectReferenceValue = actionLabel;
        so.FindProperty("actionIcon").objectReferenceValue = actionIcon;
        so.FindProperty("noteText").objectReferenceValue = note;

        SerializedProperty statRows = so.FindProperty("statRows");
        statRows.arraySize = rows.Length;
        for (int i = 0; i < rows.Length; i++)
        {
            SerializedProperty element = statRows.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("fill").objectReferenceValue = rows[i][0];
            element.FindPropertyRelative("marker").objectReferenceValue = rows[i][1];
        }

        so.FindProperty("cardNormalSprite").objectReferenceValue = LoadSprite(UIPack + "Blue/" + ButtonSpriteName);
        so.FindProperty("cardViewedSprite").objectReferenceValue = LoadSprite(UIPack + "Green/" + ButtonSpriteName);
        so.FindProperty("coinSprite").objectReferenceValue = LoadSprite(CoinIconPath);
        so.FindProperty("checkSprite").objectReferenceValue = LoadSprite(Icons + "checkmark.png");
        so.FindProperty("lockSprite").objectReferenceValue = LoadSprite(Icons + "locked.png");
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Parçalar ─────────────────────────

    private static GarageCarCard BuildCardTemplate(Transform parent)
    {
        GameObject card = NewObject("CardTemplate", parent);

        var background = card.AddComponent<Image>();
        background.sprite = LoadSprite(UIPack + "Blue/" + ButtonSpriteName);
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 1f;
        background.raycastTarget = true;

        var button = card.AddComponent<Button>();
        button.targetGraphic = background;

        var le = card.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 104;

        var row = card.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(28, 24, 10, 10);
        row.spacing = 12;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        TextMeshProUGUI nameText = AddText(card.transform, "Name", _fontExtraBold, "Car",
            22, 36, true, Color.white, TextAlignmentOptions.MidlineLeft, false);
        var nameLe = nameText.gameObject.AddComponent<LayoutElement>();
        nameLe.flexibleWidth = 1;
        nameLe.minHeight = 60;

        GameObject iconObject = NewObject("StatusIcon", card.transform);
        var icon = iconObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        var iconLe = iconObject.AddComponent<LayoutElement>();
        iconLe.minWidth = iconLe.minHeight = 40;
        iconLe.preferredWidth = iconLe.preferredHeight = 40;

        TextMeshProUGUI statusText = AddText(card.transform, "Status", _fontBold, "0",
            16, 26, true, Color.white, TextAlignmentOptions.MidlineRight, false);
        var statusLe = statusText.gameObject.AddComponent<LayoutElement>();
        statusLe.minWidth = 100;
        statusLe.preferredWidth = 110;
        statusLe.minHeight = 50;

        var view = card.AddComponent<GarageCarCard>();
        var so = new SerializedObject(view);
        so.FindProperty("button").objectReferenceValue = button;
        so.FindProperty("background").objectReferenceValue = background;
        so.FindProperty("nameText").objectReferenceValue = nameText;
        so.FindProperty("statusIcon").objectReferenceValue = icon;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.ApplyModifiedPropertiesWithoutUndo();

        card.SetActive(false);
        return view;
    }

    /// <summary>Özellik satırı: etiket + çubuk (dolgu ve karşılaştırma çizgisi). Döner: [dolgu, çizgi].</summary>
    private static RectTransform[] AddStatRow(Transform parent, int index, string key)
    {
        GameObject row = NewObject("Stat_" + index, parent);
        var le = row.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 66;

        TextMeshProUGUI label = AddText(row.transform, "Label", _fontBold, "Stat",
            16, 24, true, new Color(0.92f, 0.95f, 1f), TextAlignmentOptions.MidlineLeft, false);
        Anchor(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 30f));
        label.rectTransform.anchorMin = new Vector2(0f, 1f);
        label.rectTransform.anchorMax = new Vector2(1f, 1f);
        label.rectTransform.sizeDelta = new Vector2(0f, 30f);
        label.gameObject.AddComponent<Localize>().SetKey(key);

        GameObject barBack = NewObject("BarBack", row.transform);
        var barRect = Rect(barBack);
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 6f);
        barRect.sizeDelta = new Vector2(0f, 26f);
        var backImage = barBack.AddComponent<Image>();
        backImage.color = BarBackColor;
        backImage.raycastTarget = false;

        GameObject fill = NewObject("Fill", barBack.transform);
        var fillImage = fill.AddComponent<Image>();
        fillImage.color = BarFillColor;
        fillImage.raycastTarget = false;
        var fillRect = Rect(fill);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        GameObject marker = NewObject("CompareMarker", barBack.transform);
        var markerImage = marker.AddComponent<Image>();
        markerImage.color = Color.white;
        markerImage.raycastTarget = false;
        var markerRect = Rect(marker);
        markerRect.anchorMin = new Vector2(0.5f, 0f);
        markerRect.anchorMax = new Vector2(0.5f, 1f);
        markerRect.pivot = new Vector2(0.5f, 0.5f);
        markerRect.anchoredPosition = Vector2.zero;
        markerRect.sizeDelta = new Vector2(6f, 12f);
        marker.SetActive(false);

        return new[] { fillRect, markerRect };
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
        if (sprite == null) Debug.LogWarning("[GarageScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
