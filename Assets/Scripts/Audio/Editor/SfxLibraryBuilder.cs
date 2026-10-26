using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adım 7.3: Efekt kütüphanesini (SfxLibrary) üretir ve araç prefab'larına CarSkidAudio ekler.
/// Menü: Parking School > Audio > Build Sfx Library
///
/// Tekrar çalıştırılabilir: asset varsa üzerine yazar (Inspector'da elle yapılan klip değişiklikleri kaybolur),
/// prefab'larda bileşen zaten varsa dokunmaz.
///
/// Kullanılan klipler (Asset Kullanım Listesi, Bölüm 4):
///  - Çarpma: Kenney Audio_ImpactSounds. Her yüzey ve şiddet için 5 varyasyon.
///      Default  = impactGeneric_light + impactPunch (kuru, tok: duvar, kaldırım, bina)
///      Vehicle  = impactPlate + impactMetal (park halindeki araç)
///      Metal    = impactMetal (korkuluk, direk, tabela, konteyner)
///      Soft     = impactSoft (koni, çalı; "light" seviyesi dosya olarak yok, orta seviye kısılıp inceltilerek çalınır)
///      Wood     = impactWood (bariyer, bank, ağaç)
///  - Lastik: BigSoundBank/TireScreech (Long, Short)
///  - Başarı (1 / 2 / 3 yıldız) ve başarısızlık: ElevenLabs jingle'ları, Assets/Audio/Jingles (Jingle_Success_1Star/2Star/3Star, Jingle_Fail_1/2)
///  - Arayüz: Kenney UIPack/Sounds
///  - Menü müziği: OpenGameArt/Music/relax_background1.ogg
///
/// Projede olmayan iki klip için yedek kullanılır ve uyarı yazılır. Asıl dosyalar projeye eklenince
/// (ör. Car_Parking_Brake.wav) bu menü tekrar çalıştırılınca otomatik onlara geçer:
///  - Car_Parking_Brake: yedek = Kenney RPGAudio metalLatch
///  - Car_Door_Close:    yedek = Kenney RPGAudio doorClose_1..4
/// </summary>
public static class SfxLibraryBuilder
{
    private const string ImpactFolder = "Assets/ThirdParty/Kenney/Audio_ImpactSounds/Audio/";
    private const string JingleFolder = "Assets/ThirdParty/Kenney/Audio_MusicJingles/Audio/";
    private const string TireFolder = "Assets/ThirdParty/BigSoundBank/TireScreech/";
    private const string UiFolder = "Assets/ThirdParty/Kenney/UIPack/Sounds/";
    private const string MusicFolder = "Assets/ThirdParty/OpenGameArt/Music/";
    private const string RpgFolder = "Assets/ThirdParty/Kenney/Audio_RPGAudio/";
    private const string AudioJingleFolder = "Assets/Audio/Jingles/"; // ElevenLabs ile üretilen seviye sonu jingle'ları


    private const string LibraryPath = "Assets/Resources/SfxLibrary.asset";
    private const string CarPrefabFolder = "Assets/Prefabs/Cars";

    private static readonly List<string> Warnings = new List<string>();

