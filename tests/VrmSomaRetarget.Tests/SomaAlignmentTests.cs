namespace VrmSomaRetarget.Tests;

/// <summary>
/// MATH sections 3.3 and 9.2: the MotionBricks model expects the last context pose at the
/// origin, facing +X, with the root height kept. <see cref="SomaAlignment"/> implements that
/// step on the encode path: <see cref="SomaAdapter.EncodeFrame(Pose, SomaAlignment, Pose?)"/>.
/// </summary>
public class SomaAlignmentTests
{
    private static Skeleton Soma => SomaAdapter.Skeleton;

    [Fact]
    public void APose_With_AHeading_And_AnOffset_Encodes_At_TheOrigin_FacingPositiveX()
    {
        var pose = Soma.PoseFromNormalizedRotations(
            new Dictionary<HumanoidJoint, Quaternion> { [HumanoidJoint.Hips] = TestPoses.Y(30f) },
            new Vector3(0.4f, 1.0f, -0.7f));

        var alignment = SomaAlignment.FromPose(pose);
        AssertMath.ValueNear(30.07, alignment.Heading * 180.0 / Math.PI, 0.5, "heading of the reference pose (30 degrees plus the rest tilt of the leg axis)");
        AssertMath.ValueNear(SomaAlignment.FacingPositiveX - alignment.Heading, alignment.Angle, 1e-4, "angle = desired heading - heading");
        AssertMath.VectorNear(new Vector3(0.4f, 0f, -0.7f), alignment.GroundPosition, 1e-5f, "removed ground position");
        AssertMath.ValueNear(1.0, alignment.RootHeight, 1e-6, "kept root height");

        var frame = SomaAdapter.EncodeFrame(pose, alignment);

        // The aligned root feature: the origin, the reference root height, facing +X (cos 0, sin 1).
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[0], 1e-4, "aligned hips x");
        AssertMath.ValueNear(alignment.RootHeight, frame.GlobalRootValues[1], 1e-4, "aligned hips y");
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[2], 1e-4, "aligned hips z");
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[3], 1e-4, "cos(heading) at +X");
        AssertMath.ValueNear(1.0, frame.GlobalRootValues[4], 1e-4, "sin(heading) at +X");

        // The aligned encoding is the model-space encoding of the aligned pose.
        var direct = SomaAdapter.EncodeFrame(alignment.Apply(pose));
        for (var i = 0; i < SomaFeatureFrame.LocalPosesLength; i++)
        {
            AssertMath.ValueNear(direct.LocalPoses[i], frame.LocalPoses[i], 1e-5, $"local_poses[{i}]");
        }

        for (var i = 0; i < SomaFeatureFrame.GlobalRootLength; i++)
        {
            AssertMath.ValueNear(direct.GlobalRootValues[i], frame.GlobalRootValues[i], 1e-5, $"global_root_values[{i}]");
        }

        for (var i = 0; i < SomaFeatureFrame.LocalRootLength; i++)
        {
            AssertMath.ValueNear(direct.LocalRootValues[i], frame.LocalRootValues[i], 1e-5, $"local_root_values[{i}]");
        }
    }

    [Fact]
    public void ATpose_FacingPositiveZ_IsTurned_To_FacePositiveX()
    {
        var rest = Soma.RestPose();
        var alignment = SomaAlignment.FromPose(rest);
        AssertMath.ValueNear(0.0, alignment.Heading * 180.0 / Math.PI, 0.5, "rest heading is +Z, within the rest tilt of the leg axis");

        var frame = SomaAdapter.EncodeFrame(rest, alignment);
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[0], 1e-4, "aligned hips x");
        AssertMath.ValueNear(Soma.HipHeight, frame.GlobalRootValues[1], 1e-4, "aligned hips y");
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[2], 1e-4, "aligned hips z");
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[3], 1e-4, "cos(heading) at +X");
        AssertMath.ValueNear(1.0, frame.GlobalRootValues[4], 1e-4, "sin(heading) at +X");
    }

    [Fact]
    public void Two_Placements_Of_TheSamePose_Encode_To_TheSame_AlignedFrame()
    {
        var poseA = TestPoses.ModerateSomaPose();

        // The same pose placed elsewhere: turned 40 degrees about +Y and moved.
        var placement = TestPoses.Y(-40f);
        var rotations = (Quaternion[])poseA.LocalRotations.Clone();
        rotations[Soma.RootIndex] = QuaternionMath.Multiply(placement, rotations[Soma.RootIndex]);
        var poseB = new Pose(rotations, QuaternionMath.Rotate(poseA.RootTranslation, placement) + new Vector3(0.9f, 0f, -0.4f));

        var frameA = SomaAdapter.EncodeFrame(poseA, SomaAlignment.FromPose(poseA));
        var frameB = SomaAdapter.EncodeFrame(poseB, SomaAlignment.FromPose(poseB));

        for (var i = 0; i < SomaFeatureFrame.LocalPosesLength; i++)
        {
            AssertMath.ValueNear(frameA.LocalPoses[i], frameB.LocalPoses[i], 1e-4, $"local_poses[{i}] of two placements");
        }

        for (var i = 0; i < SomaFeatureFrame.GlobalRootLength; i++)
        {
            AssertMath.ValueNear(frameA.GlobalRootValues[i], frameB.GlobalRootValues[i], 1e-4, $"global_root_values[{i}] of two placements");
        }
    }

    [Fact]
    public void Undo_Restores_ThePlacement_Of_TheOriginalAndOf_ADecodedFrame()
    {
        var pose = Soma.PoseFromNormalizedRotations(
            new Dictionary<HumanoidJoint, Quaternion>
            {
                [HumanoidJoint.Hips] = TestPoses.Y(30f),
                [HumanoidJoint.Head] = TestPoses.X(20f),
                [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-40f),
            },
            new Vector3(0.4f, 1.0f, -0.7f));
        var alignment = SomaAlignment.FromPose(pose);
        var originalWorld = Soma.WorldRotations(pose);

        // Apply then Undo returns the pose.
        var restored = alignment.Undo(alignment.Apply(pose));
        var restoredWorld = Soma.WorldRotations(restored);
        for (var j = 0; j < Soma.Count; j++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(originalWorld[j], restoredWorld[j]) <= 1e-3, $"Apply then Undo world rotation of {Soma.SemanticOf(j)}");
        }

        AssertMath.VectorNear(pose.RootTranslation, restored.RootTranslation, 1e-4f, "root translation after Apply then Undo");

        // A frame as the model would return it: decoded from the aligned local_poses, then undone.
        var frame = SomaAdapter.EncodeFrame(pose, alignment);
        var hips = new Vector3(frame.GlobalRootValues[0], frame.GlobalRootValues[1], frame.GlobalRootValues[2]);
        var decoded = SomaAdapter.DecodeLocalPoses(frame.LocalPoses, hips, out var diagnostics);
        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        var back = alignment.Undo(SomaAdapter.Decode(decoded));
        var backWorld = Soma.WorldRotations(back);
        for (var j = 0; j < Soma.Count; j++)
        {
            Assert.True(QuaternionMath.AngleBetweenDegrees(originalWorld[j], backWorld[j]) <= 1e-3, $"decoded and undone world rotation of {Soma.SemanticOf(j)}");
        }

        AssertMath.VectorNear(pose.RootTranslation, back.RootTranslation, 1e-4f, "root translation after Undo of a decoded frame");
        var originalPositions = Soma.JointPositions(pose);
        var backPositions = Soma.JointPositions(back);
        for (var j = 0; j < Soma.Count; j++)
        {
            Assert.True(Vector3.Distance(originalPositions[j], backPositions[j]) <= 1e-4f, $"decoded and undone position of {Soma.SemanticOf(j)}");
        }
    }
}
