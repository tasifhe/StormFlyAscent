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
    private Transform cachedPlayer;

    public void ConfigureArcIndex(int index)
    {
        arcIndex = Mathf.Max(0, index);
    }

    public void ResetPickup()
    {
        collected = false;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (collected || Time.deltaTime <= 0f)
            return;

        transform.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.Self);

        if (cachedPlayer == null)
            cachedPlayer = PlayerDetectionUtility.GetOrFindPlayer();

        if (cachedPlayer == null)
            return;

        float activeRadius = baseMagnetRadius;
        if (ObstacleManager.Instance != null)
        {
            if (ObstacleManager.Instance.IsStormSurgeActive)
                activeRadius = surgeMagnetRadius;
            else if (ObstacleManager.Instance.ActiveBirdPerk == BirdPerkType.CoinMagnet)
                activeRadius = perkMagnetRadius;
        }

        Vector3 toPlayer = cachedPlayer.position - transform.position;
        float distSq = toPlayer.sqrMagnitude;
        if (distSq <= collectDistance * collectDistance)
        {
            Collect();
            return;
        }

        if (distSq <= activeRadius * activeRadius)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                cachedPlayer.position,
                magnetPullSpeed * Time.deltaTime
            );
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected)
            return;

        if (PlayerDetectionUtility.IsPlayer(other, out Transform playerTransform))
        {
            cachedPlayer = playerTransform;
            Collect();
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

        if (HapticFeedback.Instance != null)
            HapticFeedback.Instance.VibrateLight();

        if (ObstacleManager.Instance != null)
            ObstacleManager.Instance.CollectCoin(coinValue);

        gameObject.SetActive(false);
    }
}
