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

    [Header("Direksiyon hissi (klavye + dokunmatik ortak)")]
    [SerializeField] private SteeringFilter steering = new SteeringFilter();

    private CarController car;
    private bool acquired;

    public bool InputEnabled
    {
        get => inputEnabled;
        set
        {
            inputEnabled = value;
            GameInput.DrivingActive = value;
            if (!inputEnabled)
            {
                steering.Reset();
                if (car != null) car.SetInput(0f, 0f, false);
            }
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
        GameInput.DrivingActive = false;
        steering.Reset();
        if (car != null) car.SetInput(0f, 0f, false);
    }

    private void Update()
    {
        // Dokunmatik kontroller yalnızca araç sürülebilirken görünür.
        GameInput.DrivingActive = inputEnabled;
        if (!inputEnabled) { steering.Reset(); return; }
        Vector2 m = GameInput.Move;
        float steer = steering.Step(m.x, car.SpeedKmh, Time.deltaTime);
        car.SetInput(m.y, steer, GameInput.Handbrake, true);
    }
}
