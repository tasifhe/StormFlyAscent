using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Dreamteck.Forever;
using Dreamteck.Splines;

/// <summary>
/// Flow-aware procedural obstacle director that hooks into Dreamteck LevelGenerator events.
/// Generates reachable, rhythmically patterned ring chains with progressive difficulty scaling.
/// </summary>
public class ObstacleSpawnerSimple : MonoBehaviour
{
    public enum FlightPattern
    {
        GentleArc,
        Slalom,
        ClimbAndDive,
        CenterGauntlet
    }

    [Header("Master Control")]
    [Tooltip("Enable/disable automatic obstacle spawning.")]
    public bool enableAutomaticSpawning = false;
    [Tooltip("Preserve manually authored warmup rings on the very first segment.")]
    public bool skipFirstSegment = true;

    [System.Serializable]
    public class ObstacleConfig
    {
        [Tooltip("Obstacle prefab to spawn")]
        public GameObject prefab;

        [Tooltip("Spawn weight (higher = more common)")]
        [Range(0f, 100f)]
        public float spawnWeight = 50f;

        [Tooltip("Possible movement types for this obstacle")]
        public ObstacleMovement.MovementType[] possibleMovements =
        {
            ObstacleMovement.MovementType.Static,
            ObstacleMovement.MovementType.VerticalOscillate,
            ObstacleMovement.MovementType.HorizontalOscillate
        };

        [Tooltip("Chance for obstacle to be static (0-1)")]
        [Range(0f, 1f)]
        public float staticChance = 0.4f;
    }

    [Header("Obstacle Configuration")]
    public ObstacleConfig[] obstacleConfigs;

    [Header("Spawn & Reachability Bounds")]
    public int minObstaclesPerSegment = 3;
    public int maxObstaclesPerSegment = 5;
    public Vector2 lateralOffsetRange = new Vector2(-3.5f, 3.5f);
    public Vector2 verticalOffsetRange = new Vector2(-0.5f, 5.5f);
    public float maxStepLateral = 3.8f;
    public float maxStepVertical = 2.6f;

    [Header("Difficulty Scaling")]
    public bool scaleDifficulty = true;
    public float difficultyScaleRate = 0.1f;

    [Header("Coin Arcs & Special Rings")]
    public GameObject coinPickupPrefab;
    public int coinsPerArc = 3;
    public bool enableColorRings = true;

    [Header("Hierarchy & Debug")]
    public Transform obstaclesParent;
    [SerializeField] private bool enableDebugLogs = false;

    private readonly List<GameObject> spawnedObstacles = new List<GameObject>();
    private readonly HashSet<LevelSegment> processedSegments = new HashSet<LevelSegment>();
    private Coroutine pollRoutine;
    private float totalWeight = 0f;
    private int segmentsGenerated = 0;
    private Vector2 lastOffset = new Vector2(0f, 2.5f);
    private Vector3 lastSpawnedRingPosition;
    private bool hasLastRingPos = false;
    private bool spawnedHeartThisSegment = false;

    private void OnEnable()
    {
        LevelGenerator.onSegmentCreated += OnSegmentCreated;
        pollRoutine = StartCoroutine(PollSegments());
    }

    private void OnDisable()
    {
        LevelGenerator.onSegmentCreated -= OnSegmentCreated;
        if (pollRoutine != null)
        {
            StopCoroutine(pollRoutine);
            pollRoutine = null;
        }
    }

    /// <summary>
    /// The LevelGenerator builds its first segments in Awake, before this component subscribes,
    /// and later segments can be created without a matching event reaching us. Polling the generator's
    /// live segment list guarantees every segment is seen exactly once.
    /// </summary>
    private IEnumerator PollSegments()
    {
        var wait = new WaitForSecondsRealtime(0.15f);
        while (true)
        {
            var generator = LevelGenerator.instance;
            if (generator != null && generator.segments != null)
            {
                for (int i = 0; i < generator.segments.Count; i++)
                {
                    LevelSegment segment = generator.segments[i];
                    if (segment != null)
                        TryProcessSegment(segment);
                }
            }
            processedSegments.RemoveWhere(s => s == null);
            yield return wait;
        }
    }

