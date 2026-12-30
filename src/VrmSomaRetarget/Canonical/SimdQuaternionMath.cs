using System.Numerics;
using System.Runtime.CompilerServices;

namespace VrmSomaRetarget.Canonical;

/// <summary>
/// Portable SIMD-accelerated batch quaternion and vector operations built on
/// <see cref="System.Numerics.Vector{T}"/>, <see cref="System.Numerics.Quaternion"/>, and
/// <see cref="System.Numerics.Vector3"/>/<see cref="System.Numerics.Vector4"/>
/// (<c>netstandard2.1</c> and <c>net10.0</c>, zero extra dependencies, zero heap allocations).
/// </summary>
/// <remarks>
/// <para>
/// Two complementary portable SIMD strategies are used based on measured CPU throughput:
/// </para>
/// <list type="bullet">
/// <item>
/// <description>
/// <b>Wide <see cref="Vector{T}"/> SoA SIMD (<see cref="SlerpBatch"/>):</b> When
/// <see cref="Vector.IsHardwareAccelerated"/> is <c>true</c>, processes <see cref="SimdWidth"/>
/// quaternions per iteration (8 on AVX2, 4 on SSE2/NEON) using a cancellation-free
/// <c>2 * asin(|a - b| / 2)</c> Chebyshev minimax formulation with zero trig calls and scalar
/// fallback for tail elements or non-accelerated hosts (max error &lt; 2e-5 degrees vs
/// double-precision scalar <see cref="QuaternionMath.Slerp"/> across <c>[0, 180]</c> degrees).
/// </description>
/// </item>
/// <item>
/// <description>
/// <b>128-bit AoS SIMD (<see cref="NormalizeBatch"/>, <see cref="MultiplyBatch"/>,
/// <see cref="DeltaBatch"/>, <see cref="RelativeBatch"/>, <see cref="RotateBatch"/>,
/// <see cref="AlignSignBatch"/>):</b> Operates directly on contiguous <see cref="Quaternion"/>,
/// <see cref="Vector4"/>, and <see cref="Vector3"/> spans via JIT-intrinsic 128-bit SSE/AVX/NEON
/// operations without AoS-to-SoA gather/scatter overhead.
/// </description>
/// </item>
/// </list>
/// <para>
/// Every operation is deterministic and supports in-place aliasing where <c>destination</c>
/// overlaps an input span.
/// </para>
/// </remarks>
public static class SimdQuaternionMath
{
    private const float MinLengthSquared = 1e-12f;

    // 7-term Chebyshev minimax coefficients for asin(u) / u on x = u^2 in [0, 0.5]
    // (u = sin(theta / 2) in [0, 1/sqrt(2)] for shortest-arc dot >= 0):
    // max |asin_poly(u) - asin(u)| = 2.25e-7 rad; max Slerp angular error = 1.45e-5 deg.
    private const float AsinC0 = 1.0000000804e+00f;
    private const float AsinC1 = 1.6665097873e-01f;
    private const float AsinC2 = 7.5490741717e-02f;
    private const float AsinC3 = 3.9013792145e-02f;
    private const float AsinC4 = 6.0124277572e-02f;
    private const float AsinC5 = -5.3542483704e-02f;
    private const float AsinC6 = 9.9907105593e-02f;

    // Degree-11 odd minimax coefficients for sin(x) on [0, pi/2] (max error 1.62e-7 rad).
    private const float SinC1 = -1.666666664e-01f;
    private const float SinC2 = 8.3333315e-03f;
    private const float SinC3 = -1.984090e-04f;
    private const float SinC4 = 2.7526e-06f;
    private const float SinC5 = -2.39e-08f;

    /// <summary>Whether <see cref="Vector{T}"/> operations are hardware-accelerated on the current CPU/runtime.</summary>
    public static bool IsHardwareAccelerated => Vector.IsHardwareAccelerated;

    /// <summary>Number of single-precision floats processed per portable <see cref="Vector{T}"/> lane.</summary>
    public static int SimdWidth => Vector<float>.Count;

    /// <summary>
    /// Normalizes every quaternion in <paramref name="source"/> into <paramref name="destination"/>;
    /// any quaternion with squared length below <c>1e-12</c> becomes <see cref="Quaternion.Identity"/>.
    /// Bit-identical to <see cref="QuaternionMath.Normalize"/>.
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void NormalizeBatch(ReadOnlySpan<Quaternion> source, Span<Quaternion> destination)
    {
        ValidateDestinationLength(source.Length, destination.Length, nameof(destination));
        for (var i = 0; i < source.Length; i++)
        {
            destination[i] = NormalizeFast(source[i]);
        }
    }

