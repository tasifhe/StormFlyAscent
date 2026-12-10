using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using TMPro;
using DG.Tweening;
using System.Collections;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// Manages the "Tap to Start" splash screen that appears when the game loads
/// </summary>
public class SplashScreenManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject splashPanel;
    [SerializeField] private TextMeshProUGUI tapToStartText;
    [SerializeField] private Image fadeImage;
    
    [Header("Animation Settings")]
    [SerializeField] private float textPulseSpeed = 1.5f;
    [SerializeField] private float textMinAlpha = 0.3f;
    [SerializeField] private float textMaxAlpha = 1f;
    [SerializeField] private float fadeOutDuration = 0.5f;
    
    [Header("Events")]
    [SerializeField] private UnityEngine.Events.UnityEvent onTapDetected;

    [Header("Debug")]
    [SerializeField] private bool enableDebugLogs = false;

    [Header("Shared-Element Morph")]
    [SerializeField] private RectTransform sharedLogoHeader;
    [SerializeField] private Vector2 splashLogoPos = new Vector2(0f, 120f);
    [SerializeField] private float splashLogoScale = 1.12f;
    [SerializeField] private Vector2 menuLogoPos = new Vector2(0f, 520f);
    [SerializeField] private float menuLogoScale = 0.86f;
    [SerializeField] private float morphDuration = 0.55f;
    [SerializeField] private MenuBackgroundAnimator backgroundAnimator;
    [SerializeField] private CanvasGroup tapPromptCanvasGroup;
    
    private bool hasStarted = false;
    private bool isTransitioning = false;
    private Tween idleBobTween;

    public static bool HasShownSplashThisSession { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        HasShownSplashThisSession = false;
    }
    
    private void Start()
    {
        // Enable Enhanced Touch Support for New Input System
        EnhancedTouchSupport.Enable();
        TouchSimulation.Enable(); // For testing in editor

        if (HasShownSplashThisSession)
        {
            hasStarted = true;
            if (splashPanel != null)
                splashPanel.SetActive(false);

            if (sharedLogoHeader != null)
            {
                sharedLogoHeader.anchoredPosition = menuLogoPos;
                sharedLogoHeader.localScale = Vector3.one * menuLogoScale;
            }

            if (fadeImage != null)
            {
                Color c = fadeImage.color;
                c.a = 0f;
                fadeImage.color = c;
                fadeImage.raycastTarget = false;
                fadeImage.gameObject.SetActive(false);
            }
            return;
        }
        
        if (splashPanel != null)
            splashPanel.SetActive(true);

        if (tapPromptCanvasGroup != null)
            tapPromptCanvasGroup.alpha = 1f;

        if (sharedLogoHeader != null)
        {
            sharedLogoHeader.anchoredPosition = splashLogoPos;
            sharedLogoHeader.localScale = Vector3.one * splashLogoScale;
            idleBobTween = sharedLogoHeader.DOAnchorPosY(splashLogoPos.y + 14f, 1.8f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetLink(gameObject);

            if (fadeImage != null)
            {
                Color c = fadeImage.color;
                c.a = 0f;
                fadeImage.color = c;
                fadeImage.raycastTarget = false;
                fadeImage.gameObject.SetActive(false);
            }
        }
        else if (fadeImage != null)
        {
            Color c = fadeImage.color;
            c.a = 0f;
            fadeImage.color = c;
        }
        
        StartCoroutine(PulseTextAnimation());
    }

    private void OnDestroy()
    {
        idleBobTween?.Kill();
        if (sharedLogoHeader != null) DOTween.Kill(sharedLogoHeader);
        if (tapPromptCanvasGroup != null) DOTween.Kill(tapPromptCanvasGroup);
    }
    
    private void Update()
    {
        if (hasStarted || isTransitioning)
            return;
        
        // Detect tap/click input - MULTIPLE METHODS for compatibility
        bool inputDetected = false;
        
        // METHOD 1: Enhanced Touch (mobile) - New Input System
        if (Touch.activeTouches.Count > 0)
        {
            Touch touch = Touch.activeTouches[0];
            if (enableDebugLogs)
                Debug.Log($"[SplashScreen] EnhancedTouch detected! Phase: {touch.phase}");
            
            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                if (enableDebugLogs)
                    Debug.Log("[SplashScreen] EnhancedTouch BEGAN - triggering!");
                inputDetected = true;
            }
        }
        
        // METHOD 2: Direct Touchscreen (fallback for Android)
        if (!inputDetected && Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                var touchControl = touches[i];
                if (touchControl.press.wasPressedThisFrame)
                {
                    if (enableDebugLogs)
                        Debug.Log("[SplashScreen] Touchscreen.current touch detected - triggering!");
                    inputDetected = true;
                    break;
                }
            }
        }
        
