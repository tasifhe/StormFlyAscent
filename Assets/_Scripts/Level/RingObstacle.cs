using UnityEngine;

/// <summary>
/// Ring obstacle that player flies through to score points.
/// Uses analytical swept local Z-plane crossing for frame-rate independent hit detection
/// with exact radial clearance matching the ring's inner hole and outer rim.
/// </summary>
public class RingObstacle : ObstacleBase
{
    public enum RingType
    {
        Standard,
        TurboWind,
        RiskGold,
        HeartRestore
    }

    public enum CrossingResult
    {
        None,
        PassPerfect,
        PassClean,
        HitBorder,
        MissedOutside
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

    [Header("Ring Settings")]
    [SerializeField] private RingType ringType = RingType.Standard;
    [Tooltip("Legacy trigger fallback threshold (0-1)")]
    [Range(0.1f, 1f)]
    public float accuracyThreshold = 0.7f;

    [Tooltip("Legacy trigger fallback threshold for Perfect center pass")]
    [Range(0.5f, 1f)]
    public float perfectThreshold = 0.85f;

    [Tooltip("Center point of the ring")]
    [SerializeField] private Transform ringCenter;

    [Header("Analytical Hit Detection")]
    [SerializeField] private bool useAnalyticalPlaneDetection = true;
    [SerializeField] private float innerHoleRadius = 4.49f;
    [SerializeField] private float outerRimRadius = 6.03f;
    [SerializeField] private float birdVisualOffsetY = 0.38f;
    [SerializeField] private float birdWingHalfWidth = 1.45f;
    [SerializeField] private float birdBodyHalfHeight = 0.65f;
    [SerializeField] private float perfectZoneRatio = 0.50f;
    [SerializeField] private float perkPerfectZoneRatio = 0.68f;

    public RingType CurrentRingType => ringType;
    public GameObject SuccessVfxPrefab => successVfxPrefab;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem successParticles;
    [SerializeField] private GameObject successVfxPrefab;
    [SerializeField] private GameObject ringGlow;

    private bool playerIsInsideRing = false;
    private Vector3 entryPosition;
    private bool hitBorder = false;
    private Collider triggerCollider;
    private MeshRenderer[] meshRenderers;
    private MaterialPropertyBlock colorBlock;
    private Vector3 baseLocalScale = Vector3.one;
    private bool baseScaleCached = false;
    private int bonusCoins = 0;
    private float chargeScale = 1f;
    private CoreMovementController cachedMovement;

    private Transform cachedPlayer;
    private Vector3 prevLocalPos;
    private bool hasPrevLocalPos = false;

    protected override void Awake()
    {
        base.Awake();

        if (ringCenter == null)
            ringCenter = transform;

        baseLocalScale = transform.localScale;
        baseScaleCached = true;
        meshRenderers = GetComponentsInChildren<MeshRenderer>(true);
        colorBlock = new MaterialPropertyBlock();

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

        ConfigureRingType(ringType);
    }

    private void OnEnable()
    {
        hasPrevLocalPos = false;
    }