    /// <summary>
    /// Computes the normalized Hamilton product <c>a[i] * b[i]</c> for each element into
    /// <paramref name="destination"/> using 128-bit AoS <see cref="Quaternion.Multiply(Quaternion, Quaternion)"/>
    /// SIMD intrinsics (within 5e-7 component tolerance of double-precision <see cref="QuaternionMath.Multiply"/>).
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void MultiplyBatch(
        ReadOnlySpan<Quaternion> a,
        ReadOnlySpan<Quaternion> b,
        Span<Quaternion> destination)
    {
        ValidatePairLengths(a.Length, b.Length, destination.Length);
        for (var i = 0; i < a.Length; i++)
        {
            destination[i] = MultiplySimd(a[i], b[i]);
        }
    }

    /// <summary>
    /// Computes the normalized world-space orientation delta <c>world[i] * conj(restWorld[i])</c>
    /// for each element into <paramref name="destination"/> using 128-bit AoS SIMD intrinsics
    /// (within 5e-7 component tolerance of double-precision <see cref="QuaternionMath.Delta"/>).
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void DeltaBatch(
        ReadOnlySpan<Quaternion> world,
        ReadOnlySpan<Quaternion> restWorld,
        Span<Quaternion> destination)
    {
        ValidatePairLengths(world.Length, restWorld.Length, destination.Length);
        for (var i = 0; i < world.Length; i++)
        {
            destination[i] = MultiplySimd(world[i], Quaternion.Conjugate(restWorld[i]));
        }
    }

    /// <summary>
    /// Computes the normalized relative rotation <c>conj(parentWorld[i]) * childWorld[i]</c> for
    /// each element into <paramref name="destination"/> using 128-bit AoS SIMD intrinsics
    /// (within 5e-7 component tolerance of double-precision <c>QuaternionMath.Multiply(Conjugate(parent), child)</c>).
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void RelativeBatch(
        ReadOnlySpan<Quaternion> parentWorld,
        ReadOnlySpan<Quaternion> childWorld,
        Span<Quaternion> destination)
    {
        ValidatePairLengths(parentWorld.Length, childWorld.Length, destination.Length);
        for (var i = 0; i < parentWorld.Length; i++)
        {
            destination[i] = MultiplySimd(Quaternion.Conjugate(parentWorld[i]), childWorld[i]);
        }
    }

