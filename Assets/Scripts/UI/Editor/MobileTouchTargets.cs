using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mobil dokunma hedefi kuralları (idempotent):
///  - Button en az 112, Toggle en az 100 referans birim yüksekliğinde (kare ikon butonlar genişlikte de).
///  - Dokunmatikte tutulamayan ince Scrollbar sadece gösterge olur (etkileşimsiz, raycast almaz).
///  - GarageScreen CarList'i dikey ScrollRect içine alınır (çok araçta ekrandan taşmasın).
/// UI builder script'leri prefab'ları sıfırdan ürettiği için, Assets/Prefabs/UI altında içe aktarılan
/// her prefab otomatik olarak bu kurallardan geçer; elle çalıştırmak için:
///   Parking School/UI/Enforce Mobile Touch Targets
/// </summary>
public static class MobileTouchTargets
{
    public const float MinButton = 112f;
    public const float MinToggle = 100f;
    public const string UiDir = "Assets/Prefabs/UI";

    [MenuItem("Parking School/UI/Enforce Mobile Touch Targets")]
    public static void EnforceAll()
    {
        int changed = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { UiDir }))
        {
            if (ProcessPrefab(AssetDatabase.GUIDToAssetPath(guid))) changed++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[MobileTouchTargets] Güncellenen prefab sayısı: " + changed);
    }

    public static bool ProcessPrefab(string path)
    {
        GameObject root = null;
        try
        {
            root = PrefabUtility.LoadPrefabContents(path);
            bool changed = Enforce(root);
            if (changed) PrefabUtility.SaveAsPrefabAsset(root, path);
            return changed;
        }
        finally
        {
            if (root != null) PrefabUtility.UnloadPrefabContents(root);
        }
    }

    public static bool Enforce(GameObject root)
    {
        bool changed = false;
        foreach (Selectable s in root.GetComponentsInChildren<Selectable>(true))
        {
            if (s is Button || s is Toggle) changed |= EnforceSize(s, s is Toggle ? MinToggle : MinButton);
            else if (s is Scrollbar) changed |= MakeScrollbarIndicator((Scrollbar)s);
        }
        changed |= FitButtonRows(root);
        changed |= EnsureGarageScroll(root);
        return changed;
    }

    private static bool EnforceSize(Selectable s, float min)
    {
        RectTransform rt = (RectTransform)s.transform;
        LayoutElement le = s.GetComponent<LayoutElement>();
        LayoutGroup parentLg = rt.parent != null ? rt.parent.GetComponent<LayoutGroup>() : null;
        bool inLayout = parentLg != null && (le == null || !le.ignoreLayout);
        bool changed = false;

        float curW = le != null && le.preferredWidth > 0 ? le.preferredWidth : rt.sizeDelta.x;
        float curH = le != null && le.preferredHeight > 0 ? le.preferredHeight : rt.sizeDelta.y;
        bool square = Mathf.Abs(curW - curH) <= 8f && Mathf.Max(curW, curH) <= 140f;
        bool widthLayoutControlled = le != null && (le.preferredWidth > 0 || le.minWidth > 0);

        if (le != null)
        {
            if (le.minHeight < min) { le.minHeight = min; changed = true; }
            if (le.preferredHeight < min) { le.preferredHeight = min; changed = true; }
            if (square && widthLayoutControlled)
            {
                if (le.minWidth < min) { le.minWidth = min; changed = true; }
                if (le.preferredWidth < min) { le.preferredWidth = min; changed = true; }
            }
        }
        else if (inLayout)
        {
            le = s.gameObject.AddComponent<LayoutElement>();
            le.minHeight = min;
            le.preferredHeight = min;
            changed = true;
        }

        if (!inLayout)
        {
            bool vFixed = Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y);
            bool hFixed = Mathf.Approximately(rt.anchorMin.x, rt.anchorMax.x);
            if (vFixed && rt.sizeDelta.y < min)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, min);
                changed = true;
            }
            if (square && hFixed && rt.sizeDelta.x < min)
            {
                rt.sizeDelta = new Vector2(min, rt.sizeDelta.y);
                changed = true;
            }
        }
        return changed;
    }

    private static bool MakeScrollbarIndicator(Scrollbar sb)
    {
        bool changed = false;
        if (sb.interactable) { sb.interactable = false; changed = true; }

        ColorBlock c = sb.colors;
        if (c.disabledColor != c.normalColor)
        {
            c.disabledColor = c.normalColor;
            sb.colors = c;
            changed = true;
        }

        foreach (Graphic g in sb.GetComponentsInChildren<Graphic>(true))
        {
            if (g.raycastTarget) { g.raycastTarget = false; changed = true; }
        }
        return changed;
    }


    // Buton içeren sabit yükseklikli yatay satırlar (HUD sağ üst, giriş paneli vb.) büyüyen butona uysun.
    private static bool FitButtonRows(GameObject root)
    {
        bool changed = false;
        foreach (HorizontalLayoutGroup hlg in root.GetComponentsInChildren<HorizontalLayoutGroup>(true))
        {
            if (hlg.GetComponent<ContentSizeFitter>() != null) continue;
            RectTransform rt = (RectTransform)hlg.transform;
            if (!Mathf.Approximately(rt.anchorMin.y, rt.anchorMax.y)) continue;

            float tallest = 0f;
            for (int i = 0; i < rt.childCount; i++)
            {
                Transform c = rt.GetChild(i);
                if (c.GetComponent<Button>() == null) continue;
                LayoutElement le = c.GetComponent<LayoutElement>();
                float h = le != null && le.preferredHeight > 0 ? le.preferredHeight : ((RectTransform)c).sizeDelta.y;
                if (h > tallest) tallest = h;
            }
            if (tallest <= 0f) continue;

            float needed = tallest + hlg.padding.top + hlg.padding.bottom;
            if (rt.sizeDelta.y < needed - 0.01f)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, needed);
                changed = true;
            }
        }
        return changed;
    }

    private static bool EnsureGarageScroll(GameObject root)
    {
        if (root.name != "GarageScreen") return false;

        Transform found = FindDeep(root.transform, "CarList");
        RectTransform list = found as RectTransform;
        if (list == null || list.GetComponentInParent<ScrollRect>() != null) return false;

        RectTransform parent = list.parent as RectTransform;
        float width = list.sizeDelta.x;
        float left = list.anchoredPosition.x;

        GameObject go = new GameObject("CarScroll",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
        RectTransform srt = (RectTransform)go.transform;
        srt.SetParent(parent, false);
        srt.SetSiblingIndex(list.GetSiblingIndex());

        // Sol kenarda sabit genişlik, dikeyde tüm alan: üstte 160 (geri butonu), altta 40 boşluk.
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(0f, 1f);
        srt.pivot = new Vector2(0f, 0.5f);
        srt.sizeDelta = new Vector2(width, -200f);
        srt.anchoredPosition = new Vector2(left, -60f);

        list.SetParent(srt, false);
        list.anchorMin = new Vector2(0f, 1f);
        list.anchorMax = new Vector2(1f, 1f);
        list.pivot = new Vector2(0.5f, 1f);
        list.anchoredPosition = Vector2.zero;
        list.sizeDelta = new Vector2(0f, list.sizeDelta.y);

        ContentSizeFitter csf = list.GetComponent<ContentSizeFitter>();
        if (csf == null) csf = list.gameObject.AddComponent<ContentSizeFitter>();
        csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        VerticalLayoutGroup vlg = list.GetComponent<VerticalLayoutGroup>();
        if (vlg != null)
        {
            vlg.childControlWidth = true;
            vlg.childForceExpandWidth = true;
        }

        Image img = go.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;

        ScrollRect sr = go.GetComponent<ScrollRect>();
        sr.content = list;
        sr.viewport = srt;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.inertia = true;
        sr.decelerationRate = 0.135f;
        sr.scrollSensitivity = 45f;
        return true;
    }

    private static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform r = FindDeep(t.GetChild(i), name);
            if (r != null) return r;
        }
        return null;
    }
}

/// <summary>Builder script'leri UI prefab'larını yeniden ürettiğinde kuralları otomatik geri uygular.</summary>
public class TouchTargetPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        List<string> paths = new List<string>();
        foreach (string p in imported)
        {
            if (p.StartsWith(MobileTouchTargets.UiDir + "/") && p.EndsWith(".prefab")) paths.Add(p);
        }
        if (paths.Count == 0) return;

        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (string p in paths) MobileTouchTargets.ProcessPrefab(p);
            AssetDatabase.SaveAssets();
        };
    }
}