    private void Update()
    {
        if (!useAnalyticalPlaneDetection || hasBeenTriggered || Time.deltaTime <= 0f)
            return;

        // Must be the steering flight body (Player GFX), not the spline-following root.
        if (cachedPlayer == null)
            cachedPlayer = PlayerDetectionUtility.GetFlightBody();

        if (cachedPlayer == null)
            return;

        Vector3 testWorldPos = cachedPlayer.position + cachedPlayer.up * birdVisualOffsetY;
        Vector3 localPos = transform.InverseTransformPoint(testWorldPos);

        if (!hasPrevLocalPos)
        {
            prevLocalPos = localPos;
            hasPrevLocalPos = true;
            return;
        }

        // Ignore sudden Dreamteck OriginReset world shifts so they do not fake a plane crossing
        if ((localPos - prevLocalPos).sqrMagnitude > 35f * 35f)
        {
            prevLocalPos = localPos;
            return;
        }

        bool crossedForward = (prevLocalPos.z < 0f && localPos.z >= 0f) || (prevLocalPos.z > 0f && localPos.z <= 0f);
        if (crossedForward)
        {
            float dz = localPos.z - prevLocalPos.z;
            float t = Mathf.Abs(dz) > 0.0001f ? Mathf.Clamp01(-prevLocalPos.z / dz) : 0.5f;
            float crossX = Mathf.Lerp(prevLocalPos.x, localPos.x, t);
            float crossY = Mathf.Lerp(prevLocalPos.y, localPos.y, t);

            // The hole is circular, so express the crossing point in the banked bird's own axes
            // and the wingspan ellipse follows the roll.
            Vector3 birdRightLocal = transform.InverseTransformDirection(cachedPlayer.right);
            RotateIntoBirdFrame(ref crossX, ref crossY, birdRightLocal.x, birdRightLocal.y);

            float scale = Mathf.Max(0.25f, Mathf.Abs(transform.lossyScale.x));
            float localWingHalfW = birdWingHalfWidth / scale;
            float localBodyHalfH = birdBodyHalfHeight / scale;
            float activePerfectRatio = (ObstacleManager.Instance != null && ObstacleManager.Instance.ActiveBirdPerk == BirdPerkType.WiderPerfectWindow)
                ? perkPerfectZoneRatio
                : perfectZoneRatio;

            CrossingResult result = EvaluateEllipticalPlaneCrossing(
                crossX,
                crossY,
                innerHoleRadius,
                outerRimRadius,
                localWingHalfW,
                localBodyHalfH,
                activePerfectRatio
            );

            switch (result)
            {
                case CrossingResult.PassPerfect:
                    hasBeenTriggered = true;
                    OnSuccess(true);
                    PlaySuccessEffect();
                    break;

                case CrossingResult.PassClean:
                    hasBeenTriggered = true;
                    OnSuccess(false);
                    PlaySuccessEffect();
                    break;

                case CrossingResult.HitBorder:
                    OnBorderHit(cachedPlayer.gameObject);
                    break;

                case CrossingResult.MissedOutside:
                default:
                    // Flew outside the ring rim cleanly (e.g., choosing the opposite split ring)
                    break;
            }
        }

        prevLocalPos = localPos;
    }

    /// <summary>
    /// Classifies a player's ring plane crossing given local-space elliptical bird footprint (wingspan vs torso height).
    /// Accurately catches wingtip/edge strikes on the ring frame while letting clean inner passes score.
    /// </summary>
    public static CrossingResult EvaluateEllipticalPlaneCrossing(
        float crossX,
        float crossY,
        float innerHoleR,
        float outerRimR,
        float localWingHalfW,
        float localBodyHalfH,
        float perfectRatio)
    {
        float centerDist = Mathf.Sqrt(crossX * crossX + crossY * crossY);
        float birdExtent;
        if (centerDist > 0.0001f)
        {
            float ux = crossX / centerDist;
            float uy = crossY / centerDist;
            birdExtent = Mathf.Sqrt((ux * localWingHalfW) * (ux * localWingHalfW) +
                                    (uy * localBodyHalfH) * (uy * localBodyHalfH));
        }
        else
        {
            birdExtent = Mathf.Max(localWingHalfW, localBodyHalfH);
        }

        float birdOuterReach = centerDist + birdExtent;
        float birdInnerReach = Mathf.Max(0f, centerDist - birdExtent);

        if (centerDist <= innerHoleR * Mathf.Clamp01(perfectRatio) && birdOuterReach <= innerHoleR)
            return CrossingResult.PassPerfect;

        if (birdOuterReach <= innerHoleR)
            return CrossingResult.PassClean;

        if (birdInnerReach <= outerRimR)
            return CrossingResult.HitBorder;

        return CrossingResult.MissedOutside;
    }

    /// <summary>
    /// Rotates a ring-plane point into the frame of a bird whose wing axis projects onto the ring plane as
    /// (rightX, rightY). A degenerate projection (bird perpendicular to the plane) leaves the point unchanged.
    /// </summary>
    public static void RotateIntoBirdFrame(ref float x, ref float y, float rightX, float rightY)
    {
        float len = Mathf.Sqrt(rightX * rightX + rightY * rightY);
        if (len < 0.0001f)
            return;

        float c = rightX / len;
        float s = rightY / len;
        float rx = x * c + y * s;
        float ry = -x * s + y * c;
        x = rx;
        y = ry;
    }

