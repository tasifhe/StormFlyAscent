using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The bird's collision shape: an ellipsoid on the steering flight body (Player GFX).
/// It fits itself to the equipped bird by measuring the animated mesh for a short time after spawn,
/// so every bird is tested against its own wingspan, body height and length instead of one guess.
/// Rings, hazards and coins read their hit tests from this one source.
/// </summary>
[DisallowMultipleComponent]
public class FlightHitbox : MonoBehaviour
{
    [Header("Shape (flight-body local space)")]
    [Tooltip("Centre of the ellipsoid. Used as-is until calibration finishes, or when calibration is off.")]
    [SerializeField] private Vector3 center = new Vector3(0f, -0.34f, -0.06f);
    [Tooltip("Half wingspan (x), half body height (y), half body length (z).")]
    [SerializeField] private Vector3 halfExtents = new Vector3(1.45f, 0.33f, 0.70f);

    [Header("Fit To Bird")]
    [SerializeField] private bool calibrateFromMesh = true;
    [SerializeField, Min(1)] private int calibrationSamples = 24;
    [SerializeField, Min(1)] private int framesBetweenSamples = 3;
    [Tooltip("Flight time to let the animation settle before measuring.")]
    [SerializeField, Min(0f)] private float settleTime = 0.3f;
    [Tooltip("Share of the measured shape that counts as solid. Feather tips brushing a rim should not cost a heart.")]
    [SerializeField] private Vector3 forgiveness = new Vector3(0.72f, 0.85f, 0.80f);
    [SerializeField] private Vector3 minHalfExtents = new Vector3(0.6f, 0.2f, 0.3f);
    [SerializeField] private Vector3 maxHalfExtents = new Vector3(2.4f, 0.9f, 1.4f);

    private readonly List<SkinnedMeshRenderer> skinned = new List<SkinnedMeshRenderer>();
    private Coroutine calibrationRoutine;

    public Vector3 LocalCenter => center;
    public Vector3 LocalHalfExtents => halfExtents;
    public bool IsCalibrated { get; private set; }

    public Vector3 WorldCenter => transform.TransformPoint(center);

    /// <summary>World-space half-axes of the ellipsoid: wing, body height, body length.</summary>
    public void GetWorldAxes(out Vector3 wing, out Vector3 height, out Vector3 length)
    {
        wing = transform.TransformVector(halfExtents.x, 0f, 0f);
        height = transform.TransformVector(0f, halfExtents.y, 0f);
        length = transform.TransformVector(0f, 0f, halfExtents.z);
    }

    /// <summary>Sets the shape directly (tests, or a designer override with calibration off).</summary>
    public void SetShape(Vector3 localCenter, Vector3 localHalfExtents)
    {
        center = localCenter;
        halfExtents = localHalfExtents;
    }

    private void OnEnable()
    {
        PlayerDetectionUtility.RegisterHitbox(this);
    }

    private void OnDisable()
    {
        PlayerDetectionUtility.UnregisterHitbox(this);
        if (calibrationRoutine != null)
        {
            StopCoroutine(calibrationRoutine);
            calibrationRoutine = null;
        }
    }

    private void Start()
    {
        Recalibrate();
    }

    /// <summary>Re-measures the bird. Call after swapping the bird model.</summary>
    public void Recalibrate()
    {
        if (!calibrateFromMesh || !isActiveAndEnabled)
            return;
        if (calibrationRoutine != null)
            StopCoroutine(calibrationRoutine);
        calibrationRoutine = StartCoroutine(Calibrate());
    }

    private IEnumerator Calibrate()
    {
        // The run starts frozen (countdown at timeScale 0), when the rig still holds its rest pose,
        // often with folded wings. Measure only once the bird is really flying.
        while (Time.timeScale <= 0f)
            yield return null;
        yield return new WaitForSeconds(settleTime);

        skinned.Clear();
        GetComponentsInChildren(false, skinned);
        if (skinned.Count == 0)
        {
            calibrationRoutine = null;
            yield break;
        }

        var bake = new Mesh();
        var vertices = new List<Vector3>(4096);
        var centers = new List<Vector3>(calibrationSamples);
        var halfX = new List<float>(calibrationSamples);
        var halfY = new List<float>(calibrationSamples);
        var halfZ = new List<float>(calibrationSamples);

        for (int s = 0; s < calibrationSamples; s++)
        {
            if (MeasurePose(bake, vertices, out Vector3 min, out Vector3 max))
            {
                centers.Add((min + max) * 0.5f);
                halfX.Add((max.x - min.x) * 0.5f);
                halfY.Add((max.y - min.y) * 0.5f);
                halfZ.Add((max.z - min.z) * 0.5f);
            }

            for (int f = 0; f < framesBetweenSamples; f++)
                yield return null;
        }

        Destroy(bake);
        calibrationRoutine = null;

        if (centers.Count == 0)
            yield break;

        ApplyMeasurement(centers, halfX, halfY, halfZ);
    }

    private bool MeasurePose(Mesh bake, List<Vector3> vertices, out Vector3 min, out Vector3 max)
    {
        min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        bool any = false;

        for (int r = 0; r < skinned.Count; r++)
        {
            SkinnedMeshRenderer smr = skinned[r];
            if (smr == null || !smr.enabled || smr.sharedMesh == null)
                continue;

            smr.BakeMesh(bake, true);
            bake.GetVertices(vertices);
            Matrix4x4 toBody = transform.worldToLocalMatrix * smr.transform.localToWorldMatrix;
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 p = toBody.MultiplyPoint3x4(vertices[i]);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            any = true;
        }

        return any;
    }

    private void ApplyMeasurement(List<Vector3> centers, List<float> halfX, List<float> halfY, List<float> halfZ)
    {
        // Wingspan: the widest pose counts (wings fully spread mid-flap).
        // Height and length: the median pose, so a single wing up-stroke does not make the bird a tall box.
        float wing = Max(halfX);
        float height = Median(halfY);
        float length = Median(halfZ);

        Vector3 measured = FitShape(wing, height, length, forgiveness, minHalfExtents, maxHalfExtents);

        centers.Sort((a, b) => a.y.CompareTo(b.y));
        Vector3 medianCenter = centers[centers.Count / 2];
        medianCenter.x = 0f; // birds are symmetric; ignore animation sway

        SetShape(medianCenter, measured);
        IsCalibrated = true;
    }

    /// <summary>
    /// Turns measured mesh half-sizes into the solid hit shape: scales by forgiveness and clamps to sane limits.
    /// </summary>
    public static Vector3 FitShape(float wing, float height, float length, Vector3 forgiveness, Vector3 min, Vector3 max)
    {
        return new Vector3(
            Mathf.Clamp(wing * forgiveness.x, min.x, max.x),
            Mathf.Clamp(height * forgiveness.y, min.y, max.y),
            Mathf.Clamp(length * forgiveness.z, min.z, max.z));
    }

    private static float Max(List<float> values)
    {
        float m = 0f;
        for (int i = 0; i < values.Count; i++)
            if (values[i] > m) m = values[i];
        return m;
    }

    private static float Median(List<float> values)
    {
        values.Sort();
        return values[values.Count / 2];
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
        Matrix4x4 previous = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix * Matrix4x4.TRS(center, Quaternion.identity, halfExtents);
        Gizmos.DrawWireSphere(Vector3.zero, 1f);
        Gizmos.matrix = previous;
    }
}
