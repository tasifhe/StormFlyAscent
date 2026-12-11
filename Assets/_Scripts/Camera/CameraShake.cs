using UnityEngine;
using System.Collections;

/// <summary>
/// Camera shake effect for impact feedback - Works with standard Unity Camera
/// No Cinemachine required!
/// </summary>
public class CameraShake : MonoBehaviour
{
    public static CameraShake Instance { get; private set; }

    [Header("Shake Settings")]
    [SerializeField] private float shakeIntensity = 0.3f;
    [SerializeField] private float shakeFrequency = 25f;
    [SerializeField] private float shakeDuration = 0.3f;

    [Header("Camera Reference")]
    [SerializeField] private Transform cameraTransform;

    private Vector3 originalPosition;
    private bool isShaking = false;
    private Coroutine shakeCoroutine;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(this);
            return;
        }

        // Auto-find camera if not assigned
        if (cameraTransform == null)
        {
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                cameraTransform = mainCam.transform;
            }
            else
            {
                Debug.LogWarning("[CameraShake] No camera found! Assign manually.");
            }
        }
    }

    private void LateUpdate()
    {
        // Store original position when not shaking
        if (!isShaking && cameraTransform != null)
        {
            originalPosition = cameraTransform.localPosition;
        }
    }

    private void OnDisable()
    {
        StopShake();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Shake the camera with given intensity and duration (uses default shakeDuration when duration <= 0)
    /// </summary>
    public void Shake(float intensity = 1f, float duration = -1f)
    {
        if (cameraTransform == null)
        {
            Debug.LogWarning("[CameraShake] No camera transform assigned!");
            return;
        }

        if (!isShaking)
        {
            originalPosition = cameraTransform.localPosition;
        }

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }

        float effectiveDuration = duration > 0f ? duration : shakeDuration;
        shakeCoroutine = StartCoroutine(ShakeCoroutine(intensity, effectiveDuration));
    }

    private IEnumerator ShakeCoroutine(float intensity, float duration)
    {
        isShaking = true;
        float elapsed = 0f;
        float seed = Random.Range(0f, 100f);
        float safeDuration = Mathf.Max(duration, 0.01f);

        while (elapsed < safeDuration)
        {
            float damper = 1f - Mathf.Clamp01(elapsed / safeDuration);
            float sample = seed + elapsed * shakeFrequency;

            float x = (Mathf.PerlinNoise(sample, 0f) * 2f - 1f) * shakeIntensity * intensity * damper;
            float y = (Mathf.PerlinNoise(0f, sample) * 2f - 1f) * shakeIntensity * intensity * damper;
            float z = (Mathf.PerlinNoise(sample, sample) * 2f - 1f) * shakeIntensity * intensity * 0.5f * damper;

            cameraTransform.localPosition = originalPosition + new Vector3(x, y, z);

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        // Reset to original position
        cameraTransform.localPosition = originalPosition;
        isShaking = false;
        shakeCoroutine = null;
    }

    /// <summary>
    /// Quick shake for light impacts
    /// </summary>
    public void ShakeLight()
    {
        Shake(0.5f, 0.2f);
    }

    /// <summary>
    /// Medium shake for obstacle hits
    /// </summary>
    public void ShakeMedium()
    {
        Shake(1f, 0.3f);
    }

    /// <summary>
    /// Strong shake for crashes
    /// </summary>
    public void ShakeHeavy()
    {
        Shake(2f, 0.5f);
    }

    /// <summary>
    /// Stop shake immediately
    /// </summary>
    public void StopShake()
    {
        StopAllCoroutines();
        if (cameraTransform != null)
        {
            cameraTransform.localPosition = originalPosition;
        }
        isShaking = false;
    }
}
