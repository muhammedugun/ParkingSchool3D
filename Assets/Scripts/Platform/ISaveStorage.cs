using System;
using UnityEngine;

/// <summary>
/// Kayıt deposu arayüzü (Yapılacaklar 8.1). <see cref="SaveManager"/> kayıt verisini JSON metni olarak buraya yazar ve
/// buradan okur; verinin nerede durduğunu bilmez.
///
///  - Yerel depo: <see cref="PlayerPrefsSaveStorage"/> (WebGL'de PlayerPrefs tarayıcıda IndexedDB'ye yazılır).
///  - Bulut deposu: Yandex entegrasyonunda (11.5) bu arayüzü uygulayan bir sınıf yazılır ve
///    <see cref="SaveManager.SetCloudStorage"/> ile takılır.
/// </summary>
public interface ISaveStorage
{
    /// <summary>
    /// Kayıtlı JSON metnini okur ve <paramref name="onLoaded"/> ile bildirir (kayıt yoksa null ya da boş metin).
    /// Yerel depo geri çağrıyı aynı çağrı içinde (eşzamanlı) yapar; bulut deposu sonradan yapabilir.
    /// </summary>
    void Load(Action<string> onLoaded);

    /// <summary>JSON metnini yazar.</summary>
    void Save(string json);
}

/// <summary>Kaydı <see cref="PlayerPrefs"/> içinde tek bir metin anahtarı olarak tutar.</summary>
public class PlayerPrefsSaveStorage : ISaveStorage
{
    private const string PrefsKey = "SaveData.Json";

    public void Load(Action<string> onLoaded)
    {
        string json = PlayerPrefs.HasKey(PrefsKey) ? PlayerPrefs.GetString(PrefsKey, string.Empty) : null;
        onLoaded?.Invoke(json);
    }

    public void Save(string json)
    {
        PlayerPrefs.SetString(PrefsKey, json ?? string.Empty);
        PlayerPrefs.Save();
    }
}
