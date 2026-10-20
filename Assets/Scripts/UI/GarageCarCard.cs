using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Garaj araç listesindeki tek bir araç kartı (Yapılacaklar 9.2). Görünümü <see cref="GarageScreen"/> belirler;
/// kart yalnızca tıklamayı bildirir ve verilen görselleri uygular.
/// </summary>
[DisallowMultipleComponent]
public class GarageCarCard : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private Image statusIcon;
    [SerializeField] private TMP_Text statusText;

    /// <summary>Kart tıklanınca tetiklenir.</summary>
    public event Action<GarageCarCard> Clicked;

    /// <summary>Katalogdaki sıra.</summary>
    public int Index { get; set; }

    private void Awake()
    {
        if (button != null) button.onClick.AddListener(() => Clicked?.Invoke(this));
    }

    /// <summary>Kartın görünümünü ayarlar. <paramref name="icon"/> null ise ikon gizlenir.</summary>
    public void Apply(string carName, Sprite backgroundSprite, string status, Sprite icon, Color iconColor)
    {
        if (nameText != null) nameText.text = carName;
        if (background != null && backgroundSprite != null) background.sprite = backgroundSprite;
        if (statusText != null) statusText.text = status;

        if (statusIcon != null)
        {
            statusIcon.gameObject.SetActive(icon != null);
            if (icon != null)
            {
                statusIcon.sprite = icon;
                statusIcon.color = iconColor;
            }
        }
    }
}
