using System.Buffers.Binary;
using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Regression tests for defects in the rig validation, the SOMA feature frame, the validation
/// report and the VRMA export/read paths that the rest of the suite did not pin: each test fails
/// if the named guard is disabled or the named input is mishandled.
/// </summary>
public class MutationGapTests
{
    // ---- World transforms and rig validation -------------------------------------------

    [Fact]
    public void WorldTransforms_Apply_AUniformScale_OnTheBoneChain()
    {
        // Scale the hips node by 2: every child offset in the chain doubles.
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            root["nodes"]![0]!["scale"] = new JsonArray(2f, 2f, 2f);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        var skeleton = model.Skeleton!;

        // hips (0,1,0); spine local (0,0.1,0) scaled by 2 -> y 1.2; head local (0,0.2,0) scaled -> 1.6.
        AssertMath.VectorNear(new Vector3(0f, 1.2f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.Spine)), 1e-5f, "scaled spine position");
        AssertMath.VectorNear(new Vector3(0f, 1.6f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.Head)), 1e-5f, "scaled head position");
        // leftHand rest world (1.0, 1.5, 0) when every offset is doubled.
        AssertMath.VectorNear(new Vector3(1.0f, 1.5f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-5f, "scaled left hand position");
    }

    [Fact]
    public void WorldTransforms_Apply_ANonUniformScale_OnANonHumanoidParent()
    {
        // Insert a non-humanoid adjust node with scale (2, 1, 1) between leftLowerArm and leftHand.
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            var nodes = root["nodes"]!.AsArray();
            var adjustIndex = nodes.Count;
            nodes.Add(new JsonObject
            {
                ["name"] = "handAdjust",
                ["translation"] = new JsonArray(0f, 0f, 0f),
                ["scale"] = new JsonArray(2f, 1f, 1f),
                ["children"] = new JsonArray(5),
            });
            // leftLowerArm is node 4; its only child was leftHand (node 5).
            nodes[4]!["children"] = new JsonArray(adjustIndex);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.True(model.IsValid, string.Join(Environment.NewLine, model.Diagnostics));
        var skeleton = model.Skeleton!;

        // leftHand's local x offset 0.2 is scaled by 2: x = 0.1 + 0.2 + 0.4 = 0.7, not 0.5.
        AssertMath.VectorNear(new Vector3(0.7f, 1.25f, 0f), skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftHand)), 1e-5f, "non-uniformly scaled hand position");
    }

    [Fact]
    public void MirroredRig_WithSwappedLeftAndRightBones_IsRejected_As_AHandednessFailure()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            var humanBones = root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!.AsObject();
            foreach (var (left, right) in new[]
                     {
                         ("leftUpperArm", "rightUpperArm"),
                         ("leftLowerArm", "rightLowerArm"),
                         ("leftHand", "rightHand"),
                         ("leftUpperLeg", "rightUpperLeg"),
                         ("leftLowerLeg", "rightLowerLeg"),
                         ("leftFoot", "rightFoot"),
                     })
            {
                var leftNode = humanBones[left]!["node"];
                var rightNode = humanBones[right]!["node"];
                humanBones[left]!["node"] = rightNode!.DeepClone();
                humanBones[right]!["node"] = leftNode!.DeepClone();
            }
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.Handedness && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void NonUniformScale_OnAHumanoidBone_IsFlagged()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            root["nodes"]![1]!["scale"] = new JsonArray(1f, 2f, 1f);
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.NonUniformScale && d.Joint == HumanoidJoint.Spine);
    }

    [Fact]
    public void RightToesBehind_TheRightAnkle_AreRefused_As_AForwardAxisFailure()
    {
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            var nodes = root["nodes"]!.AsArray();
            nodes.Add(new JsonObject
            {
                ["name"] = "rightToes",
                ["translation"] = new JsonArray(0f, -0.05f, -0.1f),
            });
            var toesIndex = nodes.Count - 1;
            var rightFoot = nodes[14]!;
            rightFoot["children"] = new JsonArray(toesIndex);
            root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!["rightToes"] = new JsonObject { ["node"] = toesIndex };
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.ForwardAxis && d.Joint == HumanoidJoint.RightToes);
    }

    [Fact]
    public void WronglyFacingRig_WithoutToes_IsRefused_As_AForwardAxisFailure()
    {
        // Turn the whole synthetic rig 180 degrees about Y; it has no toes, so the facing check
        // must fall back to the left/right foot placement.
        var json = SyntheticGlb.MinimalVrm(root =>
        {
            foreach (var item in root["nodes"]!.AsArray())
            {
                var node = item!.AsObject();
                if (node["translation"] is not JsonArray translation || translation.Count < 3)
                {
                    continue;
                }

                translation[0] = -translation[0]!.GetValue<float>();
                translation[2] = -translation[2]!.GetValue<float>();
            }
        });
        var model = VrmAdapter.Read(SyntheticGlb.Build(json));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.ForwardAxis && d.Severity == DiagnosticSeverity.Error);
    }

    // ---- SOMA feature frame -----------------------------------------------------------

    [Fact]
    public void HeadingRate_IsWrapped_Across_TheBranchCut()
    {
        var skeleton = SomaAdapter.Skeleton;
        var poseA = skeleton.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Hips] = TestPoses.Y(179f),
        });
        var poseB = skeleton.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Hips] = TestPoses.Y(-179f),
        });

        var positionsA = skeleton.JointPositions(poseA);
        var positionsB = skeleton.JointPositions(poseB);
        var headingA = SomaAdapter.HeadingFromLegs(positionsA[22], positionsA[26]);
        var headingB = SomaAdapter.HeadingFromLegs(positionsB[22], positionsB[26]);
        var expected = Math.Atan2(Math.Sin(headingB - headingA), Math.Cos(headingB - headingA)) * SomaAdapter.SampleRateHz;

        var frame = SomaAdapter.EncodeFrame(poseA, poseB);
        Assert.True(Math.Abs(Math.Atan2(Math.Sin(headingB - headingA), Math.Cos(headingB - headingA))) < 0.1, "the two headings straddle the branch cut");
        AssertMath.ValueNear(expected, frame.LocalRootValues[0], 1e-3, "wrapped heading rate across +/-180 degrees");
        Assert.True(Math.Abs(frame.LocalRootValues[0]) < 2.0, $"wrapped heading rate is small, got {frame.LocalRootValues[0]}");
    }

    // ---- Validation report -------------------------------------------------------------

    [Fact]
    public void ContactHeightChanges_Detect_ARaisedContact()
    {
        var skeleton = SomaAdapter.Skeleton;
        var rest = skeleton.RestPose();
        var lifted = skeleton.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftUpperLeg] = TestPoses.X(-40f),
            [HumanoidJoint.LeftLowerLeg] = TestPoses.X(60f),
        });

        var changes = ValidationMetrics.ContactHeightChanges(skeleton, lifted, skeleton, rest);
        Assert.Equal(4, changes.Count);
        Assert.True(Math.Abs(changes[HumanoidJoint.LeftFoot]) > 0.05, $"left foot gap change {changes[HumanoidJoint.LeftFoot]:0.######} m");
        Assert.True(Math.Abs(changes[HumanoidJoint.LeftToes]) > 0.05, $"left toes gap change {changes[HumanoidJoint.LeftToes]:0.000000} m");
    }

    [Fact]
    public void Passes_Rejects_ARotationOnlyError()
    {
        var rig = TestRigs.DefaultSkeleton;
        var reference = rig.RestPose();
        // LeftMiddleDistal is a leaf: rotating it moves no joint position, so position error is 0.
        var rotated = rig.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.LeftMiddleDistal] = TestPoses.Z(30f),
        });
        var report = ValidationMetrics.Compare(rig, reference, rotated);
        Assert.True(report.MaxPositionErrorMetres <= 1e-5, report.Describe());
        Assert.True(report.MaxRotationErrorDegrees > 20.0, report.Describe());
        Assert.False(report.Passes(), "a rotation-only error above the bar must fail Passes()");
    }

    [Fact]
    public void Passes_Rejects_APositionOnlyError()
    {
        var rig = TestRigs.DefaultSkeleton;
        var reference = rig.RestPose();
        // A root translation shift leaves every world rotation unchanged and moves every joint.
        var shifted = new Pose((Quaternion[])reference.LocalRotations.Clone(), reference.RootTranslation + new Vector3(0.05f, 0f, 0f));
        var report = ValidationMetrics.Compare(rig, reference, shifted);
        Assert.True(report.MaxRotationErrorDegrees <= 1e-6, report.Describe());
        Assert.True(report.MaxPositionErrorMetres > 0.04, report.Describe());
        Assert.False(report.Passes(), "a position-only error above the bar must fail Passes()");
    }

    // ---- VRMA export and read ----------------------------------------------------------

    [Fact]
    public void Export_TimeSamples_Follow_TheRequestedSampleRate()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var posed = vrm.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Head] = TestPoses.X(15f),
        });
        var bytes = VrmaExporter.Export(vrm, new[] { rest, posed, rest }, 60f);
        var clip = VrmaReader.Read(bytes);

        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(3, clip.SampleTimes.Length);
        AssertMath.ValueNear(1.0 / 60.0, clip.SampleTimes[1], 1e-6, "60 fps sample 1 time");
        AssertMath.ValueNear(2.0 / 60.0, clip.SampleTimes[2], 1e-6, "60 fps sample 2 time");
    }

    [Fact]
    public void VrmaReader_Respects_ANonZeroAccessorByteOffset()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var posed = vrm.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Head] = TestPoses.X(25f),
            [HumanoidJoint.LeftUpperArm] = TestPoses.Z(-60f),
        });
        var bytes = VrmaExporter.Export(vrm, new[] { rest, posed }, 30f);
        var baseline = VrmaReader.Read(bytes);
        Assert.True(baseline.IsValid, string.Join(Environment.NewLine, baseline.Diagnostics));

        var patched = AddAccessorByteOffsetToEveryAccessor(bytes, 8);
        var clip = VrmaReader.Read(patched);
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(baseline.Samples.Count, clip.Samples.Count);
        var skeleton = baseline.Skeleton!;
        for (var frame = 0; frame < baseline.Samples.Count; frame++)
        {
            AssertMath.VectorNear(baseline.Samples[frame].RootTranslation, clip.Samples[frame].RootTranslation, 1e-5f, $"frame {frame} root translation");
            var a = skeleton.WorldRotations(baseline.Samples[frame]);
            var b = skeleton.WorldRotations(clip.Samples[frame]);
            for (var i = 0; i < skeleton.Count; i++)
            {
                var angle = QuaternionMath.AngleBetweenDegrees(a[i], b[i]);
                Assert.True(angle <= 1e-3, $"frame {frame} joint {skeleton.SemanticOf(i)} world rotation differs by {angle:0.######} deg with accessor byteOffset");
            }
        }
    }

    [Fact]
    public void VrmaReader_Ignores_AndReports_ATranslationChannel_OnANonHipsBone()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        var bytes = VrmaExporter.Export(vrm, pose);
        var baseline = VrmaReader.Read(bytes);
        Assert.True(baseline.IsValid, string.Join(Environment.NewLine, baseline.Diagnostics));

        var json = SyntheticGlb.ReadGlbJson(bytes, out var bin);
        var accessors = json["accessors"]!.AsArray();
        var views = json["bufferViews"]!.AsArray();
        var newBin = new byte[bin.Length + 12];
        bin.CopyTo(newBin, 0);
        BinaryPrimitives.WriteSingleLittleEndian(newBin.AsSpan(bin.Length), 0.3f);
        BinaryPrimitives.WriteSingleLittleEndian(newBin.AsSpan(bin.Length + 4), 0.4f);
        BinaryPrimitives.WriteSingleLittleEndian(newBin.AsSpan(bin.Length + 8), 0.5f);

        var accessorIndex = accessors.Count;
        accessors.Add(new JsonObject
        {
            ["bufferView"] = views.Count,
            ["componentType"] = 5126,
            ["count"] = 1,
            ["type"] = "VEC3",
        });
        views.Add(new JsonObject
        {
            ["buffer"] = 0,
            ["byteOffset"] = bin.Length,
            ["byteLength"] = 12,
        });
        json["buffers"]![0]!["byteLength"] = newBin.Length;

        var animation = json["animations"]![0]!.AsObject();
        var channels = animation["channels"]!.AsArray();
        var samplers = animation["samplers"]!.AsArray();
        var headNode = json["extensions"]!["VRMC_vrm_animation"]!["humanoid"]!["humanBones"]!["head"]!["node"]!.GetValue<int>();
        var timeAccessor = samplers[0]!["input"]!.GetValue<int>();
        channels.Add(new JsonObject
        {
            ["sampler"] = samplers.Count,
            ["target"] = new JsonObject { ["node"] = headNode, ["path"] = "translation" },
        });
        samplers.Add(new JsonObject
        {
            ["input"] = timeAccessor,
            ["output"] = accessorIndex,
            ["interpolation"] = "LINEAR",
        });

        var clip = VrmaReader.Read(SyntheticGlb.Build(json, newBin));
        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Contains(clip.Diagnostics, d => d.Code == DiagnosticCodes.VrmaChannelIgnored && d.Joint == HumanoidJoint.Head);
        Assert.Equal(1, clip.TranslationChannelCount);
        AssertMath.VectorNear(pose.RootTranslation, clip.Samples[0].RootTranslation, 1e-5f, "hips translation stayed the hips translation");
    }

    private static byte[] AddAccessorByteOffsetToEveryAccessor(byte[] glb, int pad)
    {
        var json = SyntheticGlb.ReadGlbJson(glb, out var bin);
        var accessors = json["accessors"]!.AsArray();
        var views = json["bufferViews"]!.AsArray();
        Assert.Equal(views.Count, accessors.Count);

        var newBin = new byte[bin.Length + views.Count * pad];
        for (var i = 0; i < views.Count; i++)
        {
            var view = views[i]!.AsObject();
            var oldOffset = view["byteOffset"]!.GetValue<int>();
            var oldLength = view["byteLength"]!.GetValue<int>();
            var newOffset = oldOffset + i * pad;
            Array.Copy(bin, oldOffset, newBin, newOffset + pad, oldLength);
            // The pad bytes stay zero: if the reader ignored accessor.byteOffset it would read
            // them as the first floats of the accessor.
            view["byteOffset"] = newOffset;
            view["byteLength"] = oldLength + pad;
            accessors[i]!["byteOffset"] = pad;
        }

        json["buffers"]![0]!["byteLength"] = newBin.Length;
        return SyntheticGlb.Build(json, newBin);
    }
}
