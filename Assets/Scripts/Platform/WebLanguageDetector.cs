#if UNITY_WEBGL
/// <summary>
/// Sitenin (WebGL sablonundaki platform bagdastiricisinin) bildirdigi oyuncu dilini dondurur.
/// Oyuncu dili menuden elle sectiyse <see cref="Localization"/> o secimi kullanir, bu algilama yalnizca ilk acilista gecerlidir.
/// </summary>
public class WebLanguageDetector : ILanguageDetector
{
    public string DetectLanguageCode()
    {
        string code = WebPlatformNative.GetLanguage();
        if (string.IsNullOrEmpty(code)) return null;

        code = code.Trim().ToLowerInvariant();

        // Rusca konusulan bolgelerin dil kodlari Rusca'ya yonlendirilir (oyunda yalnizca TR / EN / RU var).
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
