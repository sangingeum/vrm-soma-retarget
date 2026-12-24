using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// T1 of the implementation contract: reading the five public VRM fixtures (VRM 1.0 and VRM 0.x:
/// counts, heights, rest positions, handedness, forward axis, diagnostics, metadata) and the
/// Appendix B rest tables, plus the VRM 0.x reader rules (bone names, frame conversion, warnings).
/// </summary>
public class PublicVrmAdapterTests
{
    [Fact]
    public void Vrm1_ConstraintTwist_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.ConstraintTwist;
        Assert.Equal(VrmVersion.Vrm1, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        AssertRig(model, 54, 1.61542f,
            new Vector3(0.00000f, 0.90808f, 0.00358f),
            new Vector3(0.00000f, 1.38627f, -0.02471f),
            new Vector3(0.54309f, 1.27423f, -0.02585f),
            new Vector3(0.07716f, 0.10065f, -0.03240f),
            new Vector3(0.07716f, 0.03760f, 0.07829f));

        var skeleton = model.Skeleton!;
        Assert.True(skeleton.Has(HumanoidJoint.UpperChest));
        Assert.True(skeleton.Has(HumanoidJoint.LeftEye));
        Assert.True(skeleton.Has(HumanoidJoint.RightEye));
        Assert.False(skeleton.Has(HumanoidJoint.Jaw));
        Assert.Equal("VRM1_Constraint_Twist_Sample", model.MetaName);
        Assert.Equal("pixiv Inc.", model.Metadata.Author);
        Assert.Null(model.Metadata.LicenseName);
        Assert.Equal("https://vrm.dev/licenses/1.0/", model.Metadata.LicenseUrl);
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.Jaw);
    }

    [Fact]
    public void SeedSan_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.SeedSan;
        Assert.Equal(VrmVersion.Vrm1, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        AssertRig(model, 51, 1.58014f,
            new Vector3(0.00000f, 0.79558f, -0.03385f),
            new Vector3(0.00000f, 1.33202f, -0.01204f),
            new Vector3(0.61635f, 1.23662f, -0.01675f),
            new Vector3(0.08961f, 0.07585f, -0.00536f),
            new Vector3(0.08944f, 0.01534f, 0.14198f));

        var skeleton = model.Skeleton!;
        Assert.False(skeleton.Has(HumanoidJoint.UpperChest));
        Assert.False(skeleton.Has(HumanoidJoint.LeftEye));
        Assert.False(skeleton.Has(HumanoidJoint.RightEye));
        Assert.False(skeleton.Has(HumanoidJoint.Jaw));
        Assert.True(skeleton.Has(HumanoidJoint.LeftThumbDistal));
        Assert.True(skeleton.Has(HumanoidJoint.LeftToes));
        Assert.Equal("Seed-san", model.MetaName);
        Assert.Equal("VirtualCast, Inc.", model.Metadata.Author);
        Assert.Null(model.Metadata.LicenseName);
        Assert.Equal("https://vrm.dev/licenses/1.0/", model.Metadata.LicenseUrl);
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.UpperChest);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.LeftEye);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MissingOptionalBone && d.Joint == HumanoidJoint.Jaw);
    }

    [Fact]
    public void Vrm0_Shibu_Parses_To_The_Documented_Rig_AfterTheYaw()
    {
        var model = TestRigs.Shibu;
        Assert.Equal(VrmVersion.Vrm0, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        AssertRig(model, 54, 1.61596f,
            new Vector3(-0.00026f, 0.90973f, 0.00577f),
            new Vector3(-0.00026f, 1.38756f, -0.00796f),
            new Vector3(0.54101f, 1.26247f, 0.01351f),
            new Vector3(0.04625f, 0.10294f, -0.02523f),
            new Vector3(0.04772f, 0.03958f, 0.08537f));

        var skeleton = model.Skeleton!;
        Assert.True(skeleton.Has(HumanoidJoint.UpperChest));
        Assert.True(skeleton.Has(HumanoidJoint.LeftEye));
        Assert.True(skeleton.Has(HumanoidJoint.RightEye));
        Assert.False(skeleton.Has(HumanoidJoint.Jaw));
        Assert.Equal("Sendagaya Shibu", model.MetaName);
        Assert.Equal("CC0", model.Metadata.LicenseName);
        Assert.Null(model.Metadata.LicenseUrl);
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Equal(0, model.Diagnostics.Count(d => d.Severity == DiagnosticSeverity.Warning));
    }

    [Fact]
    public void Vrm0_Fumiriya_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.Fumiriya;
        Assert.Equal(VrmVersion.Vrm0, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        AssertRig(model, 54, 1.9214f,
            new Vector3(-0.00076f, 1.14705f, 0.01281f),
            new Vector3(-0.00076f, 1.68420f, 0.00889f),
            new Vector3(0.61464f, 1.53257f, 0.02901f),
            new Vector3(0.04274f, 0.12133f, -0.03948f),
            new Vector3(0.04447f, 0.04450f, 0.09684f));
        Assert.Equal("Sakurada Fumiriya", model.MetaName);
        Assert.Equal("CC0", model.Metadata.LicenseName);
    }

    [Fact]
    public void Vrm0_Shino_Parses_To_The_Documented_Rig()
    {
        var model = TestRigs.Shino;
        Assert.Equal(VrmVersion.Vrm0, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        AssertRig(model, 54, 1.64522f,
            new Vector3(-0.00031f, 0.93503f, 0.00681f),
            new Vector3(-0.00031f, 1.41654f, -0.00713f),
            new Vector3(0.54095f, 1.28988f, 0.01432f),
            new Vector3(0.04523f, 0.10486f, -0.02744f),
            new Vector3(0.04666f, 0.04042f, 0.08310f));
        Assert.Equal("Sendagaya Shino", model.MetaName);
        Assert.Equal("CC0", model.Metadata.LicenseName);
    }

    [Fact]
    public void AllFiveFixtures_HavePositiveDeterminants_AndToesForward()
    {
        foreach (var skeleton in new[] { TestRigs.ConstraintTwistSkeleton, TestRigs.SeedSanSkeleton, TestRigs.ShibuSkeleton, TestRigs.FumiriyaSkeleton, TestRigs.ShinoSkeleton })
        {
            foreach (var joint in HumanoidMapping.VrmVocabulary)
            {
                var index = skeleton.IndexOf(joint);
                if (index < 0)
                {
                    continue;
                }

                var determinant = Mat3.FromQuaternion(skeleton.RestWorldRotation(index)).Determinant;
                AssertMath.ValueNear(1.0, determinant, 1e-4, $"rest rotation determinant of {joint} on {skeleton.Definition.Name}");
            }

            var leftFoot = skeleton.IndexOf(HumanoidJoint.LeftFoot);
            var leftToes = skeleton.IndexOf(HumanoidJoint.LeftToes);
            var rightFoot = skeleton.IndexOf(HumanoidJoint.RightFoot);
            var rightToes = skeleton.IndexOf(HumanoidJoint.RightToes);
            Assert.True(skeleton.RestPosition(leftToes).Z > skeleton.RestPosition(leftFoot).Z, "left toes forward of the ankle on " + skeleton.Definition.Name);
            Assert.True(skeleton.RestPosition(rightToes).Z > skeleton.RestPosition(rightFoot).Z, "right toes forward of the ankle on " + skeleton.Definition.Name);
        }
    }

    [Fact]
    public void AllFiveFixtures_Have_AllThirty_FingerBones()
    {
        var fingerBones = HumanoidMapping.VrmVocabulary.Where(j => j.ToString().Contains("Thumb") || j.ToString().Contains("Index") || j.ToString().Contains("Middle") || j.ToString().Contains("Ring") || j.ToString().Contains("Little")).ToArray();
        Assert.Equal(30, fingerBones.Length);
        foreach (var skeleton in new[] { TestRigs.ConstraintTwistSkeleton, TestRigs.SeedSanSkeleton, TestRigs.ShibuSkeleton, TestRigs.FumiriyaSkeleton, TestRigs.ShinoSkeleton })
        {
            foreach (var finger in fingerBones)
            {
                Assert.True(skeleton.Has(finger), $"{skeleton.Definition.Name} should have {finger}");
            }
        }
    }

    [Fact]
    public void RestTransforms_Match_AppendixB1_ConstraintTwist()
    {
        AssertRows(TestRigs.ConstraintTwistSkeleton, AppendixB.ConstraintTwist);
    }

    [Fact]
    public void RestTransforms_Match_AppendixB2_SeedSan()
    {
        AssertRows(TestRigs.SeedSanSkeleton, AppendixB.SeedSan);
    }

    [Fact]
    public void RestTransforms_Match_AppendixB3_Vrm0_Shibu()
    {
        AssertRows(TestRigs.ShibuSkeleton, AppendixB.Shibu);
    }

    [Fact]
    public void RestForwardKinematics_Reproduces_TheWorldRestTransforms()
    {
        foreach (var skeleton in new[] { TestRigs.ConstraintTwistSkeleton, TestRigs.SeedSanSkeleton, TestRigs.ShibuSkeleton, TestRigs.FumiriyaSkeleton, TestRigs.ShinoSkeleton })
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
        // ConstraintTwist routes the eyes through non-humanoid adjust nodes; the canonical parent
        // must still be the head, with the canonical local transform (Appendix B.1).
        var constraint = TestRigs.ConstraintTwistSkeleton;
        Assert.Equal(HumanoidJoint.Head, constraint.SemanticOf(constraint.ParentOf(HumanoidJoint.LeftEye)));
        Assert.Equal(HumanoidJoint.Head, constraint.SemanticOf(constraint.ParentOf(HumanoidJoint.RightEye)));
        AssertMath.VectorNear(new Vector3(0.06264f, 0.02144f, 0.01732f), constraint.RestLocalPosition(constraint.IndexOf(HumanoidJoint.LeftEye)), 1e-4f, "leftEye canonical local translation");

        // Seed-san has a non-humanoid node between leftLowerArm and leftHand and between leftHand
        // and each finger chain root; the canonical parents must skip those nodes.
        var seed = TestRigs.SeedSanSkeleton;
        Assert.Equal(HumanoidJoint.LeftLowerArm, seed.SemanticOf(seed.ParentOf(HumanoidJoint.LeftHand)));
        Assert.Equal(HumanoidJoint.LeftHand, seed.SemanticOf(seed.ParentOf(HumanoidJoint.LeftIndexProximal)));
        Assert.Equal(HumanoidJoint.LeftHand, seed.SemanticOf(seed.ParentOf(HumanoidJoint.LeftThumbMetacarpal)));
        Assert.False(seed.Has(HumanoidJoint.LeftEye));

        // VRM 0.x: the eyes also sit under adjust nodes (session-free naming: the node tree
        // carries J_Adj_L/R_FaceEyeSet between head and eye).
        var shibu = TestRigs.ShibuSkeleton;
        Assert.Equal(HumanoidJoint.Head, shibu.SemanticOf(shibu.ParentOf(HumanoidJoint.LeftEye)));
        Assert.Equal(HumanoidJoint.Head, shibu.SemanticOf(shibu.ParentOf(HumanoidJoint.RightEye)));
    }

    [Fact]
    public void Vrm0_BoneNames_Map_TheThumbChain_To_Vrm1Names()
    {
        foreach (var skeleton in new[] { TestRigs.ShibuSkeleton, TestRigs.FumiriyaSkeleton, TestRigs.ShinoSkeleton })
        {
            Assert.True(skeleton.Has(HumanoidJoint.LeftThumbMetacarpal));
            Assert.True(skeleton.Has(HumanoidJoint.LeftThumbProximal));
            Assert.True(skeleton.Has(HumanoidJoint.LeftThumbDistal));
            Assert.True(skeleton.Has(HumanoidJoint.RightThumbMetacarpal));
            Assert.True(skeleton.Has(HumanoidJoint.RightThumbProximal));
            Assert.True(skeleton.Has(HumanoidJoint.RightThumbDistal));

            // VRM 0.x leftThumbProximal -> LeftThumbMetacarpal, leftThumbIntermediate ->
            // LeftThumbProximal, leftThumbDistal -> LeftThumbDistal.
            Assert.Equal(HumanoidJoint.LeftThumbMetacarpal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftThumbProximal)));
            Assert.Equal(HumanoidJoint.LeftThumbProximal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftThumbDistal)));
            Assert.Equal(HumanoidJoint.RightThumbMetacarpal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.RightThumbProximal)));
            Assert.Equal(HumanoidJoint.RightThumbProximal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.RightThumbDistal)));
            Assert.True(skeleton.BoneLength(skeleton.IndexOf(HumanoidJoint.LeftThumbMetacarpal), skeleton.IndexOf(HumanoidJoint.LeftThumbProximal)) > 0f);
        }
    }

    [Fact]
    public void Vrm0_RestWorldOrientations_Are_The180DegreeYaw_AndLocalRestRotationsAreIdentity()
    {
        var yaw = new Quaternion(0f, 1f, 0f, 0f);
        foreach (var skeleton in new[] { TestRigs.ShibuSkeleton, TestRigs.FumiriyaSkeleton, TestRigs.ShinoSkeleton })
        {
            for (var i = 0; i < skeleton.Count; i++)
            {
                AssertMath.QuaternionNear(yaw, skeleton.RestWorldRotation(i), 1e-4f, $"VRM 0.x world rest orientation of {skeleton.SemanticOf(i)} on {skeleton.Definition.Name}");
                if (i == skeleton.RootIndex)
                {
                    AssertMath.QuaternionNear(yaw, skeleton.RestLocalRotation(i), 1e-4f, "VRM 0.x hips rest local rotation");
                }
                else
                {
                    AssertMath.QuaternionNear(Quaternion.Identity, skeleton.RestLocalRotation(i), 1e-4f, $"VRM 0.x rest local rotation of {skeleton.SemanticOf(i)}");
                }
            }
        }
    }

    [Fact]
    public void Vrm0_Meta_IsMapped_IntoTheCanonicalMetadata()
    {
        var model = TestRigs.Shibu;
        Assert.Equal("Sendagaya Shibu", model.Metadata.Name);
        Assert.Null(model.Metadata.Author);
        Assert.Equal("CC0", model.Metadata.LicenseName);
        Assert.Null(model.Metadata.LicenseUrl);
        Assert.Equal("Sendagaya Shibu", model.MetaName);
    }

    [Fact]
    public void SyntheticVrm0_Parses_And_IsYawedIntoTheCanonicalFrame()
    {
        var model = VrmAdapter.Read(SyntheticGlb.Build(SyntheticGlb.MinimalVrm0()));
        Assert.Equal(VrmVersion.Vrm0, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        var skeleton = model.Skeleton!;
        Assert.Equal(20, skeleton.Count);

        // The file frame has left limbs at -X and toes behind the ankle (-Z); after the 180-degree
        // yaw the canonical frame has left limbs at +X and toes forward (+Z).
        AssertMath.VectorNear(new Vector3(0.5f, 1.25f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-5f, "synthetic VRM 0.x leftHand after the yaw");
        AssertMath.VectorNear(new Vector3(0.1f, 0.2f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftFoot)), 1e-5f, "synthetic VRM 0.x leftFoot after the yaw");
        AssertMath.VectorNear(new Vector3(0.1f, 0.2f, 0.1f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftToes)), 1e-5f, "synthetic VRM 0.x leftToes after the yaw");
        AssertMath.QuaternionNear(new Quaternion(0f, 1f, 0f, 0f), skeleton.RestWorldRotation(skeleton.RootIndex), 1e-5f, "synthetic VRM 0.x hips world rotation");

        // Thumb chain names: leftThumbProximal -> LeftThumbMetacarpal, leftThumbIntermediate ->
        // LeftThumbProximal, leftThumbDistal -> LeftThumbDistal.
        Assert.True(skeleton.Has(HumanoidJoint.LeftThumbMetacarpal));
        Assert.True(skeleton.Has(HumanoidJoint.LeftThumbProximal));
        Assert.True(skeleton.Has(HumanoidJoint.LeftThumbDistal));
        Assert.Equal(HumanoidJoint.LeftHand, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftThumbMetacarpal)));
        Assert.Equal(HumanoidJoint.LeftThumbMetacarpal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftThumbProximal)));
        Assert.Equal(HumanoidJoint.LeftThumbProximal, skeleton.SemanticOf(skeleton.ParentOf(HumanoidJoint.LeftThumbDistal)));

        Assert.Equal("Synthetic VRM 0.x", model.MetaName);
        Assert.Equal("Test Author", model.Metadata.Author);
        Assert.Equal("CC0", model.Metadata.LicenseName);
        Assert.Equal("https://creativecommons.org/publicdomain/zero/1.0/", model.Metadata.LicenseUrl);
    }

    [Fact]
    public void Vrm0_LocalRotation_OnAHumanoidBone_IsWarned()
    {
        var json = SyntheticGlb.MinimalVrm0(root =>
        {
            root["nodes"]![0]!["rotation"] = new JsonArray(0f, 0.08716f, 0f, 0.99619f);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.Vrm0LocalRotation && d.Joint == HumanoidJoint.Hips && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Vrm0_LocalScale_OnAHumanoidBone_IsWarned()
    {
        var json = SyntheticGlb.MinimalVrm0(root =>
        {
            root["nodes"]![1]!["scale"] = new JsonArray(1.1f, 1.1f, 1.1f);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.Vrm0LocalScale && d.Joint == HumanoidJoint.Spine && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void Vrm0_ThumbMetacarpalName_IsRejected_AsAnUnknownBone()
    {
        var json = SyntheticGlb.MinimalVrm0(root =>
        {
            var humanBones = root["extensions"]!["VRM"]!["humanoid"]!["humanBones"]!.AsArray();
            humanBones[6]!["bone"] = "leftThumbMetacarpal";
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.UnknownBoneName && d.Severity == DiagnosticSeverity.Warning && d.Message.Contains("leftThumbMetacarpal", StringComparison.Ordinal));
        Assert.False(model.Skeleton!.Has(HumanoidJoint.LeftThumbMetacarpal));
        Assert.True(model.Skeleton.Has(HumanoidJoint.LeftThumbProximal));
    }

    [Fact]
    public void NonGlbBytes_Are_Refused_With_ADiagnostic()
    {
        var model = VrmAdapter.Read(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21 });
        Assert.False(model.IsValid);
        Assert.Null(model.Skeleton);
        Assert.Null(model.Version);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.InvalidGlb && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void MissingVrmExtension_Is_Refused_With_ADiagnostic()
    {
        var json = SyntheticGlb.MinimalVrm(root => root.Remove("extensions"));
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Null(model.Version);
        var diagnostic = model.Diagnostics.Single(d => d.Code == DiagnosticCodes.MissingVrmExtension);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains("VRMC_vrm", diagnostic.Message, StringComparison.Ordinal);
        Assert.Contains("VRM 0.x", diagnostic.Message, StringComparison.Ordinal);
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
        Assert.Equal(VrmVersion.Vrm1, model.Version);
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        Assert.Equal(15, model.Skeleton!.Count);
        AssertMath.VectorNear(new Vector3(0f, 1f, 0f), model.Skeleton.RestPosition(model.Skeleton.IndexOf(HumanoidJoint.Hips)), 1e-6f, "synthetic hips");
        AssertMath.VectorNear(new Vector3(0.5f, 1.25f, 0f), model.Skeleton.RestPosition(model.Skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-5f, "synthetic left hand");
    }

    private static void AssertRig(VrmModel model, int count, float height, Vector3 hips, Vector3 head, Vector3 leftHand, Vector3 leftFoot, Vector3 leftToes)
    {
        var skeleton = model.Skeleton!;
        Assert.Equal(count, skeleton.Count);
        AssertMath.ValueNear(height, model.Height, 1e-4, "mesh height");
        AssertMath.VectorNear(hips, skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.Hips)), 1e-4f, "hips");
        AssertMath.VectorNear(head, skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.Head)), 1e-4f, "head");
        AssertMath.VectorNear(leftHand, skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-4f, "leftHand");
        AssertMath.VectorNear(leftFoot, skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftFoot)), 1e-4f, "leftFoot");
        AssertMath.VectorNear(leftToes, skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftToes)), 1e-4f, "leftToes");
    }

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
