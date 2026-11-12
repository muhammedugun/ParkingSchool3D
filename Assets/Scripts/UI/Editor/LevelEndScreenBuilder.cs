using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 6.6: Seviye sonu (başarı) ekranı prefab'ını üretir (Assets/Prefabs/UI/LevelEndScreen.prefab).
/// Menü: Parking School > UI > Build Level End Screen Prefab
/// Önce UIPrefabBuilder (6.3) çalışmış olmalıdır; ekran onun Button/Panel prefab'larını kullanır.
/// Para ikonu (6.8): GameIconsExpansion paketindeki coin (sarıya boyanır).
/// </summary>
public static class LevelEndScreenBuilder
{
    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string FontDir = "Assets/Fonts/";
    private const string CoinIconPath = "Assets/ThirdParty/Kenney/GameIconsExpansion/PNG/White/2x/coin.png";

    private static readonly Color StarOffColor = new Color(0.25f, 0.29f, 0.38f, 0.9f);
    private static readonly Color CoinTextColor = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color TotalTextColor = new Color(0.90f, 0.93f, 0.97f, 1f);

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold;
    private static TMP_FontAsset _fontMedium;

    [MenuItem("Parking School/UI/Build Level End Screen Prefab")]
    public static void Build()
    {
        _fontExtraBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-ExtraBold SDF.asset");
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
        Debug.Log("[LevelEndScreenBuilder] Seviye sonu ekranı hazır: " + UIDir + "LevelEndScreen.prefab");
    }

    private static void BuildScreen()
    {
        GameObject root = NewObject("LevelEndScreen", null);
        Stretch(Rect(root));
        var controller = root.AddComponent<LevelEndController>();

        // Açılıp kapanan içerik: bileşenin kendisi hep aktif kalır (olaylara abone kalması için).
        GameObject screen = NewObject("Screen", root.transform);
        Stretch(Rect(screen));

        GameObject dim = NewObject("Dim", screen.transform);
        Stretch(Rect(dim));
        var dimImg = dim.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.55f);
        dimImg.raycastTarget = true; // arkadaki HUD butonlarına tıklanmasın

        GameObject panel = Instantiate(UIDir + "Panel.prefab", screen.transform);
        Rect(panel).sizeDelta = new Vector2(760, 400);
        SetKey(panel.transform.Find("Title"), "ui.level_complete");
        panel.transform.Find("Content/BodyText").gameObject.SetActive(false);

        Transform content = panel.transform.Find("Content");

        // ── Yıldızlar ──
        GameObject starsRow = NewObject("StarsRow", content);
        var starsLayout = starsRow.AddComponent<HorizontalLayoutGroup>();
        starsLayout.spacing = 28;
        starsLayout.childAlignment = TextAnchor.MiddleCenter;
        starsLayout.childControlWidth = true;
        starsLayout.childControlHeight = true;
        starsLayout.childForceExpandWidth = false;
        starsLayout.childForceExpandHeight = false;
        var starsRowLe = starsRow.AddComponent<LayoutElement>();
        starsRowLe.minHeight = starsRowLe.preferredHeight = 150;

        Sprite starSprite = LoadSprite(Icons + "star.png");
        var starImages = new Image[3];
        for (int i = 0; i < starImages.Length; i++)
        {
            GameObject star = NewObject("Star" + (i + 1), starsRow.transform);
            var img = star.AddComponent<Image>();
            img.sprite = starSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = StarOffColor;
            var le = star.AddComponent<LayoutElement>();
            le.minWidth = le.minHeight = 140;
            le.preferredWidth = le.preferredHeight = 140;
            starImages[i] = img;
        }

        // ── Kazanılan para (ikon yer tutucu: 6.8'de değişecek) ──
        GameObject coinRow = NewObject("CoinRow", content);
        var coinLayout = coinRow.AddComponent<HorizontalLayoutGroup>();
        coinLayout.spacing = 18;
        coinLayout.childAlignment = TextAnchor.MiddleCenter;
        coinLayout.childControlWidth = true;
        coinLayout.childControlHeight = true;
        coinLayout.childForceExpandWidth = false;
        coinLayout.childForceExpandHeight = false;
        var coinRowLe = coinRow.AddComponent<LayoutElement>();
        coinRowLe.minHeight = coinRowLe.preferredHeight = 96;

        GameObject coinIcon = NewObject("CoinIcon", coinRow.transform);
        var coinImg = coinIcon.AddComponent<Image>();
        coinImg.sprite = LoadSprite(CoinIconPath);
        coinImg.color = CoinTextColor;
        coinImg.preserveAspect = true;
        coinImg.raycastTarget = false;
        var coinIconLe = coinIcon.AddComponent<LayoutElement>();
        coinIconLe.minWidth = coinIconLe.minHeight = 72;
        coinIconLe.preferredWidth = coinIconLe.preferredHeight = 72;

        TextMeshProUGUI coinText = AddText(coinRow.transform, "CoinText", _fontExtraBold, "+0",
            40, 72, true, CoinTextColor, TextAlignmentOptions.MidlineRight);
        var coinTextLe = coinText.gameObject.AddComponent<LayoutElement>();
        coinTextLe.minWidth = coinTextLe.preferredWidth = 140;
        coinTextLe.minHeight = coinTextLe.preferredHeight = 90;

        // Ikon yazinin saginda durur (+30 ve yaninda para ikonu).
        coinIcon.transform.SetAsLastSibling();

