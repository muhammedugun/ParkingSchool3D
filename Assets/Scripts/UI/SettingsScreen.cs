using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ayarlar ekranı (Yapılacaklar 8.4). Ana menüdeki "Ayarlar" butonu bu ekranı açar
/// (<see cref="MainMenuController"/>'daki settingsScreen alanı).
///
/// Ayarlar:
///  - Müzik aç/kapat ve efekt aç/kapat: <see cref="AudioManager"/> (müzik ve efekt ayrı kanallardır).
///  - Dil: TR / EN / RU. <see cref="Localization.SetLanguage"/> dili değiştirir ve oyuncu seçimi olarak kaydeder.
///  - Kamera tercihi: 3. kişi / kuş bakışı. Oyunda C tuşuyla yapılan seçimle aynı kayıt kullanılır
///    (<see cref="CameraModeSwitcher.PrefsKey"/>), yani iki yoldan yapılan seçim birbirini günceller.
///
/// Ayarlar canlı sistemlerinde (PlayerPrefs) durur. Her değişiklikten sonra <see cref="SaveManager.Flush"/> çağrılır;
/// böylece ayarların anlık görüntüsü kayda (ve ileride bulut kaydına) hemen yazılır.
/// Ekran açıkken ayar başka yoldan değişirse (dil, ses, buluttan kayıt) kendiliğinden yenilenir.
/// Seçenek butonlarının görünümü ve kutucukların durumu kodla ayarlanır; kutucuk durumu değişince tık sesi çıkmaz
/// (<see cref="UiClickSound"/> yalnızca oyuncunun gerçek tıklamasında çalar).
/// </summary>
[DisallowMultipleComponent]
public class SettingsScreen : MonoBehaviour
{
    /// <summary>Dil ve kamera seçeneklerinin tek bir butonu: arka plan ve seçili işareti.</summary>
    [Serializable]
    private class OptionView
    {
        public Button button;
        public Image background;
        public GameObject checkmark;
    }

    // Seçenek sıraları builder'daki sıralamayla aynıdır.
    private static readonly GameLanguage[] LanguageOrder = { GameLanguage.TR, GameLanguage.EN, GameLanguage.RU };
    private static readonly CameraModeSwitcher.Mode[] CameraOrder = { CameraModeSwitcher.Mode.ThirdPerson, CameraModeSwitcher.Mode.TopDown };

    [Header("Üst çubuk")]
    [SerializeField] private Button backButton;

    [Header("Ses")]
    [SerializeField] private Toggle musicToggle;
    [SerializeField] private Toggle sfxToggle;

    [Header("Dil (sıra: TR, EN, RU)")]
    [SerializeField] private OptionView[] languageOptions;

    [Header("Kamera (sıra: 3. kişi, kuş bakışı)")]
    [SerializeField] private OptionView[] cameraOptions;

    [Header("Seçenek arka planları")]
    [SerializeField] private Sprite spriteNormal;
    [SerializeField] private Sprite spriteSelected;

    [Header("Hesap")]
    [SerializeField] private Button loginButton;
    [SerializeField] private Localize loginStatus;

    private void Awake()
    {
        if (backButton != null) backButton.onClick.AddListener(Close);
        if (musicToggle != null) musicToggle.onValueChanged.AddListener(OnMusicToggled);
        if (sfxToggle != null) sfxToggle.onValueChanged.AddListener(OnSfxToggled);
        if (loginButton != null) loginButton.onClick.AddListener(OnLoginClicked);

        for (int i = 0; languageOptions != null && i < languageOptions.Length; i++)
        {
            int index = i;
            if (languageOptions[i].button != null) languageOptions[i].button.onClick.AddListener(() => OnLanguageClicked(index));
        }

        for (int i = 0; cameraOptions != null && i < cameraOptions.Length; i++)
        {
            int index = i;
            if (cameraOptions[i].button != null) cameraOptions[i].button.onClick.AddListener(() => OnCameraClicked(index));
        }
    }

    private void OnEnable()
    {
        AudioManager.SettingsChanged += Refresh;
        Localization.LanguageChanged += Refresh;
        SaveManager.DataReplaced += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        AudioManager.SettingsChanged -= Refresh;
        Localization.LanguageChanged -= Refresh;
        SaveManager.DataReplaced -= Refresh;
    }

    private void Update()
    {
        if (GameInput.BackPressed) Close();
    }

    // ---------------------------------------------------------------- OYUNCU İŞLEMLERİ

