using UnityEngine;
using Dreamteck.Forever;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CoreMovementController : MonoBehaviour
{
    [Tooltip("This scene's ObstacleManager (score, lives, Storm Surge). Wired in the scene.")]
    [SerializeField] private ObstacleManager obstacleManager;

    [Header("References")]
    [SerializeField] private DynamicJoystick joystick;
    [SerializeField] private Transform playerTransform;

    [Header("Movement Settings")]
    [SerializeField] private float horizontalSpeed = 12.5f;
    [SerializeField] private float verticalSpeed = 10.0f;
    [SerializeField] private float inputDeadZone = 0.07f;
    [SerializeField] private float inputResponseExponent = 1.35f;
    [SerializeField] private float inputAcceleration = 12f;
    [SerializeField] private float inputDeceleration = 8.5f;
    [SerializeField] private float edgeSoftZone = 1.1f;

    [Header("Position Limits")]
    [SerializeField] private float minX = -5f;
    [SerializeField] private float maxX = 5f;
    [SerializeField] private float minY = -2f;
    [SerializeField] private float maxY = 7f;

    [Header("Rotation Settings")]
    [SerializeField] private float pitchAngle = 22f;
    [SerializeField] private float yawAngle = 14f;
    [SerializeField] private float rollAngle = 30f;
    [SerializeField] private float rotationSpeed = 10f;

    [Header("Dynamic Speed Ramp & Boost")]
    [SerializeField] private float launchStartSpeedFactor = 0.60f;
    [SerializeField] private float launchRampDuration = 1.6f;
    [SerializeField] private float maxSpeedBonus = 18f;
    [SerializeField] private float speedRampPerScore = 0.012f;
    [SerializeField] private float ringBoostAmount = 3.5f;
    [SerializeField] private float perfectBoostAmount = 6.0f;
    [SerializeField] private float ringBoostDuration = 0.65f;
    [SerializeField] private float stumbleDuration = 0.35f;
    [SerializeField] private float diveSpeedBonus = 2.5f;
    [SerializeField] private float climbSpeedDrag = 1.5f;

    [Header("Storm Surge")]
    [SerializeField] private GameObject stormSurgeAuraVfx;
    [SerializeField] private float stormSurgeSpeedBonus = 8.5f;

    [Header("Gyro Settings")]
    [SerializeField] private float gyroSensitivity = 2.0f;

    public float HorizontalInput { get; private set; }
    public float VerticalInput { get; private set; }
    public float SmoothedHorizontalInput => smoothedInput.x;
    public float NormalizedSpeedFactor { get; private set; }

    private Runner splineRunner;
    private float baseFollowSpeed = 36f;
    private float effectiveMaxSpeedBonus = 18f;
    private float effectiveInputAccel = 12f;
    private float effectiveRotationSpeed = 10f;
    private float boostMultiplier = 1f;
    private float stumblePenaltyFraction = 0.14f;
    private float flightElapsed = 0f;
    private Vector2 smoothedInput;
    private float boostRemaining;
    private float currentBoostStrength;
    private float stumbleRemaining;
    private bool subscribedToObstacles;

    /// <summary>
    /// Applies radial clamping, deadzone filtering, and exponential precision curve to raw stick/keyboard input.
    /// </summary>
    public static Vector2 ShapeInput(Vector2 rawInput, float deadZone, float responseExponent)
    {
        float mag = rawInput.magnitude;
        if (mag <= Mathf.Max(0f, deadZone) || mag <= 0.0001f)
            return Vector2.zero;

        Vector2 dir = rawInput / mag;
        float clampedMag = Mathf.Min(mag, 1f);
        float denom = Mathf.Max(1f - deadZone, 0.001f);
        float normalizedMag = Mathf.Clamp01((clampedMag - deadZone) / denom);
        float curved = Mathf.Pow(normalizedMag, Mathf.Max(1f, responseExponent));
        return dir * curved;
    }

    /// <summary>
    /// Smoothly ramps takeoff speed factor from gentle launch speed up to 1.0 over rampDuration seconds.
    /// </summary>
    public static float EvaluateLaunchFactor(float flightElapsed, float startFactor, float rampDuration)
    {
        if (rampDuration <= 0.01f)
            return 1f;

        float t = Mathf.Clamp01(flightElapsed / rampDuration);
        float smooth = t * t * (3f - 2f * t);
        return Mathf.Lerp(Mathf.Clamp(startFactor, 0.1f, 1f), 1f, smooth);
    }

    /// <summary>
    /// The transform that steers laterally/vertically and banks (Player GFX). The root only follows the spline.
    /// </summary>
    public Transform FlightBody => playerTransform != null ? playerTransform : transform;

    private void Awake()
    {
        PlayerDetectionUtility.RegisterPlayer(transform, FlightBody);

        splineRunner = GetComponent<Runner>();
        if (splineRunner != null)
            baseFollowSpeed = splineRunner.followSpeed;
    }

    private void Start()
    {
        var birdLoader = GetComponent<BirdVisualLoader>();
        if (birdLoader != null && birdLoader.ActiveBird != null)
        {
            BirdSkin bird = birdLoader.ActiveBird;
            float agilityScale = Mathf.Lerp(0.92f, 1.15f, bird.agilityStat);
            horizontalSpeed *= agilityScale;
            verticalSpeed *= agilityScale;
            effectiveInputAccel = inputAcceleration * Mathf.Lerp(0.92f, 1.14f, bird.agilityStat);
            effectiveMaxSpeedBonus = Mathf.Lerp(14f, 22f, bird.speedStat);
            boostMultiplier = Mathf.Lerp(0.92f, 1.15f, bird.speedStat);
            stumblePenaltyFraction = Mathf.Lerp(0.18f, 0.08f, bird.stabilityStat);
            effectiveRotationSpeed = rotationSpeed * Mathf.Lerp(0.92f, 1.14f, bird.stabilityStat);
        }
        else
        {
            effectiveInputAccel = inputAcceleration;
            effectiveRotationSpeed = rotationSpeed;
            effectiveMaxSpeedBonus = maxSpeedBonus;
            boostMultiplier = 1f;
            stumblePenaltyFraction = 0.14f;
        }
        if (stormSurgeAuraVfx != null)
            stormSurgeAuraVfx.SetActive(false);
    }

    private void OnEnable()
    {
#if ENABLE_INPUT_SYSTEM
        if (Accelerometer.current != null && !Accelerometer.current.enabled)
        {
            InputSystem.EnableDevice(Accelerometer.current);
        }
#endif
        TrySubscribeObstacles();
    }

    private void OnDisable()
    {
        if (subscribedToObstacles && obstacleManager != null)
        {
            obstacleManager.OnObstacleInteraction -= HandleObstacleInteraction;
            obstacleManager.OnPerfectPass -= HandlePerfectPass;
            obstacleManager.OnStormSurgeChanged -= HandleStormSurgeChanged;
            subscribedToObstacles = false;
        }
    }

    private void TrySubscribeObstacles()
    {
        if (subscribedToObstacles || obstacleManager == null) return;
        obstacleManager.OnObstacleInteraction += HandleObstacleInteraction;
        obstacleManager.OnPerfectPass += HandlePerfectPass;
        obstacleManager.OnStormSurgeChanged += HandleStormSurgeChanged;
        subscribedToObstacles = true;
        HandleStormSurgeChanged(obstacleManager.IsStormSurgeActive);
    }

    private void HandleStormSurgeChanged(bool active)
    {
        if (stormSurgeAuraVfx != null)
            stormSurgeAuraVfx.SetActive(active);
    }

    private void HandleObstacleInteraction(ObstacleBase obstacle, bool success)
    {
        if (success)
        {
            TriggerRingBoost(false);
        }
        else
        {
            boostRemaining = 0f;
            currentBoostStrength = 0f;
            stumbleRemaining = stumbleDuration;
        }
    }

    private void HandlePerfectPass(ObstacleBase obstacle, int earnedPoints)
    {
        TriggerRingBoost(true);
    }

    public void TriggerRingBoost(bool isPerfect)
    {
        float targetBoost = (isPerfect ? perfectBoostAmount : ringBoostAmount) * boostMultiplier;
        if (targetBoost >= currentBoostStrength || boostRemaining <= 0.05f)
        {
            currentBoostStrength = targetBoost;
        }
        boostRemaining = ringBoostDuration;
        stumbleRemaining = 0f;
    }

    private void Update()
    {
        if (!subscribedToObstacles)
            TrySubscribeObstacles();

        if (Time.deltaTime <= 0f || playerTransform == null) return;
        flightElapsed += Time.deltaTime;

        // 1. Joystick & Keyboard input
        float joyX = joystick != null ? joystick.Horizontal : 0f;
        float joyY = joystick != null ? joystick.Vertical : 0f;

#if ENABLE_INPUT_SYSTEM
        if (joyX * joyX + joyY * joyY < 0.0001f)
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) joyX -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) joyX += 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) joyY += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) joyY -= 1f;
            }
        }
