using UnityEngine;

/// <summary>
/// Pure geometry for flight hit tests. The bird is an ellipsoid (three half-axis vectors); every test
/// here is exact for that shape, has no scene dependencies, and is unit tested.
/// </summary>
public static class FlightHitGeometry
{
    private const int BoundarySamples = 64;

    /// <summary>
    /// Nearest and farthest distance from the plane origin to the outline of an ellipsoid projected
    /// onto a plane. The projection of an ellipsoid with half-axes a, b, c is the ellipse whose shape
    /// matrix is aa^T + bb^T + cc^T, so any orientation (roll, pitch, yaw) and the body's length are
    /// accounted for. minDist is 0 when the outline contains the origin.
    /// </summary>
    public static void ProjectedReach(
        Vector2 center, Vector2 axisA, Vector2 axisB, Vector2 axisC,
        out float minDist, out float maxDist)
    {
        float sxx = axisA.x * axisA.x + axisB.x * axisB.x + axisC.x * axisC.x;
        float sxy = axisA.x * axisA.y + axisB.x * axisB.y + axisC.x * axisC.y;
        float syy = axisA.y * axisA.y + axisB.y * axisB.y + axisC.y * axisC.y;

        // Cholesky factor L of the 2x2 shape matrix: outline points are center + L(cos t, sin t).
        float l11 = Mathf.Sqrt(Mathf.Max(sxx, 0f));
        float l21 = l11 > 1e-6f ? sxy / l11 : 0f;
        float l22 = Mathf.Sqrt(Mathf.Max(syy - l21 * l21, 0f));

        float minSq = float.MaxValue;
        float maxSq = 0f;
        for (int i = 0; i < BoundarySamples; i++)
        {
            float t = i * (2f * Mathf.PI / BoundarySamples);
            float ct = Mathf.Cos(t);
            float st = Mathf.Sin(t);
            float px = center.x + l11 * ct;
            float py = center.y + l21 * ct + l22 * st;
            float dSq = px * px + py * py;
            if (dSq < minSq) minSq = dSq;
            if (dSq > maxSq) maxSq = dSq;
        }

        minDist = ContainsOrigin(center, sxx, sxy, syy) ? 0f : Mathf.Sqrt(minSq);
        maxDist = Mathf.Sqrt(maxSq);
    }

    private static bool ContainsOrigin(Vector2 center, float sxx, float sxy, float syy)
    {
        // Origin is inside when center^T S^-1 center <= 1.
        float det = sxx * syy - sxy * sxy;
        if (det <= 1e-10f)
            return center.sqrMagnitude <= 1e-10f;
        float q = (syy * center.x * center.x - 2f * sxy * center.x * center.y + sxx * center.y * center.y) / det;
        return q <= 1f;
    }

    /// <summary>
    /// Classifies a ring-plane crossing of the bird's projected outline against the ring's hole and rim.
    /// </summary>
    public static RingObstacle.CrossingResult ClassifyRingCrossing(
        Vector2 center, Vector2 axisA, Vector2 axisB, Vector2 axisC,
        float innerHoleR, float outerRimR, float perfectRatio)
    {
        ProjectedReach(center, axisA, axisB, axisC, out float minDist, out float maxDist);

        if (maxDist <= innerHoleR)
        {
            return center.magnitude <= innerHoleR * Mathf.Clamp01(perfectRatio)
                ? RingObstacle.CrossingResult.PassPerfect
                : RingObstacle.CrossingResult.PassClean;
        }

        return minDist <= outerRimR
            ? RingObstacle.CrossingResult.HitBorder
            : RingObstacle.CrossingResult.MissedOutside;
    }

    /// <summary>
    /// Half-extent of an ellipsoid along a unit direction (its support distance).
    /// </summary>
    public static float SupportAlong(Vector3 unitDir, Vector3 axisA, Vector3 axisB, Vector3 axisC)
    {
        float a = Vector3.Dot(axisA, unitDir);
        float b = Vector3.Dot(axisB, unitDir);
        float c = Vector3.Dot(axisC, unitDir);
        return Mathf.Sqrt(a * a + b * b + c * c);
    }

    /// <summary>
    /// Swept test of the bird ellipsoid (moving from prevCenter to currCenter this frame) against a
    /// finite cylinder. The closest approach to the cylinder's axis is found over the whole movement,
    /// so fast flight cannot tunnel through.
    /// </summary>
    public static bool SweptEllipsoidHitsCylinder(
        Vector3 prevCenter, Vector3 currCenter,
        Vector3 axisA, Vector3 axisB, Vector3 axisC,
        Vector3 cylinderCenter, Vector3 cylinderUp, float cylinderRadius, float cylinderHalfHeight)
    {
        Vector3 up = cylinderUp.sqrMagnitude > 1e-8f ? cylinderUp.normalized : Vector3.up;

        // Work in the plane across the cylinder axis to find the closest approach of the path.
        Vector3 p0 = Vector3.ProjectOnPlane(prevCenter - cylinderCenter, up);
        Vector3 p1 = Vector3.ProjectOnPlane(currCenter - cylinderCenter, up);
        Vector3 seg = p1 - p0;
        float segSq = seg.sqrMagnitude;
        float t = segSq > 1e-8f ? Mathf.Clamp01(-Vector3.Dot(p0, seg) / segSq) : 0f;

        Vector3 closest = Vector3.Lerp(prevCenter, currCenter, t);
        Vector3 rel = closest - cylinderCenter;
        float axial = Vector3.Dot(rel, up);
        Vector3 radial = rel - up * axial;
        float radialDist = radial.magnitude;

        float reachAcross = radialDist > 1e-5f
            ? SupportAlong(radial / radialDist, axisA, axisB, axisC)
            : 0f;
        float reachAlong = SupportAlong(up, axisA, axisB, axisC);

        return radialDist <= cylinderRadius + reachAcross
            && Mathf.Abs(axial) <= cylinderHalfHeight + reachAlong;
    }

    /// <summary>
    /// Closest distance between a point and the segment travelled this frame.
    /// </summary>
    public static float DistanceToSegment(Vector3 point, Vector3 segStart, Vector3 segEnd)
    {
        Vector3 seg = segEnd - segStart;
        float segSq = seg.sqrMagnitude;
        float t = segSq > 1e-8f ? Mathf.Clamp01(Vector3.Dot(point - segStart, seg) / segSq) : 0f;
        return Vector3.Distance(point, segStart + seg * t);
    }
}
