using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Adım 6.5: Öğretici ipuçları prefab'ını üretir (Assets/Prefabs/UI/TutorialHints.prefab).
/// Menü: Parking School > UI > Build Tutorial Hints Prefab
/// Menü: Parking School > UI > Reset Tutorial Progress (ipuçlarını yeniden gösterir)
/// Önce 6.1 (fontlar) ve 6.2 (yerelleştirme: tut.* anahtarları) tamamlanmış olmalıdır.
/// </summary>
public static class TutorialHintsBuilder
{
    private const string UIDir = "Assets/Prefabs/UI/";
    private const string UIPack = "Assets/ThirdParty/Kenney/UIPack/PNG/";
    private const string Icons = "Assets/ThirdParty/Kenney/GameIcons/PNG/White/2x/";
    private const string Keys = "Assets/ThirdParty/Kenney/InputPrompts/Keyboard & Mouse/Default/";
    private const string FontDir = "Assets/Fonts/";

    private const float KeyIconHeight = 72f;

    private static readonly Color PillColor = new Color(0.12f, 0.16f, 0.25f, 0.88f);
    private static readonly Color ArrowColor = new Color(1f, 0.90f, 0.15f, 1f);
    private static readonly Color GreenColor = new Color(0.35f, 1f, 0.45f, 1f);
    private static readonly Color WarningColor = new Color(1f, 0.35f, 0.30f, 1f);
    private static readonly Color CautionColor = new Color(1f, 0.76f, 0.20f, 1f);
    private static readonly Color OneWayColor = new Color(0.45f, 0.80f, 1f, 1f);
    private static readonly Color IceColor = new Color(0.60f, 0.88f, 1f, 1f);

    private static Scene _scene;
    private static TMP_FontAsset _fontBold;

    [MenuItem("Parking School/UI/Build Tutorial Hints Prefab")]
    public static void Build()
    {
        _fontBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontDir + "Rubik-Bold SDF.asset");

        _scene = EditorSceneManager.NewPreviewScene();
        try
        {
            BuildHints();
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(_scene);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[TutorialHintsBuilder] Prefab hazır: " + UIDir + "TutorialHints.prefab");
    }

    [MenuItem("Parking School/UI/Reset Tutorial Progress")]
    public static void ResetProgress()
    {
        TutorialHints.ResetProgress();
        Debug.Log("[TutorialHintsBuilder] Öğretici ipuçları ilerlemesi sıfırlandı; Seviye 1'de yeniden gösterilecek.");
    }

