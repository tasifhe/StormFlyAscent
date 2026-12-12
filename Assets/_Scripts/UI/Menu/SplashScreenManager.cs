using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using DG.Tweening;
using System.Collections;

/// <summary>
/// Title screen. A tap anywhere (touch, mouse, pen, key or gamepad) plays the title-to-menu
/// transition: the prompt pops away, the logo glides up into the menu header while the backdrop
/// eases in, then the main menu builds itself underneath it.
/// </summary>
public class SplashScreenManager : MonoBehaviour
{
    [Tooltip("Main menu shown when the title finishes. Wired in the scene.")]
    [SerializeField] private MainMenuManager mainMenuManager;

    [Header("UI References")]
    [SerializeField] private GameObject splashPanel;
    [SerializeField] private TextMeshProUGUI tapToStartText;
    [SerializeField] private Image fadeImage;

    [Header("Prompt")]
    [SerializeField] private string promptText = "TAP ANYWHERE TO START";
    [SerializeField] private float textPulseSpeed = 2.2f;
    [SerializeField] private float textMinAlpha = 0.35f;
    [SerializeField] private float textMaxAlpha = 1f;
    [Tooltip("Ignore taps for this long after the title appears, so a tap that skipped the previous screen does not skip this one too.")]
    [SerializeField] private float inputDelay = 0.35f;

    [Header("Events")]
    [SerializeField] private UnityEngine.Events.UnityEvent onTapDetected;

    [Header("Shared-Element Morph")]
    [SerializeField] private RectTransform sharedLogoHeader;
    [SerializeField] private Vector2 splashLogoPos = new Vector2(0f, 120f);
    [SerializeField] private float splashLogoScale = 1.12f;
    [SerializeField] private Vector2 menuLogoPos = new Vector2(0f, 520f);
    [SerializeField] private float menuLogoScale = 0.86f;
    [SerializeField] private float morphDuration = 0.6f;
    [Tooltip("How far into the logo glide the menu starts building (0..1).")]
    [SerializeField, Range(0f, 1f)] private float menuRevealAt = 0.45f;
    [SerializeField] private MenuBackgroundAnimator backgroundAnimator;
    [SerializeField] private CanvasGroup tapPromptCanvasGroup;

    private bool hasStarted;
    private float readyAt;
    private Tween idleBobTween;
    private Tween promptPulseTween;