#if ENABLE_LEGACY_INPUT_MANAGER
        // METHOD 3: Old Input System (Unity Remote compatibility)
        if (!inputDetected && Input.touchCount > 0)
        {
            UnityEngine.Touch oldTouch = Input.GetTouch(0);
            if (enableDebugLogs)
                Debug.Log($"[SplashScreen] Old Input.GetTouch detected! Phase: {oldTouch.phase}");
            
            if (oldTouch.phase == UnityEngine.TouchPhase.Began)
            {
                if (enableDebugLogs)
                    Debug.Log("[SplashScreen] Old Input Touch BEGAN - triggering!");
                inputDetected = true;
            }
        }
#endif
        
        // Mouse input (testing) - New Input System
        if (!inputDetected && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (enableDebugLogs)
                Debug.Log("[SplashScreen] Mouse click detected - triggering!");
            inputDetected = true;
        }
        
        // Keyboard input (testing) - New Input System
        if (!inputDetected && Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
        {
            if (enableDebugLogs)
                Debug.Log("[SplashScreen] Keyboard press detected - triggering!");
            inputDetected = true;
        }
        
        // Gamepad input - New Input System
        if (!inputDetected && Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame)
        {
            if (enableDebugLogs)
                Debug.Log("[SplashScreen] Gamepad button detected - triggering!");
            inputDetected = true;
        }
        
        if (inputDetected)
        {
            if (enableDebugLogs)
                Debug.Log("[SplashScreen] Input detected! Calling OnTapDetected()");
            OnTapDetected();
        }
    }
    
    private IEnumerator PulseTextAnimation()
    {
        if (tapToStartText == null)
            yield break;
            
        while (!hasStarted)
        {
            // Pulse alpha using sine wave
            float alpha = Mathf.Lerp(textMinAlpha, textMaxAlpha, 
                (Mathf.Sin(Time.unscaledTime * textPulseSpeed) + 1f) * 0.5f);
            
            Color c = tapToStartText.color;
            c.a = alpha;
            tapToStartText.color = c;
            
            yield return null;
        }
    }
    
    private void OnTapDetected()
    {
        if (hasStarted)
            return;
            
        hasStarted = true;
        HasShownSplashThisSession = true;
        isTransitioning = true;
        
        if (enableDebugLogs)
            Debug.Log("Tap detected! Transitioning to main menu...");
        
        // Invoke event
        onTapDetected?.Invoke();
        
        // Start transition
        StartCoroutine(TransitionToMainMenu());
    }
    
    private IEnumerator TransitionToMainMenu()
    {
        if (sharedLogoHeader != null)
        {
            idleBobTween?.Kill();

            if (UIAudioManager.Instance != null)
                UIAudioManager.Instance.PlayButtonClick();

            // Fade/punch out the tap prompt smoothly without flashing black
            if (tapPromptCanvasGroup != null)
            {
                tapPromptCanvasGroup.DOKill();
                tapPromptCanvasGroup.transform.DOScale(1.08f, 0.2f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
                tapPromptCanvasGroup.DOFade(0f, 0.2f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
            }
            else if (tapToStartText != null)
            {
                tapToStartText.DOFade(0f, 0.2f).SetUpdate(true).SetLink(gameObject);
            }

            // Glide shared logo header up to the Main Menu header position
            sharedLogoHeader.DOAnchorPos(menuLogoPos, morphDuration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            sharedLogoHeader.DOScale(menuLogoScale, morphDuration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);

            if (backgroundAnimator != null)
                backgroundAnimator.ZoomToMenu();

            yield return new WaitForSecondsRealtime(0.18f);

            if (splashPanel != null)
                splashPanel.SetActive(false);

            MainMenuManager mainMenu = FindFirstObjectByType<MainMenuManager>();
            if (mainMenu != null)
            {
                mainMenu.ShowMainMenu();
            }

            isTransitioning = false;
            yield break;
        }

        // Legacy fallback when no sharedLogoHeader is wired
        // Stop text animation
        if (tapToStartText != null)
        {
            Color c = tapToStartText.color;
            c.a = 0f;
            tapToStartText.color = c;
        }
        
        // Fade out
        if (fadeImage != null)
        {
            float elapsed = 0f;
            Color startColor = fadeImage.color;
            Color targetColor = new Color(0, 0, 0, 1f);
            
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeImage.color = Color.Lerp(startColor, targetColor, elapsed / fadeOutDuration);
                yield return null;
            }
        }
        
        // Hide splash panel
        if (splashPanel != null)
            splashPanel.SetActive(false);
        
        // Notify main menu manager to show
        MainMenuManager legacyMainMenu = FindFirstObjectByType<MainMenuManager>();
        if (legacyMainMenu != null)
        {
            legacyMainMenu.ShowMainMenu();
        }
        
        // Fade back in
        if (fadeImage != null)
        {
            float elapsed = 0f;
            Color startColor = fadeImage.color;
            Color targetColor = new Color(0, 0, 0, 0f);
            
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeImage.color = Color.Lerp(startColor, targetColor, elapsed / fadeOutDuration);
                yield return null;
            }
        }
        
        isTransitioning = false;
    }
    
    // Public method to skip splash (for testing)
    public void SkipToMainMenu()
    {
        if (!hasStarted)
            OnTapDetected();
    }
}
