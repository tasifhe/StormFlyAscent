using UnityEngine;
using Animancer;

public class CharacterAnimation : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AnimancerComponent animancer;
    [SerializeField] private Transform playerTransform;

    [Header("Animation Clips")]
    [SerializeField] private AnimationClip flappingClip;
    [SerializeField] private AnimationClip glideClip;

    [Header("Settings")]
    [SerializeField] private float moveSpeedThreshold = 0.5f;
    [SerializeField] private float fadeDuration = 0.25f;

    private AnimationClip currentClip;
    private Vector3 previousPosition;
    private CoreMovementController movementController;

    private void Awake()
    {
        if (animancer == null)
        {
            animancer = GetComponent<AnimancerComponent>();
        }

        movementController = GetComponent<CoreMovementController>();
        if (movementController == null && transform.parent != null)
        {
            movementController = transform.parent.GetComponent<CoreMovementController>();
        }

        if (playerTransform != null)
        {
            previousPosition = playerTransform.localPosition;
        }
    }

    public void SetVisualRig(AnimancerComponent newAnimancer, AnimationClip newFlap, AnimationClip newGlide)
    {
        if (newAnimancer != null)
            animancer = newAnimancer;
        if (newFlap != null)
            flappingClip = newFlap;
        if (newGlide != null)
            glideClip = newGlide;
        currentClip = null;
    }

    private void Update()
    {
        if (animancer == null || playerTransform == null || Time.deltaTime <= 0f) return;

        bool shouldFlap;
        if (movementController != null)
        {
            float v = movementController.VerticalInput;
            float h = movementController.HorizontalInput;
            // Flap actively on climb or sharp bank; glide gracefully when diving or cruising level
            shouldFlap = v > 0.14f || (v >= -0.14f && Mathf.Abs(h) > 0.55f);
        }
        else
        {
            Vector3 currentPosition = playerTransform.localPosition;
            float distanceThreshold = moveSpeedThreshold * Time.deltaTime;
            shouldFlap = (currentPosition - previousPosition).sqrMagnitude > (distanceThreshold * distanceThreshold);
            previousPosition = currentPosition;
        }

        AnimationClip targetClip = shouldFlap ? flappingClip : glideClip;

        if (targetClip != null && targetClip != currentClip)
        {
            animancer.Play(targetClip, fadeDuration);
            currentClip = targetClip;
        }
    }
}
