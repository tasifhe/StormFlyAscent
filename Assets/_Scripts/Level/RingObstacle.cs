using UnityEngine;

/// <summary>
/// Ring the player flies through to score. When the bird's centre crosses the ring plane, its
/// FlightHitbox ellipsoid (as banked, pitched and yawed at that moment) is tested exactly against the
/// ring's hole and rim, measured from the ring mesh. Frame-rate independent.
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

    [Tooltip("Center point of the ring")]
    [SerializeField] private Transform ringCenter;

    [Header("Hit Detection")]
    [Tooltip("Radius of the open hole, in ring-local units (measured from the ring mesh).")]
    [SerializeField] private float innerHoleRadius = 4.49f;
    [Tooltip("Outer edge of the rim, in ring-local units (measured from the ring mesh).")]
    [SerializeField] private float outerRimRadius = 6.03f;
    [SerializeField] private float perfectZoneRatio = 0.50f;
    [SerializeField] private float perkPerfectZoneRatio = 0.68f;

    public RingType CurrentRingType => ringType;
    public GameObject SuccessVfxPrefab => successVfxPrefab;
    public float InnerHoleRadius => innerHoleRadius;
    public float OuterRimRadius => outerRimRadius;

    [Header("Visual Effects")]
    [SerializeField] private ParticleSystem successParticles;
    [SerializeField] private GameObject successVfxPrefab;
    [SerializeField] private GameObject ringGlow;

    private MeshRenderer[] meshRenderers;
    private MaterialPropertyBlock colorBlock;
    private Vector3 baseLocalScale = Vector3.one;
    private bool baseScaleCached = false;
    private int bonusCoins = 0;
    private float chargeScale = 1f;

    private Vector3 prevLocalCenter;
    private bool hasPrevLocalCenter = false;

    // An origin reset (Dreamteck OriginReset) moves the world under us; a jump this large is not flight.
    private const float MaxFrameTravel = 35f;

    protected override void Awake()
    {
        base.Awake();

        if (ringCenter == null)
            ringCenter = transform;

        baseLocalScale = transform.localScale;
        baseScaleCached = true;
        meshRenderers = GetComponentsInChildren<MeshRenderer>(true);
        colorBlock = new MaterialPropertyBlock();

        ConfigureRingType(ringType);
    }

    private void OnEnable()
    {
        hasPrevLocalCenter = false;
    }

    // LateUpdate: the runner, the steering and any ring movement have all finished for this frame,
    // so position and orientation come from the same moment.
    private void LateUpdate()
    {
        if (hasBeenTriggered || Time.deltaTime <= 0f)
            return;

        FlightHitbox hitbox = PlayerHitbox;
        if (hitbox == null)
            return;

        Vector3 localCenter = transform.InverseTransformPoint(hitbox.WorldCenter);

        if (!hasPrevLocalCenter)
        {
            prevLocalCenter = localCenter;
            hasPrevLocalCenter = true;
            return;
        }

        float localJump = (localCenter - prevLocalCenter).magnitude * Mathf.Abs(transform.lossyScale.z);
        if (localJump > MaxFrameTravel)
        {
            prevLocalCenter = localCenter;
            return;
        }

        bool crossed = (prevLocalCenter.z < 0f && localCenter.z >= 0f) || (prevLocalCenter.z > 0f && localCenter.z <= 0f);
        if (crossed)
        {
            CrossingResult result = EvaluateCrossing(hitbox, prevLocalCenter, localCenter);
            HandleCrossing(result);
        }

        prevLocalCenter = localCenter;
    }

    /// <summary>
    /// Exact test of the bird's ellipsoid against the ring at the moment its centre crosses the ring plane.
    /// The ellipsoid is projected onto the plane with its current roll, pitch and yaw, and the outline's
    /// nearest and farthest points decide clean pass, perfect pass, rim hit, or a miss outside.
    /// </summary>
    public CrossingResult EvaluateCrossing(FlightHitbox hitbox, Vector3 prevLocal, Vector3 currLocal)
    {
        float dz = currLocal.z - prevLocal.z;
        float t = Mathf.Abs(dz) > 0.0001f ? Mathf.Clamp01(-prevLocal.z / dz) : 0.5f;
        Vector3 cross = Vector3.Lerp(prevLocal, currLocal, t);

        hitbox.GetWorldAxes(out Vector3 wing, out Vector3 height, out Vector3 length);
        Vector3 a = transform.InverseTransformVector(wing);
        Vector3 b = transform.InverseTransformVector(height);
        Vector3 c = transform.InverseTransformVector(length);

        float perfectRatio = Context != null && Context.ActivePerk == BirdPerkType.WiderPerfectWindow
            ? perkPerfectZoneRatio
            : perfectZoneRatio;

        return FlightHitGeometry.ClassifyRingCrossing(
            new Vector2(cross.x, cross.y),
            new Vector2(a.x, a.y),
            new Vector2(b.x, b.y),
            new Vector2(c.x, c.y),
            innerHoleRadius,
            outerRimRadius,
            perfectRatio);
    }

    private void HandleCrossing(CrossingResult result)
    {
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
                OnBorderHit();
                break;

            // MissedOutside: flew clear of the rim (e.g. took the other split gate). Nothing happens.
        }
    }

    /// <summary>
    /// Classifies a crossing for an axis-aligned elliptical footprint (wing half-width along x,
    /// body half-height along y). Kept for callers that have no hitbox; uses the exact projection.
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
        return FlightHitGeometry.ClassifyRingCrossing(
            new Vector2(crossX, crossY),
            new Vector2(localWingHalfW, 0f),
            new Vector2(0f, localBodyHalfH),
            Vector2.zero,
            innerHoleR,
            outerRimR,
            perfectRatio);
    }

    /// <summary>Radial wrapper for symmetric (circular) footprints.</summary>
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
    /// The bird clipped the rim. During Storm Surge, rim hits smash through as a bonus pass.
    /// </summary>
    public void OnBorderHit()
    {
        if (hasBeenTriggered) return;

        hasBeenTriggered = true;

        if (Context != null && Context.IsSurgeActive)
        {
            OnSuccess(true);
            PlaySuccessEffect();
            return;
        }

        if (enableDebugLogs)
            Debug.Log("[RingObstacle] Rim hit.");

        OnFail();
    }

    protected override void HandlePlayerInteraction(GameObject player)
    {
        // Scoring is decided in LateUpdate by the analytic crossing test.
    }

    protected override void OnSuccess(bool isPerfect = false)
    {
        base.OnSuccess(isPerfect);

        if (Manager == null)
            return;

        switch (ringType)
        {
            case RingType.TurboWind:
                Context.PlayerMovement?.TriggerRingBoost(true);
                Manager.TriggerSpecialCallout("TURBO WIND!", new Color(0.12f, 0.92f, 1f, 1f));
                break;

            case RingType.RiskGold:
                Manager.TriggerSpecialCallout("3x COIN RING!", new Color(0.84f, 0.44f, 1f, 1f));
                break;

            case RingType.HeartRestore:
                Manager.RestoreHeart();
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
        hasPrevLocalCenter = false;

        if (ringGlow != null)
            ringGlow.SetActive(false);
    }
}
