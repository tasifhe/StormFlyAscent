using UnityEngine;

/// <summary>
/// Controls silky tapered wingtip slipstreams, tail trails, and wingtip particle motes
/// that attach dynamically onto real bird wing/tail bones across all playable bird rigs.
/// </summary>
public class BirdTrailController : MonoBehaviour
{
    [Tooltip("This scene's ObstacleManager (score, lives, Storm Surge). Wired in the scene.")]
    [SerializeField] private ObstacleManager obstacleManager;

    [Header("Trails & Wingtip Particles")]
    [SerializeField] private TrailRenderer[] wingTrails;
    [SerializeField] private TrailRenderer tailTrail;
    [SerializeField] private TrailRenderer[] surgeTrails;
    [SerializeField] private ParticleSystem[] wingParticles;

    [Header("Dynamic Sizing & Tint")]
    [SerializeField] private float baseWingWidth = 0.18f;
    [SerializeField] private float baseTailWidth = 0.12f;
    [SerializeField] private Color normalWingColor = new Color(0.86f, 0.96f, 1f, 0.5f);
    [SerializeField] private Color normalTailColor = new Color(0.75f, 0.92f, 1f, 0.28f);
    [SerializeField] private Color surgeWingColor = new Color(1f, 0.84f, 0.25f, 0.96f);

    private CoreMovementController movementController;
    private Transform fallbackParent;
    private Transform attachedRigRoot;
    private bool subscribedToSurge;
    private bool isSurging;

    private void Awake()
    {
        movementController = GetComponent<CoreMovementController>();
        if (movementController == null)
            movementController = GetComponentInParent<CoreMovementController>();

        CacheFallbackParent();
    }

    private void Start()
    {
        if (attachedRigRoot == null)
        {
            Transform gfx = transform.Find("Player GFX");
            if (gfx != null)
                AttachToBirdRig(gfx);
        }
        ApplyColors(isSurging);
    }

    private int suppressEmitFrames;
    private ParticleSystem.Particle[] particleBuffer; // reused across origin resets to avoid GC spikes
    private readonly System.Collections.Generic.List<ParticleSystem> particleSystemsCache = new System.Collections.Generic.List<ParticleSystem>();
    private Vector3 lastWorldPos;
    private bool hasLastWorldPos;

    private void OnEnable()
    {
        hasLastWorldPos = false;
        ClearTrails();
        TrySubscribe();
        Dreamteck.Forever.OriginReset.onOriginOffset += HandleOriginOffset;
    }

    private void OnDisable()
    {
        Dreamteck.Forever.OriginReset.onOriginOffset -= HandleOriginOffset;
        if (subscribedToSurge && obstacleManager != null)
        {
            obstacleManager.OnStormSurgeChanged -= HandleStormSurgeChanged;
            subscribedToSurge = false;
        }
    }

    /// <summary>
    /// Shifts a world-space particle array by -delta so it follows a floating-origin reset.
    /// </summary>
    public static void ShiftParticles(ParticleSystem.Particle[] particles, int count, Vector3 delta)
    {
        if (particles == null) return;
        int n = Mathf.Min(count, particles.Length);
        for (int i = 0; i < n; i++)
            particles[i].position -= delta;
    }

    private void HandleOriginOffset(Vector3 delta)
    {
        // World was translated by -delta: move all world-space particles with it and drop stretched trail segments.
        GetComponentsInChildren(true, particleSystemsCache);
        for (int i = 0; i < particleSystemsCache.Count; i++)
        {
            ParticleSystem ps = particleSystemsCache[i];
            if (ps == null || ps.main.simulationSpace != ParticleSystemSimulationSpace.World)
                continue;

            int max = ps.main.maxParticles;
            if (max <= 0) continue;
            if (particleBuffer == null || particleBuffer.Length < max)
                particleBuffer = new ParticleSystem.Particle[max];
            int count = ps.GetParticles(particleBuffer);
            if (count <= 0) continue;
            ShiftParticles(particleBuffer, count, delta);
            ps.SetParticles(particleBuffer, count);
        }

        hasLastWorldPos = false;
        ClearTrails();
        suppressEmitFrames = 2;
        SetTrailEmitting(false);
    }