    public static bool HasShownSplashThisSession { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionState()
    {
        HasShownSplashThisSession = false;
    }

    private void Start()
    {
        HideFadeImage();

        if (HasShownSplashThisSession)
        {
            // Returning from a run: go straight to the menu layout.
            hasStarted = true;
            if (splashPanel != null)
                splashPanel.SetActive(false);
            if (sharedLogoHeader != null)
            {
                sharedLogoHeader.anchoredPosition = menuLogoPos;
                sharedLogoHeader.localScale = Vector3.one * menuLogoScale;
            }
            return;
        }

        readyAt = Time.unscaledTime + inputDelay;

        if (splashPanel != null)
            splashPanel.SetActive(true);

        if (tapToStartText != null && !string.IsNullOrEmpty(promptText))
            tapToStartText.text = promptText;

        if (tapPromptCanvasGroup != null)
        {
            // Prompt fades in after the logo settles, then breathes.
            tapPromptCanvasGroup.alpha = 0f;
            tapPromptCanvasGroup.DOFade(1f, 0.45f).SetDelay(0.25f).SetUpdate(true).SetLink(gameObject);
        }

        if (tapToStartText != null)
        {
            Color c = tapToStartText.color;
            c.a = textMaxAlpha;
            tapToStartText.color = c;
            promptPulseTween = tapToStartText.DOFade(textMinAlpha, 1f / Mathf.Max(0.1f, textPulseSpeed))
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        if (sharedLogoHeader != null)
        {
            sharedLogoHeader.anchoredPosition = splashLogoPos;
            sharedLogoHeader.localScale = Vector3.one * splashLogoScale;
            idleBobTween = sharedLogoHeader.DOAnchorPosY(splashLogoPos.y + 14f, 1.8f)
                .SetLoops(-1, LoopType.Yoyo)
                .SetEase(Ease.InOutSine)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
    }

    private void OnDestroy()
    {
        idleBobTween?.Kill();
        promptPulseTween?.Kill();
        if (sharedLogoHeader != null) DOTween.Kill(sharedLogoHeader);
        if (tapPromptCanvasGroup != null)
        {
            DOTween.Kill(tapPromptCanvasGroup);
            DOTween.Kill(tapPromptCanvasGroup.transform);
        }
    }

    private void Update()
    {
        if (hasStarted || Time.unscaledTime < readyAt)
            return;

        if (WasAnyPressThisFrame())
            OnTapDetected();
    }

    /// <summary>
    /// True when any finger, mouse button, pen, key or gamepad face button went down this frame.
    /// Polled directly, so the whole screen counts and no UI element can swallow the tap.
    /// </summary>
    private static bool WasAnyPressThisFrame()
    {
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null)
        {
            var touches = touchscreen.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                if (touches[i].press.wasPressedThisFrame)
                    return true;
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
            return true;

        Pen pen = Pen.current;
        if (pen != null && pen.tip.wasPressedThisFrame)
            return true;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
            return true;

        Gamepad gamepad = Gamepad.current;
        return gamepad != null && (gamepad.buttonSouth.wasPressedThisFrame || gamepad.startButton.wasPressedThisFrame);
    }

    private void OnTapDetected()
    {
        if (hasStarted)
            return;

        hasStarted = true;
        HasShownSplashThisSession = true;
        onTapDetected?.Invoke();
        StartCoroutine(TransitionToMainMenu());
    }

    private IEnumerator TransitionToMainMenu()
    {
        idleBobTween?.Kill();
        promptPulseTween?.Kill();

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Haptics.Light();

        // 1. Prompt acknowledges the tap with a quick pop, then vanishes.
        if (tapPromptCanvasGroup != null)
        {
            Transform pill = tapPromptCanvasGroup.transform;
            DOTween.Kill(tapPromptCanvasGroup);
            DOTween.Kill(pill);
            DOTween.Sequence()
                .Append(pill.DOScale(1.1f, 0.12f).SetEase(Ease.OutQuad))
                .Join(tapPromptCanvasGroup.DOFade(0f, 0.22f).SetEase(Ease.InQuad))
                .Append(pill.DOScale(0.9f, 0.1f))
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        // 2. Logo glides into the menu header while the backdrop eases in.
        if (sharedLogoHeader != null)
        {
            sharedLogoHeader.DOAnchorPos(menuLogoPos, morphDuration).SetEase(Ease.InOutCubic).SetUpdate(true).SetLink(gameObject);
            sharedLogoHeader.DOScale(menuLogoScale, morphDuration).SetEase(Ease.InOutCubic).SetUpdate(true).SetLink(gameObject);
        }

        if (backgroundAnimator != null)
            backgroundAnimator.ZoomToMenu();

        // 3. Menu builds in underneath once the logo is under way.
        yield return new WaitForSecondsRealtime(morphDuration * menuRevealAt);

        if (mainMenuManager != null)
            mainMenuManager.ShowMainMenuFromTitle();

        yield return new WaitForSecondsRealtime(0.25f);

        if (splashPanel != null)
            splashPanel.SetActive(false);
    }

    private void HideFadeImage()
    {
        if (fadeImage == null)
            return;
        Color c = fadeImage.color;
        c.a = 0f;
        fadeImage.color = c;
        fadeImage.raycastTarget = false;
        fadeImage.gameObject.SetActive(false);
    }

    /// <summary>Skips the title (tests and tools).</summary>
    public void SkipToMainMenu()
    {
        if (!hasStarted)
            OnTapDetected();
    }
}
