using UnityEngine;

/// <summary>
/// Oyunun başlangıç dilini belirleyen platform arayüzü.
/// Editörde ve bağımsız çalışmada <see cref="SystemLanguageDetector"/> kullanılır.
/// İleride Yandex Games SDK eklendiğinde (adım 11.5) SDK'nın dil bilgisini döndüren bir sınıf yazılıp
/// <c>Localization.SetDetector(new YandexLanguageDetector())</c> ile bağlanır; başka kod değişmez.
/// </summary>
public interface ILanguageDetector
{
    /// <summary>
    /// Algılanan dil kodunu döndürür ("tr", "en", "ru" ya da "tr-TR" gibi bölge ekli biçimler).
    /// Algılanamıyorsa null döndürür.
    /// </summary>
    string DetectLanguageCode();
}

/// <summary>Unity'nin <see cref="Application.systemLanguage"/> değerini kullanan varsayılan algılayıcı.</summary>
public class SystemLanguageDetector : ILanguageDetector
{
    public string DetectLanguageCode()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Turkish: return "tr";
            case SystemLanguage.Russian: return "ru";
            case SystemLanguage.English: return "en";
            default: return null;
        }
    }
}
