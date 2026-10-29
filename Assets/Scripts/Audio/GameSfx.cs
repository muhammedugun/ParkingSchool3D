using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Oyun efektlerinin merkezi (Yapılacaklar 7.3). Sahneye bir şey koymak gerekmez; oyun başlarken
/// kendiliğinden kurulur (AudioManager gibi) ve <see cref="SfxLibrary"/> asset'ini Resources'tan yükler.
///
/// Ne yapar:
///  - Çarpma sesi: <see cref="CollisionFeedback.SoundRequested"/> olayını dinler. Şiddete (hafif/orta/ağır) ve çarpılan
///    nesnenin yüzey türüne (<see cref="CollisionSurfaces"/>) göre klip seçer; aynı klip arka arkaya çalmaz, pitch hafif oynar.
///  - Seviye sonu: başarıda yıldıza göre jingle, ardından kapı kapanma sesi; başarısızlıkta başarısızlık jingle'ı
///    (çarpma yüzündense son çarpma duyulsun diye kısa gecikmeyle). Seviye yeniden başlayınca bekleyen sesler iptal olur.
///  - UI tık sesi: ekrandaki tüm Button, Toggle ve Slider'lara <see cref="UiClickSound"/> kendiliğinden eklenir.
///    Sonradan yapılacak menü, seviye seçimi, garaj ekranları da ek iş gerektirmeden ses alır.
///    Bir nesneyi sessiz yapmak için ona <see cref="UiClickSound"/> ekleyip türünü None seçmek yeterlidir.
///
/// El freni ve lastik sesleri araca bağlı olduğu için <see cref="CarSkidAudio"/> içindedir.
/// Tüm sesler <see cref="AudioManager"/> üzerinden çalar; efekt kanalı kapalıyken susar.
/// </summary>
[DisallowMultipleComponent]
public class GameSfx : MonoBehaviour
{
    private const string LibraryResourcePath = "SfxLibrary";
    private const float UiScanInterval = 0.2f;

    private static GameSfx _instance;
    private static SfxLibrary _library;
    private static bool _libraryLoaded;

    /// <summary>Efekt kütüphanesi. Asset yoksa null döner (uyarı bir kez yazılır) ve sesler sessizce atlanır.</summary>
    public static SfxLibrary Library
    {
        get
        {
            if (!_libraryLoaded)
            {
                _libraryLoaded = true;
                _library = Resources.Load<SfxLibrary>(LibraryResourcePath);
                if (_library == null)
                {
                    Debug.LogWarning("GameSfx: Resources/" + LibraryResourcePath + " bulunamadı. " +
                                     "\"Parking School > Audio > Build Sfx Library\" menüsüyle üretin.");
                }
            }
            return _library;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _instance = null;
        _library = null;
        _libraryLoaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null) return;

        var go = new GameObject("GameSfx");
        DontDestroyOnLoad(go);
        go.AddComponent<GameSfx>();
    }

    // ---------------------------------------------------------------- GENEL API

    /// <summary>Bir çarpma için ses çalar (normalde olaydan otomatik gelir; test ve özel durumlar için açık).</summary>
    public static void PlayCollision(CarCollisionInfo info)
    {
        if (_instance != null) _instance.HandleCollision(info);
    }

    /// <summary>El freni tıkı (<see cref="CarSkidAudio"/> kullanır).</summary>
    public static void PlayHandbrake()
    {
        SfxLibrary lib = Library;
        if (lib == null || _instance == null) return;

        AudioClip clip = _instance.Pick(lib.HandbrakeClips);
        if (clip != null) AudioManager.PlaySfx(clip, lib.HandbrakeVolume, _instance.RandomPitch(lib.ImpactPitchVariation));
    }

    public static void PlayUiClick()
    {
        SfxLibrary lib = Library;
        if (lib != null) AudioManager.PlaySfx(lib.UiClick, lib.UiVolume);
    }

    public static void PlayUiToggle()
    {
        SfxLibrary lib = Library;
        if (lib != null) AudioManager.PlaySfx(lib.UiToggle != null ? lib.UiToggle : lib.UiClick, lib.UiVolume);
    }

    public static void PlayUiSlider()
    {
        SfxLibrary lib = Library;
        if (lib != null) AudioManager.PlaySfx(lib.UiSlider != null ? lib.UiSlider : lib.UiClick, lib.UiVolume * 0.8f);
    }

    // ---------------------------------------------------------------- YAŞAM DÖNGÜSÜ

    private LevelManager manager;

    // Aynı klibin arka arkaya çalmaması için, klip dizisi başına son seçilen sıra.
    private readonly Dictionary<AudioClip[], int> lastPicked = new Dictionary<AudioClip[], int>();

    private AudioClip lastJingle;
    
    private bool impactSoundsPreloaded;
private AudioClip lastDoorClose;

