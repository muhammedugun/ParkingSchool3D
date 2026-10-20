using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Butona eklenince tıklamada ana menü sahnesine döner (Yapılacaklar 8.2). Duraklatma paneli ile seviye sonu / başarısız
/// ekranlarındaki "Ana Menü" butonları bunu kullanır.
/// </summary>
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class LoadMenuButton : MonoBehaviour
{
    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(SceneFlow.LoadMenu);
    }
}
