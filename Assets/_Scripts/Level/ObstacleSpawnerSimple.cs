using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using Dreamteck.Forever;
using Dreamteck.Splines;

/// <summary>
/// Flow-aware procedural obstacle director that hooks into Dreamteck LevelGenerator events.
/// Generates reachable, rhythmically patterned ring chains, split choice gates, coin arcs,
/// near-miss hazards, drifting sky clouds, glowing crystal clusters, and milestone arches.
/// </summary>
public class ObstacleSpawnerSimple : MonoBehaviour
{
    public enum FlightPattern
    {
        GentleArc = 0,
        Slalom = 1,
        ClimbAndDive = 2,
        CenterGauntlet = 3,
        CorkscrewHelix = 4,
        SkyDiveDrop = 5,
        DoubleWave = 6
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
    public Vector2 lateralOffsetRange = new Vector2(-4.6f, 4.6f);
    public Vector2 verticalOffsetRange = new Vector2(-1.2f, 6.2f);
    public float maxStepLateral = 6.2f;
    public float maxStepVertical = 4.6f;
    [Tooltip("Minimum distance between consecutive ring centers so a stationary bird cannot pass two rings in a row.")]
    public float minStepDistance = 4.2f;
    [Tooltip("Scale multiplier applied to every generated ring (smaller hole = must steer).")]
    public float ringScaleMultiplier = 0.72f;

    [Header("Difficulty Scaling")]
    public bool scaleDifficulty = true;
    public float difficultyScaleRate = 0.1f;

    [Header("Dynamic Pacing")]
    [Tooltip("Plan each segment with FlightPacingDirector (smooth ramp, breathers, adaptive difficulty, pattern bag). " +
             "When off, the legacy three-tier difficulty steps are used.")]
    public bool usePacingDirector = true;
    [SerializeField] private FlightPacingDirector pacing = new FlightPacingDirector();

    [Header("Coin Arcs, Special Rings & Choice Gates")]
    public GameObject coinPickupPrefab;
    public int coinsPerArc = 3;
    public bool enableColorRings = true;
    public bool enableSplitChoiceGates = true;
    public float minRingSpacing = 18f;
    public float splitGateScale = 0.68f;
    public float splitLateralOffset = 4.4f;
    public float splitLowY = 0.2f;
    public float splitHighY = 5.0f;
    public float splitZStagger = 6.5f;

    [Header("Canyon Hazards")]
    public GameObject hazardPrefab;
    public bool enableHazards = true;
    [Range(0f, 1f)] public float hazardSpawnChance = 0.55f;

    [Header("Scenic World Dressing")]
    public GameObject[] cloudPrefabs;
    public GameObject[] scenicCrystalPrefabs;
    public GameObject[] cliffVegetationPrefabs;
    public bool enableScenicProps = true;
    public int cloudsPerSegment = 3;
    public int crystalClustersPerSegment = 4;
    public int cliffPropsPerSegment = 6;
    public bool enableMilestoneArches = true;

    [Header("Scene References")]
    [Tooltip("Scores, lives and Storm Surge for everything this spawner creates.")]
    [SerializeField] private ObstacleManager obstacleManager;
    [Tooltip("The player's collision shape (on Player GFX).")]
    [SerializeField] private FlightHitbox playerHitbox;
    [SerializeField] private CoreMovementController playerMovement;
    [SerializeField] private ImpactFeedbackManager impactFeedback;

    [Header("Hierarchy & Debug")]
    public Transform obstaclesParent;
    [SerializeField] private bool enableDebugLogs = false;

    private readonly List<GameObject> spawnedObstacles = new List<GameObject>();
    private readonly HashSet<LevelSegment> processedSegments = new HashSet<LevelSegment>();
    private Coroutine pollRoutine;
    private float totalWeight = 0f;
    private int segmentsGenerated = 0;
    private int lastPatternIndex = -1;
    private Vector2 lastOffset = new Vector2(0f, 2.5f);
    private Vector3 lastSpawnedRingPosition;
    private bool hasLastRingPos = false;
    private bool spawnedHeartThisSegment = false;
    private SegmentPlan currentPlan;
    private bool hasCurrentPlan;
    private ObstacleManager subscribedManager;

    private GameplayContext gameplay;

    public FlightPacingDirector Pacing => pacing;

