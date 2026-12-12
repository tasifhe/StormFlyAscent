using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.Audio;
using DG.Tweening;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Manages game settings (audio, graphics, controls)
/// </summary>
public class SettingsManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private Button backButton;

    [Header("Audio Settings")]
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private AudioMixer audioMixer; // Optional

    [Header("Graphics Settings")]
    [SerializeField] private TMP_Dropdown qualityDropdown; // Legacy dropdown support
    [Tooltip("Low / Medium / High segmented control; option i selects quality level i.")]
    [SerializeField] private OptionSelector qualitySelector;

    [Header("Control Settings")]
    [SerializeField] private Slider sensitivitySlider;
    [SerializeField] private TextMeshProUGUI sensitivityText;
    [SerializeField] private Toggle invertYToggle;
    [SerializeField] private Toggle vibrationToggle; // Legacy toggle support

    [Header("Image-Based Toggles")]
    [SerializeField] private ImageToggle gyroControlToggle;
    [SerializeField] private ImageToggle vibrationImageToggle;
    [SerializeField] private ImageToggle invertYImageToggle;

    [Header("Footer")]
    [SerializeField] private TextMeshProUGUI versionText;

    [Header("PlayerPrefs Keys")]
    private const string MUSIC_VOLUME_KEY = "MusicVolume";
    private const string SFX_VOLUME_KEY = "SFXVolume";
    private const string QUALITY_KEY = "Quality";
    private const string SENSITIVITY_KEY = "Sensitivity";
    private const string INVERT_Y_KEY = "InvertY";
    private const string VIBRATION_KEY = "Vibration";
    private const string GYRO_CONTROL_KEY = "GyroControl";

    [SerializeField] private MainMenuManager mainMenuManager;

    private void Awake()
    {
        // Setup listeners
        if (backButton != null)
            backButton.onClick.AddListener(OnBackButtonClicked);

        // Audio listeners
        if (musicVolumeSlider != null)
            musicVolumeSlider.onValueChanged.AddListener(OnMusicVolumeChanged);
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.onValueChanged.AddListener(OnSFXVolumeChanged);

        // Graphics listeners
        if (qualityDropdown != null)
            qualityDropdown.onValueChanged.AddListener(OnQualityChanged);

        // Control listeners
        if (sensitivitySlider != null)
            sensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);
        if (invertYToggle != null)
            invertYToggle.onValueChanged.AddListener(OnInvertYToggled);
        if (vibrationToggle != null)
            vibrationToggle.onValueChanged.AddListener(OnVibrationToggled);

        // Image-based toggle listeners
        if (gyroControlToggle != null)
            gyroControlToggle.onValueChanged.AddListener(OnGyroControlToggled);
        if (vibrationImageToggle != null)
            vibrationImageToggle.onValueChanged.AddListener(OnVibrationToggled);

        if (invertYImageToggle != null)
            invertYImageToggle.onValueChanged.AddListener(OnInvertYToggled);
        if (qualitySelector != null)
            qualitySelector.onValueChanged.AddListener(OnQualityChanged);

        if (versionText != null)
            versionText.text = $"v{Application.version}";
    }

    private void Start()
    {
        // FPS is now managed by GameInitializer (adaptive based on device tier)
        // Populate dropdown before loading settings so saved value applies cleanly
        PopulateQualityDropdown();
        LoadSettings();
    }

    #region Load/Save Settings

    private void LoadSettings()
    {
        // Load audio settings
        float musicVolume = PlayerPrefs.GetFloat(MUSIC_VOLUME_KEY, 0.8f);
        float sfxVolume = PlayerPrefs.GetFloat(SFX_VOLUME_KEY, 1f);

        if (musicVolumeSlider != null) musicVolumeSlider.SetValueWithoutNotify(musicVolume);
        if (sfxVolumeSlider != null) sfxVolumeSlider.SetValueWithoutNotify(sfxVolume);

        // Load graphics settings
        int quality = PlayerPrefs.GetInt(QUALITY_KEY, QualitySettings.GetQualityLevel());

        if (qualityDropdown != null) qualityDropdown.SetValueWithoutNotify(quality);

        // Load control settings
        float sensitivity = PlayerPrefs.GetFloat(SENSITIVITY_KEY, 1f);
        bool invertY = PlayerPrefs.GetInt(INVERT_Y_KEY, 0) == 1;
        bool vibration = PlayerPrefs.GetInt(VIBRATION_KEY, 1) == 1;

        if (sensitivitySlider != null) sensitivitySlider.SetValueWithoutNotify(sensitivity);
        if (invertYToggle != null) invertYToggle.SetIsOnWithoutNotify(invertY);
        if (vibrationToggle != null) vibrationToggle.SetIsOnWithoutNotify(vibration);
        if (vibrationImageToggle != null) vibrationImageToggle.SetValueWithoutNotify(vibration);
        if (gyroControlToggle != null) gyroControlToggle.SetValueWithoutNotify(IsGyroControlEnabled());
        if (invertYImageToggle != null) invertYImageToggle.SetValueWithoutNotify(invertY);
        if (qualitySelector != null)
            qualitySelector.SetIndexWithoutNotify(Mathf.Min(QualitySettings.GetQualityLevel(), qualitySelector.Count - 1));

        UpdateSensitivityText(sensitivity);

        // Apply settings
        ApplyAudioSettings();
        ApplyGraphicsSettings();
    }

    private void SaveSettings()
    {
        PlayerPrefs.Save();
    }

    #endregion

    #region Audio Settings

    private void OnMusicVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat(MUSIC_VOLUME_KEY, value);
        ApplyAudioSettings();
    }

    private void OnSFXVolumeChanged(float value)
    {
        PlayerPrefs.SetFloat(SFX_VOLUME_KEY, value);
        ApplyAudioSettings();
    }

    private void ApplyAudioSettings()
    {
        float musicVolume = PlayerPrefs.GetFloat(MUSIC_VOLUME_KEY, 0.8f);
        float sfxVolume = PlayerPrefs.GetFloat(SFX_VOLUME_KEY, 1f);

        // Update AudioManager and UIAudioManager if available
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetMusicVolume(musicVolume);
            AudioManager.Instance.SetSFXVolume(sfxVolume);
        }

        if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.SetVolume(sfxVolume);
        }

        // If using AudioMixer
        if (audioMixer != null)
        {
            audioMixer.SetFloat("MusicVolume", Mathf.Log10(Mathf.Max(musicVolume, 0.0001f)) * 20);
            audioMixer.SetFloat("SFXVolume", Mathf.Log10(Mathf.Max(sfxVolume, 0.0001f)) * 20);
        }
        else
        {
            // Fallback to AudioListener ONLY if AudioManager is not present to avoid double attenuation
            if (AudioManager.Instance == null)
            {
                AudioListener.volume = musicVolume;
            }
        }
    }

    #endregion

    #region Graphics Settings

    private void PopulateQualityDropdown()
    {
        if (qualityDropdown == null) return;

        qualityDropdown.ClearOptions();
        var options = new System.Collections.Generic.List<string>(QualitySettings.names);
        qualityDropdown.AddOptions(options);
        qualityDropdown.SetValueWithoutNotify(QualitySettings.GetQualityLevel());
    }



    private void OnQualityChanged(int index)
    {
        index = Mathf.Clamp(index, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
        PlayerPrefs.SetInt(QUALITY_KEY, index);
        PlayerPrefs.Save();
        QualitySettings.SetQualityLevel(index, true);
    }



    private void ApplyGraphicsSettings()
    {
        // Only override GameInitializer's device-tier selection if the player explicitly chose a quality level
        if (PlayerPrefs.HasKey(QUALITY_KEY))
        {
            int quality = Mathf.Clamp(PlayerPrefs.GetInt(QUALITY_KEY), 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            QualitySettings.SetQualityLevel(quality);
        }
    }

    #endregion

    #region Control Settings

    private void OnSensitivityChanged(float value)
    {
        PlayerPrefs.SetFloat(SENSITIVITY_KEY, value);
        PlayerPrefs.Save();
        UpdateSensitivityText(value);
    }

    private void OnInvertYToggled(bool inverted)
    {
        PlayerPrefs.SetInt(INVERT_Y_KEY, inverted ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void OnVibrationToggled(bool enabled)
    {
        PlayerPrefs.SetInt(VIBRATION_KEY, enabled ? 1 : 0);
        Haptics.SetEnabled(enabled);
    }

    private void UpdateSensitivityText(float value)
    {
        if (sensitivityText != null)
            sensitivityText.text = $"{value:0.0}x";
    }

    /// <summary>
    /// Public method to get sensitivity value
    /// </summary>
    public static float GetSensitivity()
    {
        return PlayerPrefs.GetFloat(SENSITIVITY_KEY, 1f);
    }

    /// <summary>
    /// Public method to check if Y-axis is inverted
    /// </summary>
    public static bool IsYAxisInverted()
    {
        return PlayerPrefs.GetInt(INVERT_Y_KEY, 0) == 1;
    }

    /// <summary>
    /// Public method to check if vibration is enabled
    /// </summary>
    public static bool IsVibrationEnabled()
    {
        return PlayerPrefs.GetInt(VIBRATION_KEY, 1) == 1;
    }

    /// <summary>
    /// Get current music volume
    /// </summary>
    public static float GetMusicVolume()
    {
        return PlayerPrefs.GetFloat(MUSIC_VOLUME_KEY, 0.8f);
    }

    /// <summary>
    /// Get current SFX volume
    /// </summary>
    public static float GetSFXVolume()
    {
        return PlayerPrefs.GetFloat(SFX_VOLUME_KEY, 1f);
    }

    public static void SaveMusicVolume(float value)
    {
        PlayerPrefs.SetFloat(MUSIC_VOLUME_KEY, Mathf.Clamp01(value));
        PlayerPrefs.Save();
    }

    public static void SaveSFXVolume(float value)
    {
        PlayerPrefs.SetFloat(SFX_VOLUME_KEY, Mathf.Clamp01(value));
        PlayerPrefs.Save();
    }

    public static void SaveVibration(bool enabled)
    {
        PlayerPrefs.SetInt(VIBRATION_KEY, enabled ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Set music volume
    /// </summary>
    public void SetMusicVolume(float value)
    {
        PlayerPrefs.SetFloat(MUSIC_VOLUME_KEY, value);
        if (musicVolumeSlider != null)
            musicVolumeSlider.value = value;
        OnMusicVolumeChanged(value);
    }

    /// <summary>
    /// Set SFX volume
    /// </summary>
    public void SetSFXVolume(float value)
    {
        PlayerPrefs.SetFloat(SFX_VOLUME_KEY, value);
        if (sfxVolumeSlider != null)
            sfxVolumeSlider.value = value;
        OnSFXVolumeChanged(value);
    }

    /// <summary>
    /// Set vibration enabled/disabled
    /// </summary>
    public void SetVibration(bool enabled)
    {
        PlayerPrefs.SetInt(VIBRATION_KEY, enabled ? 1 : 0);
        if (vibrationToggle != null)
            vibrationToggle.SetIsOnWithoutNotify(enabled);
        if (vibrationImageToggle != null)
            vibrationImageToggle.SetValueWithoutNotify(enabled);
        Haptics.SetEnabled(enabled);
    }

    #endregion

    #region Button Callbacks

    private void OnBackButtonClicked()
    {
        SaveSettings();

        if (mainMenuManager != null)
        {
            mainMenuManager.ReturnToMainMenu();
        }
    }

    /// <summary>
    /// Reset all settings to default
    /// </summary>
    public void ResetToDefaults()
    {
        PlayerPrefs.DeleteKey(MUSIC_VOLUME_KEY);
        PlayerPrefs.DeleteKey(SFX_VOLUME_KEY);
        PlayerPrefs.DeleteKey(QUALITY_KEY);
        PlayerPrefs.DeleteKey(SENSITIVITY_KEY);
        PlayerPrefs.DeleteKey(INVERT_Y_KEY);
        PlayerPrefs.DeleteKey(VIBRATION_KEY);
        PlayerPrefs.DeleteKey(GYRO_CONTROL_KEY);
        PlayerPrefs.Save();
        LoadSettings();
    }

    #endregion

    #region Gyro Control

    /// <summary>
    /// Called when gyro control toggle is changed
    /// </summary>
    private void OnGyroControlToggled(bool enabled)
    {
        PlayerPrefs.SetInt(GYRO_CONTROL_KEY, enabled ? 1 : 0);
        PlayerPrefs.Save();

        // Enable/disable gyroscope & accelerometer safely for active input backend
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

    }

    /// <summary>
    /// Public method to check if gyro control is enabled
    /// </summary>
    public static bool IsGyroControlEnabled()
    {
        // Default to 1 (ON) so users don't think it's broken
        return PlayerPrefs.GetInt(GYRO_CONTROL_KEY, 1) == 1;
    }

    #endregion
}
