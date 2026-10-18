using System;
using System.Collections;
using UnityEngine;

/// <summary>Ses kanalları. Müzik ve efekt (SFX) birbirinden bağımsız açılıp kapatılır, ayrı ses seviyesine sahiptir.</summary>
public enum AudioChannel
{
    Music = 0,

    /// <summary>Tüm efektler: motor, çarpma, el freni, lastik, jingle'lar, UI tıkları.</summary>
    Sfx = 1
}

/// <summary>
/// Ses merkezi (Yapılacaklar 7.1): müzik ve efekt ayrı kanallar, ayrı kapatma, ayarlara kayıt.
///
/// Kullanım (hepsi statik, sahneye bir şey koymak gerekmez; yönetici obje oyun başlarken kendiliğinden kurulur):
///  - Efekt çalmak:          AudioManager.PlaySfx(clip)  /  AudioManager.PlaySfx(clip, volume: 0.8f, pitch: 1.1f)
///  - Müzik çalmak/durdurmak: AudioManager.PlayMusic(clip)  /  AudioManager.StopMusic()
///  - Kanalı açıp kapatmak:  AudioManager.SetMusicEnabled(false)  /  AudioManager.SetSfxEnabled(false)
///  - Ses seviyesi (0-1):    AudioManager.SetMusicVolume(0.5f)  /  AudioManager.SetSfxVolume(0.5f)
///  - Ayar değişimini dinlemek (Ayarlar ekranı, 8.4): AudioManager.SettingsChanged += Refresh;
///
/// Kendi AudioSource'unu yöneten sesler (ör. araç motor döngüsü, 7.2) PlaySfx kullanmaz. Bunun yerine her kare
/// <c>source.volume = baseVolume * AudioManager.GetChannelGain(AudioChannel.Sfx)</c> uygular; böylece efekt kanalı
/// kapatılınca ya da kısılınca motor sesi de susar.
///
/// Ayarlar PlayerPrefs'e yazılır (anahtarlar aşağıdaki sabitlerdir; kayıt sistemi 8.1 bunları okuyabilir).
/// Kayıt kısa bir gecikmeyle toplu yapılır: kaydırıcı sürüklenirken her karede diske (WebGL'de IndexedDB) yazılmaz.
/// Sekme arka plana geçince, oyun kapanınca ve yönetici obje yok edilirken bekleyen kayıt hemen yazılır.
///
/// Sekme arka plana geçince sesin durması (7.6) <see cref="FocusPause"/> içinde <c>AudioListener.pause</c> ile yapılır; bu sınıftaki kaynaklar buna uyar.
/// </summary>
[DisallowMultipleComponent]
public class AudioManager : MonoBehaviour
{
    // ---------------------------------------------------------------- AYAR ANAHTARLARI

    /// <summary>PlayerPrefs anahtarları (1 = açık, 0 = kapalı; ses seviyeleri 0-1 float).</summary>
    public const string MusicEnabledKey = "Audio.MusicEnabled";
    public const string SfxEnabledKey = "Audio.SfxEnabled";
    public const string MusicVolumeKey = "Audio.MusicVolume";
    public const string SfxVolumeKey = "Audio.SfxVolume";

    public const float DefaultMusicVolume = 0.7f;
    public const float DefaultSfxVolume = 1f;

    private const int SfxPoolSize = 12;
    private const float SaveDelaySeconds = 0.5f;
    private const float DefaultMusicFadeSeconds = 0.5f;

    // ---------------------------------------------------------------- STATİK DURUM

    private static AudioManager _instance;
    private static bool _quitting;

    private static bool _loaded;
    private static bool _musicEnabled = true;
    private static bool _sfxEnabled = true;
    private static float _musicVolume = DefaultMusicVolume;
    private static float _sfxVolume = DefaultSfxVolume;

    private static bool _dirty;
    private static float _saveAt;

    /// <summary>Müzik ya da efekt ayarı (açık/kapalı, seviye) değiştiğinde tetiklenir.</summary>
    public static event Action SettingsChanged;

