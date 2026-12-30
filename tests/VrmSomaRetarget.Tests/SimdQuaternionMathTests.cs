using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class SimdQuaternionMathTests
{
    private readonly ITestOutputHelper _output;

    public SimdQuaternionMathTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(8)]
    [InlineData(9)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(17)]
    [InlineData(54)]
    [InlineData(77)]
    public void SimdBatchOperations_MatchScalarPath_AcrossAlignedAndTailSizes(int length)
    {
        var rng = new Random(1375 + length);
        var a = new Quaternion[length];
        var b = new Quaternion[length];
        var vecs = new Vector3[length];
        for (var i = 0; i < length; i++)
        {
            a[i] = RandomQuaternion(rng, unnormalized: (i % 5) == 0, zero: (i % 13) == 12);
            b[i] = RandomQuaternion(rng, unnormalized: (i % 4) == 0, zero: (i % 17) == 16);
            if ((i % 3) == 0 && a[i].LengthSquared() > 1e-6f && b[i].LengthSquared() > 1e-6f)
            {
                // Force negative dot product (opposite hemisphere) on every 3rd lane.
                if (Quaternion.Dot(a[i], b[i]) > 0f)
                {
                    b[i] = Quaternion.Negate(b[i]);
                }
            }
            else if ((i % 7) == 2 && a[i].LengthSquared() > 1e-6f)
            {
                // Force near-identical small-angle pair to exercise the NLERP branch.
                b[i] = QuaternionMath.Multiply(a[i], QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 0.02f));
            }

            vecs[i] = new Vector3((float)(rng.NextDouble() * 4 - 2), (float)(rng.NextDouble() * 4 - 2), (float)(rng.NextDouble() * 4 - 2));
        }

        var simdQ = new Quaternion[length];
        var simdV = new Vector3[length];

        // 1. NormalizeBatch (bit-exact)
        SimdQuaternionMath.NormalizeBatch(a, simdQ);
        for (var i = 0; i < length; i++)
        {
            Assert.Equal(QuaternionMath.Normalize(a[i]), simdQ[i]);
        }

        // 2. AlignSignBatch (bit-exact)
        SimdQuaternionMath.AlignSignBatch(a, b, simdQ);
        for (var i = 0; i < length; i++)
        {
            Assert.Equal(QuaternionMath.AlignSign(a[i], b[i]), simdQ[i]);
        }

        // 3. MultiplyBatch (within 5e-7 component / 5e-5 deg)
        SimdQuaternionMath.MultiplyBatch(a, b, simdQ);
        for (var i = 0; i < length; i++)
        {
            var expected = QuaternionMath.Multiply(a[i], b[i]);
            AssertQuaternionClose(expected, simdQ[i], 5e-7f, 5e-5);
        }

        // 4. DeltaBatch (within 5e-7 component / 5e-5 deg)
        SimdQuaternionMath.DeltaBatch(a, b, simdQ);
        for (var i = 0; i < length; i++)
        {
            var expected = QuaternionMath.Delta(a[i], b[i]);
            AssertQuaternionClose(expected, simdQ[i], 5e-7f, 5e-5);
        }

        // 5. RelativeBatch (within 5e-7 component / 5e-5 deg)
        SimdQuaternionMath.RelativeBatch(a, b, simdQ);
        for (var i = 0; i < length; i++)
        {
            var expected = QuaternionMath.Multiply(QuaternionMath.Conjugate(a[i]), b[i]);
            AssertQuaternionClose(expected, simdQ[i], 5e-7f, 5e-5);
        }

        // 6. SlerpBatch across t values (within 1e-6 component / 5e-5 deg)
        foreach (var t in new[] { 0f, 0.01f, 0.25f, 0.37f, 0.5f, 0.73f, 0.99f, 1f })
        {
            SimdQuaternionMath.SlerpBatch(a, b, t, simdQ);
            for (var i = 0; i < length; i++)
            {
                var expected = QuaternionMath.Slerp(a[i], b[i], t);
                AssertQuaternionClose(expected, simdQ[i], 1e-6f, 5e-5);
            }
        }

        // 7. RotateBatch (bit-exact with QuaternionMath.Rotate)
        var unitA = new Quaternion[length];
        SimdQuaternionMath.NormalizeBatch(a, unitA);
        SimdQuaternionMath.RotateBatch(vecs, unitA, simdV);
        for (var i = 0; i < length; i++)
        {
            Assert.Equal(QuaternionMath.Rotate(vecs[i], unitA[i]), simdV[i]);
        }
    }

    [Fact]
    public void SlerpBatch_FullAngleSweep_0To180Degrees_MatchesScalarWithinTolerance()
    {
        const int count = 181;
        var a = new Quaternion[count];
        var b = new Quaternion[count];
        var simd = new Quaternion[count];
        var axis = Vector3.Normalize(new Vector3(0.3f, 0.8f, -0.5f));
        for (var deg = 0; deg < count; deg++)
        {
            a[deg] = Quaternion.Identity;
            b[deg] = QuaternionMath.FromAxisAngleDegrees(axis, deg);
            if ((deg & 1) == 1)
            {
                b[deg] = Quaternion.Negate(b[deg]); // opposite hemisphere
            }
        }

        double maxAngleErrDeg = 0;
        foreach (var t in new[] { 0.05f, 0.2f, 0.37f, 0.5f, 0.8f, 0.95f })
        {
            SimdQuaternionMath.SlerpBatch(a, b, t, simd);
            for (var i = 0; i < count; i++)
            {
                var expected = QuaternionMath.Slerp(a[i], b[i], t);
                var errDeg = QuaternionMath.AngleBetweenDegrees(expected, simd[i]);
                if (errDeg > maxAngleErrDeg)
                {
                    maxAngleErrDeg = errDeg;
                }

                Assert.True(errDeg < 5e-5, $"deg={i}, t={t}: angle error {errDeg:E3} deg exceeds 5e-5 deg.");
            }
        }

        _output.WriteLine($"SlerpBatch full 0..180 deg sweep max angular error vs double scalar = {maxAngleErrDeg:E3} deg");
    }

    [Fact]
    public void SimdBatchOperations_SupportInPlaceAliasing_AndAreDeterministic()
    {
        var rng = new Random(42);
        const int n = 35;
        var a = new Quaternion[n];
        var b = new Quaternion[n];
        var v = new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            a[i] = RandomQuaternion(rng, unnormalized: false, zero: false);
            b[i] = RandomQuaternion(rng, unnormalized: false, zero: false);
            v[i] = new Vector3(i * 0.1f, -0.5f, 1.2f);
        }

        var slerpRef = new Quaternion[n];
        SimdQuaternionMath.SlerpBatch(a, b, 0.37f, slerpRef);

        var aliasA = (Quaternion[])a.Clone();
        SimdQuaternionMath.SlerpBatch(aliasA, b, 0.37f, aliasA);
        Assert.Equal(slerpRef, aliasA);

        var aliasB = (Quaternion[])b.Clone();
        SimdQuaternionMath.SlerpBatch(a, aliasB, 0.37f, aliasB);
        Assert.Equal(slerpRef, aliasB);

        var mulRef = new Quaternion[n];
        SimdQuaternionMath.MultiplyBatch(a, b, mulRef);
        var mulAlias = (Quaternion[])a.Clone();
        SimdQuaternionMath.MultiplyBatch(mulAlias, b, mulAlias);
        Assert.Equal(mulRef, mulAlias);

        var rotRef = new Vector3[n];
        SimdQuaternionMath.RotateBatch(v, a, rotRef);
        var rotAlias = (Vector3[])v.Clone();
        SimdQuaternionMath.RotateBatch(rotAlias, a, rotAlias);
        Assert.Equal(rotRef, rotAlias);
    }

    [Fact]
    public void SimdBatchOperations_ZeroAllocation_InSteadyState()
    {
        const int n = 54;
        var a = new Quaternion[n];
        var b = new Quaternion[n];
        var dstQ = new Quaternion[n];
        var v = new Vector3[n];
        var dstV = new Vector3[n];
        Array.Fill(a, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 25f));
        Array.Fill(b, QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 70f));
        Array.Fill(v, new Vector3(0.2f, 0.4f, -0.1f));

        // Tier-1 JIT warmup (64 iterations).
        for (var i = 0; i < 64; i++)
        {
            SimdQuaternionMath.NormalizeBatch(a, dstQ);
            SimdQuaternionMath.MultiplyBatch(a, b, dstQ);
            SimdQuaternionMath.DeltaBatch(a, b, dstQ);
            SimdQuaternionMath.RelativeBatch(a, b, dstQ);
            SimdQuaternionMath.SlerpBatch(a, b, 0.37f, dstQ);
            SimdQuaternionMath.RotateBatch(v, a, dstV);
            SimdQuaternionMath.AlignSignBatch(a, b, dstQ);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 16; i++)
        {
            SimdQuaternionMath.NormalizeBatch(a, dstQ);
            SimdQuaternionMath.MultiplyBatch(a, b, dstQ);
            SimdQuaternionMath.DeltaBatch(a, b, dstQ);
            SimdQuaternionMath.RelativeBatch(a, b, dstQ);
            SimdQuaternionMath.SlerpBatch(a, b, 0.37f, dstQ);
            SimdQuaternionMath.RotateBatch(v, a, dstV);
            SimdQuaternionMath.AlignSignBatch(a, b, dstQ);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void SimdBatchOperations_ValidateArguments()
    {
        var q4 = new Quaternion[4];
        var q3 = new Quaternion[3];
        var v4 = new Vector3[4];
        var v3 = new Vector3[3];

        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.NormalizeBatch(q4, q3));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.MultiplyBatch(q4, q3, q4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.MultiplyBatch(q4, q4, q3));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.DeltaBatch(q4, q3, q4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.RelativeBatch(q4, q3, q4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.SlerpBatch(q4, q4, float.NaN, q4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.SlerpBatch(q4, q4, float.PositiveInfinity, q4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.RotateBatch(v4, q3, v4));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.RotateBatch(v4, q4, v3));
        Assert.Throws<ArgumentException>(() => SimdQuaternionMath.AlignSignBatch(q4, q3, q4));
    }

    /// <summary>
    /// Measurement-only CPU hotspot profile and scalar-vs-SIMD microbenchmark (NOT a pass/fail timing bar).
    /// Measures full clip transfer, per-stage breakdown of RetargetCore, real-time RuntimePoseBuffer
    /// interpolation/blending, and scalar vs SimdQuaternionMath batch kernels.
    /// </summary>
    [Fact]
    public void Measurement_CpuHotspotBreakdown_And_Microbenchmarks()
    {
        var clip = LoadWalkDemoClip();
        var target = LoadFixtureSkeleton("humanis-default");
        var source = SomaAdapter.GetSkeleton(clip.RestReference);
        var sourcePoses = new Pose[clip.FrameCount];
        for (var f = 0; f < clip.FrameCount; f++)
        {
            sourcePoses[f] = SomaAdapter.Decode(clip.Frames[f], clip.RotationConvention, clip.RestReference);
        }

        var transferred = TransferClip.Transfer(clip, target);
        var targetPoses = transferred.Poses;

        // Warmup JIT across all paths.
        for (var w = 0; w < 20; w++)
        {
            _ = TransferClip.Transfer(clip, target);
            _ = target.ForwardKinematics(targetPoses[0], out _);
            _ = target.WorldDeltas(targetPoses[0]);
        }

        var bufA = new RuntimePoseBuffer(target);
        var bufB = new RuntimePoseBuffer(target);
        var bufOut = new RuntimePoseBuffer(target);
        bufA.WriteFrom(targetPoses[10], 0.33f);
        bufB.WriteFrom(targetPoses[40], 1.33f);
        for (var w = 0; w < 256; w++)
        {
            bufOut.WriteInterpolated(targetPoses[10], targetPoses[11], 0.37f, 0.35f);
            bufOut.Blend(bufA, bufB, 0.42f, 0.8f);
        }

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "Environment: CPUs={0}, Vector.IsHardwareAccelerated={1}, Vector<float>.Count={2}, target='{3}' ({4} joints), clip='{5}' ({6} frames)",
            Environment.ProcessorCount,
            SimdQuaternionMath.IsHardwareAccelerated,
            SimdQuaternionMath.SimdWidth,
            target.Definition.Name,
            target.Count,
            clip.Name,
            clip.FrameCount));

        // 1. End-to-end TransferClip (100 reps = 9,100 frames)
        const int clipReps = 100;
        var swTransfer = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            _ = TransferClip.Transfer(clip, target);
        }

        swTransfer.Stop();

        var swDecode = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            for (var f = 0; f < clip.FrameCount; f++)
            {
                _ = SomaAdapter.Decode(clip.Frames[f], clip.RotationConvention, clip.RestReference);
            }
        }

        swDecode.Stop();

        var swCore = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            for (var f = 0; f < clip.FrameCount; f++)
            {
                _ = RetargetCore.Transfer(sourcePoses[f], source, target);
            }
        }

        swCore.Stop();

        var swSourceFk = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            for (var f = 0; f < clip.FrameCount; f++)
            {
                _ = source.WorldRotations(sourcePoses[f]);
            }
        }

        swSourceFk.Stop();

        var swTargetFk = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            for (var f = 0; f < clip.FrameCount; f++)
            {
                _ = target.ForwardKinematics(targetPoses[f], out _);
            }
        }

        swTargetFk.Stop();

        var swSign = Stopwatch.StartNew();
        for (var r = 0; r < clipReps; r++)
        {
            _ = QuaternionSignContinuity.Apply(targetPoses);
        }

        swSign.Stop();

        // 2. Real-time RuntimePoseBuffer sampling & blending (20,000 samples x 54 joints)
        // Collect garbage from Section 1's allocating clip loops and ensure Tier-1 JIT promotion.
        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (var w = 0; w < 2000; w++)
        {
            var f = w % (clip.FrameCount - 1);
            bufOut.WriteInterpolated(targetPoses[f], targetPoses[f + 1], 0.37f, f / 30f);
            bufOut.Blend(bufA, bufB, 0.42f, 0.8f);
        }

        const int sampleReps = 20_000;
        var swInterp = Stopwatch.StartNew();
        for (var i = 0; i < sampleReps; i++)
        {
            var f = i % (clip.FrameCount - 1);
            bufOut.WriteInterpolated(targetPoses[f], targetPoses[f + 1], 0.37f, f / 30f);
        }

        swInterp.Stop();

        var swBlend = Stopwatch.StartNew();
        for (var i = 0; i < sampleReps; i++)
        {
            bufOut.Blend(bufA, bufB, 0.42f, 0.8f);
        }

        swBlend.Stop();

        // 3. Direct Scalar vs SIMD microbenchmarks (20,000 x 54 = 1.08M ops)
        var qa = targetPoses[10].LocalRotations;
        var qb = targetPoses[40].LocalRotations;
        var qOut = new Quaternion[target.Count];
        var vIn = new Vector3[target.Count];
        var vOut = new Vector3[target.Count];
        for (var i = 0; i < target.Count; i++)
        {
            vIn[i] = target.RestLocalPosition(i);
        }

        // Warmup SIMD kernels (Tier-1 JIT promotion)
        for (var w = 0; w < 1000; w++)
        {
            SimdQuaternionMath.SlerpBatch(qa, qb, 0.37f, qOut);
            SimdQuaternionMath.MultiplyBatch(qa, qb, qOut);
            SimdQuaternionMath.DeltaBatch(qa, qb, qOut);
            SimdQuaternionMath.NormalizeBatch(qa, qOut);
            SimdQuaternionMath.RotateBatch(vIn, qa, vOut);
        }

        var swScalarSlerp = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            for (var i = 0; i < qa.Length; i++)
            {
                qOut[i] = QuaternionMath.Slerp(qa[i], qb[i], 0.37f);
            }
        }

        swScalarSlerp.Stop();

        var swSimdSlerp = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            SimdQuaternionMath.SlerpBatch(qa, qb, 0.37f, qOut);
        }

        swSimdSlerp.Stop();

        var swScalarMul = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            for (var i = 0; i < qa.Length; i++)
            {
                qOut[i] = QuaternionMath.Multiply(qa[i], qb[i]);
            }
        }

        swScalarMul.Stop();

        var swSimdMul = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            SimdQuaternionMath.MultiplyBatch(qa, qb, qOut);
        }

        swSimdMul.Stop();

        var swScalarDelta = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            for (var i = 0; i < qa.Length; i++)
            {
                qOut[i] = QuaternionMath.Delta(qa[i], qb[i]);
            }
        }

        swScalarDelta.Stop();

        var swSimdDelta = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            SimdQuaternionMath.DeltaBatch(qa, qb, qOut);
        }

        swSimdDelta.Stop();

        var swScalarNorm = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            for (var i = 0; i < qa.Length; i++)
            {
                qOut[i] = QuaternionMath.Normalize(qa[i]);
            }
        }

        swScalarNorm.Stop();

        var swSimdNorm = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            SimdQuaternionMath.NormalizeBatch(qa, qOut);
        }

        swSimdNorm.Stop();

        var swWorldDeltas = Stopwatch.StartNew();
        for (var r = 0; r < sampleReps; r++)
        {
            _ = target.WorldDeltas(targetPoses[10]);
        }

        swWorldDeltas.Stop();

        var swLocalFromWorld = Stopwatch.StartNew();
        var world10 = target.WorldRotations(targetPoses[10]);
        for (var r = 0; r < sampleReps; r++)
        {
            _ = target.LocalFromWorld(world10, targetPoses[10].RootTranslation);
        }

        swLocalFromWorld.Stop();

        _output.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "1. Clip pipeline (100 reps = 9,100 frames): TransferClip={0:F2} ms | SomaDecode={1:F2} ms | RetargetCore={2:F2} ms | SourceWorldRot={3:F2} ms | TargetFK={4:F2} ms | SignContinuity={5:F2} ms",
            swTransfer.Elapsed.TotalMilliseconds,
            swDecode.Elapsed.TotalMilliseconds,
            swCore.Elapsed.TotalMilliseconds,
            swSourceFk.Elapsed.TotalMilliseconds,
            swTargetFk.Elapsed.TotalMilliseconds,
            swSign.Elapsed.TotalMilliseconds));

        _output.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "2. Real-time RuntimePoseBuffer (20,000 samples x 54 joints): WriteInterpolated={0:F2} ms | Blend={1:F2} ms",
            swInterp.Elapsed.TotalMilliseconds,
            swBlend.Elapsed.TotalMilliseconds));

        _output.WriteLine(string.Format(CultureInfo.InvariantCulture,
            "3. Microbenchmarks (20,000 x 54 = 1.08M ops): Slerp scalar={0:F2} ms vs SIMD={1:F2} ms | Multiply scalar={2:F2} ms vs SIMD={3:F2} ms | Delta scalar={4:F2} ms vs SIMD={5:F2} ms | Normalize scalar={6:F2} ms vs SIMD={7:F2} ms | WorldDeltas={8:F2} ms | LocalFromWorld={9:F2} ms",
            swScalarSlerp.Elapsed.TotalMilliseconds,
            swSimdSlerp.Elapsed.TotalMilliseconds,
            swScalarMul.Elapsed.TotalMilliseconds,
            swSimdMul.Elapsed.TotalMilliseconds,
            swScalarDelta.Elapsed.TotalMilliseconds,
            swSimdDelta.Elapsed.TotalMilliseconds,
            swScalarNorm.Elapsed.TotalMilliseconds,
            swSimdNorm.Elapsed.TotalMilliseconds,
            swWorldDeltas.Elapsed.TotalMilliseconds,
            swLocalFromWorld.Elapsed.TotalMilliseconds));

        Assert.True(qOut[0].LengthSquared() > 0.5f);
        Assert.True(float.IsFinite(vOut[0].X));
    }

    private static Quaternion RandomQuaternion(Random rng, bool unnormalized, bool zero)
    {
        if (zero)
        {
            return new Quaternion(0f, 0f, 0f, 0f);
        }

        var q = new Quaternion(
            (float)(rng.NextDouble() * 2 - 1),
            (float)(rng.NextDouble() * 2 - 1),
            (float)(rng.NextDouble() * 2 - 1),
            (float)(rng.NextDouble() * 2 - 1));
        if (q.LengthSquared() < 1e-4f)
        {
            q = Quaternion.Identity;
        }

        q = QuaternionMath.Normalize(q);
        return unnormalized ? q * 2.75f : q;
    }

    private static void AssertQuaternionClose(Quaternion expected, Quaternion actual, float componentTol, double angleTolDeg)
    {
        var aligned = Quaternion.Dot(expected, actual) < 0f ? Quaternion.Negate(actual) : actual;
        Assert.True(MathF.Abs(expected.X - aligned.X) <= componentTol, $"X mismatch: {expected} vs {actual}");
        Assert.True(MathF.Abs(expected.Y - aligned.Y) <= componentTol, $"Y mismatch: {expected} vs {actual}");
        Assert.True(MathF.Abs(expected.Z - aligned.Z) <= componentTol, $"Z mismatch: {expected} vs {actual}");
        Assert.True(MathF.Abs(expected.W - aligned.W) <= componentTol, $"W mismatch: {expected} vs {actual}");
        Assert.True(QuaternionMath.AngleBetweenDegrees(expected, actual) <= angleTolDeg,
            $"Angle mismatch: {QuaternionMath.AngleBetweenDegrees(expected, actual):E3} deg");
    }

    private static SomaClip LoadWalkDemoClip()
    {
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        return SourceClip.Load(walkPath).ToSomaClip();
    }

    private static Skeleton LoadFixtureSkeleton(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VrmSomaRetarget.sln")))
        {
            dir = dir.Parent;
        }

        var path = Path.Combine(dir!.FullName, "fixtures", name, $"{name}.vrm");
        return VrmAdapter.ReadFile(path).Skeleton!;
    }
}
