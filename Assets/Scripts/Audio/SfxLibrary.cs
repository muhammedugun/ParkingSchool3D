using System;
using UnityEngine;

/// <summary>Çarpılan yüzeyin türü. Hangi çarpma sesi setinin çalacağını belirler.</summary>
public enum CollisionSurface
{
    /// <summary>Duvar, kaldırım, bina ve diğer her şey (kuru, ağır "tok" çarpma).</summary>
    Default = 0,

    /// <summary>Park halindeki araçlar (kaporta + metal).</summary>
    Vehicle = 1,

    /// <summary>Korkuluk, direk, tabela, konteyner (metalik).</summary>
    Metal = 2,

    /// <summary>Koni, çalı (yumuşak).</summary>
    Soft = 3,

    /// <summary>Bariyer, bank, ağaç gövdesi (tahta).</summary>
    Wood = 4
}

/// <summary>Bir yüzey türü için üç şiddet seviyesinde çarpma klipleri. Her seviyede birden fazla varyasyon olabilir.</summary>
[Serializable]
public class CollisionSoundSet
{
    [SerializeField] private AudioClip[] light = new AudioClip[0];
    [SerializeField] private AudioClip[] medium = new AudioClip[0];
    [SerializeField] private AudioClip[] heavy = new AudioClip[0];

    /// <summary>
    /// İstenen şiddetin kliplerini verir. O seviyede klip yoksa en yakın dolu seviyeye düşer
    /// (<paramref name="used"/> hangi seviyenin verildiğini söyler; çağıran ses ve pitch'i buna göre ayarlar).
    /// Hiç klip yoksa null döner.
    /// </summary>
    public AudioClip[] GetClips(CollisionSeverity requested, out CollisionSeverity used)
    {
        // Yakınlık sırası: önce kendisi, sonra komşu seviyeler.
        CollisionSeverity[] order;
        switch (requested)
        {
            case CollisionSeverity.Heavy:
                order = new[] { CollisionSeverity.Heavy, CollisionSeverity.Medium, CollisionSeverity.Light };
                break;
            case CollisionSeverity.Medium:
                order = new[] { CollisionSeverity.Medium, CollisionSeverity.Light, CollisionSeverity.Heavy };
                break;
            default:
                order = new[] { CollisionSeverity.Light, CollisionSeverity.Medium, CollisionSeverity.Heavy };
                break;
        }

        for (int i = 0; i < order.Length; i++)
        {
            AudioClip[] clips = ClipsOf(order[i]);
            if (HasAny(clips))
            {
                used = order[i];
                return clips;
            }
        }

        used = requested;
        return null;
    }

    private AudioClip[] ClipsOf(CollisionSeverity severity)
    {
        switch (severity)
        {
            case CollisionSeverity.Heavy: return heavy;
            case CollisionSeverity.Medium: return medium;
            default: return light;
        }
    }

    private static bool HasAny(AudioClip[] clips)
    {
        if (clips == null) return false;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) return true;
        return false;
    }


/// <summary>Üç şiddetin tüm kliplerini önceden yükler (WebGL'de ilk çalınışta oluşan takılmayı önler).</summary>
    public void Preload()
    {
        PreloadClips(light);
        PreloadClips(medium);
        PreloadClips(heavy);
    }

    private static void PreloadClips(AudioClip[] clips)
    {
        if (clips == null) return;
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip clip = clips[i];
            if (clip != null && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        }
    }
}

/// <summary>
/// Oyunun tüm efekt kliplerinin tek yerde toplandığı veri (Yapılacaklar 7.3).
/// Dosya: Assets/Resources/SfxLibrary.asset (Resources'ta durur, <see cref="GameSfx"/> çalışma zamanında yükler).
/// Klipleri değiştirmek için asset'i Inspector'dan düzenlemek yeterlidir; kod değişmez.
///
/// Motor sesleri araca özel olduğu için burada değil <see cref="CarData"/> içindedir (7.2).
/// Menü müziği (7.4) burada tutulur; <see cref="MusicDirector"/> çalar.
///
/// Asset "Parking School > Audio > Build Sfx Library" menüsüyle üretilir ve bu menü tekrar çalıştırılabilir.
/// </summary>
[CreateAssetMenu(fileName = "SfxLibrary", menuName = "Parking School/Sfx Library", order = 1)]
public class SfxLibrary : ScriptableObject
{
    [Header("Çarpma sesleri (yüzey türüne göre)")]
    [SerializeField] private CollisionSoundSet defaultSurface = new CollisionSoundSet();
    [SerializeField] private CollisionSoundSet vehicleSurface = new CollisionSoundSet();
    [SerializeField] private CollisionSoundSet metalSurface = new CollisionSoundSet();
    [SerializeField] private CollisionSoundSet softSurface = new CollisionSoundSet();
    [SerializeField] private CollisionSoundSet woodSurface = new CollisionSoundSet();

