using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using System.Collections.Generic;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Main menu manager that controls navigation between menu panels with DOTween animations
/// Uses UIAudioManager for sound, ButtonEffects for button animations, and EventSystemEnsurer for input
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject customizationPanel;
    [Tooltip("The card inside the settings panel. Only the card scales; the dim layer just fades.")]
    [SerializeField] private RectTransform settingsPopup;
    [Tooltip("The card inside the birds panel. Only the card scales; the dim layer just fades.")]
    [SerializeField] private RectTransform customizationPopup;

    [Header("Menu Buttons")]
    [SerializeField] private Button startButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button customizationButton;
    [SerializeField] private Button exitButton;

    [Header("DOTween Animation Settings")]
    [SerializeField] private float panelFadeDuration = 0.4f;
    [SerializeField] private float panelScaleDuration = 0.5f;
    [SerializeField] private Ease panelEaseIn = Ease.OutBack;
    [SerializeField] private Ease panelEaseOut = Ease.InBack;
    [SerializeField] private Vector3 panelStartScale = new Vector3(0.8f, 0.8f, 1f);

    [Header("Settings")]
    [SerializeField] private bool hideOnStart = true;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem menuParticles;
    [SerializeField] private bool enableParticleEffects = true;

    [Header("Overhauled Layout & HUD")]
    [SerializeField] private RectTransform topBar;
    [SerializeField] private RectTransform bottomControls;
    [SerializeField] private RectTransform secondaryButtonsRow;
    [SerializeField] private TextMeshProUGUI highScoreText;
    [SerializeField] private TextMeshProUGUI coinsText;
    [SerializeField] private MenuBackgroundAnimator backgroundAnimator;
    [SerializeField] private Button topSettingsButton;
    [SerializeField] private CanvasGroup sharedLogoCanvasGroup;

    private MenuSceneManager sceneManager;
    private bool isTransitioning = false;
    private Tween startPulseTween;
    private Vector2 topBarRestPos;
    private Vector2 bottomControlsRestPos;
    private bool restPositionsCached = false;
    private readonly Dictionary<RectTransform, Vector2> modalRestPositions = new Dictionary<RectTransform, Vector2>();

    private void Awake()
    {

        // Setup button listeners
        if (startButton != null)
            startButton.onClick.AddListener(OnStartButtonClicked);
        if (settingsButton != null)
            settingsButton.onClick.AddListener(OnSettingsButtonClicked);
        if (topSettingsButton != null)
            topSettingsButton.onClick.AddListener(OnSettingsButtonClicked);
        if (customizationButton != null)
            customizationButton.onClick.AddListener(OnCustomizationButtonClicked);
        if (exitButton != null)
            exitButton.onClick.AddListener(OnExitButtonClicked);

        CacheRestPositions();
    }

    private void CacheRestPositions()
    {
        if (restPositionsCached) return;
        restPositionsCached = true;
        if (topBar != null) topBarRestPos = topBar.anchoredPosition;
        if (bottomControls != null) bottomControlsRestPos = bottomControls.anchoredPosition;
    }

    private void Update()
    {
        if (isTransitioning) return;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if ((settingsPanel != null && settingsPanel.activeSelf) ||
                (customizationPanel != null && customizationPanel.activeSelf))
            {
                ReturnToMainMenu();
            }
        }
