namespace VrmSomaRetarget.Tests;

/// <summary>
/// T2 of the implementation contract: the SOMA 30-joint canonical skeleton (Appendix A), the
/// 6D encode/decode and the SOMA feature frame.
/// </summary>
public class SomaAdapterTests
{
    [Fact]
    public void Skeleton_Has_ThirtyJoints_In_ModelOrder_With_HipsRoot()
    {
        var definition = SomaAdapter.Definition;
        Assert.Equal(30, definition.Joints.Count);
        Assert.Equal(0, definition.RootIndex);
        Assert.Equal(HumanoidJoint.Hips, definition.Joints[0].Semantic);
        Assert.Equal(-1, definition.Joints[0].ParentIndex);
        Assert.Equal(HumanoidMapping.SomaJointNames, SomaAdapter.JointNames);
        for (var i = 0; i < 30; i++)
        {
            Assert.Equal(HumanoidMapping.SomaJointSemantics[i], definition.Joints[i].Semantic);
        }
    }

    [Fact]
    public void RestPose_Matches_AppendixA_WorldPositions_And_Orientations()
    {
        var skeleton = SomaAdapter.Skeleton;
        double maxPosition = 0.0;
        for (var i = 0; i < 30; i++)
        {
            var position = skeleton.RestPosition(i);
            var expected = AppendixA.RestPositions[i];
            var error = Vector3.Distance(position, expected);
            maxPosition = Math.Max(maxPosition, error);
            AssertMath.VectorNear(expected, position, 1e-4f, $"rest position of {SomaAdapter.JointNames[i]}");

            var orientation = skeleton.RestWorldRotation(i);
            AssertMath.QuaternionNear(AppendixA.WorldOrientations[i], orientation, 1e-4f, $"rest orientation of {SomaAdapter.JointNames[i]}");
        }

        Assert.True(maxPosition <= 1e-4, $"rest FK reproduction max position error {maxPosition:0.######e+0} m");
    }

    [Fact]
    public void RestPose_Has_The_Documented_Tpose_Dimensions()
    {
        var skeleton = SomaAdapter.Skeleton;
        AssertMath.ValueNear(1.01282, skeleton.HipHeight, 1e-4, "hips rest height");

        var leftArmToHand = skeleton.RestPosition(13) - skeleton.RestPosition(11);
        AssertMath.VectorNear(new Vector3(0.55833f, 0f, 0f), leftArmToHand, 1e-4f, "LeftArm -> LeftHand");

        var leftLegToFoot = skeleton.RestPosition(24) - skeleton.RestPosition(22);
        AssertMath.VectorNear(new Vector3(0f, -0.85528f, 0f), leftLegToFoot, 1e-4f, "LeftLeg -> LeftFoot");

        var footToToe = skeleton.RestPosition(25) - skeleton.RestPosition(24);
        AssertMath.VectorNear(new Vector3(0f, -0.05060f, 0.13231f), footToToe, 1e-4f, "LeftFoot -> LeftToeBase");
    }

    [Fact]
    public void RestPose_RelativePositions_Match_Section_9_4()
    {
        // Rest positions relative to g = (Hips.x, 0, Hips.z) = (-0.00005, 0, 0).
        var skeleton = SomaAdapter.Skeleton;
        var ground = new Vector3(skeleton.RestPosition(0).X, 0f, skeleton.RestPosition(0).Z);
        AssertMath.VectorNear(new Vector3(-0.00005f, 0f, 0f), ground, 1e-5f, "rest ground position");

        AssertMath.VectorNear(new Vector3(-0.00013f, 1.06285f, -0.00105f), skeleton.RestPosition(1) - ground, 1e-4f, "Spine1 relative");
        AssertMath.VectorNear(new Vector3(-0.00195f, 1.61126f, 0.02831f), skeleton.RestPosition(6) - ground, 1e-4f, "Head relative");
        AssertMath.VectorNear(new Vector3(0.72362f, 1.44214f, -0.01264f), skeleton.RestPosition(13) - ground, 1e-4f, "LeftHand relative");
        AssertMath.VectorNear(new Vector3(0.10044f, 0.02287f, 0.15914f), skeleton.RestPosition(25) - ground, 1e-4f, "LeftToeBase relative");
    }

