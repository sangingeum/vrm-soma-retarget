using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Rest-pose detection and normalisation in the VRM adapter (docs/MATH.md section 5.4): a VRM
/// whose limb segments rest away from the T-pose is re-posed by turning the rest local rotations,
/// with a warning diagnostic that names the joint and the measured angle. The re-posed rig rests
/// in the T-pose, so a transfer from SOMA to it matches the same rig in its T-pose.
/// </summary>
public class RestPoseNormalizationTests
{
    private const double ArmBarDegrees = 1.0;
    private const double SegmentBarDegrees = 6.0;

    private static readonly LimbSegment[] ArmSegments =
    {
        new(HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm),
        new(HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand),
        new(HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm),
        new(HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand),
    };

    private static readonly LimbSegment[] LegSegments =
    {
        new(HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg),
        new(HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot),
        new(HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg),
        new(HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot),
    };

    private static readonly (LimbSegment Segment, Vector3 Canonical)[] CanonicalLimbSegments =
    {
        (ArmSegments[0], Vector3.UnitX),
        (ArmSegments[1], Vector3.UnitX),
        (ArmSegments[2], -Vector3.UnitX),
        (ArmSegments[3], -Vector3.UnitX),
        (LegSegments[0], -Vector3.UnitY),
        (LegSegments[1], -Vector3.UnitY),
        (LegSegments[2], -Vector3.UnitY),
        (LegSegments[3], -Vector3.UnitY),
    };

