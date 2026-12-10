using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Simple debugger to visualize Gyro/Accelerometer values on screen
/// Add this to any GameObject in the scene to see the values in the build
/// </summary>
public class GyroDebugger : MonoBehaviour
{
    private GUIStyle style;

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        if (Accelerometer.current != null && !Accelerometer.current.enabled)
        {
            InputSystem.EnableDevice(Accelerometer.current);
        }
#endif
    }

    private void Start()
    {
        style = new GUIStyle();
        style.fontSize = 40;
        style.normal.textColor = Color.red;
    }

    private void OnGUI()
    {
        Vector3 accel = Vector3.zero;
#if ENABLE_INPUT_SYSTEM
        if (Accelerometer.current != null)
        {
            accel = Accelerometer.current.acceleration.ReadValue();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        accel = Input.acceleration;
#endif

        float accelX = accel.x;
        float accelY = accel.y;
        float accelZ = accel.z;

        bool isEnabled = SettingsManager.IsGyroControlEnabled();

        GUILayout.BeginArea(new Rect(50, 50, Screen.width, Screen.height));

        GUILayout.Label($"Gyro Enabled: {isEnabled}", style);
        GUILayout.Label($"Accel X: {accelX:F3}", style);
        GUILayout.Label($"Accel Y: {accelY:F3}", style);
        GUILayout.Label($"Accel Z: {accelZ:F3}", style);

        GUILayout.EndArea();
    }
}