    private void SetTrailEmitting(bool value)
    {
        if (wingTrails != null)
            for (int i = 0; i < wingTrails.Length; i++)
                if (wingTrails[i] != null) wingTrails[i].emitting = value;
        if (tailTrail != null) tailTrail.emitting = value;
        if (surgeTrails != null)
            for (int i = 0; i < surgeTrails.Length; i++)
                if (surgeTrails[i] != null) surgeTrails[i].emitting = value && isSurging;
    }

    private void OnDestroy()
    {
        DetachToFallbackParent();
    }

    private void CacheFallbackParent()
    {
        if (fallbackParent != null) return;
        if (wingTrails != null && wingTrails.Length > 0 && wingTrails[0] != null)
            fallbackParent = wingTrails[0].transform.parent;
        else if (tailTrail != null)
            fallbackParent = tailTrail.transform.parent;
    }

    /// <summary>
    /// Locates left/right wingtip hand bones and tail root bone across any bird prefab in BirdCatalog.
    /// </summary>
    public static bool TryFindBirdTrailAnchors(
        Transform birdRoot,
        out Transform leftWing,
        out Transform rightWing,
        out Transform tailAnchor)
    {
        leftWing = null;
        rightWing = null;
        tailAnchor = null;

        if (birdRoot == null)
            return false;

        Transform[] all = birdRoot.GetComponentsInChildren<Transform>(true);
        Transform fallbackLeft = null;
        Transform fallbackRight = null;
        Transform fallbackTail = null;

        for (int i = 0; i < all.Length; i++)
        {
            Transform candidate = all[i];
            if (candidate == null) continue;
            string n = candidate.name.ToLowerInvariant();

            if (leftWing == null && (n.Contains("l hand") || n == "hand.l"))
                leftWing = candidate;
            else if (fallbackLeft == null && (n == "finger_l" || n == "finger_ctrl_l" || n == "arm_l" || n.Contains("wingleft") || (n.Contains("left") && n.Contains("hand"))))
                fallbackLeft = candidate;

            if (rightWing == null && (n.Contains("r hand") || n == "hand.r"))
                rightWing = candidate;
            else if (fallbackRight == null && (n == "finger_r" || n == "finger_ctrl_r" || n == "arm_r" || n.Contains("wingright") || (n.Contains("right") && n.Contains("hand"))))
                fallbackRight = candidate;

            if (!n.Contains("ponytail") && n.Contains("tail") && !n.EndsWith("_end"))
            {
                if (tailAnchor == null && (n.EndsWith("tail") || n.Contains("_ tail") || n == "tail01" || n == "tail02_ctrl" || n == "c_tail_00.x"))
                    tailAnchor = candidate;
                else if (fallbackTail == null)
                    fallbackTail = candidate;
            }
        }

        if (leftWing == null) leftWing = fallbackLeft;
        if (rightWing == null) rightWing = fallbackRight;
        if (tailAnchor == null) tailAnchor = fallbackTail;

        return leftWing != null && rightWing != null;
    }

    /// <summary>
    /// Temporarily returns trail emitters to BirdTrailRig before BirdVisualLoader destroys an old model.
    /// </summary>
    public void DetachToFallbackParent()
    {
        CacheFallbackParent();
        if (fallbackParent == null) return;

        if (wingTrails != null)
        {
            for (int i = 0; i < wingTrails.Length; i++)
            {
                if (wingTrails[i] != null)
                    wingTrails[i].transform.SetParent(fallbackParent, false);
            }
        }
        if (tailTrail != null)
            tailTrail.transform.SetParent(fallbackParent, false);
        attachedRigRoot = null;
    }