    [Theory]
    [InlineData(30.0)]
    [InlineData(45.0)]
    public void APoseUpperArms_AreReposedToTheTPose_WithAWarning(double degreesDown)
    {
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var model = ReadWithTurnedBones(
            (HumanoidJoint.LeftUpperArm, degreesDown, Vector3.UnitZ),
            (HumanoidJoint.RightUpperArm, degreesDown, Vector3.UnitZ));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));

        var warnings = model.Diagnostics.Where(d => d.Code == DiagnosticCodes.RestPoseNormalized).ToArray();
        Assert.Equal(2, warnings.Length);
        foreach (var joint in new[] { HumanoidJoint.LeftUpperArm, HumanoidJoint.RightUpperArm })
        {
            var diagnostic = warnings.Single(d => d.Joint == joint);
            Assert.Equal(DiagnosticSeverity.Warning, diagnostic.Severity);
            Assert.True(diagnostic.Message.Contains(HumanoidMapping.VrmBoneName(joint), StringComparison.Ordinal), diagnostic.Message);
            Assert.True(diagnostic.Message.Contains($"{degreesDown:0.0} deg", StringComparison.Ordinal), diagnostic.Message);
        }

        // The re-posed rest is the T-pose rig's rest, to float precision.
        var reposed = model.Skeleton!;
        Assert.Equal(tPose.Count, reposed.Count);
        AssertMath.ValueNear(0.0, MaxRestDirectionDifference(tPose, reposed, ArmSegments), 1e-3, "rest arm direction against the T-pose rig");
        foreach (var segment in ArmSegments)
        {
            var child = segment.Child;
            AssertMath.VectorNear(tPose.RestPosition(tPose.IndexOf(child)), reposed.RestPosition(reposed.IndexOf(child)), 1e-4f, $"rest position of {child}");
            AssertMath.QuaternionNear(tPose.RestWorldRotation(tPose.IndexOf(child)), reposed.RestWorldRotation(reposed.IndexOf(child)), 1e-4f, $"rest world rotation of {child}");
        }

        // SOMA -> re-posed rig: the arm segment direction error is within 1 degree and equals the
        // T-pose rig's own value (measured 0.101 deg at this fixture).
        var soma = SomaAdapter.Skeleton;
        var sourcePose = TestPoses.ModerateSomaPose();
        var sourcePoses = new[] { sourcePose };
        var reposedResult = RetargetCore.Transfer(sourcePose, soma, reposed);
        var tPoseResult = RetargetCore.Transfer(sourcePose, soma, tPose);
        var reposedReport = SourceRelativeMetrics.Evaluate(soma, reposed, sourcePoses, new[] { reposedResult.Pose });
        var tPoseReport = SourceRelativeMetrics.Evaluate(soma, tPose, sourcePoses, new[] { tPoseResult.Pose });
        var armError = ArmSegments.Max(s => reposedReport.MaxSegmentDirectionErrorPerSegmentDegrees[s]);
        var tPoseArmError = ArmSegments.Max(s => tPoseReport.MaxSegmentDirectionErrorPerSegmentDegrees[s]);
        Assert.True(armError <= ArmBarDegrees, $"arm segment direction error {armError:0.###} deg exceeds the {ArmBarDegrees} degree bar: " + reposedReport.Describe());
        AssertMath.ValueNear(tPoseArmError, armError, 1e-2, "arm error of the re-posed rig against the T-pose rig's own");
        Assert.True(reposedReport.MaxSegmentDirectionErrorDegrees <= SegmentBarDegrees, reposedReport.Describe());

        // The un-normalised A-pose skeleton the synthetic file represents really is off by the
        // full turn: without the adapter normalisation the same transfer fails the bar.
        var original = TestPoses.UpperArmAPose(tPose, degreesDown);
        var rawPose = RetargetCore.Transfer(sourcePose, soma, original).Pose;
        var rawReport = SourceRelativeMetrics.Evaluate(soma, original, sourcePoses, new[] { rawPose });
        var rawArmError = ArmSegments.Max(s => rawReport.MaxSegmentDirectionErrorPerSegmentDegrees[s]);
        Assert.InRange(rawArmError, degreesDown - 0.5, degreesDown + 0.5);
        Assert.False(rawReport.Passes(), "the un-normalised A-pose rig must fail the segment bar: " + rawReport.Describe());

        // The local rotations the transfer returns are node-local rotations of the hierarchy:
        // applied on the original A-pose skeleton they give the same world arm directions.
        var appliedToOriginal = new Pose(reposedResult.Pose.LocalRotations, reposedResult.Pose.RootTranslation);
        AssertMath.ValueNear(
            0.0,
            MaxPosedDirectionDifference(reposed, reposedResult.Pose, original, appliedToOriginal, ArmSegments),
            1e-3,
            "local rotations applied to the original A-pose file");
    }

    [Fact]
    public void TurnedShoulder_IsNotReposed_OnlyTheArmSegmentIs()
    {
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var model = ReadWithTurnedBones(
            (HumanoidJoint.LeftShoulder, 30.0, Vector3.UnitZ),
            (HumanoidJoint.RightShoulder, 30.0, Vector3.UnitZ));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));

        var warnings = model.Diagnostics.Where(d => d.Code == DiagnosticCodes.RestPoseNormalized).ToArray();
        Assert.Equal(2, warnings.Length);
        Assert.DoesNotContain(warnings, d => d.Joint is HumanoidJoint.LeftShoulder or HumanoidJoint.RightShoulder);
        Assert.Contains(warnings, d => d.Joint == HumanoidJoint.LeftUpperArm);
        Assert.Contains(warnings, d => d.Joint == HumanoidJoint.RightUpperArm);

        // The shoulder keeps the rest orientation it was given (30 degrees down); the arm below
        // it is turned back to the T-pose, and the torso, neck and head are untouched.
        var reposed = model.Skeleton!;
        foreach (var (joint, sign) in new[] { (HumanoidJoint.LeftShoulder, -1.0), (HumanoidJoint.RightShoulder, 1.0) })
        {
            var moved = QuaternionMath.Multiply(
                Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)(sign * 30.0 * Math.PI / 180.0)),
                tPose.RestWorldRotation(tPose.IndexOf(joint)));
            AssertMath.QuaternionNear(moved, reposed.RestWorldRotation(reposed.IndexOf(joint)), 1e-4f, $"shoulder rest world rotation {joint}");
        }

        AssertMath.ValueNear(0.0, MaxRestDirectionDifference(tPose, reposed, ArmSegments), 1e-3, "rest arm direction after the shoulder turn");
        foreach (var joint in new[] { HumanoidJoint.Hips, HumanoidJoint.Spine, HumanoidJoint.Chest, HumanoidJoint.UpperChest, HumanoidJoint.Neck, HumanoidJoint.Head })
        {
            AssertMath.QuaternionNear(tPose.RestWorldRotation(tPose.IndexOf(joint)), reposed.RestWorldRotation(reposed.IndexOf(joint)), 1e-5f, $"untouched rest orientation of {joint}");
        }
    }

    [Fact]
    public void TurnedUpperLegs_AreReposed_AndTheShinIsLeftAloneBelowTheThreshold()
    {
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var model = ReadWithTurnedBones(
            (HumanoidJoint.LeftUpperLeg, 15.0, Vector3.UnitX),
            (HumanoidJoint.RightUpperLeg, 15.0, Vector3.UnitX));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));

        var warnings = model.Diagnostics.Where(d => d.Code == DiagnosticCodes.RestPoseNormalized).ToArray();
        Assert.Contains(warnings, d => d.Joint == HumanoidJoint.LeftUpperLeg);
        Assert.Contains(warnings, d => d.Joint == HumanoidJoint.RightUpperLeg);
        Assert.DoesNotContain(warnings, d => d.Joint is HumanoidJoint.LeftLowerLeg or HumanoidJoint.RightLowerLeg);

        var reposed = model.Skeleton!;
        AssertMath.ValueNear(0.0, MaxCanonicalDeviationDegrees(reposed, new[] { LegSegments[0], LegSegments[2] }), 1e-3, "rest thigh direction");
        // The shin inherits the thigh's turn; once the thigh is re-posed the shin sits 2.24 deg
        // from straight down (3.44 deg in the T-pose rig), inside the threshold, so it is untouched.
        var shin = MaxCanonicalDeviationDegrees(reposed, new[] { LegSegments[1], LegSegments[3] });
        Assert.InRange(shin, 2.0, 3.0);
    }

    [Fact]
    public void AlreadyTPoseFixtures_TriggerNoRepose_AndKeepTheirNumbers()
    {
        AssertMath.ValueNear(10.0, VrmAdapter.RestPoseThresholdDegrees, 1e-6, "rest-pose normalisation threshold");

        var deviations = new Dictionary<string, double>();
        foreach (var file in TestRigs.AllFixtureFiles)
        {
            var model = VrmAdapter.ReadFile(TestPaths.Fixture(file));
            Assert.True(model.IsValid, file + ": " + string.Join(Environment.NewLine, model.Diagnostics));
            Assert.DoesNotContain(model.Diagnostics, d => d.Code == DiagnosticCodes.RestPoseNormalized);
            deviations[file] = CanonicalLimbSegments.Max(s => AngleDegrees(SegmentDirection(model.Skeleton!, s.Segment), s.Canonical));
        }

        var largest = deviations.Values.Max();
        Assert.True(largest <= VrmAdapter.RestPoseThresholdDegrees, $"largest limb segment deviation {largest:0.###} deg must stay below the {VrmAdapter.RestPoseThresholdDegrees} degree threshold");
        Assert.InRange(largest, 4.7, 4.8);
        AssertMath.ValueNear(0.0, deviations["humanis-wick.vrm"], 1e-3, "humanis-wick rest is an exact T-pose");
        AssertMath.ValueNear(4.745, deviations["Sakurada_Fumiriya.vrm"], 0.01, "Sakurada_Fumiriya forearm deviation");

        // T1 rest numbers are unchanged: no fixture was re-posed.
        var twist = TestRigs.ConstraintTwistSkeleton;
        AssertMath.VectorNear(new Vector3(0.54309f, 1.27423f, -0.02585f), twist.RestPosition(twist.IndexOf(HumanoidJoint.LeftHand)), 1e-4f, "VRM1_Constraint_Twist_Sample leftHand rest position");
        var defaultRig = TestRigs.DefaultSkeleton;
        AssertMath.VectorNear(new Vector3(0.55097f, 1.30518f, 0.01476f), defaultRig.RestPosition(defaultRig.IndexOf(HumanoidJoint.LeftHand)), 1e-4f, "humanis-default leftHand rest position");
    }

    // ---- Helpers ---------------------------------------------------------------------------

    /// <summary>
    /// Reads <c>VRM1_Constraint_Twist_Sample</c> with the given humanoid bones' rest rotations
    /// turned about a world axis (left side -degrees, right side +degrees, so a Z turn lowers the
    /// arm). Every offset and every other node is unchanged: the A-pose recipe of MATH section 11.7.
    /// </summary>
    private static VrmModel ReadWithTurnedBones(params (HumanoidJoint Joint, double DegreesDown, Vector3 Axis)[] turns)
    {
        // The fixture's humanoid bones are direct node children of their humanoid parents, so the
        // node-local rotation is the canonical rest local rotation and a world turn of the rest
        // orientation is one quaternion product on the node's rotation.
        var tPose = TestRigs.ConstraintTwistSkeleton;
        var bytes = File.ReadAllBytes(TestPaths.Fixture("VRM1_Constraint_Twist_Sample.vrm"));
        var json = SyntheticGlb.ReadGlbJson(bytes, out var bin);
        var nodes = json["nodes"]!.AsArray();
        var humanBones = json["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!.AsObject();

        foreach (var (joint, degreesDown, axis) in turns)
        {
            var index = tPose.IndexOf(joint);
            var parentWorld = tPose.RestWorldRotation(tPose.ParentOf(index));
            var world = tPose.RestWorldRotation(index);
            var sign = joint.ToString().StartsWith("Left", StringComparison.Ordinal) ? -1.0 : 1.0;
            var delta = Quaternion.CreateFromAxisAngle(axis, (float)(sign * degreesDown * Math.PI / 180.0));
            var newWorld = QuaternionMath.Multiply(delta, world);
            var newLocal = QuaternionMath.Normalize(QuaternionMath.Multiply(QuaternionMath.Conjugate(parentWorld), newWorld));
            var nodeIndex = humanBones[HumanoidMapping.VrmBoneName(joint)]!["node"]!.GetValue<int>();
            nodes[nodeIndex]!.AsObject()["rotation"] = new JsonArray(newLocal.X, newLocal.Y, newLocal.Z, newLocal.W);
        }

        return VrmAdapter.Read(SyntheticGlb.Build(json, bin), "constraint-twist-turned");
    }

    private static Vector3 SegmentDirection(Skeleton rig, LimbSegment segment)
        => rig.RestPosition(rig.IndexOf(segment.Child)) - rig.RestPosition(rig.IndexOf(segment.Parent));

    private static Vector3 PosedDirection(Skeleton rig, Pose pose, LimbSegment segment)
    {
        var positions = rig.JointPositions(pose);
        return positions[rig.IndexOf(segment.Child)] - positions[rig.IndexOf(segment.Parent)];
    }

    private static double MaxRestDirectionDifference(Skeleton a, Skeleton b, IReadOnlyList<LimbSegment> segments)
        => segments.Max(s => AngleDegrees(SegmentDirection(a, s), SegmentDirection(b, s)));

    private static double MaxCanonicalDeviationDegrees(Skeleton rig, IReadOnlyList<LimbSegment> segments)
        => segments.Max(s => AngleDegrees(SegmentDirection(rig, s), CanonicalLimbSegments.Single(c => c.Segment == s).Canonical));

    private static double MaxPosedDirectionDifference(Skeleton a, Pose poseA, Skeleton b, Pose poseB, IReadOnlyList<LimbSegment> segments)
        => segments.Max(s => AngleDegrees(PosedDirection(a, poseA, s), PosedDirection(b, poseB, s)));

    /// <summary>
    /// The angle between two directions in degrees, <c>2 atan2(|a - b|, |a + b|)</c>: exact for
    /// identical directions and well conditioned near zero.
    /// </summary>
    private static double AngleDegrees(Vector3 a, Vector3 b)
    {
        var from = Vector3.Normalize(a);
        var to = Vector3.Normalize(b);
        return 2.0 * Math.Atan2((from - to).Length(), (from + to).Length()) * (180.0 / Math.PI);
    }
}
