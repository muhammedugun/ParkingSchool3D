using TMPro;
using UnityEngine;

/// <summary>
/// TMP_Text bulunan objeye eklenir; metni <see cref="Localization"/> tablosundaki anahtara göre
/// doldurur ve dil değişince otomatik günceller.
///
/// Biçimli metinler ("Seviye {0}") için kodda <see cref="SetArgs"/> çağrılır.
/// Anahtarı koddan değiştirmek için <see cref="SetKey"/> kullanılır.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
[DisallowMultipleComponent]
public class Localize : MonoBehaviour
{
    [Tooltip("LocalizationTable'daki anahtar (örn. ui.play)")]
    [SerializeField] private string key;

    private TMP_Text _text;
    private object[] _args;

    public string Key => key;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        Localization.LanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        Localization.LanguageChanged -= Refresh;
    }

    /// <summary>Anahtarı değiştirir ve metni hemen günceller.</summary>
    public void SetKey(string newKey)
    {
        key = newKey;
        Refresh();
    }

    /// <summary>Biçimli metin parametrelerini ayarlar ve metni hemen günceller.</summary>
    public void SetArgs(params object[] args)
    {
        _args = args;
        Refresh();
    }

    /// <summary>Metni seçili dilde yeniden yazar.</summary>
    public void Refresh()
    {
        if (_text == null) _text = GetComponent<TMP_Text>();
        if (_text == null || string.IsNullOrEmpty(key)) return;

        _text.text = Localization.Get(key, _args);
    }
}
