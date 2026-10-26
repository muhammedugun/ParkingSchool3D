using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sahneler arası geçiş (Yapılacaklar 8.2). Sahne adları tek yerde toplanır; menüden oyuna geçerken hangi seviyenin
/// açılacağı da burada taşınır.
///
/// Akış:
///  Bootstrap → (yeni oyuncu: Game / diğerleri: MainMenu)
///  MainMenu  → Game (Oyna ya da seviye seçimi: <see cref="LoadGame"/>)
///  Game      → MainMenu (duraklatma paneli, seviye sonu ekranları: <see cref="LoadMenu"/>)
///
/// <see cref="LoadGame"/> seviye sırasını (LevelCatalog'daki indeks) saklar; Game sahnesindeki <see cref="LevelManager"/>
/// açılırken <see cref="TryConsumeRequestedLevel"/> ile okur. Game sahnesi doğrudan başlatılırsa (editörde) istek yoktur ve
/// LevelManager kendi başlangıç seviyesini kullanır.
/// </summary>
public static class SceneFlow
{
    public const string BootstrapSceneName = "Bootstrap";
    public const string MainMenuSceneName = MusicDirector.MainMenuSceneName;
    public const string GameSceneName = MusicDirector.GameSceneName;

    private static int _requestedLevelIndex = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _requestedLevelIndex = -1;
    }

    /// <summary>Game sahnesinin açacağı seviye için bekleyen bir istek var mı?</summary>
    public static bool HasRequestedLevel => _requestedLevelIndex >= 0;

    /// <summary>Bekleyen seviye isteğini okur ve temizler. İstek yoksa false döner.</summary>
    public static bool TryConsumeRequestedLevel(out int levelIndex)
    {
        levelIndex = _requestedLevelIndex;
        if (levelIndex < 0) return false;

        _requestedLevelIndex = -1;
        return true;
    }

    /// <summary>Ana menü sahnesine geçer.</summary>
    public static void LoadMenu()
    {
        Load(MainMenuSceneName);
    }

    /// <summary>Game sahnesine geçer ve verilen sıradaki seviyeyi açtırır.</summary>
    public static void LoadGame(int levelIndex)
    {
        _requestedLevelIndex = Mathf.Max(0, levelIndex);
        Load(GameSceneName);
    }

    private static void Load(string sceneName)
    {
        // Duraklatma panelinden çıkılıyorsa zaman durmuş olabilir; yeni sahne donuk başlamasın.
        Time.timeScale = 1f;
        SceneFader.LoadScene(sceneName); // Karartmalı geçiş (SceneFader yoksa doğrudan yükler).
    }
}
