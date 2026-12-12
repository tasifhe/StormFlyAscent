using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Threading.Tasks;
using DG.Tweening;
using TMPro;

/// <summary>
/// Professional async loading screen manager with smooth animations and progress tracking
/// </summary>
public class LoadingScreenManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private CanvasGroup loadingCanvasGroup;
    [SerializeField] private Slider progressBar;
    [SerializeField] private TextMeshProUGUI progressText;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private TextMeshProUGUI tipText;
    [SerializeField] private Image backgroundImage;
    [SerializeField] private RectTransform spinnerTransform;
    [SerializeField] private RectTransform logoTransform;

    [Header("Animation Settings")]
    [SerializeField] private float fadeInDuration = 0.5f;
    [SerializeField] private float fadeOutDuration = 0.5f; // Faster fadeout for smoother transitions
    [SerializeField] private Ease fadeEase = Ease.InOutQuad;
    [SerializeField] private float progressSmoothness = 5f;
    [SerializeField] private float spinnerRotationSpeed = 360f;

    [Header("Progress Bar Settings")]
    [SerializeField] private Gradient progressBarGradient;
    [SerializeField] private Image progressBarFill;
    [SerializeField] private bool animateProgressBarColor = true;

    [Header("Loading Tips")]
    [SerializeField]
    private string[] loadingTips = new string[]
    {
        "Drag or tilt to steer smoothly through the storm rings",
        "Fly cleanly through consecutive rings to build a combo streak",
        "Watch for Golden Bonus Rings for extra score and coin bursts",
        "Keep away from storm edges and ring borders to protect your streak",
        "Collect coins on every ascent to unlock new Storm Birds",
        "Tight turns carry momentum — lead your turns early through narrow gaps"
    };

    [Header("Advanced Settings")]
    [SerializeField] private bool showDetailedProgress = true;
    [SerializeField] private float minimumDisplayTime = 1.0f; // Reduced from 1.5f for faster restarts
    [SerializeField] private float completionHoldTime = 0.2f; // Reduced from 0.3f

    // Private state
    private float currentProgress = 0f;
    private float targetProgress = 0f;
    private bool isLoading = false;
    private Coroutine spinnerCoroutine;
    private Tween progressTween;
    private Tween logoFloatTween;
    private Vector2 logoRestPos;
    private bool logoRestPosCached = false;
    private Canvas loadingCanvas;

    private static LoadingScreenManager instance;

    /// <summary>App-lifetime loading overlay, created with the Main Menu and kept across scene loads.</summary>
    public static LoadingScreenManager Instance => instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private void Awake()
    {
        // Force finding the instance even if disabled
        if (instance == null)
        {
            instance = this;
            transform.SetParent(null); // Detach from parent to ensure DontDestroyOnLoad works cleanly
            DontDestroyOnLoad(gameObject);
            Debug.Log("[LoadingScreenManager] Instance created and set to DontDestroyOnLoad");
        }
        else if (instance != this)
        {
            Debug.Log("[LoadingScreenManager] Duplicate instance found, destroying");
            Destroy(gameObject);
            return;
        }

        InitializeLoadingScreen();
        
        // Ensure the loading screen starts active but invisible
        // This prevents "not found" issues
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            Debug.Log("[LoadingScreenManager] Activated GameObject to ensure it can be found");
        }
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        // Clean up tweens
        DOTween.Kill(this);
        progressTween?.Kill();
        logoFloatTween?.Kill();
    }

    /// <summary>
    /// Initialize loading screen components
    /// </summary>
    private void InitializeLoadingScreen()
    {
        // 1. Ensure Canvas properties for visibility
        // Since we detach from parent, we must ensure we have a Canvas on this object
        loadingCanvas = GetComponent<Canvas>();

        if (loadingCanvas == null)
        {
            // If no canvas exists on this object, add required components to make it a self-sufficient UI root
            Debug.Log("[LoadingScreenManager] Adding missing Canvas components after parent detachment");
            loadingCanvas = gameObject.AddComponent<Canvas>();

            // Add and configure Canvas Scaler if missing
            CanvasScaler scaler = GetComponent<CanvasScaler>();
            if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            // Add Graphic Raycaster if missing
            if (GetComponent<GraphicRaycaster>() == null)
                gameObject.AddComponent<GraphicRaycaster>();
        }

        if (loadingCanvas != null)
        {
            // Forces the loading screen to render on top of EVERYTHING
            loadingCanvas.sortingOrder = 32000;
            loadingCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            loadingCanvas.enabled = false;

            // CRITICAL: Reset RectTransform to fill the screen after detaching or creating Canvas
            // When detaching a UI element, its RectTransform often keeps relative offsets that make it tiny or off-screen
            RectTransform rect = GetComponent<RectTransform>();
            if (rect != null)
            {
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero; // Full stretch
                rect.localScale = Vector3.one;

                // Ensure Z position is 0 just in case
                Vector3 pos = rect.localPosition;
                pos.z = 0;
                rect.localPosition = pos;
            }
        }

        if (loadingCanvasGroup == null)
        {
            loadingCanvasGroup = GetComponent<CanvasGroup>();
            if (loadingCanvasGroup == null)
                loadingCanvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        // Start hidden via Canvas.enabled while keeping GameObject active so Awake/DontDestroyOnLoad stay deterministic
        loadingCanvasGroup.alpha = 0f;
        loadingCanvasGroup.blocksRaycasts = false;

        if (logoTransform != null && !logoRestPosCached)
        {
            logoRestPos = logoTransform.anchoredPosition;
            logoRestPosCached = true;
        }

        // Initialize progress bar
        if (progressBar != null)
        {
            progressBar.value = 0f;
            progressBar.minValue = 0f;
            progressBar.maxValue = 1f;
        }

        if (statusText != null) statusText.gameObject.SetActive(showDetailedProgress);
        if (progressText != null) progressText.gameObject.SetActive(showDetailedProgress);

        // Setup gradient for progress bar (Stormfly palette: Sky Blue -> Electric Cyan -> Golden Amber)
        if (progressBarGradient == null && progressBarFill != null)
        {
            progressBarGradient = new Gradient();
            GradientColorKey[] colorKeys = new GradientColorKey[3];
            colorKeys[0] = new GradientColorKey(new Color(0.176f, 0.710f, 1f), 0f);      // #2DB5FF
            colorKeys[1] = new GradientColorKey(new Color(0.271f, 0.941f, 1f), 0.55f);   // #45F0FF
            colorKeys[2] = new GradientColorKey(new Color(1f, 0.824f, 0.247f), 1f);      // #FFD23F

            GradientAlphaKey[] alphaKeys = new GradientAlphaKey[2];
            alphaKeys[0] = new GradientAlphaKey(1f, 0f);
            alphaKeys[1] = new GradientAlphaKey(1f, 1f);

            progressBarGradient.SetKeys(colorKeys, alphaKeys);
        }
    }

    /// <summary>
    /// Show loading screen with fade-in animation
    /// </summary>
    public async Task ShowAsync()
    {
        Debug.Log("[LoadingScreenManager] ShowAsync called");
        
        isLoading = true;
        
        // Ensure GameObject and Canvas are active/enabled
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
            Debug.Log("[LoadingScreenManager] GameObject activated");
        }
        if (loadingCanvas == null)
            loadingCanvas = GetComponent<Canvas>();
        if (loadingCanvas != null)
            loadingCanvas.enabled = true;

        // Get canvas group reference if needed
        if (loadingCanvasGroup == null)
        {
            loadingCanvasGroup = GetComponent<CanvasGroup>();
            if (loadingCanvasGroup == null)
            {
                Debug.LogError("[LoadingScreenManager] CanvasGroup is missing! Cannot show loading screen.");
                return;
            }
        }

        // Reset progress
        currentProgress = 0f;
        targetProgress = 0f;
        UpdateProgressUI(0f);

        // Show random tip
        ShowRandomTip();

        // Start spinner animation
        if (spinnerTransform != null)
        {
            if (spinnerCoroutine != null)
                StopCoroutine(spinnerCoroutine);
            spinnerCoroutine = StartCoroutine(AnimateSpinner());
        }

        // Gentle vertical breathing on logo (never spinning)
        if (logoTransform != null)
        {
            if (!logoRestPosCached)
            {
                logoRestPos = logoTransform.anchoredPosition;
                logoRestPosCached = true;
            }
            logoFloatTween?.Kill();
            logoTransform.anchoredPosition = logoRestPos;
            logoFloatTween = logoTransform.DOAnchorPosY(logoRestPos.y + 12f, 1.6f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        // Fade in animation
        if (loadingCanvasGroup != null)
        {
            loadingCanvasGroup.blocksRaycasts = true;

            // Kill old tweens
            loadingCanvasGroup.DOKill();

            // Start from transparent and fade to visible
            loadingCanvasGroup.alpha = 0f;
            
            Debug.Log("[LoadingScreenManager] Starting fade-in animation");
            
            await loadingCanvasGroup.DOFade(1f, fadeInDuration)
                .SetEase(fadeEase)
                .SetUpdate(true)
                .SetLink(gameObject)
                .AsyncWaitForCompletion();

            if (this == null || destroyCancellationToken.IsCancellationRequested)
                return;
                
            Debug.Log("[LoadingScreenManager] Fade-in complete, loading screen now visible");
        }
    }

    /// <summary>
    /// Hide loading screen with fade-out animation
    /// </summary>
    public async Task HideAsync()
    {
        if (!isLoading || this == null) return;

        // Hold at 100% for a moment
        if (!await WaitUnscaledAsync(completionHoldTime)) return;

        if (loadingCanvasGroup != null)
        {
            // Fade out
            await loadingCanvasGroup.DOFade(0f, fadeOutDuration)
                .SetEase(fadeEase)
                .SetUpdate(true)
                .SetLink(gameObject)
                .AsyncWaitForCompletion();
        }

        if (this == null || destroyCancellationToken.IsCancellationRequested)
            return;

        // Stop spinner & logo float
        if (spinnerCoroutine != null)
        {
            StopCoroutine(spinnerCoroutine);
            spinnerCoroutine = null;
        }
        logoFloatTween?.Kill();

        if (loadingCanvasGroup != null)
            loadingCanvasGroup.blocksRaycasts = false;
        if (loadingCanvas != null)
            loadingCanvas.enabled = false;
        isLoading = false;
    }

    private async Task<bool> WaitUnscaledAsync(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            if (this == null || destroyCancellationToken.IsCancellationRequested)
                return false;
            elapsed += Time.unscaledDeltaTime;
            await Task.Yield();
        }
        return this != null && !destroyCancellationToken.IsCancellationRequested;
    }

    /// <summary>
    /// Update loading progress (0-1)
    /// </summary>
    public void SetProgress(float progress, string status = null)
    {
        targetProgress = Mathf.Clamp01(progress);

        if (!string.IsNullOrEmpty(status))
        {
            SetStatus(status);
        }

        // Smooth progress animation
        if (progressTween != null && progressTween.IsActive())
        {
            progressTween.Kill();
        }

        float tweenDuration = Mathf.Clamp(1f / Mathf.Max(progressSmoothness, 0.1f), 0.05f, 1f);
        progressTween = DOTween.To(
            () => currentProgress,
            x =>
            {
                currentProgress = x;
                UpdateProgressUI(x);
            },
            targetProgress,
            tweenDuration
        ).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);
    }

    /// <summary>
    /// Set loading status text
    /// </summary>
    public void SetStatus(string status)
    {
        if (statusText != null)
        {
            statusText.gameObject.SetActive(showDetailedProgress);
            statusText.text = status;

            if (showDetailedProgress)
            {
                // Animate text appearance
                statusText.transform.DOKill();
                statusText.transform.localScale = Vector3.one;
                statusText.transform.DOPunchScale(Vector3.one * 0.1f, 0.3f, 5, 0.5f).SetUpdate(true).SetLink(gameObject);
            }
        }
    }

    /// <summary>
    /// Update progress UI elements
    /// </summary>
    private void UpdateProgressUI(float progress)
    {
        // Update progress bar
        if (progressBar != null)
        {
            progressBar.value = progress;
        }

        // Update progress bar color
        if (animateProgressBarColor && progressBarFill != null && progressBarGradient != null)
        {
            progressBarFill.color = progressBarGradient.Evaluate(progress);
        }

        // Update progress text
        if (progressText != null)
        {
            progressText.gameObject.SetActive(showDetailedProgress);
            if (showDetailedProgress)
            {
                int percentage = Mathf.RoundToInt(progress * 100);
                progressText.text = $"{percentage}%";
            }
        }
    }

    /// <summary>
    /// Show random loading tip
    /// </summary>
    private void ShowRandomTip()
    {
        if (tipText != null && loadingTips != null && loadingTips.Length > 0)
        {
            int randomIndex = Random.Range(0, loadingTips.Length);
            tipText.text = loadingTips[randomIndex];

            // Animate tip appearance
            tipText.alpha = 0f;
            tipText.DOFade(1f, 0.5f).SetUpdate(true).SetLink(gameObject);
        }
    }

    /// <summary>
    /// Animate spinner rotation
    /// </summary>
    private IEnumerator AnimateSpinner()
    {
        if (spinnerTransform == null) yield break;

        while (true)
        {
            spinnerTransform.Rotate(0f, 0f, -spinnerRotationSpeed * Time.unscaledDeltaTime);
            yield return null;
        }
    }

    /// <summary>
    /// Complete loading process with smooth finish
    /// </summary>
    public async Task CompleteLoadingAsync()
    {
        // Ensure we reach 100%
        SetProgress(1f, "Ready for Takeoff!");
        if (!await WaitUnscaledAsync(0.25f)) return;

        // Hide the loading screen
        await HideAsync();
    }

    #region Utility Methods

    /// <summary>
    /// Check if currently loading
    /// </summary>
    public bool IsLoading => isLoading;

    /// <summary>
    /// Get current progress value
    /// </summary>
    public float CurrentProgress => currentProgress;

    /// <summary>
    /// Get minimum display duration for the loading screen
    /// </summary>
    public float MinimumDisplayTime => minimumDisplayTime;

    #endregion
}
