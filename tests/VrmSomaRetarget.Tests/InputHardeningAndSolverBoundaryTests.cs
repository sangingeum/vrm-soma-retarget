using System.Buffers.Binary;
using System.Text.Json.Nodes;
using VrmSomaRetarget.Clips;
using VrmSomaRetarget.Producers;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Regression tests pinning input-hardening, non-finite rejection, solver missing-bone safety,
/// duplicate humanoid bone-node detection, and CLI error-reporting contracts.
/// </summary>
public class InputHardeningAndSolverBoundaryTests
{
    [Fact]
    public void VrmaReader_NonFiniteRotationOrTranslationChannel_IsRefusedWithErrorDiagnostic()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var exported = VrmaExporter.Export(vrm, vrm.RestPose());

        // Corrupt the first rotation output accessor (accessor 1, right after time accessor 0) with NaN.
        var rotJson = SyntheticGlb.ReadGlbJson(exported, out var rotBin);
        var rotViewIndex = rotJson["accessors"]![1]!["bufferView"]!.GetValue<int>();
        var rotByteOffset = rotJson["bufferViews"]![rotViewIndex]!["byteOffset"]!.GetValue<int>();
        BinaryPrimitives.WriteInt32LittleEndian(
            rotBin.AsSpan(rotByteOffset, 4),
            BitConverter.SingleToInt32Bits(float.NaN));