    [MenuItem("Parking School/Audio/Build Sfx Library")]
    public static void Build()
    {
        Warnings.Clear();

        EnsureFolder("Assets/Resources");

        var library = AssetDatabase.LoadAssetAtPath<SfxLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<SfxLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        var so = new SerializedObject(library);

        // --- Çarpma sesleri ---
        SetImpactSet(so, "defaultSurface",
            Concat(Variations("impactGeneric_light"), null),
            Variations("impactPunch_medium"),
            Variations("impactPunch_heavy"));

        SetImpactSet(so, "vehicleSurface",
            Concat(Variations("impactPlate_light"), Variations("impactMetal_light")),
            Concat(Variations("impactPlate_medium"), Variations("impactMetal_medium")),
            Concat(Variations("impactPlate_heavy"), Variations("impactMetal_heavy")));

        SetImpactSet(so, "metalSurface",
            Variations("impactMetal_light"),
            Variations("impactMetal_medium"),
            Variations("impactMetal_heavy"));

        // Soft için "light" dosyası yok; boş bırakılır, GameSfx orta seviyeyi kısıp inceltir.
        SetImpactSet(so, "softSurface",
            new AudioClip[0],
            Variations("impactSoft_medium"),
            Variations("impactSoft_heavy"));

        SetImpactSet(so, "woodSurface",
            Variations("impactWood_light"),
            Variations("impactWood_medium"),
            Variations("impactWood_heavy"));

        // --- El freni ve lastik ---
        AudioClip handbrake = FindProjectClip("Car_Parking_Brake");
        if (handbrake != null) SetClips(so, "handbrakeClips", handbrake);
        else
        {
            SetClips(so, "handbrakeClips", Load(RpgFolder + "metalLatch.ogg"));
            Warnings.Add("Car_Parking_Brake projede yok. Yedek: Kenney RPGAudio/metalLatch. Dosya eklenince menüyü tekrar çalıştırın.");
        }

        SetClip(so, "tireScreechLong", Load(TireFolder + "TireScreech_Long.ogg"));
        SetClip(so, "tireScreechShort", Load(TireFolder + "TireScreech_Short.mp3"));

        // --- Seviye sonu ---
        // Başarı jingle'ları en uzun (en "kutlama" hissi veren) Steel klipleri; 3 yıldız en uzunu.
        SetClips(so, "successJingles",
            Load(AudioJingleFolder + "Jingle_Success_1Star.wav"),  // 1 yıldız
            Load(AudioJingleFolder + "Jingle_Success_2Star.wav"),  // 2 yıldız
            Load(AudioJingleFolder + "Jingle_Success_3Star.wav")); // 3 yıldız

        SetClips(so, "failJingles",
            Load(AudioJingleFolder + "Jingle_Fail_1.wav"),
            Load(AudioJingleFolder + "Jingle_Fail_2.wav"));

        AudioClip doorClose = FindProjectClip("Car_Door_Close");
        if (doorClose != null) SetClips(so, "doorCloseClips", doorClose);
        else
        {
            SetClips(so, "doorCloseClips",
                Load(RpgFolder + "doorClose_1.ogg"),
                Load(RpgFolder + "doorClose_2.ogg"),
                Load(RpgFolder + "doorClose_3.ogg"),
                Load(RpgFolder + "doorClose_4.ogg"));
            Warnings.Add("Car_Door_Close projede yok. Yedek: Kenney RPGAudio/doorClose_1..4. Dosya eklenince menüyü tekrar çalıştırın.");
        }

        // --- Arayüz ---
        SetClip(so, "uiClick", Load(UiFolder + "click-a.ogg"));
        SetClip(so, "uiToggle", Load(UiFolder + "switch-a.ogg"));
        SetClip(so, "uiSlider", Load(UiFolder + "tap-a.ogg"));
        SetClip(so, "timerTick", Load(UiFolder + "tap-a.ogg"));

        // --- Müzik (7.4) ---
        SetClip(so, "menuMusic", Load(MusicFolder + "relax_background1.ogg"));

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(library);

        int prefabsUpdated = AddSkidAudioToCars();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        foreach (string warning in Warnings) Debug.LogWarning("[SfxLibraryBuilder] " + warning);
        Debug.Log("[SfxLibraryBuilder] SfxLibrary hazır: " + LibraryPath + " | CarSkidAudio eklenen araç prefab'ı: " + prefabsUpdated);
    }

    // ───────────────────────── Araç prefab'ları ─────────────────────────

    private static int AddSkidAudioToCars()
    {
        int updated = 0;
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { CarPrefabFolder });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (contents.GetComponent<CarController>() == null) continue;
                if (contents.GetComponent<CarSkidAudio>() != null) continue;

                contents.AddComponent<CarSkidAudio>();
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                updated++;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
        return updated;
    }

    // ───────────────────────── Yardımcılar ─────────────────────────

    /// <summary>"impactMetal_light" için _000 ... _004 varyasyonlarını yükler.</summary>
    private static AudioClip[] Variations(string prefix)
    {
        var list = new List<AudioClip>();
        for (int i = 0; i < 5; i++)
        {
            AudioClip clip = Load(ImpactFolder + prefix + "_" + i.ToString("000") + ".ogg");
            if (clip != null) list.Add(clip);
        }
        return list.ToArray();
    }

    private static AudioClip[] Concat(AudioClip[] a, AudioClip[] b)
    {
        var list = new List<AudioClip>();
        if (a != null) list.AddRange(a);
        if (b != null) list.AddRange(b);
        return list.ToArray();
    }

    private static void SetImpactSet(SerializedObject so, string field, AudioClip[] light, AudioClip[] medium, AudioClip[] heavy)
    {
        SerializedProperty set = so.FindProperty(field);
        if (set == null)
        {
            Warnings.Add("Alan bulunamadı: " + field);
            return;
        }

        FillArray(set.FindPropertyRelative("light"), light);
        FillArray(set.FindPropertyRelative("medium"), medium);
        FillArray(set.FindPropertyRelative("heavy"), heavy);
    }

    private static void SetClips(SerializedObject so, string field, params AudioClip[] clips)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warnings.Add("Alan bulunamadı: " + field);
            return;
        }
        FillArray(property, clips);
    }

    private static void SetClip(SerializedObject so, string field, AudioClip clip)
    {
        SerializedProperty property = so.FindProperty(field);
        if (property == null)
        {
            Warnings.Add("Alan bulunamadı: " + field);
            return;
        }
        property.objectReferenceValue = clip;
    }

    private static void FillArray(SerializedProperty array, AudioClip[] clips)
    {
        if (array == null) return;

        clips = clips ?? new AudioClip[0];
        array.arraySize = clips.Length;
        for (int i = 0; i < clips.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
    }

    private static AudioClip Load(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) Warnings.Add("Klip bulunamadı: " + path);
        return clip;
    }

    /// <summary>Proje genelinde ada göre klip arar (uzantı fark etmez). Yoksa null.</summary>
    private static AudioClip FindProjectClip(string clipName)
    {
        foreach (string guid in AssetDatabase.FindAssets(clipName + " t:AudioClip"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == clipName)
                return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        return null;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
