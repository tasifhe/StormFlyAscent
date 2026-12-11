using UnityEngine;

/// <summary>
/// Controls sleek tapered wingtip slipstreams and tail trail VFX that scale dynamically
/// with bird speed, banking angle, and Storm Surge state.
/// </summary>
public class BirdTrailController : MonoBehaviour
{
    [Header("Trails")]
    [SerializeField] private TrailRenderer[] wingTrails;
    [SerializeField] private TrailRenderer tailTrail;
    [SerializeField] private TrailRenderer[] surgeTrails;

    [Header("Dynamic Sizing & Tint")]
    [SerializeField] private float baseWingWidth = 0.14f;
    [SerializeField] private float baseTailWidth = 0.22f;
    [SerializeField] private Color normalWingColor = new Color(0.86f, 0.96f, 1f, 0.85f);
    [SerializeField] private Color surgeWingColor = new Color(1f, 0.82f, 0.24f, 0.95f);

    private CoreMovementController movementController;
    private bool subscribedToSurge;
    private bool isSurging;

    private void Awake()
    {
        movementController = GetComponent<CoreMovementController>();
        if (movementController == null)
            movementController = GetComponentInParent<CoreMovementController>();
    }

    private void OnEnable()
    {
        ClearTrails();
        TrySubscribe();
    }

    private void OnDisable()
    {
        if (subscribedToSurge && ObstacleManager.Instance != null)
        {
            ObstacleManager.Instance.OnStormSurgeChanged -= HandleStormSurgeChanged;
            subscribedToSurge = false;
        }
    }

    private void TrySubscribe()
    {
        if (subscribedToSurge || ObstacleManager.Instance == null)
            return;

        ObstacleManager.Instance.OnStormSurgeChanged += HandleStormSurgeChanged;
        subscribedToSurge = true;
        HandleStormSurgeChanged(ObstacleManager.Instance.IsStormSurgeActive);
    }

    public void ClearTrails()
    {
        if (wingTrails != null)
        {
            for (int i = 0; i < wingTrails.Length; i++)
                wingTrails[i]?.Clear();
        }
        tailTrail?.Clear();
        if (surgeTrails != null)
        {
            for (int i = 0; i < surgeTrails.Length; i++)
                surgeTrails[i]?.Clear();
        }
    }

    private void HandleStormSurgeChanged(bool active)
    {
        isSurging = active;

        if (surgeTrails != null)
        {
            for (int i = 0; i < surgeTrails.Length; i++)
            {
                if (surgeTrails[i] == null) continue;
                if (active) surgeTrails[i].Clear();
                surgeTrails[i].emitting = active;
            }
        }

        Color wingTint = active ? surgeWingColor : normalWingColor;
        if (wingTrails != null)
        {
            for (int i = 0; i < wingTrails.Length; i++)
            {
                if (wingTrails[i] == null) continue;
                wingTrails[i].startColor = wingTint;
                wingTrails[i].endColor = new Color(wingTint.r, wingTint.g, wingTint.b, 0f);
            }
        }
    }

    private void Update()
    {
        if (!subscribedToSurge)
            TrySubscribe();

        float speedFactor = movementController != null ? movementController.NormalizedSpeedFactor : 0f;
        float bankFactor = movementController != null ? Mathf.Abs(movementController.HorizontalInput) : 0f;
        float mult = Mathf.Lerp(0.78f, 1.30f, Mathf.Clamp01(speedFactor * 0.65f + bankFactor * 0.45f));

        if (wingTrails != null)
        {
            for (int i = 0; i < wingTrails.Length; i++)
            {
                if (wingTrails[i] != null)
                    wingTrails[i].widthMultiplier = baseWingWidth * mult;
            }
        }

        if (tailTrail != null)
        {
            tailTrail.widthMultiplier = baseTailWidth * Mathf.Lerp(0.85f, 1.35f, speedFactor);
            tailTrail.emitting = true;
        }
    }
}
