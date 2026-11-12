#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Editörde dokunmatik kontrolleri (mobil cihaz taklidi) açıp kapatır. Ayar oturumlar arasında saklanır.</summary>
public static class MobileEditorMenu
{
    private const string MenuPath = "Tools/Mobile/Toggle Touch Controls";
    private const string PrefKey = "ParkingGame.ForceMobileInEditor";

    private const string SafeMenuPath = "Tools/Mobile/Toggle Simulated Safe Area (Notch)";
    private const string SafePrefKey = "ParkingGame.SimulateNotchInEditor";

    [InitializeOnLoadMethod]
    private static void Restore()
    {
        EditorPlatformService.ForceMobileInEditor = EditorPrefs.GetBool(PrefKey, false);
        EditorPlatformService.SimulateNotchInEditor = EditorPrefs.GetBool(SafePrefKey, false);
    }

    [MenuItem(MenuPath)]
    private static void Toggle()
    {
        bool value = !EditorPlatformService.ForceMobileInEditor;
        EditorPlatformService.ForceMobileInEditor = value;
        EditorPrefs.SetBool(PrefKey, value);
        Debug.Log("[Mobile] Dokunmatik kontroller (editör): " + (value ? "AÇIK" : "KAPALI"));
    }

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, EditorPlatformService.ForceMobileInEditor);
        return true;
    }

    [MenuItem(SafeMenuPath)]
    private static void ToggleSafe()
    {
        bool value = !EditorPlatformService.SimulateNotchInEditor;
        EditorPlatformService.SimulateNotchInEditor = value;
        EditorPrefs.SetBool(SafePrefKey, value);
        Debug.Log("[Mobile] Çentik / Güvenli alan simülasyonu (editör): " + (value ? "AÇIK" : "KAPALI"));
    }

    [MenuItem(SafeMenuPath, true)]
    private static bool ToggleSafeValidate()
    {
        Menu.SetChecked(SafeMenuPath, EditorPlatformService.SimulateNotchInEditor);
        return true;
    }
}
#endif
