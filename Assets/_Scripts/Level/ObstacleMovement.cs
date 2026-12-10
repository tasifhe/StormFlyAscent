using UnityEngine;

/// <summary>
/// Controls obstacle movement patterns (static, up/down, left/right)
/// MOBILE OPTIMIZED: LOD system, cached calculations, reduced Update overhead
/// </summary>
public class ObstacleMovement : MonoBehaviour
{
    public enum MovementType
    {
        Static,
        VerticalOscillate,      // Up and down
        HorizontalOscillate,    // Left and right
        DiagonalOscillate,      // Diagonal movement
        Circular                // Circular motion
    }
    
    [Header("Movement Settings")]
    [Tooltip("Type of movement for this obstacle")]
    public MovementType movementType = MovementType.Static;
    
    [Header("Oscillation Settings")]
    [Tooltip("Distance to move from starting position")]
    public float moveDistance = 3f;
    
    [Tooltip("Speed of movement")]
    public float moveSpeed = 2f;
    
    [Tooltip("Start with random offset in movement cycle")]
    public bool randomStartOffset = true;
    
    [Header("Circular Settings")]
    [Tooltip("Radius of circular movement")]
    public float circularRadius = 2f;
    
    [Header("Mobile Optimization")]
    [Tooltip("Max distance from camera to update movement (0 = always update)")]
    [SerializeField] private float maxUpdateDistance = 50f;
    [SerializeField] private bool useLOD = false; // DISABLED: Causes jank on ring obstacles
    
    private Vector3 startPosition;
    private float timeOffset;
    private Transform cameraTransform;
    private bool isInRange = true;
    
    // Cache for LOD checks (check every N frames)
    private int lodCheckFrame = 0;
    private const int LOD_CHECK_INTERVAL = 10; // Reduced to 10 frames (~0.16s at 60fps) for smoother LOD transitions
    
    private void Awake()
    {
        // Cache camera reference
        cameraTransform = Camera.main?.transform;
        
        // Randomize LOD check frame to spread checks across frames
        lodCheckFrame = Random.Range(0, LOD_CHECK_INTERVAL);
    }
    
    private void Start()
    {
        // Cache start position in Start() instead of Awake() to ensure spawner has positioned the obstacle
        startPosition = transform.localPosition;
        
        if (randomStartOffset)
        {
            timeOffset = Random.Range(0f, Mathf.PI * 2f);
        }
    }
    
    private void Update()
    {
        if (movementType == MovementType.Static)
            return;
        
        // LOD Check - only update if in range (use with caution on visible obstacles)
        if (useLOD && maxUpdateDistance > 0f)
        {
            lodCheckFrame++;
            if (lodCheckFrame >= LOD_CHECK_INTERVAL)
            {
                lodCheckFrame = 0;
                CheckDistance();
            }
            
            // Still update, just less frequently when out of range
            if (!isInRange && lodCheckFrame != 0)
                return;
        }
        
        float time = Time.time * moveSpeed + timeOffset;
        transform.localPosition = startPosition + EvaluateOffset(time);
    }

    /// <summary>
    /// Evaluate local offset from startPosition for a given phase time.
    /// </summary>
    public Vector3 EvaluateOffset(float time)
    {
        switch (movementType)
        {
            case MovementType.VerticalOscillate:
                return new Vector3(0f, Mathf.Sin(time) * moveDistance, 0f);

            case MovementType.HorizontalOscillate:
                return new Vector3(Mathf.Sin(time) * moveDistance, 0f, 0f);

            case MovementType.DiagonalOscillate:
                float diagonalOffset = Mathf.Sin(time) * moveDistance;
                return new Vector3(diagonalOffset, diagonalOffset, 0f);

            case MovementType.Circular:
                return new Vector3(Mathf.Cos(time) * circularRadius, Mathf.Sin(time) * circularRadius, 0f);

            default:
                return Vector3.zero;
        }
    }
    
    /// <summary>
    /// Check distance to camera for LOD (called periodically)
    /// </summary>
    private void CheckDistance()
    {
        if (cameraTransform == null)
        {
            cameraTransform = Camera.main?.transform;
            if (cameraTransform == null)
            {
                isInRange = true;
                return;
            }
        }
        
        float sqrDistance = (transform.position - cameraTransform.position).sqrMagnitude;
        isInRange = sqrDistance < (maxUpdateDistance * maxUpdateDistance);
    }
    
    /// <summary>
    /// Reset to starting position (for object pooling)
    /// </summary>
    public void ResetPosition()
    {
        transform.localPosition = startPosition;
        
        if (randomStartOffset)
        {
            timeOffset = Random.Range(0f, Mathf.PI * 2f);
        }
    }
    
    /// <summary>
    /// Set a new starting position
    /// </summary>
    public void SetStartPosition(Vector3 newPosition)
    {
        startPosition = newPosition;
        transform.localPosition = startPosition;
    }
    
    /// <summary>
    /// Refresh the cached start position (call after repositioning obstacle)
    /// </summary>
    public void RefreshStartPosition()
    {
        startPosition = transform.localPosition;
    }
}
