using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ana menü arka planındaki ("MenuEnvironment") hareketsiz geometriyi menü yüklenince birleştirir.
/// Sahneye bileşen eklemek gerekmez; MainMenu sahnesi yüklenince kendiliğinden çalışır.
/// Birleştirme kuralları <see cref="LevelBatcher"/> ile aynıdır (MenuSway'li, hareketli ve okunamayan mesh'ler dışarıda kalır).
/// </summary>
public static class MenuEnvironmentBatcher
{
    private const string SceneName = "MainMenu";
    private const string EnvironmentName = "MenuEnvironment";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneName) return;

        GameObject[] roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i].name != EnvironmentName) continue;
            LevelBatcher.Combine(roots[i]);
            return;
        }
    }
}
