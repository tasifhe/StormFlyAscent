using UnityEngine;

public class CoreCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private Transform playerTransform;

    [Header("Position Settings")]
    [SerializeField] private float positionSmoothSpeed = 6f;
    [SerializeField] private float verticalFollowWeight = 0.45f;
    [SerializeField] private float maxVerticalDelta = 2.5f;
    [SerializeField] private Vector3 offset = Vector3.zero;

    [Header("Rotation & Banking")]
    [SerializeField] private bool enableRotation = true;
    [SerializeField] private float rotationSmoothSpeed = 6f;
    [SerializeField] private float horizontalRotationAmount = 5f;
    [SerializeField] private float verticalRotationAmount = 5f;
    [SerializeField] private float maxHorizontalRotation = 45f;
    [SerializeField] private float maxVerticalRotation = 45f;
    [SerializeField] private float cameraRollAngle = 3.5f;

    [Header("Speed FOV Juice")]
    [SerializeField] private float maxBoostFOVBonus = 8f;
    [SerializeField] private float fovSmoothSpeed = 6f;

    private CoreMovementController movementController;
    private Camera targetCamera;
    private float initialCameraY;
    private float baseFOV = 90f;

    private void Awake()
    {
        movementController = GetComponent<CoreMovementController>();
        if (movementController == null && transform.parent != null)
            movementController = transform.parent.GetComponent<CoreMovementController>();
    }

    private void Start()
    {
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
        targetPosition.x = Mathf.Lerp(cameraHolder.localPosition.x, playerTransform.localPosition.x + offset.x, posT);

        float desiredY = initialCameraY + Mathf.Clamp(
            (playerTransform.localPosition.y - 2.5f) * verticalFollowWeight,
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
