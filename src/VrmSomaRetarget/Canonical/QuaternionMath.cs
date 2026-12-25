using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// Quaternion helpers used across the library: the Hamilton product in the
/// <c>R(a * b) = R(a) R(b)</c> convention, normalization, shortest-arc interpolation, the
/// half-angle split and the sign-invariant angle metric.
/// </summary>
public static class QuaternionMath
{
    /// <summary>Wraps <see cref="Quaternion.Identity"/>.</summary>
    public static Quaternion Identity => Quaternion.Identity;

    /// <summary>Normalizes a quaternion; a zero-length quaternion becomes the identity.</summary>
    public static Quaternion Normalize(Quaternion q)
    {
        var lengthSquared = q.LengthSquared();
        if (lengthSquared < 1e-12f)
        {
            return Quaternion.Identity;
        }

        var length = MathF.Sqrt(lengthSquared);
        return new Quaternion(q.X / length, q.Y / length, q.Z / length, q.W / length);
    }

    /// <summary>The conjugate of a unit quaternion, i.e. its inverse rotation.</summary>
    public static Quaternion Conjugate(Quaternion q) => new(-q.X, -q.Y, -q.Z, q.W);

    /// <summary>
    /// The Hamilton product <c>a b</c>, normalized: the rotation <c>R(a) R(b)</c>, i.e. apply
    /// <c>b</c> first, then <c>a</c>.
    /// </summary>
    public static Quaternion Multiply(Quaternion a, Quaternion b)
    {
        double ax = a.X, ay = a.Y, az = a.Z, aw = a.W;
        double bx = b.X, by = b.Y, bz = b.Z, bw = b.W;
        return Normalize(new Quaternion(
            (float)(aw * bx + ax * bw + ay * bz - az * by),
            (float)(aw * by - ax * bz + ay * bw + az * bx),
            (float)(aw * bz + ax * by - ay * bx + az * bw),
            (float)(aw * bw - ax * bx - ay * by - az * bz)));
    }

    /// <summary>Rotates a vector by a unit quaternion.</summary>
    public static Vector3 Rotate(Vector3 v, Quaternion q) => Vector3.Transform(v, q);

    /// <summary>Shortest-arc spherical linear interpolation between two unit quaternions.</summary>
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t)
    {
        a = Normalize(a);
        b = Normalize(b);
        double ax = a.X, ay = a.Y, az = a.Z, aw = a.W;
        double bx = b.X, by = b.Y, bz = b.Z, bw = b.W;
        var dot = ax * bx + ay * by + az * bz + aw * bw;
        if (dot < 0)
        {
            bx = -bx; by = -by; bz = -bz; bw = -bw;
            dot = -dot;
        }

        if (dot > 0.999999)
        {
            var lx = ax + (bx - ax) * t;
            var ly = ay + (by - ay) * t;
            var lz = az + (bz - az) * t;
            var lw = aw + (bw - aw) * t;
            return Normalize(new Quaternion((float)lx, (float)ly, (float)lz, (float)lw));
        }

        var theta0 = Math.Acos(Math.Clamp(dot, -1.0, 1.0));
        var sinTheta0 = Math.Sin(theta0);
        var s0 = Math.Sin((1.0 - t) * theta0) / sinTheta0;
        var s1 = Math.Sin(t * theta0) / sinTheta0;
        return Normalize(new Quaternion(
            (float)(s0 * ax + s1 * bx),
            (float)(s0 * ay + s1 * by),
            (float)(s0 * az + s1 * bz),
            (float)(s0 * aw + s1 * bw)));
    }

    /// <summary>
    /// The half-angle rotation <c>slerp(I, q, 0.5)</c> in closed form: <c>normalize(1 + q)</c>
    /// with the sign of <c>q</c> chosen so that <c>w &gt;= 0</c>. Exact and branch-free; a 180
    /// degree rotation gives <c>(q.xyz, 1) / sqrt(2)</c>, whose square is <c>q</c> either way.
    /// </summary>
    public static Quaternion SlerpHalf(Quaternion q)
    {
        q = Normalize(q);
        if (q.W < 0f)
        {
            q = Quaternion.Negate(q);
        }

        return Normalize(new Quaternion(q.X, q.Y, q.Z, 1f + q.W));
    }

    /// <summary>
    /// The rotation angle between two orientations in degrees, sign-invariant. Computed from
    /// the relative quaternion as <c>2 atan2(|v|, |w|)</c> in double precision, which is well
    /// conditioned near zero (unlike <c>acos</c> of the dot product).
    /// </summary>
    public static double AngleBetweenDegrees(Quaternion a, Quaternion b)
    {
        double ax = a.X, ay = a.Y, az = a.Z, aw = a.W;
        double bx = -b.X, by = -b.Y, bz = -b.Z, bw = b.W;
        var rw = aw * bw - ax * bx - ay * by - az * bz;
        var rx = aw * bx + ax * bw + ay * bz - az * by;
        var ry = aw * by - ax * bz + ay * bw + az * bx;
        var rz = aw * bz + ax * by - ay * bx + az * bw;
        var vector = Math.Sqrt(rx * rx + ry * ry + rz * rz);
        var angle = 2.0 * Math.Atan2(vector, Math.Abs(rw));
        return angle * (180.0 / Math.PI);
    }

    /// <summary>The sign-invariant angle between two orientations in radians.</summary>
    public static double AngleBetweenRadians(Quaternion a, Quaternion b)
        => AngleBetweenDegrees(a, b) * (Math.PI / 180.0);

    /// <summary>Builds a rotation from an axis and an angle in degrees.</summary>
    public static Quaternion FromAxisAngleDegrees(Vector3 axis, float degrees)
        => Quaternion.Normalize(Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), degrees * (MathF.PI / 180f)));

    /// <summary>The rotation whose matrix is <c>R(source) * R(rest)^T</c>: the world-space orientation delta.</summary>
    public static Quaternion Delta(Quaternion world, Quaternion restWorld)
        => Multiply(world, Conjugate(restWorld));

    /// <summary>
    /// Returns <paramref name="q"/> or its negation, whichever has a non-negative dot product
    /// with <paramref name="reference"/>: the same rotation with the reference's sign convention.
    /// </summary>
    public static Quaternion AlignSign(Quaternion q, Quaternion reference)
    {
        var dot = q.X * reference.X + q.Y * reference.Y + q.Z * reference.Z + q.W * reference.W;
        return dot < 0f ? Quaternion.Negate(q) : q;
    }
}
