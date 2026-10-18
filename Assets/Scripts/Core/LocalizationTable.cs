using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Oyunun desteklediği diller.</summary>
public enum GameLanguage
{
    TR = 0,
    EN = 1,
    RU = 2
}

/// <summary>
/// Tüm oyun metinlerinin tutulduğu TEK tablo. Her satır: anahtar + TR/EN/RU karşılıkları.
/// Yeni metin eklemek için Inspector'da "Entries" listesine satır eklemek yeterlidir.
/// Bir dilin karşılığı boş bırakılırsa İngilizce kullanılır.
/// Biçimli metinlerde {0}, {1} yer tutucuları kullanılabilir (örn. "Seviye {0}").
/// </summary>
[CreateAssetMenu(fileName = "LocalizationTable", menuName = "Parking School/Localization Table")]
public class LocalizationTable : ScriptableObject
{
    [Serializable]
    public class Entry
    {
        public string key;
        [TextArea(1, 4)] public string tr;
        [TextArea(1, 4)] public string en;
        [TextArea(1, 4)] public string ru;

        public string Get(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.TR: return tr;
                case GameLanguage.RU: return ru;
                default: return en;
            }
        }
    }

    public List<Entry> entries = new List<Entry>();

    private Dictionary<string, Entry> _lookup;

    private void OnEnable() { _lookup = null; }
    private void OnValidate() { _lookup = null; }

    /// <summary>
    /// Anahtarın seçili dildeki metnini döndürür. Seçili dilde boşsa İngilizceye düşer.
    /// Anahtar tabloda yoksa false döner.
    /// </summary>
    public bool TryGet(string key, GameLanguage language, out string value)
    {
        value = null;
        if (string.IsNullOrEmpty(key)) return false;

        if (_lookup == null) BuildLookup();
        if (!_lookup.TryGetValue(key, out Entry entry)) return false;

        value = entry.Get(language);
        if (string.IsNullOrEmpty(value)) value = entry.en;
        return !string.IsNullOrEmpty(value);
    }

    private void BuildLookup()
    {
        _lookup = new Dictionary<string, Entry>(entries.Count);
        foreach (Entry e in entries)
        {
            if (e == null || string.IsNullOrEmpty(e.key)) continue;
            if (_lookup.ContainsKey(e.key))
            {
                Debug.LogWarning($"[Localization] Yinelenen anahtar: '{e.key}' (ilk satır kullanılır).", this);
                continue;
            }
            _lookup.Add(e.key, e);
        }
    }
}
