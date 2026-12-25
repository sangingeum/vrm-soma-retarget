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
        // Neck2 is interpolated on every VRM; the short rig has no upperChest, jaw, eyes or
        // fingers. Its chest carries SOMA Chest, so SOMA Spine2 is the folded joint (MATH 10.2).
        HumanoidJoint.Neck2,
        HumanoidJoint.Chest,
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

        // The world rotations of all 21 surviving joints are exact; SOMA Spine2 is the folded
        // joint (the short rig has no upperChest, and its chest carries the SOMA Chest delta,
        // section 10.2). Every joint position, Spine2's included, stays inside the bar: a lost
        // rotation moves only the joints below it, and the Spine2 fold moves them by the
        // 0.07594 m Spine2-to-Chest rest offset at the chest bend angle.
        var positionJoints = SomaAdapter.Definition.Joints.Select(j => j.Semantic).ToArray();
        Assert.Equal(30, positionJoints.Length);

        var rotationReport = ValidationMetrics.Compare(Soma, pose0, pose2, rotationJoints);
        var contact = ValidationMetrics.ContactHeightChanges(Soma, pose0, Soma, pose2);
        var report = ValidationMetrics.Compare(Soma, pose0, pose2, positionJoints).WithContact(contact);

        Assert.True(rotationReport.MaxRotationErrorDegrees <= bars.RotationDegrees, "round trip rotations: " + rotationReport.Describe());
        Assert.True(report.MaxPositionErrorMetres <= bars.PositionMetres, "round trip: " + report.Describe());
        Assert.True(report.MaxBoneLengthDeviation <= bars.BoneLengthRatio, "round trip: " + report.Describe());
        Assert.Equal(4, contact.Count);
        Assert.True(report.MaxContactHeightChangeMetres <= bars.ContactMetres, "round trip contact: " + report.Describe());

        // The root round trip is the product of the two root scales: back to the original position.
        AssertMath.VectorNear(pose0.RootTranslation, pose2.RootTranslation, 1e-4f, "root translation after the round trip");

        // The documented loss, measured: the SOMA Spine2 rotation is the joint the short rig
        // cannot carry (its chest carries SOMA Chest instead, section 10.2). After the round trip
        // Spine2's world orientation equals SOMA Chest's, an error equal to the chest bend
        // N_s(Chest); its own position is exact and SOMA Chest (0.07594 m above Spine2) shifts by
        // 2 L sin(alpha / 2), inside the 1 cm bar with the 4 degree bend of the test pose.
        var spine2Index = Soma.IndexOf(HumanoidJoint.Chest);
        var chestIndex = Soma.IndexOf(HumanoidJoint.UpperChest);
        var world0 = Soma.WorldRotations(pose0);
        var world2 = Soma.WorldRotations(pose2);
        var delta0 = Soma.WorldDeltas(pose0);
        var foldAngle = QuaternionMath.AngleBetweenDegrees(
            QuaternionMath.Multiply(QuaternionMath.Conjugate(delta0[spine2Index]), delta0[chestIndex]),
            Quaternion.Identity);
        var spine2Error = QuaternionMath.AngleBetweenDegrees(world0[spine2Index], world2[spine2Index]);
        AssertMath.ValueNear(foldAngle, spine2Error, 1e-3, "SOMA Spine2 round-trip rotation error equals N_s(Chest)");
        var lever = Soma.RestLocalPosition(chestIndex);
        var predictedChestShift = 2.0 * lever.Length() * Math.Sin(foldAngle * Math.PI / 180.0 / 2.0);
        var measuredChestShift = Vector3.Distance(Soma.JointPositions(pose0)[chestIndex], Soma.JointPositions(pose2)[chestIndex]);
        AssertMath.ValueNear(predictedChestShift, measuredChestShift, 1e-4, "SOMA Chest shift from the folded Spine2 rotation");
        Assert.True(measuredChestShift < bars.PositionMetres, $"a 4 degree Spine2 fold shifts SOMA Chest by {measuredChestShift:0.######} m, inside the 1 cm bar");

        // The diagnostics name every joint the short rig cannot represent: SOMA Spine2 is the
        // folded joint and SOMA Chest is carried by the VRM chest.
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.Chest);
        Assert.DoesNotContain(toB.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.Jaw);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightHandThumbEnd);
        Assert.Contains(toA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
        Assert.Contains(fromA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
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

            // A target with no upperChest carries SOMA Chest on its chest bone; SOMA Spine2 is
            // the folded joint (MATH section 6.3 step 3).
            var sourceIndex = vrmSemantic == HumanoidJoint.Chest && !target.Has(HumanoidJoint.UpperChest)
                ? Soma.IndexOf(HumanoidJoint.UpperChest)
                : Soma.IndexOf(somaSemantic);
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
            // On wick the chest takes the SOMA Chest delta (source upperChest); SOMA Spine2 folds.
            var sourceSemantic = vrmSemantic == HumanoidJoint.Chest && !wick.Has(HumanoidJoint.UpperChest)
                ? HumanoidJoint.UpperChest
                : vrmSemantic;
            var sourceIndex = def.IndexOf(sourceSemantic);
            if (targetIndex < 0 || sourceIndex < 0)
            {
                continue;
            }

            var angle = QuaternionMath.AngleBetweenDegrees(sourceDeltas[sourceIndex], targetDeltas[targetIndex]);
            Assert.True(angle <= 1e-3, $"default -> wick world delta of {vrmSemantic} differs by {angle:0.######} deg");
        }
    }
}
