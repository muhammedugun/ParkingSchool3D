using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 6.3: Kenney UIPack + GameIcons ile ortak UI prefab'larını üretir.
/// Menü: Parking School > UI > Build Base Prefabs
///
/// Üretilenler (Assets/Prefabs/UI):
///  - UIRoot                         : Canvas (1920x1080 ölçekli) + EventSystem (New Input System)
///  - Button_Blue/Green/Red/Yellow   : dikdörtgen buton (etiket + isteğe bağlı ikon)
///  - IconButton_Blue/Green/Red/Yellow : yuvarlak ikon butonu
///  - Panel                          : başlık + ayırıcı + içerik; metne göre dikey büyür (Rusça uzun metin uyumlu)
///  - Slider, Toggle
///
/// Tüm metinlerde <see cref="Localize"/> hazırdır; anahtar (key) alanını doldurmak yeterlidir.
/// Sprite içe aktarma ayarları (Sprite tipi, 9-slice sınırları) da burada yapılır.
/// </summary>
public static class UIPrefabBuilder
{
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string OutDir = "Assets/Prefabs/UI";
    private const string FontDir = "Assets/Fonts/";

    private static readonly string[] AccentColors = { "Blue", "Green", "Red", "Yellow" };

    private static readonly string[] IconNames =
    {
        "star", "trophy", "medal1", "medal2", "locked", "unlocked",
        "pause", "return", "next", "previous", "home",
        "gear", "audioOn", "audioOff", "musicOn", "musicOff",
        "leaderboardsSimple", "shoppingCart",
        "video", "arrowUp", "arrowDown", "arrowLeft", "arrowRight",
        "warning", "checkmark", "cross"
    };

    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;
    private static Scene _scene;

    [MenuItem("Parking School/UI/Build Base Prefabs")]
    public static void BuildAll()
    {
        ConfigureSprites();
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(OutDir);

        _fontExtraBold = LoadFont("Rubik-ExtraBold SDF.asset");
        _fontBold = LoadFont("Rubik-Bold SDF.asset");
        _fontMedium = LoadFont("Rubik-Medium SDF.asset");

        _scene = EditorSceneManager.NewPreviewScene();
        try
        {
            BuildUIRoot();
            foreach (string color in AccentColors)
            {
                BuildButton(color);
                BuildIconButton(color);
            }
            BuildPanel();
            BuildSlider();
            BuildToggle();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[UIPrefabBuilder] UI prefab'ları hazır: " + OutDir);
    }

    // ───────────────────────── Sprite ayarları ─────────────────────────

    private static void ConfigureSprites()
    {
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (string c in AccentColors)
            {
                SetSprite(UIPack + c + "/Default/button_rectangle_depth_gradient.png", new Vector4(16, 16, 16, 16));
                SetSprite(UIPack + c + "/Default/button_round_depth_gradient.png", Vector4.zero);
            }

            SetSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png", new Vector4(16, 16, 16, 16));
            SetSprite(UIPack + "Grey/Default/slide_horizontal_grey.png", new Vector4(8, 0, 8, 0));
            SetSprite(UIPack + "Grey/Default/check_square_grey.png", Vector4.zero);
            SetSprite(UIPack + "Blue/Default/slide_horizontal_color.png", new Vector4(8, 0, 8, 0));
            SetSprite(UIPack + "Blue/Default/slide_hangle.png", Vector4.zero);
            SetSprite(UIPack + "Blue/Default/check_square_color_checkmark.png", Vector4.zero);
            SetSprite(UIPack + "Extra/Default/divider.png", Vector4.zero);

            foreach (string icon in IconNames)
                SetSprite(Icons + icon + ".png", Vector4.zero);
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
        }
        AssetDatabase.Refresh();
    }

