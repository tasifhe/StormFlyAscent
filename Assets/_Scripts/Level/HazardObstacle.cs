using UnityEngine;

/// <summary>
/// Active canyon hazard (e.g. Crystal Spire) to dodge around between ring chains.
/// Uses swept high-speed collision checking to prevent tunneling, awards Near Miss on close passes,
/// and smashes cleanly during Storm Surge.
/// </summary>
public class HazardObstacle : ObstacleBase
{
    [Header("Motion & Near-Miss Settings")]
    [SerializeField] private float spinSpeed = 45f;
    [SerializeField] private float bobAmplitude = 0.35f;
    [SerializeField] private float bobSpeed = 2.0f;
    [SerializeField] private float hitRadiusXZ = 1.20f;
    [SerializeField] private float hitHalfHeight = 2.10f;
    [SerializeField] private float baseNearMissRadius = 3.6f;
    [SerializeField] private float crowNearMissRadius = 4.8f;
    [SerializeField] private int nearMissPoints = 25;
    [SerializeField] private int smashPoints = 30;

    [Header("Audio & VFX")]
    [SerializeField] private AudioClip nearMissSound;
    [SerializeField] private GameObject smashVfxPrefab;

    public GameObject SmashVfxPrefab => smashVfxPrefab;

    private bool nearMissAwarded = false;
    private Transform cachedPlayer;
    private Vector3 startLocalPosition;
    private bool startPosCached = false;
    private Vector3 prevPlayerWorldPos;
    private bool hasPrevPlayerPos = false;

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

        if (hasBeenTriggered)
            return;

        if (cachedPlayer == null)
            cachedPlayer = PlayerDetectionUtility.GetOrFindPlayer();

        if (cachedPlayer == null)
            return;

        Vector3 currPlayerPos = cachedPlayer.position;
        if (!hasPrevPlayerPos)
        {
            prevPlayerWorldPos = currPlayerPos;
            hasPrevPlayerPos = true;
        }
        else if ((currPlayerPos - prevPlayerWorldPos).sqrMagnitude <= 35f * 35f)
        {
            // Swept segment-vs-cylinder check so fast movement never tunnels past a spire
            Vector3 seg = currPlayerPos - prevPlayerWorldPos;
            float segLenSq = seg.sqrMagnitude;
            float t = segLenSq > 0.00001f
                ? Mathf.Clamp01(Vector3.Dot(transform.position - prevPlayerWorldPos, seg) / segLenSq)
                : 0f;
            Vector3 closest = prevPlayerWorldPos + seg * t;
            float dxz = (closest.x - transform.position.x) * (closest.x - transform.position.x)
                      + (closest.z - transform.position.z) * (closest.z - transform.position.z);

            if (Mathf.Abs(closest.y - transform.position.y) <= hitHalfHeight && dxz <= hitRadiusXZ * hitRadiusXZ)
            {
                hasBeenTriggered = true;
                prevPlayerWorldPos = currPlayerPos;
                HandlePlayerInteraction(cachedPlayer.gameObject);
                return;
            }
        }
        prevPlayerWorldPos = currPlayerPos;

        if (nearMissAwarded)
            return;

        // Player just flew past the hazard forward plane without triggering a collision
        Vector3 offset = currPlayerPos - transform.position;
        if (Vector3.Dot(offset, transform.forward) > 0.35f)
        {
            float xyDistSq = offset.x * offset.x + offset.y * offset.y;

            float activeRadius = (ObstacleManager.Instance != null && ObstacleManager.Instance.ActiveBirdPerk == BirdPerkType.CoinMagnet)
                ? crowNearMissRadius
                : baseNearMissRadius;

            if (xyDistSq <= activeRadius * activeRadius)
            {
                nearMissAwarded = true;

                if (nearMissSound != null && AudioManager.Instance != null)
                    AudioManager.Instance.PlaySFXPitched(nearMissSound, 1.18f, 0.75f);

                if (HapticFeedback.Instance != null)
                    HapticFeedback.Instance.VibrateLight();

                ObstacleManager.Instance?.RegisterNearMiss(nearMissPoints);
            }
        }
    }

    protected override void HandlePlayerInteraction(GameObject player)
    {
        if (ObstacleManager.Instance != null && ObstacleManager.Instance.IsStormSurgeActive)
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

            if (HapticFeedback.Instance != null)
                HapticFeedback.Instance.VibrateMedium();

            ObstacleManager.Instance.RegisterHazardSmash(smashPoints);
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