        // ── Toplam para (cüzdan) ──
        GameObject totalRow = NewObject("TotalRow", content);
        var totalLayout = totalRow.AddComponent<HorizontalLayoutGroup>();
        totalLayout.spacing = 12;
        totalLayout.childAlignment = TextAnchor.MiddleCenter;
        totalLayout.childControlWidth = true;
        totalLayout.childControlHeight = true;
        totalLayout.childForceExpandWidth = false;
        totalLayout.childForceExpandHeight = false;
        var totalRowLe = totalRow.AddComponent<LayoutElement>();
        totalRowLe.minHeight = totalRowLe.preferredHeight = 56;

        TextMeshProUGUI totalText = AddText(totalRow.transform, "TotalCoinsText", _fontMedium, "",
            28, 40, true, TotalTextColor, TextAlignmentOptions.Center);
        var totalLe = totalText.gameObject.AddComponent<LayoutElement>();
        totalLe.minHeight = totalLe.preferredHeight = 56;

        // Toplamin sagindaki altin ikonu.
        GameObject totalIcon = NewObject("TotalCoinIcon", totalRow.transform);
        var totalIconImg = totalIcon.AddComponent<Image>();
        totalIconImg.sprite = LoadSprite(CoinIconPath);
        totalIconImg.color = CoinTextColor;
        totalIconImg.preserveAspect = true;
        totalIconImg.raycastTarget = false;
        var totalIconLe = totalIcon.AddComponent<LayoutElement>();
        totalIconLe.minWidth = totalIconLe.minHeight = 48;
        totalIconLe.preferredWidth = totalIconLe.preferredHeight = 48;

        // ── Butonlar ──
        // Sıra: ana buton (Sonraki Seviye) büyük ve en üstte, Yeniden Başlat ikincil, reklam (2x) en küçük ve en sonda.
        Button nextButton = AddTextButton(content, "NextButton", "Button_Green", "ui.next_level", "next.png");
        Button restartButton = AddTextButton(content, "RestartButton", "Button_Blue", "ui.restart", "return.png");
        Button doubleButton = AddTextButton(content, "DoubleButton", "Button_Yellow", "ui.double_reward", "video.png");
        SizeButton(nextButton, 460, 108, 48);
        SizeButton(restartButton, 320, 72, 32);
        SizeButton(doubleButton, 300, 64, 28);
        AddMenuCornerButton(screen.transform);

        // ── Referansları bağla ──
        var so = new SerializedObject(controller);
        so.FindProperty("screenRoot").objectReferenceValue = screen;
        SerializedProperty stars = so.FindProperty("starImages");
        stars.arraySize = starImages.Length;
        for (int i = 0; i < starImages.Length; i++)
            stars.GetArrayElementAtIndex(i).objectReferenceValue = starImages[i];
        so.FindProperty("coinRow").objectReferenceValue = Rect(coinRow);
        so.FindProperty("coinText").objectReferenceValue = coinText;
        so.FindProperty("totalCoinsText").objectReferenceValue = totalText;
        so.FindProperty("doubleButton").objectReferenceValue = doubleButton;
        so.FindProperty("nextButton").objectReferenceValue = nextButton;
        so.FindProperty("restartButton").objectReferenceValue = restartButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        screen.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "LevelEndScreen.prefab");
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    private static Button AddTextButton(Transform parent, string name, string prefabName, string key, string iconFile)
    {
        GameObject go = Instantiate(UIDir + prefabName + ".prefab", parent);
        go.name = name;
        SetKey(go.transform.Find("Content/Label"), key);

        Transform iconTransform = go.transform.Find("Content/Icon");
        if (iconTransform != null && !string.IsNullOrEmpty(iconFile))
        {
            iconTransform.GetComponent<Image>().sprite = LoadSprite(Icons + iconFile);
            iconTransform.gameObject.SetActive(true);
        }

        return go.GetComponent<Button>();
    }

    // CrazyGames: ana buton (devam/tekrar) belirgin, reklam butonu küçük ve en sonda.
    private static void SizeButton(Button button, float width, float height, float fontSize)
    {
        var le = button.GetComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = width;
        le.preferredHeight = le.minHeight = height;
        var label = button.transform.Find("Content/Label").GetComponent<TMP_Text>();
        label.fontSize = fontSize;
        if (label.enableAutoSizing) label.fontSizeMax = fontSize;
    }

    private static void AddMenuCornerButton(Transform parent)
    {
        // Sol alt köşede "Ana Menü" ikon butonu (Yapılacaklar 8.2). Dim'in üstünde durması için panelden sonra eklenir.
        GameObject go = Instantiate(UIDir + "IconButton_Red.prefab", parent);
        go.name = "MenuButton";
        var rt = Rect(go);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(40f, 40f);
        go.transform.Find("Icon").GetComponent<Image>().sprite = LoadSprite(Icons + "home.png");
        go.AddComponent<LoadMenuButton>();
    }

    private static void SetKey(Transform labelTransform, string key)
    {
        labelTransform.GetComponent<Localize>().SetKey(key);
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

    private static TextMeshProUGUI AddText(Transform parent, string name, TMP_FontAsset font, string text,
        float minSize, float maxSize, bool autoSize, Color color, TextAlignmentOptions alignment)
    {
        GameObject go = NewObject(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = font;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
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
        if (sprite == null) Debug.LogWarning("[LevelEndScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
