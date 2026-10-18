using UnityEngine;

/// <summary>
/// Oyuncu aracının motor sesi (Yapılacaklar 7.2).
///
/// Ne yapar:
///  - Seviye başında motor çalıştırma sesi çalar; marş motoru tutunca motor döngüsü (loop) yumuşakça girer.
///  - Döngünün pitch ve volume değeri araç hızına göre değişir. Gaza basınca (duruyorken bile) devir biraz yükselir,
///    gaz bırakılınca yavaşça düşer.
///  - Park tamamlanınca (LevelCompleted) döngü kararır ve motor kapatma sesi çalar.
///  - Seviye başarısız olunca döngü kararır; ödüllü "devam et" ile (LevelContinued) motor yeniden çalışır.
///  - Duraklatınca (Time.timeScale = 0) motor önce kısılır, sonra kaynaklar Pause edilir; devam edince geri gelir.
///
/// Hangi klip ve hangi pitch/volume aralığı kullanılacağı araca özeldir ve <see cref="CarData"/> içindedir
/// ("Motor sesi" başlığı). Böylece Pixi, Sedra, Terra, Vanto ve Flash farklı "karakterde" duyulur.
///
/// Döngü dikişi: Bazı kliplerin başı ile sonu uyuşmaz ve her döngüde tık sesi çıkarır. CarData'daki
/// "engineLoopCrossfade" 0'dan büyükse döngü iki AudioSource ile çapraz geçişli çalınır ve dikiş duyulmaz.
/// Değer 0 ise Unity'nin düz döngüsü kullanılır.
///
/// Ses kanalı: Motor döngüsü kendi AudioSource'unu yönetir; her karede volume'u
/// <c>AudioManager.GetChannelGain(AudioChannel.Sfx)</c> ile çarpılır, yani Ayarlar'da efekt kapatılınca motor da susar.
/// Başlatma ve kapatma sesleri <c>AudioManager.PlaySfx</c> ile çalınır.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarController))]
public class CarEngineAudio : MonoBehaviour
{
    [Header("Devir tepkisi")]
    [Tooltip("Durarak gaza tam basınca devrin hız oranının üzerine ekleyeceği en fazla miktar (0-1). Motorun 'bağırmasını' sağlar.")]
    [Range(0f, 0.6f)] [SerializeField] private float throttleRevBoost = 0.3f;

    [Tooltip("Devir yükselirken yumuşatma hızı (1/sn). Büyük değer = daha çabuk tepki.")]
    [Min(0.1f)] [SerializeField] private float revRiseRate = 4f;

    [Tooltip("Devir düşerken yumuşatma hızı (1/sn).")]
    [Min(0.1f)] [SerializeField] private float revFallRate = 2.5f;

    [Header("Açılış / kapanış")]
    [Tooltip("Çalıştırma sesi başladıktan kaç saniye sonra motor döngüsü girmeye başlar (marş sesi bitip motor tutunca).")]
    [Min(0f)] [SerializeField] private float loopFadeInDelay = 0.7f;

    [Tooltip("Motor döngüsünün açılma süresi (sn).")]
    [Min(0.01f)] [SerializeField] private float loopFadeInSeconds = 0.6f;

    [Tooltip("Motor döngüsünün kararma süresi (sn).")]
    [Min(0.01f)] [SerializeField] private float loopFadeOutSeconds = 0.35f;

