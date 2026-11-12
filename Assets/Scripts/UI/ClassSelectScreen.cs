using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sınıf ve seviye seçim ekranı (Yapılacaklar 8.3). Ana menüdeki "Sınıflar" butonu bu ekranı açar
/// (<see cref="MainMenuController"/>'daki classesScreen alanı).
///
/// İki görünüm vardır:
///  1) Sınıf listesi: her sınıf için bir kart (kilit durumu, biten seviye sayısı, yıldızlar, sınıf rozeti).
///  2) Seviye listesi: seçilen sınıfın 20 seviyesi (kilit, yıldızlar, sınav seviyesi vurgusu).
///
/// Kurallar (GDD Bölüm 4):
///  - Seviyeler sırayla açılır; kilit durumu <see cref="SaveManager.IsLevelUnlocked"/> ile katalog sırasından hesaplanır.
///    Bir sınıfın sınav seviyesini bitirmek sonraki sınıfın ilk seviyesini açar, yani sınıf kilidi = sınıfın ilk seviyesinin kilidi.
///  - Her sınıfta 20 seviye vardır (<see cref="LevelsPerClass"/>). Henüz yapılmamış seviyeler gri ve kilitli görünür,
///    böylece yeni seviye eklenince ekran değişmeden dolar. Sınıfın 20. seviyesi sınav seviyesidir.
///  - Sınıf rozeti, sınıfın sınav seviyesi bitirilince kazanılır.
///
/// Veriler <see cref="LevelCatalog"/> ve <see cref="SaveManager"/>'dan okunur; ilerleme, kayıt ya da dil değişince kendiliğinden yenilenir.
/// Kartlar ve kutular, ekranın içindeki pasif şablonlardan çoğaltılır ve yeniden kullanılır.
/// </summary>
[DisallowMultipleComponent]
public class ClassSelectScreen : MonoBehaviour
{
    public const int LevelsPerClass = 20;
    public const int MaxStarsPerLevel = 3;

    [Header("Görünümler")]
    [SerializeField] private GameObject classView;
    [SerializeField] private RectTransform classContainer;
    [SerializeField] private GameObject levelView;
    [SerializeField] private RectTransform levelContainer;

    [Header("Üst çubuk")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Button backButton;
    [Tooltip("Seviye listesinde görünen özet (sınıf rozeti + sınıftaki toplam yıldız).")]
    [SerializeField] private GameObject summary;
    [SerializeField] private Image summaryBadgeIcon;
    [SerializeField] private TMP_Text summaryStarsText;

    [Header("Şablonlar (pasif, çoğaltılır)")]
    [SerializeField] private ClassCardView classCardTemplate;
    [SerializeField] private LevelSlotView levelSlotTemplate;

    [Header("Arka plan sprite'ları")]
    [SerializeField] private Sprite spriteBlue;
    [SerializeField] private Sprite spriteGreen;
    [SerializeField] private Sprite spriteYellow;
    [SerializeField] private Sprite spriteGrey;

    [Header("İçerik")]
    [Tooltip("İlk sürümde 2 sınıf var. İçeriği henüz hazır olmayan sınıflar \"Yakında\" olarak gösterilir.")]
    [Min(1)] [SerializeField] private int minimumClassCount = 2;

    private static readonly Color BadgeEarned = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color BadgeMissing = new Color(1f, 1f, 1f, 0.40f);

    private struct ClassInfo
    {
        public int classNo;
        public int firstIndex;   // Katalogdaki ilk seviyenin sırası (-1: sınıfta seviye yok)
        public int levelCount;
        public int completed;
        public int stars;
        public bool badge;
    }

    private readonly List<ClassCardView> cards = new List<ClassCardView>();
    private readonly List<LevelSlotView> slots = new List<LevelSlotView>();

    private int selectedClass = -1; // -1: sınıf listesi
    private bool loading;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(OnBackClicked);
    }

    private void OnEnable()
    {
        selectedClass = -1;
        loading = false;

        Localization.LanguageChanged += Refresh;
        SaveManager.ProgressChanged += Refresh;
        SaveManager.DataReplaced += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
        SaveManager.ProgressChanged -= Refresh;
        SaveManager.DataReplaced -= Refresh;
    }

    private void Update()
    {
        if (GameInput.BackPressed) OnBackClicked();
    }

    // ---------------------------------------------------------------- GEZİNME

    private void OnBackClicked()
    {
        if (loading) return;

        if (selectedClass >= 0)
        {
            selectedClass = -1;
            Refresh();
        }
        else
        {
            gameObject.SetActive(false);
        }
    }

    private void OpenClass(int classNo)
    {
        if (loading) return;

        selectedClass = classNo;
        Refresh();
    }

    private void OnLevelClicked(int catalogIndex)
    {
        if (loading) return;
        loading = true;

        SceneFlow.LoadGame(catalogIndex);
    }

    // ---------------------------------------------------------------- YENİLEME

    private void Refresh()
    {
        bool showLevels = selectedClass >= 0;

        if (classView != null) classView.SetActive(!showLevels);
        if (levelView != null) levelView.SetActive(showLevels);
        if (summary != null) summary.SetActive(showLevels);

        LevelCatalog catalog = LevelCatalog.Load();
        if (catalog == null)
        {
            Debug.LogWarning("[ClassSelectScreen] LevelCatalog bulunamadı (Resources/LevelCatalog).");
            return;
        }

        if (showLevels)
        {
            if (titleText != null) titleText.text = Localization.Get("ui.class", selectedClass);
            RefreshLevelView(catalog);
        }
        else
        {
            if (titleText != null) titleText.text = Localization.Get("ui.classes");
            RefreshClassView(catalog);
        }
    }

