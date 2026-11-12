using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Başarımlar ve rozet sayfası (Yapılacaklar 9.3). Ana menüdeki "Başarımlar" butonu bu ekranı açar
/// (<see cref="MainMenuController"/>.achievementsScreen).
///
///  - Liste: görünen tüm başarımlar (<see cref="Achievements"/>). Önce ödülü alınabilenler, sonra kilitliler, en sonda alınmışlar.
///    Her satırda ad, açıklama, ilerleme çubuğu ve ödül butonu bulunur.
///  - Ödül: butona basınca para cüzdana eklenir (<see cref="SaveManager.TryClaimAchievement"/>). "Hepsini Al" tüm hazır ödülleri toplar.
///  - Ekran açıkken kayıt, para, araç sahipliği ya da dil değişirse liste kendiliğinden yenilenir.
/// </summary>
[DisallowMultipleComponent]
public class AchievementsScreen : MonoBehaviour
{
    [Header("Üst çubuk")]
    [SerializeField] private Button backButton;
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private TMP_Text summaryText;

    [Header("Liste")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform rowContainer;
    [SerializeField] private AchievementRowView rowTemplate;

    [Header("Hepsini al")]
    [SerializeField] private Button claimAllButton;
    [SerializeField] private TMP_Text claimAllLabel;

    [Header("Tür ikonları")]
    [SerializeField] private Sprite iconLevels;
    [SerializeField] private Sprite iconFlawless;
    [SerializeField] private Sprite iconStars;
    [SerializeField] private Sprite iconCars;
    [SerializeField] private Sprite iconClassBadge;

    [Header("Durum görselleri")]
    [SerializeField] private Sprite iconBackgroundNormal;
    [SerializeField] private Sprite iconBackgroundReady;
    [SerializeField] private Sprite iconBackgroundDone;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private Sprite checkSprite;
    [SerializeField] private Color goldColor = new Color(1f, 0.82f, 0.20f, 1f);
    [SerializeField] private Color rowNormalColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);
    [SerializeField] private Color rowReadyColor = new Color(0.30f, 0.26f, 0.10f, 0.96f);
    [SerializeField] private Color rowDoneColor = new Color(0.08f, 0.14f, 0.13f, 0.85f);
    [SerializeField] private Color readyIconColor = new Color(0.20f, 0.14f, 0.04f, 1f);

    private readonly List<AchievementRowView> rows = new List<AchievementRowView>();

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(Close);
        if (claimAllButton != null) claimAllButton.onClick.AddListener(OnClaimAllClicked);
        if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        SaveManager.CoinsChanged += OnCoinsChanged;
        SaveManager.ProgressChanged += Refresh;
        SaveManager.DataReplaced += Refresh;
        SaveManager.AchievementsChanged += Refresh;
        SaveManager.OwnedCarsChanged += Refresh;
        Localization.LanguageChanged += Refresh;

