using UnityEngine;

/// <summary>
/// GameInput'tan (merkezi giriş sınıfı) sürüş girişlerini okuyup CarController'a iletir.
/// Tuş atamaları GameInput.Keys içindedir; burada tuş yolu yazılmaz.
/// (R = yeniden başlat ve C = kamera olayları GameInput.RestartPressed / CameraTogglePressed ile
/// LevelManager ve kamera script'lerinde ele alınacak.)
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CarController))]
public class CarInput : MonoBehaviour
{
    [Tooltip("Kapalıyken araç sıfır girişle (boşta) kalır. Seviye bitince / duraklatınca kapatılır.")]
    [SerializeField] private bool inputEnabled = true;

    private CarController car;
    private bool acquired;

    public bool InputEnabled
    {
        get => inputEnabled;
        set
        {
            inputEnabled = value;
            if (!inputEnabled && car != null) car.SetInput(0f, 0f, false);
        }
    }

    private void Awake()
    {
        car = GetComponent<CarController>();
    }

    private void OnEnable()
    {
        if (acquired) return;
        GameInput.Acquire();
        acquired = true;
    }

    private void OnDisable()
    {
        if (acquired)
        {
            GameInput.Release();
            acquired = false;
        }
        if (car != null) car.SetInput(0f, 0f, false);
    }

    private void Update()
    {
        if (!inputEnabled) return;
        Vector2 m = GameInput.Move;
        car.SetInput(m.y, m.x, GameInput.Handbrake);
    }
}
