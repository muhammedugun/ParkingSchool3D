using UnityEngine;

/// <summary>
/// Bootstrap sahnesinin tek işi (Yapılacaklar 8.2): hangi sahneyle başlanacağını seçmek.
///  - Yeni oyuncu (hiç seviye bitirmemiş): doğrudan Seviye 1 (GDD Bölüm 7, ekran akışı).
///  - Diğerleri: ana menü.
/// Kayıt sistemi ilk erişimde yerel kaydı okur; bulut kaydı (11.5) bağlanınca bu karar oradan sonra verilebilir.
/// </summary>
[DisallowMultipleComponent]
public class BootstrapLoader : MonoBehaviour
{
    private void Start()
    {
        if (SaveManager.TotalStars <= 0)
            SceneFlow.LoadGame(0);
        else
            SceneFlow.LoadMenu();
    }
}