    [Tooltip("Çalıştırma ve kapatma seslerinin ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float startStopVolume = 1f;

    [Tooltip("Başarısız olunca da kapatma sesi çalsın mı? Kapalıyken yalnızca döngü kararır (çarpma ve başarısızlık sesleriyle karışmaması için).")]
    [SerializeField] private bool playStopSoundOnFail;

    [Tooltip("Duraklatınca motorun susma/geri gelme süresi (sn).")]
    [Min(0.01f)] [SerializeField] private float pauseFadeSeconds = 0.1f;

    private CarController car;
    private readonly AudioSource[] sources = new AudioSource[2];
    private int active;            // şu an baş kaynağın sırası
    private bool crossfading;
    private float crossfadeTime;

    private CarData appliedData;
    private AudioClip loopClip;
    private float loopCrossfade;   // 0 = düz döngü

    private LevelManager manager;
    private AudioClip lastStartClip;

    private bool running;          // motor çalışıyor mu
    private float fadeInDelay;     // bu çalıştırmada döngünün girmeye başlayacağı süre
    private float runTimer;        // çalıştırmadan beri geçen süre
    private float runFade;         // döngü seviyesi 0-1
    private float pauseFade = 1f;
    private bool sourcesPaused;    // duraklatma sırasında AudioSource'lar Pause edildi mi
    private float rev;             // 0 (rölanti) - 1 (azami devir)

    private void Awake()
    {
        car = GetComponent<CarController>();

        var child = new GameObject("EngineAudio");
        child.transform.SetParent(transform, false);

        for (int i = 0; i < sources.Length; i++)
        {
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // Oyuncu aracı: kamera hep yakında, 2D yeterli.
            source.dopplerLevel = 0f;
            source.volume = 0f;
            sources[i] = source;
        }
    }

    private void OnEnable()
    {
        Subscribe();
        TurnOn(true);
    }

    private void OnDisable()
    {
        Unsubscribe();

        StopLoop();
        running = false;
        runFade = 0f;

        // Araç yok edilirken (yeniden başlatma, sonraki seviye) yarım kalan çalıştırma sesi yenisiyle üst üste binmesin.
        if (lastStartClip != null) AudioManager.StopSfx(lastStartClip);
        lastStartClip = null;
    }

    // ---------------------------------------------------------------- DURUM

    private void TurnOn(bool playStartSound)
    {
        CarData data = car != null ? car.Data : null;
        ApplyData(data);

        running = true;
        runTimer = 0f;
        runFade = 0f;
        rev = 0f;

        if (playStartSound && data != null && data.EngineStartClip != null)
        {
            fadeInDelay = loopFadeInDelay;
            lastStartClip = data.EngineStartClip;
            AudioManager.PlaySfx(lastStartClip, startStopVolume);
        }
        else
        {
            // Çalıştırma sesi yoksa döngü hemen girer.
            fadeInDelay = 0f;
        }

        StartLoop();
    }

    private void TurnOff(bool playStopSound)
    {
        if (!running) return;
        running = false;

        CarData data = car != null ? car.Data : null;
        if (playStopSound && data != null && data.EngineStopClip != null)
            AudioManager.PlaySfx(data.EngineStopClip, startStopVolume);
    }

    /// <summary>Araç verisindeki motor klibini ve döngü ayarını alır (spawn sırasında CarData değişirse de çalışır).</summary>
    private void ApplyData(CarData data)
    {
        appliedData = data;

        AudioClip clip = data != null ? data.EngineLoop : null;
        float crossfade = 0f;
        if (clip != null && data != null)
            crossfade = Mathf.Clamp(data.EngineLoopCrossfade, 0f, clip.length * 0.4f);

        bool changed = clip != loopClip || !Mathf.Approximately(crossfade, loopCrossfade);
        loopClip = clip;
        loopCrossfade = crossfade;

        if (!changed) return;

        StopLoop();
        if (running) StartLoop();
    }

    // ---------------------------------------------------------------- DÖNGÜ

    private void StartLoop()
    {
        StopLoop();
        if (loopClip == null) return;

        active = 0;
        crossfading = false;

        AudioSource source = sources[0];
        source.clip = loopClip;
        source.loop = loopCrossfade <= 0f; // Çapraz geçişte döngüyü biz yönetiriz.
        source.timeSamples = 0;
        source.Play();
    }

    private void StopLoop()
    {
        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null) continue;
            sources[i].Stop();
            sources[i].volume = 0f;
        }
        crossfading = false;
        sourcesPaused = false;
    }

    /// <summary>Çapraz geçişli döngüde klip sonuna yaklaşınca ikinci kaynağı başlatır, geçiş bitince kaynakları takas eder.</summary>
    private void UpdateLoopCycle(float dt, float pitch)
    {
        if (loopClip == null || loopCrossfade <= 0f) return;
        if (AudioListener.pause || sourcesPaused) return; // Duraklatılmış kaynaklarda isPlaying güvenilmez; dokunma.

        AudioSource current = sources[active];
        AudioSource next = sources[1 - active];

        if (!crossfading)
        {
            if (!running && runFade <= 0f) return;

            if (!current.isPlaying)
            {
                // Beklenmedik şekilde bittiyse baştan başlat.
                current.timeSamples = 0;
                current.Play();
                return;
            }

            float remaining = (loopClip.samples - current.timeSamples) / (loopClip.frequency * Mathf.Max(0.1f, pitch));
            if (remaining <= loopCrossfade)
            {
                next.clip = loopClip;
                next.loop = false;
                next.pitch = pitch;
                next.timeSamples = 0;
                next.volume = 0f;
                next.Play();
                crossfading = true;
                crossfadeTime = 0f;
            }
        }
        else
        {
            crossfadeTime += dt;
            if (crossfadeTime >= loopCrossfade)
            {
                current.Stop();
                current.volume = 0f;
                active = 1 - active;
                crossfading = false;
            }
        }
    }

    // ---------------------------------------------------------------- SEVİYE OLAYLARI

