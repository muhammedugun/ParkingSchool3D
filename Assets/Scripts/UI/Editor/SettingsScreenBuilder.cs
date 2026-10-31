using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 8.4: Ayarlar ekranı prefab'ını kurar: Assets/Prefabs/UI/SettingsScreen.prefab
/// Menü: Parking School > Menu > Build Settings Screen (prefab only)
///
/// Bu menü komutu prefab'ı üretir ve mevcut MainMenuScreen prefab'ına bağlar (varsa eskisinin yerine koyar);
/// MainMenu sahnesini yeniden kurmaz. Sahnedeki MainMenuScreen bir prefab örneği olduğu için değişiklik oraya kendiliğinden yansır.
/// <see cref="MainMenuBuilder"/> da "Build Main Menu (all)" sırasında bu prefab'ı üretip yeni menü prefab'ına bağlar.
/// Tekrar çalıştırılabilir (hepsi baştan kurulur).
///
/// Ekran: koyu perde, sol üstte Geri butonu, üstte başlık, ortada panel:
/// müzik kutucuğu, efekt kutucuğu, dil seçenekleri (TR/EN/RU) ve kamera seçenekleri (3. kişi / kuş bakışı).
/// Metinler mevcut yerelleştirme anahtarlarını kullanır (ui.settings, ui.music, ui.sfx, ui.language, ui.camera, ui.camera.*).
/// </summary>
public static class SettingsScreenBuilder
{
    public const string PrefabPath = "Assets/Prefabs/UI/SettingsScreen.prefab";
    private const string MainMenuPrefabPath = "Assets/Prefabs/UI/MainMenuScreen.prefab";

    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string FontDir = "Assets/Fonts/";
    private const string ButtonSpriteName = "Default/button_rectangle_depth_gradient.png";

