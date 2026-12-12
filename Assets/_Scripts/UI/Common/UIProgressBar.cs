using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Reusable 9-sliced Layer Lab progress bar wrapper that resizes fill anchors cleanly inside a FillArea
/// so rounded caps never taper or distort at partial values.
/// </summary>
public class UIProgressBar : MonoBehaviour
{
    [SerializeField] private RectTransform fillRect;
    [SerializeField] private Image fillImage;
    [SerializeField] private Slider slider;
    [SerializeField] private float minVisibleRatio = 0.06f;

    private Tween activeTween;
    private float currentValue;

    public float CurrentValue => currentValue;

    public void Configure(RectTransform fillRectTransform, Image fillImg, Slider attachedSlider = null, float minRatio = 0.06f)
    {
        fillRect = fillRectTransform;
        fillImage = fillImg;
        slider = attachedSlider;
        minVisibleRatio = minRatio;
    }

    public void SetValue(float normalized, bool animate = true, float duration = 0.28f)
    {
        float target = Mathf.Clamp01(normalized);
        activeTween?.Kill();

        if (!animate || !Application.isPlaying || duration <= 0.001f)
        {
            ApplyImmediate(target);
            return;
        }

        float start = currentValue;
        activeTween = DOTween.To(() => start, v =>
        {
            start = v;
            ApplyImmediate(v);
        }, target, duration)
        .SetEase(Ease.OutCubic)
        .SetUpdate(true)
        .SetLink(gameObject);
    }

    public void SetFillColor(Color color)
    {
        if (fillImage != null)
            fillImage.color = color;
    }

    public void SetFillSprite(Sprite sprite)
    {
        if (fillImage != null && sprite != null)
            fillImage.sprite = sprite;
    }

    private void ApplyImmediate(float normalized)
    {
        currentValue = Mathf.Clamp01(normalized);

        if (slider != null)
        {
            slider.SetValueWithoutNotify(currentValue);
        }

        if (fillRect != null)
        {
            bool visible = currentValue > 0.001f;
            if (fillRect.gameObject.activeSelf != visible)
                fillRect.gameObject.SetActive(visible);

            if (visible)
            {
                float clampedAnchorX = Mathf.Max(minVisibleRatio, currentValue);
                fillRect.anchorMin = Vector2.zero;
                fillRect.anchorMax = new Vector2(clampedAnchorX, 1f);
                fillRect.offsetMin = Vector2.zero;
                fillRect.offsetMax = Vector2.zero;
            }
        }
    }

    private void OnDestroy()
    {
        activeTween?.Kill();
    }
}
