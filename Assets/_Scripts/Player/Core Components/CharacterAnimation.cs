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

    private void Awake()
    {
        if (animancer == null)
        {
            animancer = GetComponent<AnimancerComponent>();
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

        Vector3 currentPosition = playerTransform.localPosition;
        float distanceThreshold = moveSpeedThreshold * Time.deltaTime;
        bool isMovingFast = (currentPosition - previousPosition).sqrMagnitude > (distanceThreshold * distanceThreshold);
        previousPosition = currentPosition;

        AnimationClip targetClip = isMovingFast ? flappingClip : glideClip;

        if (targetClip != null && targetClip != currentClip)
        {
            animancer.Play(targetClip, fadeDuration);
            currentClip = targetClip;
        }
    }
}