#endif

        // 2. Gyro / Tilt horizontal assist
        float gyroX = 0f;
        if (SettingsManager.IsGyroControlEnabled())
        {
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null)
                gyroX = Accelerometer.current.acceleration.ReadValue().x * gyroSensitivity;
#elif ENABLE_LEGACY_INPUT_MANAGER
            gyroX = Input.acceleration.x * gyroSensitivity;
#endif
        }

        // 3. Sensitivity, Y inversion, radial normalization & precision curve
        float sensitivity = SettingsManager.GetSensitivity();
        float invertSign = SettingsManager.IsYAxisInverted() ? -1f : 1f;

        Vector2 rawInput = new Vector2((joyX + gyroX) * sensitivity, joyY * sensitivity * invertSign);
        Vector2 shaped = ShapeInput(rawInput, inputDeadZone, inputResponseExponent);

        float smoothRate = shaped.sqrMagnitude > 0.0001f ? effectiveInputAccel : inputDeceleration;
        float inputT = 1f - Mathf.Exp(-smoothRate * Time.deltaTime);
        smoothedInput.x = Mathf.Lerp(smoothedInput.x, shaped.x, inputT);
        smoothedInput.y = Mathf.Lerp(smoothedInput.y, shaped.y, inputT);

        HorizontalInput = smoothedInput.x;
        VerticalInput = smoothedInput.y;

        // 4. Separate-axis movement with soft edge cushion
        Vector3 pos = playerTransform.localPosition;
        float moveX = HorizontalInput * horizontalSpeed * Time.deltaTime;
        float moveY = VerticalInput * verticalSpeed * Time.deltaTime;

        if (edgeSoftZone > 0.01f)
        {
            if (moveX > 0f && pos.x > maxX - edgeSoftZone)
                moveX *= Mathf.Clamp01((maxX - pos.x) / edgeSoftZone);
            else if (moveX < 0f && pos.x < minX + edgeSoftZone)
                moveX *= Mathf.Clamp01((pos.x - minX) / edgeSoftZone);

            if (moveY > 0f && pos.y > maxY - edgeSoftZone)
                moveY *= Mathf.Clamp01((maxY - pos.y) / edgeSoftZone);
            else if (moveY < 0f && pos.y < minY + edgeSoftZone)
                moveY *= Mathf.Clamp01((pos.y - minY) / edgeSoftZone);
        }

        pos.x = Mathf.Clamp(pos.x + moveX, minX, maxX);
        pos.y = Mathf.Clamp(pos.y + moveY, minY, maxY);
        playerTransform.localPosition = pos;

        // 5. Natural Pitch + Yaw + Roll Banking
        float targetPitch = -VerticalInput * pitchAngle;
        float targetYaw = HorizontalInput * yawAngle;
        float targetRoll = -HorizontalInput * rollAngle;
        Quaternion targetRotation = Quaternion.Euler(targetPitch, targetYaw, targetRoll);
        float rotT = 1f - Mathf.Exp(-effectiveRotationSpeed * Time.deltaTime);
        playerTransform.localRotation = Quaternion.Lerp(playerTransform.localRotation, targetRotation, rotT);

        // 6. Dynamic Forward Speed Ramp + Ring Boost
        if (splineRunner != null)
        {
            float scoreBonus = 0f;
            if (obstacleManager != null)
            {
                int score = obstacleManager.GetStats().score;
                scoreBonus = Mathf.Min(score * speedRampPerScore, effectiveMaxSpeedBonus);
            }

            float boostOffset = 0f;
            if (boostRemaining > 0f)
            {
                boostRemaining -= Time.deltaTime;
                float t = Mathf.Clamp01(boostRemaining / Mathf.Max(ringBoostDuration, 0.01f));
                boostOffset = currentBoostStrength * t;
            }
            else if (stumbleRemaining > 0f)
            {
                stumbleRemaining -= Time.deltaTime;
                boostOffset = -baseFollowSpeed * stumblePenaltyFraction * Mathf.Clamp01(stumbleRemaining / Mathf.Max(stumbleDuration, 0.01f));
            }

            bool isSurging = obstacleManager != null && obstacleManager.IsStormSurgeActive;
            float surgeOffset = isSurging ? stormSurgeSpeedBonus : 0f;
            float launchBase = baseFollowSpeed * EvaluateLaunchFactor(flightElapsed, launchStartSpeedFactor, launchRampDuration);
            float pitchAirspeed = VerticalInput < 0f
                ? (-VerticalInput * diveSpeedBonus)
                : (-VerticalInput * climbSpeedDrag);

            float targetSpeed = Mathf.Max(14f, launchBase + scoreBonus + boostOffset + surgeOffset + pitchAirspeed);
            splineRunner.followSpeed = targetSpeed;

            float maxPossibleBonus = Mathf.Max(effectiveMaxSpeedBonus + perfectBoostAmount * boostMultiplier, 1f);
            NormalizedSpeedFactor = isSurging ? 1f : Mathf.Clamp01((targetSpeed - baseFollowSpeed) / maxPossibleBonus);
        }
    }
}
