using UnityEngine;
using Dreamteck.Forever;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class CoreMovementController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DynamicJoystick joystick;
    [SerializeField] private Transform playerTransform;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 14f;
    [SerializeField] private float inputSmoothing = 10f;
    [SerializeField] private float edgeSoftZone = 1.5f;

    [Header("Position Limits")]
    [SerializeField] private float minX = -5f;
    [SerializeField] private float maxX = 5f;
    [SerializeField] private float minY = -2f;
    [SerializeField] private float maxY = 7f;

    [Header("Rotation Settings")]
    [SerializeField] private float pitchAngle = 28f;
    [SerializeField] private float yawAngle = 14f;
    [SerializeField] private float rollAngle = 32f;
    [SerializeField] private float rotationSpeed = 8f;

    [Header("Dynamic Speed Ramp & Boost")]
    [SerializeField] private float maxSpeedBonus = 8f;
    [SerializeField] private float speedRampPerScore = 0.025f;
    [SerializeField] private float ringBoostAmount = 5f;
    [SerializeField] private float perfectBoostAmount = 7.5f;
    [SerializeField] private float ringBoostDuration = 0.65f;
    [SerializeField] private float stumbleDuration = 0.35f;

    [Header("Gyro Settings")]
    [SerializeField] private float gyroSensitivity = 2.0f;

    public float HorizontalInput { get; private set; }
    public float VerticalInput { get; private set; }
    public float SmoothedHorizontalInput => smoothedInput.x;
    public float NormalizedSpeedFactor { get; private set; }

    private Runner splineRunner;
    private float baseFollowSpeed = 90f;
    private float effectiveMaxSpeedBonus = 8f;
    private Vector2 smoothedInput;
    private float boostRemaining;
    private float currentBoostStrength;
    private float stumbleRemaining;
    private bool subscribedToObstacles;

    private void Awake()
    {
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
            moveSpeed *= Mathf.Lerp(0.92f, 1.15f, bird.agilityStat);
            effectiveMaxSpeedBonus = Mathf.Lerp(6f, 10f, bird.speedStat);
        }
        else
        {
            effectiveMaxSpeedBonus = maxSpeedBonus;
        }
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
        if (subscribedToObstacles && ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnObstacleInteraction -= HandleObstacleInteraction;
            ObstacleManager.Instance.OnPerfectPass -= HandlePerfectPass;
            subscribedToObstacles = false;
        }
    }

    private void TrySubscribeObstacles()
    {
        if (subscribedToObstacles || ObstacleManager.Instance == null) return;
        ObstacleManager.Instance.OnObstacleInteraction += HandleObstacleInteraction;
        ObstacleManager.Instance.OnPerfectPass += HandlePerfectPass;
        subscribedToObstacles = true;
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
        float targetBoost = isPerfect ? perfectBoostAmount : ringBoostAmount;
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

        // 3. Sensitivity & Y inversion
        float sensitivity = SettingsManager.GetSensitivity();
        float invertSign = SettingsManager.IsYAxisInverted() ? -1f : 1f;

        float rawX = Mathf.Clamp((joyX + gyroX) * sensitivity, -1f, 1f);
        float rawY = Mathf.Clamp(joyY * sensitivity * invertSign, -1f, 1f);

        float inputT = 1f - Mathf.Exp(-inputSmoothing * Time.deltaTime);
        smoothedInput.x = Mathf.Lerp(smoothedInput.x, rawX, inputT);
        smoothedInput.y = Mathf.Lerp(smoothedInput.y, rawY, inputT);

        HorizontalInput = smoothedInput.x;
        VerticalInput = smoothedInput.y;

        // 4. Movement with soft edge cushion
        Vector3 pos = playerTransform.localPosition;
        float moveX = HorizontalInput * moveSpeed * Time.deltaTime;
        float moveY = VerticalInput * moveSpeed * Time.deltaTime;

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
        float rotT = 1f - Mathf.Exp(-rotationSpeed * Time.deltaTime);
        playerTransform.localRotation = Quaternion.Lerp(playerTransform.localRotation, targetRotation, rotT);

        // 6. Dynamic Forward Speed Ramp + Ring Boost
        if (splineRunner != null)
        {
            float scoreBonus = 0f;
            if (ObstacleManager.Instance != null)
            {
                int score = ObstacleManager.Instance.GetStats().score;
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
                boostOffset = -baseFollowSpeed * 0.15f * Mathf.Clamp01(stumbleRemaining / Mathf.Max(stumbleDuration, 0.01f));
            }

            float targetSpeed = Mathf.Max(10f, baseFollowSpeed + scoreBonus + boostOffset);
            splineRunner.followSpeed = targetSpeed;

            float maxPossibleBonus = Mathf.Max(effectiveMaxSpeedBonus + perfectBoostAmount, 1f);
            NormalizedSpeedFactor = Mathf.Clamp01((targetSpeed - baseFollowSpeed) / maxPossibleBonus);
        }
    }
}