    private void Start()
    {
        CalculateTotalWeight();
        lastOffset = new Vector2(
            (lateralOffsetRange.x + lateralOffsetRange.y) * 0.5f,
            (verticalOffsetRange.x + verticalOffsetRange.y) * 0.5f
        );
    }

    private void CalculateTotalWeight()
    {
        totalWeight = 0f;
        if (obstacleConfigs == null) return;

        foreach (var config in obstacleConfigs)
        {
            if (config != null)
                totalWeight += config.spawnWeight;
        }
    }

    private void OnSegmentCreated(LevelSegment segment)
    {
        TryProcessSegment(segment);
    }

    private void TryProcessSegment(LevelSegment segment)
    {
        if (!enableAutomaticSpawning || segment == null || processedSegments.Contains(segment))
            return;

        if (!IsSegmentPathReady(segment))
            return;

        processedSegments.Add(segment);

        if (skipFirstSegment && segmentsGenerated == 0)
        {
            segmentsGenerated++;
            if (enableDebugLogs)
                Debug.Log($"[ObstacleSpawnerSimple] Skipping first curated segment: {segment.name}");
            return;
        }

        // Hand-authored rings repeat identically every loop; replace them with generated chains.
        Transform authored = segment.transform.Find("Obstacles");
        if (authored != null)
            authored.gameObject.SetActive(false);

        if (obstacleConfigs == null || obstacleConfigs.Length == 0)
        {
            Debug.LogWarning("[ObstacleSpawnerSimple] No obstacle configs defined!");
            return;
        }

        if (totalWeight <= 0f)
        {
            CalculateTotalWeight();
            if (totalWeight <= 0f)
                return;
        }

        SpawnObstaclesOnSegment(segment, segmentsGenerated);
        segmentsGenerated++;
    }

    private static bool IsSegmentPathReady(LevelSegment segment)
    {
        if (segment == null || !segment.isReady)
            return false;

        try
        {
            return segment.CalculateLength() > 1f;
        }
        catch (System.Exception)
        {
            return false;
        }
    }

    private void SpawnObstaclesOnSegment(LevelSegment segment, int segIndex)
    {
        spawnedObstacles.RemoveAll(item => item == null);
        spawnedHeartThisSegment = false;

        // Difficulty tier by segment progression
        int count;
        float movingChance;
        float speedMin;
        float speedMax;
        FlightPattern pattern;

        if (!scaleDifficulty || segIndex <= 1)
        {
            count = Random.Range(3, 5);
            movingChance = 0f; // Warmup: all static
            speedMin = 1.2f;
            speedMax = 1.8f;
            pattern = FlightPattern.GentleArc;
        }
        else if (segIndex <= 4)
        {
            count = Random.Range(minObstaclesPerSegment, Mathf.Min(maxObstaclesPerSegment, 5) + 1);
            movingChance = 0.35f; // Flow tier
            speedMin = 1.5f;
            speedMax = 2.4f;
            pattern = (FlightPattern)(segIndex % 3); // GentleArc, Slalom, ClimbAndDive
        }
        else
        {
            count = Random.Range(Mathf.Max(minObstaclesPerSegment, 5), maxObstaclesPerSegment + 1);
            movingChance = 0.55f; // Mastery tier
            float extra = Mathf.Min((segIndex - 5) * difficultyScaleRate, 0.8f);
            speedMin = 1.8f + extra;
            speedMax = 2.8f + extra;
            pattern = (FlightPattern)Random.Range(0, 4);
        }

        for (int i = 0; i < count; i++)
        {
            SpawnSingleObstacle(segment, segIndex, i, count, pattern, movingChance, speedMin, speedMax);
        }
    }

