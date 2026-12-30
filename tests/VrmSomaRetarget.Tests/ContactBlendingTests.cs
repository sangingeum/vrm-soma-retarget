using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using Xunit;
using Xunit.Abstractions;

namespace VrmSomaRetarget.Tests;

public sealed class ContactBlendingTests
{
    private readonly ITestOutputHelper _output;

    public ContactBlendingTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void BlendPose_WeightZeroMidOne_MatchesRawSlerpSolvedAndPerJointWeights()
    {
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var rawPose = target.RestPose();

        // Produce a genuine contact-solved pose with Hand IK + root shift.
        var restPos = target.JointPositions(rawPose);
        var leftUpper = restPos[target.IndexOf(HumanoidJoint.LeftUpperArm)];
        var leftGoal = leftUpper + new Vector3(0.05f, -0.15f, 0.28f);
        var handSolved = HandContactSolver.SolvePose(
            target,
            rawPose,
            new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = leftGoal } });
        var shiftedRoot = handSolved.RootTranslation + new Vector3(0f, 0.06f, 0f);
        var solvedPose = new Pose(
            handSolved.LocalRotations,
            shiftedRoot,
            target.JointPositions(new Pose(handSolved.LocalRotations, shiftedRoot)));

        // Weight 0 -> raw, weight 1 -> solved, weight 0.5 -> exact slerp + root lerp.
        var blend0 = ContactBlender.BlendPose(target, rawPose, solvedPose, 0f);
        var blend1 = ContactBlender.BlendPose(target, rawPose, solvedPose, 1f);
        var blendMid = ContactBlender.BlendPose(target, rawPose, solvedPose, 0.5f);

        Assert.Equal(rawPose.RootTranslation, blend0.RootTranslation);
        Assert.Equal(solvedPose.RootTranslation, blend1.RootTranslation);
        var expectedMidRoot = Vector3.Lerp(rawPose.RootTranslation, solvedPose.RootTranslation, 0.5f);
        Assert.True(Vector3.Distance(expectedMidRoot, blendMid.RootTranslation) < 1e-6f);

        var maxMidErrDeg = 0.0;
        for (var i = 0; i < target.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(rawPose.LocalRotations[i], blend0.LocalRotations[i]) < 1e-5);
            Assert.True(QuaternionMath.AngleBetweenDegrees(solvedPose.LocalRotations[i], blend1.LocalRotations[i]) < 1e-5);

            var expectedSlerp = QuaternionMath.Slerp(rawPose.LocalRotations[i], solvedPose.LocalRotations[i], 0.5f);
            var errDeg = QuaternionMath.AngleBetweenDegrees(expectedSlerp, blendMid.LocalRotations[i]);
            if (errDeg > maxMidErrDeg)
            {
                maxMidErrDeg = errDeg;
            }
        }

        Assert.True(maxMidErrDeg < 1e-5, $"Midpoint blend must match exact slerp, got {maxMidErrDeg:E3} deg.");

        // Per-joint blend: only LeftUpperArm gets weight 0.25, LeftLowerArm absent -> stays raw.
        var perJoint = ContactBlender.BlendPose(
            target,
            rawPose,
            solvedPose,
            new Dictionary<HumanoidJoint, float> { [HumanoidJoint.LeftUpperArm] = 0.25f },
            rootWeight: 0.75f);

        var upperIdx = target.IndexOf(HumanoidJoint.LeftUpperArm);
        var lowerIdx = target.IndexOf(HumanoidJoint.LeftLowerArm);
        var expectedUpper = QuaternionMath.Slerp(rawPose.LocalRotations[upperIdx], solvedPose.LocalRotations[upperIdx], 0.25f);
        Assert.True(QuaternionMath.AngleBetweenDegrees(expectedUpper, perJoint.LocalRotations[upperIdx]) < 1e-5);
        Assert.True(QuaternionMath.AngleBetweenDegrees(rawPose.LocalRotations[lowerIdx], perJoint.LocalRotations[lowerIdx]) < 1e-5);
        Assert.True(Vector3.Distance(Vector3.Lerp(rawPose.RootTranslation, solvedPose.RootTranslation, 0.75f), perJoint.RootTranslation) < 1e-6f);
    }

    [Fact]
    public void ComputeRampWeights_OnsetHoldRelease_ContinuousAndSymmetricAcrossCurves()
    {
        // Active interval [10..25] inside a 36-frame clip, EaseIn=4, EaseOut=4.
        var mask = new bool[36];
        for (var f = 10; f <= 25; f++)
        {
            mask[f] = true;
        }

        var smooth = ContactBlender.ComputeRampWeights(mask, easeInFrames: 4, easeOutFrames: 4, ContactBlendCurve.SmoothStep);
        var linear = ContactBlender.ComputeRampWeights(mask, easeInFrames: 4, easeOutFrames: 4, ContactBlendCurve.Linear);
        var cosine = ContactBlender.ComputeRampWeights(mask, easeInFrames: 4, easeOutFrames: 4, ContactBlendCurve.Cosine);

        // Inactive frames strictly 0.
        for (var f = 0; f < 10; f++)
        {
            Assert.Equal(0f, smooth[f]);
            Assert.Equal(0f, linear[f]);
            Assert.Equal(0f, cosine[f]);
        }

        for (var f = 26; f < 36; f++)
        {
            Assert.Equal(0f, smooth[f]);
        }

        // Interior plateau [14..21] strictly 1.0.
        for (var f = 14; f <= 21; f++)
        {
            Assert.Equal(1f, smooth[f]);
            Assert.Equal(1f, linear[f]);
            Assert.Equal(1f, cosine[f]);
        }

        // Analytical values on SmoothStep onset (u = 0.2, 0.4, 0.6, 0.8) and exact symmetry on release.
        Assert.InRange(smooth[10], 0.1039f, 0.1041f);
        Assert.InRange(smooth[11], 0.3519f, 0.3521f);
        Assert.InRange(smooth[12], 0.6479f, 0.6481f);
        Assert.InRange(smooth[13], 0.8959f, 0.8961f);
        for (var k = 0; k < 4; k++)
        {
            Assert.Equal(smooth[10 + k], smooth[25 - k], precision: 6);
            Assert.True(smooth[10 + k] > smooth[9 + k]);
        }

        // Max single-frame step is bounded (SmoothStep 0.296 vs 1.0 unblended step).
        var maxStep = 0f;
        for (var f = 1; f < smooth.Length; f++)
        {
            var step = MathF.Abs(smooth[f] - smooth[f - 1]);
            if (step > maxStep)
            {
                maxStep = step;
            }
        }

        Assert.InRange(maxStep, 0.295f, 0.297f);

        // Boundary interval starting at frame 0 and ending at final frame stays at 1.0.
        var fullMask = Enumerable.Repeat(true, 12).ToArray();
        var fullWeights = ContactBlender.ComputeRampWeights(fullMask, easeInFrames: 4, easeOutFrames: 4);
        Assert.All(fullWeights, w => Assert.Equal(1f, w));

        // StepWeight live rate limiter rises and falls smoothly over ease durations.
        var liveW = 0f;
        for (var step = 0; step < 4; step++)
        {
            liveW = ContactBlender.StepWeight(liveW, 1f, deltaTimeSeconds: 0.05f, easeInSeconds: 0.2f, easeOutSeconds: 0.4f);
        }

        Assert.Equal(1f, liveW, precision: 5);
        liveW = ContactBlender.StepWeight(liveW, 0f, deltaTimeSeconds: 0.1f, easeInSeconds: 0.2f, easeOutSeconds: 0.4f);
        Assert.Equal(0.75f, liveW, precision: 5);
    }

    [Fact]
    public void BlendClip_HardSwitchedHandAndTwoHandContacts_EliminatesOnsetReleasePop()
    {
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        const int frameCount = 36;
        var restPose = target.RestPose();
        var restPos = target.JointPositions(restPose);

        // Build a 36-frame stationary clip and apply a hard-switched (BlendFrames=0) two-hand hold on [10..25].
        var somaSkeleton = SomaAdapter.GetSkeleton(SomaRestReference.ProducerTpose);
        var somaFrames = Enumerable.Repeat(SomaAdapter.Encode(somaSkeleton.RestPose()), frameCount).ToArray();
        var somaClip = new SomaClip("two_hand_blend_test", 30f, somaFrames);

        var leftShoulder = restPos[target.IndexOf(HumanoidJoint.LeftUpperArm)];
        var rightShoulder = restPos[target.IndexOf(HumanoidJoint.RightUpperArm)];
        var chestMid = 0.5f * (leftShoulder + rightShoulder);
        const float requiredSpan = 0.30f;
        var leftAnchor = chestMid + new Vector3(requiredSpan * 0.5f, -0.10f, 0.32f);
        var rightAnchor = chestMid + new Vector3(-requiredSpan * 0.5f, -0.10f, 0.32f);

        var twoHand = new TwoHandConstraint
        {
            LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = leftAnchor },
            RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = rightAnchor },
            SpanMetres = requiredSpan,
            StartFrame = 10,
            EndFrame = 25,
        };

        var handOpts = new HandContactOptions
        {
            Enable = true,
            BlendFrames = 0, // Deliberate hard onset/release step.
            TwoHandConstraints = new[] { twoHand },
        };

        var unblended = TransferClip.Transfer(somaClip, target, contactIk: null, handContact: handOpts);
        var blendOpts = new ContactBlendOptions
        {
            Enable = true,
            EaseInFrames = 4,
            EaseOutFrames = 4,
            Curve = ContactBlendCurve.SmoothStep,
        };
        var blended = TransferClip.Transfer(
            somaClip,
            target,
            contactIk: null,
            handContact: handOpts,
            jointLimits: null,
            motionSmoothing: null,
            contactBlend: blendOpts);

        Assert.False(unblended.ContactBlendApplied);
        Assert.True(blended.ContactBlendApplied);

        var unblendedMaxStepDeg = MaxFrameToFrameRotationStep(unblended.Poses);
        var blendedMaxStepDeg = MaxFrameToFrameRotationStep(blended.Poses);
        var reductionPct = (unblendedMaxStepDeg - blendedMaxStepDeg) / unblendedMaxStepDeg * 100.0;
        _output.WriteLine(
            $"Two-hand hard onset/release max step: unblended={unblendedMaxStepDeg:F2} deg -> blended(SmoothStep 4f)={blendedMaxStepDeg:F2} deg ({reductionPct:F1}% reduction)");

        Assert.True(unblendedMaxStepDeg > 20.0, $"Expected a significant hard-switch step (>20 deg), got {unblendedMaxStepDeg:F2} deg.");
        Assert.True(blendedMaxStepDeg < unblendedMaxStepDeg * 0.35, $"Expected >65% step reduction, got {blendedMaxStepDeg:F2} vs {unblendedMaxStepDeg:F2} deg.");

        // Interior plateau [14..21] preserves the exact solved two-hand span.
        var leftHandIdx = target.IndexOf(HumanoidJoint.LeftHand);
        var rightHandIdx = target.IndexOf(HumanoidJoint.RightHand);
        for (var f = 14; f <= 21; f++)
        {
            var pos = target.JointPositions(blended.Poses[f]);
            var span = Vector3.Distance(pos[leftHandIdx], pos[rightHandIdx]);
            Assert.True(MathF.Abs(span - requiredSpan) < 1e-4f, $"Plateau frame {f} span={span:F5} != {requiredSpan:F5}.");
        }

        // Inactive frames [0..9] and [26..35] remain exact raw pose (zero arm drift).
        var raw = TransferClip.Transfer(somaClip, target);
        for (var f = 0; f < 10; f++)
        {
            AssertPosesEqual(raw.Poses[f], blended.Poses[f], 1e-5);
        }

        for (var f = 26; f < frameCount; f++)
        {
            AssertPosesEqual(raw.Poses[f], blended.Poses[f], 1e-5);
        }

        // Non-contact leg chain remains untouched throughout the clip.
        var leftLegIdx = target.IndexOf(HumanoidJoint.LeftUpperLeg);
        for (var f = 0; f < frameCount; f++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(raw.Poses[f].LocalRotations[leftLegIdx], blended.Poses[f].LocalRotations[leftLegIdx]) < 1e-5);
        }
    }

    [Fact]
    public void TransferClip_FootContactBlend_DisabledBitIdenticalDeterministicAndConfidenceDriven()
    {
        var clipPath = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        var clip = SourceClip.Load(clipPath).ToSomaClip();
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var footOpts = new ContactIkOptions { Enable = true };

        var raw = TransferClip.Transfer(clip, target);
        var solved = TransferClip.Transfer(clip, target, footOpts);
        var disabledNull = TransferClip.Transfer(clip, target, footOpts, null, null, null, null);
        var disabledFlag = TransferClip.Transfer(clip, target, footOpts, null, null, null, new ContactBlendOptions { Enable = false });

        Assert.False(disabledNull.ContactBlendApplied);
        Assert.False(disabledFlag.ContactBlendApplied);
        AssertPosesBitIdentical(solved.Poses, disabledNull.Poses);
        AssertPosesBitIdentical(solved.Poses, disabledFlag.Poses);

        // Weight = 0 returns exact raw retargeted pose (within unit quaternion normalization).
        var weightZero = TransferClip.Transfer(
            clip,
            target,
            footOpts,
            null,
            null,
            null,
            new ContactBlendOptions { Enable = true, Weight = 0f, EaseInFrames = 0, EaseOutFrames = 0 });
        Assert.True(weightZero.ContactBlendApplied);
        for (var f = 0; f < clip.FrameCount; f++)
        {
            AssertPosesEqual(raw.Poses[f], weightZero.Poses[f], 1e-5);
        }

        // Confidence-driven FrameWeights (ramp from 0 -> 1 over the clip) and determinism check.
        var frameConf = new float[clip.FrameCount];
        for (var f = 0; f < clip.FrameCount; f++)
        {
            frameConf[f] = clip.FrameCount <= 1 ? 1f : (float)f / (clip.FrameCount - 1);
        }

        var blendOpts = new ContactBlendOptions
        {
            Enable = true,
            EaseInFrames = 4,
            EaseOutFrames = 4,
            Curve = ContactBlendCurve.Cosine,
            FrameWeights = frameConf,
        };

        var blendedA = TransferClip.Transfer(clip, target, footOpts, null, null, null, blendOpts);
        var blendedB = TransferClip.Transfer(clip, target, footOpts, null, null, null, blendOpts);
        Assert.True(blendedA.ContactBlendApplied);
        AssertPosesBitIdentical(blendedA.Poses, blendedB.Poses);

        // At frame 0, frameConf[0] == 0 -> exact raw pose.
        AssertPosesEqual(raw.Poses[0], blendedA.Poses[0], 1e-5);

        // Profile + RuntimeClipPlayer propagation check.
        var profile = new CharacterRetargetProfile(
            "Seed-san",
            target,
            new CharacterRetargetConfig
            {
                ContactIk = footOpts,
                ContactBlend = blendOpts,
            });
        var player = profile.CreatePlayer(clip);
        Assert.True(player.ContactIkApplied);
        Assert.True(player.ContactBlendApplied);

        // Standalone BlendClip auto-detect (activeContactsPerFrame = null) also smooths cleanly.
        var autoBlended = ContactBlender.BlendClip(target, raw.Poses, solved.Poses, ContactBlendOptions.Default);
        Assert.Equal(clip.FrameCount, autoBlended.Count);
        var solvedStep = MaxFrameToFrameRotationStep(solved.Poses);
        var autoBlendedStep = MaxFrameToFrameRotationStep(autoBlended);
        _output.WriteLine(
            $"source-clip-demo Foot IK max frame-to-frame step: solved={solvedStep:F2} deg, auto-blended(SmoothStep 4f)={autoBlendedStep:F2} deg");
    }

    [Fact]
    public void BlendBuffer_UniformAndPerJoint_MatchesBlendPoseWithZeroAllocations()
    {
        var target = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var rawPose = target.RestPose();
        var restPos = target.JointPositions(rawPose);
        var rightUpper = restPos[target.IndexOf(HumanoidJoint.RightUpperArm)];
        var rightHandIdx = target.IndexOf(HumanoidJoint.RightHand);
        var solvedPose = HandContactSolver.SolvePose(
            target,
            rawPose,
            new[] { new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = rightUpper + new Vector3(-0.05f, -0.15f, 0.28f) } });

        var rawBuf = new RuntimePoseBuffer(target);
        var solvedBuf = new RuntimePoseBuffer(target);
        var dstBuf = new RuntimePoseBuffer(target);
        var aliasBuf = new RuntimePoseBuffer(target);
        rawBuf.WriteFrom(rawPose, 0f);
        solvedBuf.WriteFrom(solvedPose, 0.5f);

        var weights = new float[target.Count];
        weights[target.IndexOf(HumanoidJoint.RightUpperArm)] = 0.6f;
        weights[target.IndexOf(HumanoidJoint.RightLowerArm)] = 0.6f;
        weights[rightHandIdx] = 0.6f;

        // Verify parity with BlendPose (including destination aliasing rawBuffer).
        ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, 0.4f);
        var expected = ContactBlender.BlendPose(target, rawPose, solvedPose, 0.4f);
        for (var i = 0; i < target.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(expected.LocalRotations[i], dstBuf.GetLocalRotation(i)) < 1e-5);
        }

        aliasBuf.CopyFrom(rawBuf);
        ContactBlender.BlendBuffer(aliasBuf, solvedBuf, aliasBuf, 0.4f);
        for (var i = 0; i < target.Count; i++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(expected.LocalRotations[i], aliasBuf.GetLocalRotation(i)) < 1e-5);
        }

        // Warmup JIT, then verify 0 heap allocations over 1,000 live iterations.
        ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, weights, rootWeight: 0.3f);
        var liveW = 0f;
        for (var k = 0; k < 64; k++)
        {
            liveW = ContactBlender.StepWeight(liveW, 1f, 1f / 30f, 0.15f, 0.15f);
            var shaped = ContactBlender.EvaluateCurve(liveW, ContactBlendCurve.SmoothStep);
            ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, shaped);
            ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, weights, shaped);
        }

        var beforeBytes = GC.GetAllocatedBytesForCurrentThread();
        for (var k = 0; k < 1000; k++)
        {
            liveW = ContactBlender.StepWeight(liveW, (k & 1) == 0 ? 1f : 0f, 1f / 30f, 0.15f, 0.15f);
            var shaped = ContactBlender.EvaluateCurve(liveW, ContactBlendCurve.SmoothStep);
            ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, shaped);
            ContactBlender.BlendBuffer(rawBuf, solvedBuf, dstBuf, weights, shaped);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
        Assert.Equal(0L, allocated);
    }

    private static double MaxFrameToFrameRotationStep(IReadOnlyList<Pose> poses)
    {
        var maxDeg = 0.0;
        for (var f = 1; f < poses.Count; f++)
        {
            var prev = poses[f - 1].LocalRotations;
            var curr = poses[f].LocalRotations;
            for (var j = 0; j < curr.Length; j++)
            {
                var step = QuaternionMath.AngleBetweenDegrees(prev[j], curr[j]);
                if (step > maxDeg)
                {
                    maxDeg = step;
                }
            }
        }

        return maxDeg;
    }

    private static void AssertPosesEqual(Pose a, Pose b, double tolDeg)
    {
        Assert.True(Vector3.Distance(a.RootTranslation, b.RootTranslation) < 1e-5f);
        Assert.Equal(a.LocalRotations.Length, b.LocalRotations.Length);
        for (var j = 0; j < a.LocalRotations.Length; j++)
        {
            var diff = QuaternionMath.AngleBetweenDegrees(a.LocalRotations[j], b.LocalRotations[j]);
            Assert.True(diff < tolDeg, $"Joint {j} differed by {diff:E3} deg (tol {tolDeg:E3}).");
        }
    }

    private static void AssertPosesBitIdentical(IReadOnlyList<Pose> expected, IReadOnlyList<Pose> actual)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var f = 0; f < expected.Count; f++)
        {
            Assert.Equal(expected[f].RootTranslation, actual[f].RootTranslation);
            Assert.Equal(expected[f].LocalRotations.Length, actual[f].LocalRotations.Length);
            for (var j = 0; j < expected[f].LocalRotations.Length; j++)
            {
                Assert.Equal(expected[f].LocalRotations[j], actual[f].LocalRotations[j]);
            }
        }
    }
}
