using System.Collections;
using UnityEngine;

/// <summary>
/// Bootstrap sahnesinin tek işi (Yapılacaklar 8.2): hangi sahneyle başlanacağını seçmek.
///  - Yeni oyuncu (hiç seviye bitirmemiş): doğrudan Seviye 1 (GDD Bölüm 7, ekran akışı).
///  - Diğerleri: ana menü.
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

        if (SaveManager.TotalStars <= 0)
            SceneFlow.LoadGame(0);
        else
            SceneFlow.LoadMenu();
    }
}
