using System.Collections;
using UnityEngine;

/// <summary>
/// Bootstrap sahnesinin tek işi (Yapılacaklar 8.2): hangi sahneyle başlanacağını seçmek.
///  - Yeni oyuncu dahil herkes: önce ana menü (Seviye 1'e menüdeki Oyna butonuyla geçilir).
/// Bulut kaydı varsa (WebGL/Yandex, 11.5) önce bulutla eşitlenir (en çok <see cref="CloudSyncTimeoutSeconds"/> sn beklenir),
/// karar ondan sonra verilir. Bulut gecikirse oyun yerel kayıtla açılır, bulut verisi sonradan gelirse kayıt güncellenir.
/// </summary>
[DisallowMultipleComponent]
public class BootstrapLoader : MonoBehaviour
{
    private const float CloudSyncTimeoutSeconds = 3f;

    private IEnumerator Start()
    {
        ISaveStorage cloud = PlatformService.Current.CloudSaveStorage;
        if (cloud != null)
        {
            bool synced = false;
            SaveManager.SetCloudStorage(cloud, () => synced = true);

            float waited = 0f;
            while (!synced && waited < CloudSyncTimeoutSeconds)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        // Yeni oyuncu dahil herkes önce ana menüyü görür; Seviye 1'e menüdeki Oyna butonuyla geçilir.
        // GameMonetize: oyun yüklendikten sonra, oynanış başlamadan önce reklam göster.
        bool adDone = false;
        InterstitialAds.OnGameLoaded(() => adDone = true);
        while (!adDone) yield return null;

        SceneFlow.LoadMenu();
    }
}