    private static readonly Color DimColor = new Color(0.03f, 0.06f, 0.13f, 0.90f);
    private static readonly Color PanelColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);

    private static readonly string[] LanguageNames = { "Türkçe", "English", "Русский" };
    private static readonly string[] CameraKeys = { "ui.camera.third_person", "ui.camera.top_down" };

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/Menu/Build Settings Screen (prefab only)")]
    public static void BuildMenuItem()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[SettingsScreenBuilder] Oyun çalışırken kurulamaz.");
            return;
        }

        BuildPrefab();
        AttachToMainMenuPrefab();
    }

    /// <summary>Ayarlar ekranı prefab'ını üretir. <see cref="MainMenuBuilder.BuildAll"/> da bunu çağırır.</summary>
    public static void BuildPrefab()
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
        Debug.Log("[SettingsScreenBuilder] Ayarlar ekranı hazır: " + PrefabPath);
    }

    /// <summary>Hazır prefab'ı mevcut MainMenuScreen prefab'ının içine koyar ve MainMenuController.settingsScreen alanına bağlar.</summary>
    public static void AttachToMainMenuPrefab()
    {
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (screenPrefab == null)
        {
            Debug.LogError("[SettingsScreenBuilder] Ayarlar prefab'ı bulunamadı: " + PrefabPath);
            return;
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(MainMenuPrefabPath);
        try
        {
            var controller = contents.GetComponent<MainMenuController>();
            if (controller == null)
            {
                Debug.LogError("[SettingsScreenBuilder] MainMenuScreen prefab'ında MainMenuController bulunamadı.");
                return;
            }

            Transform old = contents.transform.Find("SettingsScreen");
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(screenPrefab, contents.transform);
            instance.name = "SettingsScreen";
            Stretch((RectTransform)instance.transform);
            instance.SetActive(false);

            var so = new SerializedObject(controller);
            so.FindProperty("settingsScreen").objectReferenceValue = instance;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, MainMenuPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[SettingsScreenBuilder] Ayarlar ekranı MainMenuScreen prefab'ına bağlandı.");
    }

    // ───────────────────────── Ekran ─────────────────────────

    private static void BuildScreen()
    {
        GameObject root = NewObject("SettingsScreen", null);
        Stretch(Rect(root));

        // Menünün üstünü kaplayan koyu perde; arkadaki butonlara tıklamayı da engeller.
        var dim = root.AddComponent<Image>();
        dim.color = DimColor;
        dim.raycastTarget = true;

        var screen = root.AddComponent<SettingsScreen>();

        // ── Üst çubuk: geri, başlık ──
        Button back = AddBackButton(root.transform);

        TextMeshProUGUI title = AddText(root.transform, "Title", _fontExtraBold, "Settings",
            40, 68, true, Color.white, TextAlignmentOptions.Center, false);
        Anchor(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 100f));
        title.gameObject.AddComponent<Localize>().SetKey("ui.settings");

        // ── Panel ──
        GameObject panel = NewObject("Panel", root.transform);
        Anchor(Rect(panel), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(900f, 400f));
        var panelImage = panel.AddComponent<Image>();
        panelImage.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        panelImage.type = Image.Type.Sliced;
        panelImage.color = PanelColor;
        panelImage.pixelsPerUnitMultiplier = 1f;
        panelImage.raycastTarget = false;

        var layout = panel.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 40, 44);
        layout.spacing = 22;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = panel.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // ── Ses ──
        Toggle musicToggle = AddToggle(panel.transform, "MusicToggle", "ui.music");
        Toggle sfxToggle = AddToggle(panel.transform, "SfxToggle", "ui.sfx");

        // ── Dil ──
        AddSectionLabel(panel.transform, "LanguageLabel", "ui.language");
        GameObject languageRow = AddOptionRow(panel.transform, "LanguageRow");
        var languageViews = new OptionRefs[LanguageNames.Length];
        for (int i = 0; i < LanguageNames.Length; i++)
            languageViews[i] = AddOptionButton(languageRow.transform, "Language_" + i, LanguageNames[i], null);

        // ── Kamera ──
        AddSectionLabel(panel.transform, "CameraLabel", "ui.camera");
        GameObject cameraRow = AddOptionRow(panel.transform, "CameraRow");
        var cameraViews = new OptionRefs[CameraKeys.Length];
        for (int i = 0; i < CameraKeys.Length; i++)
            cameraViews[i] = AddOptionButton(cameraRow.transform, "Camera_" + i, null, CameraKeys[i]);

        // ── Hesap: giriş düğmesi + durum metni ──
        GameObject accountRow = AddOptionRow(panel.transform, "AccountRow");
        Button loginButton = AddOptionButton(accountRow.transform, "LoginButton", null, "ui.login").button;
        Localize loginStatus = AddAccountStatus(accountRow.transform);

        // ── Referansları bağla ──
        var so = new SerializedObject(screen);
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("musicToggle").objectReferenceValue = musicToggle;
        so.FindProperty("sfxToggle").objectReferenceValue = sfxToggle;
        WriteOptions(so.FindProperty("languageOptions"), languageViews);
        WriteOptions(so.FindProperty("cameraOptions"), cameraViews);
        so.FindProperty("loginButton").objectReferenceValue = loginButton;
        so.FindProperty("loginStatus").objectReferenceValue = loginStatus;
        so.FindProperty("spriteNormal").objectReferenceValue = LoadSprite(UIPack + "Blue/" + ButtonSpriteName);
        so.FindProperty("spriteSelected").objectReferenceValue = LoadSprite(UIPack + "Green/" + ButtonSpriteName);
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
    }

    private struct OptionRefs
    {
        public Button button;
        public Image background;
        public GameObject checkmark;
    }

    private static void WriteOptions(SerializedProperty array, OptionRefs[] views)
    {
        array.arraySize = views.Length;
        for (int i = 0; i < views.Length; i++)
        {
            SerializedProperty element = array.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("button").objectReferenceValue = views[i].button;
            element.FindPropertyRelative("background").objectReferenceValue = views[i].background;
            element.FindPropertyRelative("checkmark").objectReferenceValue = views[i].checkmark;
        }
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

    /// <summary>Giriş düğmesinin yanındaki durum metni ("Liderlik tablosu ve bulut kaydı için" / "Giriş yapıldı").</summary>
    private static Localize AddAccountStatus(Transform parent)
    {
        TextMeshProUGUI text = AddText(parent, "LoginStatus", _fontMedium, "",
            20, 28, true, new Color(0.92f, 0.95f, 1f), TextAlignmentOptions.MidlineLeft, true);
        var localize = text.gameObject.AddComponent<Localize>();
        localize.SetKey("ui.login_hint");
        var le = text.gameObject.AddComponent<LayoutElement>();
        le.minWidth = 0;
        le.preferredWidth = 0;
        le.flexibleWidth = 1.6f;
        le.minHeight = le.preferredHeight = 80;
        return localize;
    }

    private static Toggle AddToggle(Transform parent, string name, string key)
    {
        GameObject go = Instantiate(UIDir + "Toggle.prefab", parent);
        go.name = name;

        var le = go.GetComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 72;
        le.minWidth = 0;
        le.preferredWidth = -1;
        le.flexibleWidth = 1;

        go.transform.Find("Label").GetComponent<Localize>().SetKey(key);
        return go.GetComponent<Toggle>();
    }

    private static void AddSectionLabel(Transform parent, string name, string key)
    {
        TextMeshProUGUI text = AddText(parent, name, _fontBold, "Label",
            24, 32, true, new Color(0.92f, 0.95f, 1f), TextAlignmentOptions.MidlineLeft, false);
        text.gameObject.AddComponent<Localize>().SetKey(key);
        var le = text.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 40;
    }

    private static GameObject AddOptionRow(Transform parent, string name)
    {
        GameObject row = NewObject(name, parent);
        var layout = row.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var le = row.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 80;
        return row;
    }

    /// <summary>Seçenek butonu. <paramref name="text"/> verilirse sabit metin (dil adı), <paramref name="key"/> verilirse yerelleştirilmiş metin.</summary>
    private static OptionRefs AddOptionButton(Transform parent, string name, string text, string key)
    {
        GameObject go = Instantiate(UIDir + "Button_Blue.prefab", parent);
        go.name = name;

        var le = go.GetComponent<LayoutElement>();
        le.minWidth = 0;
        le.preferredWidth = 0;
        le.flexibleWidth = 1;
        le.minHeight = le.preferredHeight = 80;

        Transform labelTransform = go.transform.Find("Content/Label");
        var label = labelTransform.GetComponent<TMP_Text>();
        var localize = labelTransform.GetComponent<Localize>();
        if (key != null)
        {
            localize.SetKey(key);
        }
        else
        {
            // Dil adları kendi yazısıyla yazılır ve çevrilmez.
            Object.DestroyImmediate(localize);
            label.text = text;
        }

        // Seçili olduğunu renge ek olarak onay işaretiyle de göster.
        Transform iconTransform = go.transform.Find("Content/Icon");
        GameObject checkmark = null;
        if (iconTransform != null)
        {
            iconTransform.GetComponent<Image>().sprite = LoadSprite(Icons + "checkmark.png");
            iconTransform.gameObject.SetActive(false);
            checkmark = iconTransform.gameObject;
        }

        return new OptionRefs
        {
            button = go.GetComponent<Button>(),
            background = go.GetComponent<Image>(),
            checkmark = checkmark
        };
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
        if (sprite == null) Debug.LogWarning("[SettingsScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
