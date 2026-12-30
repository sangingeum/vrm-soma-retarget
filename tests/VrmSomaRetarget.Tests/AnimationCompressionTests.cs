using System.Globalization;
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class AnimationCompressionTests
{
    private readonly ITestOutputHelper _output;

    public AnimationCompressionTests(ITestOutputHelper output) => _output = output;

    [Theory]
    [InlineData(8)]
    [InlineData(10)]
    [InlineData(12)]
    [InlineData(15)]
    [InlineData(16)]
    [InlineData(32)]
    public void QuantizeQuaternion_SmallestThree_StaysWithinTheoreticalBound(int bits)
    {
        var bound = AnimationCompressor.TheoreticalMaxQuaternionErrorDegrees(bits);
        var rng = new Random(20261230 + bits);

        // Include explicit edge cases: identity, 180-deg axes, negative signs, and equal-magnitude boundary (±0.5).
        var edgeCases = new[]
        {
            Quaternion.Identity,
            new Quaternion(0f, 0f, 0f, -1f),
            new Quaternion(1f, 0f, 0f, 0f),
            new Quaternion(-1f, 0f, 0f, 0f),
            new Quaternion(0f, 1f, 0f, 0f),
            new Quaternion(0f, 0f, 1f, 0f),
            new Quaternion(0.5f, 0.5f, 0.5f, 0.5f),
            new Quaternion(-0.5f, 0.5f, -0.5f, 0.5f),
            new Quaternion(0.5f, -0.5f, 0.5f, -0.5f),
            Quaternion.CreateFromAxisAngle(Vector3.Normalize(new Vector3(1f, 2f, 3f)), MathF.PI * 0.99f),
        };

        var worstDeg = 0.0;
        foreach (var q in edgeCases)
        {
            var qHat = AnimationCompressor.QuantizeQuaternion(q, bits);
            Assert.InRange(qHat.Length(), 0.9999f, 1.0001f);
            var err = QuaternionMath.AngleBetweenDegrees(q, qHat);
            if (err > worstDeg)
            {
                worstDeg = err;
            }

            Assert.True(err <= bound + 1e-3, $"bits={bits} edge q={q} err={err:F6}° > bound={bound:F6}°");
        }

        for (var i = 0; i < 2000; i++)
        {
            var axis = Vector3.Normalize(new Vector3(
                (float)(rng.NextDouble() * 2.0 - 1.0),
                (float)(rng.NextDouble() * 2.0 - 1.0),
                (float)(rng.NextDouble() * 2.0 - 1.0)));
            var angle = (float)(rng.NextDouble() * Math.PI * 2.0 - Math.PI);
            var q = Quaternion.CreateFromAxisAngle(axis, angle);
            if ((i & 1) == 1)
            {
                q = -q;
            }

            var qHat = AnimationCompressor.QuantizeQuaternion(q, bits);
            var err = QuaternionMath.AngleBetweenDegrees(q, qHat);
            if (err > worstDeg)
            {
                worstDeg = err;
            }

            Assert.True(err <= bound + 1e-3, $"bits={bits} sample {i}: err={err:F6}° > bound={bound:F6}°");
        }

        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "SmallestThree bits={0} ({1} bits/quat): theoreticalBound={2:F4} deg, measuredWorst={3:F5} deg",
            bits,
            bits == 32 ? 128 : 2 + 3 * bits,
            bound,
            worstDeg));
    }

    [Fact]
    public void Compress_CommittedClips_RespectsErrorBoundsAndMeasuresSizeReduction()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var seedSan = LoadFixtureSkeleton("fixtures/Seed-san/Seed-san.vrm");
        var motionBricksClip = LoadMotionBricksClip();

        var cases = new (string Label, TransferClipResult Transfer, CompressionOptions Options)[]
        {
            ("walk_humanis_compact", TransferClip.Transfer(walkClip, humanis), CompressionOptions.Compact),
            ("walk_humanis_default", TransferClip.Transfer(walkClip, humanis), CompressionOptions.Default),
            ("walk_humanis_highprec", TransferClip.Transfer(walkClip, humanis), CompressionOptions.HighPrecision),
            ("walk_humanis_soma77_default", TransferClip.TransferExpanded(walkClip, humanis), CompressionOptions.Default),
            ("walk_seedsan_default", TransferClip.Transfer(walkClip, seedSan), CompressionOptions.Default),
            ("motionbricks_humanis_default", TransferClip.Transfer(motionBricksClip, humanis), CompressionOptions.Default),
            ("motionbricks_humanis_compact", TransferClip.Transfer(motionBricksClip, humanis), CompressionOptions.Compact),
        };

        foreach (var (label, transfer, options) in cases)
        {
            var compressed = AnimationCompressor.Compress(transfer, options);
            var stats = compressed.Statistics;

            Assert.Equal(transfer.FrameCount, compressed.FrameCount);
            Assert.Equal(transfer.Fps, compressed.Fps);
            Assert.Equal(transfer.RootScale, compressed.RootScale);
            Assert.Equal(stats.CompressedBytes, compressed.ToBytes().Length);

            // Error guarantees must hold strictly.
            Assert.True(
                stats.MaxAngularErrorDegrees <= options.MaxAngularErrorDegrees + 1e-5,
                $"{label}: MaxAngularErrorDegrees {stats.MaxAngularErrorDegrees:F6}° exceeded {options.MaxAngularErrorDegrees:F6}°");
            Assert.True(
                stats.MaxRootPositionErrorMetres <= options.MaxRootPositionErrorMetres + 1e-6,
                $"{label}: MaxRootPositionErrorMetres {stats.MaxRootPositionErrorMetres:F6} m exceeded {options.MaxRootPositionErrorMetres:F6} m");

            // Compression must reduce payload size and bits/joint/frame.
            Assert.True(stats.CompressedBytes < stats.UncompressedBytes, $"{label}: expected compressed < uncompressed");
            Assert.True(stats.CompressionRatio > 1.0, $"{label}: expected ratio > 1");
            Assert.True(stats.CompressedBitsPerJointFrame < stats.UncompressedBitsPerJointFrame);

            // Independently re-verify every (frame, joint) on Decompress().
            var decompressed = AnimationCompressor.Decompress(compressed);
            Assert.Equal(transfer.FrameCount, decompressed.Count);

            var recomputedMaxAng = 0.0;
            var recomputedMaxRoot = 0.0;
            for (var f = 0; f < transfer.FrameCount; f++)
            {
                var rErr = Vector3.Distance(transfer.Poses[f].RootTranslation, decompressed[f].RootTranslation);
                if (rErr > recomputedMaxRoot)
                {
                    recomputedMaxRoot = rErr;
                }

                for (var j = 0; j < transfer.Target.Count; j++)
                {
                    var aErr = QuaternionMath.AngleBetweenDegrees(
                        transfer.Poses[f].LocalRotations[j],
                        decompressed[f].LocalRotations[j]);
                    if (aErr > recomputedMaxAng)
                    {
                        recomputedMaxAng = aErr;
                    }
                }
            }

            Assert.InRange(Math.Abs(recomputedMaxAng - stats.MaxAngularErrorDegrees), 0.0, 1e-4);
            Assert.InRange(Math.Abs(recomputedMaxRoot - stats.MaxRootPositionErrorMetres), 0.0, 1e-6);
            Assert.True(recomputedMaxAng <= options.MaxAngularErrorDegrees + 1e-5);
            Assert.True(recomputedMaxRoot <= options.MaxRootPositionErrorMetres + 1e-6);

            _output.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0}: frames={1} joints={2} uncomp={3}B comp={4}B ratio={5:F2}x bits/jf={6:F2}->{7:F2} (rot={8:F2}) qBits={9} rBits={10} rotKF={11}/{12} constTracks={13} rootKF={14} maxAng={15:F4}deg (mean={16:F4}deg worst={17}@{18}) maxRoot={19:F6}m",
                label,
                stats.FrameCount,
                stats.JointCount,
                stats.UncompressedBytes,
                stats.CompressedBytes,
                stats.CompressionRatio,
                stats.UncompressedBitsPerJointFrame,
                stats.CompressedBitsPerJointFrame,
                stats.CompressedRotationBitsPerJointFrame,
                stats.EffectiveQuaternionBits,
                stats.EffectiveRootPositionBits,
                stats.TotalRotationKeyframes,
                stats.TotalUncompressedRotationSamples,
                stats.ConstantJointTracks,
                stats.RootKeyframes,
                stats.MaxAngularErrorDegrees,
                stats.MeanAngularErrorDegrees,
                stats.WorstErrorJoint,
                stats.WorstErrorFrame,
                stats.MaxRootPositionErrorMetres));
        }
    }

    [Fact]
    public void Compress_PerJointErrorBoundOverride_TightensNamedJoints()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);

        var options = new CompressionOptions
        {
            QuaternionBits = 10,
            MaxAngularErrorDegrees = 0.5f,
            MaxRootPositionErrorMetres = 0.002f,
            PerJointMaxAngularErrorDegrees = new Dictionary<HumanoidJoint, float>
            {
                [HumanoidJoint.Hips] = 0.01f,
                [HumanoidJoint.LeftFoot] = 0.01f,
                [HumanoidJoint.RightFoot] = 0.01f,
            },
        };

        var compressed = AnimationCompressor.Compress(transfer, options);
        var decompressed = compressed.Decompress();

        // Effective bits must have been auto-promoted from 10 to satisfy the 0.01° per-joint overrides.
        Assert.True(compressed.Statistics.EffectiveQuaternionBits > 10);

        for (var f = 0; f < transfer.FrameCount; f++)
        {
            for (var j = 0; j < humanis.Count; j++)
            {
                var semantic = humanis.SemanticOf(j);
                var bound = options.PerJointMaxAngularErrorDegrees!.TryGetValue(semantic, out var b)
                    ? b
                    : options.MaxAngularErrorDegrees;
                var err = QuaternionMath.AngleBetweenDegrees(
                    transfer.Poses[f].LocalRotations[j],
                    decompressed[f].LocalRotations[j]);
                Assert.True(err <= bound + 1e-5, $"Joint {semantic} frame {f}: err={err:F6}° > bound={bound:F6}°");
            }
        }
    }

    [Fact]
    public void Compress_RapidWorstCaseJointMotion_AutoPromotesBitsAndStaysWithinBound()
    {
        var target = SomaAdapter.Skeleton;
        const int frames = 40;
        var poses = new Pose[frames];
        var rng = new Random(77);

        for (var f = 0; f < frames; f++)
        {
            var locals = new Quaternion[target.Count];
            for (var j = 0; j < target.Count; j++)
            {
                if (j == 0 || j == 5 || j == 12)
                {
                    // Rapid high-amplitude reversals and near-boundary (±0.5) orientations.
                    var axis = Vector3.Normalize(new Vector3(
                        (float)(rng.NextDouble() * 2.0 - 1.0),
                        (float)(rng.NextDouble() * 2.0 - 1.0),
                        (float)(rng.NextDouble() * 2.0 - 1.0)));
                    var angle = (float)((f % 2 == 0 ? 1.0 : -1.0) * (1.2 + rng.NextDouble() * 1.6));
                    locals[j] = Quaternion.CreateFromAxisAngle(axis, angle);
                }
                else
                {
                    locals[j] = Quaternion.Identity;
                }
            }

            // Large 8 m root excursions with sharp turns.
            var root = new Vector3(
                MathF.Sin(f * 0.4f) * 4.0f,
                0.95f + MathF.Cos(f * 0.7f) * 0.25f,
                f * 0.2f);
            poses[f] = new Pose(locals, root);
        }

        var options = new CompressionOptions
        {
            QuaternionBits = 8, // intentionally too coarse for 0.05°
            RootPositionBits = 8, // intentionally too coarse for 0.0005 m over 8 m
            MaxAngularErrorDegrees = 0.05f,
            MaxRootPositionErrorMetres = 0.0005f,
        };

        var compressed = AnimationCompressor.Compress(poses, target, fps: 30f, name: "worst_case", options: options);
        Assert.True(compressed.Statistics.EffectiveQuaternionBits > 8);
        Assert.True(compressed.Statistics.EffectiveRootPositionBits > 8);
        Assert.True(compressed.Statistics.MaxAngularErrorDegrees <= 0.05 + 1e-5);
        Assert.True(compressed.Statistics.MaxRootPositionErrorMetres <= 0.0005 + 1e-6);

        var decompressed = compressed.Decompress();
        for (var f = 0; f < frames; f++)
        {
            Assert.True(Vector3.Distance(poses[f].RootTranslation, decompressed[f].RootTranslation) <= 0.0005 + 1e-6);
            for (var j = 0; j < target.Count; j++)
            {
                var err = QuaternionMath.AngleBetweenDegrees(poses[f].LocalRotations[j], decompressed[f].LocalRotations[j]);
                Assert.True(err <= 0.05 + 1e-5, $"frame {f} joint {j}: err={err:F6}°");
            }
        }
    }

    [Fact]
    public void Compress_ZeroErrorBound_UsesExactFloat32LosslessStorage()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);

        var options = new CompressionOptions
        {
            MaxAngularErrorDegrees = 0f,
            MaxRootPositionErrorMetres = 0f,
        };

        var compressed = AnimationCompressor.Compress(transfer, options);
        Assert.Equal(32, compressed.Statistics.EffectiveQuaternionBits);
        Assert.Equal(32, compressed.Statistics.EffectiveRootPositionBits);
        Assert.True(compressed.Statistics.MaxAngularErrorDegrees <= 1e-3);
        Assert.Equal(0.0, compressed.Statistics.MaxRootPositionErrorMetres, precision: 6);
    }

    [Fact]
    public void Compress_IsDeterministic_AndBinaryRoundTripsBitIdentically()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);

        var a = AnimationCompressor.Compress(transfer, CompressionOptions.Default);
        var b = AnimationCompressor.Compress(transfer, CompressionOptions.Default);

        var bytesA = a.ToBytes();
        var bytesB = b.ToBytes();
        Assert.Equal(bytesA, bytesB);
        Assert.Equal(a.Statistics.CompressedBytes, bytesA.Length);
        Assert.Equal(a.Statistics.MaxAngularErrorDegrees, b.Statistics.MaxAngularErrorDegrees);

        // Round-trip through FromBytes and verify exact equality on every frame & joint.
        var restored = CompressedClip.FromBytes(bytesA, humanis);
        Assert.Equal(a.FrameCount, restored.FrameCount);
        Assert.Equal(a.Fps, restored.Fps);
        Assert.Equal(a.RootScale, restored.RootScale);
        Assert.Equal(bytesA, restored.ToBytes());

        var decompA = a.Decompress();
        var decompR = restored.Decompress();
        for (var f = 0; f < a.FrameCount; f++)
        {
            Assert.Equal(decompA[f].RootTranslation, decompR[f].RootTranslation);
            for (var j = 0; j < humanis.Count; j++)
            {
                Assert.Equal(0.0, QuaternionMath.AngleBetweenDegrees(decompA[f].LocalRotations[j], decompR[f].LocalRotations[j]), precision: 6);
            }
        }

        // Corrupt payloads must throw InvalidDataException.
        Assert.Throws<InvalidDataException>(() => CompressedClip.FromBytes(ReadOnlySpan<byte>.Empty, humanis));
        var badMagic = (byte[])bytesA.Clone();
        badMagic[0] ^= 0xFF;
        Assert.Throws<InvalidDataException>(() => CompressedClip.FromBytes(badMagic, humanis));

        var badVersion = (byte[])bytesA.Clone();
        badVersion[4] = 99;
        Assert.Throws<InvalidDataException>(() => CompressedClip.FromBytes(badVersion, humanis));

        var truncated = bytesA[..(bytesA.Length - 3)];
        Assert.Throws<InvalidDataException>(() => CompressedClip.FromBytes(truncated, humanis));

        var wrongSkeleton = LoadFixtureSkeleton("fixtures/Seed-san/Seed-san.vrm");
        Assert.Throws<InvalidDataException>(() => CompressedClip.FromBytes(bytesA, wrongSkeleton));
    }

    [Fact]
    public void CompressedClip_RuntimePlayback_MatchesDecompressedPlayerAndAllocatesZeroBytes()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);

        var compressed = AnimationCompressor.Compress(transfer, CompressionOptions.Default);
        var compressedPlayer = RuntimeClipPlayer.FromCompressedClip(compressed);
        var decompressedPoses = compressed.Decompress();

        var decompressedPlayer = RuntimeClipPlayer.FromPoses(
            decompressedPoses,
            transfer.Target,
            transfer.Fps,
            transfer.Name);

        Assert.Same(compressed, compressedPlayer.CompressedClip);
        Assert.Null(compressedPlayer.TransferResult);
        Assert.Equal(decompressedPlayer.FrameCount, compressedPlayer.FrameCount);
        Assert.Equal(decompressedPlayer.DurationSeconds, compressedPlayer.DurationSeconds);

        var compBuf = new RuntimePoseBuffer(humanis);
        var decompBuf = new RuntimePoseBuffer(humanis);

        // Compare across 25 timestamps: integer frames, mid-frame interpolation, loop wrap, clamp, reverse speed.
        var samples = new (float Time, bool Loop, float Speed)[]
        {
            (0f, false, 1f),
            (0.0333333f, false, 1f),
            (0.115f, false, 1f),
            (0.50f, false, 1f),
            (1.234f, false, 1f),
            (2.999f, false, 1f),
            (5.0f, false, 1f),
            (-0.5f, false, 1f),
            (3.45f, true, 1f),
            (-0.37f, true, 1f),
            (1.1f, true, 1.5f),
            (1.1f, true, -0.75f),
        };

        var worstLocalDeg = 0.0;
        var worstWorldPosErr = 0.0;
        var worstRootErr = 0.0;

        foreach (var (time, loop, speed) in samples)
        {
            compressedPlayer.Sample(time, compBuf, loop, speed);
            decompressedPlayer.Sample(time, decompBuf, loop, speed);

            var rootErr = Vector3.Distance(compBuf.RootTranslation, decompBuf.RootTranslation);
            if (rootErr > worstRootErr)
            {
                worstRootErr = rootErr;
            }

            Assert.True(rootErr <= 1e-4f, $"Root mismatch at t={time}: {rootErr}");
            for (var j = 0; j < humanis.Count; j++)
            {
                var lErr = QuaternionMath.AngleBetweenDegrees(compBuf.GetLocalRotation(j), decompBuf.GetLocalRotation(j));
                if (lErr > worstLocalDeg)
                {
                    worstLocalDeg = lErr;
                }

                var pErr = Vector3.Distance(compBuf.GetWorldPosition(j), decompBuf.GetWorldPosition(j));
                if (pErr > worstWorldPosErr)
                {
                    worstWorldPosErr = pErr;
                }

                Assert.True(lErr <= 5e-3, $"Local rotation mismatch at t={time} joint {j}: {lErr:F6}°");
                Assert.True(pErr <= 1e-4f, $"World position mismatch at t={time} joint {j}: {pErr:F6} m");
            }
        }

        // Crossfade between two compressed players also works cleanly.
        var compact = AnimationCompressor.Compress(transfer, CompressionOptions.Compact);
        var crossfader = new RuntimeClipCrossfader(humanis);
        crossfader.Play(compressedPlayer);
        crossfader.CrossfadeTo(compact.CreatePlayer(), durationSeconds: 0.4f);
        crossfader.Advance(0.2f, compBuf);
        Assert.True(crossfader.IsCrossfading);

        // Diagnostic-aware sampling works with zero warnings on valid compressed playback.
        var diag = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Error);
        Assert.True(compressedPlayer.Sample(0.5f, compBuf, loop: true, playbackSpeed: 1f, diagnostics: diag));
        Assert.Empty(diag.Diagnostics);

        // Zero-allocation check on steady-state compressed sampling (tiered-JIT-safe window).
        for (var w = 0; w < 100; w++)
        {
            compressedPlayer.Sample(w * 0.017f, compBuf, loop: true, playbackSpeed: 1f);
        }

        var allocated = long.MaxValue;
        for (var attempt = 0; attempt < 3 && allocated != 0; attempt++)
        {
            var beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (var k = 0; k < 500; k++)
            {
                compressedPlayer.Sample(k * 0.013f, compBuf, loop: true, playbackSpeed: 1f);
            }

            allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        }

        Assert.Equal(0L, allocated);
        _output.WriteLine(string.Format(
            CultureInfo.InvariantCulture,
            "Compressed RuntimeClipPlayer vs Decompressed: worstLocalDeg={0:E2}, worstWorldPosErrM={1:E2}, worstRootErrM={2:E2}, steadyStateAllocBytes={3}",
            worstLocalDeg,
            worstWorldPosErr,
            worstRootErr,
            allocated));
    }

    [Fact]
    public void Compress_SingleFrameStaticRootAndQuantizationOnlyModes_HandledCleanly()
    {
        var target = SomaAdapter.Skeleton;
        var rest = target.RestPose();

        // Single-frame clip.
        var single = AnimationCompressor.Compress(new[] { rest }, target, fps: 30f, name: "single");
        Assert.Equal(1, single.FrameCount);
        Assert.Equal(0f, single.DurationSeconds);
        Assert.Equal(0, single.Statistics.EffectiveRootPositionBits);
        Assert.Equal(target.Count, single.Statistics.ConstantJointTracks);
        Assert.Equal(1, single.Statistics.RootKeyframes);
        var singleRestored = CompressedClip.FromBytes(single.ToBytes(), target);
        Assert.Equal(rest.RootTranslation, singleRestored.DecompressFrame(0).RootTranslation);

        // Pure quantization-only mode (no keyframe reduction, no constant-track collapsing).
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);
        var quantOnly = AnimationCompressor.Compress(transfer, new CompressionOptions
        {
            QuaternionBits = 12,
            RootPositionBits = 16,
            MaxAngularErrorDegrees = 0.1f,
            EnableKeyframeReduction = false,
            CollapseConstantTracks = false,
        });

        Assert.Equal(transfer.FrameCount * humanis.Count, quantOnly.Statistics.TotalRotationKeyframes);
        Assert.Equal(transfer.FrameCount, quantOnly.Statistics.RootKeyframes);
        Assert.Equal(0, quantOnly.Statistics.ConstantJointTracks);
        Assert.True(quantOnly.Statistics.MaxAngularErrorDegrees <= 0.1 + 1e-5);
        Assert.True(quantOnly.Statistics.CompressionRatio > 2.0);
    }

    [Fact]
    public void Compress_FromRuntimeClipPlayer_MatchesFromTransferResult()
    {
        var walkClip = LoadWalkDemoClip();
        var humanis = LoadFixtureSkeleton("fixtures/humanis-default/humanis-default.vrm");
        var transfer = TransferClip.Transfer(walkClip, humanis);
        var player = RuntimeClipPlayer.FromTransferResult(transfer);

        var fromTransfer = AnimationCompressor.Compress(transfer, CompressionOptions.Default);
        var fromPlayer = AnimationCompressor.Compress(player, CompressionOptions.Default);

        Assert.Equal(fromTransfer.ToBytes(), fromPlayer.ToBytes());
    }

    [Fact]
    public void Compress_InvalidArguments_ThrowClearExceptions()
    {
        var target = SomaAdapter.Skeleton;
        var rest = target.RestPose();

        Assert.Throws<ArgumentNullException>(() => AnimationCompressor.Compress((TransferClipResult)null!));
        Assert.Throws<ArgumentNullException>(() => AnimationCompressor.Compress((RuntimeClipPlayer)null!));
        Assert.Throws<ArgumentException>(() => AnimationCompressor.Compress(Array.Empty<Pose>(), target, 30f));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 30f, options: new CompressionOptions { QuaternionBits = 7 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 30f, options: new CompressionOptions { QuaternionBits = 17 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 30f, options: new CompressionOptions { RootPositionBits = 25 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 30f, options: new CompressionOptions { MaxAngularErrorDegrees = -0.1f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.Compress(new[] { rest }, target, 30f, options: new CompressionOptions { MaxRootPositionErrorMetres = -0.001f }));
        Assert.Throws<ArgumentOutOfRangeException>(() => AnimationCompressor.TheoreticalMaxQuaternionErrorDegrees(4));
    }

    private static SomaClip LoadWalkDemoClip()
    {
        var root = FindRepoRoot();
        var path = Path.Combine(root, "tools", "visual-clip-generator", "source-clip-demo.json");
        var source = SourceClip.Load(path);
        return source.ToSomaClip();
    }

    private static SomaClip LoadMotionBricksClip()
    {
        var root = FindRepoRoot();
        var path = Path.Combine(root, "fixtures", "producers", "motionbricks-pred-global-motions.npz");
        var archive = NpzArchive.ReadFile(path);
        Assert.True(archive.TryGet("pred_global_motions", out var motions));
        Assert.True(archive.TryGet("pred_num_tokens", out var tokens));
        var rowCount = motions.Shape[0];
        var numTokens = tokens.AsInt32()[0];
        var tensor = new SomaMotionBricksTensor(motions.AsFloat32(), rowCount, numTokens);
        return SomaMotionBricksDecoder.Decode(tensor).Clip!;
    }

    private static Skeleton LoadFixtureSkeleton(string relativePath)
    {
        var root = FindRepoRoot();
        return VrmAdapter.ReadFile(Path.Combine(root, relativePath)).Skeleton!;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "VrmSomaRetarget.sln")))
            {
                return dir;
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new DirectoryNotFoundException("Could not locate VrmSomaRetarget.sln from test directory.");
    }
}