    /// <summary>
    /// Computes shortest-arc spherical linear interpolation between <paramref name="a"/> and
    /// <paramref name="b"/> at fraction <paramref name="t"/> into <paramref name="destination"/>.
    /// Uses a cancellation-free <c>2 * asin(|a - b| / 2)</c> Chebyshev minimax formulation in
    /// portable <see cref="Vector{T}"/> SIMD (max error &lt; 2e-5 degrees vs double-precision
    /// scalar slerp across <c>[0, 180]</c> degrees).
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void SlerpBatch(
        ReadOnlySpan<Quaternion> a,
        ReadOnlySpan<Quaternion> b,
        float t,
        Span<Quaternion> destination)
    {
        ValidatePairLengths(a.Length, b.Length, destination.Length);
        if (!float.IsFinite(t))
        {
            throw new ArgumentException("Interpolation factor must be finite.", nameof(t));
        }

        var count = a.Length;
        if (count == 0)
        {
            return;
        }

        if (t == 0f)
        {
            NormalizeBatch(a, destination);
            return;
        }

        if (t == 1f)
        {
            NormalizeBatch(b, destination);
            return;
        }

        var i = 0;
        if (Vector.IsHardwareAccelerated && count >= Vector<float>.Count)
        {
            var width = Vector<float>.Count;
            Span<float> ax = stackalloc float[width];
            Span<float> ay = stackalloc float[width];
            Span<float> az = stackalloc float[width];
            Span<float> aw = stackalloc float[width];
            Span<float> bx = stackalloc float[width];
            Span<float> by = stackalloc float[width];
            Span<float> bz = stackalloc float[width];
            Span<float> bw = stackalloc float[width];

            var vZero = Vector<float>.Zero;
            var vOne = Vector<float>.One;
            var vHalf = new Vector<float>(0.5f);
            var vTwo = new Vector<float>(2f);
            var vEps = new Vector<float>(MinLengthSquared);
            var vSubnormalGuard = new Vector<float>(1e-18f);
            var vSmallU = new Vector<float>(1e-3f);
            var vMaxU = new Vector<float>(0.70710678f);
            var vT = new Vector<float>(t);
            var vOneMinusT = new Vector<float>(1f - t);

            var limit = count - width;
            for (; i <= limit; i += width)
            {
                LoadQuaternions(a, i, width, ax, ay, az, aw);
                LoadQuaternions(b, i, width, bx, by, bz, bw);

                var vax = FlushTiny(new Vector<float>(ax), vSubnormalGuard, vZero);
                var vay = FlushTiny(new Vector<float>(ay), vSubnormalGuard, vZero);
                var vaz = FlushTiny(new Vector<float>(az), vSubnormalGuard, vZero);
                var vaw = FlushTiny(new Vector<float>(aw), vSubnormalGuard, vZero);
                NormalizeExactInPlace(ref vax, ref vay, ref vaz, ref vaw, vZero, vOne, vEps);

                var vbx = FlushTiny(new Vector<float>(bx), vSubnormalGuard, vZero);
                var vby = FlushTiny(new Vector<float>(by), vSubnormalGuard, vZero);
                var vbz = FlushTiny(new Vector<float>(bz), vSubnormalGuard, vZero);
                var vbw = FlushTiny(new Vector<float>(bw), vSubnormalGuard, vZero);
                NormalizeExactInPlace(ref vbx, ref vby, ref vbz, ref vbw, vZero, vOne, vEps);

                // Shortest arc: negate b lanes where dot < 0.
                var dot = vax * vbx + vay * vby + vaz * vbz + vaw * vbw;
                var flip = Vector.LessThan(dot, vZero);
                vbx = Vector.ConditionalSelect(flip, -vbx, vbx);
                vby = Vector.ConditionalSelect(flip, -vby, vby);
                vbz = Vector.ConditionalSelect(flip, -vbz, vbz);
                vbw = Vector.ConditionalSelect(flip, -vbw, vbw);

                // Cancellation-free half-angle sine: u = 0.5 * |a - b| = sin(theta / 2) in [0, 1/sqrt(2)].
                var dx = FlushTiny(vax - vbx, vSubnormalGuard, vZero);
                var dy = FlushTiny(vay - vby, vSubnormalGuard, vZero);
                var dz = FlushTiny(vaz - vbz, vSubnormalGuard, vZero);
                var dw = FlushTiny(vaw - vbw, vSubnormalGuard, vZero);
                var distSq = dx * dx + dy * dy + dz * dz + dw * dw;
                var u = Vector.Min(vHalf * Vector.SquareRoot(distSq), vMaxU);

                // NLERP weights (for small angles where u < 1e-3, accurate to < 1e-9).
                var small = Vector.LessThan(u, vSmallU);
                var safeU = Vector.ConditionalSelect(small, vHalf, u);

                // theta0 = 2 * asin(u); sin(theta0) = 2 * u * sqrt(1 - u^2).
                var theta0 = vTwo * EvalAsin(safeU);
                var sinTheta0 = vTwo * safeU * Vector.SquareRoot(Vector.Max(vZero, vOne - safeU * safeU));
                var invSin = vOne / sinTheta0;

                var s0Slerp = EvalSin(vOneMinusT * theta0) * invSin;
                var s1Slerp = EvalSin(vT * theta0) * invSin;

                var s0 = Vector.ConditionalSelect(small, vOneMinusT, s0Slerp);
                var s1 = Vector.ConditionalSelect(small, vT, s1Slerp);

                var rx = s0 * vax + s1 * vbx;
                var ry = s0 * vay + s1 * vby;
                var rz = s0 * vaz + s1 * vbz;
                var rw = s0 * vaw + s1 * vbw;

                NormalizeExactInPlace(ref rx, ref ry, ref rz, ref rw, vZero, vOne, vEps);
                StoreQuaternions(rx, ry, rz, rw, ax, ay, az, aw, destination, i, width);
            }
        }

        for (; i < count; i++)
        {
            destination[i] = QuaternionMath.Slerp(a[i], b[i], t);
        }
    }

    /// <summary>
    /// Rotates every vector in <paramref name="vectors"/> by the matching unit quaternion in
    /// <paramref name="rotations"/> into <paramref name="destination"/> using 128-bit AoS
    /// <see cref="Vector3.Transform(Vector3, Quaternion)"/> SIMD intrinsics.
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void RotateBatch(
        ReadOnlySpan<Vector3> vectors,
        ReadOnlySpan<Quaternion> rotations,
        Span<Vector3> destination)
    {
        ValidatePairLengths(vectors.Length, rotations.Length, destination.Length);
        for (var i = 0; i < vectors.Length; i++)
        {
            destination[i] = Vector3.Transform(vectors[i], rotations[i]);
        }
    }

