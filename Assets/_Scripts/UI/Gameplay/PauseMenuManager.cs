using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using DG.Tweening;

/// <summary>
/// Manages the in-game pause menu with settings and navigation
/// </summary>
public class PauseMenuManager : MonoBehaviour
{
    [Header("Menu Panels")]
    [SerializeField] private GameObject pauseMenuPanel;

    [Header("Buttons")]
    [SerializeField] private Button openPauseButton; // Button on HUD to pause game
    [SerializeField] private Button closeButton; // X button inside menu to resume
    [SerializeField] private Button resumeButton; // Optional large Resume CTA inside menu
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Settings Controls")]
    [SerializeField] private ImageToggle gyroControlToggle;
    [SerializeField] private Slider soundFxSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private ImageToggle vibrationToggle;

    [Header("Animation Settings")]
    [SerializeField] private float panelFadeDuration = 0.3f;
    [SerializeField] private float panelScaleDuration = 0.4f;
    [SerializeField] private Ease panelEaseIn = Ease.OutBack;
    [SerializeField] private Ease panelEaseOut = Ease.InBack;

    [Header("Blur Effect (Optional)")]
    [SerializeField] private GameObject blurBackground;

    private bool isPaused = false;
    private MenuSceneManager sceneManager;
    private SettingsManager settingsManager;
    private GameStartManager gameStartManager;

    private void Awake()
    {
        // Get references
        sceneManager = MenuSceneManager.Instance;
        if (sceneManager == null)
        {
            sceneManager = FindFirstObjectByType<MenuSceneManager>();
        }
        settingsManager = FindFirstObjectByType<SettingsManager>();
        gameStartManager = FindFirstObjectByType<GameStartManager>();

        // Setup button listeners
        if (openPauseButton != null)
            openPauseButton.onClick.AddListener(PauseGame);

        if (closeButton != null)
            closeButton.onClick.AddListener(ResumeGame);

        if (resumeButton != null)
            resumeButton.onClick.AddListener(ResumeGame);

        if (restartButton != null)
            restartButton.onClick.AddListener(RestartLevel);

        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(ReturnToMainMenu);

        // Setup settings controls
        if (gyroControlToggle != null)
            gyroControlToggle.onValueChanged.AddListener(OnGyroControlToggled);
        if (soundFxSlider != null)
            soundFxSlider.onValueChanged.AddListener(OnSFXVolumeChanged);
        if (musicSlider != null)
            musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        if (vibrationToggle != null)
            vibrationToggle.onValueChanged.AddListener(OnVibrationToggled);
    }

    private void Start()
    {
        // Hide pause menu initially
        if (pauseMenuPanel != null)
            pauseMenuPanel.SetActive(false);
        if (blurBackground != null)
            blurBackground.SetActive(false);

        // Load saved settings
        LoadSettings();
    }

    private void Update()
    {
        // Listen for Escape key or Android back button
        bool escapePressed = false;

#if ENABLE_LEGACY_INPUT_MANAGER
        escapePressed = Input.GetKeyDown(KeyCode.Escape);
#elif ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
            escapePressed = kb.escapeKey.wasPressedThisFrame;
#endif

        if (escapePressed)
        {
            if (isPaused)
            {
                ResumeGame();
            }
            else
            {
                PauseGame();
            }
        }
    }

    /// <summary>
    /// Pause the game and show pause menu
    /// </summary>
    public void PauseGame()
    {
        if (isPaused) return;
        if (ObstacleManager.Instance != null && ObstacleManager.Instance.IsGameOver) return;
        if (gameStartManager != null && !gameStartManager.HasStarted) return;

        isPaused = true;
        Time.timeScale = 0f; // Freeze game

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelOpen();
        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateLight();

        // Show pause menu with animation
        if (pauseMenuPanel != null)
        {
            pauseMenuPanel.SetActive(true);

            // Blur background
            if (blurBackground != null)
                blurBackground.SetActive(true);

            // Get or Add CanvasGroup
            CanvasGroup canvasGroup = pauseMenuPanel.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = pauseMenuPanel.AddComponent<CanvasGroup>();

            // Allow interaction
            canvasGroup.blocksRaycasts = true;
            canvasGroup.interactable = true;

            canvasGroup.alpha = 1f;
            pauseMenuPanel.transform.localScale = Vector3.one;

            DOTween.Kill(canvasGroup);
            DOTween.Kill(pauseMenuPanel.transform);

            canvasGroup.DOFade(1f, panelFadeDuration).From(0f).SetUpdate(true).SetLink(gameObject);
            pauseMenuPanel.transform.DOScale(Vector3.one, panelScaleDuration)
                .From(Vector3.one * 0.8f)
                .SetEase(panelEaseIn)
                .SetUpdate(true)
                .SetLink(gameObject);

            // Refresh settings in case they changed elsewhere
            LoadSettings();
        }
        else
        {
            Debug.LogError("[PauseMenuManager] Pause Menu Panel is not assigned in the Inspector!");
        }

        Debug.Log("Game Paused");
    }

