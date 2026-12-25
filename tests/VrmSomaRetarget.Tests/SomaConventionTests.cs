namespace VrmSomaRetarget.Tests;

/// <summary>
/// W4 of the review: the explicit SOMA rest reference (producer T-pose default, SOMA-X v0.2.0
/// selectable) and rotation convention (absolute vs T-pose-relative), plus the real Kimodo NPZ
/// frame that confirms the T-pose-relative convention.
/// </summary>
public class SomaConventionTests
{
    [Fact]
    public void RestReference_DefaultsToProducerTpose_WithTheDocumentedShinTilt()
    {
        Assert.Equal(SomaRestReference.ProducerTpose, SomaAdapter.DefaultRestReference);
        Assert.Equal(SomaRotationConvention.Absolute, SomaAdapter.DefaultRotationConvention);
        Assert.Same(SomaAdapter.GetSkeleton(SomaRestReference.ProducerTpose), SomaAdapter.Skeleton);
        Assert.Same(SomaAdapter.GetDefinition(SomaRestReference.ProducerTpose), SomaAdapter.Definition);

        var producer = SomaAdapter.Skeleton;
        var somaX = SomaAdapter.GetSkeleton(SomaRestReference.SomaXv020);
        AssertMath.ValueNear(1.0, producer.HipHeight, 1e-5, "producer hips height");
        AssertMath.ValueNear(1.01282, somaX.HipHeight, 1e-5, "SOMA-X hips height");
        AssertMath.ValueNear(1.75894, producer.Definition.Height, 1e-5, "producer HeadEnd height");
        AssertMath.ValueNear(1.7717, somaX.Definition.Height, 1e-5, "SOMA-X HeadEnd height");

        // Shin tilt: foot behind knee is negative. The producer T-pose is 4.72 degrees back.
        AssertMath.ValueNear(-4.722, ShinTiltDegrees(producer, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot), 0.01, "producer left shin tilt");
        AssertMath.ValueNear(0.0, ShinTiltDegrees(somaX, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot), 1e-4, "SOMA-X left shin tilt");
        AssertMath.ValueNear(-1.065, ShinTiltDegrees(producer, HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg), 0.01, "producer left thigh tilt");

        // Rest orientations differ at the shins by the shin tilt and at the legs by the thigh tilt.
        AssertMath.ValueNear(4.722, QuaternionMath.AngleBetweenDegrees(producer.RestWorldRotation(23), somaX.RestWorldRotation(23)), 0.01, "LeftShin rest orientation difference");
        AssertMath.ValueNear(1.065, QuaternionMath.AngleBetweenDegrees(producer.RestWorldRotation(22), somaX.RestWorldRotation(22)), 0.01, "LeftLeg rest orientation difference");
        Assert.True(QuaternionMath.AngleBetweenDegrees(producer.RestWorldRotation(11), somaX.RestWorldRotation(11)) <= 0.01, "LeftArm rest orientations agree");

        // Bone lengths match to 0.0084 mm except the two middle-finger end markers (0.17 mm).
        for (var j = 1; j < 30; j++)
        {
            var difference = Math.Abs(producer.BoneLength(j) - somaX.BoneLength(j));
            var isMiddleEnd = SomaAdapter.JointNames[j] is "LeftHandMiddleEnd" or "RightHandMiddleEnd";
            Assert.True(
                difference <= (isMiddleEnd ? 2e-4 : 1e-5),
                $"{SomaAdapter.JointNames[j]}: bone length difference {difference * 1000:0.####} mm");
        }
    }

