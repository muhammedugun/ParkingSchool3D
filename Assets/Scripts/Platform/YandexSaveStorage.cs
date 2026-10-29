using System;
using YG;

/// <summary>
/// Yandex bulut kaydı (Yapılacaklar 11.5): <see cref="ISaveStorage"/>'ı YG2 kayıt sistemi üzerinden uygular.
/// Oyun kaydı <c>YG2.saves.gameJson</c> alanında tutulur. Yandex verisi geç gelirse ya da değişirse
/// (ör. oyuncu giriş yapınca) <see cref="SaveManager.SetCloudStorage"/> yeniden çağrılır; çakışmayı SaveManager çözer.
/// </summary>
public class YandexSaveStorage : ISaveStorage
{
    private Action<string> _pendingLoad;
    private bool _served;
    private string _lastServedJson;

    public YandexSaveStorage()
    {
        YG2.onGetSDKData += OnSdkData;
    }

    public void Load(Action<string> onLoaded)
    {
        if (YG2.isSDKEnabled)
        {
            Serve(onLoaded);
            return;
        }

        _pendingLoad = onLoaded; // SDK hazır olunca (onGetSDKData) cevaplanır.
    }

    public void Save(string json)
    {
        if (!YG2.isSDKEnabled) return; // SDK hazır değilken yazma; kayıt yerelde zaten duruyor.

        YG2.saves.gameJson = json ?? string.Empty;
        YG2.SaveProgress();
    }

    private void OnSdkData()
    {
        if (_pendingLoad != null)
        {
            var cb = _pendingLoad;
            _pendingLoad = null;
            Serve(cb);
            return;
        }

        // Daha önce cevap verildi ve bulut verisi sonradan değişti: yeniden eşitle.
        if (_served && YG2.saves.gameJson != _lastServedJson && !string.IsNullOrEmpty(YG2.saves.gameJson))
        {
            SaveManager.SetCloudStorage(this);
        }
    }

    private void Serve(Action<string> cb)
    {
        _served = true;
        _lastServedJson = YG2.saves.gameJson;
        cb?.Invoke(_lastServedJson);
    }
}
