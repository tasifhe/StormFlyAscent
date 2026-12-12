using UnityEngine;

/// <summary>
/// Registry for the player's identity and collision shape. The player registers itself
/// (CoreMovementController on Awake, FlightHitbox on enable), so nothing here searches the scene.
/// Obstacles receive the hitbox from the spawner; this registry is the fallback for obstacles
/// placed by hand in a scene.
/// </summary>
public static class PlayerDetectionUtility
{
    // Player root (identity: tag, collider ancestry)
    private static Transform cachedPlayer;

    // Transform that actually steers through the world (Player GFX under the spline-following root).
    private static Transform cachedFlightBody;

    private static FlightHitbox activeHitbox;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ClearCache();
    }

    /// <summary>
    /// Check if a collider belongs to the player. Returns true if detected and outputs the player root.
    /// </summary>
    public static bool IsPlayer(Collider collider, out Transform playerTransform)
    {
        playerTransform = null;

        if (collider == null) return false;

        if (cachedPlayer != null && (collider.transform == cachedPlayer || collider.transform.IsChildOf(cachedPlayer)))
        {
            playerTransform = cachedPlayer;
            return true;
        }

        Transform current = collider.transform;
        while (current != null)
        {
            if (current.CompareTag("Player"))
            {
                playerTransform = current;
                CachePlayer(playerTransform);
                return true;
            }
            current = current.parent;
        }

        CoreMovementController coreMovement = collider.GetComponentInParent<CoreMovementController>();
        if (coreMovement != null)
        {
            playerTransform = coreMovement.transform;
            CachePlayer(playerTransform);
            return true;
        }

        return false;
    }

    public static void CachePlayer(Transform player)
    {
        if (player != null)
            cachedPlayer = player;
    }

    /// <summary>Clears everything (scene reloads, tests).</summary>
    public static void ClearCache()
    {
        cachedPlayer = null;
        cachedFlightBody = null;
        activeHitbox = null;
    }

    /// <summary>
    /// Registers the player root and the steering flight body. Called by CoreMovementController on Awake.
    /// </summary>
    public static void RegisterPlayer(Transform root, Transform flightBody)
    {
        if (root != null)
            cachedPlayer = root;
        cachedFlightBody = flightBody != null ? flightBody : root;
    }

    public static void RegisterHitbox(FlightHitbox hitbox)
    {
        if (hitbox != null)
            activeHitbox = hitbox;
    }

    public static void UnregisterHitbox(FlightHitbox hitbox)
    {
        if (activeHitbox == hitbox)
            activeHitbox = null;
    }

    /// <summary>The registered player hitbox, or null before the player has spawned.</summary>
    public static FlightHitbox ActiveHitbox => activeHitbox;

    /// <summary>
    /// The transform whose world position is the bird's real position (moves with steering).
    /// Falls back to the player root when no flight body is registered.
    /// </summary>
    public static Transform GetFlightBody()
    {
        return cachedFlightBody != null ? cachedFlightBody : cachedPlayer;
    }

    /// <summary>The registered player root (may be null).</summary>
    public static Transform GetCachedPlayer()
    {
        return cachedPlayer;
    }
}
