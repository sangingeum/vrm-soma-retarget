using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// T1 of the implementation contract: reading the two CC0 VRM fixtures (counts, heights,
/// rest positions, handedness, forward axis, diagnostics) and the Appendix B rest tables.
/// </summary>
public class VrmAdapterTests
{
    [Fact]
    public void HumanisDefault_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.Default;
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        var skeleton = model.Skeleton!;
        Assert.Equal(54, skeleton.Count);
        AssertMath.ValueNear(1.70343, model.Height, 1e-4, "mesh height");

        AssertMath.VectorNear(new Vector3(-0.00029f, 0.93466f, 0.00805f), WorldPosition(skeleton, HumanoidJoint.Hips), 1e-4f, "hips");
        AssertMath.VectorNear(new Vector3(-0.00029f, 1.43351f, -0.00698f), WorldPosition(skeleton, HumanoidJoint.Head), 1e-4f, "head");
        AssertMath.VectorNear(new Vector3(0.55097f, 1.30518f, 0.01476f), WorldPosition(skeleton, HumanoidJoint.LeftHand), 1e-4f, "leftHand");
        AssertMath.VectorNear(new Vector3(0.04797f, 0.13525f, -0.02719f), WorldPosition(skeleton, HumanoidJoint.LeftFoot), 1e-4f, "leftFoot");
        AssertMath.VectorNear(new Vector3(0.05047f, 0.07621f, 0.08363f), WorldPosition(skeleton, HumanoidJoint.LeftToes), 1e-4f, "leftToes");

        foreach (var joint in HumanoidMapping.VrmVocabulary)
        {
            var index = skeleton.IndexOf(joint);
            if (index < 0)
            {
                continue;
            }

            var determinant = Mat3.FromQuaternion(skeleton.RestWorldRotation(index)).Determinant;
            AssertMath.ValueNear(1.0, determinant, 1e-4, $"rest rotation determinant of {joint}");
        }

