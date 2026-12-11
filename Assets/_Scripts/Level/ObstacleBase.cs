using UnityEngine;

/// <summary>
/// Base class for all obstacles in the game
/// Handles collision detection and basic obstacle behavior
/// </summary>
public abstract class ObstacleBase : MonoBehaviour
{
    [Header("Obstacle Settings")]
    [Tooltip("Is this a scoring obstacle (ring to go through) or hazard")]
    public bool isScoringObstacle = true;

    [Tooltip("Points awarded when successfully passed through")]
    public int pointValue = 10;

    [Header("Visual Feedback")]
    [SerializeField] protected Material normalMaterial;
    [SerializeField] protected Material successMaterial;
    [SerializeField] protected Material failMaterial;

    [Header("Audio")]
    [SerializeField] protected AudioClip successSound;
    [SerializeField] protected AudioClip failSound;

    [Header("Debug")]
    [SerializeField] protected bool enableDebugLogs = false;

    protected bool hasBeenTriggered = false;
    protected Renderer obstacleRenderer;

    protected virtual void Awake()
    {
        obstacleRenderer = GetComponentInChildren<Renderer>();
    }

    protected virtual void Start()
    {
        // Verify setup
        var colliders = GetComponentsInChildren<Collider>();
        int triggerCount = 0;
        foreach (var col in colliders)
        {
            if (col.isTrigger) triggerCount++;
        }

        if (enableDebugLogs)
        {
            Debug.Log($"[ObstacleBase] {gameObject.name} initialized - Triggers: {triggerCount}, ObstacleManager: {ObstacleManager.Instance != null}");
        }

        if (triggerCount == 0)
        {
            Debug.LogError($"[ObstacleBase] {gameObject.name} has NO TRIGGER COLLIDERS! Add a collider and check 'Is Trigger'");
        }

        if (ObstacleManager.Instance == null)
        {
            Debug.LogError("[ObstacleBase] ObstacleManager.Instance is NULL! Add ObstacleManager to your scene!");
        }
    }

    /// <summary>
    /// Called when player enters the obstacle trigger
    /// </summary>
    protected virtual void OnTriggerEnter(Collider other)
    {
        if (hasBeenTriggered) return;

        // Use centralized player detection utility
        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            if (enableDebugLogs)
            {
                Debug.Log($"[ObstacleBase] Detected player collision: {playerTransform.name}");
            }
            hasBeenTriggered = true;
            HandlePlayerInteraction(playerTransform.gameObject);
        }
    }

    /// <summary>
    /// Handle the interaction logic when player passes through
    /// </summary>
    protected abstract void HandlePlayerInteraction(GameObject player);

    protected virtual int GetBonusCoins() => 0;
    protected virtual float GetChargeScale() => 1f;

    /// <summary>
    /// Play success feedback with musical pentatonic streak chimes and perfect-pass juice.
    /// </summary>
    protected virtual void OnSuccess(bool isPerfect = false)
    {
        if (enableDebugLogs)
        {
            Debug.Log($"[ObstacleBase] ✓ OnSuccess(isPerfect={isPerfect}) called for {gameObject.name}");
        }

        if (successMaterial != null && obstacleRenderer != null)
        {
            obstacleRenderer.sharedMaterial = successMaterial;
        }

        int streak = ObstacleManager.Instance != null ? ObstacleManager.Instance.ConsecutiveSuccesses : 0;
        float pitch = ObstacleManager.GetPentatonicPitch(streak);
        PlayObstacleSound(successSound, pitch);

        if (HapticFeedback.Instance != null)
        {
            if (isPerfect)
                HapticFeedback.Instance.VibrateMedium();
            else
                HapticFeedback.Instance.VibrateLight();
        }

        // Notify scoring system
        if (ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnObstaclePassed(this, true, isPerfect, GetBonusCoins(), GetChargeScale());
        }
        else
        {
            Debug.LogError("[ObstacleBase] Cannot notify ObstacleManager - Instance is NULL!");
        }
    }

    /// <summary>
    /// Play fail feedback
    /// </summary>
    protected virtual void OnFail()
    {
        if (enableDebugLogs)
        {
            Debug.Log($"[ObstacleBase] ✗ OnFail() called for {gameObject.name}");
        }

        // **TRIGGER IMPACT FEEDBACK** - Camera shake, haptics, visual effects
        if (ImpactFeedbackManager.Instance != null)
        {
            ImpactFeedbackManager.Instance.TriggerMediumImpact(transform.position);
        }

        if (failMaterial != null && obstacleRenderer != null)
        {
            obstacleRenderer.sharedMaterial = failMaterial;
        }

        PlayObstacleSound(failSound);

        // Notify scoring system
        if (ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnObstaclePassed(this, false);
        }
    }

    protected void PlayObstacleSound(AudioClip clip, float pitch = 1f)
    {
        if (clip == null) return;

        if (AudioManager.Instance != null)
        {
            if (Mathf.Abs(pitch - 1f) > 0.01f)
                AudioManager.Instance.PlaySFXPitched(clip, pitch);
            else
                AudioManager.Instance.PlaySFX(clip);
        }
        else
        {
            AudioSource.PlayClipAtPoint(clip, transform.position);
        }
    }

    /// <summary>
    /// Reset obstacle for object pooling
    /// </summary>
    public virtual void ResetObstacle()
    {
        hasBeenTriggered = false;

        if (normalMaterial != null && obstacleRenderer != null)
        {
            obstacleRenderer.sharedMaterial = normalMaterial;
        }
    }
}