    /// <summary>
    /// Radial wrapper over EvaluateEllipticalPlaneCrossing for symmetric radius checks.
    /// </summary>
    public static CrossingResult EvaluatePlaneCrossing(
        float radialDist,
        float innerHoleR,
        float outerRimR,
        float localBirdR,
        float perfectRatio)
    {
        return EvaluateEllipticalPlaneCrossing(radialDist, 0f, innerHoleR, outerRimR, localBirdR, localBirdR, perfectRatio);
    }

    public void ConfigureRingType(RingType type, float customScaleMult = 1f)
    {
        ringType = type;

        if (!baseScaleCached)
        {
            baseLocalScale = transform.localScale;
            baseScaleCached = true;
        }
        if (meshRenderers == null)
            meshRenderers = GetComponentsInChildren<MeshRenderer>(true);
        if (colorBlock == null)
            colorBlock = new MaterialPropertyBlock();

        Color baseColor;
        Color emissionColor;
        float typeScale = 1f;

        switch (type)
        {
            case RingType.TurboWind:
                baseColor = new Color(0.12f, 0.92f, 1f, 1f);
                emissionColor = baseColor * 0.65f;
                pointValue = 15;
                bonusCoins = 0;
                chargeScale = 1.25f;
                typeScale = 1f;
                break;

            case RingType.RiskGold:
                baseColor = new Color(0.78f, 0.29f, 1f, 1f);
                emissionColor = baseColor * 0.70f;
                pointValue = 25;
                bonusCoins = 2;
                chargeScale = 2.0f;
                typeScale = 0.88f;
                break;

            case RingType.HeartRestore:
                baseColor = new Color(0.23f, 1f, 0.48f, 1f);
                emissionColor = baseColor * 0.65f;
                pointValue = 15;
                bonusCoins = 0;
                chargeScale = 1.0f;
                typeScale = 1.05f;
                break;

            case RingType.Standard:
            default:
                baseColor = new Color(1f, 0.82f, 0.16f, 1f);
                emissionColor = baseColor * 0.40f;
                pointValue = 10;
                bonusCoins = 0;
                chargeScale = 1.0f;
                typeScale = 1f;
                break;
        }

        transform.localScale = baseLocalScale * (typeScale * customScaleMult);

        for (int i = 0; i < meshRenderers.Length; i++)
        {
            MeshRenderer mr = meshRenderers[i];
            if (mr == null) continue;

            mr.GetPropertyBlock(colorBlock);
            colorBlock.SetColor(BaseColorId, baseColor);
            colorBlock.SetColor(ColorId, baseColor);
            colorBlock.SetColor(EmissionColorId, emissionColor);
            mr.SetPropertyBlock(colorBlock);
        }
    }

    protected override int GetBonusCoins() => bonusCoins;
    protected override float GetChargeScale() => chargeScale;

    /// <summary>
    /// Called by analytical border impact or legacy RingBorderCollider.
    /// During Storm Surge, border hits smash through cleanly as a bonus pass!
    /// </summary>
    public void OnBorderHit(GameObject player)
    {
        if (hasBeenTriggered) return;

        if (ObstacleManager.Instance != null && ObstacleManager.Instance.IsStormSurgeActive)
        {
            hasBeenTriggered = true;
            OnSuccess(true);
            PlaySuccessEffect();
            return;
        }

        if (enableDebugLogs)
            Debug.Log($"[RingObstacle] BORDER HIT detected! Player collided with ring frame.");

        hitBorder = true;
        hasBeenTriggered = true;

        OnFail();
    }

