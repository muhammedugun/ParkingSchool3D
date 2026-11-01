#if UNITY_WEBGL
using Playgama;

/// <summary>
/// Playgama Bridge dil algılayıcısı: platformun bildirdiği oyuncu dilini (<c>Bridge.platform.language</c>) döndürür.
/// Oyuncu dili menüden elle seçtiyse <see cref="Localization"/> o seçimi kullanır, bu algılama yalnızca ilk açılışta geçerlidir.
/// </summary>
public class BridgeLanguageDetector : ILanguageDetector
{
    public string DetectLanguageCode()
    {
        string code = Bridge.platform.language;
        if (string.IsNullOrEmpty(code)) return null;

        code = code.Trim().ToLowerInvariant();

        // "tr-TR" gibi bölgeli kodları ana dile indir.
        int dash = code.IndexOfAny(new[] { '-', '_' });
        if (dash > 0) code = code.Substring(0, dash);

        // Rusça konuşulan bölgelerin dil kodları Rusçaya yönlendirilir (oyunda yalnızca TR / EN / RU var).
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
#endif
