using UnityEngine;
using DG.Tweening;

/// <summary>
/// Animates the Main Menu backdrop with gentle breathing drift, periodic storm flashes,
/// and responsive camera/background zoom transitions between Splash, Menu, and Gameplay.
/// </summary>
public class MenuBackgroundAnimator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private RectTransform backgroundRect;
    [SerializeField] private CanvasGroup flashOverlay;

    [Header("Ambient Drift")]
    [SerializeField] private float baseScale = 1.05f;
    [SerializeField] private float driftAmplitude = 0.025f;
    [SerializeField] private float driftSpeed = 0.35f;

    [Header("Lightning Flash")]
    [SerializeField] private bool enableLightningFlash = true;
    [SerializeField] private float minFlashInterval = 5f;
    [SerializeField] private float maxFlashInterval = 9f;
    [SerializeField] private float maxFlashAlpha = 0.16f;

    private float nextFlashTime;
    private bool isTransitionTweening;
    private Tween scaleTween;
    private Sequence flashSequence;

    private void Awake()
    {
        if (backgroundRect == null)
            backgroundRect = GetComponent<RectTransform>();

        if (backgroundRect != null)
            backgroundRect.localScale = Vector3.one * baseScale;

        if (flashOverlay != null)
        {
            flashOverlay.alpha = 0f;
            flashOverlay.blocksRaycasts = false;
        }

        ScheduleNextFlash();
    }

    private void Update()
    {
        if (!isTransitionTweening && backgroundRect != null)
        {
            float breath = Mathf.Sin(Time.unscaledTime * driftSpeed) * driftAmplitude;
            float s = baseScale + breath;
            backgroundRect.localScale = new Vector3(s, s, 1f);
        }

        if (enableLightningFlash && flashOverlay != null && Time.unscaledTime >= nextFlashTime)
        {
            TriggerStormFlash();
            ScheduleNextFlash();
        }
    }

    private void OnDestroy()
    {
        scaleTween?.Kill();
        flashSequence?.Kill();
    }

    private void ScheduleNextFlash()
    {
        nextFlashTime = Time.unscaledTime + Random.Range(minFlashInterval, maxFlashInterval);
    }

    public void TriggerStormFlash()
    {
        if (flashOverlay == null) return;

        flashSequence?.Kill();
        flashOverlay.alpha = 0f;

        flashSequence = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        flashSequence.Append(flashOverlay.DOFade(maxFlashAlpha, 0.06f).SetEase(Ease.OutQuad));
        flashSequence.Append(flashOverlay.DOFade(maxFlashAlpha * 0.25f, 0.08f));
        flashSequence.Append(flashOverlay.DOFade(maxFlashAlpha * 0.85f, 0.05f));
        flashSequence.Append(flashOverlay.DOFade(0f, 0.35f).SetEase(Ease.OutQuad));
    }

    /// <summary>
    /// Subtle zoom-in and lightning accent when transitioning from Splash to Main Menu.
    /// </summary>
    public void ZoomToMenu()
    {
        if (backgroundRect == null) return;

        isTransitionTweening = true;
        scaleTween?.Kill();
        baseScale = 1.09f;
        scaleTween = backgroundRect.DOScale(baseScale, 0.6f)
            .SetEase(Ease.OutCubic)
            .SetUpdate(true)
            .SetLink(gameObject)
            .OnComplete(() => isTransitionTweening = false);

        TriggerStormFlash();
    }

    /// <summary>
    /// Forward surge zoom when Play / Fly Now is pressed.
    /// </summary>
    public void SurgeToGameplay()
    {
        if (backgroundRect == null) return;

        isTransitionTweening = true;
        scaleTween?.Kill();
        scaleTween = backgroundRect.DOScale(1.18f, 0.35f)
            .SetEase(Ease.InQuad)
            .SetUpdate(true)
            .SetLink(gameObject);
    }
}
