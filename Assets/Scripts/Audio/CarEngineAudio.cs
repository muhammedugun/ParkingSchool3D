using UnityEngine;

/// <summary>
/// Oyuncu aracının motor sesi (Yapılacaklar 7.2).
///
/// Ne yapar:
///  - Seviye başında motor çalıştırma sesi çalar; marş motoru tutunca motor döngüsü (loop) yumuşakça girer.
///  - Döngünün pitch ve volume değeri araç hızına göre değişir. Gaza basınca (duruyorken bile) devir biraz yükselir,
///    gaz bırakılınca yavaşça düşer.
///  - Ara gaz: ileri ve geri tuşlarına aynı anda basılınca (araç duruyorken) ayrı bir klip çalınmaz; aynı motor döngüsünün
///    devri kısa süre yükseltilip rölantiye indirilir. Böylece ara gaz sesi her zaman motor sesiyle aynı tonda olur.
///    Süre ve seviye "Ara gaz sesi" başlığından ayarlanır. "useRevClip" açılırsa CarData'daki eski klip yöntemi kullanılır.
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

    [Tooltip("Park tamamlanınca motorun kapanması için beklenen süre (sn, gerçek zamanlı). Bu sürede el freni sesi duyulur ve motor rölantide kalır; sonra motor kapanır, kapanma sesi çalar ve EngineStopped olayı tetiklenir. 0 = anında.")]
    [Min(0f)] [SerializeField] private float successStopDelay = 0.3f;

    [Tooltip("Duraklatınca motorun susma/geri gelme süresi (sn).")]
    [Min(0.01f)] [SerializeField] private float pauseFadeSeconds = 0.1f;

    [Header("Ara gaz sesi")]
    [Tooltip("Ara gaz sesinin ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float revBlipVolume = 1f;

    [Tooltip("Ara gaz sesi yalnızca araç bu hızın (m/s) altındayken tetiklenir.")]
    [Min(0f)] [SerializeField] private float revBlipMaxSpeed = 1f;

    [Tooltip("Ara gaz sesi çalarken motor döngüsünün alacağı çarpan (0-1). Küçük değer = döngü daha çok kısılır.")]
    [Range(0f, 1f)] [SerializeField] private float revBlipLoopDuck = 0.4f;

    [Tooltip("Kapalıyken (varsayılan) ara gaz motor döngüsünün devrinden türetilir. Açıkken CarData'daki EngineRevClip klibi çalınır (eski yöntem).")]
    [SerializeField] private bool useRevClip;

    [Tooltip("Pitch tabanlı ara gazda devrin çıkacağı seviye (0-1). 1 = azami devir pitch'i.")]
    [Range(0.1f, 1f)] [SerializeField] private float revBlipPeakRev = 0.85f;

    [Tooltip("Ara gazda devrin tepeye çıkış süresi (sn). Tuşlar basılı kaldıkça devir tepede tutulur. Küçük değer = daha sert gaz.")]
    [Min(0.01f)] [SerializeField] private float revBlipRiseSeconds = 0.12f;

    [Tooltip("Tuşlar bırakılınca devrin rölantiye inme süresi (sn). Önce hızlı düşer, sonra yavaşça oturur.")]
    [Min(0.01f)] [SerializeField] private float revBlipFallSeconds = 0.5f;

    [Tooltip("Ara gazın tepesinde motor sesine eklenen ses artışı (0-0.5).")]
    [Range(0f, 0.5f)] [SerializeField] private float revBlipVolumeBoost = 0.2f;

    [Tooltip("Ara gazın tepesinde pitch'e eklenen titreşim miktarı (pitch'in oranı olarak). 0 = titreşim yok. Motorun 'zorlandığı' hissini verir.")]
    [Range(0f, 0.1f)] [SerializeField] private float revBlipWobble = 0.02f;

    [Tooltip("Titreşimin hızı (yaklaşık Hz). Küçük değer = yavaş dalgalanma, büyük değer = hızlı titreme.")]
    [Range(1f, 30f)] [SerializeField] private float revBlipWobbleSpeed = 9f;


    private CarController car;

    /// <summary>Park sonrası motor kapandığı an tetiklenir (kapanma sesi çalarken). <see cref="ParkSettle"/> kamera nefesini buna bağlar.</summary>
    public event System.Action EngineStopped;

    private bool stopPending;       // başarı sonrası gecikmeli kapanış bekliyor mu
    private float stopAtTime;       // kapanışın gerçekleşeceği an (Time.unscaledTime)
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
    private AudioClip lastRevClip;
    private float revBlipClipEnd;   // ara gaz klibinin biteceği an (Time.unscaledTime)
    
    private float revBlipDuck;      // 0-1, döngünün kısılma oranı
    private bool throttleHeld;      // gaz basılı mı (kenar algılama için)
    private bool revBlipActive;     // pitch tabanlı ara gaz sürüyor mu
    private float revBlipRiseT;     // 0-1, yükseliş ilerlemesi
    private float revBlipFallT;     // 0-1, düşüş ilerlemesi
    private float revBlipFallFrom;  // düşüşün başladığı devir seviyesi
    private bool revBlipFalling;    // ara gaz düşüş evresinde mi
    private float revBlipEnvelope;  // 0-1, ara gazın anlık şiddeti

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
        stopPending = false;

        if (lastRevClip != null) AudioManager.StopSfx(lastRevClip);
        lastRevClip = null;
        revBlipClipEnd = 0f;
        revBlipDuck = 0f;
        throttleHeld = false;

    }

    // ---------------------------------------------------------------- DURUM

    private void TurnOn(bool playStartSound)
    {
        CarData data = car != null ? car.Data : null;
        ApplyData(data);

        stopPending = false;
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

    /// <summary>
    /// Araç duruyorken ileri ve geri tuşlarına aynı anda basılınca ara gaz tetiklenir.
    /// Varsayılan: motor döngüsünün devri kısa süre yükseltilir (pitch tabanlı). <c>useRevClip</c> açıksa eski klip çalınır ve klip sürerken döngü kısılır.
    /// </summary>
private void UpdateRevBlip(CarData data, float dt)
    {
        bool held = running && GameInput.ForwardAndBackwardHeld; // İleri + geri aynı anda
        bool pressedNow = held && !throttleHeld;
        throttleHeld = held;

        float now = Time.unscaledTime;
        AudioClip clip = data.EngineRevClip;
        bool clipMode = useRevClip && clip != null;

        bool slowEnough = Mathf.Abs(car.ForwardSpeed) <= revBlipMaxSpeed;
        bool canBlip = pressedNow && Time.timeScale > 0f && runFade > 0.5f && slowEnough;

        if (canBlip)
        {
            if (clipMode)
            {
                // Eski yöntem: hazır ara gaz klibini çal.
                lastRevClip = clip;
                AudioManager.PlaySfx(clip, revBlipVolume);
                revBlipClipEnd = Mathf.Max(revBlipClipEnd, now + clip.length); // Önceki klip bitmeden de yeniden çalabilir; üst üste binerler.
            }
            else
            {
                // Yeni yöntem: motor döngüsünün devrini yükselt (klip yok, ton her zaman motorla aynı).
                // Zaten sürüyorsa mevcut seviyeden devam eder, devir aniden düşmez.
                revBlipRiseT = 1f - Mathf.Sqrt(1f - Mathf.Clamp01(revBlipEnvelope));
                revBlipFalling = false;
                revBlipActive = true;
            }
        }

        if (!running || clipMode) revBlipActive = false;

        if (revBlipActive)
        {
            float rise = Mathf.Max(0.01f, revBlipRiseSeconds);
            float fall = Mathf.Max(0.01f, revBlipFallSeconds);

            // Tuşlar basılıyken devir tepede kalır. Kısa dokunuşta da en az tepeye kadar çıkar.
            bool holding = (held && slowEnough && Time.timeScale > 0f) || (!revBlipFalling && revBlipRiseT < 1f);

            if (holding)
            {
                // Yükseliş: gazda ilk anda sert, tepeye yaklaştıkça yumuşar (ease-out).
                revBlipRiseT = Mathf.Clamp01(revBlipRiseT + dt / rise);
                float inv = 1f - revBlipRiseT;
                revBlipEnvelope = 1f - inv * inv;
                revBlipFalling = false;
            }
            else
            {
                // Düşüş: önce hızlı iner, sonra rölantiye yavaşça oturur.
                if (!revBlipFalling)
                {
                    revBlipFalling = true;
                    revBlipFallFrom = revBlipEnvelope;
                    revBlipFallT = 0f;
                }
                revBlipFallT = Mathf.Clamp01(revBlipFallT + dt / fall);
                float inv = 1f - revBlipFallT;
                revBlipEnvelope = revBlipFallFrom * inv * inv;
                if (revBlipFallT >= 1f)
                {
                    revBlipActive = false;
                    revBlipEnvelope = 0f;
                }
            }
        }
        else
        {
            revBlipEnvelope = 0f;
            revBlipFalling = false;
        }

        bool playing = now < revBlipClipEnd;
        revBlipDuck = Mathf.MoveTowards(revBlipDuck, playing ? 1f : 0f, dt / 0.1f);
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
        if (successStopDelay <= 0f)
        {
            StopForSuccess();
            return;
        }

        // Önce el freni sesi duyulsun, motor kısa süre rölantide kalsın; kapanış Update'te gerçekleşir.
        stopPending = true;
        stopAtTime = Time.unscaledTime + successStopDelay;
    }

/// <summary>Park sonrası motoru kapatır (döngü kararır, kapanma sesi çalar) ve EngineStopped olayını tetikler.</summary>
    private void StopForSuccess()
    {
        stopPending = false;
        TurnOff(true);
        EngineStopped?.Invoke();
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
        if (stopPending && Time.unscaledTime >= stopAtTime) StopForSuccess();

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

        UpdateRevBlip(data, dt);

        
        float blipRev = Mathf.Max(rev, revBlipEnvelope * revBlipPeakRev); // ara gaz devri, normal devrin üstüne biner
        float pitch = Mathf.Lerp(data.EngineIdlePitch, data.EngineMaxPitch, blipRev);

        // Tepe titreşimi: ara gaz tepeye yaklaştıkça yumuşakça devreye girer, düşüşte kaybolur.
        float wobbleWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.85f, 1f, revBlipEnvelope));
        if (revBlipWobble > 0f && wobbleWeight > 0f)
        {
            float noise = (Mathf.PerlinNoise(Time.unscaledTime * revBlipWobbleSpeed, 0.37f) - 0.5f) * 2f;
            pitch *= 1f + noise * revBlipWobble * wobbleWeight;
        }
        float load = Mathf.Lerp(0.85f, 1f, car.DriveAmount); // gazdayken biraz daha dolgun
        float volume = Mathf.Lerp(data.EngineIdleVolume, data.EngineMaxVolume, blipRev) * load * (1f + revBlipVolumeBoost * revBlipEnvelope)
                       * runFade * pauseFade * Mathf.Lerp(1f, revBlipLoopDuck, revBlipDuck)
                       * AudioManager.GetChannelGain(AudioChannel.Sfx);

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