    private static void SetSprite(string path, Vector4 border)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[UIPrefabBuilder] Sprite bulunamadı: " + path);
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.npotScale = TextureImporterNPOTScale.None; // 192x64 gibi boyutlar bozulmasın
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.spritePixelsPerUnit = 100;
        importer.filterMode = FilterMode.Bilinear;
        importer.spriteBorder = border;
        importer.SaveAndReimport();
    }

    // ───────────────────────── Prefab'lar ─────────────────────────

    private static void BuildUIRoot()
    {
        GameObject root = NewObject("UIRoot", null);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        root.AddComponent<GraphicRaycaster>();

        GameObject es = NewObject("EventSystem", root.transform);
        es.AddComponent<EventSystem>();
        var module = es.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();

        Save(root, "UIRoot");
    }

    private static void BuildButton(string color)
    {
        Color textColor = color == "Yellow" ? new Color(0.20f, 0.14f, 0.04f) : Color.white;

        GameObject root = NewObject("Button_" + color, null);
        var rt = Rect(root);
        rt.sizeDelta = new Vector2(360, 88);

        Image bg = AddImage(root, Load(UIPack + color + "/Default/button_rectangle_depth_gradient.png"), Color.white, true);
        var button = root.AddComponent<Button>();
        StyleButton(button, bg);

        var le = root.AddComponent<LayoutElement>();
        le.minWidth = 240;
        le.minHeight = 88;
        le.preferredWidth = 360;
        le.preferredHeight = 88;

        // Kenney butonlarının alt kısmında "depth" şeridi var; içerik biraz yukarı kayar.
        GameObject content = NewObject("Content", root.transform);
        Stretch(Rect(content));
        var h = content.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(28, 28, 8, 16);
        h.spacing = 12;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        GameObject icon = NewObject("Icon", content.transform);
        Image iconImg = AddImage(icon, null, textColor, false);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;
        var iconLe = icon.AddComponent<LayoutElement>();
        iconLe.minWidth = iconLe.minHeight = 48;
        iconLe.preferredWidth = iconLe.preferredHeight = 48;
        icon.SetActive(false);

        TextMeshProUGUI label = AddText(content.transform, "Label", _fontBold, "Button",
            24, 40, true, textColor, TextAlignmentOptions.Center);
        var labelLe = label.gameObject.AddComponent<LayoutElement>();
        labelLe.flexibleWidth = 1;
        labelLe.flexibleHeight = 1;
        label.gameObject.AddComponent<Localize>();

        Save(root, "Button_" + color);
    }

    private static void BuildIconButton(string color)
    {
        Color iconColor = color == "Yellow" ? new Color(0.20f, 0.14f, 0.04f) : Color.white;

        GameObject root = NewObject("IconButton_" + color, null);
        Rect(root).sizeDelta = new Vector2(96, 96);

        Image bg = AddImage(root, Load(UIPack + color + "/Default/button_round_depth_gradient.png"), Color.white, false);
        var button = root.AddComponent<Button>();
        StyleButton(button, bg);

        var le = root.AddComponent<LayoutElement>();
        le.minWidth = le.minHeight = 96;
        le.preferredWidth = le.preferredHeight = 96;

        GameObject icon = NewObject("Icon", root.transform);
        var irt = Rect(icon);
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
        irt.sizeDelta = new Vector2(52, 52);
        irt.anchoredPosition = new Vector2(0, 3); // depth şeridi payı
        Image img = AddImage(icon, Load(Icons + "gear.png"), iconColor, false);
        img.preserveAspect = true;
        img.raycastTarget = false;

        Save(root, "IconButton_" + color);
    }

    private static void BuildPanel()
    {
        GameObject root = NewObject("Panel", null);
        var rt = Rect(root);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(800, 400);

        AddImage(root, Load(UIPack + "Grey/Default/button_rectangle_depth_flat.png"),
            new Color(0.22f, 0.27f, 0.38f, 0.97f), true);

        var v = root.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(44, 44, 36, 48);
        v.spacing = 20;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        var fitter = root.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var rootLe = root.AddComponent<LayoutElement>();
        rootLe.minWidth = 480;

        // Başlık: iki satıra kadar küçülerek sığar
        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Title",
            32, 56, true, Color.white, TextAlignmentOptions.Center);
        var titleLe = title.gameObject.AddComponent<LayoutElement>();
        titleLe.minHeight = titleLe.preferredHeight = 76;
        title.gameObject.AddComponent<Localize>();

        GameObject divider = NewObject("Divider", root.transform);
        Image div = AddImage(divider, Load(UIPack + "Extra/Default/divider.png"), new Color(1, 1, 1, 0.55f), false);
        div.raycastTarget = false;
        var divLe = divider.AddComponent<LayoutElement>();
        divLe.minHeight = divLe.preferredHeight = 6;

        // İçerik: metin sarıldıkça panel dikeyde büyür
        GameObject content = NewObject("Content", root.transform);
        var cv = content.AddComponent<VerticalLayoutGroup>();
        cv.spacing = 16;
        cv.childAlignment = TextAnchor.UpperCenter;
        cv.childControlWidth = true;
        cv.childControlHeight = true;
        cv.childForceExpandWidth = true;
        cv.childForceExpandHeight = false;

        TextMeshProUGUI body = AddText(content.transform, "BodyText", _fontMedium, "Body text",
            32, 32, false, new Color(0.90f, 0.93f, 0.97f), TextAlignmentOptions.Center);
        body.gameObject.AddComponent<Localize>();

        Save(root, "Panel");
    }

    private static void BuildSlider()
    {
        GameObject root = NewObject("Slider", null);
        Rect(root).sizeDelta = new Vector2(480, 64);

        var le = root.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 64;
        le.minWidth = 240;
        le.preferredWidth = 480;

        // Arka plan çizgisi
        GameObject bg = NewObject("Background", root.transform);
        var bgRt = Rect(bg);
        bgRt.anchorMin = new Vector2(0, 0.5f);
        bgRt.anchorMax = new Vector2(1, 0.5f);
        bgRt.sizeDelta = new Vector2(0, 16);
        bgRt.anchoredPosition = Vector2.zero;
        AddImage(bg, Load(UIPack + "Grey/Default/slide_horizontal_grey.png"), Color.white, true);

        // Dolgu
        GameObject fillArea = NewObject("Fill Area", root.transform);
        var faRt = Rect(fillArea);
        faRt.anchorMin = new Vector2(0, 0.5f);
        faRt.anchorMax = new Vector2(1, 0.5f);
        faRt.offsetMin = new Vector2(28, -8);
        faRt.offsetMax = new Vector2(-28, 8);

        GameObject fill = NewObject("Fill", fillArea.transform);
        var fillRt = Rect(fill);
        fillRt.sizeDelta = new Vector2(0, 0);
        AddImage(fill, Load(UIPack + "Blue/Default/slide_horizontal_color.png"), Color.white, true);

        // Tutamaç (dokunmatik dostu geniş alan)
        GameObject handleArea = NewObject("Handle Slide Area", root.transform);
        var haRt = Rect(handleArea);
        Stretch(haRt);
        haRt.offsetMin = new Vector2(28, 0);
        haRt.offsetMax = new Vector2(-28, 0);

        GameObject handle = NewObject("Handle", handleArea.transform);
        var hRt = Rect(handle);
        hRt.anchorMin = new Vector2(0, 0);
        hRt.anchorMax = new Vector2(0, 1);
        hRt.sizeDelta = new Vector2(56, 0);
        Image handleImg = AddImage(handle, Load(UIPack + "Blue/Default/slide_hangle.png"), Color.white, false);

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fillRt;
        slider.handleRect = hRt;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.wholeNumbers = false;
        slider.value = 0.8f;
        NoNavigation(slider);

        Save(root, "Slider");
    }

    private static void BuildToggle()
    {
        GameObject root = NewObject("Toggle", null);
        Rect(root).sizeDelta = new Vector2(520, 64);

        var h = root.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        var rootLe = root.AddComponent<LayoutElement>();
        rootLe.minHeight = rootLe.preferredHeight = 64;
        rootLe.minWidth = 240;
        rootLe.preferredWidth = 520;

        GameObject bg = NewObject("Background", root.transform);
        Image bgImg = AddImage(bg, Load(UIPack + "Grey/Default/check_square_grey.png"), Color.white, false);
        var bgLe = bg.AddComponent<LayoutElement>();
        bgLe.minWidth = bgLe.minHeight = 56;
        bgLe.preferredWidth = bgLe.preferredHeight = 56;
        bgLe.flexibleWidth = 0;

        GameObject check = NewObject("Checkmark", bg.transform);
        Stretch(Rect(check));
        Image checkImg = AddImage(check, Load(UIPack + "Blue/Default/check_square_color_checkmark.png"), Color.white, false);
        checkImg.raycastTarget = false;

        TextMeshProUGUI label = AddText(root.transform, "Label", _fontMedium, "Toggle",
            24, 36, true, Color.white, TextAlignmentOptions.MidlineLeft);
        var labelLe = label.gameObject.AddComponent<LayoutElement>();
        labelLe.flexibleWidth = 1;
        labelLe.flexibleHeight = 1;
        label.gameObject.AddComponent<Localize>();

        var toggle = root.AddComponent<Toggle>();
        toggle.targetGraphic = bgImg;
        toggle.graphic = checkImg;
        toggle.isOn = true;
        NoNavigation(toggle);

        Save(root, "Toggle");
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    private static void StyleButton(Button button, Image target)
    {
        button.targetGraphic = target;
        button.transition = Selectable.Transition.ColorTint;

        ColorBlock cb = ColorBlock.defaultColorBlock;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(0.94f, 0.94f, 0.94f, 1f);
        cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        cb.selectedColor = Color.white;
        cb.disabledColor = new Color(0.60f, 0.60f, 0.60f, 0.75f);
        cb.colorMultiplier = 1f;
        cb.fadeDuration = 0.08f;
        button.colors = cb;

        // Oyun klavyeyle oynanıyor (Space = el freni); seçili butonun Space/Enter ile
        // yanlışlıkla tetiklenmemesi için klavye gezinmesi kapalı.
        NoNavigation(button);
    }

    private static void NoNavigation(Selectable selectable)
    {
        selectable.navigation = new Navigation { mode = Navigation.Mode.None };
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

    private static Image AddImage(GameObject go, Sprite sprite, Color color, bool sliced)
    {
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.pixelsPerUnitMultiplier = 1f;
        return img;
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
        tmp.textWrappingMode = TextWrappingModes.Normal;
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

    private static TMP_FontAsset LoadFont(string file)
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + file);
        if (font == null) Debug.LogWarning("[UIPrefabBuilder] Font bulunamadı: " + FontDir + file);
        return font;
    }

    private static Sprite Load(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[UIPrefabBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }

    private static void Save(GameObject root, string prefabName)
    {
        PrefabUtility.SaveAsPrefabAsset(root, OutDir + "/" + prefabName + ".prefab");
        Object.DestroyImmediate(root);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