    private void Close()
    {
        gameObject.SetActive(false);
    }

    private void OnLoginClicked()
    {
        // Giriş yalnızca oyuncunun bu düğmeye basmasıyla istenir (Yandex 1.2.1).
        LoginPrompt.RequestNow(Refresh);
    }

    private void OnMusicToggled(bool enabled)
    {
        AudioManager.SetMusicEnabled(enabled);
        SaveNow();
    }

    private void OnSfxToggled(bool enabled)
    {
        AudioManager.SetSfxEnabled(enabled);
        SaveNow();
    }

    private void OnLanguageClicked(int index)
    {
        if (index < 0 || index >= LanguageOrder.Length) return;

        Localization.SetLanguage(LanguageOrder[index]);
        SaveNow();
        Refresh();
    }

    private void OnCameraClicked(int index)
    {
        if (index < 0 || index >= CameraOrder.Length) return;

        CameraModeSwitcher.Mode mode = CameraOrder[index];

        // Ana menüde kamera yönetici yoktur; oyun sahnesi bu kaydı yüklerken okur. Oyun içinde açılırsa yönetici de güncellenir.
        var switcher = FindFirstObjectByType<CameraModeSwitcher>();
        if (switcher != null)
        {
            switcher.SetMode(mode);
        }

        PlayerPrefs.SetInt(CameraModeSwitcher.PrefsKey, (int)mode);
        PlayerPrefs.Save();

        SaveNow();
        Refresh();
    }

    /// <summary>Ses ayarının gecikmeli kaydını hemen yazar, sonra ayarların anlık görüntüsünü kayda işler.</summary>
    private static void SaveNow()
    {
        AudioManager.Flush();
        SaveManager.Flush();
    }

    // ---------------------------------------------------------------- YENİLEME

    private void Refresh()
    {
        // Değeri kodla ayarlarken olay tetiklenmesin (yoksa ayar tekrar yazılır).
        if (musicToggle != null) musicToggle.SetIsOnWithoutNotify(AudioManager.MusicEnabled);
        if (sfxToggle != null) sfxToggle.SetIsOnWithoutNotify(AudioManager.SfxEnabled);

        GameLanguage language = Localization.Current;
        for (int i = 0; languageOptions != null && i < languageOptions.Length && i < LanguageOrder.Length; i++)
            ApplyOption(languageOptions[i], LanguageOrder[i] == language);

        CameraModeSwitcher.Mode cameraMode = CurrentCameraMode();
        for (int i = 0; cameraOptions != null && i < cameraOptions.Length && i < CameraOrder.Length; i++)
            ApplyOption(cameraOptions[i], CameraOrder[i] == cameraMode);

        // GamePix'te giriş yoktur: Hesap satırı (giriş düğmesi + ipucu yazısı) tamamen gizlenir.
        if (GamePixInfo.IsActive)
        {
            HideAccountRow();
            return;
        }

        bool authorized = PlatformService.Current != null && PlatformService.Current.IsAuthorized;
        if (loginButton != null) loginButton.gameObject.SetActive(!authorized);
        if (loginStatus != null) loginStatus.SetKey(authorized ? "ui.logged_in" : "ui.login_hint");
    }

    private void HideAccountRow()
    {
        Transform row = loginButton != null ? loginButton.transform.parent : null;
        bool sharedRow = row != null && loginStatus != null && loginStatus.transform.parent == row && row.childCount == 2;
        if (sharedRow)
        {
            row.gameObject.SetActive(false);
            return;
        }

        if (loginButton != null) loginButton.gameObject.SetActive(false);
        if (loginStatus != null) loginStatus.gameObject.SetActive(false);
    }

    private static CameraModeSwitcher.Mode CurrentCameraMode()
    {
        int saved = PlayerPrefs.GetInt(CameraModeSwitcher.PrefsKey, (int)CameraModeSwitcher.Mode.ThirdPerson);
        return Enum.IsDefined(typeof(CameraModeSwitcher.Mode), saved)
            ? (CameraModeSwitcher.Mode)saved
            : CameraModeSwitcher.Mode.ThirdPerson;
    }

    private void ApplyOption(OptionView option, bool selected)
    {
        if (option == null) return;

        Sprite sprite = selected ? spriteSelected : spriteNormal;
        if (option.background != null && sprite != null) option.background.sprite = sprite;
        if (option.checkmark != null) option.checkmark.SetActive(selected);
    }
}