    /// <summary>
    /// Attaches wingtip trails, particle emitters, and tail ribbon directly onto the active bird's skeleton.
    /// </summary>
    public void AttachToBirdRig(Transform birdRoot)
    {
        CacheFallbackParent();
        if (birdRoot == null) return;

        attachedRigRoot = birdRoot;

        if (TryFindBirdTrailAnchors(birdRoot, out Transform leftWing, out Transform rightWing, out Transform tailAnchor))
        {
            if (wingTrails != null)
            {
                if (wingTrails.Length > 0 && wingTrails[0] != null && leftWing != null)
                {
                    wingTrails[0].transform.SetParent(leftWing, false);
                    wingTrails[0].transform.localPosition = Vector3.zero;
                    wingTrails[0].Clear();
                }
                if (wingTrails.Length > 1 && wingTrails[1] != null && rightWing != null)
                {
                    wingTrails[1].transform.SetParent(rightWing, false);
                    wingTrails[1].transform.localPosition = Vector3.zero;
                    wingTrails[1].Clear();
                }
            }

            if (tailTrail != null && tailAnchor != null)
            {
                tailTrail.transform.SetParent(tailAnchor, false);
                tailTrail.transform.localPosition = Vector3.zero;
                tailTrail.Clear();
            }
        }
    }

    private void TrySubscribe()
    {
        if (subscribedToSurge || obstacleManager == null)
            return;

        obstacleManager.OnStormSurgeChanged += HandleStormSurgeChanged;
        subscribedToSurge = true;
        HandleStormSurgeChanged(obstacleManager.IsStormSurgeActive);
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

        ApplyColors(active);
    }

    private void ApplyColors(bool surging)
    {
        Color wingTint = surging ? surgeWingColor : normalWingColor;
        Color wingEnd = new Color(wingTint.r, wingTint.g, wingTint.b, 0f);
        if (wingTrails != null)
        {
            for (int i = 0; i < wingTrails.Length; i++)
            {
                if (wingTrails[i] == null) continue;
                wingTrails[i].startColor = wingTint;
                wingTrails[i].endColor = wingEnd;
            }
        }

        Color tailTint = surging ? new Color(surgeWingColor.r, surgeWingColor.g, surgeWingColor.b, 0.45f) : normalTailColor;
        if (tailTrail != null)
        {
            tailTrail.startColor = tailTint;
            tailTrail.endColor = new Color(tailTint.r, tailTint.g, tailTint.b, 0f);
        }

        if (wingParticles != null)
        {
            Color moteColor = surging ? new Color(1f, 0.88f, 0.35f, 0.92f) : new Color(0.86f, 0.96f, 1f, 0.72f);
            for (int i = 0; i < wingParticles.Length; i++)
            {
                ParticleSystem ps = wingParticles[i];
                if (ps == null) continue;
                var main = ps.main;
                main.startColor = moteColor;
                main.startSize = surging ? 0.30f : 0.20f;
            }
        }
    }

    private void Update()
    {
        if (!subscribedToSurge)
            TrySubscribe();

        if (suppressEmitFrames > 0)
        {
            suppressEmitFrames--;
            if (suppressEmitFrames == 0)
            {
                ClearTrails();
                SetTrailEmitting(true);
            }
        }
        else if (Time.unscaledDeltaTime > 0.1f)
        {
            // Level-generation hitch: never let a trail connect across a long frame gap.
            ClearTrails();
        }

        float speedFactor = movementController != null ? movementController.NormalizedSpeedFactor : 0f;
        float bankFactor = movementController != null ? Mathf.Abs(movementController.HorizontalInput) : 0f;
        float energy = Mathf.Clamp01(speedFactor * 0.65f + bankFactor * 0.45f);
        float mult = Mathf.Lerp(0.82f, 1.32f, energy);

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
            tailTrail.widthMultiplier = baseTailWidth * Mathf.Lerp(0.80f, 1.25f, speedFactor);
            if (suppressEmitFrames == 0) tailTrail.emitting = true;
        }

        if (wingParticles != null)
        {
            float targetRate = isSurging ? 48f : Mathf.Lerp(16f, 28f, energy);
            for (int i = 0; i < wingParticles.Length; i++)
            {
                ParticleSystem ps = wingParticles[i];
                if (ps == null) continue;
                var em = ps.emission;
                em.rateOverTime = targetRate;
            }
        }
    }

    private void LateUpdate()
    {
        Vector3 currentPos = transform.position;
        if (hasLastWorldPos && (currentPos - lastWorldPos).sqrMagnitude > 100f)
        {
            ClearTrails();
            suppressEmitFrames = 2;
            SetTrailEmitting(false);
        }

        lastWorldPos = currentPos;
        hasLastWorldPos = true;
    }
}
