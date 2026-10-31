using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Liderlik tablosu satırı: sıra, oyuncu adı ve yıldız sayısı. Şablon <see cref="LeaderboardScreen"/> tarafından çoğaltılır.</summary>
public class LeaderboardRowView : MonoBehaviour
{
    [SerializeField] private Image background;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private GameObject starIcon;
    [SerializeField] private Color normalColor = new Color(0.12f, 0.16f, 0.25f, 0.92f);
    [SerializeField] private Color playerColor = new Color(0.30f, 0.26f, 0.10f, 0.96f);

    public void Apply(int rank, string playerName, int score, bool isPlayer)
    {
        if (background != null) background.color = isPlayer ? playerColor : normalColor;
        if (rankText != null) rankText.text = rank > 0 ? rank.ToString() : "-";
        if (nameText != null) nameText.text = playerName;
        if (scoreText != null) scoreText.text = score.ToString();
        if (starIcon != null) starIcon.SetActive(true);
    }

    /// <summary>İlk 10 ile oyuncunun satırı arasındaki "..." ayırıcısı.</summary>
    public void SetGap()
    {
        if (background != null) background.color = new Color(0f, 0f, 0f, 0f);
        if (rankText != null) rankText.text = string.Empty;
        if (nameText != null) nameText.text = "...";
        if (scoreText != null) scoreText.text = string.Empty;
        if (starIcon != null) starIcon.SetActive(false);
    }
}