    /// <summary>The dependencies handed to every spawned ring, hazard and coin.</summary>
    public GameplayContext Gameplay => gameplay ??= new GameplayContext(obstacleManager, playerHitbox, playerMovement, impactFeedback);

    /// <summary>Sets the scene references (tests and scene setup tools).</summary>
    public void Configure(ObstacleManager manager, FlightHitbox hitbox, CoreMovementController movement, ImpactFeedbackManager impact)
    {
        obstacleManager = manager;
        playerHitbox = hitbox;
        playerMovement = movement;
        impactFeedback = impact;
        gameplay = null;
    }

    private GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent)
    {
        GameObject instance = Instantiate(prefab, position, rotation, parent);
        Gameplay.InjectInto(instance);
        return instance;
    }

    private void OnEnable()
    {
        LevelGenerator.onSegmentCreated += OnSegmentCreated;
        pollRoutine = StartCoroutine(PollSegments());
        pacing.Reset();
        TrySubscribeToResults();
    }

    private void OnDisable()
    {
        LevelGenerator.onSegmentCreated -= OnSegmentCreated;
        if (pollRoutine != null)
        {
            StopCoroutine(pollRoutine);
            pollRoutine = null;
        }

        if (subscribedManager != null)
        {
            subscribedManager.OnObstacleInteraction -= HandleObstacleResult;
            subscribedManager = null;
        }
    }

    private void TrySubscribeToResults()
    {
        if (subscribedManager != null || obstacleManager == null)
            return;
        subscribedManager = obstacleManager;
        subscribedManager.OnObstacleInteraction += HandleObstacleResult;
    }

    private void HandleObstacleResult(ObstacleBase obstacle, bool success)
    {
        // Coins report through the same event; only rings and hazards say anything about flying skill.
        if (obstacle is RingObstacle || obstacle is HazardObstacle)
            pacing.RecordResult(success);
    }

