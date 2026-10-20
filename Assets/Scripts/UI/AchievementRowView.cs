using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Başarımlar listesindeki tek bir satır (Yapılacaklar 9.3). Görünümü <see cref="AchievementsScreen"/> belirler;
/// satır yalnızca verilen bilgiyi gösterir ve ödül butonuna basıldığını bildirir.
/// </summary>
[DisallowMultipleComponent]
public class AchievementRowView : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private Image iconBackground;
    [SerializeField] private Image icon;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private RectTransform barFill;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private Button claimButton;
    [SerializeField] private TMP_Text claimLabel;
    [SerializeField] private Image claimIcon;

    /// <summary>Ödül butonuna basılınca tetiklenir.</summary>
    public event Action<AchievementRowView> ClaimClicked;

    /// <summary>Satırın gösterdiği başarım.</summary>
    public AchievementDef Def { get; private set; }

    private void Awake()
    {
        if (claimButton != null) claimButton.onClick.AddListener(() => ClaimClicked?.Invoke(this));
    }

    /// <summary>Satırı verilen duruma göre doldurur. <paramref name="claimIconSprite"/> null ise buton ikonu gizlenir.</summary>
    public void Apply(
        AchievementStatus status,
        Sprite kindIcon,
        Color kindIconColor,
        Sprite iconBackgroundSprite,
        Color rowColor,
        string claimText,
        bool claimInteractable,
        Sprite claimIconSprite,
        Color claimIconColor)
    {
        Def = status.def;

        if (nameText != null) nameText.text = Localization.Get(status.def.NameKey);
        if (descriptionText != null) descriptionText.text = Localization.Get(status.def.DescKey);

        if (background != null) background.color = rowColor;
        if (iconBackground != null && iconBackgroundSprite != null) iconBackground.sprite = iconBackgroundSprite;
        if (icon != null)
        {
            if (kindIcon != null) icon.sprite = kindIcon;
            icon.color = kindIconColor;
        }

        float fraction = status.target > 0 ? Mathf.Clamp01((float)status.current / status.target) : 0f;
        if (status.unlocked) fraction = 1f;
        if (barFill != null) barFill.anchorMax = new Vector2(fraction, 1f);

        if (progressText != null)
        {
            int shown = status.unlocked ? status.target : status.current;
            progressText.text = shown + " / " + status.target;
        }

        if (claimLabel != null) claimLabel.text = claimText;
        if (claimButton != null) claimButton.interactable = claimInteractable;

        if (claimIcon != null)
        {
            claimIcon.gameObject.SetActive(claimIconSprite != null);
            if (claimIconSprite != null)
            {
                claimIcon.sprite = claimIconSprite;
                claimIcon.color = claimIconColor;
            }
        }
    }
}