        Assert.True(skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftToes)).Z > skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftFoot)).Z, "left toes forward of the ankle");
        Assert.True(skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.RightToes)).Z > skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.RightFoot)).Z, "right toes forward of the ankle");

        Assert.True(skeleton.Has(HumanoidJoint.UpperChest));
        Assert.True(skeleton.Has(HumanoidJoint.LeftEye));
        Assert.True(skeleton.Has(HumanoidJoint.RightEye));
        Assert.False(skeleton.Has(HumanoidJoint.Jaw));
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.Jaw);
    }

    [Fact]
    public void HumanisDefault_Has_All_Thirty_Finger_Bones()
    {
        var skeleton = TestRigs.DefaultSkeleton;
        var fingerBones = HumanoidMapping.VrmVocabulary.Where(j => j.ToString().Contains("Thumb") || j.ToString().Contains("Index") || j.ToString().Contains("Middle") || j.ToString().Contains("Ring") || j.ToString().Contains("Little")).ToArray();
        Assert.Equal(30, fingerBones.Length);
        foreach (var finger in fingerBones)
        {
            Assert.True(skeleton.Has(finger), $"default fixture should have {finger}");
        }
    }

    [Fact]
    public void HumanisWick_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.Wick;
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        var skeleton = model.Skeleton!;
        Assert.Equal(21, skeleton.Count);
        AssertMath.ValueNear(1.42, model.Height, 1e-4, "mesh height");

        AssertMath.VectorNear(new Vector3(0f, 0.58f, 0f), WorldPosition(skeleton, HumanoidJoint.Hips), 1e-4f, "hips");
        AssertMath.VectorNear(new Vector3(0f, 1.12f, 0f), WorldPosition(skeleton, HumanoidJoint.Head), 1e-4f, "head");
        AssertMath.VectorNear(new Vector3(0.54f, 1.0f, 0f), WorldPosition(skeleton, HumanoidJoint.LeftHand), 1e-4f, "leftHand");
        AssertMath.VectorNear(new Vector3(0.1f, 0.055f, 0f), WorldPosition(skeleton, HumanoidJoint.LeftFoot), 1e-4f, "leftFoot");
        AssertMath.VectorNear(new Vector3(0.1f, 0.02f, 0.1f), WorldPosition(skeleton, HumanoidJoint.LeftToes), 1e-4f, "leftToes");

        Assert.False(skeleton.Has(HumanoidJoint.UpperChest));
        Assert.False(skeleton.Has(HumanoidJoint.LeftEye));
        Assert.False(skeleton.Has(HumanoidJoint.RightEye));
        Assert.False(skeleton.Has(HumanoidJoint.Jaw));
        Assert.False(skeleton.Has(HumanoidJoint.LeftThumbDistal));
        Assert.True(skeleton.Has(HumanoidJoint.LeftToes));
        Assert.True(skeleton.Has(HumanoidJoint.Neck));
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint is null && d.Message.Contains("finger bones", StringComparison.Ordinal));
    }

    [Fact]
    public void HumanisDefault_RestTransforms_Match_AppendixB1()
    {
        AssertRows(TestRigs.DefaultSkeleton, AppendixB.Default);
    }

    [Fact]
    public void HumanisWick_RestTransforms_Match_AppendixB2()
    {
        AssertRows(TestRigs.WickSkeleton, AppendixB.Wick);
    }

    [Fact]
    public void RestForwardKinematics_Reproduces_TheWorldRestTransforms()
    {
        foreach (var skeleton in new[] { TestRigs.DefaultSkeleton, TestRigs.WickSkeleton })
        {
            var world = skeleton.WorldRotations(skeleton.RestPose());
            var positions = skeleton.JointPositions(skeleton.RestPose());
            double maxPosition = 0.0, maxAngle = 0.0;
            for (var i = 0; i < skeleton.Count; i++)
            {
                maxPosition = Math.Max(maxPosition, Vector3.Distance(positions[i], skeleton.RestPosition(i)));
                maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(world[i], skeleton.RestWorldRotation(i)));
            }

            Assert.True(maxPosition <= 1e-5, $"rest FK max position residual {maxPosition:0.######e+0} m for {skeleton.Definition.Name}");
            Assert.True(maxAngle <= 1e-4, $"rest FK max angle residual {maxAngle:0.######} deg for {skeleton.Definition.Name}");
        }
    }

    [Fact]
    public void ParentOf_Each_HumanoidBone_Is_Its_Nearest_HumanoidAncestor()
    {
        // The default fixture routes the eyes through non-humanoid adjust nodes; the canonical
        // parent must still be the head, with the canonical local transform (Appendix B.1).
        var skeleton = TestRigs.DefaultSkeleton;
        Assert.Equal(HumanoidJoint.Head, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftEye)));
        Assert.Equal(HumanoidJoint.Head, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.RightEye)));
        AssertMath.VectorNear(new Vector3(0.02453f, 0.06899f, 0.03030f), skeleton.RestLocalPosition(skeleton.IndexOf(HumanoidJoint.LeftEye)), 1e-4f, "leftEye canonical local translation");
    }

    [Fact]
    public void NonGlbBytes_Are_Refused_With_ADiagnostic()
    {
        var model = VrmAdapter.Read(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21 });
        Assert.False(model.IsValid);
        Assert.Null(model.Skeleton);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.InvalidGlb && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void MissingVrmExtension_Is_Refused_With_ADiagnostic()
    {
        var json = SyntheticGlb.MinimalVrm(root => root.Remove("extensions"));
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingVrmExtension);
    }

    [Fact]
    public void MissingRequiredBone_Is_Reported_And_Refused()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            var humanBones = root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!.AsObject();
            humanBones.Remove("head");
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingRequiredBone && d.Joint == HumanoidJoint.Head);
    }

    [Fact]
    public void MissingChest_Is_Reported_As_AMissingOptionalBone()
    {
        // The minimal synthetic rig has the 15 required bones only: no chest, upperChest, neck,
        // shoulders, toes, jaw or eyes. chest is optional, so the rig stays valid and the
        // absence is reported.
        var model = VrmAdapter.Read(SyntheticGlb.Build(SyntheticGlb.MinimalVrm()));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.Chest && d.Message.Contains("'chest'", StringComparison.Ordinal));
    }

    [Fact]
    public void NonPositiveScale_On_AHumanoidBone_Is_Refused()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            root["nodes"]![0]!["scale"] = new JsonArray(1f, -1f, 1f);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.NonPositiveScale && d.Joint == HumanoidJoint.Hips);
    }

    [Fact]
    public void ToesBehind_TheAnkle_Are_Refused_As_AForwardAxisFailure()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            // Add a leftToes node 0.1 m behind the ankle, then bind it.
            var nodes = root["nodes"]!.AsArray();
            nodes.Add(new JsonObject
            {
                ["name"] = "leftToes",
                ["translation"] = new JsonArray(0f, -0.05f, -0.1f),
            });
            var toesIndex = nodes.Count - 1;
            var foot = nodes[11]!;
            foot["children"] = new JsonArray(toesIndex);
            root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!["leftToes"] = new JsonObject { ["node"] = toesIndex };
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.ForwardAxis && d.Joint == HumanoidJoint.LeftToes);
    }

    [Fact]
    public void MinimalSyntheticVrm_Builds_AValidSkeleton()
    {
        var model = VrmAdapter.Read(SyntheticGlb.Build(SyntheticGlb.MinimalVrm()));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        Assert.Equal(15, model.Skeleton!.Count);
        AssertMath.VectorNear(new Vector3(0f, 1f, 0f), model.Skeleton.RestPosition(model.Skeleton.IndexOf(HumanoidJoint.Hips)), 1e-6f, "synthetic hips");
        AssertMath.VectorNear(new Vector3(0.5f, 1.25f, 0f), model.Skeleton.RestPosition(model.Skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-5f, "synthetic left hand");
    }

    private static Vector3 WorldPosition(Skeleton skeleton, HumanoidJoint joint)
        => skeleton.RestPosition(skeleton.IndexOf(joint));

    private static void AssertRows(Skeleton skeleton, RestRow[] rows)
    {
        foreach (var row in rows)
        {
            var index = skeleton.IndexOf(row.Bone);
            Assert.True(index >= 0, $"skeleton should have {row.Bone}");
            if (row.Parent is { } parent)
            {
                Assert.Equal(parent, skeleton.SemanticOf(skeleton.ParentOf(index)));
            }
            else
            {
                Assert.Equal(-1, skeleton.ParentOf(index));
            }

            AssertMath.VectorNear(row.LocalPosition, skeleton.RestLocalPosition(index), 1e-4f, $"t_local of {row.Bone}");
            AssertMath.QuaternionNear(row.LocalRotation, skeleton.RestLocalRotation(index), 1e-4f, $"L_local of {row.Bone}");
            AssertMath.VectorNear(row.WorldPosition, skeleton.RestPosition(index), 1e-4f, $"P_world of {row.Bone}");
            AssertMath.QuaternionNear(row.WorldOrientation, skeleton.RestWorldRotation(index), 1e-4f, $"O_world of {row.Bone}");
        }
    }
}
