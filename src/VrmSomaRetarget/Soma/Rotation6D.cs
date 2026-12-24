using System.Numerics;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Soma;

/// <summary>
/// The SOMA 6D rotation convention: six values are the first two columns of the joint's
/// rotation matrix in SOMA model space, <c>(R00, R10, R20, R01, R11, R21)</c> (column 0 then
/// column 1). The inverse is Gram-Schmidt orthonormalization of the two columns followed by a
/// matrix-to-quaternion conversion.
/// </summary>
public static class Rotation6D
{
    /// <summary>Number of values per joint.</summary>
    public const int Size = 6;

    /// <summary>Below this length of <c>x x y_raw</c> the 6D input is degenerate.</summary>
    public const float DegenerateThreshold = 1e-8f;

    /// <summary>Below this length of the first column <c>x_raw</c> the 6D input is degenerate.</summary>
    private const float ZeroLengthThreshold = 1e-12f;

    private const float ZeroLengthSquaredThreshold = ZeroLengthThreshold * ZeroLengthThreshold;

    /// <summary>Writes the first two columns of a rotation matrix as six values.</summary>
    public static void FromMatrix(Mat3 r, Span<float> destination)
    {
        if (destination.Length < Size)
        {
            throw new ArgumentException("A 6D rotation needs six values.", nameof(destination));
        }

        destination[0] = r.M00;
        destination[1] = r.M10;
        destination[2] = r.M20;
        destination[3] = r.M01;
        destination[4] = r.M11;
        destination[5] = r.M21;
    }

    /// <summary>Writes the 6D values of a rotation quaternion.</summary>
    public static void FromQuaternion(Quaternion q, Span<float> destination)
        => FromMatrix(Mat3.FromQuaternion(q), destination);

    /// <summary>Returns the 6D values of a rotation matrix.</summary>
    public static float[] FromMatrix(Mat3 r)
    {
        var values = new float[Size];
        FromMatrix(r, values);
        return values;
    }

    /// <summary>Returns the 6D values of a rotation quaternion.</summary>
    public static float[] FromQuaternion(Quaternion q)
    {
        var values = new float[Size];
        FromQuaternion(q, values);
        return values;
    }

    /// <summary>
    /// Reconstructs the rotation matrix from six values (E24). <paramref name="degenerate"/> is
    /// set when any value is not finite (NaN or infinity; the result is then
    /// <see cref="Mat3.Identity"/>), when the first column <c>x_raw</c> has zero length, or when
    /// the cross-product guard trips (parallel columns or a zero second column); the last two
    /// cases choose the third column from a deterministic perpendicular. The result is always a
    /// proper rotation (determinant +1) and never contains NaN.
    /// </summary>
    public static Mat3 ToMatrix(ReadOnlySpan<float> d, out bool degenerate)
    {
        if (d.Length < Size)
        {
            throw new ArgumentException("A 6D rotation needs six values.", nameof(d));
        }

        if (!float.IsFinite(d[0]) || !float.IsFinite(d[1]) || !float.IsFinite(d[2])
            || !float.IsFinite(d[3]) || !float.IsFinite(d[4]) || !float.IsFinite(d[5]))
        {
            degenerate = true;
            return Mat3.Identity;
        }

        var xRaw = new Vector3(d[0], d[1], d[2]);
        var yRaw = new Vector3(d[3], d[4], d[5]);
        var xLengthSquared = xRaw.LengthSquared();
        var zeroX = !float.IsFinite(xLengthSquared) || xLengthSquared < ZeroLengthSquaredThreshold;
        var x = zeroX ? Vector3.UnitX : Vector3.Normalize(xRaw);
        var zCross = Vector3.Cross(x, yRaw);
        var crossLength = zCross.Length();
        Vector3 z;
        if (zeroX || !float.IsFinite(crossLength) || crossLength < DegenerateThreshold)
        {
            degenerate = true;
            var fallbackAxis = MathF.Abs(x.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY;
            z = Vector3.Normalize(Vector3.Cross(x, fallbackAxis));
        }
        else
        {
            degenerate = false;
            z = zCross / crossLength;
        }

        var y = Vector3.Cross(z, x);
        return new Mat3(
            x.X, y.X, z.X,
            x.Y, y.Y, z.Y,
            x.Z, y.Z, z.Z);
    }

    /// <summary>Reconstructs the rotation matrix from six values.</summary>
    public static Mat3 ToMatrix(ReadOnlySpan<float> d) => ToMatrix(d, out _);

    /// <summary>Reconstructs the rotation quaternion from six values.</summary>
    public static Quaternion ToQuaternion(ReadOnlySpan<float> d, out bool degenerate)
        => ToMatrix(d, out degenerate).ToQuaternion();

    /// <summary>Reconstructs the rotation quaternion from six values.</summary>
    public static Quaternion ToQuaternion(ReadOnlySpan<float> d) => ToMatrix(d, out _).ToQuaternion();
}
