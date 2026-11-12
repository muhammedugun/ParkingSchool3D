using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// UI prefab'larını güvenli alana (çentik / sistem çubukları) uyumlu hale getirir.
/// Her ekranın kenara bağlı (anchor'ı ortada olmayan) çocuklarını, SafeAreaFitter'lı bir "SafeArea"
/// panelinin içine taşır. Tam ekran (0-1, offset 0) arka plan / Dim nesneleri yerinde kalır, böylece
/// çentik bölgesi de boyanır. Tekrar çalıştırmak güvenlidir (idempotent); builder'lar prefab'ı yeniden
/// ürettikten sonra da çalıştırılabilir.
/// </summary>
public static class SafeAreaWrapper
{
    private const string Dir = "Assets/Prefabs/UI/";
    private const string SafeName = "SafeArea";

    private static readonly string[] Prefabs =
    {
        "MainMenuScreen", "ClassSelectScreen", "SettingsScreen", "GarageScreen", "AchievementsScreen", "LeaderboardScreen",
        "HUD", "TutorialHints", "LevelEndScreen", "LevelFailedScreen",
    };

    [MenuItem("Tools/UI/Wrap Screens In Safe Area")]
    public static void Run()
    {
        int wrapped = 0;
        foreach (string name in Prefabs)
        {
            string path = Dir + name + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = Process((RectTransform)root.transform);
                if (n > 0)
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    wrapped += n;
                    Debug.Log("[SafeAreaWrapper] " + name + ": " + n + " SafeArea paneli eklendi/güncellendi.");
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[SafeAreaWrapper] Bitti. Toplam değişen panel: " + wrapped);
    }

    private static int Process(RectTransform container)
    {
        int count = 0;
        RectTransform safe = null;
        var toMove = new List<RectTransform>();
        var recurse = new List<RectTransform>();
        bool needsSafe = false;

        foreach (Transform t in container)
        {
            var k = t as RectTransform;
            if (k == null) continue;

            if (k.name == SafeName && k.GetComponent<SafeAreaFitter>() != null) { safe = k; continue; }

            // Tam ekran arka plan / Dim: yerinde kalır; içi varsa ayrıca işlenir.
            if (IsFullStretch(k))
            {
                // İç içe prefab kökü kendi asset'inde işlenir.
                if (!PrefabUtility.IsAnyPrefabInstanceRoot(k.gameObject)) recurse.Add(k);
                continue;
            }

            // MobileControls kendi SafeArea'sını çalışma anında kurar; çifte inset olmasın.
            if (k.GetComponent<MobileControls>() != null) continue;

            // İç içe bir prefab'ın parçasıysa (kök değilse) taşınamaz.
            if (PrefabUtility.IsPartOfPrefabInstance(k.gameObject) && !PrefabUtility.IsAnyPrefabInstanceRoot(k.gameObject)) continue;

            toMove.Add(k);
            if (IsEdgeAnchored(k)) needsSafe = true;
        }

        if (toMove.Count > 0 && (needsSafe || safe != null))
        {
            if (safe == null)
            {
                int index = int.MaxValue;
                foreach (var k in toMove) index = Mathf.Min(index, k.GetSiblingIndex());

                var go = new GameObject(SafeName, typeof(RectTransform));
                go.layer = container.gameObject.layer;
                safe = (RectTransform)go.transform;
                safe.SetParent(container, false);
                safe.anchorMin = Vector2.zero;
                safe.anchorMax = Vector2.one;
                safe.offsetMin = Vector2.zero;
                safe.offsetMax = Vector2.zero;
                safe.SetSiblingIndex(index);
                go.AddComponent<SafeAreaFitter>();
            }

            toMove.Sort((a, b) => a.GetSiblingIndex().CompareTo(b.GetSiblingIndex()));
            foreach (var k in toMove) k.SetParent(safe, false);
            count++;
        }

        foreach (var r in recurse) count += Process(r);
        return count;
    }

    private static bool IsFullStretch(RectTransform r)
    {
        return r.anchorMin == Vector2.zero && r.anchorMax == Vector2.one
            && r.offsetMin.sqrMagnitude < 0.01f && r.offsetMax.sqrMagnitude < 0.01f;
    }

    private static bool IsEdgeAnchored(RectTransform r)
    {
        var half = new Vector2(0.5f, 0.5f);
        return r.anchorMin != half || r.anchorMax != half;
    }
}
