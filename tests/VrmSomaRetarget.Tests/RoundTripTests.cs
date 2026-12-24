namespace VrmSomaRetarget.Tests;

/// <summary>
/// The test matrix of DESIGN section 5.4: the static pose transfer to both fixtures, the
/// SOMA -> VRM A -> SOMA -> VRM B -> SOMA round trip with the section 4.5 bars, and the
/// proportion stress between the 1.70 m and 1.42 m rigs.
/// </summary>
public class RoundTripTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    private static readonly HumanoidJoint[] SomaJointsLostOnTheShortRig =
    {
        // Neck2 is interpolated on every VRM; the short rig has no upperChest, jaw, eyes or fingers.
        HumanoidJoint.Neck2,
        HumanoidJoint.UpperChest,
        HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye,
        HumanoidJoint.RightEye,
        HumanoidJoint.LeftHandThumbEnd,
        HumanoidJoint.LeftHandMiddleEnd,
        HumanoidJoint.RightHandThumbEnd,
        HumanoidJoint.RightHandMiddleEnd,
    };

    [Fact]
    public void RoundTrip_SomaThroughBothVrmFixtures_MeetsTheBars()
    {
        var bars = ValidationBars.Default;
        var soma0 = SomaAdapter.Encode(TestPoses.ModerateSomaPose());

        // SOMA -> VRM A (humanis-default)
        var toA = RetargetCore.Transfer(SomaAdapter.Decode(soma0), Soma, TestRigs.DefaultSkeleton);
        // VRM A -> SOMA
        var fromA = RetargetCore.Transfer(toA.Pose, TestRigs.DefaultSkeleton, Soma);
        var soma1 = SomaAdapter.Encode(fromA.Pose);
        // SOMA -> VRM B (humanis-wick)
        var toB = RetargetCore.Transfer(SomaAdapter.Decode(soma1), Soma, TestRigs.WickSkeleton);
        // VRM B -> SOMA
        var fromB = RetargetCore.Transfer(toB.Pose, TestRigs.WickSkeleton, Soma);
        var soma2 = SomaAdapter.Encode(fromB.Pose);

        var pose0 = SomaAdapter.Decode(soma0);
        var pose2 = SomaAdapter.Decode(soma2);
        var rotationJoints = HumanoidMapping.SomaJointSemantics.Where(j => !SomaJointsLostOnTheShortRig.Contains(j)).ToArray();
        Assert.Equal(21, rotationJoints.Length);

        // The world rotations of all 21 surviving joints are exact. A joint's position is comparable
        // only when no ancestor's rotation was lost on the way: the short rig has no upperChest and
        // folds the SOMA Chest rotation into its neck's local rotation (section 10.2), so after the
        // round trip the SOMA Chest joint is back at rest and its descendants (the neck, head, eyes,
        // both shoulders and both arms, eighteen joints) sit where Spine2's orientation puts them.
        // The remaining eleven rotation joints (hips, spine, chest and the two leg chains) are
        // compared for position as well; the upper-body shift is measured separately below.
        var lost = new HashSet<HumanoidJoint>(SomaJointsLostOnTheShortRig);
        var positionJoints = rotationJoints.Where(j => !IsBelowAny(Soma, j, lost)).ToArray();
        Assert.Equal(11, positionJoints.Length);

        var rotationReport = ValidationMetrics.Compare(Soma, pose0, pose2, rotationJoints);
        var contact = ValidationMetrics.ContactHeightChanges(Soma, pose0, Soma, pose2);
        var report = ValidationMetrics.Compare(Soma, pose0, pose2, positionJoints).WithContact(contact);

        Assert.True(rotationReport.MaxRotationErrorDegrees <= bars.RotationDegrees, "round trip rotations: " + rotationReport.Describe());
        Assert.True(report.MaxRotationErrorDegrees <= bars.RotationDegrees, "round trip: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= bars.PositionMetres, "round trip: " + report.Describe());
        Assert.True(report.MaxBoneLengthDeviation <= bars.BoneLengthRatio, "round trip: " + report.Describe());
        Assert.Equal(4, contact.Count);
        Assert.True(report.MaxContactHeightChangeMetres <= bars.ContactMetres, "round trip contact: " + report.Describe());

        // The root round trip is the product of the two root scales: back to the original position.
        AssertMath.VectorNear(pose0.RootTranslation, pose2.RootTranslation, 1e-4f, "root translation after the round trip");

        // The documented loss, measured: the SOMA Chest rotation the short rig cannot carry moves
        // Neck1 (and its subtree) by |(W_new - W_orig) t(Neck1)|. With the 4 degree chest bend of the
        // test pose that is more than the 1 cm bar, which is why Neck1's position is not compared.
        var upperIndex = Soma.IndexOf(HumanoidJoint.UpperChest);
        var neck1Index = Soma.IndexOf(HumanoidJoint.Neck1);
        var world0 = Soma.WorldRotations(pose0);
        var world2 = Soma.WorldRotations(pose2);
        var lever = Soma.RestLocalPosition(neck1Index);
        var predictedNeck1Shift = Vector3.Distance(
            QuaternionMath.Rotate(lever, world0[upperIndex]),
            QuaternionMath.Rotate(lever, world2[upperIndex]));
        var measuredNeck1Shift = Vector3.Distance(Soma.JointPositions(pose0)[neck1Index], Soma.JointPositions(pose2)[neck1Index]);
        AssertMath.ValueNear(predictedNeck1Shift, measuredNeck1Shift, 1e-4, "Neck1 shift from the folded SOMA Chest rotation");
        Assert.True(predictedNeck1Shift > bars.PositionMetres, $"a 4 degree SOMA Chest bend shifts Neck1 by {predictedNeck1Shift:0.######} m, above the 1 cm bar");

        // The diagnostics name every joint the short rig cannot represent.
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.Jaw);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightHandThumbEnd);
        Assert.Contains(toA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
        Assert.Contains(fromA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
    }

    private static bool IsBelowAny(Skeleton skeleton, HumanoidJoint joint, HashSet<HumanoidJoint> semantics)
    {
        for (var ancestor = skeleton.ParentOf(skeleton.IndexOf(joint)); ancestor >= 0; ancestor = skeleton.ParentOf(ancestor))
        {
            if (semantics.Contains(skeleton.SemanticOf(ancestor)))
            {
                return true;
            }
        }

        return false;
    }

    [Fact]
    public void RoundTrip_SomaThroughHumanisDefault_IsExact_OnMappedJoints()
    {
        var pose = TestPoses.ModerateSomaPose();
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.DefaultSkeleton);
        var back = RetargetCore.Transfer(toVrm.Pose, TestRigs.DefaultSkeleton, Soma);

        // Every SOMA joint that the default rig has a bone for, except the interpolated Neck2 and the
        // jaw the default rig does not have (its rotation is dropped with a diagnostic).
        var compared = SomaAdapter.Definition.Joints.Select(j => j.Semantic)
            .Where(s => s != HumanoidJoint.Neck2 && s != HumanoidJoint.Jaw)
            .ToArray();
        var report = ValidationMetrics.Compare(Soma, pose, back.Pose, compared);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "SOMA -> default -> SOMA: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= ValidationBars.Default.PositionMetres, "SOMA -> default -> SOMA: " + report.Describe());
        Assert.True(report.MaxBoneLengthDeviation <= ValidationBars.Default.BoneLengthRatio, "SOMA -> default -> SOMA: " + report.Describe());
    }

    [Theory]
    [InlineData("humanis-default")]
    [InlineData("humanis-wick")]
    public void StaticPoseTransfer_Matches_WorldDeltas_And_BoneLengths(string fixture)
    {
        var target = fixture == "humanis-default" ? TestRigs.DefaultSkeleton : TestRigs.WickSkeleton;
        var pose = TestPoses.ModerateSomaPose();
        var sourceDeltas = Soma.WorldDeltas(pose);
        var result = RetargetCore.Transfer(pose, Soma, target);
        var targetDeltas = target.WorldDeltas(result.Pose);

        double maxDelta = 0.0;
        foreach (var (vrmSemantic, somaSemantic) in HumanoidMapping.VrmToSoma)
        {
            var targetIndex = target.IndexOf(vrmSemantic);
            if (targetIndex < 0)
            {
                continue;
            }

            var sourceIndex = Soma.IndexOf(somaSemantic);
            maxDelta = Math.Max(maxDelta, QuaternionMath.AngleBetweenDegrees(sourceDeltas[sourceIndex], targetDeltas[targetIndex]));
        }

        Assert.True(maxDelta <= ValidationBars.Default.RotationDegrees, $"static transfer to {fixture}: max world delta mismatch {maxDelta:0.######} deg");

        // Positions are the target rig's own forward kinematics: they must equal a fresh FK of the pose,
        // and the pose must preserve every target bone length (cross-rig absolute positions are not comparable).
        Assert.NotNull(result.Pose.JointPositions);
        var fresh = target.JointPositions(result.Pose);
        double maxPosition = 0.0;
        for (var i = 0; i < target.Count; i++)
        {
            maxPosition = Math.Max(maxPosition, Vector3.Distance(fresh[i], result.Pose.JointPositions![i]));
        }

        Assert.True(maxPosition <= 1e-6, $"forward kinematics consistency {maxPosition:0.######e+0} m");
        var boneDeviation = ValidationMetrics.MaxBoneLengthDeviation(target, result.Pose);
        Assert.True(boneDeviation <= ValidationBars.Default.BoneLengthRatio, $"bone length deviation {boneDeviation:0.######e+0}");
    }

    [Fact]
    public void ProportionStress_DefaultToWick_ScalesTheRoot_And_KeepsBoneLengths()
    {
        var def = TestRigs.DefaultSkeleton;
        var wick = TestRigs.WickSkeleton;
        var sigma = wick.HipHeight / def.HipHeight;

        var rest = def.RestPose();
        var displacement = new Vector3(0.24f, -0.05f, 0.12f);
        var pose = new Pose((Quaternion[])rest.LocalRotations.Clone(), rest.RootTranslation + displacement);
        var result = RetargetCore.Transfer(pose, def, wick);

        AssertMath.ValueNear(sigma, result.RootScale, 1e-5, "root scale");
        var expectedRoot = wick.RestPosition(wick.RootIndex) + displacement * sigma;
        AssertMath.VectorNear(expectedRoot, result.Pose.RootTranslation, 1e-5f, "scaled root translation");

        // The target stance is shorter: the hip height ratio is 0.62, not the body height ratio 0.83.
        AssertMath.ValueNear(0.6205, sigma, 1e-4, "default -> wick hip height ratio");
        AssertMath.ValueNear(0.8336, wick.Definition.Height / def.Definition.Height, 1e-4, "default -> wick body height ratio");

        var boneDeviation = ValidationMetrics.MaxBoneLengthDeviation(wick, result.Pose);
        Assert.True(boneDeviation <= ValidationBars.Default.BoneLengthRatio, $"bone length deviation {boneDeviation:0.######e+0}");

        // Every mapped world delta transfers exactly across the proportion change.
        var sourceDeltas = def.WorldDeltas(pose);
        var targetDeltas = wick.WorldDeltas(result.Pose);
        foreach (var (vrmSemantic, somaSemantic) in HumanoidMapping.VrmToSoma)
        {
            var targetIndex = wick.IndexOf(vrmSemantic);
            var sourceIndex = def.IndexOf(vrmSemantic);
            if (targetIndex < 0 || sourceIndex < 0)
            {
                continue;
            }

            var angle = QuaternionMath.AngleBetweenDegrees(sourceDeltas[sourceIndex], targetDeltas[targetIndex]);
            Assert.True(angle <= 1e-3, $"default -> wick world delta of {vrmSemantic} differs by {angle:0.######} deg");
        }
    }
}
