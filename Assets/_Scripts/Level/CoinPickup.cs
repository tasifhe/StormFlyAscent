using UnityEngine;

/// <summary>
/// Collectible coin placed along flight arcs between rings with magnet attraction and pentatonic pickup audio.
/// </summary>
public class CoinPickup : MonoBehaviour
{
    [Header("Reward & Feel")]
    [SerializeField] private int coinValue = 1;
    [SerializeField] private float spinSpeed = 160f;
    [SerializeField] private float baseMagnetRadius = 3.8f;
    [SerializeField] private float perkMagnetRadius = 9.5f;
    [SerializeField] private float surgeMagnetRadius = 14f;
    [SerializeField] private float magnetPullSpeed = 38f;
    [SerializeField] private float collectDistance = 1.6f;

    [Header("Audio & VFX")]
    [SerializeField] private AudioClip collectSound;
    [SerializeField] private GameObject collectVfxPrefab;

    public GameObject CollectVfxPrefab => collectVfxPrefab;

    private bool collected;
    private int arcIndex;
    private GameplayContext context;
    private Vector3 prevPlayerCenter;
    private bool hasPrevPlayerPos;

    private const float MaxFrameTravel = 35f;

    public float CollectDistance => collectDistance;

    /// <summary>Receives the scene's gameplay dependencies. Called by the spawner.</summary>
    public void Inject(GameplayContext gameplayContext)
    {
        context = gameplayContext;
    }

    public void ConfigureArcIndex(int index)
    {
        arcIndex = Mathf.Max(0, index);
    }

    public void ResetPickup()
    {
        collected = false;
        hasPrevPlayerPos = false;
        gameObject.SetActive(true);
    }

    private void OnEnable()
    {
        hasPrevPlayerPos = false;
    }

    private void Update()
    {
        if (collected || Time.deltaTime <= 0f)
            return;
        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);
    }

    // LateUpdate: tests against where the bird actually is this frame.
    private void LateUpdate()
    {
        if (collected || Time.deltaTime <= 0f)
            return;

        FlightHitbox hitbox = context?.PlayerHitbox;
        if (hitbox == null)
            return;

        Vector3 playerCenter = hitbox.WorldCenter;
        Vector3 prev = hasPrevPlayerPos && (playerCenter - prevPlayerCenter).sqrMagnitude <= MaxFrameTravel * MaxFrameTravel
            ? prevPlayerCenter
            : playerCenter;
        prevPlayerCenter = playerCenter;
        hasPrevPlayerPos = true;

        // Swept along this frame's flight path, so a fast bird cannot skip over a coin between frames.
        if (FlightHitGeometry.DistanceToSegment(transform.position, prev, playerCenter) <= collectDistance)
        {
            Collect();
            return;
        }

        float activeRadius = baseMagnetRadius;
        if (context.IsSurgeActive)
            activeRadius = surgeMagnetRadius;
        else if (context.ActivePerk == BirdPerkType.CoinMagnet)
            activeRadius = perkMagnetRadius;

        if ((playerCenter - transform.position).sqrMagnitude <= activeRadius * activeRadius)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                playerCenter,
                magnetPullSpeed * Time.deltaTime
            );
        }
    }

    private void Collect()
    {
        if (collected)
            return;
        collected = true;

        if (collectSound != null && AudioManager.Instance != null)
        {
            float pitch = ObstacleManager.GetPentatonicPitch(arcIndex);
            AudioManager.Instance.PlaySFXPitched(collectSound, pitch, 0.7f);
        }

        if (collectVfxPrefab != null)
        {
            if (ObjectPool.Instance != null)
            {
                GameObject vfx = ObjectPool.Instance.Get(collectVfxPrefab, transform.position, Quaternion.identity);
                if (vfx != null)
                    ObjectPool.Instance.ReturnAfterDelay(vfx, 1.2f);
            }
            else
            {
                GameObject vfx = Instantiate(collectVfxPrefab, transform.position, Quaternion.identity);
                Destroy(vfx, 1.2f);
            }
        }

        Haptics.Light();
        context?.Obstacles?.CollectCoin(coinValue);

        gameObject.SetActive(false);
    }
}