    private void SpawnSingleObstacle(
        LevelSegment segment,
        int segIndex,
        int index,
        int totalCount,
        FlightPattern pattern,
        float movingChance,
        float speedMin,
        float speedMax)
    {
        ObstacleConfig config = SelectRandomConfig();
        if (config == null || config.prefab == null) return;

        float tNorm = totalCount > 1 ? (float)index / (totalCount - 1) : 0.5f;
        float percent = Mathf.Clamp((index + 0.5f) / totalCount + Random.Range(-0.04f, 0.04f), 0.06f, 0.94f);

        SplineSample sample = new SplineSample();
        segment.Evaluate(percent, ref sample);

        Vector2 desired = EvaluatePatternOffset(pattern, tNorm);
        Vector2 clampedOffset = ClampReachableOffset(
            lastOffset,
            desired,
            lateralOffsetRange,
            verticalOffsetRange,
            maxStepLateral,
            maxStepVertical
        );
        lastOffset = clampedOffset;

        Vector3 spawnPosition = sample.position + sample.right * clampedOffset.x + sample.up * clampedOffset.y;

        Transform parent = segment != null ? segment.transform : obstaclesParent;
        Quaternion rotation = Quaternion.LookRotation(sample.forward, sample.up);
        GameObject obstacle = Instantiate(config.prefab, spawnPosition, rotation, parent);
        spawnedObstacles.Add(obstacle);

        ConfigureMovement(obstacle, config, movingChance, speedMin, speedMax);

        var obstacleBase = obstacle.GetComponent<ObstacleBase>();
        if (obstacleBase != null)
            obstacleBase.ResetObstacle();

        if (enableColorRings && segIndex >= 1 && obstacle is not null)
        {
            var ring = obstacle.GetComponent<RingObstacle>();
            if (ring != null)
                ring.ConfigureRingType(SelectRingType());
        }

        if (coinPickupPrefab != null && hasLastRingPos && coinsPerArc > 0 &&
            Vector3.Distance(lastSpawnedRingPosition, spawnPosition) < 95f)
        {
            SpawnCoinArc(lastSpawnedRingPosition, spawnPosition, rotation, parent);
        }

        lastSpawnedRingPosition = spawnPosition;
        hasLastRingPos = true;

        if (enableDebugLogs)
            Debug.Log($"[ObstacleSpawnerSimple] Spawned {config.prefab.name} ({pattern}) at {clampedOffset}");
    }

    private RingObstacle.RingType SelectRingType()
    {
        if (!spawnedHeartThisSegment && ObstacleManager.Instance != null &&
            ObstacleManager.Instance.RemainingLives <= 2 && Random.value < 0.28f)
        {
            spawnedHeartThisSegment = true;
            return RingObstacle.RingType.HeartRestore;
        }

        float roll = Random.value;
        if (roll < 0.58f)
            return RingObstacle.RingType.Standard;
        if (roll < 0.82f)
            return RingObstacle.RingType.TurboWind;
        return RingObstacle.RingType.RiskGold;
    }

