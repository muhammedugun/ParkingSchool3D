using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Arayüz tık sesi (Yapılacaklar 7.3). Button, Toggle ya da Slider ile aynı nesnede durur.
///
/// Elle eklemek gerekmez: <see cref="GameSfx"/> ekrandaki tüm Button, Toggle ve Slider'lara bunu kendiliğinden ekler.
/// Elle eklemenin tek sebebi bir nesnenin sesini kapatmak ya da türünü değiştirmektir.
///
///  - Button: onClick'te "tık" sesi. Etkileşime kapalı (interactable = false) butonda onClick tetiklenmediği için ses de çıkmaz.
///  - Toggle: oyuncu tıkladığında "aç/kapa" sesi. Kod ile isOn değiştirilince (ayar ekranı açılırken) ses ÇIKMAZ.
///  - Slider: oyuncu bırakınca tek bir hafif tık. Sürüklerken sürekli ses yoktur.
/// Sesler <see cref="SfxLibrary"/> içindedir ve efekt kanalından çalar.
/// </summary>
[DisallowMultipleComponent]
public class UiClickSound : MonoBehaviour, IPointerClickHandler, IPointerUpHandler
{
    public enum SoundKind
    {
        /// <summary>Nesnenin bileşenine göre otomatik (Button = tık, Toggle = aç/kapa, Slider = bırakma).</summary>
        Auto = 0,
        Click = 1,
        Toggle = 2,
        Slider = 3,

        /// <summary>Bu nesne sessiz olsun.</summary>
        None = 4
    }

    [SerializeField] private SoundKind kind = SoundKind.Auto;

    private Button button;
    private Toggle toggle;
    private Slider slider;
    private SoundKind resolved;

    private void Awake()
    {
        button = GetComponent<Button>();
        toggle = GetComponent<Toggle>();
        slider = GetComponent<Slider>();

        resolved = kind;
        if (resolved == SoundKind.Auto)
        {
            if (button != null) resolved = SoundKind.Click;
            else if (toggle != null) resolved = SoundKind.Toggle;
            else if (slider != null) resolved = SoundKind.Slider;
            else resolved = SoundKind.None;
        }

        // Buton sesi onClick'e bağlanır: klavye (Submit) ve fare/dokunma aynı yoldan geçer.
        if (resolved == SoundKind.Click && button != null)
            button.onClick.AddListener(OnButtonClicked);
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(OnButtonClicked);
    }

    private void OnButtonClicked()
    {
        GameSfx.PlayUiClick();
    }

    // Toggle: onValueChanged yerine gerçek tıklamaya bakılır; kodla yapılan değişiklikler ses çıkarmasın.
    public void OnPointerClick(PointerEventData eventData)
    {
        if (resolved != SoundKind.Toggle || toggle == null) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (!toggle.IsActive() || !toggle.IsInteractable()) return;

        GameSfx.PlayUiToggle();
    }

    // Slider: bırakma anında tek ses.
    public void OnPointerUp(PointerEventData eventData)
    {
        if (resolved != SoundKind.Slider || slider == null) return;
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (!slider.IsActive() || !slider.IsInteractable()) return;

        GameSfx.PlayUiSlider();
    }
}