#endif
    }

    private void Start()
    {
        // App-lifetime scene loader (persists across scenes). Start runs after every Awake in the
        // scene, so the loader exists by now; the menu registers itself with it.
        sceneManager = MenuSceneManager.Instance;
        if (sceneManager != null)
            sceneManager.RegisterMainMenu(this);

        // Initialize particle effects
        if (menuParticles != null && enableParticleEffects)
        {
            menuParticles.Play();
        }

        if (!hideOnStart || SplashScreenManager.HasShownSplashThisSession)
        {
            ShowMainMenu();
        }
        else
        {
            // Hide all panels initially while Splash is visible
            if (mainMenuPanel != null) mainMenuPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (customizationPanel != null) customizationPanel.SetActive(false);
        }

        // Enable buttons
        SetButtonsInteractable(true);
    }

    private void OnDestroy()
    {
        // Kill all DOTween animations on this object to prevent memory leaks
        startPulseTween?.Kill();
        DOTween.Kill(this);
        KillPanelTweens(mainMenuPanel);
        KillPanelTweens(settingsPanel);
        KillPanelTweens(customizationPanel);
        if (topBar != null) DOTween.Kill(topBar);
        if (bottomControls != null) DOTween.Kill(bottomControls);
        if (secondaryButtonsRow != null) DOTween.Kill(secondaryButtonsRow);
        if (startButton != null) DOTween.Kill(startButton.transform);
        if (exitButton != null) DOTween.Kill(exitButton.transform);
        if (sharedLogoCanvasGroup != null) DOTween.Kill(sharedLogoCanvasGroup);
    }

    private void KillPanelTweens(GameObject panel)
    {
        if (panel == null) return;
        DOTween.Kill(panel.transform);
        CanvasGroup cg = panel.GetComponent<CanvasGroup>();
        if (cg != null) DOTween.Kill(cg);
    }

    #region Public Methods

    /// <summary>
    /// Show the main menu (called after splash screen or returning from modal)
    /// </summary>
    public void ShowMainMenu()
    {
        if (mainMenuPanel != null && mainMenuPanel.activeSelf && !isTransitioning &&
            (settingsPanel == null || !settingsPanel.activeSelf) &&
            (customizationPanel == null || !customizationPanel.activeSelf))
        {
            RefreshPlayerHUD();
            return;
        }

        CacheRestPositions();
        RefreshPlayerHUD();

        ShowPanel(mainMenuPanel, animateScaleAndSlide: false);
        HidePanel(settingsPanel);
        HidePanel(customizationPanel);
        SetSharedLogoVisible(true, 0.25f);

        AnimateMainMenuEntrance();

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelOpen();
    }

    private void RefreshPlayerHUD()
    {
        if (highScoreText != null)
            highScoreText.text = $"BEST {PlayerPrefs.GetInt("HighScore", 0):N0}";

        if (coinsText != null)
            coinsText.text = $"{PlayerPrefs.GetInt("PlayerCoins", 0):N0}";
    }

    /// <summary>
    /// Entrance used when leaving the title screen: the top bar drops in, the button stack rises
    /// from below in a short cascade, and input stays locked until everything has landed.
    /// </summary>
    public void ShowMainMenuFromTitle()
    {
        CacheRestPositions();
        RefreshPlayerHUD();

        ShowPanel(mainMenuPanel, animateScaleAndSlide: false);
        HidePanel(settingsPanel);
        HidePanel(customizationPanel);
        SetSharedLogoVisible(true, 0.2f);

        SetButtonsInteractable(false);
        AnimateMainMenuEntrance(fromTitle: true);
        DOVirtual.DelayedCall(TitleEntranceDuration, () => SetButtonsInteractable(true), ignoreTimeScale: true)
            .SetLink(gameObject);
    }

    private const float TitleEntranceDuration = 0.65f;

    private void AnimateMainMenuEntrance(bool fromTitle = false)
    {
        startPulseTween?.Kill();
        float stagger = fromTitle ? 0.08f : 0f;

        if (topBar != null)
        {
            DOTween.Kill(topBar);
            topBar.anchoredPosition = topBarRestPos + new Vector2(0f, 120f);
            topBar.DOAnchorPos(topBarRestPos, 0.45f).SetDelay(stagger).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        if (bottomControls != null)
        {
            DOTween.Kill(bottomControls);
            if (fromTitle)
            {
                bottomControls.anchoredPosition = bottomControlsRestPos + new Vector2(0f, -260f);
                bottomControls.DOAnchorPos(bottomControlsRestPos, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            }
            else
            {
                bottomControls.anchoredPosition = bottomControlsRestPos;
            }
        }

        if (startButton != null)
        {
            DOTween.Kill(startButton.transform);
            startButton.transform.localScale = Vector3.one * 0.85f;
            startButton.transform.DOScale(Vector3.one, 0.38f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() =>
                {
                    if (startButton != null && mainMenuPanel != null && mainMenuPanel.activeInHierarchy && !isTransitioning)
                    {
                        startPulseTween = startButton.transform.DOScale(1.035f, 1.2f)
                            .SetLoops(-1, LoopType.Yoyo)
                            .SetEase(Ease.InOutSine)
                            .SetUpdate(true)
                            .SetLink(gameObject);
                    }
                });
        }

        if (secondaryButtonsRow != null)
        {
            DOTween.Kill(secondaryButtonsRow);
            secondaryButtonsRow.localScale = Vector3.one * 0.88f;
            secondaryButtonsRow.DOScale(Vector3.one, 0.36f)
                .SetDelay(0.07f + stagger)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        if (exitButton != null)
        {
            DOTween.Kill(exitButton.transform);
            exitButton.transform.localScale = Vector3.one * 0.88f;
            exitButton.transform.DOScale(Vector3.one, 0.32f)
                .SetDelay(0.13f + stagger * 2f)
                .SetEase(Ease.OutBack)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
    }

    /// <summary>
    /// Hide all menu panels
    /// </summary>
    public void HideAllPanels()
    {
        HidePanel(mainMenuPanel);
        HidePanel(settingsPanel);
        HidePanel(customizationPanel);
    }

    #endregion

    #region Button Callbacks

    private void OnStartButtonClicked()
    {
        if (isTransitioning) return;

        isTransitioning = true;
        startPulseTween?.Kill();

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Debug.Log("Start button clicked - Loading game...");

        // Disable buttons to prevent double-click
        SetButtonsInteractable(false);

        // Trigger particle burst
        if (menuParticles != null && enableParticleEffects)
        {
            menuParticles.Emit(20);
        }

        // Launch surge animation
        SetSharedLogoVisible(false, 0.18f);
        if (bottomControls != null)
        {
            bottomControls.DOAnchorPos(bottomControlsRestPos + new Vector2(0f, -180f), 0.22f)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
        if (topBar != null)
        {
            topBar.DOAnchorPos(topBarRestPos + new Vector2(0f, 140f), 0.22f)
                .SetEase(Ease.InQuad)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
        if (backgroundAnimator != null)
        {
            backgroundAnimator.SurgeToGameplay();
        }

        // Use the proper async loading system after brief launch surge
        if (sceneManager != null)
        {
            DOVirtual.DelayedCall(0.2f, () =>
            {
                if (sceneManager != null)
                    sceneManager.LoadGameScene();
            }).SetUpdate(true).SetLink(gameObject);
        }
        else
        {
            Debug.LogError("[MainMenuManager] MenuSceneManager not found! Cannot load game.");
            SetButtonsInteractable(true);
            isTransitioning = false;
        }
    }

    private void OnSettingsButtonClicked()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Debug.Log("Settings button clicked");

        ShowPanel(settingsPanel);
        HidePanel(mainMenuPanel);
        SetSharedLogoVisible(false, 0.18f);

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelOpen();
    }

    private void OnCustomizationButtonClicked()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Debug.Log("Customization button clicked");

        ShowPanel(customizationPanel);
        HidePanel(mainMenuPanel);
        SetSharedLogoVisible(false, 0.18f);

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelOpen();
    }

    private void OnExitButtonClicked()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Debug.Log("Exit button clicked");

        // Show confirmation dialog (you can implement this later)
        ExitGame();
    }

    #endregion

    #region Navigation Methods

    /// <summary>
    /// Return to main menu from any sub-panel
    /// </summary>
    public void ReturnToMainMenu()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        ShowMainMenu();
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelClose();
    }

    #endregion

    #region Helper Methods

    private void ShowPanel(GameObject panel, bool animateScaleAndSlide = true)
    {
        if (panel == null) return;

        panel.SetActive(true);

        CanvasGroup canvasGroup = panel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = panel.AddComponent<CanvasGroup>();

        RectTransform rectTransform = panel.GetComponent<RectTransform>();

        // Kill any existing tweens on this panel
        DOTween.Kill(canvasGroup);
        if (rectTransform != null) DOTween.Kill(rectTransform);

        if (rectTransform != null) rectTransform.localScale = Vector3.one;

        canvasGroup.blocksRaycasts = true;
        canvasGroup.interactable = true;
        canvasGroup.alpha = 0f;
        canvasGroup.DOFade(1f, panelFadeDuration).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(gameObject);

        // Only the card moves; the full-screen dim layer fades with the panel so it always covers
        // the whole screen (scaling it left undimmed bands at the edges mid-animation).
        RectTransform card = PopupCardOf(panel);
        if (animateScaleAndSlide && card != null)
        {
            DOTween.Kill(card);
            if (!modalRestPositions.TryGetValue(card, out Vector2 restPos))
            {
                restPos = card.anchoredPosition;
                modalRestPositions[card] = restPos;
            }

            card.anchoredPosition = restPos + new Vector2(0f, -40f);
            card.localScale = panelStartScale;

            card.DOAnchorPos(restPos, panelScaleDuration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            card.DOScale(Vector3.one, panelScaleDuration).SetEase(panelEaseIn).SetUpdate(true).SetLink(gameObject);
        }
    }

    private void HidePanel(GameObject panel)
    {
        if (panel == null) return;

        if (!panel.activeSelf)
        {
            return;
        }

        CanvasGroup canvasGroup = panel.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = panel.AddComponent<CanvasGroup>();

        RectTransform rectTransform = panel.GetComponent<RectTransform>();

        DOTween.Kill(canvasGroup);
        if (rectTransform != null) DOTween.Kill(rectTransform);

        canvasGroup.blocksRaycasts = false;
        canvasGroup.interactable = false;

        canvasGroup.DOFade(0f, panelFadeDuration * 0.65f)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(gameObject)
            .OnComplete(() =>
            {
                if (panel != null)
                    panel.SetActive(false);
            });

        RectTransform card = PopupCardOf(panel);
        if (card != null)
        {
            DOTween.Kill(card);
            card.DOScale(panelStartScale, panelScaleDuration * 0.65f)
                .SetEase(panelEaseOut)
                .SetUpdate(true)
                .SetLink(gameObject);
        }
    }

    private RectTransform PopupCardOf(GameObject panel)
    {
        if (panel == settingsPanel) return settingsPopup;
        if (panel == customizationPanel) return customizationPopup;
        return null;
    }

    private void SetSharedLogoVisible(bool visible, float duration)
    {
        if (sharedLogoCanvasGroup == null) return;
        DOTween.Kill(sharedLogoCanvasGroup);
        sharedLogoCanvasGroup.DOFade(visible ? 1f : 0f, duration)
            .SetEase(Ease.OutQuad)
            .SetUpdate(true)
            .SetLink(gameObject);
    }

    private void SetButtonsInteractable(bool interactable)
    {
        if (startButton != null) startButton.interactable = interactable;
        if (settingsButton != null) settingsButton.interactable = interactable;
        if (topSettingsButton != null) topSettingsButton.interactable = interactable;
        if (customizationButton != null) customizationButton.interactable = interactable;
        if (exitButton != null) exitButton.interactable = interactable;
    }

    private void ExitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    #endregion
}
