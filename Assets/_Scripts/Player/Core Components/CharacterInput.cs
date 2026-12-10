using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// CharacterInput - Optimized input handler for joystick and keyboard
/// MOBILE OPTIMIZED: Reduced allocations, cached references
/// </summary>
[RequireComponent(typeof(Character))]
public class CharacterInput : MonoBehaviour
{
    [Header("Input References")]
    public DynamicJoystick joystick;
    
    [Header("Mobile Optimization")]
    [Tooltip("Smooth input on mobile for better feel")]
    [SerializeField] private bool smoothInput = true;
    [SerializeField] private float inputSmoothTime = 0.1f;

    // Current input values
    private Vector2 currentInput;
    private Vector2 targetInput;
    private Vector2 inputVelocity;
    
    // Cached references
    private Keyboard keyboard;
    private bool hasKeyboard;
    
    // Reusable vectors to reduce allocations
    private static readonly Vector2 zero = Vector2.zero;

    private void Awake()
    {
        // Auto-find joystick if not assigned
        if (joystick == null)
        {
            joystick = FindFirstObjectByType<DynamicJoystick>();
        }
        
        // Cache keyboard reference
        keyboard = Keyboard.current;
        hasKeyboard = keyboard != null;
    }

    private void Update()
    {
        ReadInput();
    }

    private void ReadInput()
    {
        targetInput = zero;

        // 1. Joystick input (priority for mobile)
        if (joystick != null)
        {
            float h = joystick.Horizontal;
            float v = joystick.Vertical;
            
            // Check magnitude before creating vector (micro-optimization)
            if (h * h + v * v > 0.0001f)
            {
                targetInput.x = h;
                targetInput.y = v;
            }
        }

        // 2. Keyboard input fallback (WASD/Arrows)
        if (targetInput.sqrMagnitude <= 0.0001f)
        {
            if (keyboard == null)
            {
                keyboard = Keyboard.current;
                hasKeyboard = keyboard != null;
            }

            if (hasKeyboard && keyboard != null)
            {
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
                    targetInput.y += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
                    targetInput.y -= 1f;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed)
                    targetInput.x -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed)
                    targetInput.x += 1f;

                if (targetInput.sqrMagnitude > 1f)
                {
                    targetInput.Normalize();
                }
            }
        }

        if (smoothInput)
        {
            currentInput = Vector2.SmoothDamp(currentInput, targetInput, ref inputVelocity, inputSmoothTime);
        }
        else
        {
            currentInput = targetInput;
        }
    }

    public Vector2 GetInput()
    {
        return currentInput;
    }

    public float GetHorizontal()
    {
        return currentInput.x;
    }

    public float GetVertical()
    {
        return currentInput.y;
    }
}
