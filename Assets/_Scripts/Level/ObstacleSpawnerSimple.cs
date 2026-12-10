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
    public int minObstaclesPerSegment = 4;
    public int maxObstaclesPerSegment = 6;
    public Vector2 lateralOffsetRange = new Vector2(-3.5f, 3.5f);
    public Vector2 verticalOffsetRange = new Vector2(-0.5f, 5.5f);
    public float maxStepLateral = 4.5f;
    public float maxStepVertical = 3.0f;

    [Header("Difficulty Scaling")]
    public bool scaleDifficulty = true;
    public float difficultyScaleRate = 0.1f;

    [Header("Hierarchy & Debug")]
    public Transform obstaclesParent;
    [SerializeField] private bool enableDebugLogs = false;

    private readonly List<GameObject> spawnedObstacles = new List<GameObject>();
    private float totalWeight = 0f;
    private int segmentsGenerated = 0;
    private Vector2 lastOffset = new Vector2(0f, 2.5f);

    private void OnEnable()
    {
        LevelGenerator.onSegmentCreated += OnSegmentCreated;
    }

    private void OnDisable()
    {
        LevelGenerator.onSegmentCreated -= OnSegmentCreated;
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
        if (!enableAutomaticSpawning || segment == null)
            return;

        if (skipFirstSegment && segmentsGenerated == 0)
        {
            segmentsGenerated++;
            if (enableDebugLogs)
                Debug.Log($"[ObstacleSpawnerSimple] Skipping first curated segment: {segment.name}");
            return;
        }

        StartCoroutine(SpawnObstaclesWhenReady(segment));
    }

    private IEnumerator SpawnObstaclesWhenReady(LevelSegment segment)
    {
        int maxFrames = 60;
        while (maxFrames-- > 0)
        {
            if (segment == null) yield break;

            if (segment.path != null &&
                segment.path.spline != null &&
                segment.path.spline.points != null &&
                segment.path.spline.points.Length >= 2)
            {
                break;
            }
            yield return null;
        }

        if (segment == null || segment.path == null || segment.path.spline == null ||
            segment.path.spline.points == null || segment.path.spline.points.Length < 2)
        {
            if (enableDebugLogs)
                Debug.LogWarning($"[ObstacleSpawnerSimple] Segment path not ready after waiting");
            yield break;
        }

        if (obstacleConfigs == null || obstacleConfigs.Length == 0)
        {
            Debug.LogWarning("[ObstacleSpawnerSimple] No obstacle configs defined!");
            yield break;
        }

        if (totalWeight <= 0f)
        {
            CalculateTotalWeight();
            if (totalWeight <= 0f)
                yield break;
        }

        SpawnObstaclesOnSegment(segment, segmentsGenerated);
        segmentsGenerated++;
    }

    private void SpawnObstaclesOnSegment(LevelSegment segment, int segIndex)
    {
        spawnedObstacles.RemoveAll(item => item == null);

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

        Spline spline = segment.path.spline;
        for (int i = 0; i < count; i++)
        {
            SpawnSingleObstacle(segment, spline, i, count, pattern, movingChance, speedMin, speedMax);
        }
    }

    private void SpawnSingleObstacle(
        LevelSegment segment,
        Spline spline,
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
        spline.Evaluate(percent, ref sample);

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

        if (enableDebugLogs)
            Debug.Log($"[ObstacleSpawnerSimple] Spawned {config.prefab.name} ({pattern}) at {clampedOffset}");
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
