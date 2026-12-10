using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CoreMovementController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DynamicJoystick joystick;
    [SerializeField] private Transform playerTransform;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Position Limits")]
    [SerializeField] private float minX = -10f;
    [SerializeField] private float maxX = 10f;
    [SerializeField] private float minY = 0f;
    [SerializeField] private float maxY = 10f;

    [Header("Rotation Settings")]
    [SerializeField] private float pitchAngle = 30f;
    [SerializeField] private float rollAngle = 30f;
    [SerializeField] private float rotationSpeed = 5f;

    [Header("Gyro Settings")]
    [SerializeField] private float gyroSensitivity = 2.0f;

    public float HorizontalInput { get; private set; }
    public float VerticalInput { get; private set; }

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        if (Accelerometer.current != null && !Accelerometer.current.enabled)
        {
            InputSystem.EnableDevice(Accelerometer.current);
        }
#endif
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f || playerTransform == null) return;

        // 1. Get Joystick Input
        float joyX = joystick != null ? joystick.Horizontal : 0f;
        float joyY = joystick != null ? joystick.Vertical : 0f;

#if ENABLE_INPUT_SYSTEM
        // Keyboard fallback for Editor/PC testing when joystick is idle
        if (joyX * joyX + joyY * joyY < 0.0001f)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) joyX -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) joyX += 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) joyY += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) joyY -= 1f;
            }
        }
#endif

        // 2. Get Gyro/Tilt Input (if enabled)
        float gyroX = 0f;
        float gyroY = 0f;

        if (SettingsManager.IsGyroControlEnabled())
        {
            // Use acceleration for tilt control
            // Landscape mode: X axis tilt is acceleration.x
            // DISABLED Vertical Gyro (Y) as it causes "drift down" issues due to gravity/holding angle
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null)
            {
                gyroX = Accelerometer.current.acceleration.ReadValue().x * gyroSensitivity;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            gyroX = Input.acceleration.x * gyroSensitivity;
#endif
            gyroY = 0f;
        }

        // 3. Combine Inputs with user sensitivity and Y-inversion preferences
        float sensitivity = SettingsManager.GetSensitivity();
        float invertSign = SettingsManager.IsYAxisInverted() ? -1f : 1f;

        HorizontalInput = Mathf.Clamp((joyX + gyroX) * sensitivity, -1f, 1f);
        VerticalInput = Mathf.Clamp((joyY + gyroY) * sensitivity * invertSign, -1f, 1f);

        // 4. Apply Movement
        float moveX = HorizontalInput * moveSpeed * Time.deltaTime;
        float moveY = VerticalInput * moveSpeed * Time.deltaTime;

        Vector3 newPosition = playerTransform.localPosition;
        newPosition.x = Mathf.Clamp(newPosition.x + moveX, minX, maxX);
        newPosition.y = Mathf.Clamp(newPosition.y + moveY, minY, maxY);

        playerTransform.localPosition = newPosition;

        // 5. Apply Frame-Rate-Independent Rotation
        float targetPitch = -VerticalInput * pitchAngle;
        float targetRoll = -HorizontalInput * rollAngle;

        Quaternion targetRotation = Quaternion.Euler(targetPitch, 0f, targetRoll);
        float rotT = 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime);
        playerTransform.localRotation = Quaternion.Lerp(playerTransform.localRotation, targetRotation, rotT);
    }
}
