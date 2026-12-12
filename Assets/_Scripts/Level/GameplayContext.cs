using UnityEngine;

/// <summary>
/// Scene-scoped dependencies that spawned gameplay objects (rings, hazards, coins) need.
/// Built once by the spawner from its serialized scene references and handed to every object it
/// creates, so those objects never search the scene or reach for a global instance.
/// </summary>
public sealed class GameplayContext
{
    public ObstacleManager Obstacles { get; }
    public FlightHitbox PlayerHitbox { get; }
    public CoreMovementController PlayerMovement { get; }
    public ImpactFeedbackManager Impact { get; }

    public GameplayContext(
        ObstacleManager obstacles,
        FlightHitbox playerHitbox,
        CoreMovementController playerMovement,
        ImpactFeedbackManager impact)
    {
        Obstacles = obstacles;
        PlayerHitbox = playerHitbox;
        PlayerMovement = playerMovement;
        Impact = impact;
    }

    public bool IsSurgeActive => Obstacles != null && Obstacles.IsStormSurgeActive;

    public BirdPerkType ActivePerk => Obstacles != null ? Obstacles.ActiveBirdPerk : BirdPerkType.None;

    /// <summary>Injects this context into every gameplay object under root (inactive ones included).</summary>
    public void InjectInto(GameObject root)
    {
        if (root == null)
            return;

        ObstacleBase[] obstacles = root.GetComponentsInChildren<ObstacleBase>(true);
        for (int i = 0; i < obstacles.Length; i++)
            obstacles[i].Inject(this);

        CoinPickup[] coins = root.GetComponentsInChildren<CoinPickup>(true);
        for (int i = 0; i < coins.Length; i++)
            coins[i].Inject(this);
    }
}