    private void SpawnCoinArc(Vector3 startPos, Vector3 endPos, Quaternion orientation, Transform parent)
    {
        for (int c = 0; c < coinsPerArc; c++)
        {
            float t = (c + 1f) / (coinsPerArc + 1f);
            Vector3 arcPos = Vector3.Lerp(startPos, endPos, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
            GameObject coinObj = Instantiate(coinPickupPrefab, arcPos, orientation, parent);
            spawnedObstacles.Add(coinObj);

            var pickup = coinObj.GetComponent<CoinPickup>();
            if (pickup != null)
            {
                pickup.ConfigureArcIndex(c);
                pickup.ResetPickup();
            }
        }
    }

    private Vector2 EvaluatePatternOffset(FlightPattern pattern, float t)
    {
        float midX = (lateralOffsetRange.x + lateralOffsetRange.y) * 0.5f;
        float halfX = (lateralOffsetRange.y - lateralOffsetRange.x) * 0.45f;
        float midY = (verticalOffsetRange.x + verticalOffsetRange.y) * 0.5f;
        float halfY = (verticalOffsetRange.y - verticalOffsetRange.x) * 0.42f;

        switch (pattern)
        {
            case FlightPattern.GentleArc:
                return new Vector2(
                    midX + Mathf.Sin(t * Mathf.PI) * halfX * 0.65f,
                    midY + Mathf.Sin(t * Mathf.PI) * halfY * 0.5f
                );

            case FlightPattern.Slalom:
                return new Vector2(
                    midX + Mathf.Sin(t * Mathf.PI * 2f) * halfX,
                    midY + Random.Range(-0.6f, 0.6f)
                );

            case FlightPattern.ClimbAndDive:
                return new Vector2(
                    midX + Mathf.Cos(t * Mathf.PI) * halfX * 0.5f,
                    midY + Mathf.Sin(t * Mathf.PI * 1.5f) * halfY
                );

            case FlightPattern.CenterGauntlet:
            default:
                return new Vector2(
                    midX + Random.Range(-0.9f, 0.9f),
                    midY + Random.Range(-0.8f, 0.8f)
                );
        }
    }

    /// <summary>
    /// Ensures each spawned ring lies strictly inside reachable player flight bounds and within max consecutive step delta.
    /// </summary>
    public static Vector2 ClampReachableOffset(
        Vector2 previous,
        Vector2 desired,
        Vector2 lateralRange,
        Vector2 verticalRange,
        float maxStepX,
        float maxStepY)
    {
        float minLat = Mathf.Min(lateralRange.x, lateralRange.y);
        float maxLat = Mathf.Max(lateralRange.x, lateralRange.y);
        float minVert = Mathf.Min(verticalRange.x, verticalRange.y);
        float maxVert = Mathf.Max(verticalRange.x, verticalRange.y);

        float prevX = Mathf.Clamp(previous.x, minLat, maxLat);
        float prevY = Mathf.Clamp(previous.y, minVert, maxVert);

        float stepX = Mathf.Max(0f, maxStepX);
        float stepY = Mathf.Max(0f, maxStepY);

        float clampedX = Mathf.Clamp(desired.x, prevX - stepX, prevX + stepX);
        float clampedY = Mathf.Clamp(desired.y, prevY - stepY, prevY + stepY);

        clampedX = Mathf.Clamp(clampedX, minLat, maxLat);
        clampedY = Mathf.Clamp(clampedY, minVert, maxVert);

        return new Vector2(clampedX, clampedY);
    }

    private ObstacleConfig SelectRandomConfig()
    {
        if (totalWeight <= 0f) return null;

        float randomValue = Random.Range(0f, totalWeight);
        float cumulative = 0f;

        foreach (var config in obstacleConfigs)
        {
            if (config == null) continue;
            cumulative += config.spawnWeight;
            if (randomValue <= cumulative)
                return config;
        }

        return obstacleConfigs[0];
    }

    private void ConfigureMovement(
        GameObject obstacle,
        ObstacleConfig config,
        float movingChance,
        float speedMin,
        float speedMax)
    {
        var movement = obstacle.GetComponent<ObstacleMovement>();
        if (movement == null) return;

        bool shouldMove = Random.value < movingChance && Random.value >= config.staticChance;

        if (!shouldMove)
        {
            movement.movementType = ObstacleMovement.MovementType.Static;
        }
        else if (config.possibleMovements != null && config.possibleMovements.Length > 0)
        {
            var chosen = config.possibleMovements[Random.Range(0, config.possibleMovements.Length)];
            movement.movementType = chosen;
        }

        movement.moveDistance = Random.Range(1.8f, 3.6f);
        movement.circularRadius = Random.Range(1.6f, 2.8f);
        movement.moveSpeed = Random.Range(speedMin, speedMax);
        movement.RefreshStartPosition();
    }
}