    public static bool MusicEnabled { get { EnsureLoaded(); return _musicEnabled; } }
    public static bool SfxEnabled { get { EnsureLoaded(); return _sfxEnabled; } }
    public static float MusicVolume { get { EnsureLoaded(); return _musicVolume; } }
    public static float SfxVolume { get { EnsureLoaded(); return _sfxVolume; } }

    /// <summary>Şu an müzik çalıyor mu? (kapalı olsa da çalma sürer, sesi kısıktır)</summary>
    public static bool IsMusicPlaying => _instance != null && _instance.musicSource != null && _instance.musicSource.isPlaying;

    /// <summary>Çalan müzik klibi (yoksa null).</summary>
    public static AudioClip CurrentMusic => _instance != null && _instance.musicSource != null && _instance.musicSource.isPlaying
        ? _instance.musicSource.clip
        : null;

    /// <summary>
    /// Kanalın şu anki çarpanı: kapalıysa 0, açıksa ses seviyesi (0-1).
    /// Kendi AudioSource'unu yöneten sesler (motor döngüsü vb.) volume değerini bununla çarpar.
    /// </summary>
    public static float GetChannelGain(AudioChannel channel)
    {
        EnsureLoaded();
        switch (channel)
        {
            case AudioChannel.Music: return _musicEnabled ? _musicVolume : 0f;
            case AudioChannel.Sfx: return _sfxEnabled ? _sfxVolume : 0f;
            default: return 1f;
        }
    }

    public static bool IsChannelEnabled(AudioChannel channel)
    {
        return channel == AudioChannel.Music ? MusicEnabled : SfxEnabled;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Editörde "Domain Reload" kapalıyken statik durum sıfırlansın.
        _instance = null;
        _quitting = false;
        _loaded = false;
        _musicEnabled = true;
        _sfxEnabled = true;
        _musicVolume = DefaultMusicVolume;
        _sfxVolume = DefaultSfxVolume;
        _dirty = false;
        _saveAt = 0f;
        SettingsChanged = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        // Hangi sahneden başlanırsa başlansın (Bootstrap, MainMenu, Game) yönetici obje hazır olsun.
        EnsureInstance();
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;

        _musicEnabled = PlayerPrefs.GetInt(MusicEnabledKey, 1) != 0;
        _sfxEnabled = PlayerPrefs.GetInt(SfxEnabledKey, 1) != 0;
        _musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicVolumeKey, DefaultMusicVolume));
        _sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxVolumeKey, DefaultSfxVolume));
    }

    private static AudioManager EnsureInstance()
    {
        if (_instance != null) return _instance;
        if (_quitting || !Application.isPlaying) return null;

        var go = new GameObject("AudioManager");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<AudioManager>();
        return _instance;
    }

    // ---------------------------------------------------------------- GENEL API: AYARLAR

    public static void SetMusicEnabled(bool enabled)
    {
        EnsureLoaded();
        if (_musicEnabled == enabled) return;
        _musicEnabled = enabled;
        OnSettingChanged();
    }

    public static void SetSfxEnabled(bool enabled)
    {
        EnsureLoaded();
        if (_sfxEnabled == enabled) return;
        _sfxEnabled = enabled;
        OnSettingChanged();
    }

    /// <summary>Müzik ses seviyesi, 0-1 arası.</summary>
    public static void SetMusicVolume(float volume)
    {
        EnsureLoaded();
        volume = Mathf.Clamp01(volume);
        if (Mathf.Approximately(_musicVolume, volume)) return;
        _musicVolume = volume;
        OnSettingChanged();
    }

    /// <summary>Efekt ses seviyesi, 0-1 arası.</summary>
    public static void SetSfxVolume(float volume)
    {
        EnsureLoaded();
        volume = Mathf.Clamp01(volume);
        if (Mathf.Approximately(_sfxVolume, volume)) return;
        _sfxVolume = volume;
        OnSettingChanged();
    }

    /// <summary>Bekleyen ayar kaydını hemen yazar.</summary>
    public static void Flush()
    {
        if (!_dirty) return;
        _dirty = false;

        PlayerPrefs.SetInt(MusicEnabledKey, _musicEnabled ? 1 : 0);
        PlayerPrefs.SetInt(SfxEnabledKey, _sfxEnabled ? 1 : 0);
        PlayerPrefs.SetFloat(MusicVolumeKey, _musicVolume);
        PlayerPrefs.SetFloat(SfxVolumeKey, _sfxVolume);
        PlayerPrefs.Save();
    }

    private static void OnSettingChanged()
    {
        _dirty = true;
        _saveAt = Time.unscaledTime + SaveDelaySeconds;

        if (_instance != null) _instance.ApplySettings();
        else Flush(); // Yönetici obje yoksa (editör, oyun dışı) geciktirmeye gerek yok.

        SettingsChanged?.Invoke();
    }

    // ---------------------------------------------------------------- GENEL API: ÇALMA

    /// <summary>
    /// Tek seferlik efekt çalar (2D). Efekt kanalı kapalıysa hiçbir şey yapmaz.
    /// <paramref name="volume"/> klibin kendi çarpanıdır (0-1); kanal ses seviyesi ayrıca uygulanır.
    /// </summary>
    public static void PlaySfx(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        EnsureLoaded();
        if (!_sfxEnabled || _sfxVolume <= 0f) return;

        AudioManager manager = EnsureInstance();
        if (manager != null) manager.PlaySfxInternal(clip, volume, pitch);
    }

    /// <summary>
    /// Müziği çalar. Aynı klip zaten çalıyorsa bir şey yapmaz. Önceki müzik varsa kararıp yenisi açılır.
    /// <paramref name="fadeSeconds"/> 0 ise geçiş anidir. Müzik kanalı kapalıysa klip yine seçilir ve sessiz çalar;
    /// kanal açılınca müzik kaldığı yerden duyulur.
    /// </summary>
    public static void PlayMusic(AudioClip clip, float fadeSeconds = DefaultMusicFadeSeconds, bool loop = true)
    {
        if (clip == null)
        {
            StopMusic(fadeSeconds);
            return;
        }

        EnsureLoaded();
        AudioManager manager = EnsureInstance();
        if (manager != null) manager.PlayMusicInternal(clip, fadeSeconds, loop);
    }

    /// <summary>Müziği durdurur (isteğe bağlı kararma ile).</summary>
    public static void StopMusic(float fadeSeconds = DefaultMusicFadeSeconds)
    {
        if (_instance != null) _instance.PlayMusicInternal(null, fadeSeconds, false);
    }

    /// <summary>Çalan tüm efektleri keser (ör. seviye yeniden başlarken).</summary>
    public static void StopAllSfx()
    {
        if (_instance != null) _instance.StopAllSfxInternal();
    }