        var rotClip = VrmaReader.Read(SyntheticGlb.Build(rotJson, rotBin));
        Assert.False(rotClip.IsValid, "a VRMA rotation channel carrying NaN must not validate");
        Assert.Contains(
            rotClip.Diagnostics,
            d => d.Code == DiagnosticCodes.MalformedGltf && d.Severity == DiagnosticSeverity.Error);
        Assert.All(
            rotClip.Samples[0].LocalRotations,
            q => Assert.True(float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W)));

        // Corrupt the hips translation output accessor (the last accessor) with +Infinity.
        var transJson = SyntheticGlb.ReadGlbJson(exported, out var transBin);
        var accessors = transJson["accessors"]!.AsArray();
        var transViewIndex = accessors[^1]!["bufferView"]!.GetValue<int>();
        var transByteOffset = transJson["bufferViews"]![transViewIndex]!["byteOffset"]!.GetValue<int>();
        BinaryPrimitives.WriteInt32LittleEndian(
            transBin.AsSpan(transByteOffset, 4),
            BitConverter.SingleToInt32Bits(float.PositiveInfinity));

        var transClip = VrmaReader.Read(SyntheticGlb.Build(transJson, transBin));
        Assert.False(transClip.IsValid, "a VRMA translation channel carrying Infinity must not validate");
        Assert.Contains(
            transClip.Diagnostics,
            d => d.Code == DiagnosticCodes.MalformedGltf && d.Severity == DiagnosticSeverity.Error);
        var root = transClip.Samples[0].RootTranslation;
        Assert.True(float.IsFinite(root.X) && float.IsFinite(root.Y) && float.IsFinite(root.Z));
    }

    [Fact]
    public void VrmaExporter_NonFiniteSampleRate_ThrowsArgumentOutOfRangeException()
    {
        var vrm = TestRigs.DefaultSkeleton;
        var rest = vrm.RestPose();
        var samples = new[] { rest, rest };

        var nanError = Assert.Throws<ArgumentOutOfRangeException>(
            () => VrmaExporter.Export(vrm, samples, float.NaN));
        Assert.Equal("sampleRateHz", nanError.ParamName);

        var infError = Assert.Throws<ArgumentOutOfRangeException>(
            () => VrmaExporter.Export(vrm, samples, float.PositiveInfinity));
        Assert.Equal("sampleRateHz", infError.ParamName);
    }

    [Fact]
    public void FootContactSolver_TargetMissingFootChain_SkipsMissingLegWithoutThrowing()
    {
        var full = TestRigs.DefaultSkeleton.Definition;
        var filtered = new List<JointDefinition>();
        var indexMap = new Dictionary<int, int>();
        for (var i = 0; i < full.Joints.Count; i++)
        {
            var joint = full.Joints[i];
            if (joint.Semantic is HumanoidJoint.RightFoot or HumanoidJoint.RightToes)
            {
                continue;
            }

            var parent = joint.ParentIndex < 0 ? -1 : indexMap[joint.ParentIndex];
            indexMap[i] = filtered.Count;
            filtered.Add(new JointDefinition(joint.Semantic, parent, joint.RestPosition, joint.RestRotation));
        }

        var partialTarget = new Skeleton(new SkeletonDefinition("partial-leg", filtered, 0, full.Height));
        var soma = SomaAdapter.Skeleton;
        var restSoma = SomaAdapter.Encode(soma.RestPose());
        var frames = Enumerable.Repeat(restSoma, 12).ToArray();
        var clip = new SomaClip("rest-12", 30f, frames);

        var result = TransferClip.Transfer(clip, partialTarget, new ContactIkOptions { FloorClamp = true });
        Assert.True(result.ContactIkApplied);
        Assert.Equal(12, result.FrameCount);
        foreach (var pose in result.Poses)
        {
            Assert.True(
                float.IsFinite(pose.RootTranslation.X)
                && float.IsFinite(pose.RootTranslation.Y)
                && float.IsFinite(pose.RootTranslation.Z));
            Assert.All(
                pose.LocalRotations,
                q => Assert.True(float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W)));
        }
    }

    [Fact]
    public void ContactClassify_NonFiniteOrNegativeSpeed_ThrowsArgumentOutOfRangeException_AndMetricsSkipNonFiniteContacts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Classify(float.NaN, 0f));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Classify(0f, float.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => Contact.Classify(0f, -0.01f));

        var soma = SomaAdapter.Skeleton;
        var rest = soma.RestPose();
        var nanPose = new Pose((Quaternion[])rest.LocalRotations.Clone(), new Vector3(0f, float.NaN, 0f));
        var report = SourceRelativeMetrics.Evaluate(
            soma,
            soma,
            new[] { nanPose, rest },
            new[] { nanPose, rest },
            plantedJointsPerFrame: null,
            fps: 30f);

        Assert.False(report.Passes());
        Assert.Equal(0, report.PlantedJointFrameCount);
    }

    [Fact]
    public void SomaClip_UnknownRestReference_ThrowsArgumentOutOfRangeException()
    {
        var frame = SomaAdapter.Encode(SomaAdapter.Skeleton.RestPose());
        var error = Assert.Throws<ArgumentOutOfRangeException>(
            () => new SomaClip("invalid-ref", 30f, new[] { frame }, restReference: (SomaRestReference)99));
        Assert.Equal("restReference", error.ParamName);
    }

    [Fact]
    public void SomaMotionBricksDecoder_NonFiniteEndpointGuides_ThrowArgumentException()
    {
        var soma = SomaAdapter.Skeleton;
        var rest = SomaAdapter.Encode(soma.RestPose());
        var sixD = SomaAdapter.ToRotation6D(rest);
        var rows = new float[24 * SomaMotionBricksDecoder.FrameLength];
        for (var r = 0; r < 24; r++)
        {
            var baseOffset = r * SomaMotionBricksDecoder.FrameLength;
            rows[baseOffset + 1] = rest.Positions[0].Y;
            rows[baseOffset + 3] = 1f;
            Array.Copy(sixD, 0, rows, baseOffset + SomaMotionBricksDecoder.RotationOffset, sixD.Length);
        }

        var tensor = new SomaMotionBricksTensor(rows, 24, 6);

        var nanRootPositions = (Vector3[])rest.Positions.Clone();
        nanRootPositions[0] = new Vector3(float.NaN, 1f, 0f);
        var badStart = new SomaPose(nanRootPositions, (Quaternion[])rest.GlobalRotations.Clone());
        Assert.Throws<ArgumentException>(() => SomaMotionBricksDecoder.Decode(
            tensor,
            new SomaMotionBricksDecodeOptions { StartGuide = badStart, EndGuide = rest }));

        var nanRotations = (Quaternion[])rest.GlobalRotations.Clone();
        nanRotations[3] = new Quaternion(float.NaN, 0f, 0f, 1f);
        var badEnd = new SomaPose((Vector3[])rest.Positions.Clone(), nanRotations);
        Assert.Throws<ArgumentException>(() => SomaMotionBricksDecoder.Decode(
            tensor,
            new SomaMotionBricksDecodeOptions { StartGuide = rest, EndGuide = badEnd }));
    }

    [Fact]
    public void SourceClip_ZeroRotationAxisAtZeroDegrees_LoadsAsIdentity_AndMalformedVectorsThrowInvalidDataException()
    {
        using var temp = new CliTestHarness();
        var zeroAxisZeroDeg = temp.PathOf("zero-axis.json");
        File.WriteAllText(zeroAxisZeroDeg, """
            {
              "name": "zero_axis_identity",
              "fps": 30,
              "frameCount": 2,
              "keyframes": [
                { "frame": 0, "rootOffset": [0, 0, 0], "rotations": { "Hips": { "axis": [0, 0, 0], "degrees": 0 } } },
                { "frame": 1, "rootOffset": [0, 0, 0], "rotations": {} }
              ],
              "phases": [],
              "captures": []
            }
            """);

        var loaded = SourceClip.Load(zeroAxisZeroDeg);
        var somaClip = loaded.ToSomaClip();
        Assert.All(
            somaClip.Frames[0].GlobalRotations,
            q => Assert.True(float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W)));

        var zeroAxisNonZeroDeg = temp.PathOf("zero-axis-nonzero-deg.json");
        File.WriteAllText(zeroAxisNonZeroDeg, """
            {
              "name": "bad_axis",
              "fps": 30,
              "frameCount": 2,
              "keyframes": [
                { "frame": 0, "rootOffset": [0, 0, 0], "rotations": { "Hips": { "axis": [0, 0, 0], "degrees": 45 } } },
                { "frame": 1, "rootOffset": [0, 0, 0], "rotations": {} }
              ],
              "phases": [],
              "captures": []
            }
            """);
        Assert.Throws<InvalidDataException>(() => SourceClip.Load(zeroAxisNonZeroDeg));

        var shortOffset = temp.PathOf("short-offset.json");
        File.WriteAllText(shortOffset, """
            {
              "name": "short_offset",
              "fps": 30,
              "frameCount": 2,
              "keyframes": [
                { "frame": 0, "rootOffset": [0], "rotations": {} },
                { "frame": 1, "rootOffset": [0, 0, 0], "rotations": {} }
              ],
              "phases": [],
              "captures": []
            }
            """);
        Assert.Throws<InvalidDataException>(() => SourceClip.Load(shortOffset));
    }

    [Fact]
    public void VrmAdapter_DuplicateNodeInHumanBones_IsRefusedWithErrorDiagnostic()
    {
        var vrm1 = SyntheticGlb.MinimalVrm(root =>
        {
            var humanBones = root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!.AsObject();
            var spineNode = humanBones["spine"]!["node"]!.GetValue<int>();
            humanBones["chest"] = new JsonObject { ["node"] = spineNode };
        });
        var model1 = VrmAdapter.Read(SyntheticGlb.Build(vrm1));
        Assert.False(model1.IsValid, "VRM 1.0 mapping two humanoid bones to the same node must not validate");
        Assert.Contains(model1.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);

        var vrm0 = SyntheticGlb.MinimalVrm0(root =>
        {
            var humanBones = root["extensions"]!["VRM"]!["humanoid"]!["humanBones"]!.AsArray();
            humanBones.Add(new JsonObject { ["bone"] = "chest", ["node"] = 1 });
        });
        var model0 = VrmAdapter.Read(SyntheticGlb.Build(vrm0));
        Assert.False(model0.IsValid, "VRM 0.x mapping two humanoid bones to the same node must not validate");
        Assert.Contains(model0.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void RetargetCli_InvalidKeyframeParameters_WritesErrorReportWithRequestedOptionsInsteadOfThrowing()
    {
        using var temp = new CliTestHarness();
        var badClip = temp.PathOf("zero-fps.json");
        File.WriteAllText(badClip, """
            {
              "name": "zero_fps",
              "fps": 0,
              "frameCount": 2,
              "keyframes": [
                { "frame": 0, "rootOffset": [0, 0, 0], "rotations": {} },
                { "frame": 1, "rootOffset": [0, 0, 0], "rotations": {} }
              ],
              "phases": [],
              "captures": []
            }
            """);

        var outPath = temp.PathOf("out.vrma");
        var reportPath = temp.PathOf("report.json");
        var (exit, _, stderr) = CliTestHarness.Run(
            badClip,
            "--avatar", CliTestHarness.Vrm("Seed-san.vrm"),
            "--out", outPath,
            "--report", reportPath,
            "--convention", "tpose",
            "--rest-reference", "somax");

        Assert.Equal(1, exit);
        Assert.Contains("CLI_SOURCE_READ", stderr);
        Assert.False(File.Exists(outPath));
        Assert.True(File.Exists(reportPath));

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("error", root.GetProperty("status").GetString());
        var options = root.GetProperty("options");
        Assert.Equal("tpose", options.GetProperty("convention").GetString());
        Assert.Equal("flag", options.GetProperty("conventionSource").GetString());
        Assert.Equal("somax", options.GetProperty("restReference").GetString());
        Assert.Equal("flag", options.GetProperty("restReferenceSource").GetString());
    }
}
