using UnityEngine;

/// <summary>
/// Ring obstacle that player must fly through to score points
/// </summary>
public class RingObstacle : ObstacleBase
{
    [Header("Ring Settings")]
    [Tooltip("How accurate player needs to be (0-1, higher = stricter / closer to center)")]
    [Range(0.1f, 1f)]
    public float accuracyThreshold = 0.7f;

    [Tooltip("Accuracy needed for a Perfect center pass bonus")]
    [Range(0.5f, 1f)]
    public float perfectThreshold = 0.85f;

    [Tooltip("Center point of the ring")]
    [SerializeField] private Transform ringCenter;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem successParticles;
    [SerializeField] private GameObject successVfxPrefab;
    [SerializeField] private GameObject ringGlow;

    private bool playerIsInsideRing = false;
    private Vector3 entryPosition;
    private bool hitBorder = false; // Track if player hit the ring border
    private Collider triggerCollider;

    protected override void Awake()
    {
        base.Awake();

        if (ringCenter == null)
        {
            ringCenter = transform;
        }

        triggerCollider = GetComponent<Collider>();
        if (triggerCollider == null || !triggerCollider.isTrigger)
        {
            var colliders = GetComponentsInChildren<Collider>();
            foreach (var col in colliders)
            {
                if (col.isTrigger)
                {
                    triggerCollider = col;
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Called by RingBorderCollider when player hits the ring border
    /// </summary>
    public void OnBorderHit(GameObject player)
    {
        if (hasBeenTriggered) return; // Already processed

        if (enableDebugLogs)
            Debug.Log($"[RingObstacle] ❌ BORDER HIT detected! Player hit the ring frame.");

        hitBorder = true;
        hasBeenTriggered = true;

        // Immediate failure
        OnFail();
    }

    // Override to use better entry/exit tracking
    protected override void OnTriggerEnter(Collider other)
    {
        if (hasBeenTriggered) return;

        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            // Only set entry if not already inside (prevents double-entry)
            if (!playerIsInsideRing)
            {
                playerIsInsideRing = true;
                entryPosition = playerTransform.position;
                if (enableDebugLogs)
                    Debug.Log($"[RingObstacle] Player ENTERED ring at {entryPosition}");
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        // Safety net: Only if we somehow missed OnTriggerEnter
        if (!hasBeenTriggered && !playerIsInsideRing)
        {
            if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
            {
                playerIsInsideRing = true;
                entryPosition = playerTransform.position;
                if (enableDebugLogs)
                    Debug.LogWarning($"[RingObstacle] Entry position set via TriggerStay (missed Enter event)");
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            Vector3 exitPosition = playerTransform.position;
            if (enableDebugLogs)
                Debug.Log($"[RingObstacle] Player EXITED ring at {exitPosition} (Inside={playerIsInsideRing}, Triggered={hasBeenTriggered}, HitBorder={hitBorder})");

            if (playerIsInsideRing && !hasBeenTriggered)
            {
                hasBeenTriggered = true;

                // Check if player hit the border
                if (hitBorder)
                {
                    if (enableDebugLogs)
                        Debug.Log($"[RingObstacle] Border was hit - already failed, skipping accuracy check");
                    // Already called OnFail() in OnBorderHit
                }
                else
                {
                    // No border hit - check accuracy
                    CheckRingAccuracy(exitPosition);
                }
            }
            else if (!playerIsInsideRing && enableDebugLogs)
            {
                Debug.LogWarning($"[RingObstacle] Exit without proper entry detected!");
            }
        }
    }

    protected override void HandlePlayerInteraction(GameObject player)
    {
        // Handled in OnTriggerExit for better accuracy check
    }

    /// <summary>
    /// Check how accurately the player flew through the ring
    /// </summary>
    private void CheckRingAccuracy(Vector3 exitPosition)
    {
        if (enableDebugLogs)
        {
            Debug.Log($"[RingObstacle] === CheckRingAccuracy START ===");
            Debug.Log($"[RingObstacle] Entry Position: {entryPosition}");
            Debug.Log($"[RingObstacle] Exit Position: {exitPosition}");
            Debug.Log($"[RingObstacle] Ring Center: {ringCenter.position}");
        }

        // Calculate how close to center the player flew
        Vector3 centerPoint = (entryPosition + exitPosition) / 2f;
        float distanceFromCenter = Vector3.Distance(centerPoint, ringCenter.position);

        // Use cached trigger collider radius
        float ringRadius = 5f; // Default fallback

        if (triggerCollider is SphereCollider sphere)
        {
            ringRadius = sphere.radius * Mathf.Max(triggerCollider.transform.lossyScale.x, triggerCollider.transform.lossyScale.y, triggerCollider.transform.lossyScale.z);
        }
        else if (triggerCollider is BoxCollider box)
        {
            ringRadius = Mathf.Max(box.size.x * triggerCollider.transform.lossyScale.x, box.size.y * triggerCollider.transform.lossyScale.y) / 2f;
        }
        else if (triggerCollider is CapsuleCollider capsule)
        {
            ringRadius = capsule.radius * Mathf.Max(triggerCollider.transform.lossyScale.x, triggerCollider.transform.lossyScale.z);
        }
        else
        {
            // Fallback to transform scale
            ringRadius = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y) / 2f;
        }

        float accuracyScore = 1f - Mathf.Clamp01(distanceFromCenter / Mathf.Max(ringRadius, 0.001f));

        if (enableDebugLogs)
        {
            Debug.Log($"[RingObstacle] Distance from center: {distanceFromCenter:F2}");
            Debug.Log($"[RingObstacle] Ring radius: {ringRadius:F2}");
            Debug.Log($"[RingObstacle] Accuracy score: {accuracyScore:F2}");
            Debug.Log($"[RingObstacle] Threshold: {accuracyThreshold:F2}");
        }

        if (accuracyScore >= accuracyThreshold)
        {
            bool isPerfect = accuracyScore >= perfectThreshold;
            if (enableDebugLogs)
                Debug.Log($"[RingObstacle] ✓✓✓ SUCCESS! (Perfect={isPerfect}) Calling OnSuccess() ✓✓✓");
            OnSuccess(isPerfect);
            PlaySuccessEffect();
        }
        else
        {
            if (enableDebugLogs)
                Debug.Log($"[RingObstacle] ✗✗✗ FAILED! Calling OnFail() ✗✗✗");
            OnFail();
        }

        if (enableDebugLogs)
            Debug.Log($"[RingObstacle] === CheckRingAccuracy END ===");
    }

    private void PlaySuccessEffect()
    {
        if (successParticles != null)
        {
            successParticles.Play();
        }

        if (successVfxPrefab != null)
        {
            Vector3 spawnPos = ringCenter != null ? ringCenter.position : transform.position;
            if (ObjectPool.Instance != null)
            {
                GameObject vfx = ObjectPool.Instance.Get(successVfxPrefab, spawnPos, transform.rotation);
                if (vfx != null)
                    ObjectPool.Instance.ReturnAfterDelay(vfx, 1.5f);
            }
            else
            {
                GameObject vfx = Instantiate(successVfxPrefab, spawnPos, transform.rotation);
                Destroy(vfx, 1.5f);
            }
        }

        if (ringGlow != null)
        {
            CancelInvoke(nameof(HideGlow));
            ringGlow.SetActive(true);
            // Optionally fade out the glow after a delay
            Invoke(nameof(HideGlow), 0.5f);
        }
    }

    private void HideGlow()
    {
        if (ringGlow != null)
        {
            ringGlow.SetActive(false);
        }
    }

    public override void ResetObstacle()
    {
        base.ResetObstacle();
        CancelInvoke(nameof(HideGlow));
        playerIsInsideRing = false;
        entryPosition = Vector3.zero;
        hitBorder = false; // Reset border hit flag

        if (ringGlow != null)
        {
            ringGlow.SetActive(false);
        }
    }
}
