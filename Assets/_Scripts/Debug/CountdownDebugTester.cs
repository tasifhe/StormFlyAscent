using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// DEBUG SCRIPT - Add this to test countdown manually
/// Attach to any GameObject and press Space in Play mode
/// </summary>
public class CountdownDebugTester : MonoBehaviour
{
    private void Update()
    {
        bool spacePressed = false;
#if ENABLE_INPUT_SYSTEM
        spacePressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        spacePressed = Input.GetKeyDown(KeyCode.Space);
#endif

        // Press Space to trigger countdown
        if (spacePressed)
        {
            Debug.Log("[DEBUG] Space pressed - searching for CountdownController...");

            CountdownController countdown = FindFirstObjectByType<CountdownController>();

            if (countdown != null)
            {
                Debug.Log("[DEBUG] ✓ CountdownController found! Starting countdown...");
                countdown.StartCountdown();
            }
            else
            {
                Debug.LogError("[DEBUG] ✗ CountdownController NOT FOUND in scene!");
            }
        }
    }
}
