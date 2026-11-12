using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Oyunun TÜM klavye girişlerinin tek merkezi (New Input System).
/// Tuş atamalarını değiştirmek için yalnızca aşağıdaki <see cref="Keys"/> sınıfını düzenlemek yeterlidir.
///
/// Kullanım:
///  - Sürekli girişler: GameInput.Move (x = direksiyon, y = gaz/fren/geri), GameInput.Handbrake
///  - Tek seferlik olaylar: GameInput.RestartPressed (R), GameInput.CameraTogglePressed (C)
///  - Bir script girişlere ihtiyaç duyduğunda OnEnable'da GameInput.Acquire(), OnDisable'da GameInput.Release() çağırır.
///    Kullanan en az bir script varsa girişler açık, hiçbiri kalmayınca kapalı olur (sayaçlı).
/// </summary>
public static class GameInput
{
    /// <summary>Tüm tuş atamaları burada. Başka hiçbir yerde tuş yolu yazılmaz.</summary>
    public static class Keys
    {
        // Sürüş (WASD)
        public const string Forward = "<Keyboard>/w";
        public const string Backward = "<Keyboard>/s";
        public const string Left = "<Keyboard>/a";
        public const string Right = "<Keyboard>/d";

        // Sürüş (ok tuşları)
        public const string ForwardAlt = "<Keyboard>/upArrow";
        public const string BackwardAlt = "<Keyboard>/downArrow";
        public const string LeftAlt = "<Keyboard>/leftArrow";
        public const string RightAlt = "<Keyboard>/rightArrow";

        // Diğer
        public const string Handbrake = "<Keyboard>/space";
        public const string Restart = "<Keyboard>/r";
        public const string CameraToggle = "<Keyboard>/c";
    }

    /// <summary>R tuşuna basıldığında (seviyeyi yeniden başlat).</summary>
    public static event Action RestartPressed;

    /// <summary>C tuşuna basıldığında (kamera değiştir).</summary>
    public static event Action CameraTogglePressed;

    private static InputAction move;
    private static InputAction handbrake;
    private static InputAction forwardHeld;
    private static InputAction backwardHeld;
    private static InputAction restart;
    private static InputAction cameraToggle;
    private static int users;

    // ---- Dokunmatik (mobil) girişler: MobileControls her kare yazar; klavye girişine eklenir.
    /// <summary>Dokunmatik direksiyon: -1 sol, +1 sağ.</summary>
    public static float TouchSteer;
    /// <summary>Dokunmatik gaz/fren: +1 gaz, -1 fren/geri.</summary>
    public static float TouchThrottle;
    /// <summary>Dokunmatik el freni.</summary>
    public static bool TouchHandbrake;
    /// <summary>Araç şu an sürülebilir mi? (CarInput yazar; dokunmatik kontroller buna göre görünür.)</summary>
    public static bool DrivingActive;
    /// <summary>Kamera değiştirme olayını tetikler (C tuşunun dokunmatik karşılığı).</summary>
    public static void RaiseCameraToggle() => CameraTogglePressed?.Invoke();

    /// <summary>Geri tuşuna basıldı mı? (Klavye Escape, Gamepad B / Android geri tuşu). Menülerde alt ekranları kapatmak için kullanılır.</summary>
    public static bool BackPressed
    {
        get
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) return true;
            var gp = Gamepad.current;
            if (gp != null && gp.buttonEast.wasPressedThisFrame) return true;
            return false;
        }
    }

    /// <summary>x: direksiyon (-1 sol, +1 sağ), y: gaz/fren/geri (+1 ileri, -1 fren/geri).</summary>
    public static Vector2 Move
    {
        get
        {
            EnsureCreated();
            Vector2 k = move.ReadValue<Vector2>();
            return new Vector2(Mathf.Clamp(k.x + TouchSteer, -1f, 1f), Mathf.Clamp(k.y + TouchThrottle, -1f, 1f));
        }
    }

    /// <summary>İleri (W / ↑) ve geri (S / ↓) tuşlarına AYNI ANDA basılı mı? (Ara gaz sesi için; Move bu durumda y = 0 verir.)</summary>
    public static bool ForwardAndBackwardHeld
    {
        get { EnsureCreated(); return forwardHeld.IsPressed() && backwardHeld.IsPressed(); }
    }

    /// <summary>Space basılı mı (el freni).</summary>
    public static bool Handbrake
    {
        get { EnsureCreated(); return TouchHandbrake || handbrake.IsPressed(); }
    }

    /// <summary>Girişleri kullanmaya başla. Her Acquire için bir Release çağrılmalıdır.</summary>
    public static void Acquire()
    {
        EnsureCreated();
        users++;
        if (users == 1) SetEnabled(true);
    }

    /// <summary>Girişleri kullanmayı bırak. Son kullanıcı bırakınca girişler kapanır.</summary>
    public static void Release()
    {
        if (users <= 0) return;
        users--;
        if (users == 0) SetEnabled(false);
    }

    private static void EnsureCreated()
    {
        if (move != null) return;

        // mode=1 (Digital): çapraz girişte normalize ETME. W+D = (1, 1): dönerken gaz düşmesin.
        move = new InputAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector(mode=1)")
            .With("Up", Keys.Forward)
            .With("Down", Keys.Backward)
            .With("Left", Keys.Left)
            .With("Right", Keys.Right);
        move.AddCompositeBinding("2DVector(mode=1)")
            .With("Up", Keys.ForwardAlt)
            .With("Down", Keys.BackwardAlt)
            .With("Left", Keys.LeftAlt)
            .With("Right", Keys.RightAlt);

        handbrake = new InputAction("Handbrake", InputActionType.Button, Keys.Handbrake);

        forwardHeld = new InputAction("ForwardHeld", InputActionType.Button);
        forwardHeld.AddBinding(Keys.Forward);
        forwardHeld.AddBinding(Keys.ForwardAlt);

        backwardHeld = new InputAction("BackwardHeld", InputActionType.Button);
        backwardHeld.AddBinding(Keys.Backward);
        backwardHeld.AddBinding(Keys.BackwardAlt);

        restart = new InputAction("Restart", InputActionType.Button, Keys.Restart);
        restart.performed += OnRestart;

        cameraToggle = new InputAction("CameraToggle", InputActionType.Button, Keys.CameraToggle);
        cameraToggle.performed += OnCameraToggle;
    }

    private static void OnRestart(InputAction.CallbackContext ctx) => RestartPressed?.Invoke();
    private static void OnCameraToggle(InputAction.CallbackContext ctx) => CameraTogglePressed?.Invoke();

    private static void SetEnabled(bool enabled)
    {
        if (move == null) return;
        if (enabled)
        {
            move.Enable();
            handbrake.Enable();
            forwardHeld.Enable();
            backwardHeld.Enable();
            restart.Enable();
            cameraToggle.Enable();
        }
        else
        {
            move.Disable();
            handbrake.Disable();
            forwardHeld.Disable();
            backwardHeld.Disable();
            restart.Disable();
            cameraToggle.Disable();
        }
    }

    // Editörde "Domain Reload" kapalıyken static durum oyun başlarken temizlenir.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        move?.Dispose();
        handbrake?.Dispose();
        forwardHeld?.Dispose();
        backwardHeld?.Dispose();
        restart?.Dispose();
        cameraToggle?.Dispose();
        move = handbrake = restart = cameraToggle = forwardHeld = backwardHeld = null;
        users = 0;
        RestartPressed = null;
        CameraTogglePressed = null;
        TouchSteer = TouchThrottle = 0f;
        TouchHandbrake = false;
        DrivingActive = false;
    }
}