    private Selectable[] selectableBuffer = new Selectable[64];
    private float nextUiScan;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }
        _instance = this;
    }

    private void OnEnable()
    {
        CollisionFeedback.SoundRequested += HandleCollision;
    }

    private void OnDisable()
    {
        CollisionFeedback.SoundRequested -= HandleCollision;
        Unbind();
    }

    private void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    private void Update()
    {
        // LevelManager yalnızca oyun sahnesinde vardır; sahne değişince yeniden bağlan.
        if (manager != LevelManager.Current) Rebind();

        if (Time.unscaledTime >= nextUiScan)
        {
            nextUiScan = Time.unscaledTime + UiScanInterval;
            AttachUiSounds();
        }
    }

    // ---------------------------------------------------------------- ÇARPMA

    private void HandleCollision(CarCollisionInfo info)
    {
        SfxLibrary lib = Library;
        if (lib == null) return;

        CollisionSurface surface = CollisionSurfaces.Resolve(info.other);
        CollisionSoundSet set = lib.GetImpactSet(surface);
        if (set == null) return;

        AudioClip[] clips = set.GetClips(info.severity, out CollisionSeverity used);
        AudioClip clip = Pick(clips);
        if (clip == null) return;

        // O şiddette klip yoksa komşu seviyeden çalınır: hafifi daha kısık ve ince, ağırı daha dolgun ve kalın duyulsun.
        int diff = (int)info.severity - (int)used;
        float volume = Mathf.Clamp01(lib.GetImpactVolume(info.severity) * Mathf.Pow(1.3f, diff));
        float pitch = Mathf.Pow(0.9f, diff) * RandomPitch(lib.ImpactPitchVariation);

        AudioManager.PlaySfx(clip, volume, pitch);
    }

    // ---------------------------------------------------------------- SEVİYE SONU

    private void Rebind()
    {
        Unbind();

        manager = LevelManager.Current;
        if (manager == null) return;

        manager.LevelStarted += OnLevelStarted;
        manager.LevelContinued += OnLevelStarted;
        manager.LevelCompleted += OnLevelCompleted;
        manager.LevelFailed += OnLevelFailed;
    }

    private void Unbind()
    {
        StopAllCoroutines();

        // Yönetici yok edilmişse (Unity null) aboneliği çözmeye gerek yok.
        if (manager != null)
        {
            manager.LevelStarted -= OnLevelStarted;
            manager.LevelContinued -= OnLevelStarted;
            manager.LevelCompleted -= OnLevelCompleted;
            manager.LevelFailed -= OnLevelFailed;
        }
        manager = null;
    }

    /// <summary>Seviye (yeniden) başlarken önceki seviyeden kalan bekleyen jingle ve kapı sesi iptal edilir.</summary>
private void OnLevelStarted(LevelData level)
    {
        StopAllCoroutines();

        if (lastJingle != null) AudioManager.StopSfx(lastJingle);
        if (lastDoorClose != null) AudioManager.StopSfx(lastDoorClose);
        lastJingle = null;
        lastDoorClose = null;

        // İlk çarpmada ses yükleme/çözme takılması olmasın diye çarpma klipleri bir kez önceden yüklenir.
        if (!impactSoundsPreloaded)
        {
            SfxLibrary lib = Library;
            if (lib != null)
            {
                impactSoundsPreloaded = true;
                lib.PreloadImpactSounds();
            }
        }
    }

    private void OnLevelCompleted(LevelResult result)
    {
        SfxLibrary lib = Library;
        if (lib == null) return;

        lastJingle = lib.GetSuccessJingle(result.stars);
        AudioManager.PlaySfx(lastJingle, lib.SuccessJingleVolume);

        AudioClip door = Pick(lib.DoorCloseClips);
        if (door != null) StartCoroutine(PlayDelayed(door, lib.DoorCloseVolume, lib.DoorCloseDelay, isDoor: true));
    }

    private void OnLevelFailed(LevelResult result)
    {
        SfxLibrary lib = Library;
        if (lib == null) return;

        AudioClip jingle = Pick(lib.FailJingles);
        if (jingle == null) return;

        // Çarpma yüzünden başarısız olunduysa son çarpma sesi önce duyulsun.
        float delay = result.failReason == LevelFailReason.TooManyCollisions ? lib.FailJingleDelayAfterCollision : 0f;
        StartCoroutine(PlayDelayed(jingle, lib.FailJingleVolume, delay, isDoor: false));
    }

    /// <summary>Gerçek zamanlı bekler (Time.timeScale 0 olsa da çalışır), sonra klibi çalar.</summary>
    private IEnumerator PlayDelayed(AudioClip clip, float volume, float delay, bool isDoor)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);

        if (isDoor) lastDoorClose = clip;
        else lastJingle = clip;

        AudioManager.PlaySfx(clip, volume);
    }

    // ---------------------------------------------------------------- UI

    /// <summary>Ekrandaki Button, Toggle ve Slider'lara tık sesi bileşeni ekler (zaten olanlara dokunmaz).</summary>
    private void AttachUiSounds()
    {
        int count = Selectable.allSelectableCount;
        if (count == 0) return;

        if (selectableBuffer.Length < count) selectableBuffer = new Selectable[count + 16];
        int filled = Selectable.AllSelectablesNoAlloc(selectableBuffer);

        for (int i = 0; i < filled; i++)
        {
            Selectable selectable = selectableBuffer[i];
            selectableBuffer[i] = null;
            if (selectable == null) continue;

            if (!(selectable is Button) && !(selectable is Toggle) && !(selectable is Slider)) continue;
            if (selectable.TryGetComponent(out UiClickSound _)) continue;

            selectable.gameObject.AddComponent<UiClickSound>();
        }
    }

    // ---------------------------------------------------------------- YARDIMCILAR

    /// <summary>Diziden bir klip seçer. Birden fazla varsa bir önceki seçimi tekrarlamaz. Boşsa null.</summary>
    private AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;

        int valid = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) valid++;
        if (valid == 0) return null;

        lastPicked.TryGetValue(clips, out int last);
        if (!lastPicked.ContainsKey(clips)) last = -1;

        int index;
        int guard = 0;
        do
        {
            index = Random.Range(0, clips.Length);
            guard++;
        }
        while ((clips[index] == null || (valid > 1 && index == last)) && guard < 32);

        if (clips[index] == null)
        {
            // Rastgele bulunamadıysa ilk dolu klibi al.
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null) { index = i; break; }
            }
        }

        lastPicked[clips] = index;
        return clips[index];
    }

    private float RandomPitch(float variation)
    {
        return 1f + Random.Range(-variation, variation);
    }
}