    [Fact]
    public void RestReferenceSwitch_OnOnePose_ShiftsByTheDocumentedRestDifference()
    {
        var somaX = SomaAdapter.GetSkeleton(SomaRestReference.SomaXv020);
        var producer = SomaAdapter.Skeleton;

        // One absolute pose authored on the SOMA-X skeleton, decoded against both references.
        var poseX = TestPoses.ModerateSomaPose(somaX);
        var absolute = SomaAdapter.Encode(poseX, SomaRotationConvention.Absolute, SomaRestReference.SomaXv020);
        var decodedX = SomaAdapter.Decode(absolute, SomaRotationConvention.Absolute, SomaRestReference.SomaXv020, out var diagnosticsX);
        var decodedP = SomaAdapter.Decode(absolute, SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose, out var diagnosticsP);
        Assert.Empty(diagnosticsX);
        Assert.Empty(diagnosticsP);

        var deltasX = somaX.WorldDeltas(decodedX);
        var deltasP = producer.WorldDeltas(decodedP);
        AssertMath.ValueNear(4.722, QuaternionMath.AngleBetweenDegrees(deltasX[23], deltasP[23]), 0.01, "LeftShin delta difference");
        AssertMath.ValueNear(1.065, QuaternionMath.AngleBetweenDegrees(deltasX[22], deltasP[22]), 0.01, "LeftLeg delta difference");
        Assert.True(QuaternionMath.AngleBetweenDegrees(deltasX[11], deltasP[11]) <= 0.01, "LeftArm delta agrees");

        // The same switch on the worked rest pose: a vertical SOMA shin gains the 4.72 degree
        // producer tilt relative to the VRM's own rest, moving the shin from the VRM rest tilt
        // to the documented +1..+2 degree bias.
        var restX = SomaAdapter.Encode(somaX.RestPose(), SomaRotationConvention.Absolute, SomaRestReference.SomaXv020);
        var vrm = TestRigs.DefaultSkeleton;
        var fromSomaX = RetargetCore.Transfer(
            SomaAdapter.Decode(restX, SomaRotationConvention.Absolute, SomaRestReference.SomaXv020), somaX, vrm);
        var fromProducer = RetargetCore.Transfer(
            SomaAdapter.Decode(restX, SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose), producer, vrm);
        var tiltSomaX = ShinTiltDegrees(vrm, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, fromSomaX.Pose);
        var tiltProducer = ShinTiltDegrees(vrm, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot, fromProducer.Pose);
        AssertMath.ValueNear(tiltSomaX + 4.722, tiltProducer, 0.05, "shin tilt bias with the producer T-pose");
        Assert.True(tiltProducer > tiltSomaX + 4.0, $"the producer T-pose moves the shin forward: {tiltSomaX:0.00} -> {tiltProducer:0.00} deg");
        Assert.True(Math.Abs(tiltProducer) <= 2.5, $"producer bias within about +1..+2 degrees, got {tiltProducer:0.00} deg");
    }

    [Theory]
    [InlineData(SomaRestReference.ProducerTpose)]
    [InlineData(SomaRestReference.SomaXv020)]
    public void Absolute_And_TposeRelative_OfOnePose_DecodeToTheSameVrmPose(SomaRestReference restReference)
    {
        var soma = SomaAdapter.GetSkeleton(restReference);
        var pose = TestPoses.ModerateSomaPose(soma);
        var absolute = SomaAdapter.Encode(pose, SomaRotationConvention.Absolute, restReference);
        var relative = SomaAdapter.Encode(pose, SomaRotationConvention.TposeRelative, restReference);

        // The two conventions are distinct representations: they differ by the rest orientations.
        double maxEncodingDifference = 0.0;
        for (var j = 0; j < 30; j++)
        {
            maxEncodingDifference = Math.Max(maxEncodingDifference, QuaternionMath.AngleBetweenDegrees(absolute.GlobalRotations[j], relative.GlobalRotations[j]));
        }

        Assert.True(maxEncodingDifference > 90.0, $"the encodings differ by the rest orientations (max {maxEncodingDifference:0.0} deg)");

        var decodedAbsolute = SomaAdapter.Decode(absolute, SomaRotationConvention.Absolute, restReference, out var diagnosticsAbsolute);
        var decodedRelative = SomaAdapter.Decode(relative, SomaRotationConvention.TposeRelative, restReference, out var diagnosticsRelative);
        Assert.Empty(diagnosticsAbsolute);
        Assert.Empty(diagnosticsRelative);

        var worldAbsolute = soma.WorldRotations(decodedAbsolute);
        var worldRelative = soma.WorldRotations(decodedRelative);
        var positionsAbsolute = soma.JointPositions(decodedAbsolute);
        var positionsRelative = soma.JointPositions(decodedRelative);
        for (var j = 0; j < 30; j++)
        {
            AssertMath.AngleNear(worldAbsolute[j], worldRelative[j], 1e-3, $"decoded world rotation {SomaAdapter.JointNames[j]}");
            AssertMath.VectorNear(positionsAbsolute[j], positionsRelative[j], 1e-5f, $"decoded position {SomaAdapter.JointNames[j]}");
        }

        var vrm = TestRigs.DefaultSkeleton;
        var targetAbsolute = RetargetCore.Transfer(decodedAbsolute, soma, vrm);
        var targetRelative = RetargetCore.Transfer(decodedRelative, soma, vrm);
        var report = ValidationMetrics.Compare(vrm, targetAbsolute.Pose, targetRelative.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "same VRM rotation: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-5, "same VRM position: " + report.Describe());
    }

    [Theory]
    [InlineData(SomaRestReference.ProducerTpose)]
    [InlineData(SomaRestReference.SomaXv020)]
    public void TposeRelative_IdentityInput_GivesTheRestTpose(SomaRestReference restReference)
    {
        var soma = SomaAdapter.GetSkeleton(restReference);
        var rest = soma.RestPose();
        var restPositions = soma.JointPositions(rest);
        var identities = Enumerable.Repeat(Quaternion.Identity, SomaPose.JointCount).ToArray();
        var input = new SomaPose(restPositions, identities);

        var decoded = SomaAdapter.Decode(input, SomaRotationConvention.TposeRelative, restReference, out var diagnostics);
        Assert.Empty(diagnostics);

        var world = soma.WorldRotations(decoded);
        var positions = soma.JointPositions(decoded);
        for (var j = 0; j < 30; j++)
        {
            AssertMath.AngleNear(soma.RestWorldRotation(j), world[j], 1e-4, $"T-pose world rotation {SomaAdapter.JointNames[j]}");
            AssertMath.VectorNear(soma.RestPosition(j), positions[j], 1e-5f, $"T-pose position {SomaAdapter.JointNames[j]}");
        }

        var vrm = TestRigs.DefaultSkeleton;
        var toVrm = RetargetCore.Transfer(decoded, soma, vrm);
        var report = ValidationMetrics.Compare(vrm, vrm.RestPose(), toVrm.Pose);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-3, "identity input transfer: " + report.Describe());
        Assert.True(report.MaxPositionErrorMetres <= 1e-5, "identity input transfer: " + report.Describe());
    }

