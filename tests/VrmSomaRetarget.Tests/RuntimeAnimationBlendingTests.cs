using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Verifies animation sampling (loop wrap, clamped ends, playback speed, normalized time, VRMA
/// playback), pose blending (<see cref="RuntimePoseBuffer.Blend(RuntimePoseBuffer, RuntimePoseBuffer, float)"/>),
/// and timed crossfade transitions (<see cref="RuntimeClipCrossfader"/>) including zero per-frame
/// heap allocations.
/// </summary>
public class RuntimeAnimationBlendingTests
{
    private static SomaClip MakeArmClip(string name, float leftArmZDeg, float rightArmZDeg, Vector3 rootOffset, int frames = 31, float fps = 30f)
    {
        var soma = SomaAdapter.Skeleton;
        var restRoot = soma.RestPosition(soma.RootIndex);
        var poses = new SomaPose[frames];
        for (var f = 0; f < frames; f++)
        {
            var alpha = frames <= 1 ? 1f : f / (float)(frames - 1);
            var rots = new Dictionary<HumanoidJoint, Quaternion>
            {
                [HumanoidJoint.LeftUpperArm] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, leftArmZDeg * alpha),
                [HumanoidJoint.RightUpperArm] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, rightArmZDeg * alpha),
                [HumanoidJoint.Hips] = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 15f * alpha),
            };
            var canonical = soma.PoseFromNormalizedRotations(rots, restRoot + rootOffset * alpha);
            poses[f] = SomaAdapter.Encode(canonical);
        }

        return new SomaClip(name, fps, poses);
    }

    [Fact]
    public void Sampling_LoopWrap_ClampedEnds_PlaybackSpeed_AndNormalizedTime()
    {
        var target = TestRigs.DefaultSkeleton;
        var clip = MakeArmClip("speed-test", -60f, 30f, new Vector3(0.2f, 0f, 0.4f));
        var player = RuntimeClipPlayer.FromSomaClip(clip, target);

        var bufRef = new RuntimePoseBuffer(target);
        var bufTest = new RuntimePoseBuffer(target);

        // 2x playback speed at t = 0.25s equals 1x playback at t = 0.50s.
        player.Sample(0.50f, bufRef, loop: false, playbackSpeed: 1f);
        player.Sample(0.25f, bufTest, loop: false, playbackSpeed: 2f);
        AssertPosesEqual(bufRef, bufTest, "2x speed at 0.25s == 1x at 0.50s");

        // Normalized time 0.5 equals t = DurationSeconds * 0.5.
        player.SampleNormalized(0.5f, bufTest, loop: false);
        AssertPosesEqual(bufRef, bufTest, "normalized 0.5 == 0.50s");

        // Negative playback speed with loop wraps backward cleanly (t=0.25 at speed=-1 -> duration - 0.25 = 0.75s).
        player.Sample(0.75f, bufRef, loop: true, playbackSpeed: 1f);
        player.Sample(0.25f, bufTest, loop: true, playbackSpeed: -1f);
        AssertPosesEqual(bufRef, bufTest, "reverse loop wrap");

        // Loop wrap at t = 2.35s on 1.0s clip matches t = 0.35s.
        player.Sample(0.35f, bufRef, loop: true);
        player.Sample(2.35f, bufTest, loop: true);
        AssertPosesEqual(bufRef, bufTest, "multi-cycle loop wrap");

        // Clamped ends: beyond duration equals end, negative equals start.
        player.Sample(player.DurationSeconds, bufRef, loop: false);
        player.Sample(player.DurationSeconds + 3.0f, bufTest, loop: false);
        AssertPosesEqual(bufRef, bufTest, "clamped upper end");

        player.Sample(0f, bufRef, loop: false);
        player.Sample(-2.0f, bufTest, loop: false);
        AssertPosesEqual(bufRef, bufTest, "clamped lower end");
    }

    [Fact]
    public void Sampling_VrmaClip_PlaysDirectlyThroughRuntimeClipPlayer()
    {
        var target = TestRigs.SeedSanSkeleton;
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(walkPath).ToSomaClip();
        var transfer = TransferClip.Transfer(clip, target);
        var vrmaBytes = VrmaExporter.Export(target, transfer);
        var vrma = VrmaReader.Read(vrmaBytes);
        Assert.True(vrma.IsValid);

        var vrmaPlayer = RuntimeClipPlayer.FromVrmaClip(vrma);
        Assert.Null(vrmaPlayer.TransferResult);
        Assert.Equal(vrma.Samples.Count, vrmaPlayer.FrameCount);

        var vrmaSkel = vrma.Skeleton!;
        var buffer = new RuntimePoseBuffer(vrmaSkel);
        const int frame = 20;
        var time = vrma.SampleTimes[frame];
        vrmaPlayer.Sample(time, buffer, loop: false);

        var expectedPose = vrma.Samples[frame];
        AssertMath.VectorNear(expectedPose.RootTranslation, buffer.RootTranslation, 1e-5f, "vrma root");
        for (var i = 0; i < vrmaSkel.Count; i++)
        {
            AssertMath.AngleNear(expectedPose.LocalRotations[i], buffer.GetLocalRotation(i), 1e-3, $"vrma joint {i}");
        }
    }

    [Fact]
    public void Blend_WeightZeroOneAndMid_MatchesSlerpAndRootLerp_AndSupportsAliasing()
    {
        var target = TestRigs.DefaultSkeleton;
        var clipA = MakeArmClip("clipA", -70f, 0f, new Vector3(0.0f, 0.0f, 0.2f));
        var clipB = MakeArmClip("clipB", 0f, 70f, new Vector3(0.4f, -0.05f, 0.6f));
        var playerA = RuntimeClipPlayer.FromSomaClip(clipA, target);
        var playerB = RuntimeClipPlayer.FromSomaClip(clipB, target);

        var bufA = new RuntimePoseBuffer(target);
        var bufB = new RuntimePoseBuffer(target);
        var bufOut = new RuntimePoseBuffer(target);

        playerA.Sample(0.8f, bufA);
        playerB.Sample(0.8f, bufB);

        // Weight 0 == A.
        bufOut.Blend(bufA, bufB, 0f);
        AssertPosesEqual(bufA, bufOut, "blend weight 0 == A");

        // Weight 1 == B.
        bufOut.Blend(bufA, bufB, 1f);
        AssertPosesEqual(bufB, bufOut, "blend weight 1 == B");

        // Weight 0.5 == slerp(A, B, 0.5) on every joint + lerp(rootA, rootB, 0.5).
        bufOut.Blend(bufA, bufB, 0.5f);
        var expectedRoot = Vector3.Lerp(bufA.RootTranslation, bufB.RootTranslation, 0.5f);
        AssertMath.VectorNear(expectedRoot, bufOut.RootTranslation, 1e-5f, "blend 0.5 root");
        for (var i = 0; i < target.Count; i++)
        {
            var expectedRot = QuaternionMath.Slerp(bufA.GetLocalRotation(i), bufB.GetLocalRotation(i), 0.5f);
            AssertMath.AngleNear(expectedRot, bufOut.GetLocalRotation(i), 1e-4, $"blend 0.5 joint {target.SemanticOf(i)}");
        }

        // In-place aliasing (destination == poseA) produces identical result.
        var aliased = new RuntimePoseBuffer(target);
        aliased.CopyFrom(bufA);
        aliased.Blend(aliased, bufB, 0.5f);
        AssertPosesEqual(bufOut, aliased, "in-place aliased blend");
    }

    [Fact]
    public void Crossfade_StartMatchesA_MidMatchesWeightedBlend_EndCompletesAtB()
    {
        var target = TestRigs.FumiriyaSkeleton; // VRM 0.x
        var clipA = MakeArmClip("idle-left", -60f, 0f, new Vector3(0.0f, 0f, 0.1f));
        var clipB = MakeArmClip("wave-right", 0f, 65f, new Vector3(0.3f, -0.04f, 0.5f));
        var playerA = RuntimeClipPlayer.FromSomaClip(clipA, target);
        var playerB = RuntimeClipPlayer.FromSomaClip(clipB, target);

        var crossfader = new RuntimeClipCrossfader(target);
        var dest = new RuntimePoseBuffer(target);
        var expectedA = new RuntimePoseBuffer(target);
        var expectedB = new RuntimePoseBuffer(target);
        var expectedBlend = new RuntimePoseBuffer(target);

        crossfader.Play(playerA, loop: true, playbackSpeed: 1f, startTime: 0.4f);
        Assert.False(crossfader.IsCrossfading);

        // Begin a 0.40s crossfade to clip B starting at B's t = 0.20s.
        crossfader.CrossfadeTo(playerB, durationSeconds: 0.4f, loop: true, playbackSpeed: 1f, nextStartTime: 0.2f);
        Assert.True(crossfader.IsCrossfading);
        AssertMath.ValueNear(0.0, crossfader.BlendWeight, 1e-6, "start weight 0");

        // At crossfade start (elapsed = 0): output == A at t = 0.40s.
        crossfader.Sample(dest);
        playerA.Sample(0.4f, expectedA, loop: true);
        AssertPosesEqual(expectedA, dest, "crossfade start == A");

        // Advance halfway (dt = 0.20s -> elapsed = 0.20s, weight = 0.50; A at 0.60s, B at 0.40s).
        crossfader.Advance(0.2f, dest);
        Assert.True(crossfader.IsCrossfading);
        AssertMath.ValueNear(0.5, crossfader.BlendWeight, 1e-6, "mid weight 0.5");
        playerA.Sample(0.6f, expectedA, loop: true);
        playerB.Sample(0.4f, expectedB, loop: true);
        expectedBlend.Blend(expectedA, expectedB, 0.5f);
        AssertPosesEqual(expectedBlend, dest, "crossfade mid == Blend(A, B, 0.5)");

        // Advance to completion (dt = 0.20s -> elapsed = 0.40s == duration; finishes cleanly at B at t = 0.60s).
        crossfader.Advance(0.2f, dest);
        Assert.False(crossfader.IsCrossfading);
        Assert.Same(playerB, crossfader.CurrentClip);
        Assert.Null(crossfader.NextClip);
        AssertMath.ValueNear(0.0, crossfader.BlendWeight, 1e-6, "completed weight reset");
        playerB.Sample(0.6f, expectedB, loop: true);
        AssertPosesEqual(expectedB, dest, "crossfade end == B");
    }

    [Fact]
    public void Crossfade_AdvanceAndBlend_AllocatesZeroBytesPerFrame()
    {
        var target = TestRigs.DefaultSkeleton;
        var clipA = MakeArmClip("alloc-A", -50f, 10f, new Vector3(0.1f, 0f, 0.3f));
        var clipB = MakeArmClip("alloc-B", 10f, 55f, new Vector3(-0.1f, 0f, 0.5f));
        var playerA = RuntimeClipPlayer.FromSomaClip(clipA, target);
        var playerB = RuntimeClipPlayer.FromSomaClip(clipB, target);

        var crossfader = new RuntimeClipCrossfader(target);
        var dest = new RuntimePoseBuffer(target);

        // Warm up Tier-0/Tier-1 JIT.
        crossfader.Play(playerA, loop: true);
        crossfader.CrossfadeTo(playerB, durationSeconds: 2.0f, loop: true);
        for (var w = 0; w < 64; w++)
        {
            crossfader.Advance(0.001f, dest);
        }

        crossfader.Play(playerA, loop: true);
        crossfader.CrossfadeTo(playerB, durationSeconds: 2.0f, loop: true);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var step = 0; step < 200; step++)
        {
            crossfader.Advance(0.008f, dest);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0L, allocated);
    }

    private static void AssertPosesEqual(RuntimePoseBuffer expected, RuntimePoseBuffer actual, string context)
    {
        Assert.Equal(expected.JointCount, actual.JointCount);
        AssertMath.VectorNear(expected.RootTranslation, actual.RootTranslation, 1e-5f, context + " root");
        for (var i = 0; i < expected.JointCount; i++)
        {
            AssertMath.AngleNear(expected.GetLocalRotation(i), actual.GetLocalRotation(i), 1e-3, $"{context} local[{i}]");
            AssertMath.AngleNear(expected.GetWorldDelta(i), actual.GetWorldDelta(i), 1e-3, $"{context} delta[{i}]");
            AssertMath.VectorNear(expected.GetWorldPosition(i), actual.GetWorldPosition(i), 1e-5f, $"{context} pos[{i}]");
        }
    }
}
