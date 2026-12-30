using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Validation;

namespace VrmSomaRetarget.Tests;

public sealed class HandContactIkTests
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
    public void SolvePose_ReachableTableTarget_ReachesTargetAndPreservesBoneLengths_AllSevenFixtures(string fixtureFile)
    {
        var skeleton = TestRigs.SkeletonFor(fixtureFile);
        var pose = skeleton.RestPose();
        var restPositions = skeleton.JointPositions(pose);

        var leftUpper = restPositions[skeleton.IndexOf(HumanoidJoint.LeftUpperArm)];
        var rightUpper = restPositions[skeleton.IndexOf(HumanoidJoint.RightUpperArm)];
        var leftLen = ArmLength(skeleton, HumanoidJoint.LeftHand);
        var rightLen = ArmLength(skeleton, HumanoidJoint.RightHand);

        var leftTarget = leftUpper + new Vector3(0.05f, -0.35f * leftLen, 0.55f * leftLen);
        var rightTarget = rightUpper + new Vector3(-0.05f, -0.35f * rightLen, 0.55f * rightLen);

        var diagnostics = new List<Diagnostic>();
        var solved = HandContactSolver.SolvePose(
            skeleton,
            pose,
            new[]
            {
                new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = leftTarget },
                new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = rightTarget },
            },
            HandContactOptions.Default,
            diagnostics);

        Assert.Empty(diagnostics);

        var solvedPositions = skeleton.JointPositions(solved);
        var leftErr = Vector3.Distance(solvedPositions[skeleton.IndexOf(HumanoidJoint.LeftHand)], leftTarget);
        var rightErr = Vector3.Distance(solvedPositions[skeleton.IndexOf(HumanoidJoint.RightHand)], rightTarget);

        Assert.True(leftErr < 1e-4f, $"{fixtureFile}: LeftHand error {leftErr:E3} m");
        Assert.True(rightErr < 1e-4f, $"{fixtureFile}: RightHand error {rightErr:E3} m");
        Assert.True(ValidationMetrics.MaxBoneLengthDeviation(skeleton, solved) < 1e-5, $"{fixtureFile}: bone lengths altered");

        // Torso and legs must remain untouched.
        Assert.Equal(pose.LocalRotations[skeleton.IndexOf(HumanoidJoint.Spine)], solved.LocalRotations[skeleton.IndexOf(HumanoidJoint.Spine)]);
        Assert.Equal(pose.LocalRotations[skeleton.IndexOf(HumanoidJoint.LeftUpperLeg)], solved.LocalRotations[skeleton.IndexOf(HumanoidJoint.LeftUpperLeg)]);
    }

    [Fact]
    public void SolvePose_ExplicitRotationAndSurfaceNormal_AlignsHandOrientation()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose = skeleton.RestPose();
        var restPositions = skeleton.JointPositions(pose);
        var leftUpper = restPositions[skeleton.IndexOf(HumanoidJoint.LeftUpperArm)];
        var leftLen = ArmLength(skeleton, HumanoidJoint.LeftHand);
        var targetPos = leftUpper + new Vector3(0.05f, -0.30f * leftLen, 0.55f * leftLen);

        // 1. Explicit target world rotation.
        var desiredRot = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitX, 35f);
        var solvedExplicit = HandContactSolver.SolvePose(
            skeleton,
            pose,
            new[]
            {
                new HandContactTarget
                {
                    Hand = HumanoidJoint.LeftHand,
                    Position = targetPos,
                    Rotation = desiredRot,
                },
            });

        var handIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        var worldExplicit = skeleton.WorldRotations(solvedExplicit)[handIdx];
        Assert.True(QuaternionMath.AngleBetweenDegrees(desiredRot, worldExplicit) < 1e-3);

        // 2. SurfaceNormal = +Y (table top): palm normal should align with -Y.
        var tiltedPoseRotations = pose.LocalRotations.ToArray();
        tiltedPoseRotations[handIdx] = QuaternionMath.Multiply(
            QuaternionMath.FromAxisAngleDegrees(Vector3.UnitZ, 65f),
            tiltedPoseRotations[handIdx]);
        var tiltedPose = new Pose(tiltedPoseRotations, pose.RootTranslation);

        var solvedNormal = HandContactSolver.SolvePose(
            skeleton,
            tiltedPose,
            new[]
            {
                new HandContactTarget
                {
                    Hand = HumanoidJoint.LeftHand,
                    Position = targetPos,
                    SurfaceNormal = Vector3.UnitY,
                },
            });

        var palmLocal = QuaternionMath.Rotate(-Vector3.UnitY, QuaternionMath.Conjugate(skeleton.RestWorldRotation(handIdx)));
        var palmWorld = QuaternionMath.Rotate(palmLocal, skeleton.WorldRotations(solvedNormal)[handIdx]);
        var palmDot = Vector3.Dot(Vector3.Normalize(palmWorld), -Vector3.UnitY);
        Assert.True(palmDot > 0.9999f, $"Expected palm aligned with -Y, dot={palmDot}");
    }

    [Fact]
    public void SolvePose_ElbowPoleHint_DirectsElbowWithoutFlipping()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose = skeleton.RestPose();
        var restPositions = skeleton.JointPositions(pose);
        var shoulderIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        var elbowIdx = skeleton.IndexOf(HumanoidJoint.LeftLowerArm);
        var handIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);

        var shoulder = restPositions[shoulderIdx];
        var armLen = ArmLength(skeleton, HumanoidJoint.LeftHand);
        var targetPos = shoulder + new Vector3(0.05f, -0.15f * armLen, 0.60f * armLen);
        var axis = Vector3.Normalize(targetPos - shoulder);

        var downBackHint = new Vector3(0f, -1f, -0.5f);
        var outwardUpHint = new Vector3(1f, 0.8f, 0f);

        var solvedDown = HandContactSolver.SolvePose(
            skeleton,
            pose,
            new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = targetPos, ElbowPoleHint = downBackHint } });
        var solvedUp = HandContactSolver.SolvePose(
            skeleton,
            pose,
            new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = targetPos, ElbowPoleHint = outwardUpHint } });

        var posDown = skeleton.JointPositions(solvedDown);
        var posUp = skeleton.JointPositions(solvedUp);

        // Both reach the exact same wrist target.
        Assert.True(Vector3.Distance(posDown[handIdx], targetPos) < 1e-4f);
        Assert.True(Vector3.Distance(posUp[handIdx], targetPos) < 1e-4f);

        // Elbow perpendicular direction aligns with each requested pole hint.
        var elbowDirDown = Vector3.Normalize((posDown[elbowIdx] - shoulder) - axis * Vector3.Dot(posDown[elbowIdx] - shoulder, axis));
        var expectedPoleDown = Vector3.Normalize(downBackHint - axis * Vector3.Dot(downBackHint, axis));
        Assert.True(Vector3.Dot(elbowDirDown, expectedPoleDown) > 0.999f);

        var elbowDirUp = Vector3.Normalize((posUp[elbowIdx] - shoulder) - axis * Vector3.Dot(posUp[elbowIdx] - shoulder, axis));
        var expectedPoleUp = Vector3.Normalize(outwardUpHint - axis * Vector3.Dot(outwardUpHint, axis));
        Assert.True(Vector3.Dot(elbowDirUp, expectedPoleUp) > 0.999f);
    }

    [Fact]
    public void SolvePose_OutOfReachTarget_ClampsToMaxReachAndEmitsDiagnostic()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var pose = skeleton.RestPose();
        var restPositions = skeleton.JointPositions(pose);
        var upperIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        var lowerIdx = skeleton.IndexOf(HumanoidJoint.LeftLowerArm);
        var handIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);

        var shoulder = restPositions[upperIdx];
        var l1 = Vector3.Distance(skeleton.RestPosition(upperIdx), skeleton.RestPosition(lowerIdx));
        var l2 = Vector3.Distance(skeleton.RestPosition(lowerIdx), skeleton.RestPosition(handIdx));
        var bendRad = 4f * (MathF.PI / 180f);
        var expectedMaxReach = MathF.Sqrt(l1 * l1 + l2 * l2 + 2f * l1 * l2 * MathF.Cos(bendRad));

        var farTarget = shoulder + new Vector3(0f, 0f, 2.50f);
        var diagnostics = new List<Diagnostic>();
        var solved = HandContactSolver.SolvePose(
            skeleton,
            pose,
            new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = farTarget } },
            new HandContactOptions { MinElbowBendDegrees = 4f },
            diagnostics);

        var diag = Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.HandContactOutOfReach, diag.Code);
        Assert.Equal(DiagnosticSeverity.Warning, diag.Severity);
        Assert.Equal(HumanoidJoint.LeftHand, diag.Joint);

        var solvedPos = skeleton.JointPositions(solved);
        var achievedReach = Vector3.Distance(solvedPos[upperIdx], solvedPos[handIdx]);
        Assert.InRange(MathF.Abs(achievedReach - expectedMaxReach), 0f, 1e-4f);
        Assert.True(ValidationMetrics.MaxBoneLengthDeviation(skeleton, solved) < 1e-5);

        // Optional shoulder allowance moves the hand closer to a stretched target when LeftShoulder exists.
        if (skeleton.IndexOf(HumanoidJoint.LeftShoulder) >= 0)
        {
            var solvedWithShoulder = HandContactSolver.SolvePose(
                skeleton,
                pose,
                new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = farTarget } },
                new HandContactOptions { MinElbowBendDegrees = 4f, ShoulderAllowanceDegrees = 12f });
            var posWithShoulder = skeleton.JointPositions(solvedWithShoulder);
            var distNoShoulder = Vector3.Distance(solvedPos[handIdx], farTarget);
            var distWithShoulder = Vector3.Distance(posWithShoulder[handIdx], farTarget);
            Assert.True(distWithShoulder < distNoShoulder, $"Expected shoulder allowance to reduce shortfall ({distWithShoulder} vs {distNoShoulder})");
        }
    }

    [Fact]
    public void TransferClip_TwoHandedCarrySpan_PreservesDistanceAndFingerCurl()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var clip = LoadWalkClip();
        var baseTransfer = TransferClip.TransferExpanded(clip, skeleton);

        var leftIdx = skeleton.IndexOf(HumanoidJoint.LeftHand);
        var rightIdx = skeleton.IndexOf(HumanoidJoint.RightHand);
        var leftUpperIdx = skeleton.IndexOf(HumanoidJoint.LeftUpperArm);
        var rightUpperIdx = skeleton.IndexOf(HumanoidJoint.RightUpperArm);
        var fingerIdx = skeleton.IndexOf(HumanoidJoint.LeftIndexProximal);

        const float boxHalfWidth = 0.16f;
        var perFrame = new IReadOnlyList<HandContactTarget>?[clip.FrameCount];
        for (var f = 0; f < clip.FrameCount; f++)
        {
            var pos = skeleton.JointPositions(baseTransfer.Poses[f]);
            var midChest = 0.5f * (pos[leftUpperIdx] + pos[rightUpperIdx]);
            var carryCenter = midChest + new Vector3(0f, -0.18f, 0.28f);
            perFrame[f] = new[]
            {
                new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = carryCenter + new Vector3(boxHalfWidth, 0f, 0f) },
                new HandContactTarget { Hand = HumanoidJoint.RightHand, Position = carryCenter + new Vector3(-boxHalfWidth, 0f, 0f) },
            };
        }

        var result = TransferClip.TransferExpanded(
            clip,
            skeleton,
            contactIk: null,
            new HandContactOptions { TargetsPerFrame = perFrame });

        Assert.True(result.HandContactIkApplied);
        Assert.True(result.Soma77Applied);

        for (var f = 0; f < clip.FrameCount; f++)
        {
            var p = skeleton.JointPositions(result.Poses[f]);
            var span = Vector3.Distance(p[leftIdx], p[rightIdx]);
            Assert.True(MathF.Abs(span - 2f * boxHalfWidth) < 2e-4f, $"Frame {f}: carry span {span:F5} != {2f * boxHalfWidth:F5}");

            if (fingerIdx >= 0)
            {
                // Finger local curl must remain intact under the solved hand.
                Assert.Equal(
                    baseTransfer.Poses[f].LocalRotations[fingerIdx],
                    result.Poses[f].LocalRotations[fingerIdx]);
            }
        }
    }

    [Fact]
    public void TransferClip_DisabledOrNoTargets_IsBitIdenticalAndDeterministic()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var clip = LoadWalkClip();

        var baseline = TransferClip.Transfer(clip, skeleton);
        var withNull = TransferClip.Transfer(clip, skeleton, null, null);
        var withDisabled = TransferClip.Transfer(
            clip,
            skeleton,
            null,
            new HandContactOptions
            {
                Enable = false,
                Targets = new[] { new HandContactTarget { Hand = HumanoidJoint.LeftHand, Position = new Vector3(0.2f, 1.0f, 0.3f) } },
            });

        Assert.False(baseline.HandContactIkApplied);
        Assert.False(withNull.HandContactIkApplied);
        Assert.False(withDisabled.HandContactIkApplied);

        for (var f = 0; f < baseline.FrameCount; f++)
        {
            Assert.Equal(baseline.Poses[f].RootTranslation, withNull.Poses[f].RootTranslation);
            Assert.Equal(baseline.Poses[f].RootTranslation, withDisabled.Poses[f].RootTranslation);
            Assert.Equal(baseline.Poses[f].LocalRotations, withNull.Poses[f].LocalRotations);
            Assert.Equal(baseline.Poses[f].LocalRotations, withDisabled.Poses[f].LocalRotations);
        }

        // Determinism check when enabled.
        var handOpts = new HandContactOptions
        {
            Targets = new[]
            {
                new HandContactTarget
                {
                    Hand = HumanoidJoint.LeftHand,
                    Position = new Vector3(0.20f, 1.05f, 0.30f),
                    StartFrame = 2,
                    EndFrame = 8,
                },
            },
            BlendFrames = 2,
        };

        var run1 = TransferClip.Transfer(clip, skeleton, null, handOpts);
        var run2 = TransferClip.Transfer(clip, skeleton, null, handOpts);
        Assert.True(run1.HandContactIkApplied);

        for (var f = 0; f < run1.FrameCount; f++)
        {
            Assert.Equal(run1.Poses[f].RootTranslation, run2.Poses[f].RootTranslation);
            Assert.Equal(run1.Poses[f].LocalRotations, run2.Poses[f].LocalRotations);
        }
    }

    [Fact]
    public void SolveBuffer_RuntimePath_ReachesTargetWithZeroAllocations()
    {
        var skeleton = TestRigs.SkeletonFor(TestRigs.AllFixtureFiles[0]);
        var buffer = new RuntimePoseBuffer(skeleton);
        var collector = new RuntimeDiagnosticsCollector(DiagnosticSeverity.Warning);

        var leftUpper = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftUpperArm));
        var armLen = ArmLength(skeleton, HumanoidJoint.LeftHand);
        var targetPos = leftUpper + new Vector3(0.05f, -0.30f * armLen, 0.50f * armLen);

        var targets = new[]
        {
            new HandContactTarget
            {
                Hand = HumanoidJoint.LeftHand,
                Position = targetPos,
                SurfaceNormal = Vector3.UnitY,
            },
        };

        // Warm up JIT.
        buffer.ResetToRest();
        Assert.True(HandContactSolver.SolveBuffer(buffer, targets, HandContactOptions.Default, collector));
        var achieved = buffer.GetWorldPosition(skeleton.IndexOf(HumanoidJoint.LeftHand));
        Assert.True(Vector3.Distance(achieved, targetPos) < 1e-4f);
        Assert.Empty(collector.Diagnostics);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 60; i++)
        {
            buffer.ResetToRest();
            HandContactSolver.SolveBuffer(buffer, targets, HandContactOptions.Default, collector);
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(0, allocated);
        Assert.Empty(collector.Diagnostics);
    }
}
