using System.Buffers.Binary;
using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// T10 of the implementation contract: the VRMA exporter writes a parseable glTF 2.0 binary
/// with the <c>VRMC_vrm_animation</c> extension that <see cref="VrmaReader"/> reads back.
/// </summary>
public class VrmaExportTests
{
    [Fact]
    public void Export_Produces_A_Parseable_Glb_With_TheExtension_And_Channels()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        var bytes = VrmaExporter.Export(vrm, pose);

        var root = ParseGlbJson(bytes, out var bin);
        Assert.True(bin.Length > 0, "the exported file should have a BIN chunk");

        var extensionsUsed = root.GetProperty("extensionsUsed").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Contains("VRMC_vrm_animation", extensionsUsed);

        var extension = root.GetProperty("extensions").GetProperty("VRMC_vrm_animation");
        Assert.Equal("1.0", extension.GetProperty("specVersion").GetString());
        var humanBones = extension.GetProperty("humanoid").GetProperty("humanBones");
        var nodes = root.GetProperty("nodes");
        var nodeCount = nodes.GetArrayLength();

        var boneNodes = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var property in humanBones.EnumerateObject())
        {
            var node = property.Value.GetProperty("node").GetInt32();
            Assert.InRange(node, 0, nodeCount - 1);
            boneNodes[property.Name] = node;
        }

        Assert.DoesNotContain("leftEye", boneNodes.Keys);
        Assert.DoesNotContain("rightEye", boneNodes.Keys);
        Assert.Equal(52, boneNodes.Count);
        Assert.Equal(52, nodeCount);
        foreach (var required in new[] { "hips", "spine", "head", "leftUpperArm", "leftLowerArm", "leftHand", "rightUpperArm", "rightLowerArm", "rightHand", "leftUpperLeg", "leftLowerLeg", "leftFoot", "rightUpperLeg", "rightLowerLeg", "rightFoot" })
        {
            Assert.Contains(required, boneNodes.Keys);
        }

        // The humanoid node hierarchy is at the T-pose: the hips node carries the rest hips transform.
        var hipsNode = nodes[boneNodes["hips"]];
        var hipsTranslation = hipsNode.GetProperty("translation").EnumerateArray().Select(e => e.GetSingle()).ToArray();
        AssertMath.VectorNear(vrm.RestLocalPosition(vrm.IndexOf(HumanoidJoint.Hips)), new Vector3(hipsTranslation[0], hipsTranslation[1], hipsTranslation[2]), 1e-5f, "hips node translation");
        var hipsRotation = hipsNode.GetProperty("rotation").EnumerateArray().Select(e => e.GetSingle()).ToArray();
        AssertMath.QuaternionNear(vrm.RestLocalRotation(vrm.IndexOf(HumanoidJoint.Hips)), new Quaternion(hipsRotation[0], hipsRotation[1], hipsRotation[2], hipsRotation[3]), 1e-5f, "hips node rotation");
        Assert.Equal(0, root.GetProperty("scenes")[0].GetProperty("nodes")[0].GetInt32());
        Assert.Equal(0, boneNodes["hips"]);

        // Channels: rotation for every humanoid bone, one translation for hips, no scale.
        var animation = root.GetProperty("animations")[0];
        var channels = animation.GetProperty("channels").EnumerateArray().ToArray();
        var rotationChannels = 0;
        var translationChannels = 0;
        foreach (var channel in channels)
        {
            var path = channel.GetProperty("target").GetProperty("path").GetString();
            var node = channel.GetProperty("target").GetProperty("node").GetInt32();
            switch (path)
            {
                case "rotation":
                    rotationChannels++;
                    break;
                case "translation":
                    translationChannels++;
                    Assert.Equal(boneNodes["hips"], node);
                    break;
                default:
                    Assert.Fail($"unexpected channel path {path}");
                    break;
            }
        }

        Assert.Equal(52, rotationChannels);
        Assert.Equal(1, translationChannels);
        Assert.Equal(53, channels.Length);
        Assert.Equal(channels.Length, animation.GetProperty("samplers").GetArrayLength());
    }

    [Fact]
    public void Export_ReReads_With_TheVrmaReader_And_Reproduces_ThePose()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var pose = TestPoses.ModerateVrmPose(vrm);
        var bytes = VrmaExporter.Export(vrm, pose);
        var clip = VrmaReader.Read(bytes);

        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(52, clip.Skeleton!.Count);
        Assert.Single(clip.Samples);
        AssertMath.ValueNear(0.0, clip.SampleTimes[0], 1e-6, "sample time");
        Assert.Equal(52, clip.RotationChannelCount);
        Assert.Equal(1, clip.TranslationChannelCount);

        var reread = clip.Samples[0];
        AssertMath.VectorNear(pose.RootTranslation, reread.RootTranslation, 1e-5f, "hips translation");

        var originalWorld = vrm.WorldRotations(pose);
        var rereadWorld = clip.Skeleton.WorldRotations(reread);
        double maxAngle = 0.0;
        foreach (var joint in clip.Skeleton.Definition.Joints.Select(j => j.Semantic))
        {
            var originalIndex = vrm.IndexOf(joint);
            var rereadIndex = clip.Skeleton.IndexOf(joint);
            Assert.True(originalIndex >= 0, $"joint {joint} should exist on the original skeleton");
            AssertMath.QuaternionNear(pose.LocalRotations[originalIndex], reread.LocalRotations[rereadIndex], 1e-5f, $"local rotation of {joint}");
            maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(originalWorld[originalIndex], rereadWorld[rereadIndex]));
        }

        Assert.True(maxAngle <= 1e-3, $"re-read world orientation max error {maxAngle:0.######} deg");
    }

    [Fact]
    public void Export_Of_ARetargetedPose_ReReads_On_TheSameSkeleton()
    {
        // The path the library exists for: SOMA motion -> VRM pose -> .vrma.
        var vrm = TestRigs.DefaultSkeleton;
        var retargeted = RetargetCore.Transfer(TestPoses.ModerateSomaPose(), SomaAdapter.Skeleton, vrm);
        var bytes = VrmaExporter.Export(vrm, retargeted.Pose);
        var clip = VrmaReader.Read(bytes);

        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        var reread = clip.Samples[0];
        var originalWorld = vrm.WorldRotations(retargeted.Pose);
        var rereadWorld = clip.Skeleton!.WorldRotations(reread);
        double maxAngle = 0.0;
        foreach (var joint in clip.Skeleton.Definition.Joints.Select(j => j.Semantic))
        {
            maxAngle = Math.Max(maxAngle, QuaternionMath.AngleBetweenDegrees(originalWorld[vrm.IndexOf(joint)], rereadWorld[clip.Skeleton.IndexOf(joint)]));
        }

        Assert.True(maxAngle <= 1e-3, $"retargeted pose re-read world orientation max error {maxAngle:0.6} deg");
    }

    [Fact]
    public void Export_Of_AClip_Writes_OneSamplePerFrame()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var poseB = TestPoses.ModerateVrmPose(vrm);
        var poseC = vrm.PoseFromNormalizedRotations(new Dictionary<HumanoidJoint, Quaternion>
        {
            [HumanoidJoint.Head] = TestPoses.X(20f),
        });
        var bytes = VrmaExporter.Export(vrm, new[] { rest, poseB, poseC }, 30f);
        var clip = VrmaReader.Read(bytes);

        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(3, clip.Samples.Count);
        AssertMath.ValueNear(0.0, clip.SampleTimes[0], 1e-6, "sample 0 time");
        AssertMath.ValueNear(1.0 / 30.0, clip.SampleTimes[1], 1e-6, "sample 1 time");
        AssertMath.ValueNear(2.0 / 30.0, clip.SampleTimes[2], 1e-6, "sample 2 time");

        var headIndex = clip.Skeleton!.IndexOf(HumanoidJoint.Head);
        AssertMath.QuaternionNear(vrm.RestLocalRotation(vrm.IndexOf(HumanoidJoint.Head)), clip.Samples[0].LocalRotations[headIndex], 1e-5f, "frame 0 head");
        AssertMath.QuaternionNear(poseB.LocalRotations[vrm.IndexOf(HumanoidJoint.Head)], clip.Samples[1].LocalRotations[headIndex], 1e-5f, "frame 1 head");
        AssertMath.QuaternionNear(poseC.LocalRotations[vrm.IndexOf(HumanoidJoint.Head)], clip.Samples[2].LocalRotations[headIndex], 1e-5f, "frame 2 head");
    }

    [Fact]
    public void Export_On_TheShortFixture_Has_TwentyOne_Nodes_And_NoEyes()
    {
        var wick = TestRigs.WickSkeleton;
        var pose = TestPoses.ModerateVrmPose(wick);
        var bytes = VrmaExporter.Export(wick, pose);
        var clip = VrmaReader.Read(bytes);

        Assert.True(clip.IsValid, string.Join(Environment.NewLine, clip.Diagnostics));
        Assert.Equal(21, clip.Skeleton!.Count);
        Assert.Equal(21, clip.RotationChannelCount);
        Assert.Equal(1, clip.TranslationChannelCount);
    }

    [Fact]
    public void Export_Refuses_A_NonVrmSkeleton()
    {
        Assert.Throws<ArgumentException>(() => VrmaExporter.Export(SomaAdapter.Skeleton, SomaAdapter.Skeleton.RestPose()));
    }

    private static JsonElement ParseGlbJson(byte[] bytes, out byte[] bin)
    {
        Assert.True(bytes.Length >= 20, "GLB too short");
        Assert.Equal(0x46546C67u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)));
        Assert.Equal((uint)bytes.Length, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));

        var offset = 12;
        JsonDocument? document = null;
        bin = Array.Empty<byte>();
        while (offset + 8 <= bytes.Length)
        {
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
            var type = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
            offset += 8;
            Assert.InRange(offset + length, 0, bytes.Length);
            if (type == 0x4E4F534Au)
            {
                document = JsonDocument.Parse(bytes.AsMemory(offset, length));
            }
            else if (type == 0x004E4942u)
            {
                bin = bytes.AsSpan(offset, length).ToArray();
            }

            offset = (offset + length + 3) & ~3;
        }

        Assert.NotNull(document);
        return document!.RootElement.Clone();
    }
}