    protected override void OnTriggerEnter(Collider other)
    {
        if (useAnalyticalPlaneDetection || hasBeenTriggered) return;

        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            if (!playerIsInsideRing)
            {
                playerIsInsideRing = true;
                entryPosition = playerTransform.position;
            }
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (useAnalyticalPlaneDetection) return;

        if (!hasBeenTriggered && !playerIsInsideRing)
        {
            if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
            {
                playerIsInsideRing = true;
                entryPosition = playerTransform.position;
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (useAnalyticalPlaneDetection) return;

        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            Vector3 exitPosition = playerTransform.position;
            if (playerIsInsideRing && !hasBeenTriggered)
            {
                hasBeenTriggered = true;
                if (!hitBorder)
                    CheckRingAccuracy(exitPosition);
            }
        }
    }

    protected override void HandlePlayerInteraction(GameObject player)
    {
        // Handled cleanly in Update() analytical plane crossing or legacy OnTriggerExit
    }

    private void CheckRingAccuracy(Vector3 exitPosition)
    {
        Vector3 centerPoint = (entryPosition + exitPosition) / 2f;
        float distanceFromCenter = Vector3.Distance(centerPoint, ringCenter.position);

        float ringRadius = 5f;
        if (triggerCollider is SphereCollider sphere)
            ringRadius = sphere.radius * Mathf.Max(triggerCollider.transform.lossyScale.x, triggerCollider.transform.lossyScale.y, triggerCollider.transform.lossyScale.z);
        else if (triggerCollider is BoxCollider box)
            ringRadius = Mathf.Max(box.size.x * triggerCollider.transform.lossyScale.x, box.size.y * triggerCollider.transform.lossyScale.y) / 2f;
        else if (triggerCollider is CapsuleCollider capsule)
            ringRadius = capsule.radius * Mathf.Max(triggerCollider.transform.lossyScale.x, triggerCollider.transform.lossyScale.z);
        else
            ringRadius = Mathf.Max(transform.lossyScale.x, transform.lossyScale.y) / 2f;

        float accuracyScore = 1f - Mathf.Clamp01(distanceFromCenter / Mathf.Max(ringRadius, 0.001f));

        if (accuracyScore >= accuracyThreshold)
        {
            float effectivePerfect = perfectThreshold;
            if (ObstacleManager.Instance != null && ObstacleManager.Instance.ActiveBirdPerk == BirdPerkType.WiderPerfectWindow)
                effectivePerfect = Mathf.Min(perfectThreshold, 0.72f);

            bool isPerfect = accuracyScore >= effectivePerfect;
            OnSuccess(isPerfect);
            PlaySuccessEffect();
        }
        else
        {
            OnFail();
        }
    }

    protected override void OnSuccess(bool isPerfect = false)
    {
        base.OnSuccess(isPerfect);

        if (ObstacleManager.Instance == null)
            return;

        switch (ringType)
        {
            case RingType.TurboWind:
                if (cachedMovement == null)
                    cachedMovement = FindFirstObjectByType<CoreMovementController>();
                cachedMovement?.TriggerRingBoost(true);
                ObstacleManager.Instance.TriggerSpecialCallout("TURBO WIND!", new Color(0.12f, 0.92f, 1f, 1f));
                break;

            case RingType.RiskGold:
                ObstacleManager.Instance.TriggerSpecialCallout("3x COIN RING!", new Color(0.84f, 0.44f, 1f, 1f));
                break;

            case RingType.HeartRestore:
                ObstacleManager.Instance.RestoreHeart();
                break;
        }
    }

    private void PlaySuccessEffect()
    {
        if (successParticles != null)
            successParticles.Play();

        if (successVfxPrefab != null)
        {
            Vector3 spawnPos = ringCenter != null ? ringCenter.position : transform.position;
            Vector3 compactScale = successVfxPrefab.transform.localScale * 0.45f;
            GameObject vfx;
            if (ObjectPool.Instance != null)
            {
                vfx = ObjectPool.Instance.Get(successVfxPrefab, spawnPos, transform.rotation);
                if (vfx != null)
                {
                    vfx.transform.localScale = compactScale;
                    ReplayChildParticles(vfx);
                    ObjectPool.Instance.ReturnAfterDelay(vfx, 1.4f);
                }
            }
            else
            {
                vfx = Instantiate(successVfxPrefab, spawnPos, transform.rotation);
                vfx.transform.localScale = compactScale;
                ReplayChildParticles(vfx);
                Destroy(vfx, 1.4f);
            }
        }

        if (ringGlow != null)
        {
            CancelInvoke(nameof(HideGlow));
            ringGlow.SetActive(true);
            Invoke(nameof(HideGlow), 0.5f);
        }
    }

    private static void ReplayChildParticles(GameObject root)
    {
        if (root == null) return;
        ParticleSystem[] systems = root.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] == null) continue;
            systems[i].Clear(true);
            systems[i].Play(true);
        }
    }

    private void HideGlow()
    {
        if (ringGlow != null)
            ringGlow.SetActive(false);
    }

    public override void ResetObstacle()
    {
        base.ResetObstacle();
        CancelInvoke(nameof(HideGlow));
        playerIsInsideRing = false;
        entryPosition = Vector3.zero;
        hitBorder = false;
        hasPrevLocalPos = false;

        if (ringGlow != null)
            ringGlow.SetActive(false);
    }
}