    /// <summary>
    /// Polling the generator's live segment list guarantees every segment is seen once,
    /// including segments built during LevelGenerator.Awake before OnEnable runs.
    /// </summary>
    private IEnumerator PollSegments()
    {
        var wait = new WaitForSecondsRealtime(0.15f);
        while (true)
        {
            TrySubscribeToResults();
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
        PrewarmVfxPools();
    }

    private void PrewarmVfxPools()
    {
        if (ObjectPool.Instance == null)
            return;

        if (obstacleConfigs != null)
        {
            for (int i = 0; i < obstacleConfigs.Length; i++)
            {
                GameObject pref = obstacleConfigs[i]?.prefab;
                if (pref == null) continue;
                RingObstacle ring = pref.GetComponent<RingObstacle>();
                if (ring != null && ring.SuccessVfxPrefab != null)
                {
                    ObjectPool.Instance.WarmPool(ring.SuccessVfxPrefab, 6);
                    break;
                }
            }
        }

        if (coinPickupPrefab != null)
        {
            CoinPickup coin = coinPickupPrefab.GetComponent<CoinPickup>();
            if (coin != null && coin.CollectVfxPrefab != null)
                ObjectPool.Instance.WarmPool(coin.CollectVfxPrefab, 8);
        }

        if (hazardPrefab != null)
        {
            HazardObstacle hazard = hazardPrefab.GetComponent<HazardObstacle>();
            if (hazard != null && hazard.SmashVfxPrefab != null)
                ObjectPool.Instance.WarmPool(hazard.SmashVfxPrefab, 4);
        }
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

        // Hand-authored rings on the segment get the same dependencies as spawned ones.
        Gameplay.InjectInto(segment.gameObject);

        // Dress even the first segment with high clouds & glowing ledge crystals
        if (enableScenicProps)
            SpawnScenicPropsOnSegment(segment, segmentsGenerated);

        if (skipFirstSegment && segmentsGenerated == 0)
        {
            segmentsGenerated++;
            if (enableDebugLogs)
                Debug.Log($"[ObstacleSpawnerSimple] Skipping first curated rings on: {segment.name}");
            return;
        }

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

        int count;
        float movingChance;
        float speedMin;
        float speedMax;
        FlightPattern pattern;
        bool allowSplitThisSegment;
        hasCurrentPlan = false;

        if (usePacingDirector)
        {
            currentPlan = pacing.PlanSegment(segIndex);
            hasCurrentPlan = true;
            count = currentPlan.ringCount;
            movingChance = currentPlan.movingChance;
            speedMin = currentPlan.moveSpeedMin;
            speedMax = currentPlan.moveSpeedMax;
            pattern = currentPlan.pattern;
            allowSplitThisSegment = enableSplitChoiceGates && count >= 4 && Random.value < currentPlan.splitGateChance;

            if (enableDebugLogs)
                Debug.Log($"[ObstacleSpawnerSimple] Segment {segIndex}: {(currentPlan.isBreather ? "BREATHER " : "")}{pattern} " +
                          $"d={currentPlan.difficulty:F2} perf={pacing.PerformanceScore:F2} rings={count} scale={currentPlan.ringScale:F2}");
        }
        else if (!scaleDifficulty || segIndex <= 1)
        {
            count = Random.Range(3, 5);
            movingChance = 0f;
            speedMin = 1.2f;
            speedMax = 1.8f;
            pattern = FlightPattern.GentleArc;
            allowSplitThisSegment = false;
        }
        else if (segIndex <= 4)
        {
            count = Random.Range(minObstaclesPerSegment, Mathf.Min(maxObstaclesPerSegment, 5) + 1);
            movingChance = 0.35f;
            speedMin = 1.5f;
            speedMax = 2.4f;
            FlightPattern[] midPatterns =
            {
                FlightPattern.GentleArc,
                FlightPattern.Slalom,
                FlightPattern.ClimbAndDive,
                FlightPattern.SkyDiveDrop
            };
            pattern = midPatterns[segIndex % midPatterns.Length];
            allowSplitThisSegment = enableSplitChoiceGates && segIndex >= 3 && count >= 4 && Random.value < 0.50f;
        }
        else
        {
            count = Random.Range(Mathf.Max(minObstaclesPerSegment, 5), maxObstaclesPerSegment + 1);
            movingChance = 0.55f;
            float extra = Mathf.Min((segIndex - 5) * difficultyScaleRate, 0.8f);
            speedMin = 1.8f + extra;
            speedMax = 2.8f + extra;

            int patternCount = 7;
            int pick = Random.Range(0, patternCount);
            if (pick == lastPatternIndex)
                pick = (pick + 1 + Random.Range(0, patternCount - 1)) % patternCount;
            pattern = (FlightPattern)pick;
            allowSplitThisSegment = enableSplitChoiceGates && segIndex >= 3 && count >= 4 && Random.value < 0.50f;
        }

        lastPatternIndex = (int)pattern;

        int splitIndex = allowSplitThisSegment ? count / 2 : -1;

        for (int i = 0; i < count; i++)
        {
            if (i == splitIndex)
                SpawnSplitChoiceGate(segment, i, count, movingChance, speedMin, speedMax);
            else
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

        Vector2 desired = EvaluatePatternOffset(pattern, tNorm, lateralOffsetRange, verticalOffsetRange);
        if (pattern == FlightPattern.CenterGauntlet || pattern == FlightPattern.Slalom)
            desired += new Vector2(Random.Range(-0.55f, 0.55f), Random.Range(-0.45f, 0.45f));

        Vector2 clampedOffset = EnforceMinimumStep(
            lastOffset,
            desired,
            lateralOffsetRange,
            verticalOffsetRange,
            hasCurrentPlan ? currentPlan.minStepDistance : minStepDistance,
            maxStepLateral,
            maxStepVertical
        );
        lastOffset = clampedOffset;

        Vector3 spawnPosition = sample.position + sample.right * clampedOffset.x + sample.up * clampedOffset.y;

        if (hasLastRingPos && (spawnPosition - lastSpawnedRingPosition).sqrMagnitude < minRingSpacing * minRingSpacing)
            return;

        Transform parent = segment != null ? segment.transform : obstaclesParent;
        Quaternion rotation = Quaternion.LookRotation(sample.forward, sample.up);
        GameObject obstacle = Spawn(config.prefab, spawnPosition, rotation, parent);
        spawnedObstacles.Add(obstacle);

        ConfigureMovement(obstacle, config, movingChance, speedMin, speedMax);

        var obstacleBase = obstacle.GetComponent<ObstacleBase>();
        if (obstacleBase != null)
            obstacleBase.ResetObstacle();

        if (obstacle != null)
        {
            var ring = obstacle.GetComponent<RingObstacle>();
            if (ring != null)
            {
                RingObstacle.RingType type = (enableColorRings && segIndex >= 1)
                    ? SelectRingType(hasCurrentPlan ? currentPlan.specialRingChance : 0.42f)
                    : RingObstacle.RingType.Standard;
                ring.ConfigureRingType(type, hasCurrentPlan ? currentPlan.ringScale : ringScaleMultiplier);
            }
        }

        if (coinPickupPrefab != null && hasLastRingPos && coinsPerArc > 0 &&
            (lastSpawnedRingPosition - spawnPosition).sqrMagnitude < 95f * 95f)
        {
            int arcCoins = hasCurrentPlan && currentPlan.isBreather ? coinsPerArc + 2 : coinsPerArc;
            SpawnCoinArc(lastSpawnedRingPosition, spawnPosition, rotation, parent, arcCoins);
        }

        float hazardChance = hasCurrentPlan ? currentPlan.hazardChance : (segIndex >= 2 ? hazardSpawnChance : 0f);
        if (enableHazards && hazardPrefab != null && hasLastRingPos && hazardChance > 0f)
        {
            float distSq = (lastSpawnedRingPosition - spawnPosition).sqrMagnitude;
            if (distSq >= 36f * 36f && distSq <= 95f * 95f && Random.value < hazardChance)
            {
                SpawnHazardBetween(lastSpawnedRingPosition, spawnPosition, sample, rotation, parent);
            }
        }

        lastSpawnedRingPosition = spawnPosition;
        hasLastRingPos = true;

        if (enableDebugLogs)
            Debug.Log($"[ObstacleSpawnerSimple] Spawned {config.prefab.name} ({pattern}) at {clampedOffset}");
    }

    /// <summary>
    /// Spawns a side-by-side diagonal risk/reward gate with guaranteed outer-rim clearance:
    /// Safe Standard/Turbo ring on one side, higher-value violet RiskGold ring diagonally opposite.
    /// </summary>
    private void SpawnSplitChoiceGate(
        LevelSegment segment,
        int index,
        int totalCount,
        float movingChance,
        float speedMin,
        float speedMax)
    {
        ObstacleConfig config = SelectRandomConfig();
        if (config == null || config.prefab == null) return;

        float percent = Mathf.Clamp((index + 0.5f) / totalCount, 0.10f, 0.90f);
        SplineSample sample = new SplineSample();
        segment.Evaluate(percent, ref sample);

        ComputeSplitGateOffsets(
            splitLateralOffset,
            splitLowY,
            splitHighY,
            Random.value < 0.5f,
            out Vector2 safeOffset,
            out Vector2 riskOffset
        );

        Vector3 safePos = sample.position + sample.right * safeOffset.x + sample.up * safeOffset.y - sample.forward * (splitZStagger * 0.5f);
        Vector3 riskPos = sample.position + sample.right * riskOffset.x + sample.up * riskOffset.y + sample.forward * (splitZStagger * 0.5f);

        if (hasLastRingPos &&
            ((safePos - lastSpawnedRingPosition).sqrMagnitude < minRingSpacing * minRingSpacing ||
             (riskPos - lastSpawnedRingPosition).sqrMagnitude < minRingSpacing * minRingSpacing))
        {
            return;
        }

        Transform parent = segment != null ? segment.transform : obstaclesParent;
        Quaternion rotation = Quaternion.LookRotation(sample.forward, sample.up);

        GameObject safeRingObj = Spawn(config.prefab, safePos, rotation, parent);
        spawnedObstacles.Add(safeRingObj);
        ConfigureMovement(safeRingObj, config, 0f, speedMin, speedMax);
        safeRingObj.GetComponent<ObstacleBase>()?.ResetObstacle();
        safeRingObj.GetComponent<RingObstacle>()?.ConfigureRingType(
            Random.value < 0.5f ? RingObstacle.RingType.TurboWind : RingObstacle.RingType.Standard,
            splitGateScale);

        GameObject riskRingObj = Spawn(config.prefab, riskPos, rotation, parent);
        spawnedObstacles.Add(riskRingObj);
        ConfigureMovement(riskRingObj, config, 0f, speedMin, speedMax);
        riskRingObj.GetComponent<ObstacleBase>()?.ResetObstacle();
        riskRingObj.GetComponent<RingObstacle>()?.ConfigureRingType(
            RingObstacle.RingType.RiskGold,
            splitGateScale);

        if (coinPickupPrefab != null && hasLastRingPos && coinsPerArc > 0 &&
            (lastSpawnedRingPosition - safePos).sqrMagnitude < 95f * 95f)
        {
            SpawnCoinArc(lastSpawnedRingPosition, safePos, rotation, parent, coinsPerArc);
        }

        lastOffset = safeOffset;
        lastSpawnedRingPosition = safePos;
        hasLastRingPos = true;
    }

    public static void ComputeSplitGateOffsets(
        float latOffset,
        float lowY,
        float highY,
        bool swapSides,
        out Vector2 safeOffset,
        out Vector2 riskOffset)
    {
        float xMag = Mathf.Max(3.6f, Mathf.Abs(latOffset));
        float safeX = swapSides ? xMag : -xMag;
        float riskX = -safeX;
        safeOffset = new Vector2(safeX, lowY);
        riskOffset = new Vector2(riskX, highY);
    }

    public static bool AreRingsSeparated(Vector3 a, float outerRadiusA, Vector3 b, float outerRadiusB, float minClearance = 1.5f)
    {
        float required = Mathf.Max(0f, outerRadiusA) + Mathf.Max(0f, outerRadiusB) + Mathf.Max(0f, minClearance);
        return (a - b).sqrMagnitude >= required * required;
    }

    private void SpawnScenicPropsOnSegment(LevelSegment segment, int segIndex)
    {
        Transform parent = segment.transform;

        // 1. Drifting high-altitude stylized sky clouds (zero colliders)
        if (cloudPrefabs != null && cloudPrefabs.Length > 0 && cloudsPerSegment > 0)
        {
            for (int c = 0; c < cloudsPerSegment; c++)
            {
                GameObject cloudPrefab = cloudPrefabs[Random.Range(0, cloudPrefabs.Length)];
                if (cloudPrefab == null) continue;

                float percent = Mathf.Lerp(0.14f, 0.88f, (c + 0.5f) / cloudsPerSegment);
                SplineSample sample = new SplineSample();
                segment.Evaluate(percent, ref sample);

                float side = ((c + segIndex) % 2 == 0 ? 1f : -1f) * Random.Range(16f, 36f);
                float height = Random.Range(24f, 40f);
                Vector3 pos = sample.position + sample.right * side + sample.up * height;
                Quaternion rot = Quaternion.Euler(Random.Range(-6f, 6f), Random.Range(0f, 360f), Random.Range(-5f, 5f));

                GameObject cloud = Instantiate(cloudPrefab, pos, rot, parent);
                float scale = Random.Range(0.95f, 1.85f);
                cloud.transform.localScale = Vector3.one * scale;
            }
        }

        // 2. Glowing canyon crystal clusters on left/right ledges (zero colliders)
        if (scenicCrystalPrefabs != null && scenicCrystalPrefabs.Length > 0 && crystalClustersPerSegment > 0)
        {
            for (int k = 0; k < crystalClustersPerSegment; k++)
            {
                GameObject crystalPrefab = scenicCrystalPrefabs[Random.Range(0, scenicCrystalPrefabs.Length)];
                if (crystalPrefab == null) continue;

                float percent = Mathf.Lerp(0.10f, 0.90f, (k + 0.5f) / crystalClustersPerSegment);
                SplineSample sample = new SplineSample();
                segment.Evaluate(percent, ref sample);

                float sideSign = (k + segIndex) % 2 == 0 ? -1f : 1f;
                float sideDist = Random.Range(14.5f, 22f) * sideSign;
                float height = Random.Range(-6f, 9f);

                Vector3 pos = sample.position + sample.right * sideDist + sample.up * height;
                Quaternion baseRot = Quaternion.LookRotation(sample.forward, sample.up);
                Quaternion tilt = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), sideSign * 22f);

                GameObject crystal = Instantiate(crystalPrefab, pos, baseRot * tilt, parent);
                crystal.transform.localScale = Vector3.one * Random.Range(3.6f, 6.2f);
            }
        }

        // 3. Milestone Crystal Arch Gate every 3rd segment framing entrance to the next setpiece
        if (enableMilestoneArches && scenicCrystalPrefabs != null && scenicCrystalPrefabs.Length > 0 &&
            segIndex >= 2 && segIndex % 3 == 0)
        {
            GameObject archCrystal = scenicCrystalPrefabs[(segIndex / 3) % scenicCrystalPrefabs.Length];
            if (archCrystal != null)
            {
                SplineSample sample = new SplineSample();
                segment.Evaluate(0.08f, ref sample);
                Quaternion forwardRot = Quaternion.LookRotation(sample.forward, sample.up);

                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 archPos = sample.position + sample.right * (side * 12.5f) - sample.up * 3.5f;
                    Quaternion archRot = forwardRot * Quaternion.Euler(0f, 0f, side * 26f);
                    GameObject pillar = Instantiate(archCrystal, archPos, archRot, parent);
                    pillar.transform.localScale = Vector3.one * 8.5f;
                }
            }
        }

