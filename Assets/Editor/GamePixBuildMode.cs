using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>
/// GamePix build modu: GAMEPIX_BUILD tanimini ekler ve GamePix'te gereksiz/izin verilmeyen jslib'leri WebGL'den cikarir
/// (Yandex Metrica, GameMonetize bayragi, Playgama bootstrap).
/// Kapaliyken (varsayilan) diger platform build'leri eskisi gibi derlenir.
/// Akis: modu ac > WebGL build al > 'Prepare GamePix Package' > modu kapat.
/// </summary>
public static class GamePixBuildMode
{
    private const string Define = "GAMEPIX_BUILD";
    private const string MenuPath = "Parking School/Build/GamePix Build Mode";
    private static readonly string[] ExcludedPlugins =
    {
        "Assets/Plugins/WebGL/MetricaBridge.jslib",
        "Assets/Plugins/WebGL/GameMonetizeBridge.jslib",
        "Assets/Plugins/WebGL/PlaygamaBootstrap.jslib",
    };

    private static bool IsOn()
    {
        return PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.WebGL).Split(';').Contains(Define);
    }

    [MenuItem(MenuPath)]
    private static void Toggle() { Set(!IsOn()); }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, IsOn());
        return true;
    }

    private static void Set(bool on)
    {
        var target = NamedBuildTarget.WebGL;
        var list = PlayerSettings.GetScriptingDefineSymbols(target)
            .Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        list.Remove(Define);
        if (on) list.Add(Define);
        PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", list));

        foreach (string path in ExcludedPlugins)
        {
            var importer = AssetImporter.GetAtPath(path) as PluginImporter;
            if (importer == null) continue;
            importer.SetCompatibleWithPlatform(BuildTarget.WebGL, !on);
            importer.SaveAndReimport();
        }

        Debug.Log("[GamePixBuildMode] " + (on ? "ACIK: Metrica, GameMonetize ve Playgama bootstrap jslib'leri build disi, GAMEPIX_BUILD tanimli." : "KAPALI: jslib'ler build'e dahil."));
    }
}
