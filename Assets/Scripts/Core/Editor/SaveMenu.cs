using UnityEditor;
using UnityEngine;

/// <summary>Kayıt sistemi için editör menüleri (Yapılacaklar 8.1): kaydı görüntüle, ilerlemeyi sıfırla.</summary>
public static class SaveMenu
{
    [MenuItem("Parking School/Save/Print Save Data")]
    private static void PrintSaveData()
    {
        Debug.Log("[SaveManager] Kayıt:\n" + SaveManager.ExportJson());
    }

    [MenuItem("Parking School/Save/Reset Progress (keeps settings)")]
    private static void ResetProgress()
    {
        if (!EditorUtility.DisplayDialog("İlerlemeyi sıfırla",
                "Tüm seviye yıldızları, para ve açık araçlar silinecek. Ayarlar (ses, dil, kamera) korunur. Devam edilsin mi?",
                "Sıfırla", "Vazgeç"))
            return;

        SaveManager.ResetProgress();
        Debug.Log("[SaveManager] İlerleme sıfırlandı.");
    }
}