    [Tooltip("Hafif çarpmanın ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float lightImpactVolume = 0.55f;

    [Tooltip("Orta çarpmanın ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float mediumImpactVolume = 0.8f;

    [Tooltip("Şiddetli çarpmanın ses seviyesi (0-1).")]
    [Range(0f, 1f)] [SerializeField] private float heavyImpactVolume = 1f;

    [Tooltip("Her çarpmada pitch'e eklenen rastgele sapma (±). Aynı klip tekrar çalınca monotonluğu kırar.")]
    [Range(0f, 0.3f)] [SerializeField] private float impactPitchVariation = 0.08f;

    [Header("El freni ve lastik")]
    [Tooltip("El freni çekilince çalan klip(ler).")]
    [SerializeField] private AudioClip[] handbrakeClips = new AudioClip[0];

    [Range(0f, 1f)] [SerializeField] private float handbrakeVolume = 0.8f;

    [Tooltip("Sürekli kayma ve savrulmada çalan uzun lastik sesi.")]
    [SerializeField] private AudioClip tireScreechLong;

    [Tooltip("Sert frenlemede çalan kısa lastik sesi.")]
    [SerializeField] private AudioClip tireScreechShort;

    [Header("Seviye sonu")]
    [Tooltip("Başarı jingle'ları: sıra 0 = 1 yıldız, 1 = 2 yıldız, 2 = 3 yıldız. Boş bırakılan yerde komşu klip kullanılır.")]
    [SerializeField] private AudioClip[] successJingles = new AudioClip[3];

    [Tooltip("Başarısızlık jingle'ları (rastgele biri seçilir).")]
    [SerializeField] private AudioClip[] failJingles = new AudioClip[0];

    [Tooltip("Park tamamlandıktan sonra çalan kapı kapanma sesi (araçtan inme).")]
    [SerializeField] private AudioClip[] doorCloseClips = new AudioClip[0];

    [Range(0f, 1f)] [SerializeField] private float successJingleVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float failJingleVolume = 0.9f;
    [Range(0f, 1f)] [SerializeField] private float doorCloseVolume = 0.8f;

    [Tooltip("Başarıdan kaç saniye sonra kapı sesi çalar (motor kapatma sesinden sonra gelsin).")]
    [Min(0f)] [SerializeField] private float doorCloseDelay = 0.75f;

    [Tooltip("Çarpma yüzünden başarısız olunca jingle'ın gecikmesi (sn). Önce son çarpma sesi duyulsun.")]
    [Min(0f)] [SerializeField] private float failJingleDelayAfterCollision = 0.35f;

    [Header("Arayüz")]
    [Tooltip("Buton tıklaması.")]
    [SerializeField] private AudioClip uiClick;

    [Tooltip("Aç/kapa (Toggle) tıklaması.")]
    [SerializeField] private AudioClip uiToggle;

    [Tooltip("Kaydırıcı bırakılınca.")]
    [SerializeField] private AudioClip uiSlider;

    [Range(0f, 1f)] [SerializeField] private float uiVolume = 0.7f;

    [Tooltip("Süreli seviyelerde son saniyelerde her saniye başında çalan tik sesi.")]
    [SerializeField] private AudioClip timerTick;

    [Range(0f, 1f)] [SerializeField] private float timerTickVolume = 0.6f;

    [Header("Müzik")]
    [Tooltip("Ana menü müziği (döngü). Sürüş sırasında müzik çalmaz.")]
    [SerializeField] private AudioClip menuMusic;

    [Tooltip("Menü müziğine geçişteki kararma süresi (sn).")]
    [Min(0f)] [SerializeField] private float menuMusicFadeSeconds = 1f;

    public CollisionSoundSet GetImpactSet(CollisionSurface surface)
    {
        switch (surface)
        {
            case CollisionSurface.Vehicle: return vehicleSurface;
            case CollisionSurface.Metal: return metalSurface;
            case CollisionSurface.Soft: return softSurface;
            case CollisionSurface.Wood: return woodSurface;
            default: return defaultSurface;
        }
    }

    public float GetImpactVolume(CollisionSeverity severity)
    {
        switch (severity)
        {
            case CollisionSeverity.Heavy: return heavyImpactVolume;
            case CollisionSeverity.Medium: return mediumImpactVolume;
            default: return lightImpactVolume;
        }
    }

    /// <summary>Başarı jingle'ı. Yıldıza karşılık gelen klip boşsa en yakın dolu klip verilir.</summary>
    public AudioClip GetSuccessJingle(int stars)
    {
        if (successJingles == null || successJingles.Length == 0) return null;

        int index = Mathf.Clamp(stars - 1, 0, successJingles.Length - 1);
        if (successJingles[index] != null) return successJingles[index];

        for (int offset = 1; offset < successJingles.Length; offset++)
        {
            int below = index - offset;
            int above = index + offset;
            if (below >= 0 && successJingles[below] != null) return successJingles[below];
            if (above < successJingles.Length && successJingles[above] != null) return successJingles[above];
        }
        return null;
    }

    public AudioClip[] HandbrakeClips => handbrakeClips;
    public float HandbrakeVolume => handbrakeVolume;
    public AudioClip TireScreechLong => tireScreechLong;
    public AudioClip TireScreechShort => tireScreechShort;
    public AudioClip[] FailJingles => failJingles;
    public AudioClip[] DoorCloseClips => doorCloseClips;
    public float SuccessJingleVolume => successJingleVolume;
    public float FailJingleVolume => failJingleVolume;
    public float DoorCloseVolume => doorCloseVolume;
    public float DoorCloseDelay => doorCloseDelay;
    public float FailJingleDelayAfterCollision => failJingleDelayAfterCollision;
    public float ImpactPitchVariation => impactPitchVariation;
    public AudioClip UiClick => uiClick;
    public AudioClip UiToggle => uiToggle;
    public AudioClip UiSlider => uiSlider;
    public float UiVolume => uiVolume;
    public AudioClip TimerTick => timerTick;
    public float TimerTickVolume => timerTickVolume;
    public AudioClip MenuMusic => menuMusic;
    public float MenuMusicFadeSeconds => menuMusicFadeSeconds;


/// <summary>Tüm yüzey türlerinin çarpma seslerini önceden yükler.</summary>
    public void PreloadImpactSounds()
    {
        if (defaultSurface != null) defaultSurface.Preload();
        if (vehicleSurface != null) vehicleSurface.Preload();
        if (metalSurface != null) metalSurface.Preload();
        if (softSurface != null) softSurface.Preload();
        if (woodSurface != null) woodSurface.Preload();
    }
}
