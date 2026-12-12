using UnityEngine;

/// <summary>
/// Base class for rings and hazards. Scene dependencies arrive through <see cref="Inject"/>
/// from the spawner; an obstacle that was never injected stays inert instead of searching the scene.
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

    protected GameplayContext Context { get; private set; }
    protected ObstacleManager Manager => Context?.Obstacles;
    protected FlightHitbox PlayerHitbox => Context?.PlayerHitbox;

    public bool IsInjected => Context != null;

    protected virtual void Awake()
    {
        obstacleRenderer = GetComponentInChildren<Renderer>();
    }

    /// <summary>Receives the scene's gameplay dependencies. Called by the spawner.</summary>
    public void Inject(GameplayContext context)
    {
        Context = context;
        OnInjected();
    }

    protected virtual void OnInjected() { }

    /// <summary>
    /// Physics triggers are not used for scoring: each obstacle runs an exact analytic test against
    /// the player's FlightHitbox, so a stray collider overlap can never double-count a hit.
    /// </summary>
    protected virtual void OnTriggerEnter(Collider other) { }

    /// <summary>Handle the interaction logic when the player reaches this obstacle.</summary>
    protected abstract void HandlePlayerInteraction(GameObject player);

    protected virtual int GetBonusCoins() => 0;
    protected virtual float GetChargeScale() => 1f;

    /// <summary>Success feedback with pentatonic streak chimes and perfect-pass haptics.</summary>
    protected virtual void OnSuccess(bool isPerfect = false)
    {
        if (enableDebugLogs)
            Debug.Log($"[ObstacleBase] OnSuccess(isPerfect={isPerfect}) for {gameObject.name}");

        if (successMaterial != null && obstacleRenderer != null)
            obstacleRenderer.sharedMaterial = successMaterial;

        int streak = Manager != null ? Manager.ConsecutiveSuccesses : 0;
        PlayObstacleSound(successSound, ObstacleManager.GetPentatonicPitch(streak));

        if (isPerfect)
            Haptics.Medium();
        else
            Haptics.Light();

        Manager?.OnObstaclePassed(this, true, isPerfect, GetBonusCoins(), GetChargeScale());
    }

    /// <summary>Failure feedback: impact juice, fail sound, and the scoring notification.</summary>
    protected virtual void OnFail()
    {
        if (enableDebugLogs)
            Debug.Log($"[ObstacleBase] OnFail() for {gameObject.name}");

        Context?.Impact?.TriggerMediumImpact(transform.position);

        if (failMaterial != null && obstacleRenderer != null)
            obstacleRenderer.sharedMaterial = failMaterial;

        PlayObstacleSound(failSound);

        Manager?.OnObstaclePassed(this, false);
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

    /// <summary>Reset obstacle for reuse.</summary>
    public virtual void ResetObstacle()
    {
        hasBeenTriggered = false;

        if (normalMaterial != null && obstacleRenderer != null)
            obstacleRenderer.sharedMaterial = normalMaterial;
    }
}
