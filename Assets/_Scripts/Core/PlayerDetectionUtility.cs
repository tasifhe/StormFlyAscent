using UnityEngine;
using Dreamteck.Forever;

/// <summary>
/// Centralized utility for detecting player collisions in obstacles
/// Provides consistent, robust player detection across all obstacle types
/// </summary>
public static class PlayerDetectionUtility
{
    // Cached player root transform (identity: tag, collider ancestry)
    private static Transform cachedPlayer;

    // Cached transform that actually steers through the world (Player GFX under the spline-following root).
    // Positional checks (ring crossing, hazard hits, coin pickup) must use this, not the root.
    private static Transform cachedFlightBody;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        ClearCache();
    }

    /// <summary>
    /// Check if a collider belongs to the player
    /// Returns true if player detected, outputs player transform
    /// </summary>
    public static bool IsPlayer(Collider collider, out Transform playerTransform)
    {
        playerTransform = null;

        if (collider == null) return false;

        // 1. Check cached player hierarchy first
        if (cachedPlayer != null && (collider.transform == cachedPlayer || collider.transform.IsChildOf(cachedPlayer)))
        {
            playerTransform = cachedPlayer;
            return true;
        }

        // 2. Check collider and any ancestor for Player tag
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

        // 3. Check for player controller components in parent hierarchy
        Character character = collider.GetComponentInParent<Character>();
        if (character != null)
        {
            playerTransform = character.transform;
            CachePlayer(playerTransform);
            return true;
        }

        CoreMovementController coreMovement = collider.GetComponentInParent<CoreMovementController>();
        if (coreMovement != null)
        {
            playerTransform = coreMovement.transform;
            CachePlayer(playerTransform);
            return true;
        }

        ProjectedPlayer projectedPlayer = collider.GetComponentInParent<ProjectedPlayer>();
        if (projectedPlayer != null)
        {
            playerTransform = projectedPlayer.transform;
            CachePlayer(playerTransform);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Manually cache the player transform for faster lookups
    /// </summary>
    public static void CachePlayer(Transform player)
    {
        if (player != null && cachedPlayer != player)
        {
            cachedPlayer = player;
        }
    }

    /// <summary>
    /// Clear the cached player (call when reloading scenes)
    /// </summary>
    public static void ClearCache()
    {
        cachedPlayer = null;
        cachedFlightBody = null;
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

    /// <summary>
    /// The transform whose world position is the bird's real position (moves with steering).
    /// Falls back to the player root when no flight body is registered.
    /// </summary>
    public static Transform GetFlightBody()
    {
        if (cachedFlightBody != null)
            return cachedFlightBody;
        return GetOrFindPlayer();
    }

    /// <summary>
    /// Get the cached player root transform, resolving CoreMovementController first to guarantee
    /// we target the flight root rather than any tagged child mesh/bone.
    /// </summary>
    public static Transform GetOrFindPlayer()
    {
        if (cachedPlayer == null)
        {
            CoreMovementController movement = Object.FindFirstObjectByType<CoreMovementController>();
            if (movement != null)
            {
                cachedPlayer = movement.transform;
            }
            else
            {
                GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
                if (playerObj != null)
                    cachedPlayer = playerObj.transform;
            }
        }
        return cachedPlayer;
    }

    /// <summary>
    /// Get the cached player transform (may be null)
    /// </summary>
    public static Transform GetCachedPlayer()
    {
        return cachedPlayer;
    }
}