    [Fact]
    public void AbsoluteIdentityInput_EmitsTheConventionWarning_AndDecodeRejectsNonFiniteInput()
    {
        var soma = SomaAdapter.Skeleton;
        var restPositions = soma.JointPositions(soma.RestPose());
        var identities = Enumerable.Repeat(Quaternion.Identity, SomaPose.JointCount).ToArray();
        var decoded = SomaAdapter.Decode(new SomaPose(restPositions, identities), SomaRotationConvention.Absolute, SomaRestReference.ProducerTpose, out var diagnostics);
        Assert.Contains(diagnostics, d => d.Code == DiagnosticCodes.TposeConventionSuspected && d.Severity == DiagnosticSeverity.Warning);
        Assert.NotNull(decoded);

        var nonFinite = (Quaternion[])identities.Clone();
        nonFinite[3] = new Quaternion(float.NaN, 0f, 0f, 1f);
        var fallback = SomaAdapter.Decode(new SomaPose(restPositions, nonFinite), SomaRotationConvention.TposeRelative, SomaRestReference.ProducerTpose, out var errors);
        Assert.Contains(errors, d => d.Code == DiagnosticCodes.SomaNonFinitePose && d.Severity == DiagnosticSeverity.Error);
        var world = soma.WorldRotations(fallback);
        for (var j = 0; j < 30; j++)
        {
            AssertMath.AngleNear(soma.RestWorldRotation(j), world[j], 1e-4, $"non-finite fallback {SomaAdapter.JointNames[j]}");
        }
    }

    [Fact]
    public void KimodoNpz_SampleFrame_DecodesWithTposeRelative_AndMatchesItsPosedJoints()
    {
        // Frame 0 of the public Kimodo SOMA demo NPZ: global_rot_mats are T-pose-relative
        // (rest = identity), and its posed_joints are the FK of those deltas on the producer T-pose.
        var soma = SomaAdapter.Skeleton;
        var input = new SomaPose(KimodoSample.Positions, KimodoSample.GlobalRotations);
        var decoded = SomaAdapter.Decode(input, SomaRotationConvention.TposeRelative, SomaRestReference.ProducerTpose, out var diagnostics);
        Assert.Empty(diagnostics);

        var deltas = soma.WorldDeltas(decoded);
        for (var j = 0; j < 30; j++)
        {
            AssertMath.AngleNear(KimodoSample.GlobalRotations[j], deltas[j], 0.01, $"Kimodo delta {SomaAdapter.JointNames[j]}");
        }

        var positions = soma.JointPositions(decoded);
        foreach (var (index, expected) in new[]
                 {
                     (0, new Vector3(0.00000f, 1.00074f, 0.05633f)),
                     (6, new Vector3(0.00162f, 1.59380f, 0.12083f)),
                     (13, new Vector3(0.24907f, 0.87428f, 0.22796f)),
                     (24, new Vector3(0.14277f, 0.08052f, -0.08214f)),
                     (28, new Vector3(-0.16116f, 0.08032f, -0.08048f)),
                 })
        {
            AssertMath.VectorNear(expected, positions[index], 2e-4f, $"Kimodo posed joint {SomaAdapter.JointNames[index]}");
        }
    }

    private static double ShinTiltDegrees(Skeleton skeleton, HumanoidJoint knee, HumanoidJoint ankle)
        => ShinTiltDegrees(skeleton, knee, ankle, skeleton.RestPose());

    private static double ShinTiltDegrees(Skeleton skeleton, HumanoidJoint knee, HumanoidJoint ankle, Pose pose)
    {
        var positions = skeleton.JointPositions(pose);
        var segment = positions[skeleton.IndexOf(ankle)] - positions[skeleton.IndexOf(knee)];
        return Math.Atan2(segment.Z, -segment.Y) * (180.0 / Math.PI);
    }
}