    private void Subscribe()
    {
        if (manager != null) return;

        manager = LevelManager.Current;
        if (manager == null) return;

        manager.LevelCompleted += OnLevelCompleted;
        manager.LevelFailed += OnLevelFailed;
        manager.LevelContinued += OnLevelContinued;
    }

    private void Unsubscribe()
    {
        if (manager == null) return;

        manager.LevelCompleted -= OnLevelCompleted;
        manager.LevelFailed -= OnLevelFailed;
        manager.LevelContinued -= OnLevelContinued;
        manager = null;
    }

    private void OnLevelCompleted(LevelResult result)
    {
        TurnOff(true);
    }

    private void OnLevelFailed(LevelResult result)
    {
        TurnOff(playStopSoundOnFail);
    }

    private void OnLevelContinued(LevelData level)
    {
        if (!running) TurnOn(true);
    }

    // ---------------------------------------------------------------- HER KARE

    private void Update()
    {
        if (manager == null) Subscribe(); // LevelManager araçtan sonra açıldıysa geç bağlan.

        CarData data = car.Data;
        if (data != appliedData) ApplyData(data);
        if (data == null || loopClip == null) return;

        // Gerçek zamanlı: Time.timeScale = 0 iken de fade'ler çalışsın.
        // Üst sınır: seviye yüklenirken olan büyük kare takılması açılış fade'ini tek karede bitirmesin.
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);

        // Açılma / kararma
        if (running)
        {
            runTimer += dt;
            if (runTimer >= fadeInDelay)
                runFade = Mathf.MoveTowards(runFade, 1f, dt / loopFadeInSeconds);
        }
        else
        {
            runFade = Mathf.MoveTowards(runFade, 0f, dt / loopFadeOutSeconds);
        }

        // Duraklatma: oyun donarken motor susar.
        float pauseTarget = Time.timeScale <= 0f ? 0f : 1f;
        pauseFade = Mathf.MoveTowards(pauseFade, pauseTarget, dt / pauseFadeSeconds);

        // Devir: hız oranı + gazın verdiği ek. Motor kapalıyken devir düşer (kararırken pitch de iner).
        float rpmTarget = 0f;
        if (running)
        {
            float speedRatio = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeed) / Mathf.Max(0.1f, data.MaxSpeedMs));
            rpmTarget = Mathf.Clamp01(speedRatio + throttleRevBoost * car.DriveAmount);
        }
        float rate = rpmTarget > rev ? revRiseRate : revFallRate;
        rev += (rpmTarget - rev) * (1f - Mathf.Exp(-rate * dt));

        float pitch = Mathf.Lerp(data.EngineIdlePitch, data.EngineMaxPitch, rev);
        float load = Mathf.Lerp(0.85f, 1f, car.DriveAmount); // gazdayken biraz daha dolgun
        float volume = Mathf.Lerp(data.EngineIdleVolume, data.EngineMaxVolume, rev) * load
                       * runFade * pauseFade * AudioManager.GetChannelGain(AudioChannel.Sfx);

        UpdateLoopCycle(dt, pitch);

        sources[0].pitch = pitch;
        sources[1].pitch = pitch;

        if (loopCrossfade > 0f)
        {
            // Eşit güçte çapraz geçiş: geçiş sırasında toplam ses seviyesi çökmez.
            float t = crossfading ? Mathf.Clamp01(crossfadeTime / loopCrossfade) : 0f;
            float fadeOut = crossfading ? Mathf.Cos(t * Mathf.PI * 0.5f) : 1f;
            float fadeIn = crossfading ? Mathf.Sin(t * Mathf.PI * 0.5f) : 0f;
            sources[active].volume = volume * fadeOut;
            sources[1 - active].volume = volume * fadeIn;
        }
        else
        {
            sources[0].volume = volume;
        }

        // Duraklatma güvencesi: ses kısıldıktan sonra kaynaklar tamamen durdurulur (volume'a tek başına güvenilmez).
        // Devam edince kaldığı yerden sürer. Duraklatılmışken yeni başlayan döngü de (ör. yeniden başlatma) susturulur.
        bool holdSources = Time.timeScale <= 0f && pauseFade <= 0f;
        if (holdSources)
        {
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null && sources[i].isPlaying) sources[i].Pause();
            sourcesPaused = true;
        }
        else if (sourcesPaused)
        {
            for (int i = 0; i < sources.Length; i++)
                if (sources[i] != null) sources[i].UnPause();
            sourcesPaused = false;
        }

        // Tamamen kararmış ve kapalıysa kaynakları boşuna çalıştırma.
        if (!running && runFade <= 0f && (sources[0].isPlaying || sources[1].isPlaying)) StopLoop();
    }
}
