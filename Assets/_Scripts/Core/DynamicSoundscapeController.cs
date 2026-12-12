using UnityEngine;

/// <summary>
/// Drives continuous speed- and bank-reactive wind audio on Env Sound,
/// pauses cleanly when Time.timeScale drops to zero, and lifts music pitch during Storm Surge.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class DynamicSoundscapeController : MonoBehaviour
{
    [Tooltip("This scene's ObstacleManager (score, lives, Storm Surge). Wired in the scene.")]
    [SerializeField] private ObstacleManager obstacleManager;

    [Header("Wind Range")]
    [SerializeField] private float minPitch = 0.88f;
    [SerializeField] private float maxPitch = 1.36f;
    [SerializeField] private float minVolume = 0.22f;
    [SerializeField] private float maxVolume = 0.52f;
    [SerializeField] private float blendSpeed = 5f;

    [Header("Player")]
    [Tooltip("Player's CoreMovementController; drives wind pitch/volume from speed and banking.")]
    [SerializeField] private CoreMovementController movementController;

    private AudioSource windSource;
    private bool subscribedToSurge;

    private void Awake()
    {
        windSource = GetComponent<AudioSource>();
        if (windSource != null)
        {
            windSource.loop = true;
            windSource.playOnAwake = true;
            if (windSource.clip != null && !windSource.isPlaying)
                windSource.Play();
        }
    }

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void OnDisable()
    {
        if (subscribedToSurge && obstacleManager != null)
        {
            obstacleManager.OnStormSurgeChanged -= HandleStormSurgeChanged;
            subscribedToSurge = false;
        }
        AudioManager.Instance?.SetMusicIntensity(false);
    }

    private void TrySubscribe()
    {
        if (subscribedToSurge || obstacleManager == null)
            return;

        obstacleManager.OnStormSurgeChanged += HandleStormSurgeChanged;
        subscribedToSurge = true;
        HandleStormSurgeChanged(obstacleManager.IsStormSurgeActive);
    }

    private void HandleStormSurgeChanged(bool active)
    {
        AudioManager.Instance?.SetMusicIntensity(active);
    }

    private void Update()
    {
        if (!subscribedToSurge)
            TrySubscribe();

        if (windSource == null)
            return;

        if (Time.timeScale <= 0f)
        {
            if (windSource.isPlaying)
                windSource.Pause();
            return;
        }

        if (!windSource.isPlaying && windSource.clip != null)
            windSource.UnPause();

        float speedFactor = movementController != null ? movementController.NormalizedSpeedFactor : 0.2f;
        float bankFactor = movementController != null ? Mathf.Abs(movementController.HorizontalInput) : 0f;
        bool surge = obstacleManager != null && obstacleManager.IsStormSurgeActive;

        float energy = Mathf.Clamp01(speedFactor * 0.65f + bankFactor * 0.25f + (surge ? 0.35f : 0f));
        float sfxScale = SettingsManager.GetSFXVolume();

        float targetPitch = Mathf.Lerp(minPitch, maxPitch, energy);
        float targetVolume = Mathf.Lerp(minVolume, maxVolume, energy) * Mathf.Clamp01(sfxScale);

        float t = 1f - Mathf.Exp(-blendSpeed * Time.deltaTime);
        windSource.pitch = Mathf.Lerp(windSource.pitch, targetPitch, t);
        windSource.volume = Mathf.Lerp(windSource.volume, targetVolume, t);
    }
}
