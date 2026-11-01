#if UNITY_WEBGL
using System;
using System.Collections.Generic;
using Playgama;
using UnityEngine;

/// <summary>
/// Playgama Bridge bulut kaydı: <see cref="ISaveStorage"/>'ı <c>Bridge.storage</c> üzerinden uygular.
///  - Yeni kayıt "gameSave" anahtarına düz JSON metni olarak yazılır.
///  - Eski PluginYG (YG2) kaydı "saves" anahtarındaydı (tek elemanlı dizi, içinde SavesYG JSON'u, oyun kaydı "gameJson" alanında).
///    "gameSave" boşsa eski kayıt buradan okunup taşınır; böylece mevcut oyuncuların ilerlemesi korunur.
///    Eski "saves" anahtarına dokunulmaz (silinmez).
/// </summary>
public class BridgeSaveStorage : ISaveStorage
{
    private const string SaveKey = "gameSave";
    private const string LegacyKey = "saves";

    [Serializable]
    private class StringArrayWrapper { public string[] a; }

    [Serializable]
    private class LegacySaves { public string gameJson; }

    public void Load(Action<string> onLoaded)
    {
        Bridge.storage.Get(new List<string> { SaveKey, LegacyKey }, (success, values) =>
        {
            string result = string.Empty;

            if (success && values != null)
            {
                string current = values.Count > 0 ? values[0] : null;
                string legacy = values.Count > 1 ? values[1] : null;

                if (!string.IsNullOrEmpty(current)) result = current;
                else result = ExtractLegacyGameJson(legacy);
            }

            onLoaded?.Invoke(result);
        });
    }

    public void Save(string json)
    {
        Bridge.storage.Set(SaveKey, json ?? string.Empty);
    }

    /// <summary>Oyuncu girişi sonrası bulut verisi değişmiş olabilir: SaveManager kaydı yeniden okuyup çakışmayı çözer.</summary>
    public void NotifyDataChanged()
    {
        SaveManager.SetCloudStorage(this);
    }

    /// <summary>Eski YG2 kaydından oyun kaydını (gameJson) çıkarır. Bulunamazsa boş metin döner.</summary>
    private static string ExtractLegacyGameJson(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;

        try
        {
            string inner = raw.Trim();

            // Biçim 1: ["{...SavesYG json...}"] (Yandex'in döndürdüğü dizi).
            if (inner.StartsWith("["))
            {
                var wrapper = JsonUtility.FromJson<StringArrayWrapper>("{\"a\":" + inner + "}");
                if (wrapper == null || wrapper.a == null || wrapper.a.Length == 0) return string.Empty;
                inner = wrapper.a[0];
            }

            // Biçim 2: dış tırnaklı kaçışlı metin ("{\"gameJson\":...}").
            if (inner.StartsWith("\""))
            {
                var wrapper = JsonUtility.FromJson<StringArrayWrapper>("{\"a\":[" + inner + "]}");
                if (wrapper == null || wrapper.a == null || wrapper.a.Length == 0) return string.Empty;
                inner = wrapper.a[0];
            }

            if (string.IsNullOrEmpty(inner) || !inner.StartsWith("{")) return string.Empty;

            var legacy = JsonUtility.FromJson<LegacySaves>(inner);
            return legacy != null && !string.IsNullOrEmpty(legacy.gameJson) ? legacy.gameJson : string.Empty;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Eski kayıt (saves) okunamadı: " + e.Message);
            return string.Empty;
        }
    }
}
#endif
