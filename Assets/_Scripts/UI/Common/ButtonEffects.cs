using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DG.Tweening;

/// <summary>
/// Adds responsive DOTween spring feedback, audio, and light haptics to UI buttons
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonEffects : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    [Header("Scale Animation")]
    [SerializeField] private bool useScaleEffect = true;
    [SerializeField] private float hoverScale = 1.04f;
    [SerializeField] private float pressScale = 0.93f;
    [SerializeField] private float scaleDuration = 0.14f;
    
    [Header("Color Animation")]
    [SerializeField] private bool useColorEffect = false;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color hoverColor = Color.yellow;
    [SerializeField] private Color pressColor = Color.gray;
    
    [Header("Audio")]
    [SerializeField] private AudioClip hoverSound;
    [SerializeField] private AudioClip clickSound;
    
    private Vector3 originalScale;
    private Image buttonImage;
    private Button button;
    private AudioSource audioSource;
    private bool isPressed = false;
    private bool isHovered = false;
    
    private void Awake()
    {
        button = GetComponent<Button>();
        buttonImage = GetComponent<Image>();
        originalScale = transform.localScale;
        
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null && (hoverSound != null || clickSound != null))
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
    }
    
    private void AnimateScale(Vector3 target, Ease ease)
    {
        if (!useScaleEffect) return;
        transform.DOKill();
        transform.DOScale(target, scaleDuration).SetEase(ease).SetUpdate(true).SetLink(gameObject);
    }
    
    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!button.interactable) return;
        
        isHovered = true;
        AnimateScale(originalScale * hoverScale, Ease.OutQuad);
        
        if (useColorEffect && buttonImage != null)
        {
            buttonImage.color = hoverColor;
        }
        
        PlaySound(hoverSound);
    }
    
    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        
        if (!isPressed)
        {
            AnimateScale(originalScale, Ease.OutQuad);
        }
        
        if (useColorEffect && buttonImage != null)
        {
            buttonImage.color = normalColor;
        }
    }
    
    public void OnPointerDown(PointerEventData eventData)
    {
        if (!button.interactable) return;
        
        isPressed = true;
        AnimateScale(originalScale * pressScale, Ease.OutQuad);
        
        if (useColorEffect && buttonImage != null)
        {
            buttonImage.color = pressColor;
        }

        if (clickSound != null)
        {
            PlaySound(clickSound);
        }
        else if (UIAudioManager.Instance != null)
        {
            UIAudioManager.Instance.PlayButtonClick();
        }

        if (HapticFeedback.Instance != null)
        {
            HapticFeedback.Instance.VibrateLight();
        }
    }
    
    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        
        AnimateScale(isHovered ? originalScale * hoverScale : originalScale, Ease.OutBack);
        
        if (useColorEffect && buttonImage != null)
        {
            buttonImage.color = isHovered ? hoverColor : normalColor;
        }
    }
    
    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null)
        {
            audioSource.PlayOneShot(clip);
        }
    }
    
    private void OnDisable()
    {
        transform.DOKill();
        transform.localScale = originalScale;
        isPressed = false;
        isHovered = false;
        if (useColorEffect && buttonImage != null)
        {
            buttonImage.color = normalColor;
        }
    }

    private void OnDestroy()
    {
        transform.DOKill();
    }
}
