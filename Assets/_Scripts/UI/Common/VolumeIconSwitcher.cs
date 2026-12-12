using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows an "on" or "off" icon for a volume slider (e.g. speaker / muted speaker) and keeps it in sync,
/// including when settings code sets the slider with SetValueWithoutNotify.
/// Put it on the icon Image and assign the slider; works for any volume row.
/// </summary>
[RequireComponent(typeof(Image))]
public class VolumeIconSwitcher : MonoBehaviour
{
    [SerializeField] private Slider slider;
    [SerializeField] private Sprite onSprite;
    [SerializeField] private Sprite offSprite;
    [Tooltip("Slider values at or below this count as muted.")]
    [SerializeField, Range(0f, 0.2f)] private float muteThreshold = 0.001f;

    private Image icon;

    /// <summary>True when the given slider value should show the muted icon.</summary>
    public static bool IsMuted(float value, float threshold) => value <= threshold;

    private void Awake() => icon = GetComponent<Image>();

    private void OnEnable() => Sync();

    private void LateUpdate() => Sync();

    private void Sync()
    {
        if (slider == null || icon == null)
            return;

        Sprite target = IsMuted(slider.value, muteThreshold) ? offSprite : onSprite;
        if (target != null && icon.sprite != target)
            icon.sprite = target;
    }
}
