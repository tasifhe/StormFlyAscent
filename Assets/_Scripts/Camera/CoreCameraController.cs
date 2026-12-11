using UnityEngine;

public class CoreCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private Transform playerTransform;

    [Header("Position Settings")]
    [SerializeField] private float positionSmoothSpeed = 9f;
    [SerializeField] private float horizontalFollowWeight = 0.82f;
    [SerializeField] private float verticalFollowWeight = 0.78f;
    [SerializeField] private float maxVerticalDelta = 4.2f;
    [SerializeField] private Vector3 offset = Vector3.zero;

    [Header("Rotation & Banking")]
    [SerializeField] private bool enableRotation = true;
    [SerializeField] private float rotationSmoothSpeed = 8f;
    [SerializeField] private float horizontalRotationAmount = 3.5f;
    [SerializeField] private float verticalRotationAmount = 3.0f;
    [SerializeField] private float maxHorizontalRotation = 45f;
    [SerializeField] private float maxVerticalRotation = 45f;
    [SerializeField] private float cameraRollAngle = 4.0f;

    [Header("Speed FOV Juice")]
    [SerializeField] private float maxBoostFOVBonus = 8f;
    [SerializeField] private float fovSmoothSpeed = 7f;

    private CoreMovementController movementController;
    private Camera targetCamera;
    private float initialCameraY;
    private float initialPlayerY;
    private float baseFOV = 74f;

    private void Awake()
    {
        movementController = GetComponent<CoreMovementController>();
        if (movementController == null && transform.parent != null)
            movementController = transform.parent.GetComponent<CoreMovementController>();
    }

    private void Start()
    {
        if (playerTransform != null)
            initialPlayerY = playerTransform.localPosition.y;

        if (cameraHolder != null)
        {
            initialCameraY = cameraHolder.localPosition.y;
            targetCamera = cameraHolder.GetComponentInChildren<Camera>(true);
            if (targetCamera != null)
                baseFOV = targetCamera.fieldOfView;
        }
    }

    private void LateUpdate()
    {
        if (cameraHolder == null || playerTransform == null || Time.deltaTime <= 0f) return;

        float posT = 1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime);
        Vector3 targetPosition = cameraHolder.localPosition;
        targetPosition.x = Mathf.Lerp(
            cameraHolder.localPosition.x,
            playerTransform.localPosition.x * horizontalFollowWeight + offset.x,
            posT
        );

        float desiredY = initialCameraY + Mathf.Clamp(
            (playerTransform.localPosition.y - initialPlayerY) * verticalFollowWeight,
            -maxVerticalDelta,
            maxVerticalDelta
        );
        targetPosition.y = Mathf.Lerp(cameraHolder.localPosition.y, desiredY, posT);
        cameraHolder.localPosition = targetPosition;

        if (enableRotation)
        {
            Vector3 directionToPlayer = playerTransform.localPosition - cameraHolder.localPosition;
            float targetRotationX = Mathf.Clamp(directionToPlayer.y * verticalRotationAmount, -maxVerticalRotation, maxVerticalRotation);
            float targetRotationY = Mathf.Clamp(directionToPlayer.x * horizontalRotationAmount, -maxHorizontalRotation, maxHorizontalRotation);
            float rollInput = movementController != null ? movementController.SmoothedHorizontalInput : 0f;
            float targetRollZ = -rollInput * cameraRollAngle;

            Quaternion targetRotation = Quaternion.Euler(targetRotationX, targetRotationY, targetRollZ);
            float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
            cameraHolder.localRotation = Quaternion.Lerp(cameraHolder.localRotation, targetRotation, rotT);
        }

        if (targetCamera != null && movementController != null)
        {
            float desiredFOV = baseFOV + (movementController.NormalizedSpeedFactor * maxBoostFOVBonus);
            float fovT = 1f - Mathf.Exp(-fovSmoothSpeed * Time.deltaTime);
            targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, desiredFOV, fovT);
        }
    }
}
