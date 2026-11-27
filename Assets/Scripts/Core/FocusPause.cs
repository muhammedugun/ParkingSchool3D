using UnityEngine;

/// <summary>
/// Sekme (ya da pencere) arka plana geçince oyunu ve sesi durdurur, geri gelince devam ettirir (Yapılacaklar 7.6).
/// Sahneye bir şey koymak gerekmez; oyun başlarken kendiliğinden kurulur (AudioManager ve GameSfx gibi).
///
/// Ne yapar:
///  - <c>OnApplicationFocus(false)</c> ya da <c>OnApplicationPause(true)</c> gelince: <c>Time.timeScale = 0</c> ve
///    <c>AudioListener.pause = true</c>. Fizik, araç, süre ve tüm sesler (müzik, motor, efekt) durur.
///  - Geri gelince: ses devam eder, <c>Time.timeScale</c> durmadan önceki değerine döner. Oyuncu zaten duraklatma
///    panelindeyse (timeScale 0) oyun duraklatılmış kalır; sekmeye dönmek paneli kapatmaz.
///  - <c>Application.runInBackground</c> kapatılır; tarayıcı sekmesi gizliyken oyun kare çalıştırmaz.
///
/// WebGL'de Unity, sekme gizlenince/gösterilince ve pencere odağı değişince bu olayları tetikler.
///
/// Editörde kapalıdır: editör penceresi odağı sık kaybeder (başka pencereye geçmek, otomasyon araçları) ve oyun
/// sürekli donardı. Editörde denemek için <see cref="EnableInEditor"/> true yapılır.
///
/// Yandex SDK (11.6) oyun duraklat/devam olaylarını da <see cref="SetExternalPause"/> ile bağlayabilir.
/// </summary>
[DisallowMultipleComponent]
public class FocusPause : MonoBehaviour
{
    /// <summary>Editörde de çalışsın mı? Varsayılan kapalı (bkz. sınıf açıklaması).</summary>
    public static bool EnableInEditor = false;

    private static FocusPause _instance;

    /// <summary>Şu an sekme/pencere arka planda olduğu için mi duraklatılmış durumda?</summary>
    public static bool IsPaused => _instance != null && _instance.paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _instance = null;
        EnableInEditor = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("FocusPause");
        DontDestroyOnLoad(go);
        go.AddComponent<FocusPause>();
    }

    /// <summary>
    /// Dış bir kaynağın (ör. Yandex SDK'nın duraklat/devam olayı, reklam) oyunu durdurması için.
    /// Arka plan duraklatmasıyla aynı yolu kullanır; ikisinden biri açıksa oyun durur.
    /// </summary>
    public static void SetExternalPause(bool value)
    {
        if (_instance == null) return;
        _instance.externalPause = value;
        _instance.Refresh();
    }

    /// <summary>
    /// Platformun ses kapat / ac olayi (GamePix soundOff / soundOn). Oyunu durdurmaz, yalnizca sesi keser.
    /// Duraklatma ile birlikte kullanilabilir: ses, ikisi de bitince geri gelir.
    /// </summary>
    public static void SetExternalMute(bool value)
    {
        if (_instance == null) return;
        _instance.ApplyMute(value);
    }

    private bool muteApplied;
    private float muteSavedVolume = 1f;

    private void ApplyMute(bool mute)
    {
        if (mute == muteApplied) return;
        muteApplied = mute;
        if (paused)
        {
            // Duraklatilmisken ses zaten 0; Resume gercek degeri geri koyar.
            if (mute) muteSavedVolume = savedListenerVolume;
            return;
        }
        if (mute) { muteSavedVolume = AudioListener.volume; AudioListener.volume = 0f; }
        else AudioListener.volume = muteSavedVolume;
    }

    private bool hasFocus = true;
    private bool appPaused;
    private bool externalPause;
    private bool orientationPause;
    private bool visibilityPause;
    private bool adPlayingPause;

    private bool paused;
    private float savedTimeScale = 1f;
    private float savedListenerVolume = 1f;

    private bool Active => !Application.isEditor || EnableInEditor;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;

        // Arka planda oyun çalışmasın (tarayıcıda sekme gizlenince kare ilerlemesin).
        Application.runInBackground = false;
    }

    private void OnDestroy()
    {
        if (_instance != this) return;

        // Yönetici yok edilirken oyun donuk kalmasın.
        Resume();
        _instance = null;
    }

    /// <summary>
    /// WebGL şablonu (index.html) çağırır: telefon dikey tutulurken ("1") yatay yön uyarısı görünür, oyun durur;
    /// yatay olunca ("0") devam eder. SendMessage ile gelir, bu yüzden parametre string.
    /// </summary>
    public void SetOrientationPause(string value)
    {
        orientationPause = value == "1";
        Refresh();
    }

    /// <summary>
    /// WebGL şablonu (index.html) GamePix'te çağırır: sekme gizlenince ("1") oyun durur, görünür olunca ("0") devam eder
    /// (Page Visibility API). GamePix kuralı: iframe dışına tıklamak oyunu durdurmamalı, bu yüzden GamePix'te pencere odağı
    /// kaybı (<c>OnApplicationFocus(false)</c>) duraklatma sebebi sayılmaz; yalnızca sekme gizliliği sayılır.
    /// </summary>
    public void SetVisibilityPause(string value)
    {
        visibilityPause = value == "1";
        Refresh();
    }

    private void Update()
    {
        // GameMonetize reklamı (açılış reklamı dahil) oynarken oyun ve ses durur; reklamı kim başlatırsa başlatsın.
        bool adPlaying = GameMonetizeInfo.IsAdPlaying;
        if (adPlaying == adPlayingPause) return;
        adPlayingPause = adPlaying;
        Debug.Log("[FocusPause] GameMonetize reklam oynuyor: " + adPlaying);
        Refresh();
    }

    private void OnApplicationFocus(bool focus)
    {
        hasFocus = focus;
        Refresh();
    }

    private void OnApplicationPause(bool pause)
    {
        appPaused = pause;
        Refresh();
    }

    private void Refresh()
    {
        bool focusLoss = !hasFocus && !GamePixInfo.IsActive; // GamePix: odak kaybı (iframe dışına tık) oyunu durdurmaz.
        bool shouldPause = Active && (focusLoss || appPaused || externalPause || orientationPause || visibilityPause || adPlayingPause);
        if (shouldPause) Pause();
        else Resume();
    }

    private void Pause()
    {
        if (paused) return;
        paused = true;

        savedTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        savedListenerVolume = muteApplied ? muteSavedVolume : AudioListener.volume;
        AudioListener.volume = 0f; // Duraklatma sırasında başlayan müzik/efekt de duyulmasın.
    }

    private void Resume()
    {
        if (!paused) return;
        paused = false;

        AudioListener.volume = muteApplied ? 0f : savedListenerVolume;
        if (muteApplied) muteSavedVolume = savedListenerVolume;
        AudioListener.pause = false;

        // Yalnızca kendi durdurduğumuzu geri al. Durmadan önce oyuncu duraklatmışsa (timeScale 0) o hâl korunur.
        if (Mathf.Approximately(Time.timeScale, 0f)) Time.timeScale = savedTimeScale;
    }
}
