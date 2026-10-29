using YG;

/// <summary>
/// Yandex Games dil algılayıcısı (Yapılacaklar 11.5): Yandex SDK'nın bildirdiği oyuncu dilini (<c>YG2.lang</c>) döndürür.
/// Oyuncu dili menüden elle seçtiyse <see cref="Localization"/> o seçimi kullanır, bu algılama yalnızca ilk açılışta geçerlidir.
/// </summary>
public class YandexLanguageDetector : ILanguageDetector
{
    public string DetectLanguageCode()
    {
        string code = YG2.lang;
        if (string.IsNullOrEmpty(code)) return null;

        code = code.Trim().ToLowerInvariant();

        // Rusça konuşulan bölgelerin Yandex dil kodları Rusçaya yönlendirilir (oyunda yalnızca TR / EN / RU var).
        switch (code)
        {
            case "be":
            case "kk":
            case "uk":
            case "uz":
                return "ru";
            default:
                return code;
        }
    }
}