/// <summary>Belirli bir klibi çalan efektleri keser (ör. araç yok edilirken yarım kalan başlatma sesi).</summary>
    public static void StopSfx(AudioClip clip)
    {
        if (clip != null && _instance != null) _instance.StopSfxInternal(clip);
    }


    // ---------------------------------------------------------------- ÖRNEK (KAYNAKLAR)

    private AudioSource musicSource;
    private AudioSource[] sfxSources;
    private float[] sfxBaseVolumes;
    private int nextSfxIndex;

    // Müzik geçişi için 0-1 arası kararma çarpanı.
    private float musicFade = 1f;
    private Coroutine musicRoutine;

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        EnsureLoaded();

        musicSource = CreateSource("Music", loop: true);

        sfxSources = new AudioSource[SfxPoolSize];
        sfxBaseVolumes = new float[SfxPoolSize];
        for (int i = 0; i < SfxPoolSize; i++)
            sfxSources[i] = CreateSource("Sfx " + i, loop: false);

        ApplySettings();
    }

    private AudioSource CreateSource(string sourceName, bool loop)
    {
        var child = new GameObject(sourceName);
        child.transform.SetParent(transform, false);

        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f; // 2D
        return source;
    }

    private void Update()
    {
        if (_dirty && Time.unscaledTime >= _saveAt) Flush();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Flush();
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus) Flush();
    }

    private void OnApplicationQuit()
    {
        _quitting = true;
        Flush();
    }

    private void OnDestroy()
    {
        if (_instance == this)
        {
            Flush();
            _instance = null;
        }
    }

    // ---------------------------------------------------------------- İÇ İŞLER

    /// <summary>Ayar değişince çalan sesleri günceller.</summary>
    private void ApplySettings()
    {
        if (musicSource == null) return;

        ApplyMusicVolume();

        float gain = GetChannelGain(AudioChannel.Sfx);
        for (int i = 0; i < sfxSources.Length; i++)
        {
            AudioSource source = sfxSources[i];
            if (!source.isPlaying) continue;

            if (gain <= 0f) source.Stop();
            else source.volume = sfxBaseVolumes[i] * gain;
        }
    }

    private void ApplyMusicVolume()
    {
        musicSource.mute = !_musicEnabled;
        musicSource.volume = _musicVolume * musicFade;
    }

    private void PlaySfxInternal(AudioClip clip, float volume, float pitch)
    {
        int index = FindFreeSfxIndex();
        AudioSource source = sfxSources[index];

        sfxBaseVolumes[index] = Mathf.Clamp01(volume);
        source.Stop();
        source.clip = clip;
        source.pitch = pitch;
        source.volume = sfxBaseVolumes[index] * _sfxVolume;
        source.Play();
    }

    /// <summary>Boşta olan ilk kaynağı verir. Hepsi doluysa sırayla en eskisinin üzerine yazılır.</summary>
    private int FindFreeSfxIndex()
    {
        for (int i = 0; i < sfxSources.Length; i++)
        {
            int index = (nextSfxIndex + i) % sfxSources.Length;
            if (!sfxSources[index].isPlaying)
            {
                nextSfxIndex = (index + 1) % sfxSources.Length;
                return index;
            }
        }

        int stolen = nextSfxIndex;
        nextSfxIndex = (nextSfxIndex + 1) % sfxSources.Length;
        return stolen;
    }

    private void StopAllSfxInternal()
    {
        for (int i = 0; i < sfxSources.Length; i++) sfxSources[i].Stop();
    }

