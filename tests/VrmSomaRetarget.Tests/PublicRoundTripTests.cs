namespace VrmSomaRetarget.Tests;

/// <summary>
/// The test matrix of DESIGN section 5.4: the static pose transfer to every fixture, the
/// SOMA -> VRM A -> SOMA -> VRM B -> SOMA round trip with the section 4.5 bars, and the
/// proportion stress between the short and the tall public rigs.
/// </summary>
public class PublicRoundTripTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    private static readonly HumanoidJoint[] SomaJointsLostOnTheSeedSanRig =
    {
        // Neck2 is interpolated on every VRM; Seed-san has no upperChest, eyes or jaw (it has
        // all 30 finger bones, so the four finger end markers survive). Its chest carries SOMA
        // Chest, so SOMA Spine2 is the folded joint (MATH section 10.2).
        HumanoidJoint.Neck2,
        HumanoidJoint.Chest,
        HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye,
        HumanoidJoint.RightEye,
    };

    [Fact]
    public void RoundTrip_SomaThroughBothVrmFixtures_MeetsTheBars()
    {
        var bars = ValidationBars.Default;
        var soma0 = SomaAdapter.Encode(TestPoses.ModerateSomaPose());

        // SOMA -> VRM A (VRM1_Constraint_Twist_Sample, VRM 1.0, 54 bones)
        var toA = RetargetCore.Transfer(SomaAdapter.Decode(soma0), Soma, TestRigs.ConstraintTwistSkeleton);
        // VRM A -> SOMA
        var fromA = RetargetCore.Transfer(toA.Pose, TestRigs.ConstraintTwistSkeleton, Soma);
        var soma1 = SomaAdapter.Encode(fromA.Pose);
        // SOMA -> VRM B (Seed-san, VRM 1.0, 51 bones: no upperChest, no eyes)
        var toB = RetargetCore.Transfer(SomaAdapter.Decode(soma1), Soma, TestRigs.SeedSanSkeleton);
        // VRM B -> SOMA
        var fromB = RetargetCore.Transfer(toB.Pose, TestRigs.SeedSanSkeleton, Soma);
        var soma2 = SomaAdapter.Encode(fromB.Pose);

        var pose0 = SomaAdapter.Decode(soma0);
        var pose2 = SomaAdapter.Decode(soma2);
        var rotationJoints = HumanoidMapping.SomaJointSemantics.Where(j => !SomaJointsLostOnTheSeedSanRig.Contains(j)).ToArray();
        Assert.Equal(25, rotationJoints.Length);

        // The world rotations of all 25 surviving joints are exact; SOMA Spine2 is the folded
        // joint (Seed-san has no upperChest, and its chest carries the SOMA Chest delta, section
        // 10.2). Every joint position, Spine2's included, stays inside the bar: a lost rotation
        // moves only the joints below it, and the Spine2 fold moves them by the 0.07594 m
        // Spine2-to-Chest rest offset at the chest bend angle.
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

        // The documented loss, measured: the SOMA Spine2 rotation is the joint the sparse rig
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

        // The diagnostics name every joint Seed-san cannot represent: SOMA Spine2 is the folded
        // joint and SOMA Chest is carried by the VRM chest.
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.Chest);
        Assert.DoesNotContain(toB.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.Jaw);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightEye);
        Assert.DoesNotContain(toB.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightHandThumbEnd);
        Assert.Contains(toA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
        Assert.Contains(fromA.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
    }

    [Fact]
    public void RoundTrip_SomaThroughConstraintTwist_IsExact_OnMappedJoints()
    {
        var pose = TestPoses.ModerateSomaPose();
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.ConstraintTwistSkeleton);
        var back = RetargetCore.Transfer(toVrm.Pose, TestRigs.ConstraintTwistSkeleton, Soma);

        // Every SOMA joint that the complete VRM 1.0 fixture has a bone for, except the interpolated
        // Neck2 and the jaw it does not have (its rotation is dropped with a diagnostic).
        var compared = SomaAdapter.Definition.Joints.Select(j => j.Semantic)
            .Where(s => s != HumanoidJoint.Neck2 && s != HumanoidJoint.Jaw)
            .ToArray();
        var report = ValidationMetrics.Compare(Soma, pose, back.Pose, compared);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "SOMA -> ConstraintTwist -> SOMA: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= ValidationBars.Default.PositionMetres, "SOMA -> ConstraintTwist -> SOMA: " + report.Describe());
        Assert.True(report.MaxBoneLengthDeviation <= ValidationBars.Default.BoneLengthRatio, "SOMA -> ConstraintTwist -> SOMA: " + report.Describe());
    }

    [Theory]
    [InlineData("VRM1_Constraint_Twist_Sample.vrm")]
    [InlineData("Seed-san.vrm")]
    [InlineData("Sendagaya_Shibu.vrm")]
    [InlineData("Sakurada_Fumiriya.vrm")]
    [InlineData("Sendagaya_Shino.vrm")]
    public void StaticPoseTransfer_Matches_WorldDeltas_And_BoneLengths(string fixture)
    {
        var target = fixture switch
        {
            "VRM1_Constraint_Twist_Sample.vrm" => TestRigs.ConstraintTwistSkeleton,
            "Seed-san.vrm" => TestRigs.SeedSanSkeleton,
            "Sendagaya_Shibu.vrm" => TestRigs.ShibuSkeleton,
            "Sakurada_Fumiriya.vrm" => TestRigs.FumiriyaSkeleton,
            "Sendagaya_Shino.vrm" => TestRigs.ShinoSkeleton,
            _ => throw new ArgumentOutOfRangeException(nameof(fixture)),
        };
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
    public void ProportionStress_SeedSanToFumiriya_ScalesTheRoot_And_KeepsBoneLengths()
    {
        var shortRig = TestRigs.SeedSanSkeleton;
        var tallRig = TestRigs.FumiriyaSkeleton;
        var sigma = tallRig.HipHeight / shortRig.HipHeight;

        var rest = shortRig.RestPose();
        var displacement = new Vector3(0.24f, -0.05f, 0.12f);
        var pose = new Pose((Quaternion[])rest.LocalRotations.Clone(), rest.RootTranslation + displacement);
        var result = RetargetCore.Transfer(pose, shortRig, tallRig);

        AssertMath.ValueNear(sigma, result.RootScale, 1e-5, "root scale");
        var expectedRoot = tallRig.RestPosition(tallRig.RootIndex) + displacement * sigma;
        AssertMath.VectorNear(expectedRoot, result.Pose.RootTranslation, 1e-5f, "scaled root translation");

        // The target is much taller: the hip height ratio is 1.4418, not the body height ratio 1.2160.
        AssertMath.ValueNear(1.4418, sigma, 1e-4, "Seed-san -> Sakurada_Fumiriya hip height ratio");
        AssertMath.ValueNear(1.2160, tallRig.Definition.Height / shortRig.Definition.Height, 1e-4, "Seed-san -> Sakurada_Fumiriya body height ratio");

        var boneDeviation = ValidationMetrics.MaxBoneLengthDeviation(tallRig, result.Pose);
        Assert.True(boneDeviation <= ValidationBars.Default.BoneLengthRatio, $"bone length deviation {boneDeviation:0.######e+0}");

        // Every mapped world delta transfers exactly across the proportion change.
        var sourceDeltas = shortRig.WorldDeltas(pose);
        var targetDeltas = tallRig.WorldDeltas(result.Pose);
        foreach (var (vrmSemantic, somaSemantic) in HumanoidMapping.VrmToSoma)
        {
            var targetIndex = tallRig.IndexOf(vrmSemantic);
            var sourceIndex = shortRig.IndexOf(vrmSemantic);
            if (targetIndex < 0 || sourceIndex < 0)
            {
                continue;
            }

            var angle = QuaternionMath.AngleBetweenDegrees(sourceDeltas[sourceIndex], targetDeltas[targetIndex]);
            Assert.True(angle <= 1e-3, $"Seed-san -> Sakurada_Fumiriya world delta of {vrmSemantic} differs by {angle:0.######} deg");
        }
    }
}