    [Fact]
    public void RestRotation6D_Matches_AppendixA()
    {
        var skeleton = SomaAdapter.Skeleton;
        for (var i = 0; i < 30; i++)
        {
            var actual = Rotation6D.FromQuaternion(skeleton.RestWorldRotation(i));
            var expected = Rotation6D.FromMatrix(Mat3.FromQuaternion(AppendixA.WorldOrientations[i]));
            for (var k = 0; k < 6; k++)
            {
                AssertMath.ValueNear(expected[k], actual[k], 1e-4, $"rot6d[{i}][{k}] of {SomaAdapter.JointNames[i]}");
            }

            if (AppendixA.Rotation6DByJoint.TryGetValue(i, out var printed))
            {
                for (var k = 0; k < 6; k++)
                {
                    AssertMath.ValueNear(printed[k], actual[k], 1e-4, $"printed rot6d[{i}][{k}] of {SomaAdapter.JointNames[i]}");
                }
            }
        }
    }

    [Fact]
    public void Encode_And_Decode_RoundTrip_A_SomaPose()
    {
        var skeleton = SomaAdapter.Skeleton;
        var pose = TestPoses.ModerateSomaPose();
        var soma = SomaAdapter.Encode(pose);
        var decoded = SomaAdapter.Decode(soma);

        var worldBefore = skeleton.WorldRotations(pose);
        var worldAfter = skeleton.WorldRotations(decoded);
        double maxAngle = 0.0, maxPosition = 0.0;
        var positionsBefore = skeleton.JointPositions(pose);
        var positionsAfter = skeleton.JointPositions(decoded);
        for (var i = 0; i < 30; i++)
        {
            maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(worldBefore[i], worldAfter[i]));
            maxPosition = Math.Max(maxPosition, Vector3.Distance(positionsBefore[i], positionsAfter[i]));
            AssertMath.QuaternionNear(worldBefore[i], worldAfter[i], 1e-4f, $"world rotation of {SomaAdapter.JointNames[i]}");
        }