    private static void BuildHints()
    {
        GameObject root = NewObject("TutorialHints", null);
        Stretch(Rect(root));
        var hints = root.AddComponent<TutorialHints>();

        // ── Park oku (en altta çizilir; ipuçlarının arkasında kalır) ──
        GameObject arrow = NewObject("Arrow", root.transform);
        RectTransform arrowRect = Rect(arrow);
        Anchor(arrowRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
        CanvasGroup arrowGroup = AddHiddenGroup(arrow);

        GameObject arrowImage = NewObject("ArrowImage", arrow.transform);
        Anchor(Rect(arrowImage), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));

        Sprite arrowSprite = LoadSprite(Icons + "arrowUp.png");
        AddArrowPart(arrowImage.transform, "Shadow", arrowSprite, new Color(0f, 0f, 0f, 0.45f), new Vector2(5f, -5f));
        AddArrowPart(arrowImage.transform, "Fill", arrowSprite, ArrowColor, Vector2.zero);

        // ── Alt orta: Sür (WASD / ok tuşları) ──
        GameObject drive = CreateHintPanel(root.transform, "DriveHint", BottomCenter(), out CanvasGroup driveGroup);
        AddKeyIcon(drive.transform, "keyboard_w.png");
        AddKeyIcon(drive.transform, "keyboard_a.png");
        AddKeyIcon(drive.transform, "keyboard_s.png");
        AddKeyIcon(drive.transform, "keyboard_d.png");
        AddSeparator(drive.transform, "/");
        AddKeyIcon(drive.transform, "keyboard_arrow_up.png");
        AddKeyIcon(drive.transform, "keyboard_arrow_left.png");
        AddKeyIcon(drive.transform, "keyboard_arrow_down.png");
        AddKeyIcon(drive.transform, "keyboard_arrow_right.png");
        AddLabel(drive.transform, "tut.drive", "Drive");

        // ── Alt orta: Park et ──
        GameObject park = CreateHintPanel(root.transform, "ParkHint", BottomCenter(), out CanvasGroup parkGroup);
        AddIcon(park.transform, "ParkIcon", LoadSprite(Icons + "arrowDown.png"), GREEN(), 48f);
        // Park ipucu yalnızca ikon: yönü zaten ok ve yeşil alan gösteriyor, metin gereksiz.

        // ── Alt orta: El freni (Space) ──
        GameObject brake = CreateHintPanel(root.transform, "BrakeHint", BottomCenter(), out CanvasGroup brakeGroup);
        AddKeyIcon(brake.transform, "keyboard_space.png");
        AddLabel(brake.transform, "tut.handbrake", "Handbrake");

        // ── Alt sol: Kamera (C) ──
        GameObject camera = CreateHintPanel(root.transform, "CameraHint", BottomLeft(), out CanvasGroup cameraGroup);
        AddKeyIcon(camera.transform, "keyboard_c.png");
        AddLabel(camera.transform, "tut.camera", "Camera");

        // ── Alt sol: Yeniden başlat (R) ──
        GameObject restart = CreateHintPanel(root.transform, "RestartHint", BottomLeft(), out CanvasGroup restartGroup);
        AddKeyIcon(restart.transform, "keyboard_r.png");
        AddLabel(restart.transform, "tut.restart", "Restart");

        // ── Alt orta: Yanlış yön uyarıları (park yönü kuralı olan seviyelerde) ──
        GameObject wrongForward = CreateHintPanel(root.transform, "WrongForwardHint", BottomCenter(), out CanvasGroup wrongForwardGroup);
        AddIcon(wrongForward.transform, "WarnIcon", LoadSprite(Icons + "warning.png"), WarningColor, 48f);
        AddIcon(wrongForward.transform, "DirectionIcon", LoadSprite(Icons + "arrowUp.png"), Color.white, 48f);
        AddLabel(wrongForward.transform, "tut.wrongForward", "Forward");

        GameObject wrongReverse = CreateHintPanel(root.transform, "WrongReverseHint", BottomCenter(), out CanvasGroup wrongReverseGroup);
        AddIcon(wrongReverse.transform, "WarnIcon", LoadSprite(Icons + "warning.png"), WarningColor, 48f);
        AddIcon(wrongReverse.transform, "DirectionIcon", LoadSprite(Icons + "arrowDown.png"), Color.white, 48f);
        AddLabel(wrongReverse.transform, "tut.wrongReverse", "Reverse");

        // ── Referansları bağla ──
        // ── Alt orta: Yeni mekanik ipuçları (ilk karşılaşmada bir kez; ikon ağırlıklı, tek/iki kelime) ──
        GameObject barrier = CreateHintPanel(root.transform, "BarrierHint", BottomCenter(), out CanvasGroup barrierGroup);
        AddIcon(barrier.transform, "BarrierIcon", LoadSprite(Icons + "stop.png"), WarningColor, 48f);
        AddLabel(barrier.transform, "tut.barrier", "Wait");

        GameObject movingCar = CreateHintPanel(root.transform, "MovingCarHint", BottomCenter(), out CanvasGroup movingCarGroup);
        AddIcon(movingCar.transform, "MovingCarIcon", LoadSprite(Icons + "warning.png"), CautionColor, 48f);
        AddLabel(movingCar.transform, "tut.movingCar", "Watch out");

        GameObject oneWay = CreateHintPanel(root.transform, "OneWayHint", BottomCenter(), out CanvasGroup oneWayGroup);
        AddIcon(oneWay.transform, "OneWayIcon", LoadSprite(Icons + "arrowRight.png"), OneWayColor, 48f);
        AddLabel(oneWay.transform, "tut.oneWay", "One way");

        GameObject ice = CreateHintPanel(root.transform, "IceHint", BottomCenter(), out CanvasGroup iceGroup);
        AddIcon(ice.transform, "IceIcon", LoadSprite(Icons + "warning.png"), IceColor, 48f);
        AddLabel(ice.transform, "tut.ice", "Slippery");

        GameObject ramp = CreateHintPanel(root.transform, "RampHint", BottomCenter(), out CanvasGroup rampGroup);
        AddIcon(ramp.transform, "RampIcon", LoadSprite(Icons + "arrowUp.png"), GreenColor, 48f);
        AddLabel(ramp.transform, "tut.ramp", "Ramp");

        var so = new SerializedObject(hints);
        so.FindProperty("driveHint").objectReferenceValue = driveGroup;
        so.FindProperty("parkHint").objectReferenceValue = parkGroup;
        so.FindProperty("brakeHint").objectReferenceValue = brakeGroup;
        so.FindProperty("cameraHint").objectReferenceValue = cameraGroup;
        so.FindProperty("restartHint").objectReferenceValue = restartGroup;
        so.FindProperty("wrongForwardHint").objectReferenceValue = wrongForwardGroup;
        so.FindProperty("wrongReverseHint").objectReferenceValue = wrongReverseGroup;
        so.FindProperty("arrowGroup").objectReferenceValue = arrowGroup;
        so.FindProperty("arrowRoot").objectReferenceValue = arrowRect;
        so.FindProperty("arrowImage").objectReferenceValue = Rect(arrowImage);
        so.FindProperty("barrierHint").objectReferenceValue = barrierGroup;
        so.FindProperty("movingCarHint").objectReferenceValue = movingCarGroup;
        so.FindProperty("oneWayHint").objectReferenceValue = oneWayGroup;
        so.FindProperty("iceHint").objectReferenceValue = iceGroup;
        so.FindProperty("rampHint").objectReferenceValue = rampGroup;
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, UIDir + "TutorialHints.prefab");
        Object.DestroyImmediate(root);
    }

    // ───────────────────────── Paneller ve parçalar ─────────────────────────

    private struct PanelAnchor
    {
        public Vector2 anchor;
        public Vector2 pivot;
        public Vector2 position;
    }

    private static PanelAnchor BottomCenter()
    {
        return new PanelAnchor { anchor = new Vector2(0.5f, 0f), pivot = new Vector2(0.5f, 0f), position = new Vector2(0f, 70f) };
    }

    private static PanelAnchor BottomLeft()
    {
        return new PanelAnchor { anchor = new Vector2(0f, 0f), pivot = new Vector2(0f, 0f), position = new Vector2(40f, 40f) };
    }

    private static Color GREEN()
    {
        return GreenColor;
    }

    private static GameObject CreateHintPanel(Transform parent, string name, PanelAnchor placement, out CanvasGroup group)
    {
        GameObject panel = NewObject(name, parent);
        Anchor(Rect(panel), placement.anchor, placement.pivot, placement.position, Vector2.zero);

        var img = panel.AddComponent<Image>();
        img.sprite = LoadSprite(UIPack + "Grey/Default/button_rectangle_depth_flat.png");
        img.type = Image.Type.Sliced;
        img.color = PillColor;
        img.pixelsPerUnitMultiplier = 1f;
        img.raycastTarget = false;

        var layout = panel.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(28, 28, 14, 18);
        layout.spacing = 12;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var fitter = panel.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        group = AddHiddenGroup(panel);
        return panel;
    }

    private static CanvasGroup AddHiddenGroup(GameObject go)
    {
        var group = go.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static void AddArrowPart(Transform parent, string name, Sprite sprite, Color color, Vector2 offset)
    {
        GameObject go = NewObject(name, parent);
        Anchor(Rect(go), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, new Vector2(80f, 80f));
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    private static void AddKeyIcon(Transform parent, string fileName)
    {
        Sprite sprite = LoadKeySprite(fileName);
        AddIcon(parent, System.IO.Path.GetFileNameWithoutExtension(fileName), sprite, Color.white, KeyIconHeight);
    }

    private static void AddIcon(Transform parent, string name, Sprite sprite, Color color, float height)
    {
        GameObject go = NewObject(name, parent);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;

        float aspect = 1f;
        if (sprite != null && sprite.rect.height > 0f) aspect = sprite.rect.width / sprite.rect.height;

        var le = go.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.minWidth = le.preferredWidth = height * aspect;
    }

    private static void AddSeparator(Transform parent, string text)
    {
        TextMeshProUGUI tmp = AddText(parent, "Separator", text, 48f, new Color(0.7f, 0.76f, 0.85f), TextAlignmentOptions.Center);
        var le = tmp.gameObject.AddComponent<LayoutElement>();
        le.minWidth = 18f;
    }

    private static void AddLabel(Transform parent, string key, string fallbackText)
    {
        TextMeshProUGUI tmp = AddText(parent, "Label", fallbackText, 48f, Color.white, TextAlignmentOptions.MidlineLeft);
        var localize = tmp.gameObject.AddComponent<Localize>();
        localize.SetKey(key);

        var le = tmp.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 48f;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string text, float size, Color color, TextAlignmentOptions alignment)
    {
        GameObject go = NewObject(name, parent);
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = _fontBold;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.raycastTarget = false;
        return tmp;
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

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

    private static Sprite LoadSprite(string path)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Debug.LogWarning("[TutorialHintsBuilder] Sprite yüklenemedi: " + path);
        return sprite;
    }

    /// <summary>InputPrompts PNG'leri varsayılan olarak Texture türündedir; UI'da kullanmak için Sprite yapılır.</summary>
    private static Sprite LoadKeySprite(string fileName)
    {
        string path = Keys + fileName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.Sprite)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return LoadSprite(path);
    }
}
