using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Nasıl oynanır" yardım ekranı: tuş ikonları (sür, el freni, kamera, yeniden başlat) ve seviyelerde karşılaşılan
/// mekanikler (bariyer, hareketli araç, rampa, tek yön, buz) kısa etiketlerle gösterilir.
/// Mobilde klavye tuşları gizlenir, dokunmatik kontrollere uygun açıklamalar gösterilir.
/// Duraklatma panelinden <see cref="HudController.OpenHowToPlay"/> ile açılır; Geri butonu ekranı kapatıp panele döndürür.
/// </summary>
[DisallowMultipleComponent]
public class HowToPlayScreen : MonoBehaviour
{
    [SerializeField] private Button backButton;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(Close);
    }

    private void OnEnable()
    {
        AdaptControlsForPlatform();
    }

    private void Update()
    {
        if (GameInput.BackPressed) Close();
    }

    /// <summary>Ekranı kapatır; altındaki duraklatma paneli açık kalır.</summary>
    public void Close()
    {
        gameObject.SetActive(false);
    }

    private void AdaptControlsForPlatform()
    {
        bool isMobile = PlatformService.Current.IsMobileDevice;

        AdaptRow("Panel/Content/Row_Drive", !isMobile, isMobile ? "tut.mobile.drive" : "tut.drive");
        AdaptRow("Panel/Content/Row_Handbrake", !isMobile, isMobile ? "tut.mobile.handbrake" : "tut.handbrake");
        AdaptRow("Panel/Content/Row_Camera", !isMobile, isMobile ? "tut.mobile.camera" : "tut.camera");
        AdaptRow("Panel/Content/Row_Restart", !isMobile, isMobile ? "tut.mobile.restart" : "tut.restart");
    }

    private void AdaptRow(string rowPath, bool showKeyIcons, string localizationKey)
    {
        Transform row = transform.Find(rowPath);
        if (row == null) return;

        Transform icons = row.Find("Icons");
        if (icons != null) icons.gameObject.SetActive(showKeyIcons);

        Transform label = row.Find("Label");
        if (label != null)
        {
            var localize = label.GetComponent<Localize>();
            if (localize != null) localize.SetKey(localizationKey);
        }
    }
}
