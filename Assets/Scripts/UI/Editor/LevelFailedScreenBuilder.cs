using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 6.7: Başarısız ekranı prefab'ını üretir (Assets/Prefabs/UI/LevelFailedScreen.prefab).
/// Menü: Parking School > UI > Build Level Failed Screen Prefab
/// Önce UIPrefabBuilder (6.3) çalışmış olmalıdır; ekran onun Button/Panel prefab'larını kullanır.
/// </summary>
public static class LevelFailedScreenBuilder
{
    private const string UIDir = "Assets/Prefabs/UI/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";

    private static readonly Color TitleColor = new Color(1f, 0.45f, 0.40f, 1f);

    private static Scene _scene;

    [MenuItem("Parking School/UI/Build Level Failed Screen Prefab")]
    public static void Build()
    {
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
        Debug.Log("[LevelFailedScreenBuilder] Başarısız ekranı hazır: " + UIDir + "LevelFailedScreen.prefab");
    }

    private static void BuildScreen()
    {
        GameObject root = NewObject("LevelFailedScreen", null);
        Stretch(Rect(root));
        var controller = root.AddComponent<LevelFailedController>();

        // Açılıp kapanan içerik: bileşenin kendisi hep aktif kalır (olaylara abone kalması için).
        GameObject screen = NewObject("Screen", root.transform);
        Stretch(Rect(screen));

        GameObject dim = NewObject("Dim", screen.transform);
        Stretch(Rect(dim));
        var dimImg = dim.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.55f);
        dimImg.raycastTarget = true; // arkadaki HUD butonlarına tıklanmasın

        GameObject panel = Instantiate(UIDir + "Panel.prefab", screen.transform);
        Rect(panel).sizeDelta = new Vector2(700, 400);

        Transform title = panel.transform.Find("Title");
        SetKey(title, "ui.level_failed");
        title.GetComponent<TMP_Text>().color = TitleColor;

        // Başarısızlık nedeni: Panel'in gövde metni (anahtarı çalışma anında nedene göre atanır).
        Transform body = panel.transform.Find("Content/BodyText");
        body.gameObject.SetActive(true);
        var reasonLabel = body.GetComponent<Localize>();
        reasonLabel.SetKey("ui.fail_collisions");

        Transform content = panel.transform.Find("Content");
        // Sıra: ana buton (Tekrar Dene) büyük ve üstte; reklam (Devam Et - Video) küçük ve altta.
        Button retryButton = AddTextButton(content, "RetryButton", "Button_Blue", "ui.retry", "return.png");
        Button continueButton = AddTextButton(content, "ContinueButton", "Button_Yellow", "ui.continue_video", "video.png");
        SizeButton(retryButton, 460, 108, 48);
        SizeButton(continueButton, 300, 64, 28);
        AddMenuCornerButton(screen.transform);

        // ── Referansları bağla ──
        var so = new SerializedObject(controller);
        so.FindProperty("screenRoot").objectReferenceValue = screen;
        so.FindProperty("panel").objectReferenceValue = Rect(panel);
        so.FindProperty("reasonLabel").objectReferenceValue = reasonLabel;
        so.FindProperty("retryButton").objectReferenceValue = retryButton;
        so.FindProperty("continueButton").objectReferenceValue = continueButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        screen.SetActive(false);

        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "LevelFailedScreen.prefab");
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    // CrazyGames: ana buton belirgin, reklam butonu küçük ve en sonda.
    private static void SizeButton(Button button, float width, float height, float fontSize)
    {
        var le = button.GetComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = width;
        le.preferredHeight = le.minHeight = height;
        var label = button.transform.Find("Content/Label").GetComponent<TMPro.TMP_Text>();
        label.fontSize = fontSize;
        if (label.enableAutoSizing) label.fontSizeMax = fontSize;
    }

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

    private static Sprite LoadSprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[LevelFailedScreenBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }
}
