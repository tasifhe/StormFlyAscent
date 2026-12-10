using UnityEngine;

public class CoreCameraController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform cameraHolder;
    [SerializeField] private Transform playerTransform;

    [Header("Position Settings")]
    [SerializeField] private float positionSmoothSpeed = 5f;
    [SerializeField] private Vector3 offset = Vector3.zero;

    [Header("Rotation Settings")]
    [SerializeField] private bool enableRotation = true;
    [SerializeField] private float rotationSmoothSpeed = 5f;
    [SerializeField] private float horizontalRotationAmount = 5f;
    [SerializeField] private float verticalRotationAmount = 5f;
    [SerializeField] private float maxHorizontalRotation = 45f;
    [SerializeField] private float maxVerticalRotation = 45f;

    private void LateUpdate()
    {
        if (cameraHolder == null || playerTransform == null || Time.deltaTime <= 0f) return;

        float posT = 1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime);
        Vector3 targetPosition = cameraHolder.localPosition;
        targetPosition.x = Mathf.Lerp(cameraHolder.localPosition.x, playerTransform.localPosition.x + offset.x, posT);
        cameraHolder.localPosition = targetPosition;

        if (enableRotation)
        {
            Vector3 directionToPlayer = playerTransform.localPosition - cameraHolder.localPosition;
            float targetRotationX = Mathf.Clamp(directionToPlayer.y * verticalRotationAmount, -maxVerticalRotation, maxVerticalRotation);
            float targetRotationY = Mathf.Clamp(directionToPlayer.x * horizontalRotationAmount, -maxHorizontalRotation, maxHorizontalRotation);

            Quaternion targetRotation = Quaternion.Euler(targetRotationX, targetRotationY, 0f);
            float rotT = 1f - Mathf.Exp(-rotationSmoothSpeed * Time.deltaTime);
            cameraHolder.localRotation = Quaternion.Lerp(cameraHolder.localRotation, targetRotation, rotT);
        }
    }
}
