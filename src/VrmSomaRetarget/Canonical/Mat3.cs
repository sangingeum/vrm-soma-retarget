using System.Numerics;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// A 3x3 rotation matrix in column-vector convention (<c>v' = R v</c>), stored row-major:
/// <c>Mij</c> is row <c>i</c>, column <c>j</c>.
/// </summary>
/// <remarks>
/// Used by the SOMA 6D rotation conversion, whose six values are the first two columns of the
/// joint's rotation matrix. <see cref="System.Numerics"/>'s <see cref="Matrix4x4"/> uses the
/// row-vector convention, so the conversion is written out here rather than borrowed.
/// </remarks>
public readonly struct Mat3 : IEquatable<Mat3>
{
    public readonly float M00;
    public readonly float M01;
    public readonly float M02;
    public readonly float M10;
    public readonly float M11;
    public readonly float M12;
    public readonly float M20;
    public readonly float M21;
    public readonly float M22;

    public Mat3(
        float m00, float m01, float m02,
        float m10, float m11, float m12,
        float m20, float m21, float m22)
    {
        M00 = m00; M01 = m01; M02 = m02;
        M10 = m10; M11 = m11; M12 = m12;
        M20 = m20; M21 = m21; M22 = m22;
    }

    public static Mat3 Identity => new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    /// <summary>The rotation matrix <c>R(q)</c> of a unit quaternion.</summary>
    public static Mat3 FromQuaternion(Quaternion q)
    {
        var n = QuaternionMath.Normalize(q);
        double x = n.X, y = n.Y, z = n.Z, w = n.W;
        return new Mat3(
            (float)(1 - 2 * (y * y + z * z)), (float)(2 * (x * y - z * w)), (float)(2 * (x * z + y * w)),
            (float)(2 * (x * y + z * w)), (float)(1 - 2 * (x * x + z * z)), (float)(2 * (y * z - x * w)),
            (float)(2 * (x * z - y * w)), (float)(2 * (y * z + x * w)), (float)(1 - 2 * (x * x + y * y)));
    }

    /// <summary>
    /// The quaternion of this rotation matrix, using the largest-diagonal (Shepperd) branch.
    /// The result is normalized with <c>w &gt;= 0</c>.
    /// </summary>
    public Quaternion ToQuaternion()
    {
        double m00 = M00, m01 = M01, m02 = M02;
        double m10 = M10, m11 = M11, m12 = M12;
        double m20 = M20, m21 = M21, m22 = M22;
        double x, y, z, w;
        var trace = m00 + m11 + m22;
        if (trace > 0)
        {
            var s = Math.Sqrt(trace + 1.0) * 2.0;
            w = 0.25 * s;
            x = (m21 - m12) / s;
            y = (m02 - m20) / s;
            z = (m10 - m01) / s;
        }
        else if (m00 > m11 && m00 > m22)
        {
            var s = Math.Sqrt(Math.Max(0.0, 1.0 + m00 - m11 - m22)) * 2.0;
            w = (m21 - m12) / s;
            x = 0.25 * s;
            y = (m01 + m10) / s;
            z = (m02 + m20) / s;
        }
        else if (m11 > m22)
        {
            var s = Math.Sqrt(Math.Max(0.0, 1.0 + m11 - m00 - m22)) * 2.0;
            w = (m02 - m20) / s;
            x = (m01 + m10) / s;
            y = 0.25 * s;
            z = (m12 + m21) / s;
        }
        else
        {
            var s = Math.Sqrt(Math.Max(0.0, 1.0 + m22 - m00 - m11)) * 2.0;
            w = (m10 - m01) / s;
            x = (m02 + m20) / s;
            y = (m12 + m21) / s;
            z = 0.25 * s;
        }

        var q = new Quaternion((float)x, (float)y, (float)z, (float)w);
        q = QuaternionMath.Normalize(q);
        return q.W < 0f ? Quaternion.Negate(q) : q;
    }

    /// <summary>Column 0 of the matrix (the image of the x axis).</summary>
    public Vector3 Column0 => new(M00, M10, M20);

    /// <summary>Column 1 of the matrix (the image of the y axis).</summary>
    public Vector3 Column1 => new(M01, M11, M21);

    /// <summary>Column 2 of the matrix (the image of the z axis).</summary>
    public Vector3 Column2 => new(M02, M12, M22);

    public Vector3 Multiply(Vector3 v)
        => new(
            M00 * v.X + M01 * v.Y + M02 * v.Z,
            M10 * v.X + M11 * v.Y + M12 * v.Z,
            M20 * v.X + M21 * v.Y + M22 * v.Z);

    public float Determinant
        => M00 * (M11 * M22 - M12 * M21)
         - M01 * (M10 * M22 - M12 * M20)
         + M02 * (M10 * M21 - M11 * M20);

    public Mat3 Transpose()
        => new(M00, M10, M20, M01, M11, M21, M02, M12, M22);

    public static Mat3 operator *(Mat3 a, Mat3 b)
        => new(
            a.M00 * b.M00 + a.M01 * b.M10 + a.M02 * b.M20,
            a.M00 * b.M01 + a.M01 * b.M11 + a.M02 * b.M21,
            a.M00 * b.M02 + a.M01 * b.M12 + a.M02 * b.M22,
            a.M10 * b.M00 + a.M11 * b.M10 + a.M12 * b.M20,
            a.M10 * b.M01 + a.M11 * b.M11 + a.M12 * b.M21,
            a.M10 * b.M02 + a.M11 * b.M12 + a.M12 * b.M22,
            a.M20 * b.M00 + a.M21 * b.M10 + a.M22 * b.M20,
            a.M20 * b.M01 + a.M21 * b.M11 + a.M22 * b.M21,
            a.M20 * b.M02 + a.M21 * b.M12 + a.M22 * b.M22);

    public bool Equals(Mat3 other)
        => M00 == other.M00 && M01 == other.M01 && M02 == other.M02
        && M10 == other.M10 && M11 == other.M11 && M12 == other.M12
        && M20 == other.M20 && M21 == other.M21 && M22 == other.M22;

    public override bool Equals(object? obj) => obj is Mat3 other && Equals(other);

    public override int GetHashCode()
        => HashCode.Combine(M00, M01, M02, M10, M11, M12, M20, HashCode.Combine(M21, M22));

    public static bool operator ==(Mat3 left, Mat3 right) => left.Equals(right);

    public static bool operator !=(Mat3 left, Mat3 right) => !left.Equals(right);
}
