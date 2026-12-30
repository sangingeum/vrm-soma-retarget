using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class MotionSmoothingTests
{
    private readonly ITestOutputHelper _output;

    public MotionSmoothingTests(ITestOutputHelper output) => _output = output;

    private static Skeleton LoadFixtureSkeleton()
        => TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);

    private static double MaxFrameToFrameRotationDegrees(IReadOnlyList<Pose> poses)
    {
        double maxDeg = 0.0;
        for (var f = 1; f < poses.Count; f++)
        {
            var prev = poses[f - 1].LocalRotations;
            var curr = poses[f].LocalRotations;
            for (var j = 0; j < curr.Length; j++)
            {
                var d = QuaternionMath.AngleBetweenDegrees(prev[j], curr[j]);
                if (d > maxDeg)
                {
                    maxDeg = d;
                }
            }
        }

        return maxDeg;
    }

    [Fact]
    public void SmoothClip_InjectedOneFrameSpike_ReducedSymmetricallyWithZeroPhaseLag()
    {
        var skeleton = LoadFixtureSkeleton();
        var rest = skeleton.RestPose();
        var armIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);

        const int frameCount = 21;
        const int spikeFrame = 10;
        const float fps = 30f;

        var poses = new Pose[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var local = rest.LocalRotations.ToArray();
            var root = rest.RootTranslation;
            if (f == spikeFrame)
            {
                local[armIdx] = QuaternionMath.Multiply(
                    QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 60f),
                    local[armIdx]);
                root += new Vector3(0f, 0.15f, 0f);
            }

            poses[f] = new Pose(local, root, skeleton.JointPositions(new Pose(local, root)));
        }

        var smoothed6Hz = MotionSmoother.SmoothClip(skeleton, poses, fps, MotionSmoothingOptions.Default);
        var smoothed4Hz = MotionSmoother.SmoothClip(skeleton, poses, fps, new MotionSmoothingOptions { RotationCutoffHz = 4f, RootCutoffHz = 4f });

        var spike6HzDeg = QuaternionMath.AngleBetweenDegrees(rest.LocalRotations[armIdx], smoothed6Hz[spikeFrame].LocalRotations[armIdx]);
        var spike4HzDeg = QuaternionMath.AngleBetweenDegrees(rest.LocalRotations[armIdx], smoothed4Hz[spikeFrame].LocalRotations[armIdx]);
        var root6Hz = Vector3.Distance(rest.RootTranslation, smoothed6Hz[spikeFrame].RootTranslation);

        _output.WriteLine($"Injected 60.0 deg spike -> 6Hz: {spike6HzDeg:F2} deg ({(1.0 - spike6HzDeg / 60.0) * 100.0:F1}% reduction), 4Hz: {spike4HzDeg:F2} deg ({(1.0 - spike4HzDeg / 60.0) * 100.0:F1}% reduction)");
        _output.WriteLine($"Injected 0.150 m root spike -> 6Hz: {root6Hz:F4} m ({(1.0 - root6Hz / 0.15) * 100.0:F1}% reduction)");

        // Analytic zero-phase impulse gain at 6 Hz / 30 fps is ~0.5569 -> ~33.4 deg (~44.3% reduction).
        Assert.InRange(spike6HzDeg, 30.0, 36.0);
        // Analytic zero-phase impulse gain at 4 Hz / 30 fps is ~0.3960 -> ~23.8 deg (~60.4% reduction).
        Assert.InRange(spike4HzDeg, 21.0, 27.0);
        Assert.InRange(root6Hz, 0.075f, 0.092f);

        // Zero-phase symmetry around the spike frame.
        var prevDeg = QuaternionMath.AngleBetweenDegrees(rest.LocalRotations[armIdx], smoothed6Hz[spikeFrame - 1].LocalRotations[armIdx]);
        var nextDeg = QuaternionMath.AngleBetweenDegrees(rest.LocalRotations[armIdx], smoothed6Hz[spikeFrame + 1].LocalRotations[armIdx]);
        Assert.True(Math.Abs(prevDeg - nextDeg) < 0.05, $"Expected symmetric zero-phase tails, got {prevDeg:F4} vs {nextDeg:F4}");
    }

    [Fact]
    public void SmoothClip_SmoothLowFrequencyMotion_RemainsCloseToOriginal()
    {
        var skeleton = LoadFixtureSkeleton();
        var rest = skeleton.RestPose();
        var armIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);

        const int frameCount = 61;
        const float fps = 30f;
        var poses = new Pose[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var t = f / fps;
            var angle = 35f * MathF.Sin(2f * MathF.PI * 0.5f * t); // smooth 0.5 Hz wave
            var local = rest.LocalRotations.ToArray();
            local[armIdx] = QuaternionMath.Multiply(
                QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, angle),
                local[armIdx]);
            poses[f] = new Pose(local, rest.RootTranslation);
        }

        var smoothed = MotionSmoother.SmoothClip(skeleton, poses, fps, MotionSmoothingOptions.Default);

        double maxErrDeg = 0.0;
        double sumSq = 0.0;
        for (var f = 3; f < frameCount - 3; f++)
        {
            var err = QuaternionMath.AngleBetweenDegrees(poses[f].LocalRotations[armIdx], smoothed[f].LocalRotations[armIdx]);
            if (err > maxErrDeg) maxErrDeg = err;
            sumSq += err * err;
        }

        var rmsDeg = Math.Sqrt(sumSq / (frameCount - 6));
        _output.WriteLine($"Smooth 0.5 Hz (+/-35 deg) wave at 6 Hz cutoff -> maxErr={maxErrDeg:F3} deg, rms={rmsDeg:F3} deg");

        Assert.True(maxErrDeg < 1.5, $"Smooth signal distorted too much: maxErr={maxErrDeg:F3} deg");
        Assert.True(rmsDeg < 1.0, $"Smooth signal RMS too high: rms={rmsDeg:F3} deg");
    }

    [Fact]
    public void SmoothClip_ContactProtection_PreservesPlantedFeetAndSolvedHandContactsExactly()
    {
        var skeleton = LoadFixtureSkeleton();
        var rest = skeleton.RestPose();
        var leftFootIdx = skeleton.IndexOf(HumanoidJoint.LeftFoot);
        var leftKneeIdx = skeleton.IndexOf(HumanoidJoint.LeftLowerLeg);
        var rightArmIdx = skeleton.IndexOf(HumanoidJoint.RightUpperArm);

        // 1. Foot contact protection: frame 10 has a spike on both LeftLowerLeg (planted) and RightUpperArm (free).
        const int frameCount = 21;
        var poses = new Pose[frameCount];
        var protectedPerFrame = new IReadOnlyCollection<HumanoidJoint>?[frameCount];
        for (var f = 0; f < frameCount; f++)
        {
            var local = rest.LocalRotations.ToArray();
            if (f == 10)
            {
                local[leftKneeIdx] = QuaternionMath.Multiply(QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 40f), local[leftKneeIdx]);
                local[rightArmIdx] = QuaternionMath.Multiply(QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 60f), local[rightArmIdx]);
            }

            poses[f] = new Pose(local, rest.RootTranslation, skeleton.JointPositions(new Pose(local, rest.RootTranslation)));
            if (f >= 8 && f <= 12)
            {
                protectedPerFrame[f] = new[] { HumanoidJoint.LeftFoot };
            }
        }

        var smoothed = MotionSmoother.SmoothClip(skeleton, poses, 30f, MotionSmoothingOptions.Default, protectedPerFrame);

        // Protected planted foot world position on frames 8..12 must be bit-exact (0 smear).
        for (var f = 8; f <= 12; f++)
        {
            var beforePos = skeleton.JointPositions(poses[f])[leftFootIdx];
            var afterPos = skeleton.JointPositions(smoothed[f])[leftFootIdx];
            Assert.True(Vector3.Distance(beforePos, afterPos) < 1e-6f, $"Frame {f}: planted LeftFoot smeared by {Vector3.Distance(beforePos, afterPos):E3} m");
        }

        // Meanwhile, free RightUpperArm spike WAS smoothed (> 40% reduction).
        var rightArmAfter = QuaternionMath.AngleBetweenDegrees(rest.LocalRotations[rightArmIdx], smoothed[10].LocalRotations[rightArmIdx]);
        Assert.InRange(rightArmAfter, 30.0, 36.0);

        // 2. Hand contact protection through TransferClip: solved LeftHand contact stays locked to target!
        var walkPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var walkClip = SourceClip.Load(walkPath).ToSomaClip();
        var leftUpper = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftUpperArm));
        var handTargetPos = leftUpper + new Vector3(0.05f, -0.15f, 0.28f);
        var handOpts = new HandContactOptions
        {
            Targets = new[]
            {
                new HandContactTarget
                {
                    Hand = HumanoidJoint.LeftHand,
                    Position = handTargetPos,
                    StartFrame = 5,
                    EndFrame = 15,
                },
            },
        };

        var transferred = TransferClip.Transfer(walkClip, skeleton, null, handOpts, null, MotionSmoothingOptions.Default);
        Assert.True(transferred.MotionSmoothingApplied);
        Assert.True(transferred.HandContactIkApplied);

        var leftHandIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        for (var f = 5; f <= 15; f++)
        {
            var pos = skeleton.JointPositions(transferred.Poses[f])[leftHandIdx];
            var err = Vector3.Distance(pos, handTargetPos);
            Assert.True(err < 2e-4f, $"Frame {f}: protected LeftHand drifted {err:E3} m from target");
        }
    }

    [Fact]
    public void TransferClip_RealClipPosePuppet_ReducesFrameToFrameRotationMaxima_AndDisabledIsBitIdentical()
    {
        var skeleton = LoadFixtureSkeleton();
        var puppetPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "pose_puppet.json");
        var clip = SourceClip.Load(puppetPath).ToSomaClip();

        var baseline = TransferClip.Transfer(clip, skeleton);
        var disabled = TransferClip.Transfer(clip, skeleton, null, null, null, new MotionSmoothingOptions { Enable = false });
        var smoothed6Hz = TransferClip.Transfer(clip, skeleton, null, null, null, MotionSmoothingOptions.Default);
        var smoothed4Hz = TransferClip.Transfer(clip, skeleton, null, null, null, new MotionSmoothingOptions { RotationCutoffHz = 4f, RootCutoffHz = 4f });
        var smoothed6HzRepeat = TransferClip.Transfer(clip, skeleton, null, null, null, MotionSmoothingOptions.Default);

        Assert.False(baseline.MotionSmoothingApplied);
        Assert.False(disabled.MotionSmoothingApplied);
        Assert.True(smoothed6Hz.MotionSmoothingApplied);

        // Disabled path is bit-identical to baseline.
        for (var f = 0; f < baseline.FrameCount; f++)
        {
            Assert.Equal(baseline.Poses[f].RootTranslation, disabled.Poses[f].RootTranslation);
            Assert.Equal(baseline.Poses[f].LocalRotations, disabled.Poses[f].LocalRotations);
        }

        // Determinism.
        for (var f = 0; f < smoothed6Hz.FrameCount; f++)
        {
            Assert.Equal(smoothed6Hz.Poses[f].RootTranslation, smoothed6HzRepeat.Poses[f].RootTranslation);
            Assert.Equal(smoothed6Hz.Poses[f].LocalRotations, smoothed6HzRepeat.Poses[f].LocalRotations);
        }

        // Measure frame-to-frame rotation maxima on real pose_puppet clip.
        var rawMaxStep = MaxFrameToFrameRotationDegrees(baseline.Poses);
        var smooth6MaxStep = MaxFrameToFrameRotationDegrees(smoothed6Hz.Poses);
        var smooth4MaxStep = MaxFrameToFrameRotationDegrees(smoothed4Hz.Poses);

        _output.WriteLine($"pose_puppet max frame-to-frame rotation step: raw={rawMaxStep:F2} deg -> 6Hz={smooth6MaxStep:F2} deg -> 4Hz={smooth4MaxStep:F2} deg");
        Assert.True(smooth6MaxStep < rawMaxStep, $"Expected 6Hz smoothing to reduce max step ({smooth6MaxStep:F2} vs {rawMaxStep:F2})");
        Assert.True(smooth4MaxStep < smooth6MaxStep, $"Expected 4Hz smoothing to reduce max step further ({smooth4MaxStep:F2} vs {smooth6MaxStep:F2})");
    }

    [Fact]
    public void StepBuffer_LiveStreamingPath_ConvergesWithZeroAllocations()
    {
        var skeleton = LoadFixtureSkeleton();
        var state = new RuntimePoseBuffer(skeleton);
        var target = new RuntimePoseBuffer(skeleton);
        var armIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);

        var posedLocal = skeleton.RestPose().LocalRotations.ToArray();
        posedLocal[armIdx] = QuaternionMath.Multiply(
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 60f),
            posedLocal[armIdx]);
        target.WriteFrom(new Pose(posedLocal, skeleton.RestPosition(skeleton.RootIndex) + new Vector3(0.2f, 0f, 0f)), 1f);

        // Warm up JIT.
        MotionSmoother.StepBuffer(state, target, 1f / 60f, MotionSmoothingOptions.Default);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
        {
            MotionSmoother.StepBuffer(state, target, 1f / 60f, MotionSmoothingOptions.Default);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);

        // After 1 second of 6 Hz smoothing (~54 half-lives), state has converged cleanly onto target.
        var residualDeg = QuaternionMath.AngleBetweenDegrees(state.GetLocalRotation(armIdx), target.GetLocalRotation(armIdx));
        var residualRoot = Vector3.Distance(state.RootTranslation, target.RootTranslation);
        Assert.True(residualDeg < 1e-3, $"Expected convergence, got {residualDeg:E3} deg");
        Assert.True(residualRoot < 1e-4f, $"Expected root convergence, got {residualRoot:E3} m");
    }
}
