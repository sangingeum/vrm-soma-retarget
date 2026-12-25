namespace VrmSomaRetarget.Tests;

/// <summary>
/// T3, T4, T5, T7 and T8 of the implementation contract: the rest-pose identity, the worked
/// pose of Appendix C, the transfer invariant and convention, the SOMA round trip with the
/// Neck2 loss, the spine fold and the proportion numbers.
/// </summary>
public class PublicRetargetTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    [Fact]
    public void T3_RestPose_Identity_ConstraintTwist()
    {
        var vrm = TestRigs.ConstraintTwistSkeleton;
        var rest = vrm.RestPose();
        var toSoma = RetargetCore.Transfer(rest, vrm, Soma);
        var somaRest = SomaAdapter.Encode(Soma.RestPose());
        var soma = SomaAdapter.Encode(toSoma.Pose);

        double maxSomaAngle = 0.0;
        for (var j = 0; j < 30; j++)
        {
            maxSomaAngle = Math.Max(maxSomaAngle, QuaternionMath.AngleBetweenDegrees(somaRest.GlobalRotations[j], soma.GlobalRotations[j]));
            AssertMath.VectorNear(Soma.RestPosition(j), soma.Positions[j], 1e-5f, $"SOMA rest position {SomaAdapter.JointNames[j]}");
        }

        Assert.True(maxSomaAngle <= 1e-3, $"SOMA rest 6D differs from the SOMA rest pose by {maxSomaAngle:0.######} deg");
        AssertRotb6DRestValues(soma);

        var back = RetargetCore.Transfer(toSoma.Pose, Soma, vrm);
        var report = ValidationMetrics.Compare(vrm, rest, back.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "rest -> SOMA -> rest: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-6, "rest -> SOMA -> rest: " + report.Describe());
    }

    [Fact]
    public void T3_RestPose_Identity_SeedSan()
    {
        var vrm = TestRigs.SeedSanSkeleton;
        var rest = vrm.RestPose();
        var toSoma = RetargetCore.Transfer(rest, vrm, Soma);
        var somaRest = SomaAdapter.Encode(Soma.RestPose());
        var soma = SomaAdapter.Encode(toSoma.Pose);

        double maxSomaAngle = 0.0;
        for (var j = 0; j < 30; j++)
        {
            maxSomaAngle = Math.Max(maxSomaAngle, QuaternionMath.AngleBetweenDegrees(somaRest.GlobalRotations[j], soma.GlobalRotations[j]));
        }

        Assert.True(maxSomaAngle <= 1e-3, $"Seed-san rest -> SOMA: max rotation difference {maxSomaAngle:0.######} deg");

        var back = RetargetCore.Transfer(toSoma.Pose, Soma, vrm);
        var report = ValidationMetrics.Compare(vrm, rest, back.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "Seed-san rest -> SOMA -> Seed-san rest: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-6, "Seed-san rest -> SOMA -> Seed-san rest: " + report.Describe());

        // Seed-san has no upperChest, eyes or jaw (it does have all 30 finger bones): those four
        // SOMA joints have no VRM bone and rest on the SOMA rest pose; the four finger end markers
        // map to the distal bones and therefore also rest.
        foreach (var index in new[] { 3, 7, 8, 9, 14, 15, 20, 21 })
        {
            Assert.True(soma.GlobalRotations[index].Equals(somaRest.GlobalRotations[index]) || QuaternionMath.AngleBetweenDegrees(soma.GlobalRotations[index], somaRest.GlobalRotations[index]) <= 1e-3);
        }
    }

    private static void AssertRotb6DRestValues(SomaPose soma)
    {
        var rot6d = SomaAdapter.ToRotation6D(soma);
        foreach (var (joint, printed) in ProducerTpose.Rotation6DByJoint)
        {
            for (var k = 0; k < 6; k++)
            {
                AssertMath.ValueNear(printed[k], rot6d[joint * 6 + k], 1e-4, $"rest rot6d[{joint}][{k}]");
            }
        }
    }

    [Fact]
    public void T4_WorkedPose_Reproduces_AppendixC_Public()
    {
        var vrm = TestRigs.ConstraintTwistSkeleton;
        var pose = TestPoses.WorkedVrmPose(vrm);

        var vrmWorld = vrm.WorldRotations(pose);
        var vrmPositions = vrm.JointPositions(pose);
        var vrmDeltas = vrm.WorldDeltas(pose);
        AssertMath.QuaternionNear(new Quaternion(0f, 0f, -0.38268f, 0.92388f), vrmDeltas[vrm.IndexOf(HumanoidJoint.LeftUpperArm)], 1e-4f, "Delta_v(leftUpperArm) = Rz(-45)");
        AssertMath.QuaternionNear(AppendixCPublic.DeltaForearm, vrmDeltas[vrm.IndexOf(HumanoidJoint.LeftLowerArm)], 1e-4f, "Delta_v(leftLowerArm) = Rz(-45) Ry(-90)");
        AssertMath.QuaternionNear(AppendixCPublic.DeltaForearm, vrmDeltas[vrm.IndexOf(HumanoidJoint.LeftHand)], 1e-4f, "Delta_v(leftHand)");

        foreach (var row in AppendixCPublic.Vrm)
        {
            var index = vrm.IndexOf(row.Joint);
            AssertMath.QuaternionNear(row.World, vrmWorld[index], 1e-4f, $"VRM Wm of {row.Joint}");
            AssertMath.VectorNear(row.Position, vrmPositions[index], 1e-4f, $"VRM P of {row.Joint}");
            AssertMath.QuaternionNear(row.Delta, vrmDeltas[index], 1e-4f, $"VRM Delta of {row.Joint}");
        }

        var result = RetargetCore.Transfer(pose, vrm, Soma);
        var soma = SomaAdapter.Encode(result.Pose);
        var rot6D = SomaAdapter.ToRotation6D(soma);
        var somaDeltas = Soma.WorldDeltas(result.Pose);

        foreach (var row in AppendixCPublic.Soma)
        {
            var name = SomaAdapter.JointNames[row.SomaIndex];
            AssertMath.QuaternionNear(row.Delta, somaDeltas[row.SomaIndex], 1e-4f, $"SOMA Delta of {name}");
            AssertMath.QuaternionNear(row.World, soma.GlobalRotations[row.SomaIndex], 1e-4f, $"SOMA Wm of {name}");
            AssertMath.VectorNear(row.Position, soma.Positions[row.SomaIndex], 1e-4f, $"SOMA P of {name}");
            for (var k = 0; k < 6; k++)
            {
                AssertMath.ValueNear(row.Rotation6D[k], rot6D[row.SomaIndex * 6 + k], 1e-4, $"SOMA rot6d of {name}[{k}]");
            }
        }
    }

    [Fact]
    public void T5a_Transfer_Copies_TheWorldDelta_On_EveryMappedJoint()
    {
        var vrm = TestRigs.ConstraintTwistSkeleton;
        foreach (var pose in new[] { TestPoses.WorkedVrmPose(vrm), TestPoses.ModerateVrmPose(vrm) })
        {
            var sourceDeltas = vrm.WorldDeltas(pose);
            var result = RetargetCore.Transfer(pose, vrm, Soma);
            var targetDeltas = Soma.WorldDeltas(result.Pose);
            double max = 0.0;
            foreach (var (vrmSemantic, somaSemantic) in HumanoidMapping.VrmToSoma)
            {
                var sourceIndex = vrm.IndexOf(vrmSemantic);
                var targetIndex = Soma.IndexOf(somaSemantic);
                if (sourceIndex < 0)
                {
                    continue;
                }

                max = Math.Max(max, QuaternionMath.AngleBetweenDegrees(sourceDeltas[sourceIndex], targetDeltas[targetIndex]));
            }

            Assert.True(max <= 1e-3, $"max world delta mismatch {max:0.######} deg");
        }
    }

    [Fact]
    public void T5b_Transfer_Uses_TheWorldDelta_Not_TheLocalAxisForm()
    {
        // Single root bone: source rest identity, source local Rx(90); target rest Rz(90).
        // The correct transfer gives A_t = Rx(90) Rz(90) (world delta Rx(90)); the bone-local
        // product (E13 of MATH section 5.4) would give Rz(90) Rx(90), 90 degrees away.
        var source = new Skeleton(new SkeletonDefinition(
            "source", new[] { new JointDefinition(HumanoidJoint.Hips, -1, Vector3.Zero, Quaternion.Identity) }, 0, 1f));
        var target = new Skeleton(new SkeletonDefinition(
            "target", new[] { new JointDefinition(HumanoidJoint.Hips, -1, Vector3.Zero, TestPoses.Z(90f)) }, 0, 1f));

        var sourcePose = new Pose(new[] { TestPoses.X(90f) }, Vector3.Zero);
        var result = RetargetCore.Transfer(sourcePose, source, target);

        var expected = TestPoses.Mul(TestPoses.X(90f), TestPoses.Z(90f));
        AssertMath.QuaternionNear(expected, result.Pose.LocalRotations[0], 1e-4f, "A_t = Rx(90) Rz(90)");
        AssertMath.QuaternionNear(TestPoses.X(90f), target.WorldDeltas(result.Pose)[0], 1e-4f, "Delta_t = Rx(90)");

        var localForm = TestPoses.Mul(TestPoses.Z(90f), TestPoses.X(90f));
        Assert.True(QuaternionMath.AngleBetweenDegrees(result.Pose.LocalRotations[0], localForm) > 80.0, "the local-axis form must differ from the world-delta form here");
    }

    [Fact]
    public void T5c_WhenRestsCoincide_TheWorldDeltaForm_Equals_TheLocalForm()
    {
        // Two skeletons with identical rest orientations: O_s = O_t, so (E12) and (E13) agree.
        var definition = new SkeletonDefinition("same-rest", new[]
        {
            new JointDefinition(HumanoidJoint.Hips, -1, new Vector3(0f, 1f, 0f), TestPoses.Mul(TestPoses.Y(20f), TestPoses.X(30f))),
            new JointDefinition(HumanoidJoint.Spine, 0, new Vector3(0f, 0.2f, 0f), TestPoses.X(15f)),
            new JointDefinition(HumanoidJoint.Head, 1, new Vector3(0f, 0.3f, 0f), TestPoses.Z(-25f)),
        }, 0, 1.6f);
        var skeleton = new Skeleton(definition);
        var pose = skeleton.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Hips] = TestPoses.Y(10f),
            [HumanoidJoint.Spine] = TestPoses.X(20f),
            [HumanoidJoint.Head] = TestPoses.Mul(TestPoses.Z(15f), TestPoses.X(25f)),
        });

        var result = RetargetCore.Transfer(pose, skeleton, skeleton);
        double max = 0.0;
        for (var i = 0; i < skeleton.Count; i++)
        {
            var parent = skeleton.ParentOf(i);
            var localSource = skeleton.RestLocalRotation(i);
            var localTarget = skeleton.RestLocalRotation(i);
            // (E13): A_t = L_t L_s^-1 A_s.
            var localForm = QuaternionMath.Multiply(QuaternionMath.Multiply(localTarget, QuaternionMath.Conjugate(localSource)), pose.LocalRotations[i]);
            max = Math.Max(max, QuaternionMath.AngleBetweenDegrees(localForm, result.Pose.LocalRotations[i]));
        }

        Assert.True(max <= 1e-3, $"E12 vs E13 on identical rests: max difference {max:0.######} deg");
    }

    [Fact]
    public void T7_VrmToSomaToVrm_On_TheWorkedPose_IsExact()
    {
        var vrm = TestRigs.ConstraintTwistSkeleton;
        var pose = TestPoses.WorkedVrmPose(vrm);
        var toSoma = RetargetCore.Transfer(pose, vrm, Soma);
        var back = RetargetCore.Transfer(toSoma.Pose, Soma, vrm);

        var report = ValidationMetrics.Compare(vrm, pose, back.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "VRM -> SOMA -> VRM: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-6, "VRM -> SOMA -> VRM: " + report.Describe());
        Assert.True(report.MaxBoneLengthDeviation <= 1e-4, "VRM -> SOMA -> VRM: " + report.Describe());

        // The VRM-only finger bones are at rest after the round trip.
        var index = vrm.IndexOf(HumanoidJoint.LeftIndexProximal);
        AssertMath.QuaternionNear(vrm.RestLocalRotation(index), back.Pose.LocalRotations[index], 1e-5f, "VRM-only finger at rest");
    }

    [Fact]
    public void T7_SomaToVrmToSoma_Keeps_MappedRotations_And_Reports_TheNeck2Loss()
    {
        var pose = TestPoses.ModerateSomaPose();
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.ConstraintTwistSkeleton);
        var back = RetargetCore.Transfer(toVrm.Pose, TestRigs.ConstraintTwistSkeleton, Soma);

        var originalWorld = Soma.WorldRotations(pose);
        var backWorld = Soma.WorldRotations(back.Pose);
        double maxRotation = 0.0, headPosition = 0.0;
        for (var j = 0; j < 30; j++)
        {
            var semantic = SomaAdapter.Definition.Joints[j].Semantic;
            if (semantic == HumanoidJoint.Neck2)
            {
                continue;
            }

            // Neither fixture has a jaw: the SOMA Jaw rotation is dropped with a diagnostic
            // (section 10.4), so its world orientation becomes the head's delta.
            if (semantic == HumanoidJoint.Jaw)
            {
                continue;
            }

            maxRotation = Math.Max(maxRotation, QuaternionMath.AngleBetweenDegrees(originalWorld[j], backWorld[j]));
        }

        Assert.True(maxRotation <= 1e-3, $"SOMA -> VRM -> SOMA mapped world rotations differ by {maxRotation:0.######} deg");

        // Head world rotation exact; its position shifts by the Neck2 interpolation only.
        var headIndex = Soma.IndexOf(HumanoidJoint.Head);
        var neck2Index = Soma.IndexOf(HumanoidJoint.Neck2);
        Assert.True(QuaternionMath.AngleBetweenDegrees(originalWorld[headIndex], backWorld[headIndex]) <= 1e-3, "head world rotation");
        var positionsBefore = Soma.JointPositions(pose);
        var positionsAfter = Soma.JointPositions(back.Pose);
        headPosition = Vector3.Distance(positionsBefore[headIndex], positionsAfter[headIndex]);

        // The Neck2 local rotation change equals the angle between the original and the half split.
        var deltaOriginal = Soma.WorldDeltas(pose);
        var normalizedNeck2 = QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaOriginal[Soma.ParentOf(neck2Index)]), deltaOriginal[neck2Index]);
        var normalizedHead = QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaOriginal[neck2Index]), deltaOriginal[headIndex]);
        var expectedChange = QuaternionMath.AngleBetweenDegrees(normalizedNeck2, QuaternionMath.SlerpHalf(QuaternionMath.Multiply(normalizedNeck2, normalizedHead)));

        var deltaBack = Soma.WorldDeltas(back.Pose);
        var normalizedNeck2Back = QuaternionMath.Multiply(QuaternionMath.Conjugate(deltaBack[Soma.ParentOf(neck2Index)]), deltaBack[neck2Index]);
        var measuredChange = QuaternionMath.AngleBetweenDegrees(normalizedNeck2, normalizedNeck2Back);
        AssertMath.ValueNear(expectedChange, measuredChange, 1e-3, "Neck2 local rotation change vs the half-split formula");
        Assert.True(measuredChange > 0.05, $"the moderate pose should exercise a non-zero Neck2 change, got {measuredChange:0.######} deg");

        // Head position error: |(W_back - W_orig) t(Head)|, bounded by 2 L sin(alpha / 2).
        var lever = Soma.RestLocalPosition(headIndex);
        var exactPrediction = Vector3.Distance(QuaternionMath.Rotate(lever, originalWorld[neck2Index]), QuaternionMath.Rotate(lever, backWorld[neck2Index]));
        var bound = 2.0 * lever.Length() * Math.Sin(measuredChange * Math.PI / 180.0 / 2.0);
        AssertMath.ValueNear(exactPrediction, headPosition, 1e-5, "head position error vs the rotation prediction");
        Assert.True(headPosition <= bound + 1e-6, $"head position error {headPosition:0.######} m exceeds the 2 L sin(alpha/2) bound {bound:0.######}");
        Assert.True(headPosition <= ValidationBars.Default.PositionMetres, $"head position error {headPosition:0.######} m exceeds the 1 cm bar");
    }

    [Fact]
    public void T7_AHeadNod_WithTheRestSplit_Loses_TheNeck2Rotation_But_Keeps_TheHeadInPlace()
    {
        // 15 degree nod with Neck2 = I: alpha = 7.5 deg, head shift 2 L sin(alpha/2) = 8.4 mm (< 1 cm).
        var pose = TestPoses.HeadNodSomaPose(15f);
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.ConstraintTwistSkeleton);
        var back = RetargetCore.Transfer(toVrm.Pose, TestRigs.ConstraintTwistSkeleton, Soma);
        var positionsBefore = Soma.JointPositions(pose);
        var positionsAfter = Soma.JointPositions(back.Pose);
        var headIndex = Soma.IndexOf(HumanoidJoint.Head);
        var error = Vector3.Distance(positionsBefore[headIndex], positionsAfter[headIndex]);
        var lever = Soma.RestLocalPosition(headIndex).Length();
        var predicted = 2.0 * lever * Math.Sin(7.5 * Math.PI / 180.0 / 2.0);
        AssertMath.ValueNear(predicted, error, 1e-4, "head shift for a 15 degree nod");
        Assert.True(error <= ValidationBars.Default.PositionMetres, $"head shift {error:0.######} m exceeds the 1 cm bar");
    }

    [Fact]
    public void T7_TheWorstCase_HeadNod_Exceeds_TheCentimetreBar_As_Documented()
    {
        // MATH section 10.1: a 60 degree nod with Neck2 = I moves the Head joint 2 L sin(15 deg) = 3.33 cm.
        // This is a property of the 30-joint layout, not an implementation error; the test pins the number.
        var pose = TestPoses.HeadNodSomaPose(60f);
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.ConstraintTwistSkeleton);
        var back = RetargetCore.Transfer(toVrm.Pose, TestRigs.ConstraintTwistSkeleton, Soma);
        var headIndex = Soma.IndexOf(HumanoidJoint.Head);
        var error = Vector3.Distance(Soma.JointPositions(pose)[headIndex], Soma.JointPositions(back.Pose)[headIndex]);
        var lever = Soma.RestLocalPosition(headIndex).Length();
        AssertMath.ValueNear(2.0 * lever * Math.Sin(15.0 * Math.PI / 180.0), error, 2e-4, "head shift for a 60 degree nod");
        Assert.True(error > ValidationBars.Default.PositionMetres, "the documented 60 degree nod shift is above the 1 cm bar");
    }

    [Fact]
    public void T7_Jaw_IsDropped_With_ADiagnostic_When_TheVrmHasNoJaw()
    {
        var pose = TestPoses.ModerateSomaPose();
        var toVrm = RetargetCore.Transfer(pose, Soma, TestRigs.ConstraintTwistSkeleton);
        Assert.Contains(toVrm.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.Jaw && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(toVrm.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
        Assert.DoesNotContain(toVrm.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftHandThumbEnd);
    }

    [Fact]
    public void T7_SeedSanFold_Puts_SomaChest_On_TheVrmChest_And_Folds_Spine2_Into_Its_LocalRotation()
    {
        var seed = TestRigs.SeedSanSkeleton;
        var pose = TestPoses.ModerateSomaPose();
        var sourceDeltas = Soma.WorldDeltas(pose);
        var result = RetargetCore.Transfer(pose, Soma, seed);
        var targetDeltas = seed.WorldDeltas(result.Pose);

        // chest = SOMA Chest, neck = SOMA Neck1, head = SOMA Head: all exact. The ribcage follows
        // the SOMA Chest joint, so its lag is zero.
        AssertAnglesMatch(sourceDeltas, targetDeltas, Soma.IndexOf(HumanoidJoint.UpperChest), seed.IndexOf(HumanoidJoint.Chest), 1e-3, "Chest <-> chest");
        AssertAnglesMatch(sourceDeltas, targetDeltas, Soma.IndexOf(HumanoidJoint.Neck1), seed.IndexOf(HumanoidJoint.Neck), 1e-3, "Neck1 <-> neck");
        AssertAnglesMatch(sourceDeltas, targetDeltas, Soma.IndexOf(HumanoidJoint.Head), seed.IndexOf(HumanoidJoint.Head), 1e-3, "Head <-> head");

        // The missing SOMA Spine2 rotation sits in the VRM chest's normalised local rotation:
        // N_v(chest) = N_s(Spine2) * N_s(Chest).
        var spineIndex = seed.IndexOf(HumanoidJoint.Spine);
        var chestIndex = seed.IndexOf(HumanoidJoint.Chest);
        var chestNormalized = QuaternionMath.Multiply(QuaternionMath.Conjugate(targetDeltas[spineIndex]), targetDeltas[chestIndex]);
        var somaSpine2Normalized = QuaternionMath.Multiply(QuaternionMath.Conjugate(sourceDeltas[Soma.IndexOf(HumanoidJoint.Spine)]), sourceDeltas[Soma.IndexOf(HumanoidJoint.Chest)]);
        var somaChestNormalized = QuaternionMath.Multiply(QuaternionMath.Conjugate(sourceDeltas[Soma.IndexOf(HumanoidJoint.Chest)]), sourceDeltas[Soma.IndexOf(HumanoidJoint.UpperChest)]);
        AssertMath.QuaternionNear(QuaternionMath.Multiply(somaSpine2Normalized, somaChestNormalized), chestNormalized, 1e-4f, "N_v(chest) = N_s(Spine2) N_s(Chest)");

        // The neck's local rotation is now just the SOMA Neck1 rotation.
        var neckIndex = seed.IndexOf(HumanoidJoint.Neck);
        var neckNormalized = QuaternionMath.Multiply(QuaternionMath.Conjugate(targetDeltas[chestIndex]), targetDeltas[neckIndex]);
        var somaNeck1Normalized = QuaternionMath.Multiply(QuaternionMath.Conjugate(sourceDeltas[Soma.IndexOf(HumanoidJoint.UpperChest)]), sourceDeltas[Soma.IndexOf(HumanoidJoint.Neck1)]);
        AssertMath.QuaternionNear(somaNeck1Normalized, neckNormalized, 1e-4f, "N_v(neck) = N_s(Neck1)");

        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.Chest);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.FoldedJoint && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.Jaw);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightEye);
        Assert.DoesNotContain(result.Diagnostics, d => d.Code == DiagnosticCodes.DroppedJoint && d.Joint == HumanoidJoint.RightHandMiddleEnd);
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.InterpolatedJoint && d.Joint == HumanoidJoint.Neck2);
    }

    [Fact]
    public void VrmOnly_FingerBones_Are_CarriedAtRest_And_TheDistals_CarryTheEndMarkers()
    {
        var vrm = TestRigs.ConstraintTwistSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        var result = RetargetCore.Transfer(pose, vrm, Soma);
        var sourceDeltas = vrm.WorldDeltas(pose);
        var targetDeltas = Soma.WorldDeltas(result.Pose);
        AssertAnglesMatch(sourceDeltas, targetDeltas, vrm.IndexOf(HumanoidJoint.LeftThumbDistal), Soma.IndexOf(HumanoidJoint.LeftHandThumbEnd), 1e-3, "leftThumbDistal <-> LeftHandThumbEnd");
        AssertAnglesMatch(sourceDeltas, targetDeltas, vrm.IndexOf(HumanoidJoint.LeftMiddleDistal), Soma.IndexOf(HumanoidJoint.LeftHandMiddleEnd), 1e-3, "leftMiddleDistal <-> LeftHandMiddleEnd");
        Assert.Contains(result.Diagnostics, d => d.Code == DiagnosticCodes.TargetOnlyJointAtRest && d.Joint is null && d.Message.Contains("VRM-only", StringComparison.Ordinal));
    }

    [Fact]
    public void T8_Proportions_RootScaling_And_SegmentRatios()
    {
        // Seed-san (VRM 1.0, 1.58014 m) is the short rig; Sakurada_Fumiriya (VRM 0.x, 1.9214 m)
        // is the tall rig: the two public fixtures with the largest proportion contrast.
        var shortRig = TestRigs.SeedSanSkeleton;
        var tallRig = TestRigs.FumiriyaSkeleton;

        AssertMath.ValueNear(1.256945, Soma.HipHeight / shortRig.HipHeight, 1e-4, "sigma Seed-san -> SOMA");
        AssertMath.ValueNear(0.871802, Soma.HipHeight / tallRig.HipHeight, 1e-4, "sigma Fumiriya -> SOMA");
        AssertMath.ValueNear(1.44178, tallRig.HipHeight / shortRig.HipHeight, 1e-4, "sigma Seed-san -> Fumiriya");

        // Height-ratio scaling would leave the limbs wrong: SOMA height 1.75894 to HeadEnd.
        var heightRatioSeed = SomaAdapter.ReferenceHeight / shortRig.Definition.Height;
        var heightRatioTall = SomaAdapter.ReferenceHeight / tallRig.Definition.Height;
        AssertMath.ValueNear(1.113156, heightRatioSeed, 1e-4, "height ratio Seed-san -> SOMA");
        AssertMath.ValueNear(0.915448, heightRatioTall, 1e-4, "height ratio Fumiriya -> SOMA");

        var somaLeg = Soma.BoneLength(Soma.IndexOf(HumanoidJoint.LeftLowerLeg)) + Soma.BoneLength(Soma.IndexOf(HumanoidJoint.LeftFoot));
        var somaArm = Soma.BoneLength(Soma.IndexOf(HumanoidJoint.LeftLowerArm)) + Soma.BoneLength(Soma.IndexOf(HumanoidJoint.LeftHand));
        AssertMath.ValueNear(0.85528, somaLeg, 1e-4, "SOMA leg");
        AssertMath.ValueNear(0.55833, somaArm, 1e-4, "SOMA arm");

        var seedLeg = shortRig.BoneLength(shortRig.IndexOf(HumanoidJoint.LeftLowerLeg)) + shortRig.BoneLength(shortRig.IndexOf(HumanoidJoint.LeftFoot));
        var seedArm = shortRig.BoneLength(shortRig.IndexOf(HumanoidJoint.LeftLowerArm)) + shortRig.BoneLength(shortRig.IndexOf(HumanoidJoint.LeftHand));
        var tallLeg = tallRig.BoneLength(tallRig.IndexOf(HumanoidJoint.LeftLowerLeg)) + tallRig.BoneLength(tallRig.IndexOf(HumanoidJoint.LeftFoot));
        var tallArm = tallRig.BoneLength(tallRig.IndexOf(HumanoidJoint.LeftLowerArm)) + tallRig.BoneLength(tallRig.IndexOf(HumanoidJoint.LeftHand));

        AssertMath.ValueNear(-0.049, heightRatioSeed * seedLeg / somaLeg - 1.0, 0.002, "Seed-san leg shortfall under height scaling");
        AssertMath.ValueNear(-0.053, heightRatioSeed * seedArm / somaArm - 1.0, 0.002, "Seed-san arm shortfall under height scaling");
        AssertMath.ValueNear(0.053, heightRatioTall * tallLeg / somaLeg - 1.0, 0.002, "Fumiriya leg excess under height scaling");
        AssertMath.ValueNear(-0.231, heightRatioTall * tallArm / somaArm - 1.0, 0.002, "Fumiriya arm shortfall under height scaling");

        // Segment ratios Seed-san -> SOMA.
        AssertMath.ValueNear(1.26227, Soma.LimbLengthRatio(shortRig, HumanoidJoint.LeftLowerLeg), 1e-4, "thigh ratio");
        AssertMath.ValueNear(1.08984, Soma.LimbLengthRatio(shortRig, HumanoidJoint.LeftFoot), 1e-4, "shin ratio");
        AssertMath.ValueNear(1.12670, Soma.LimbLengthRatio(shortRig, HumanoidJoint.LeftLowerArm), 1e-4, "upper arm ratio");
        AssertMath.ValueNear(1.23186, Soma.LimbLengthRatio(shortRig, HumanoidJoint.LeftHand), 1e-4, "forearm ratio");

        // A 0.30 m root displacement on the tall VRM 0.x rig maps to 0.26154 m on SOMA; the rest hips height maps to 1.0 m (producer T-pose).
        var tallRest = tallRig.RestPose();
        var moved = new Pose((Quaternion[])tallRest.LocalRotations.Clone(), tallRest.RootTranslation + new Vector3(0.30f, 0f, 0f));
        var toSoma = RetargetCore.Transfer(moved, tallRig, Soma);
        var displacement = toSoma.Pose.RootTranslation - Soma.RestPosition(Soma.RootIndex);
        AssertMath.VectorNear(new Vector3(0.26154f, 0f, 0f), displacement, 1e-3f, "Fumiriya root displacement on SOMA");
        AssertMath.ValueNear(Soma.RestPosition(Soma.RootIndex).Y, toSoma.Pose.RootTranslation.Y, 1e-4, "SOMA rest hips height");
        AssertMath.ValueNear(0.871802, toSoma.RootScale, 1e-4, "reported root scale");

        var restToSoma = RetargetCore.Transfer(tallRest, tallRig, Soma);
        AssertMath.ValueNear(1.0, restToSoma.Pose.RootTranslation.Y, 1e-4, "rest hip height maps to the SOMA rest height");
    }

    private static void AssertAnglesMatch(Quaternion[] source, Quaternion[] target, int sourceIndex, int targetIndex, double toleranceDegrees, string what)
    {
        var angle = QuaternionMath.AngleBetweenDegrees(source[sourceIndex], target[targetIndex]);
        Assert.True(angle <= toleranceDegrees, $"{what}: world delta mismatch {angle:0.######} deg");
    }
}