private void StopSfxInternal(AudioClip clip)
    {
        for (int i = 0; i < sfxSources.Length; i++)
        {
            if (sfxSources[i].isPlaying && sfxSources[i].clip == clip) sfxSources[i].Stop();
        }
    }


    private void PlayMusicInternal(AudioClip clip, float fadeSeconds, bool loop)
    {
        // Aynı klip zaten çalıyorsa (ve çıkış geçişi yoksa) dokunma.
        if (clip != null && musicSource.isPlaying && musicSource.clip == clip && musicRoutine == null)
        {
            musicSource.loop = loop;
            return;
        }

        if (musicRoutine != null)
        {
            StopCoroutine(musicRoutine);
            musicRoutine = null;
        }

        if (fadeSeconds <= 0f || !isActiveAndEnabled)
        {
            // Ani geçiş.
            musicSource.Stop();
            musicFade = 1f;
            if (clip != null)
            {
                musicSource.clip = clip;
                musicSource.loop = loop;
                ApplyMusicVolume();
                musicSource.Play();
            }
            else
            {
                musicSource.clip = null;
                ApplyMusicVolume();
            }
            return;
        }

        musicRoutine = StartCoroutine(MusicRoutine(clip, fadeSeconds, loop));
    }

    /// <summary>Gerçek zamanlıdır (Time.timeScale 0 iken de çalışır): önce mevcut müzik kararır, sonra yenisi açılır.</summary>
    private IEnumerator MusicRoutine(AudioClip clip, float fadeSeconds, bool loop)
    {
        float half = fadeSeconds * 0.5f;

        if (musicSource.isPlaying)
        {
            float start = musicFade;
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                musicFade = Mathf.Lerp(start, 0f, Mathf.Clamp01(t / half));
                ApplyMusicVolume();
                yield return null;
            }
        }

        musicSource.Stop();
        musicFade = 0f;

        if (clip != null)
        {
            musicSource.clip = clip;
            musicSource.loop = loop;
            ApplyMusicVolume();
            musicSource.Play();

            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                musicFade = Mathf.Clamp01(t / half);
                ApplyMusicVolume();
                yield return null;
            }
        }
        else
        {
            musicSource.clip = null;
        }

        musicFade = 1f;
        ApplyMusicVolume();
        musicRoutine = null;
    }
}
