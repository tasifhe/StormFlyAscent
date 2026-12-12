using UnityEngine;

/// <summary>
/// Active canyon hazard (e.g. Crystal Spire) to dodge around between ring chains.
/// Hit test: swept FlightHitbox ellipsoid vs the spire's cylinder. Awards Near Miss on close passes
/// and smashes cleanly during Storm Surge.
/// </summary>
public class HazardObstacle : ObstacleBase
{
    [Header("Motion & Near-Miss Settings")]
    [SerializeField] private float spinSpeed = 45f;
    [SerializeField] private float bobAmplitude = 0.35f;
    [SerializeField] private float bobSpeed = 2.0f;
    [SerializeField] private float hitRadiusXZ = 0.88f;
    [SerializeField] private float hitHalfHeight = 1.90f;
    [SerializeField] private float baseNearMissRadius = 3.6f;
    [SerializeField] private float crowNearMissRadius = 4.8f;
    [SerializeField] private int nearMissPoints = 25;
    [SerializeField] private int smashPoints = 30;

    [Header("Audio & VFX")]
    [SerializeField] private AudioClip nearMissSound;
    [SerializeField] private GameObject smashVfxPrefab;

    public GameObject SmashVfxPrefab => smashVfxPrefab;

    private bool nearMissAwarded = false;
    private Vector3 startLocalPosition;
    private bool startPosCached = false;
    private Vector3 prevPlayerCenter;
    private bool hasPrevPlayerPos = false;

    private const float MaxFrameTravel = 35f;

    public float HitRadius => hitRadiusXZ;
    public float HitHalfHeight => hitHalfHeight;

    protected override void Awake()
    {
        isScoringObstacle = false;
        pointValue = 0;
        base.Awake();
        startLocalPosition = transform.localPosition;
        startPosCached = true;
    }

    private void OnEnable()
    {
        hasPrevPlayerPos = false;
    }

    private void Update()
    {
        if (Time.deltaTime <= 0f)
            return;

        if (!startPosCached)
        {
            startLocalPosition = transform.localPosition;
            startPosCached = true;
        }

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
        Vector3 pos = transform.localPosition;
        pos.y = startLocalPosition.y + Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
        transform.localPosition = pos;
    }

    // LateUpdate: the bird, the spire's bob and spin have all moved for this frame.
    private void LateUpdate()
    {
        if (hasBeenTriggered || Time.deltaTime <= 0f)
            return;

        FlightHitbox hitbox = PlayerHitbox;
        if (hitbox == null)
            return;

        Vector3 currCenter = hitbox.WorldCenter;
        if (!hasPrevPlayerPos || (currCenter - prevPlayerCenter).sqrMagnitude > MaxFrameTravel * MaxFrameTravel)
        {
            prevPlayerCenter = currCenter;
            hasPrevPlayerPos = true;
            return;
        }

        if (TestHit(hitbox, prevPlayerCenter, currCenter))
        {
            hasBeenTriggered = true;
            prevPlayerCenter = currCenter;
            HandlePlayerInteraction(hitbox.gameObject);
            return;
        }
        prevPlayerCenter = currCenter;

        if (!nearMissAwarded)
            CheckNearMiss(hitbox, currCenter);
    }

    /// <summary>
    /// Swept test of the bird's ellipsoid against the spire's cylinder (along the spire's own up axis),
    /// so wingtips count and fast flight cannot tunnel through.
    /// </summary>
    public bool TestHit(FlightHitbox hitbox, Vector3 prevCenter, Vector3 currCenter)
    {
        hitbox.GetWorldAxes(out Vector3 wing, out Vector3 height, out Vector3 length);
        return FlightHitGeometry.SweptEllipsoidHitsCylinder(
            prevCenter, currCenter, wing, height, length,
            transform.position, transform.up, hitRadiusXZ, hitHalfHeight);
    }

    private void CheckNearMiss(FlightHitbox hitbox, Vector3 playerCenter)
    {
        // "Passed" is measured along the bird's direction of travel, never along the spinning spire's axes.
        Vector3 travel = hitbox.transform.forward;
        Vector3 offset = playerCenter - transform.position;
        float along = Vector3.Dot(offset, travel);
        if (along <= 0.35f)
            return;

        Vector3 lateral = offset - travel * along;

        float activeRadius = Context != null && Context.ActivePerk == BirdPerkType.CoinMagnet
            ? crowNearMissRadius
            : baseNearMissRadius;

        if (lateral.sqrMagnitude > activeRadius * activeRadius)
            return;

        nearMissAwarded = true;

        if (nearMissSound != null && AudioManager.Instance != null)
            AudioManager.Instance.PlaySFXPitched(nearMissSound, 1.18f, 0.75f);

        Haptics.Light();
        Manager?.RegisterNearMiss(nearMissPoints);
    }

    protected override void HandlePlayerInteraction(GameObject player)
    {
        if (Context != null && Context.IsSurgeActive)
        {
            if (smashVfxPrefab != null)
            {
                if (ObjectPool.Instance != null)
                {
                    GameObject vfx = ObjectPool.Instance.Get(smashVfxPrefab, transform.position, Quaternion.identity);
                    if (vfx != null)
                        ObjectPool.Instance.ReturnAfterDelay(vfx, 1.5f);
                }
                else
                {
                    GameObject vfx = Instantiate(smashVfxPrefab, transform.position, Quaternion.identity);
                    Destroy(vfx, 1.5f);
                }
            }

            if (nearMissSound != null && AudioManager.Instance != null)
                AudioManager.Instance.PlaySFXPitched(nearMissSound, 0.92f, 0.85f);

            Haptics.Medium();
            Manager.RegisterHazardSmash(smashPoints);
            gameObject.SetActive(false);
            return;
        }

        OnFail();
    }

    public override void ResetObstacle()
    {
        base.ResetObstacle();
        nearMissAwarded = false;
        hasPrevPlayerPos = false;
        gameObject.SetActive(true);
    }
}
