using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Tests;

public sealed class TwoHandCoordinationTests
{
    public static IEnumerable<object[]> AllFixtures()
        => TestRigs.AllFixtureFiles.Select(f => new object[] { f });

    private static SomaClip LoadWalkClip()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "demo-clips", "source-clip-demo.json");
        return SourceClip.Load(path).ToSomaClip();
    }

    private static float ArmLength(Skeleton skeleton, HumanoidJoint hand)
    {
        var upper = skeleton.IndexOf(hand == HumanoidJoint.LeftHand ? HumanoidJoint.LeftUpperArm : HumanoidJoint.RightUpperArm);
        var lower = skeleton.IndexOf(hand == HumanoidJoint.LeftHand ? HumanoidJoint.LeftLowerArm : HumanoidJoint.RightLowerArm);
        var wrist = skeleton.IndexOf(hand);
        return Vector3.Distance(skeleton.RestPosition(upper), skeleton.RestPosition(lower))
            + Vector3.Distance(skeleton.RestPosition(lower), skeleton.RestPosition(wrist));
    }

    [Theory]
    [MemberData(nameof(AllFixtures))]
    public void SolveTwoHandPose_ConflictingTargets_HoldsSpanAndMidpoint_AllSevenFixtures(string fixtureFile)
    {
        var skeleton = TestRigs.SkeletonFor(fixtureFile);
        var pose = skeleton.RestPose();
        var restPos = skeleton.JointPositions(pose);

        var leftUpper = restPos[skeleton.IndexOf(HumanoidJoint.LeftUpperArm)];
        var rightUpper = restPos[skeleton.IndexOf(HumanoidJoint.RightUpperArm)];
        var midShoulder = 0.5f * (leftUpper + rightUpper);
        var armLen = MathF.Min(ArmLength(skeleton, HumanoidJoint.LeftHand), ArmLength(skeleton, HumanoidJoint.RightHand));

        // Raw targets conflict with required span (too wide by 0.16 * armLen).
        var center = midShoulder + new Vector3(0f, -0.30f * armLen, 0.50f * armLen);
        var rawHalfSpan = 0.45f * armLen;
        var requiredSpan = 0.58f * armLen;

        var rawLeft = center + new Vector3(rawHalfSpan, 0f, 0f);
        var rawRight = center - new Vector3(rawHalfSpan, 0f, 0f);

        var constraint = new TwoHandConstraint
        {
            LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = rawLeft },
            RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = rawRight },
            SpanMetres = requiredSpan,
            LeftDistributionBias = 0.5f,
        };

        var diagnostics = new List<Diagnostic>();
        var solved = HandContactSolver.SolveTwoHandPose(skeleton, pose, constraint, HandContactOptions.Default, diagnostics);

        Assert.Empty(diagnostics);
        var solvedPos = skeleton.JointPositions(solved);
        var leftPos = solvedPos[skeleton.IndexOf(HumanoidJoint.LeftHand)];
        var rightPos = solvedPos[skeleton.IndexOf(HumanoidJoint.RightHand)];

        var achievedSpan = Vector3.Distance(leftPos, rightPos);
        var achievedMid = 0.5f * (leftPos + rightPos);

        Assert.True(MathF.Abs(achievedSpan - requiredSpan) < 1e-4f, $"{fixtureFile}: span {achievedSpan:F5} != {requiredSpan:F5}");
        Assert.True(Vector3.Distance(achievedMid, center) < 1e-4f, $"{fixtureFile}: midpoint drifted by {Vector3.Distance(achievedMid, center):E3} m");
        Assert.True(ValidationMetrics.MaxBoneLengthDeviation(skeleton, solved) < 1e-5, $"{fixtureFile}: bone length deviation exceeded");
    }

    [Fact]
    public void ResolveAndSolveTwoHand_SymmetricAndAnchoredBias_HonoursEndpoints()
    {
        var rawLeft = new Vector3(0.28f, 1.05f, 0.30f);
        var rawRight = new Vector3(-0.28f, 1.05f, 0.30f);
        const float requiredSpan = 0.34f;

        // 1. Pure symmetric distribution (0.5): each hand shifts inward by 0.11 m.
        HandContactSolver.ResolveTwoHandTargets(rawLeft, rawRight, requiredSpan, 0.5f, out var symL, out var symR);
        Assert.InRange(MathF.Abs(Vector3.Distance(symL, symR) - requiredSpan), 0f, 1e-6f);
        Assert.InRange(MathF.Abs(Vector3.Distance(rawLeft, symL) - 0.11f), 0f, 1e-5f);
        Assert.InRange(MathF.Abs(Vector3.Distance(rawRight, symR) - 0.11f), 0f, 1e-5f);

        // 2. Left anchored (bias = 0): LeftHand stays at rawLeft, RightHand absorbs full residual.
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose = skeleton.RestPose();
        var restPos = skeleton.JointPositions(pose);
        var midShoulder = 0.5f * (restPos[skeleton.IndexOf(HumanoidJoint.LeftUpperArm)] + restPos[skeleton.IndexOf(HumanoidJoint.RightUpperArm)]);
        var armLen = ArmLength(skeleton, HumanoidJoint.LeftHand);

        var anchorLeft = midShoulder + new Vector3(0.22f * armLen, -0.25f * armLen, 0.45f * armLen);
        var driftRight = midShoulder + new Vector3(-0.40f * armLen, -0.25f * armLen, 0.45f * armLen);
        var span = 0.45f * armLen;

        var leftAnchored = HandContactSolver.SolveTwoHandPose(
            skeleton,
            pose,
            new TwoHandConstraint
            {
                LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = anchorLeft },
                RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = driftRight },
                SpanMetres = span,
                LeftDistributionBias = 0f,
            });

        var posLeftAnchored = skeleton.JointPositions(leftAnchored);
        var leftIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        var rightIdx = skeleton.IndexOf(HumanoidJoint.RightHand);
        Assert.True(Vector3.Distance(posLeftAnchored[leftIdx], anchorLeft) < 1e-4f);
        Assert.True(MathF.Abs(Vector3.Distance(posLeftAnchored[leftIdx], posLeftAnchored[rightIdx]) - span) < 1e-4f);

        // 3. Right anchored (bias = 1): RightHand stays at driftRight, LeftHand absorbs full residual.
        var rightAnchored = HandContactSolver.SolveTwoHandPose(
            skeleton,
            pose,
            new TwoHandConstraint
            {
                LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = anchorLeft },
                RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = driftRight },
                SpanMetres = span,
                LeftDistributionBias = 1f,
            });

        var posRightAnchored = skeleton.JointPositions(rightAnchored);
        Assert.True(Vector3.Distance(posRightAnchored[rightIdx], driftRight) < 1e-4f);
        Assert.True(MathF.Abs(Vector3.Distance(posRightAnchored[leftIdx], posRightAnchored[rightIdx]) - span) < 1e-4f);
    }

    [Fact]
    public void SolveTwoHandPose_ImpossibleSpan_ClampsAndEmitsUnreachableDiagnostic()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose = skeleton.RestPose();
        var restPos = skeleton.JointPositions(pose);
        var midShoulder = 0.5f * (restPos[skeleton.IndexOf(HumanoidJoint.LeftUpperArm)] + restPos[skeleton.IndexOf(HumanoidJoint.RightUpperArm)]);

        var constraint = new TwoHandConstraint
        {
            LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = midShoulder + new Vector3(0.25f, -0.20f, 0.30f) },
            RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = midShoulder + new Vector3(-0.25f, -0.20f, 0.30f) },
            SpanMetres = 2.60f,
            SpanToleranceMetres = 0.005f,
        };

        var diagnostics = new List<Diagnostic>();
        var solved = HandContactSolver.SolveTwoHandPose(skeleton, pose, constraint, HandContactOptions.Default, diagnostics);

        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.TwoHandSpanUnreachable && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.HandContactOutOfReach && d.Severity == DiagnosticSeverity.Warning);
        Assert.True(ValidationMetrics.MaxBoneLengthDeviation(skeleton, solved) < 1e-5);
    }

    [Fact]
    public void TransferClip_TwoHandConstraintSpan_HoldsWidthInSpanAndLeavesOutsideFramesUntouched()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var clip = LoadWalkClip();
        var baseline = TransferClip.Transfer(clip, skeleton);

        var leftIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        var rightIdx = skeleton.IndexOf(HumanoidJoint.RightHand);
        const float carriedBoxWidth = 0.32f;

        var options = new HandContactOptions
        {
            TwoHandConstraints = new[]
            {
                new TwoHandConstraint
                {
                    // Null targets -> constrain FK hands along their connecting line during frames 10..20.
                    SpanMetres = carriedBoxWidth,
                    StartFrame = 10,
                    EndFrame = 20,
                },
            },
            BlendFrames = 2,
        };

        var constrained = TransferClip.Transfer(clip, skeleton, null, options);
        Assert.True(constrained.HandContactIkApplied);

        // Frames inside [10, 20] satisfy the carried object span within tolerance.
        for (var f = 10; f <= 20; f++)
        {
            var pos = skeleton.JointPositions(constrained.Poses[f]);
            var span = Vector3.Distance(pos[leftIdx], pos[rightIdx]);
            Assert.True(MathF.Abs(span - carriedBoxWidth) < 2e-4f, $"Frame {f}: achieved span {span:F5} != {carriedBoxWidth:F5}");
        }

        // Frames strictly outside the blend window (e.g. frames 0..7) match baseline up to sign-continuity re-normalization (< 1e-5 deg).
        for (var f = 0; f <= 7; f++)
        {
            for (var j = 0; j < skeleton.Count; j++)
            {
                Assert.True(
                    QuaternionMath.AngleBetweenDegrees(baseline.Poses[f].LocalRotations[j], constrained.Poses[f].LocalRotations[j]) < 1e-5,
                    $"Frame {f} joint {j} changed outside blend window.");
            }
        }

        // Disabled path is bit-identical to baseline.
        var disabled = TransferClip.Transfer(
            clip,
            skeleton,
            null,
            new HandContactOptions
            {
                Enable = false,
                TwoHandConstraints = options.TwoHandConstraints,
            });
        Assert.False(disabled.HandContactIkApplied);
        for (var f = 0; f < baseline.FrameCount; f++)
        {
            Assert.Equal(baseline.Poses[f].LocalRotations, disabled.Poses[f].LocalRotations);
        }

        // Determinism: second run is bit-identical to first.
        var constrainedRepeat = TransferClip.Transfer(clip, skeleton, null, options);
        for (var f = 0; f < constrained.FrameCount; f++)
        {
            Assert.Equal(constrained.Poses[f].LocalRotations, constrainedRepeat.Poses[f].LocalRotations);
        }
    }

    [Fact]
    public void SolveTwoHandBuffer_RuntimePath_HoldsSpanWithZeroAllocations()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var buffer = new RuntimePoseBuffer(skeleton);
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

        var midShoulder = 0.5f * (skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftUpperArm))
            + skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.RightUpperArm)));
        var armLen = ArmLength(skeleton, HumanoidJoint.LeftHand);
        var center = midShoulder + new Vector3(0f, -0.28f * armLen, 0.48f * armLen);
        var requiredSpan = 0.55f * armLen;

        var constraint = new TwoHandConstraint
        {
            LeftTarget = new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = center + new Vector3(0.45f * armLen, 0f, 0f) },
            RightTarget = new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = center - new Vector3(0.45f * armLen, 0f, 0f) },
            SpanMetres = requiredSpan,
        };

        var leftIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        var rightIdx = skeleton.IndexOf(HumanoidJoint.RightHand);

        // Warm up JIT.
        buffer.ResetToRest();
        Assert.True(HandContactSolver.SolveTwoHandBuffer(buffer, constraint, HandContactOptions.Default, collector));
        Assert.True(MathF.Abs(Vector3.Distance(buffer.GetWorldPosition(leftIdx), buffer.GetWorldPosition(rightIdx)) - requiredSpan) < 1e-4f);
        Assert.Empty(collector.Diagnostics);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
        {
            buffer.ResetToRest();
            HandContactSolver.SolveTwoHandBuffer(buffer, constraint, HandContactOptions.Default, collector);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Empty(collector.Diagnostics);
    }
}
