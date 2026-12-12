using UnityEngine;

/// <summary>
/// Singleton manager tracking obstacle interactions, combos, Storm Surge Fever Mode, shields, coins, and bird perks.
/// </summary>
public class ObstacleManager : MonoBehaviour
{
    public static ObstacleManager Instance { get; private set; }

    private static readonly int[] PentatonicSemitones = { 0, 2, 4, 7, 9, 12, 14, 16, 19 };

    [Header("Stats")]
    [SerializeField] private int totalObstaclesPassed = 0;
    [SerializeField] private int successfulPasses = 0;
    [SerializeField] private int failedPasses = 0;
    [SerializeField] private int currentScore = 0;

    [Header("Events")]
    public System.Action<int> OnScoreChanged;
    public System.Action<ObstacleBase, bool> OnObstacleInteraction;
    public System.Action<ObstacleBase, int> OnPerfectPass;
    public System.Action OnGameOver;
    public System.Action<float, bool> OnStormChargeChanged;
    public System.Action<bool> OnStormSurgeChanged;
    public System.Action<bool> OnShieldChanged;
    public System.Action<int, int> OnLivesChanged;
    public System.Action<int> OnCoinsChanged;
    public System.Action<string, Color> OnSpecialCallout;
    public System.Action<int> OnNearMiss;
    public System.Action<int> OnHazardSmashed;

    [Header("Combo System")]
    [Tooltip("Enable combo multiplier for consecutive successes")]
    public bool useComboSystem = true;

    [Tooltip("Consecutive successes before combo starts")]
    public int comboThreshold = 3;

    [Tooltip("Maximum combo multiplier")]
    public float maxComboMultiplier = 5f;

    [Header("Storm Surge (Fever Mode)")]
    [SerializeField] private float stormSurgeDuration = 5.5f;
    [SerializeField] private float chargePerRing = 0.14f;
    [SerializeField] private float perfectChargeBonus = 0.08f;
    [SerializeField] private float surgeScoreMultiplier = 2f;
    [SerializeField] private AudioClip stormSurgeStartSound;
    [SerializeField] private AudioClip shieldBreakSound;
    [SerializeField] private AudioClip heartRestoreSound;

    [Header("Game Over System")]
    [Tooltip("Maximum allowed failures before game over")]
    public int maxFailures = 5;

    [Tooltip("Enable game over system")]
    public bool useGameOverSystem = true;

    [Tooltip("Brief invulnerability window after taking damage or shield break")]
    [SerializeField] private float damageGraceDuration = 1.1f;
    public bool enableDamageGracePeriod = true;

    [Header("Onboarding")]
    [Tooltip("Failures forgiven (no heart lost) at the very start of a run, while the player learns to steer.")]
    [SerializeField, Min(0)] private int warmupForgivenFailures = 2;
    [Tooltip("Forgiveness only applies to the first N obstacles of a run.")]
    [SerializeField, Min(0)] private int warmupObstacleCount = 4;
    private int warmupFailuresForgiven;

    /// <summary>
    /// True while a failure should be forgiven as part of the run's warm-up.
    /// </summary>
    public static bool ShouldForgiveWarmupFailure(int obstaclesSoFar, int forgivenSoFar, int warmupObstacles, int maxForgiven)
    {
        return obstaclesSoFar <= warmupObstacles && forgivenSoFar < maxForgiven;
    }

    [Header("Rewards & Debug")]
    [Tooltip("Coins awarded per successful obstacle pass")]
    [SerializeField] private int coinsPerObstacle = 1;
    [SerializeField] private bool enableDebugLogs = false;

    public bool IsGameOver { get; private set; }
    public int ConsecutiveSuccesses => consecutiveSuccesses;
    public int RemainingLives => Mathf.Max(0, maxFailures - failedPasses);
    public int MaxFailures => maxFailures;
    public int SessionCoinsEarned { get; private set; }
    public float StormCharge { get; private set; }
    public bool IsStormSurgeActive { get; private set; }
    public bool HasStormShield { get; private set; }
    public BirdPerkType ActiveBirdPerk { get; private set; } = BirdPerkType.None;
    public bool IsStormWeatherActive => currentScore >= 2000 || IsStormSurgeActive;
    public int ActiveLivesCapacity => maxFailures;
    public int SessionNearMisses { get; private set; }
    public int SessionHazardsSmashed { get; private set; }

    private int consecutiveSuccesses = 0;
    private float currentComboMultiplier = 1f;
    private int baseMaxFailures = -1;
    private float surgeTimer = 0f;
    private float activeSurgeDuration = 5.5f;
    private float invulnerableUntil = -10f;