        // 4. Procedural cliff-side vegetation & boulders along left/right canyon ledges
        if (cliffVegetationPrefabs != null && cliffVegetationPrefabs.Length > 0 && cliffPropsPerSegment > 0)
        {
            for (int v = 0; v < cliffPropsPerSegment; v++)
            {
                GameObject vegPrefab = cliffVegetationPrefabs[Random.Range(0, cliffVegetationPrefabs.Length)];
                if (vegPrefab == null) continue;

                float percent = Mathf.Clamp(Mathf.Lerp(0.08f, 0.92f, (v + 0.5f) / cliffPropsPerSegment) + Random.Range(-0.05f, 0.05f), 0.05f, 0.95f);
                SplineSample sample = new SplineSample();
                segment.Evaluate(percent, ref sample);

                float sideSign = (v + segIndex) % 2 == 0 ? -1f : 1f;
                float sideDist = Random.Range(16.5f, 24.0f) * sideSign;
                float height = Random.Range(-4.0f, 14.0f);

                Vector3 pos = sample.position + sample.right * sideDist + sample.up * height;
                Quaternion rot = Quaternion.Euler(Random.Range(-4f, 4f), Random.Range(0f, 360f), Random.Range(-4f, 4f));
                GameObject prop = Instantiate(vegPrefab, pos, rot, parent);
                prop.transform.localScale = vegPrefab.transform.localScale * Random.Range(0.85f, 1.45f);
            }
        }
    }

    private void SpawnHazardBetween(Vector3 startPos, Vector3 endPos, SplineSample sample, Quaternion orientation, Transform parent)
    {
        Vector3 mid = Vector3.Lerp(startPos, endPos, 0.5f);
        // Sit on the straight line between rings so flying without steering runs into the spire.
        float sideSign = Random.value < 0.5f ? -1f : 1f;
        float lateralOffset = sideSign * Random.Range(0.6f, 1.6f);
        Vector3 hazardPos = mid + sample.right * lateralOffset + sample.up * Random.Range(-0.4f, 0.5f);

        GameObject hazard = Spawn(hazardPrefab, hazardPos, orientation, parent);
        spawnedObstacles.Add(hazard);

        var obs = hazard.GetComponent<ObstacleBase>();
        if (obs != null)
            obs.ResetObstacle();
    }

    /// <param name="specialChance">Chance (0..1) that a ring is Turbo/Gold instead of Standard.</param>
    private RingObstacle.RingType SelectRingType(float specialChance)
    {
        if (!spawnedHeartThisSegment && obstacleManager != null &&
            obstacleManager.RemainingLives <= 2 && Random.value < 0.28f)
        {
            spawnedHeartThisSegment = true;
            return RingObstacle.RingType.HeartRestore;
        }

        float roll = Random.value;
        float standardShare = 1f - Mathf.Clamp01(specialChance);
        if (roll < standardShare)
            return RingObstacle.RingType.Standard;
        // Of the special rings, ~57% Turbo and ~43% Gold.
        return roll < standardShare + Mathf.Clamp01(specialChance) * 0.57f
            ? RingObstacle.RingType.TurboWind
            : RingObstacle.RingType.RiskGold;
    }

    private void SpawnCoinArc(Vector3 startPos, Vector3 endPos, Quaternion orientation, Transform parent, int coinCount)
    {
        for (int c = 0; c < coinCount; c++)
        {
            float t = (c + 1f) / (coinCount + 1f);
            Vector3 arcPos = Vector3.Lerp(startPos, endPos, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 0.8f);
            GameObject coinObj = Spawn(coinPickupPrefab, arcPos, orientation, parent);
            spawnedObstacles.Add(coinObj);

            var pickup = coinObj.GetComponent<CoinPickup>();
            if (pickup != null)
            {
                pickup.ConfigureArcIndex(c);
                pickup.ResetPickup();
            }
        }
    }

    /// <summary>
    /// Evaluates deterministic target (lateral, vertical) offset for any aerial FlightPattern.
    /// </summary>
    public static Vector2 EvaluatePatternOffset(
        FlightPattern pattern,
        float t,
        Vector2 lateralRange,
        Vector2 verticalRange)
    {
        t = Mathf.Clamp01(t);
        float midX = (lateralRange.x + lateralRange.y) * 0.5f;
        float halfX = (lateralRange.y - lateralRange.x) * 0.45f;
        float midY = (verticalRange.x + verticalRange.y) * 0.5f;
        float halfY = (verticalRange.y - verticalRange.x) * 0.42f;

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
                    midY + Mathf.Cos(t * Mathf.PI) * halfY * 0.25f
                );

            case FlightPattern.ClimbAndDive:
                return new Vector2(
                    midX + Mathf.Cos(t * Mathf.PI) * halfX * 0.5f,
                    midY + Mathf.Sin(t * Mathf.PI * 1.5f) * halfY
                );

            case FlightPattern.CorkscrewHelix:
                return new Vector2(
                    midX + Mathf.Cos(t * Mathf.PI * 2f) * halfX * 0.85f,
                    midY + Mathf.Sin(t * Mathf.PI * 2f) * halfY * 0.85f
                );

            case FlightPattern.SkyDiveDrop:
                return new Vector2(
                    midX + Mathf.Sin(t * Mathf.PI) * halfX * 0.60f,
                    Mathf.Lerp(midY + halfY * 0.95f, midY - halfY * 0.75f, t)
                );

            case FlightPattern.DoubleWave:
                return new Vector2(
                    midX + Mathf.Sin(t * Mathf.PI * 3f) * halfX * 0.90f,
                    midY + Mathf.Cos(t * Mathf.PI * 2f) * halfY * 0.65f
                );

            case FlightPattern.CenterGauntlet:
            default:
            {
                // Alternate between opposite corners of the flight box so a stationary bird cannot pass.
                int step = Mathf.RoundToInt(t * 4f);
                float sx = (step & 1) == 0 ? -1f : 1f;
                float sy = ((step >> 1) & 1) == 0 ? 1f : -1f;
                return new Vector2(midX + sx * halfX * 0.85f, midY + sy * halfY * 0.70f);
            }
        }
    }

    /// <summary>
    /// Like ClampReachableOffset, but guarantees consecutive ring centers are at least minStep apart
    /// (so one idle bird position can never pass two rings in a row) while staying inside bounds and max step.
    /// </summary>
    public static Vector2 EnforceMinimumStep(
        Vector2 previous,
        Vector2 desired,
        Vector2 lateralRange,
        Vector2 verticalRange,
        float minStep,
        float maxStepX,
        float maxStepY)
    {
        Vector2 result = ClampReachableOffset(previous, desired, lateralRange, verticalRange, maxStepX, maxStepY);
        if (minStep <= 0f || (result - previous).magnitude >= minStep)
            return result;

        Vector2 dir = desired - previous;
        if (dir.sqrMagnitude < 0.0001f)
            dir = new Vector2(previous.x >= 0f ? -1f : 1f, 0.35f);
        dir.Normalize();

        // Try the preferred direction, then mirrored / perpendicular alternatives until one satisfies minStep.
        // (Computed per index instead of a temporary array: this runs for every spawned ring.)
        Vector2 best = result;
        float bestDist = (result - previous).magnitude;
        for (int i = 0; i < 6; i++)
        {
            Vector2 candidate;
            switch (i)
            {
                case 0: candidate = dir; break;
                case 1: candidate = new Vector2(-dir.x, dir.y); break;
                case 2: candidate = new Vector2(dir.x, -dir.y); break;
                case 3: candidate = new Vector2(-dir.x, -dir.y); break;
                case 4: candidate = new Vector2(-dir.y, dir.x); break;
                default: candidate = new Vector2(dir.y, -dir.x); break;
            }

            Vector2 c = ClampReachableOffset(previous, previous + candidate * (minStep * 1.15f),
                lateralRange, verticalRange, maxStepX, maxStepY);
            float d = (c - previous).magnitude;
            if (d >= minStep)
                return c;
            if (d > bestDist)
            {
                bestDist = d;
                best = c;
            }
        }
        return best;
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