    /// <summary>
    /// Aligns each quaternion in <paramref name="source"/> to the hemisphere of
    /// <paramref name="reference"/> (<c>dot &lt; 0 ? -q : q</c>) into <paramref name="destination"/>
    /// using 128-bit AoS <see cref="Quaternion.Dot"/> SIMD intrinsics.
    /// Bit-identical to <see cref="QuaternionMath.AlignSign"/>.
    /// </summary>
#if !NETSTANDARD2_1
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public static void AlignSignBatch(
        ReadOnlySpan<Quaternion> source,
        ReadOnlySpan<Quaternion> reference,
        Span<Quaternion> destination)
    {
        ValidatePairLengths(source.Length, reference.Length, destination.Length);
        for (var i = 0; i < source.Length; i++)
        {
            var q = source[i];
            destination[i] = Quaternion.Dot(q, reference[i]) < 0f ? Quaternion.Negate(q) : q;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> FlushTiny(Vector<float> v, Vector<float> threshold, Vector<float> zero)
        => Vector.ConditionalSelect(Vector.LessThan(Vector.Abs(v), threshold), zero, v);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Quaternion MultiplySimd(Quaternion a, Quaternion b)
        => NormalizeFast(Quaternion.Multiply(a, b));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static Quaternion NormalizeFast(Quaternion q)
    {
        var lengthSquared = q.LengthSquared();
        if (lengthSquared < MinLengthSquared)
        {
            return Quaternion.Identity;
        }

        return Quaternion.Normalize(q);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> EvalAsin(Vector<float> u)
    {
        var x = u * u;
        var p = new Vector<float>(AsinC6);
        p = p * x + new Vector<float>(AsinC5);
        p = p * x + new Vector<float>(AsinC4);
        p = p * x + new Vector<float>(AsinC3);
        p = p * x + new Vector<float>(AsinC2);
        p = p * x + new Vector<float>(AsinC1);
        p = p * x + new Vector<float>(AsinC0);
        return u * p;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector<float> EvalSin(Vector<float> x)
    {
        var x2 = x * x;
        var p = new Vector<float>(SinC5);
        p = p * x2 + new Vector<float>(SinC4);
        p = p * x2 + new Vector<float>(SinC3);
        p = p * x2 + new Vector<float>(SinC2);
        p = p * x2 + new Vector<float>(SinC1);
        p = p * x2 + Vector<float>.One;
        return x * p;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void NormalizeExactInPlace(
        ref Vector<float> x,
        ref Vector<float> y,
        ref Vector<float> z,
        ref Vector<float> w,
        Vector<float> vZero,
        Vector<float> vOne,
        Vector<float> vEps)
    {
        var lenSq = x * x + y * y + z * z + w * w;
        var valid = Vector.GreaterThanOrEqual(lenSq, vEps);
        var safeLenSq = Vector.ConditionalSelect(valid, lenSq, vOne);
        var len = Vector.SquareRoot(safeLenSq);
        x = Vector.ConditionalSelect(valid, x / len, vZero);
        y = Vector.ConditionalSelect(valid, y / len, vZero);
        z = Vector.ConditionalSelect(valid, z / len, vZero);
        w = Vector.ConditionalSelect(valid, w / len, vOne);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void LoadQuaternions(
        ReadOnlySpan<Quaternion> src,
        int offset,
        int width,
        Span<float> x,
        Span<float> y,
        Span<float> z,
        Span<float> w)
    {
        for (var k = 0; k < width; k++)
        {
            var q = src[offset + k];
            x[k] = q.X;
            y[k] = q.Y;
            z[k] = q.Z;
            w[k] = q.W;
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void StoreQuaternions(
        Vector<float> vx,
        Vector<float> vy,
        Vector<float> vz,
        Vector<float> vw,
        Span<float> x,
        Span<float> y,
        Span<float> z,
        Span<float> w,
        Span<Quaternion> dst,
        int offset,
        int width)
    {
#if NETSTANDARD2_1
        for (var k = 0; k < width; k++)
        {
            dst[offset + k] = new Quaternion(vx[k], vy[k], vz[k], vw[k]);
        }
#else
        vx.CopyTo(x);
        vy.CopyTo(y);
        vz.CopyTo(z);
        vw.CopyTo(w);
        for (var k = 0; k < width; k++)
        {
            dst[offset + k] = new Quaternion(x[k], y[k], z[k], w[k]);
        }
#endif
    }

    private static void ValidateDestinationLength(int sourceLength, int destinationLength, string paramName)
    {
        if (destinationLength < sourceLength)
        {
            throw new ArgumentException(
                $"Destination length ({destinationLength}) must be at least source length ({sourceLength}).",
                paramName);
        }
    }

    private static void ValidatePairLengths(int lengthA, int lengthB, int destinationLength)
    {
        if (lengthA != lengthB)
        {
            throw new ArgumentException($"Input spans must have equal lengths ({lengthA} != {lengthB}).");
        }

        if (destinationLength < lengthA)
        {
            throw new ArgumentException(
                $"Destination length ({destinationLength}) must be at least input length ({lengthA}).",
                nameof(destinationLength));
        }
    }
}
