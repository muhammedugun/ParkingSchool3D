using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 6.4: Oyun içi HUD prefab'ını üretir (Assets/Prefabs/UI/HUD.prefab).
/// Menü: Parking School > UI > Build HUD Prefab
/// Önce UIPrefabBuilder (6.3) çalışmış olmalıdır; HUD, onun Button/IconButton/Panel prefab'larını kullanır.
/// </summary>
public static class HudPrefabBuilder
{
    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string FontDir = "Assets/Fonts/";

    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.85f);

    private static Scene _scene;
    private static TMP_FontAsset _fontExtraBold, _fontBold, _fontMedium;

    [MenuItem("Parking School/UI/Build HUD Prefab")]
    public static void Build()
    {
        _fontExtraBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-ExtraBold SDF.asset");
        _fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Bold SDF.asset");
        _fontMedium = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Medium SDF.asset");

        _scene = EditorSceneManager.NewPreviewScene();
        try
        {
            BuildHud();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[HudPrefabBuilder] HUD prefab'ı hazır: " + UIDir + "HUD.prefab");
    }

    private static void BuildHud()
    {
        GameObject hud = NewObject("HUD", null);
        Stretch(Rect(hud));
        var controller = hud.AddComponent<HudController>();

        // ── Sol üst: sınıf / seviye ──
        GameObject levelInfo = NewObject("LevelInfo", hud.transform);
        Anchor(Rect(levelInfo), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -36), new Vector2(620, 72));
        AddPill(levelInfo);
        TextMeshProUGUI levelLabel = AddText(levelInfo.transform, "LevelLabel", _fontBold, "Level",
            24, 38, true, Color.white, TextAlignmentOptions.MidlineLeft);
        Stretch(levelLabel.rectTransform);
        levelLabel.rectTransform.offsetMin = new Vector2(28, 6);
        levelLabel.rectTransform.offsetMax = new Vector2(-28, -6);

        // ── Üst orta: yıldızlar + çarpma sayacı ──
        GameObject starsGroup = NewObject("StarsGroup", hud.transform);
        Anchor(Rect(starsGroup), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -30), new Vector2(400, 134));
        AddPill(starsGroup);
        var vlg = starsGroup.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 12, 12);
        vlg.spacing = 4;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        GameObject starsRow = NewObject("StarsRow", starsGroup.transform);
        var hlg = starsRow.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 14;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        var rowLe = starsRow.AddComponent<LayoutElement>();
        rowLe.minHeight = rowLe.preferredHeight = 68;

        Sprite starSprite = LoadSprite(Icons + "star.png");
        var starImages = new Image[3];
        for (int i = 0; i < starImages.Length; i++)
        {
            GameObject star = NewObject("Star" + (i + 1), starsRow.transform);
            var img = star.AddComponent<Image>();
            img.sprite = starSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var le = star.AddComponent<LayoutElement>();
            le.minWidth = le.minHeight = 64;
            le.preferredWidth = le.preferredHeight = 64;
            starImages[i] = img;
        }

        TextMeshProUGUI collisionLabel = AddText(starsGroup.transform, "CollisionLabel", _fontMedium, "Collisions: 0/3",
            20, 26, true, new Color(0.88f, 0.92f, 0.97f), TextAlignmentOptions.Center);
        var colLe = collisionLabel.gameObject.AddComponent<LayoutElement>();
        colLe.minHeight = colLe.preferredHeight = 34;

        // ── Sağ üst: süre, yeniden başlat, duraklat ──
        GameObject topRight = NewObject("TopRight", hud.transform);
        Anchor(Rect(topRight), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -26), new Vector2(520, 96));
        var trl = topRight.AddComponent<HorizontalLayoutGroup>();
        trl.spacing = 16;
        trl.childAlignment = TextAnchor.MiddleRight;
        trl.childControlWidth = true;
        trl.childControlHeight = true;
        trl.childForceExpandWidth = false;
        trl.childForceExpandHeight = false;

        GameObject timerRoot = NewObject("Timer", topRight.transform);
        AddPill(timerRoot);
        var timerLe = timerRoot.AddComponent<LayoutElement>();
        timerLe.minWidth = timerLe.preferredWidth = 190;
        timerLe.minHeight = timerLe.preferredHeight = 72;
        TextMeshProUGUI timerText = AddText(timerRoot.transform, "TimerText", _fontExtraBold, "00:00",
            30, 44, true, Color.white, TextAlignmentOptions.Center);
        Stretch(timerText.rectTransform);
        timerText.rectTransform.offsetMin = new Vector2(12, 4);
        timerText.rectTransform.offsetMax = new Vector2(-12, -4);

        Button restartButton = AddIconButton(topRight.transform, "RestartButton", "IconButton_Yellow", "return.png");
        Button pauseButton = AddIconButton(topRight.transform, "PauseButton", "IconButton_Blue", "pause.png");

        // ── Duraklatma paneli ──
        GameObject pausePanelRoot = NewObject("PausePanel", hud.transform);
        Stretch(Rect(pausePanelRoot));

        GameObject dim = NewObject("Dim", pausePanelRoot.transform);
        Stretch(Rect(dim));
        var dimImg = dim.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.55f);
        dimImg.raycastTarget = true; // arkadaki butonlara tıklanmasın

        GameObject panel = Instantiate(UIDir + "Panel.prefab", pausePanelRoot.transform);
        Rect(panel).sizeDelta = new Vector2(640, 400);
        SetKey(panel.transform.Find("Title"), "ui.paused");
        panel.transform.Find("Content/BodyText").gameObject.SetActive(false);

        Transform content = panel.transform.Find("Content");
        Button resumeButton = AddTextButton(content, "ResumeButton", "Button_Green", "ui.resume");
        Button pauseRestartButton = AddTextButton(content, "RestartButton", "Button_Blue", "ui.restart");
        Button pauseSettingsButton = AddTextButton(content, "SettingsButton", "Button_Yellow", "ui.settings");
        Button pauseMenuButton = AddTextButton(content, "MenuButton", "Button_Red", "ui.main_menu");
        pauseMenuButton.gameObject.AddComponent<LoadMenuButton>();

        // ── Ayarlar ekranı (ses, dil, kamera): pause panelinin üstünde açılır, Geri butonu panele döndürür ──
        GameObject settingsScreenRoot = null;
        var settingsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SettingsScreenBuilder.PrefabPath);
        if (settingsPrefab != null)
        {
            settingsScreenRoot = Instantiate(SettingsScreenBuilder.PrefabPath, hud.transform);
            settingsScreenRoot.name = "SettingsScreen";
            Stretch(Rect(settingsScreenRoot));
        }
        else
        {
            Debug.LogWarning("[HudPrefabBuilder] SettingsScreen prefab'ı yok; önce 'Parking School > Menu > Build Settings Screen (prefab only)' çalıştırın. Pause menüsünde Ayarlar butonu çalışmaz.");
        }

        // ── Referansları bağla ──
        var so = new SerializedObject(controller);
        so.FindProperty("levelLabel").objectReferenceValue = levelLabel;
        SerializedProperty stars = so.FindProperty("starImages");
        stars.arraySize = starImages.Length;
        for (int i = 0; i < starImages.Length; i++)
            stars.GetArrayElementAtIndex(i).objectReferenceValue = starImages[i];
        so.FindProperty("collisionLabel").objectReferenceValue = collisionLabel;
        so.FindProperty("timerRoot").objectReferenceValue = timerRoot;
        so.FindProperty("timerText").objectReferenceValue = timerText;
        so.FindProperty("pauseButton").objectReferenceValue = pauseButton;
        so.FindProperty("restartButton").objectReferenceValue = restartButton;
        so.FindProperty("pausePanel").objectReferenceValue = pausePanelRoot;
        so.FindProperty("resumeButton").objectReferenceValue = resumeButton;
        so.FindProperty("pauseRestartButton").objectReferenceValue = pauseRestartButton;
        so.FindProperty("settingsButton").objectReferenceValue = pauseSettingsButton;
        so.FindProperty("settingsScreen").objectReferenceValue = settingsScreenRoot;
        so.ApplyModifiedPropertiesWithoutUndo();

        pausePanelRoot.SetActive(false);
        if (settingsScreenRoot != null) settingsScreenRoot.SetActive(false);
        timerRoot.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(hud, UIDir + "HUD.prefab");
        Object.DestroyImmediate(hud);
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    private static Button AddIconButton(Transform parent, string name, string prefabName, string iconFile)
    {
        GameObject go = Instantiate(UIDir + prefabName + ".prefab", parent);
        go.name = name;
        var icon = go.transform.Find("Icon").GetComponent<Image>();
        icon.sprite = LoadSprite(Icons + iconFile);
        return go.GetComponent<Button>();
    }

    private static Button AddTextButton(Transform parent, string name, string prefabName, string key)
    {
        GameObject go = Instantiate(UIDir + prefabName + ".prefab", parent);
        go.name = name;
        SetKey(go.transform.Find("Content/Label"), key);
        return go.GetComponent<Button>();
    }

    private static void SetKey(Transform labelTransform, string key)
    {
        var localize = labelTransform.GetComponent<Localize>();
        localize.SetKey(key);
    }

    private static GameObject Instantiate(string prefabPath, Transform parent)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null) throw new System.Exception("Prefab bulunamadı (önce UIPrefabBuilder çalışmalı): " + prefabPath);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, _scene);
        go.transform.SetParent(parent, false);
        return go;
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
        if (sprite == null) Debug.LogWarning("[HudPrefabBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