    public static bool IsInDamageGracePeriod(float currentTime, float invulnerableUntilTime)
    {
        return currentTime < invulnerableUntilTime;
    }

    public static float GetPentatonicPitch(int step)
    {
        int clamped = Mathf.Clamp(step, 0, PentatonicSemitones.Length - 1);
        return Mathf.Pow(2f, PentatonicSemitones[clamped] / 12f);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        baseMaxFailures = maxFailures;
    }

    /// <summary>
    /// Ensure ObstacleManager exists even if not in scene
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureInstance()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == SceneNames.MAIN_MENU)
            return;

        if (Instance == null)
        {
            GameObject managerObj = new GameObject("ObstacleManager (Auto-Created)");
            managerObj.AddComponent<ObstacleManager>();
        }
    }

    private void Start()
    {
        if (baseMaxFailures <= 0)
            baseMaxFailures = maxFailures;

        ApplyActiveBirdPerk();
        OnLivesChanged?.Invoke(RemainingLives, maxFailures);
        OnShieldChanged?.Invoke(HasStormShield);
        OnStormChargeChanged?.Invoke(StormCharge, IsStormSurgeActive);
        OnCoinsChanged?.Invoke(SessionCoinsEarned);
    }

    private void Update()
    {
        if (!IsStormSurgeActive || IsGameOver || Time.deltaTime <= 0f)
            return;

        surgeTimer -= Time.deltaTime;
        if (surgeTimer <= 0f)
        {
            IsStormSurgeActive = false;
            surgeTimer = 0f;
            StormCharge = 0f;
            OnStormSurgeChanged?.Invoke(false);
            OnStormChargeChanged?.Invoke(0f, false);
        }
        else
        {
            StormCharge = Mathf.Clamp01(surgeTimer / Mathf.Max(activeSurgeDuration, 0.01f));
            OnStormChargeChanged?.Invoke(StormCharge, true);
        }
    }

    public void ApplyActiveBirdPerk()
    {
        BirdVisualLoader loader = FindFirstObjectByType<BirdVisualLoader>(FindObjectsInactive.Include);
        BirdPerkType perk = (loader != null && loader.ActiveBird != null)
            ? loader.ActiveBird.perkType
            : BirdPerkType.None;
        ApplyBirdPerk(perk);
    }

    public void ApplyBirdPerk(BirdPerkType perk)
    {
        if (baseMaxFailures <= 0)
            baseMaxFailures = maxFailures;

        ActiveBirdPerk = perk;
        maxFailures = baseMaxFailures + (ActiveBirdPerk == BirdPerkType.ExtraHeart ? 1 : 0);
        HasStormShield = ActiveBirdPerk == BirdPerkType.StartWithShield;
    }

    /// <summary>
    /// Called when player passes through an obstacle
    /// </summary>
    public void OnObstaclePassed(ObstacleBase obstacle, bool success)
    {
        OnObstaclePassed(obstacle, success, false, 0, 1f);
    }

    /// <summary>
    /// Called when player passes through an obstacle with optional center-perfect bonus
    /// </summary>
    public void OnObstaclePassed(ObstacleBase obstacle, bool success, bool isPerfect)
    {
        OnObstaclePassed(obstacle, success, isPerfect, 0, 1f);
    }

    /// <summary>
    /// Called when player passes through an obstacle with optional center-perfect bonus, extra coins, and surge charge scale.
    /// </summary>
    public void OnObstaclePassed(ObstacleBase obstacle, bool success, bool isPerfect, int bonusCoins, float chargeScale)
    {
        totalObstaclesPassed++;

        if (success)
        {
            HandleSuccess(obstacle, isPerfect, bonusCoins, chargeScale);
        }
        else if (!HandleFailure(obstacle))
        {
            // Absorbed by the damage grace window: no life lost, so no stumble/damage feedback either.
            return;
        }

        OnObstacleInteraction?.Invoke(obstacle, success);
    }

    private void HandleSuccess(ObstacleBase obstacle, bool isPerfect, int bonusCoins, float chargeScale)
    {
        successfulPasses++;
        consecutiveSuccesses++;

        if (useComboSystem && consecutiveSuccesses >= comboThreshold)
        {
            currentComboMultiplier = Mathf.Min(
                1f + (consecutiveSuccesses - comboThreshold) * 0.5f,
                maxComboMultiplier
            );
        }

        int basePoints = obstacle != null ? obstacle.pointValue : 10;
        float perfectBonus = isPerfect ? 1.5f : 1f;
        float surgeMult = IsStormSurgeActive ? surgeScoreMultiplier : 1f;
        float nightOwlMult = (ActiveBirdPerk == BirdPerkType.StormScoreMaster && IsStormWeatherActive) ? 2f : 1f;

        int earnedPoints = Mathf.RoundToInt(basePoints * currentComboMultiplier * perfectBonus * surgeMult * nightOwlMult);
        AddScore(earnedPoints);

        int coinsAwarded = coinsPerObstacle + (isPerfect ? 1 : 0) + Mathf.Max(0, bonusCoins);
        if (coinsAwarded > 0)
        {
            SessionCoinsEarned += coinsAwarded;
            CustomizationManager.AddCoins(coinsAwarded);
            OnCoinsChanged?.Invoke(SessionCoinsEarned);
        }

        if (!IsStormSurgeActive)
        {
            float chargeDelta = (chargePerRing + (isPerfect ? perfectChargeBonus : 0f)) * Mathf.Max(0f, chargeScale);
            if (ActiveBirdPerk == BirdPerkType.FasterSurgeCharge)
                chargeDelta *= 1.35f;
            AddStormCharge(chargeDelta);
        }

        if (isPerfect)
        {
            OnPerfectPass?.Invoke(obstacle, earnedPoints);
        }

        if (enableDebugLogs)
            Debug.Log($"✓ Obstacle passed! +{earnedPoints} pts (x{currentComboMultiplier:F1} combo, perfect={isPerfect}, surge={IsStormSurgeActive})");
    }

    /// <summary>
    /// Applies a failure. Returns false when the hit was absorbed by the damage grace window,
    /// in which case no failure feedback (stumble, HUD damage) should be raised.
    /// </summary>
    private bool HandleFailure(ObstacleBase obstacle)
    {
        if (Application.isPlaying && enableDamageGracePeriod && IsInDamageGracePeriod(Time.time, invulnerableUntil))
            return false;

        if (Application.isPlaying && ShouldForgiveWarmupFailure(totalObstaclesPassed, warmupFailuresForgiven, warmupObstacleCount, warmupForgivenFailures))
        {
            warmupFailuresForgiven++;
            consecutiveSuccesses = 0;
            currentComboMultiplier = 1f;
            TriggerSpecialCallout("STEER THROUGH THE RINGS!", new Color(0.45f, 0.92f, 1f, 1f));
            return false;
        }

        if (HasStormShield)
        {
            HasStormShield = false;
            invulnerableUntil = Time.time + damageGraceDuration;
            OnShieldChanged?.Invoke(false);
            if (shieldBreakSound != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFX(shieldBreakSound);
            TriggerSpecialCallout("SHIELD SAVED!", new Color(0.27f, 0.94f, 1f, 1f));
            return true;
        }

        invulnerableUntil = Time.time + damageGraceDuration;
        failedPasses++;
        consecutiveSuccesses = 0;
        currentComboMultiplier = 1f;
        OnLivesChanged?.Invoke(RemainingLives, maxFailures);

        if (enableDebugLogs)
            Debug.Log($"✗ Obstacle missed! ({failedPasses}/{maxFailures} failures)");

        if (useGameOverSystem && failedPasses >= maxFailures)
        {
            TriggerGameOver();
        }
        return true;
    }

    public void AddStormCharge(float amount)
    {
        if (IsStormSurgeActive || amount <= 0f)
            return;

        StormCharge = Mathf.Clamp01(StormCharge + amount);
        if (StormCharge >= 1f)
        {
            ActivateStormSurge();
        }
        else
        {
            OnStormChargeChanged?.Invoke(StormCharge, false);
        }
    }

    private void ActivateStormSurge()
    {
        IsStormSurgeActive = true;
        activeSurgeDuration = stormSurgeDuration * (ActiveBirdPerk == BirdPerkType.LongerSurge ? 1.25f : 1f);
        surgeTimer = activeSurgeDuration;
        StormCharge = 1f;

        if (stormSurgeStartSound != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(stormSurgeStartSound);

        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateMedium();

        OnStormSurgeChanged?.Invoke(true);
        OnStormChargeChanged?.Invoke(1f, true);
        TriggerSpecialCallout("STORM SURGE! 2x", new Color(1f, 0.85f, 0.25f, 1f));
    }

    public void CollectCoin(int amount = 1)
    {
        if (amount <= 0)
            return;

        SessionCoinsEarned += amount;
        CustomizationManager.AddCoins(amount);
        AddScore(5 * amount);
        OnCoinsChanged?.Invoke(SessionCoinsEarned);

        if (!IsStormSurgeActive)
            AddStormCharge(0.025f * amount);
    }

    public void RestoreHeart()
    {
        if (failedPasses <= 0)
            return;

        failedPasses--;
        if (heartRestoreSound != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFX(heartRestoreSound);

        OnLivesChanged?.Invoke(RemainingLives, maxFailures);
        TriggerSpecialCallout("+1 HEART!", new Color(0.27f, 1f, 0.54f, 1f));
    }

    public void TriggerSpecialCallout(string message, Color color)
    {
        if (!string.IsNullOrEmpty(message))
            OnSpecialCallout?.Invoke(message, color);
    }

    public void RegisterNearMiss(int bonusPoints = 25)
    {
        SessionNearMisses++;
        int earned = IsStormSurgeActive ? Mathf.RoundToInt(bonusPoints * surgeScoreMultiplier) : bonusPoints;
        AddScore(earned);

        SessionCoinsEarned += 1;
        CustomizationManager.AddCoins(1);
        OnCoinsChanged?.Invoke(SessionCoinsEarned);

        if (!IsStormSurgeActive)
            AddStormCharge(0.10f);

        OnNearMiss?.Invoke(earned);
        TriggerSpecialCallout($"NEAR MISS! +{earned}", new Color(0.271f, 0.941f, 1f, 1f));
    }

    public void RegisterHazardSmash(int bonusPoints = 30)
    {
        SessionHazardsSmashed++;
        AddScore(bonusPoints);

        SessionCoinsEarned += 1;
        CustomizationManager.AddCoins(1);
        OnCoinsChanged?.Invoke(SessionCoinsEarned);

        OnHazardSmashed?.Invoke(bonusPoints);
        TriggerSpecialCallout($"SMASH! +{bonusPoints}", new Color(1f, 0.847f, 0.302f, 1f));
    }

    private void TriggerGameOver()
    {
        if (IsGameOver) return;
        IsGameOver = true;

        if (IsStormSurgeActive)
        {
            IsStormSurgeActive = false;
            surgeTimer = 0f;
            StormCharge = 0f;
            OnStormSurgeChanged?.Invoke(false);
        }

        OnGameOver?.Invoke();
        Time.timeScale = 0f;
    }

    /// <summary>
    /// Public method to restart the game
    /// </summary>
    public void RestartGame()
    {
        Time.timeScale = 1f;
        PlayerDetectionUtility.ClearCache();
        ResetStats();

        MenuSceneManager menuManager = MenuSceneManager.Instance;
        if (menuManager != null)
        {
            menuManager.ReloadCurrentScene();
        }
        else
        {
            Debug.LogWarning("[ObstacleManager] MenuSceneManager not found, using direct SceneManager");
            UnityEngine.SceneManagement.SceneManager.LoadScene(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name
            );
        }
    }

    /// <summary>
    /// Public method to go to main menu
    /// </summary>
    public void LoadMainMenu(string mainMenuSceneName = "Main Menu")
    {
        Time.timeScale = 1f;
        PlayerDetectionUtility.ClearCache();

        MenuSceneManager menuManager = MenuSceneManager.Instance;
        if (menuManager != null)
        {
            menuManager.LoadMainMenuScene();
        }
        else
        {
            Debug.LogWarning("[ObstacleManager] MenuSceneManager not found, using direct SceneManager");
            UnityEngine.SceneManagement.SceneManager.LoadScene(mainMenuSceneName);
        }
    }

    private void AddScore(int points)
    {
        currentScore += points;
        OnScoreChanged?.Invoke(currentScore);
    }

    /// <summary>
    /// Get current stats
    /// </summary>
    public (int total, int success, int failed, int score) GetStats()
    {
        return (totalObstaclesPassed, successfulPasses, failedPasses, currentScore);
    }

    /// <summary>
    /// Get current combo multiplier
    /// </summary>
    public float GetComboMultiplier()
    {
        return currentComboMultiplier;
    }

    /// <summary>
    /// Reset all stats
    /// </summary>
    public void ResetStats()
    {
        IsGameOver = false;
        totalObstaclesPassed = 0;
        successfulPasses = 0;
        failedPasses = 0;
        currentScore = 0;
        consecutiveSuccesses = 0;
        currentComboMultiplier = 1f;
        SessionCoinsEarned = 0;
        StormCharge = 0f;
        IsStormSurgeActive = false;
        surgeTimer = 0f;
        invulnerableUntil = -10f;
        warmupFailuresForgiven = 0;
        SessionNearMisses = 0;
        SessionHazardsSmashed = 0;
        ApplyActiveBirdPerk();

        OnScoreChanged?.Invoke(currentScore);
        OnStormSurgeChanged?.Invoke(false);
        OnStormChargeChanged?.Invoke(0f, false);
        OnLivesChanged?.Invoke(RemainingLives, maxFailures);
        OnShieldChanged?.Invoke(HasStormShield);
        OnCoinsChanged?.Invoke(SessionCoinsEarned);
    }
}
