using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Liderlik tablosu ekranı. Ana menüdeki "Liderlik" butonu bu ekranı açar (<see cref="MainMenuController"/>.leaderboardScreen).
///
///  - Liste: tablonun ilk 10 oyuncusu. Oyuncu ilk 10'un dışındaysa listenin altında "..." ayırıcısı ve kendi satırı gösterilir.
///  - Giriş yapmamış oyuncu tabloyu yine görür; altta "giriş yapın" mesajı ve "Giriş yap" butonu çıkar.
///  - Yüklenirken, veri boşsa ya da zaman aşımında durum metni gösterilir. Dil değişirse ekran yenilenir.
/// </summary>
[DisallowMultipleComponent]
public class LeaderboardScreen : MonoBehaviour
{
    private const string LeaderboardName = "stars";
    private const int TopCount = 10;
    private const int AroundCount = 1;
    private const float TimeoutSeconds = 8f;

    [Header("Üst çubuk")]
    [SerializeField] private Button backButton;

    [Header("Liste")]
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private RectTransform rowContainer;
    [SerializeField] private LeaderboardRowView rowTemplate;
    [SerializeField] private TMP_Text statusText;

    [Header("Giriş")]
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private Button loginButton;

    private readonly List<LeaderboardRowView> rows = new List<LeaderboardRowView>();
    private int requestId;
    private bool loading;
    private float deadline;
    private List<LeaderboardEntry> lastEntries;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(Close);
        if (loginButton != null) loginButton.onClick.AddListener(OnLoginClicked);
        if (rowTemplate != null) rowTemplate.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += OnLanguageChanged;
        Reload();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= OnLanguageChanged;
        requestId++;
        loading = false;
    }

    private void Update()
    {
        if (GameInput.BackPressed) { Close(); return; }

        if (loading && Time.unscaledTime > deadline)
        {
            requestId++;
            loading = false;
            ClearRows();
            ShowStatus("ui.leaderboard.unavailable");
        }
    }

    // ---------------------------------------------------------------- OLAYLAR

    private void Close()
    {
        gameObject.SetActive(false);
    }

    private void OnLoginClicked()
    {
        LoginPrompt.RequestNow(Reload);
    }

    private void OnLanguageChanged()
    {
        if (loading || lastEntries == null) ShowStatusIfLoading();
        else BuildRows(lastEntries);
    }

    // ---------------------------------------------------------------- YÜKLEME

    private void Reload()
    {
        UpdateLoginPanel();
        ClearRows();

        IPlatformService platform = PlatformService.Current;
        if (platform == null)
        {
            lastEntries = null;
            ShowStatus("ui.leaderboard.unavailable");
            return;
        }

        lastEntries = null;
        loading = true;
        deadline = Time.unscaledTime + TimeoutSeconds;
        ShowStatus("ui.leaderboard.loading");

        int id = ++requestId;
        platform.GetLeaderboard(LeaderboardName, TopCount, AroundCount, entries => OnLoaded(id, entries));
    }

    private void OnLoaded(int id, List<LeaderboardEntry> entries)
    {
        if (id != requestId || !isActiveAndEnabled) return; // eski ya da zaman aşımına uğramış istek

        loading = false;
        lastEntries = entries ?? new List<LeaderboardEntry>();
        BuildRows(lastEntries);
    }

    private void ShowStatusIfLoading()
    {
        if (statusText != null && statusText.gameObject.activeSelf)
            ShowStatus(loading ? "ui.leaderboard.loading" : "ui.leaderboard.unavailable");
    }

    // ---------------------------------------------------------------- LİSTE

    private void BuildRows(List<LeaderboardEntry> entries)
    {
        ClearRows();
        UpdateLoginPanel();

        // Sıraya göre diz, aynı sırayı bir kez al.
        var sorted = new List<LeaderboardEntry>(entries);
        sorted.Sort((a, b) => a.rank.CompareTo(b.rank));

        var top = new List<LeaderboardEntry>();
        LeaderboardEntry? player = null;
        int lastRank = int.MinValue;

        foreach (LeaderboardEntry entry in sorted)
        {
            if (entry.rank == lastRank) continue;
            lastRank = entry.rank;

            if (top.Count < TopCount && entry.rank <= TopCount) top.Add(entry);
            if (entry.isPlayer && entry.rank > TopCount) player = entry;
        }

        if (top.Count == 0 && player == null)
        {
            ShowStatus("ui.leaderboard.empty");
            return;
        }

        HideStatus();

        foreach (LeaderboardEntry entry in top)
            AddRow(entry);

        if (player.HasValue)
        {
            int lastTopRank = top.Count > 0 ? top[top.Count - 1].rank : 0;
            if (player.Value.rank > lastTopRank + 1) AddGap();
            AddRow(player.Value);
        }

        if (rowContainer != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rowContainer);
        if (scrollRect != null) scrollRect.verticalNormalizedPosition = 1f;
    }

    private void AddRow(LeaderboardEntry entry)
    {
        LeaderboardRowView row = NewRow();
        if (row == null) return;

        string displayName = entry.name;
        if (string.IsNullOrEmpty(displayName))
            displayName = Localization.Get(entry.isPlayer ? "ui.leaderboard.you" : "ui.leaderboard.anonymous");

        row.gameObject.name = "Row_" + entry.rank;
        row.Apply(entry.rank, displayName, entry.score, entry.isPlayer);
    }

    private void AddGap()
    {
        LeaderboardRowView row = NewRow();
        if (row == null) return;

        row.gameObject.name = "Row_Gap";
        row.SetGap();
    }

    private LeaderboardRowView NewRow()
    {
        if (rowTemplate == null || rowContainer == null) return null;

        LeaderboardRowView row = Instantiate(rowTemplate, rowContainer);
        row.gameObject.SetActive(true);
        rows.Add(row);
        return row;
    }

    private void ClearRows()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] != null) Destroy(rows[i].gameObject);
        }
        rows.Clear();
    }

    // ---------------------------------------------------------------- DURUM / GİRİŞ

    private void ShowStatus(string key)
    {
        if (statusText == null) return;
        statusText.gameObject.SetActive(true);
        statusText.text = Localization.Get(key);
    }

    private void HideStatus()
    {
        if (statusText != null) statusText.gameObject.SetActive(false);
    }

    private void UpdateLoginPanel()
    {
        bool authorized = PlatformService.Current != null && PlatformService.Current.IsAuthorized;
        if (loginPanel != null) loginPanel.SetActive(!authorized);
    }
}