        Refresh();
        ScrollToTop();
    }

    private void OnDisable()
    {
        SaveManager.CoinsChanged -= OnCoinsChanged;
        SaveManager.ProgressChanged -= Refresh;
        SaveManager.DataReplaced -= Refresh;
        SaveManager.AchievementsChanged -= Refresh;
        SaveManager.OwnedCarsChanged -= Refresh;
        Localization.LanguageChanged -= Refresh;
    }

    private void Update()
    {
        if (GameInput.BackPressed) Close();
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void Close()
    {
        gameObject.SetActive(false);
    }

    private void OnCoinsChanged(int coins)
    {
        if (coinsText != null) coinsText.text = coins.ToString();
    }

    private void OnRowClaimClicked(AchievementRowView row)
    {
        if (row == null || row.Def == null) return;

        Achievements.TryClaim(row.Def);
        Refresh();
    }

    private void OnClaimAllClicked()
    {
        Achievements.ClaimAll();
        Refresh();
    }

    // ---------------------------------------------------------------- YENİLEME

    private void Refresh()
    {
        if (coinsText != null) coinsText.text = SaveManager.Coins.ToString();

        AchievementSnapshot snapshot = AchievementSnapshot.Capture();
        List<AchievementStatus> statuses = Achievements.GetVisibleStatuses(snapshot);

        EnsureRowCount(statuses.Count);

        int unlockedCount = 0;
        int claimableCount = 0;
        int claimableReward = 0;

        for (int i = 0; i < statuses.Count; i++)
        {
            AchievementStatus status = statuses[i];
            AchievementRowView row = rows[i];

            // Şablon konteynerin ilk çocuğudur; satırlar ondan sonra sıralanır.
            row.transform.SetSiblingIndex(i + 1);
            row.gameObject.name = "Row_" + status.def.Id;
            ApplyRow(row, status);

            if (status.unlocked) unlockedCount++;
            if (status.Claimable)
            {
                claimableCount++;
                claimableReward += status.def.Reward;
            }
        }

        if (summaryText != null)
            summaryText.text = Localization.Get("ui.achievements.unlocked_count", unlockedCount, statuses.Count);

        if (claimAllButton != null) claimAllButton.interactable = claimableCount > 0;
        if (claimAllLabel != null)
        {
            claimAllLabel.text = claimableCount > 0
                ? Localization.Get("ui.achievements.claim_all_reward", claimableReward)
                : Localization.Get("ui.achievements.claim_all");
        }
    }

    private void ApplyRow(AchievementRowView row, AchievementStatus status)
    {
        Color rowColor;
        Sprite iconBackground;
        string claimText;
        bool interactable;
        Sprite claimIcon;
        Color claimIconColor = Color.white;
        Color kindIconColor = Color.white;

        if (status.claimed)
        {
            rowColor = rowDoneColor;
            iconBackground = iconBackgroundDone;
            claimText = Localization.Get("ui.achievements.claimed");
            interactable = false;
            claimIcon = checkSprite;
        }
        else if (status.unlocked)
        {
            rowColor = rowReadyColor;
            iconBackground = iconBackgroundReady;
            kindIconColor = readyIconColor; // sarı zeminde beyaz ikon okunmaz
            claimText = Localization.Get("ui.achievements.claim_reward", status.def.Reward);
            interactable = true;
            claimIcon = coinSprite;
            claimIconColor = goldColor;
        }
        else
        {
            rowColor = rowNormalColor;
            iconBackground = iconBackgroundNormal;
            claimText = "+" + status.def.Reward;
            interactable = false;
            claimIcon = coinSprite;
            claimIconColor = goldColor;
        }

        row.Apply(status, IconFor(status.def.Kind), kindIconColor, iconBackground, rowColor, claimText, interactable, claimIcon, claimIconColor);
    }

    private Sprite IconFor(AchievementKind kind)
    {
        switch (kind)
        {
            case AchievementKind.LevelsCompleted: return iconLevels;
            case AchievementKind.FlawlessLevels: return iconFlawless;
            case AchievementKind.TotalStars: return iconStars;
            case AchievementKind.CarsOwned: return iconCars;
            default: return iconClassBadge;
        }
    }

    /// <summary>Satır sayısını liste uzunluğuna getirir (fazlalar silinir, eksikler şablondan üretilir).</summary>
    private void EnsureRowCount(int count)
    {
        while (rows.Count > count)
        {
            AchievementRowView extra = rows[rows.Count - 1];
            rows.RemoveAt(rows.Count - 1);
            if (extra != null) Destroy(extra.gameObject);
        }

        if (rowTemplate == null || rowContainer == null) return;

        while (rows.Count < count)
        {
            AchievementRowView row = Instantiate(rowTemplate, rowContainer);
            row.gameObject.SetActive(true);
            row.ClaimClicked += OnRowClaimClicked;
            rows.Add(row);
        }
    }

    private void ScrollToTop()
    {
        if (rowContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rowContainer);
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }
}
