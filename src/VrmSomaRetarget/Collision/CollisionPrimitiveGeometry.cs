using System.Numerics;

namespace VrmSomaRetarget.Collision;

/// <summary>
/// Distance and containment math for the collision primitives. Every primitive is closed:
/// a point is inside or outside, so the signed distance is negative inside and positive outside.
/// </summary>
public static class CollisionPrimitiveGeometry
{
    /// <summary>Distance from a point to the segment a-b, plus the clamped parameter t along it.</summary>
    public static float PointSegmentDistance(Vector3 point, Vector3 a, Vector3 b, out float t)
    {
        var ab = b - a;
        var lengthSquared = ab.LengthSquared();
        if (lengthSquared < 1e-12f)
        {
            t = 0f;
            return Vector3.Distance(point, a);
        }

        t = Math.Clamp(Vector3.Dot(point - a, ab) / lengthSquared, 0f, 1f);
        return Vector3.Distance(point, a + ab * t);
    }

    /// <summary>Signed distance to a capsule in its own space: distance to the axis minus the radius (negative inside).</summary>
    public static float CapsuleSignedDistance(Vector3 point, Vector3 head, Vector3 tail, float radius, out float t)
    {
        return PointSegmentDistance(point, head, tail, out t) - radius;
    }

    /// <summary>Signed distance to a box centred at the origin with the given half extents (negative inside).</summary>
    public static float BoxSignedDistance(Vector3 point, Vector3 halfExtents)
    {
        var q = new Vector3(
            MathF.Abs(point.X) - halfExtents.X,
            MathF.Abs(point.Y) - halfExtents.Y,
            MathF.Abs(point.Z) - halfExtents.Z);
        var outside = new Vector3(MathF.Max(q.X, 0f), MathF.Max(q.Y, 0f), MathF.Max(q.Z, 0f)).Length();
        var inside = MathF.Min(MathF.Max(q.X, MathF.Max(q.Y, q.Z)), 0f);
        return outside + inside;
    }

    /// <summary>Rotates a point by the inverse of a unit quaternion.</summary>
    public static Vector3 InverseRotate(Quaternion rotation, Vector3 point)
    {
        var inverse = Quaternion.Conjugate(rotation);
        return Vector3.Transform(point, inverse);
    }

    /// <summary>Applies the capsule head fraction: the effective head is lerp(head, tail, headFraction).</summary>
    public static void CapsuleEndpoints(CollisionProfilePrimitive primitive, out Vector3 head, out Vector3 tail)
    {
        head = ToVector3(primitive.Head);
        tail = ToVector3(primitive.Tail);
        if (primitive.HeadFraction > 0f && primitive.HeadFraction < 1f)
        {
            head = Vector3.Lerp(head, tail, primitive.HeadFraction);
        }
    }

    /// <summary>
    /// Signed distance to a primitive, evaluated in the bone-local frame the primitive is
    /// expressed in. <paramref name="effective"/> adds the collider thickness to the surface
    /// (the surface the cloth solver collides against).
    /// </summary>
    public static float SignedDistance(CollisionProfilePrimitive primitive, Vector3 point, bool effective)
    {
        var thickness = effective ? primitive.Thickness : 0f;
        switch (primitive.Kind)
        {
            case CollisionProfileSchema.CapsuleKind:
            {
                CapsuleEndpoints(primitive, out var head, out var tail);
                return CapsuleSignedDistance(point, head, tail, primitive.Radius + thickness, out _);
            }

            case CollisionProfileSchema.BoxKind:
            {
                var center = ToVector3(primitive.LocalCenter);
                var halfExtents = ToVector3(primitive.LocalHalfExtents);
                var rotation = ToQuaternion(primitive.LocalRotation);
                var local = InverseRotate(rotation, point - center);
                return BoxSignedDistance(local, halfExtents) - thickness;
            }

            case CollisionProfileSchema.ConvexHullKind:
            {
                var distance = ConvexHullSignedDistance(primitive.ConvexHullVertices ?? new List<float[]>(), point);
                return distance - thickness;
            }

            default:
                return float.PositiveInfinity;
        }
    }

    /// <summary>
    /// Signed distance to the convex hull of a point set: outside distance is the smallest
    /// distance to a supporting plane, negative when the point is inside every supporting plane.
    /// Only the supporting planes (every triple with all points on one side) are needed to test
    /// containment of a convex hull.
    /// </summary>
    public static float ConvexHullSignedDistance(IReadOnlyList<float[]> vertices, Vector3 point)
    {
        var points = new Vector3[vertices.Count];
        for (var i = 0; i < vertices.Count; i++)
        {
            points[i] = ToVector3(vertices[i]);
        }

        var worstInside = float.NegativeInfinity;
        var bestOutside = float.PositiveInfinity;
        var planes = 0;
        for (var i = 0; i < points.Length; i++)
        {
            for (var j = i + 1; j < points.Length; j++)
            {
                for (var k = j + 1; k < points.Length; k++)
                {
                    var normal = Vector3.Cross(points[j] - points[i], points[k] - points[i]);
                    var length = normal.Length();
                    if (length < 1e-9f)
                    {
                        continue;
                    }

                    normal /= length;
                    var side = 0f;
                    var supporting = true;
                    for (var p = 0; p < points.Length; p++)
                    {
                        var d = Vector3.Dot(normal, points[p] - points[i]);
                        if (d > 1e-6f)
                        {
                            supporting = false;
                            break;
                        }

                        if (d < side)
                        {
                            side = d;
                        }
                    }

                    if (!supporting)
                    {
                        continue;
                    }

                    planes++;
                    var pointDistance = Vector3.Dot(normal, point - points[i]);
                    worstInside = MathF.Max(worstInside, pointDistance);
                    bestOutside = MathF.Min(bestOutside, MathF.Abs(pointDistance));
                }
            }
        }

        if (planes == 0)
        {
            return bestOutside;
        }

        return worstInside <= 0f ? -bestOutside : bestOutside;
    }

    /// <summary>Converts a 3-number array to a vector.</summary>
    public static Vector3 ToVector3(float[]? values)
    {
        return values != null && values.Length >= 3 ? new Vector3(values[0], values[1], values[2]) : Vector3.Zero;
    }

    /// <summary>Converts one index row of a 3-number array to a vector.</summary>
    public static Vector3 ToVector3(IReadOnlyList<float> values, int index)
    {
        var o = index * 3;
        return new Vector3(values[o], values[o + 1], values[o + 2]);
    }

    /// <summary>Converts a 4-number array (x, y, z, w) to a quaternion.</summary>
    public static Quaternion ToQuaternion(float[]? values)
    {
        if (values == null || values.Length < 4)
        {
            return Quaternion.Identity;
        }

        var q = new Quaternion(values[0], values[1], values[2], values[3]);
        return q.LengthSquared() > 1e-12f ? Quaternion.Normalize(q) : Quaternion.Identity;
    }

    /// <summary>Returns the sorted value at <paramref name="quantile"/> (0..1) of a list, linear interpolation.</summary>
    public static float Quantile(IReadOnlyList<float> sorted, double quantile)
    {
        if (sorted.Count == 0)
        {
            return 0f;
        }

        if (sorted.Count == 1)
        {
            return sorted[0];
        }

        var q = Math.Clamp(quantile, 0.0, 1.0);
        var position = q * (sorted.Count - 1);
        var lower = (int)Math.Floor(position);
        var upper = Math.Min(lower + 1, sorted.Count - 1);
        var fraction = (float)(position - lower);
        return sorted[lower] + (sorted[upper] - sorted[lower]) * fraction;
    }
}