    // ---------------------------------------------------------------- SINIF LİSTESİ

    private void RefreshClassView(LevelCatalog catalog)
    {
        List<ClassInfo> infos = BuildClassInfos(catalog);
        EnsureCards(infos.Count);

        for (int i = 0; i < cards.Count; i++)
        {
            ClassCardView card = cards[i];
            if (i >= infos.Count)
            {
                card.gameObject.SetActive(false);
                continue;
            }

            ClassInfo info = infos[i];
            ClassCardView.CardState state;
            Sprite sprite;

            if (info.levelCount == 0)
            {
                // Içeriği henüz katalogda olmayan sınıf: "Coming Soon" yazmadan gri ve kilitli kart olarak gösterilir.
                state = ClassCardView.CardState.Locked;
                sprite = spriteGrey;
            }
            else if (!SaveManager.IsLevelUnlocked(catalog.Levels, info.firstIndex))
            {
                state = ClassCardView.CardState.Locked;
                sprite = spriteGrey;
            }
            else if (info.badge)
            {
                state = ClassCardView.CardState.Finished;
                sprite = spriteGreen;
            }
            else
            {
                state = ClassCardView.CardState.Open;
                sprite = spriteBlue;
            }

            int classNo = info.classNo;
            card.gameObject.SetActive(true);
            card.Bind(classNo, state, info.completed, LevelsPerClass, info.stars, LevelsPerClass * MaxStarsPerLevel,
                info.badge, sprite, () => OpenClass(classNo));
        }
    }

    private List<ClassInfo> BuildClassInfos(LevelCatalog catalog)
    {
        int maxClass = minimumClassCount;
        for (int i = 0; i < catalog.Count; i++)
        {
            LevelData level = catalog.Get(i);
            if (level != null && level.ClassNo > maxClass) maxClass = level.ClassNo;
        }

        var list = new List<ClassInfo>(maxClass);
        for (int classNo = 1; classNo <= maxClass; classNo++)
        {
            var info = new ClassInfo { classNo = classNo, firstIndex = -1 };

            for (int i = 0; i < catalog.Count; i++)
            {
                LevelData level = catalog.Get(i);
                if (level == null || level.ClassNo != classNo) continue;

                if (info.firstIndex < 0) info.firstIndex = i;
                info.levelCount++;

                int stars = SaveManager.GetStars(level);
                if (stars > 0)
                {
                    info.completed++;
                    info.stars += stars;
                    if (level.IsExam) info.badge = true;
                }
            }

            list.Add(info);
        }

        return list;
    }

    private void EnsureCards(int count)
    {
        while (cards.Count < count)
        {
            ClassCardView card = Instantiate(classCardTemplate, classContainer);
            card.name = "ClassCard_" + (cards.Count + 1);
            cards.Add(card);
        }
    }

    // ---------------------------------------------------------------- SEVİYE LİSTESİ

    private void RefreshLevelView(LevelCatalog catalog)
    {
        EnsureSlots(LevelsPerClass);

        int classStars = 0;
        bool badge = false;

        for (int number = 1; number <= LevelsPerClass; number++)
        {
            int index = FindLevelIndex(catalog, selectedClass, number);
            LevelData data = index >= 0 ? catalog.Get(index) : null;

            // Henüz yapılmamış seviyede 20. numara sınav seviyesi sayılır (GDD: her sınıfın son seviyesi sınav).
            bool isExam = data != null ? data.IsExam : number == LevelsPerClass;

            LevelSlotView.SlotState state;
            int stars = 0;

            if (data == null)
            {
                state = LevelSlotView.SlotState.Missing;
            }
            else if (!SaveManager.IsLevelUnlocked(catalog.Levels, index))
            {
                state = LevelSlotView.SlotState.Locked;
            }
            else
            {
                stars = SaveManager.GetStars(data);
                state = stars > 0 ? LevelSlotView.SlotState.Completed : LevelSlotView.SlotState.Open;
            }

            classStars += stars;
            if (data != null && data.IsExam && stars > 0) badge = true;

            LevelSlotView slot = slots[number - 1];
            slot.gameObject.SetActive(true);

            int capturedIndex = index;
            slot.Bind(number, state, stars, isExam, SlotSprite(state, isExam), () => OnLevelClicked(capturedIndex));
        }

        for (int i = LevelsPerClass; i < slots.Count; i++) slots[i].gameObject.SetActive(false);

        if (summaryStarsText != null) summaryStarsText.text = classStars + "/" + (LevelsPerClass * MaxStarsPerLevel);
        if (summaryBadgeIcon != null) summaryBadgeIcon.color = badge ? BadgeEarned : BadgeMissing;
    }

    private Sprite SlotSprite(LevelSlotView.SlotState state, bool isExam)
    {
        switch (state)
        {
            case LevelSlotView.SlotState.Missing:
            case LevelSlotView.SlotState.Locked:
                return spriteGrey;
            case LevelSlotView.SlotState.Open:
                return isExam ? spriteYellow : spriteBlue;
            default:
                return isExam ? spriteYellow : spriteGreen;
        }
    }

    private static int FindLevelIndex(LevelCatalog catalog, int classNo, int levelNo)
    {
        for (int i = 0; i < catalog.Count; i++)
        {
            LevelData level = catalog.Get(i);
            if (level != null && level.ClassNo == classNo && level.LevelNo == levelNo) return i;
        }
        return -1;
    }

    private void EnsureSlots(int count)
    {
        while (slots.Count < count)
        {
            LevelSlotView slot = Instantiate(levelSlotTemplate, levelContainer);
            slot.name = "LevelSlot_" + (slots.Count + 1);
            slots.Add(slot);
        }
    }
}