    /// <summary>
    /// Resume the game and hide pause menu
    /// </summary>
    public void ResumeGame()
    {
        if (!isPaused) return;

        isPaused = false;
        Time.timeScale = 1f; // Resume game immediately for smooth exit

        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayPanelClose();
        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateLight();

        // Animate panel exit
        if (pauseMenuPanel != null)
        {
            CanvasGroup canvasGroup = pauseMenuPanel.GetComponent<CanvasGroup>();

            // Kill old tweens
            DOTween.Kill(canvasGroup);
            DOTween.Kill(pauseMenuPanel.transform);

            if (canvasGroup != null)
            {
                canvasGroup.blocksRaycasts = false; // Prevent clicks while fading
                canvasGroup.DOFade(0f, panelFadeDuration).SetUpdate(true).SetLink(gameObject).OnComplete(() =>
                {
                    if (pauseMenuPanel != null) pauseMenuPanel.SetActive(false);
                    if (blurBackground != null)
                        blurBackground.SetActive(false);
                });
            }
            else
            {
                pauseMenuPanel.SetActive(false);
                if (blurBackground != null)
                    blurBackground.SetActive(false);
            }

            pauseMenuPanel.transform.DOScale(Vector3.one * 0.8f, panelScaleDuration)
                .SetEase(panelEaseOut)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        Debug.Log("Game Resumed");
    }

    private void RestartLevel()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        Time.timeScale = 1f;
        isPaused = false;

        if (ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.RestartGame();
        }
        else if (sceneManager != null)
        {
            sceneManager.ReloadCurrentScene();
        }
        else
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }

    /// <summary>
    /// Return to main menu
    /// </summary>
    private void ReturnToMainMenu()
    {
        if (UIAudioManager.Instance != null)
            UIAudioManager.Instance.PlayButtonClick();
        // Resume time before loading
        Time.timeScale = 1f;
        isPaused = false;

        // Load main menu scene
        if (sceneManager != null)
        {
            sceneManager.LoadMainMenuScene();
        }
        else
        {
            Debug.LogError("MenuSceneManager not found!");
            SceneManager.LoadScene(0); // Fallback
        }
    }

    #region Settings

    private void LoadSettings()
    {
        if (settingsManager != null)
        {
            // Load from SettingsManager if available
            if (musicSlider != null)
                musicSlider.SetValueWithoutNotify(settingsManager.GetMusicVolume());
            if (soundFxSlider != null)
                soundFxSlider.SetValueWithoutNotify(settingsManager.GetSFXVolume());
            if (vibrationToggle != null && vibrationToggle.IsOn != SettingsManager.IsVibrationEnabled())
                vibrationToggle.SetValue(SettingsManager.IsVibrationEnabled());
            if (gyroControlToggle != null && gyroControlToggle.IsOn != SettingsManager.IsGyroControlEnabled())
                gyroControlToggle.SetValue(SettingsManager.IsGyroControlEnabled());
        }
        else
        {
            // Load from PlayerPrefs directly
            float musicVol = PlayerPrefs.GetFloat("MusicVolume", 0.7f);
            float sfxVol = PlayerPrefs.GetFloat("SFXVolume", 0.8f);
            bool vibOn = PlayerPrefs.GetInt("Vibration", 1) == 1;
            bool gyroOn = PlayerPrefs.GetInt("GyroControl", 0) == 1;

            if (musicSlider != null)
                musicSlider.SetValueWithoutNotify(musicVol);
            if (soundFxSlider != null)
                soundFxSlider.SetValueWithoutNotify(sfxVol);
            if (vibrationToggle != null && vibrationToggle.IsOn != vibOn)
                vibrationToggle.SetValue(vibOn);
            if (gyroControlToggle != null && gyroControlToggle.IsOn != gyroOn)
                gyroControlToggle.SetValue(gyroOn);
        }
    }

    private void OnMusicVolumeChanged(float value)
    {
        if (settingsManager != null)
        {
            settingsManager.SetMusicVolume(value);
        }
        else
        {
            PlayerPrefs.SetFloat("MusicVolume", value);
            PlayerPrefs.Save();
            if (AudioManager.Instance != null)
                AudioManager.Instance.SetMusicVolume(value);
        }
    }

    private void OnSFXVolumeChanged(float value)
    {
        if (settingsManager != null)
        {
            settingsManager.SetSFXVolume(value);
        }
        else
        {
            PlayerPrefs.SetFloat("SFXVolume", value);
            PlayerPrefs.Save();
            if (AudioManager.Instance != null)
                AudioManager.Instance.SetSFXVolume(value);
        }
    }

    private void OnVibrationToggled(bool enabled)
    {
        if (settingsManager != null)
        {
            settingsManager.SetVibration(enabled);
        }
        else
        {
            PlayerPrefs.SetInt("Vibration", enabled ? 1 : 0);
        }
    }

    private void OnGyroControlToggled(bool enabled)
    {
        PlayerPrefs.SetInt("GyroControl", enabled ? 1 : 0);
        PlayerPrefs.Save();

        // Enable/disable gyro & accelerometer safely for active input backend
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Gyroscope.current != null)
        {
            if (enabled)
                InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
            else
                InputSystem.DisableDevice(UnityEngine.InputSystem.Gyroscope.current);
        }
        if (UnityEngine.InputSystem.Accelerometer.current != null)
        {
            if (enabled)
                InputSystem.EnableDevice(UnityEngine.InputSystem.Accelerometer.current);
            else
                InputSystem.DisableDevice(UnityEngine.InputSystem.Accelerometer.current);
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
#if UNITY_ANDROID || UNITY_IOS
        if (SystemInfo.supportsGyroscope)
        {
            Input.gyro.enabled = enabled;
        }
#endif
#endif

        Debug.Log($"Gyro Control: {(enabled ? "Enabled" : "Disabled")}");
    }

    #endregion

    private void OnDestroy()
    {
        // Clean up DOTween animations
        if (pauseMenuPanel != null)
        {
            DOTween.Kill(pauseMenuPanel.transform);
            CanvasGroup canvasGroup = pauseMenuPanel.GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                DOTween.Kill(canvasGroup);
            }
        }
    }
}
