using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sınıf seçim ekranındaki tek bir sınıf kartı (Yapılacaklar 8.3). Görünümü <see cref="ClassSelectScreen"/> yönetir;
/// bu sınıf yalnızca verilen duruma göre kendini çizer.
///
/// Durumlar:
///  - Soon:     Sınıfın içeriği henüz hazır değil. Gri, kilitli, "Yakında" yazar.
///  - Locked:   Sınıf var ama önceki sınıf bitmediği için kilitli. Gri, kilit ikonu.
///  - Open:     Oynanabilir. Mavi.
///  - Finished: Sınıf bitirildi (sınav seviyesi geçildi), sınıf rozeti kazanıldı. Yeşil, altın madalya.
/// </summary>
[DisallowMultipleComponent]
public class ClassCardView : MonoBehaviour
{
    public enum CardState
    {
        Soon = 0,
        Locked = 1,
        Open = 2,
        Finished = 3
    }

    private static readonly Color BadgeEarned = new Color(1f, 0.82f, 0.20f, 1f);

    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private Image badgeIcon;
    [SerializeField] private Image lockIcon;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private GameObject starsRow;
    [SerializeField] private TMP_Text starsText;
    [SerializeField] private GameObject soonText;

    public void Bind(int classNo, CardState state, int completedLevels, int totalLevels, int stars, int maxStars,
        bool badgeEarned, Sprite backgroundSprite, Action onClick)
    {
        bool soon = state == CardState.Soon;
        bool locked = state == CardState.Soon || state == CardState.Locked;
        bool playable = !locked;

        if (background != null && backgroundSprite != null) background.sprite = backgroundSprite;

        if (titleText != null)
        {
            titleText.text = Localization.Get("ui.class", classNo);
            Color c = Color.white;
            c.a = locked ? 0.6f : 1f;
            titleText.color = c;
        }

        if (badgeIcon != null)
        {
            badgeIcon.color = badgeEarned ? BadgeEarned : new Color(1f, 1f, 1f, locked ? 0.20f : 0.40f);
        }

        if (lockIcon != null) lockIcon.gameObject.SetActive(locked);
        if (soonText != null) soonText.SetActive(soon);

        if (progressText != null)
        {
            progressText.gameObject.SetActive(!soon);
            if (!soon) progressText.text = Localization.Get("ui.levels_done", completedLevels, totalLevels);
        }

        if (starsRow != null) starsRow.SetActive(!soon);
        if (starsText != null && !soon) starsText.text = stars + "/" + maxStars;

        if (button != null)
        {
            button.interactable = playable;
            button.onClick.RemoveAllListeners();
            if (onClick != null) button.onClick.AddListener(() => onClick());
        }
    }
}