        Assert.True(maxAngle <= 1e-3, $"encode/decode max rotation error {maxAngle:0.######} deg");
        Assert.True(maxPosition <= 1e-5, $"encode/decode max position error {maxPosition:0.######e+0} m");
        Assert.NotNull(decoded.JointPositions);
        Assert.Equal(soma.Positions[SomaAdapter.Skeleton.RootIndex], decoded.RootTranslation);
    }

    [Fact]
    public void Rotation6D_Encode_Decode_RoundTrip_Of_ASomaPose_Within_1e4()
    {
        var pose = TestPoses.ModerateSomaPose();
        var soma = SomaAdapter.Encode(pose);
        var values = SomaAdapter.ToRotation6D(soma);
        Assert.Equal(180, values.Length);

        var back = SomaAdapter.FromRotation6D(values, soma.Positions, out var diagnostics);
        Assert.Empty(diagnostics);
        double maxAngle = 0.0;
        for (var i = 0; i < 30; i++)
        {
            maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(soma.GlobalRotations[i], back.GlobalRotations[i]));
            AssertMath.QuaternionNear(soma.GlobalRotations[i], back.GlobalRotations[i], 1e-4f, $"6D rotation of joint {i}");
        }

        Assert.True(maxAngle <= 1e-3, $"6D round-trip angle error {maxAngle:0.######} deg");
    }

    [Fact]
    public void FromRotation6D_Reports_DegenerateInput()
    {
        var values = new float[180];
        for (var j = 0; j < 30; j++)
        {
            // Valid identity 6D for every joint.
            values[j * 6 + 0] = 1f;
            values[j * 6 + 4] = 1f;
        }

        // Joint 3 gets a second column parallel to the first.
        values[3 * 6 + 3] = 5f;
        values[3 * 6 + 4] = 0f;
        var positions = new Vector3[30];
        var pose = SomaAdapter.FromRotation6D(values, positions, out var diagnostics);
        Assert.Single(diagnostics);
        Assert.Equal(DiagnosticCodes.Degenerate6D, diagnostics[0].Code);
        Assert.Equal(HumanoidJoint.UpperChest, diagnostics[0].Joint);
        Assert.NotNull(pose);
    }

    [Fact]
    public void FeatureFrame_Encodes_RestPose_As_Documented()
    {
        var skeleton = SomaAdapter.Skeleton;
        var frame = SomaAdapter.EncodeFrame(skeleton.RestPose());
        Assert.Equal(267, frame.LocalPoses.Length);

        // Relative positions for joints 1..29 against the section 9.4 values.
        AssertFramePosition(frame, 1, new Vector3(-0.00013f, 1.06285f, -0.00105f), "Spine1");
        AssertFramePosition(frame, 6, new Vector3(-0.00195f, 1.61126f, 0.02831f), "Head");
        AssertFramePosition(frame, 13, new Vector3(0.72362f, 1.44214f, -0.01264f), "LeftHand");
        AssertFramePosition(frame, 25, new Vector3(0.10044f, 0.02287f, 0.15914f), "LeftToeBase");

        // Root feature: the hips position and the heading of the leg positions (facing +Z).
        var hips = skeleton.RestPosition(0);
        AssertMath.ValueNear(hips.X, frame.GlobalRootValues[0], 1e-5);
        AssertMath.ValueNear(hips.Y, frame.GlobalRootValues[1], 1e-5);
        AssertMath.ValueNear(hips.Z, frame.GlobalRootValues[2], 1e-5);
        AssertMath.ValueNear(1.0, frame.GlobalRootValues[3], 1e-5, "cos heading at rest");
        AssertMath.ValueNear(0.0, frame.GlobalRootValues[4], 1e-2, "sin heading at rest");

        // Single-frame encode: zero velocities, the root height in the local root feature.
        AssertMath.ValueNear(0.0, frame.LocalRootValues[0], 1e-6);
        AssertMath.ValueNear(0.0, frame.LocalRootValues[1], 1e-6);
        AssertMath.ValueNear(0.0, frame.LocalRootValues[2], 1e-6);
        AssertMath.ValueNear(hips.Y, frame.LocalRootValues[3], 1e-5);

        // Rotation block: the rest 6D values.
        for (var j = 0; j < 30; j++)
        {
            var expected = Rotation6D.FromQuaternion(skeleton.RestWorldRotation(j));
            for (var k = 0; k < 6; k++)
            {
                AssertMath.ValueNear(expected[k], frame.LocalPoses[87 + j * 6 + k], 1e-4, $"frame rot6d of joint {j}");
            }
        }
    }

    [Fact]
    public void FeatureFrame_LocalRootValues_Use_TheNextPose()
    {
        var skeleton = SomaAdapter.Skeleton;
        var rest = skeleton.RestPose();
        var moved = new Pose((Quaternion[])rest.LocalRotations.Clone(), rest.RootTranslation + new Vector3(0.30f, 0f, 0f));
        var frame = SomaAdapter.EncodeFrame(rest, moved);

        // 0.30 m per 1/30 s = 9 m/s on the x axis.
        AssertMath.ValueNear(9.0, frame.LocalRootValues[1], 1e-3, "d(hips.x)/dt");
        AssertMath.ValueNear(0.0, frame.LocalRootValues[2], 1e-3, "d(hips.z)/dt");
        AssertMath.ValueNear(0.0, frame.LocalRootValues[0], 1e-3, "heading rate");
        AssertMath.ValueNear(skeleton.RestPosition(0).Y, frame.LocalRootValues[3], 1e-5, "hips height");
    }

    [Fact]
    public void FeatureFrame_Decode_Reproduces_ThePose_Within_FloatingPoint()
    {
        var skeleton = SomaAdapter.Skeleton;
        var pose = TestPoses.ModerateSomaPose();
        var frame = SomaAdapter.EncodeFrame(pose);
        var hips = skeleton.JointPositions(pose)[0];
        var decoded = SomaAdapter.DecodeLocalPoses(frame.LocalPoses, hips, out var diagnostics);
        Assert.Empty(diagnostics);

        var expectedPositions = skeleton.JointPositions(pose);
        var expectedWorld = skeleton.WorldRotations(pose);
        double maxPosition = 0.0, maxAngle = 0.0;
        for (var j = 0; j < 30; j++)
        {
            maxPosition = Math.Max(maxPosition, Vector3.Distance(expectedPositions[j], decoded.Positions[j]));
            maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(expectedWorld[j], decoded.GlobalRotations[j]));
        }

        Assert.True(maxPosition <= 1e-5, $"decoded position error {maxPosition:0.######e+0} m");
        Assert.True(maxAngle <= 1e-3, $"decoded rotation error {maxAngle:0.######} deg");
    }

    private static void AssertFramePosition(SomaFeatureFrame frame, int joint, Vector3 expected, string name)
    {
        var offset = 3 * (joint - 1);
        var actual = new Vector3(frame.LocalPoses[offset], frame.LocalPoses[offset + 1], frame.LocalPoses[offset + 2]);
        AssertMath.VectorNear(expected, actual, 1e-4f, $"frame position of {name}");
    }
}
