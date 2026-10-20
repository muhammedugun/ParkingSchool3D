using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Seviye seçim ekranındaki tek bir seviye kutusu (Yapılacaklar 8.3). Görünümü <see cref="ClassSelectScreen"/> yönetir;
/// bu sınıf yalnızca verilen duruma göre kendini çizer.
///
/// Durumlar:
///  - Missing:   Seviye henüz yapılmamış (örn. Sınıf 1'in 4-20 numaraları). Gri, kilitli görünür, tıklanmaz.
///  - Locked:    Seviye var ama önceki seviye bitmediği için kilitli. Gri, kilit ikonu, tıklanmaz.
///  - Open:      Açık ve henüz bitmemiş. Boş yıldızlar.
///  - Completed: Bitmiş. Kazanılan yıldızlar dolu.
/// Sınav seviyesinde köşede kupa ikonu görünür.
/// </summary>
[DisallowMultipleComponent]
public class LevelSlotView : MonoBehaviour
{
    public enum SlotState
    {
        Missing = 0,
        Locked = 1,
        Open = 2,
        Completed = 3
    }

    private static readonly Color StarFilled = new Color(1f, 0.82f, 0.20f, 1f);
    private static readonly Color StarEmpty = new Color(0.08f, 0.10f, 0.18f, 0.55f);
    private static readonly Color ExamGold = new Color(1f, 0.82f, 0.20f, 1f);

    [SerializeField] private Button button;
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text numberText;
    [SerializeField] private Image lockIcon;
    [SerializeField] private Image examIcon;
    [SerializeField] private Image[] stars;

    /// <param name="number">Sınıf içindeki seviye numarası (1-20).</param>
    /// <param name="starCount">Kazanılan yıldız (0-3). Yalnızca Completed durumunda anlamlıdır.</param>
    /// <param name="onClick">Açık ya da bitmiş kutuya tıklanınca çağrılır.</param>
    public void Bind(int number, SlotState state, int starCount, bool isExam, Sprite backgroundSprite, Action onClick)
    {
        bool playable = state == SlotState.Open || state == SlotState.Completed;
        bool locked = !playable;

        if (background != null && backgroundSprite != null) background.sprite = backgroundSprite;

        if (numberText != null)
        {
            numberText.text = number.ToString();
            Color c = Color.white;
            c.a = locked ? 0.55f : 1f;
            numberText.color = c;
        }

        if (lockIcon != null) lockIcon.gameObject.SetActive(locked);

        if (examIcon != null)
        {
            examIcon.gameObject.SetActive(isExam);
            Color c = ExamGold;
            if (locked) c.a = 0.55f;
            examIcon.color = c;
        }

        if (stars != null)
        {
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null) continue;

                stars[i].gameObject.SetActive(playable);
                stars[i].color = i < starCount ? StarFilled : StarEmpty;
            }
        }

        if (button != null)
        {
            button.interactable = playable;
            button.onClick.RemoveAllListeners();
            if (onClick != null) button.onClick.AddListener(() => onClick());
        }
    }
}
