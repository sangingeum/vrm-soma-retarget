using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// End-to-end runs of the <c>retarget</c> command-line tool in-process: each source format
/// (Kimodo NPZ, MotionBricks tensor, keyframe JSON) becomes a <c>.vrma</c> that reads back
/// through <see cref="VrmaReader"/> and a JSON report with the clip, avatar, options, deduped
/// diagnostics and source-relative metrics.
/// </summary>
public class RetargetCliEndToEndTests
{
    private static readonly string[] Limbs =
    {
        "LeftUpperArm->LeftLowerArm",
        "LeftLowerArm->LeftHand",
        "RightUpperArm->RightLowerArm",
        "RightLowerArm->RightHand",
        "LeftUpperLeg->LeftLowerLeg",
        "LeftLowerLeg->LeftFoot",
        "RightUpperLeg->RightLowerLeg",
        "RightLowerLeg->RightFoot",
    };

    [Fact]
    public void KimodoNpz_EndToEnd_WritesVrmaAndReport()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("kimodo.vrma");
        var reportPath = temp.PathOf("kimodo.report.json");
        var (exit, stdout, stderr) = CliTestHarness.Run(
            CliTestHarness.ProducerFixture("kimodo-somaskel77.npz"),
            "--avatar", CliTestHarness.Vrm("Seed-san.vrm"),
            "--out", outPath,
            "--report", reportPath);
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);
        Assert.Contains("32 frames", stdout);

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("vrm-soma-retarget-report", root.GetProperty("kind").GetString());
        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal(0, root.GetProperty("exitCode").GetInt32());

        var source = root.GetProperty("source");
        Assert.Equal("kimodo-npz", source.GetProperty("format").GetString());
        Assert.Equal("kimodo-somaskel77", source.GetProperty("name").GetString());
        Assert.Equal(77, source.GetProperty("details").GetProperty("sourceJointCount").GetInt32());
        Assert.Equal(30, source.GetProperty("details").GetProperty("mappedJointCount").GetInt32());
        Assert.Equal(0, source.GetProperty("diagnostics").GetArrayLength());

        var options = root.GetProperty("options");
        Assert.Equal("tpose", options.GetProperty("convention").GetString());
        Assert.Equal("format-default", options.GetProperty("conventionSource").GetString());
        Assert.Equal("producer", options.GetProperty("restReference").GetString());
        Assert.Equal("format-default", options.GetProperty("restReferenceSource").GetString());

        var clip = root.GetProperty("clip");
        Assert.Equal("kimodo-somaskel77", clip.GetProperty("name").GetString());
        Assert.Equal(32, clip.GetProperty("frames").GetInt32());
        Assert.Equal(30, clip.GetProperty("fps").GetInt32());
        Assert.Equal("tpose", clip.GetProperty("rotationConvention").GetString());
        Assert.Equal("producer", clip.GetProperty("restReference").GetString());
        Assert.True(clip.GetProperty("hasContactLabels").GetBoolean());

        var avatar = root.GetProperty("avatar");
        Assert.Equal("1.0", avatar.GetProperty("vrmVersion").GetString());
        Assert.Equal("Seed-san", avatar.GetProperty("skeletonName").GetString());
        Assert.Equal(51, avatar.GetProperty("jointCount").GetInt32());
        AssertMath.ValueNear(1.58014, avatar.GetProperty("heightMetres").GetDouble(), 1e-4, "avatar height");
        Assert.True(root.GetProperty("rootScale").GetDouble() > 0.0);

        var diagnostics = root.GetProperty("diagnostics");
        Assert.True(diagnostics.GetArrayLength() > 0);
        var seen = new HashSet<string>();
        foreach (var diagnostic in diagnostics.EnumerateArray())
        {
            var joint = diagnostic.GetProperty("joint").ValueKind == JsonValueKind.Null
                ? string.Empty
                : diagnostic.GetProperty("joint").GetString() ?? string.Empty;
            var key = (diagnostic.GetProperty("code").GetString() ?? string.Empty) + "|" + joint;
            Assert.True(seen.Add(key), "duplicate diagnostic " + key);
            Assert.InRange(diagnostic.GetProperty("firstFrame").GetInt32(), 0, 31);
            Assert.InRange(diagnostic.GetProperty("occurrenceCount").GetInt32(), 1, 32);
        }

        Assert.Contains(
            diagnostics.EnumerateArray(),
            d => d.GetProperty("code").GetString() == "RETARGET_DROPPED_JOINT"
                && d.GetProperty("joint").GetString() == "Jaw"
                && d.GetProperty("occurrenceCount").GetInt32() == 32);

        var metrics = root.GetProperty("metrics");
        Assert.Equal(32, metrics.GetProperty("frameCount").GetInt32());
        Assert.InRange(metrics.GetProperty("maxSegmentDirectionErrorDegrees").GetDouble(), 0.0, 6.0);
        var segments = metrics.GetProperty("segmentDirectionErrorDegrees");
        Assert.Equal(8, segments.EnumerateObject().Count());
        foreach (var limb in Limbs)
        {
            Assert.True(segments.TryGetProperty(limb, out _), "missing segment " + limb);
        }

        Assert.True(metrics.TryGetProperty("plantedFootHeightErrorMetres", out _));
        Assert.True(metrics.TryGetProperty("handPositionErrorArmLengths", out _));
        Assert.True(metrics.GetProperty("passes").GetBoolean());

        var output = root.GetProperty("output");
        Assert.True(output.GetProperty("bytes").GetInt32() > 0);
        Assert.Equal(32, output.GetProperty("frames").GetInt32());
        var readBack = output.GetProperty("readBack");
        Assert.True(readBack.GetProperty("valid").GetBoolean());
        Assert.Equal(32, readBack.GetProperty("samples").GetInt32());
        Assert.InRange(readBack.GetProperty("maxPositionErrorMetres").GetDouble(), 0.0, 1e-4);

        Assert.True(File.Exists(outPath));
        var vrma = VrmaReader.ReadFile(outPath);
        Assert.True(vrma.IsValid, string.Join(Environment.NewLine, vrma.Diagnostics));
        Assert.NotNull(vrma.Skeleton);
        Assert.Equal(32, vrma.Samples.Count);
        Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(vrma.Samples));
        AssertMath.ValueNear(31.0 / 30.0, vrma.SampleTimes[^1], 1e-6, "last sample time");
    }

    [Fact]
    public void MotionBricksTensor_EndToEnd_WritesVrmaAndReport()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("motionbricks.vrma");
        var reportPath = temp.PathOf("motionbricks.report.json");
        var (exit, _, stderr) = CliTestHarness.Run(
            CliTestHarness.ProducerFixture("motionbricks-pred-global-motions.npz"),
            "--avatar", CliTestHarness.Vrm("humanis-default.vrm"),
            "--out", outPath,
            "--report", reportPath);
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal(0, root.GetProperty("exitCode").GetInt32());

        var source = root.GetProperty("source");
        Assert.Equal("motionbricks-tensor", source.GetProperty("format").GetString());
        var details = source.GetProperty("details");
        Assert.Equal(56, details.GetProperty("rawFrames").GetInt32());
        Assert.Equal(3, details.GetProperty("trimmedStart").GetInt32());
        Assert.Equal(3, details.GetProperty("trimmedEnd").GetInt32());
        Assert.Equal(14, details.GetProperty("predNumTokens").GetInt32());
        Assert.Contains(
            source.GetProperty("diagnostics").EnumerateArray(),
            d => d.GetProperty("code").GetString() == "SOMA_CONTACT_CLAMPED" && d.GetProperty("severity").GetString() == "warning");

        var options = root.GetProperty("options");
        Assert.Equal("absolute", options.GetProperty("convention").GetString());
        Assert.Equal("format-default", options.GetProperty("conventionSource").GetString());
        Assert.Equal("producer", options.GetProperty("restReference").GetString());
        Assert.Equal("format-default", options.GetProperty("restReferenceSource").GetString());

        var clip = root.GetProperty("clip");
        Assert.Equal(50, clip.GetProperty("frames").GetInt32());
        Assert.Equal(30, clip.GetProperty("fps").GetInt32());
        Assert.Equal("absolute", clip.GetProperty("rotationConvention").GetString());
        Assert.Equal("producer", clip.GetProperty("restReference").GetString());

        var avatar = root.GetProperty("avatar");
        Assert.Equal("1.0", avatar.GetProperty("vrmVersion").GetString());
        Assert.Equal(54, avatar.GetProperty("jointCount").GetInt32());
        AssertMath.ValueNear(1.70343, avatar.GetProperty("heightMetres").GetDouble(), 1e-4, "avatar height");

        var diagnostics = root.GetProperty("diagnostics");
        var seen = new HashSet<string>();
        foreach (var diagnostic in diagnostics.EnumerateArray())
        {
            var joint = diagnostic.GetProperty("joint").ValueKind == JsonValueKind.Null
                ? string.Empty
                : diagnostic.GetProperty("joint").GetString() ?? string.Empty;
            Assert.True(seen.Add((diagnostic.GetProperty("code").GetString() ?? string.Empty) + "|" + joint), "duplicate diagnostic");
            Assert.InRange(diagnostic.GetProperty("occurrenceCount").GetInt32(), 1, 50);
        }

        var metrics = root.GetProperty("metrics");
        Assert.Equal(50, metrics.GetProperty("frameCount").GetInt32());
        Assert.InRange(metrics.GetProperty("maxSegmentDirectionErrorDegrees").GetDouble(), 0.0, 6.0);
        Assert.True(metrics.GetProperty("passes").GetBoolean());

        var output = root.GetProperty("output");
        Assert.Equal(50, output.GetProperty("frames").GetInt32());
        Assert.True(output.GetProperty("bytes").GetInt32() > 0);
        Assert.True(output.GetProperty("readBack").GetProperty("valid").GetBoolean());
        Assert.Equal(50, output.GetProperty("readBack").GetProperty("samples").GetInt32());

        var vrma = VrmaReader.ReadFile(outPath);
        Assert.True(vrma.IsValid, string.Join(Environment.NewLine, vrma.Diagnostics));
        Assert.Equal(50, vrma.Samples.Count);
        Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(vrma.Samples));
    }

    [Fact]
    public void MotionBricksTensor_RestReferenceFlag_IsRecordedAndUsed()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("somax.vrma");
        var reportPath = temp.PathOf("somax.report.json");
        var (exit, stdout, stderr) = CliTestHarness.Run(
            CliTestHarness.ProducerFixture("motionbricks-pred-global-motions.npz"),
            "--avatar", CliTestHarness.Vrm("humanis-default.vrm"),
            "--out", outPath,
            "--report", reportPath,
            "--rest-reference", "somax");
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);
        Assert.Contains("somax rest reference", stdout);

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        var options = root.GetProperty("options");
        Assert.Equal("absolute", options.GetProperty("convention").GetString());
        Assert.Equal("format-default", options.GetProperty("conventionSource").GetString());
        Assert.Equal("somax", options.GetProperty("restReference").GetString());
        Assert.Equal("flag", options.GetProperty("restReferenceSource").GetString());
        Assert.Equal("somax", root.GetProperty("clip").GetProperty("restReference").GetString());
        Assert.True(root.GetProperty("metrics").TryGetProperty("maxSegmentDirectionErrorDegrees", out _));
        Assert.Equal(50, root.GetProperty("output").GetProperty("frames").GetInt32());
        Assert.True(root.GetProperty("output").GetProperty("readBack").GetProperty("valid").GetBoolean());
        Assert.True(VrmaReader.ReadFile(outPath).IsValid);
    }

    [Fact]
    public void KeyframeJsonClip_EndToEnd_WritesVrmaAndReport_ForAVrm0xAvatar()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("walk.vrma");
        var reportPath = temp.PathOf("walk.report.json");
        var (exit, _, stderr) = CliTestHarness.Run(
            CliTestHarness.DemoClip("source-clip-demo.json"),
            "--avatar", CliTestHarness.Vrm("Sakurada_Fumiriya.vrm"),
            "--out", outPath,
            "--report", reportPath);
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        Assert.Equal(0, root.GetProperty("exitCode").GetInt32());

        var source = root.GetProperty("source");
        Assert.Equal("keyframe-json", source.GetProperty("format").GetString());
        Assert.Equal("soma_walk_demo", source.GetProperty("name").GetString());
        var details = source.GetProperty("details");
        Assert.Equal(91, details.GetProperty("keyframeCount").GetInt32());
        Assert.Equal(1, details.GetProperty("phaseCount").GetInt32());
        Assert.Equal(4, details.GetProperty("captureCount").GetInt32());

        var clip = root.GetProperty("clip");
        Assert.Equal("soma_walk_demo", clip.GetProperty("name").GetString());
        Assert.Equal(91, clip.GetProperty("frames").GetInt32());
        Assert.Equal(30, clip.GetProperty("fps").GetInt32());
        Assert.Equal("absolute", clip.GetProperty("rotationConvention").GetString());

        var avatar = root.GetProperty("avatar");
        Assert.Equal("0.x", avatar.GetProperty("vrmVersion").GetString());
        Assert.Equal(54, avatar.GetProperty("jointCount").GetInt32());
        AssertMath.ValueNear(1.9214, avatar.GetProperty("heightMetres").GetDouble(), 1e-4, "avatar height");

        var metrics = root.GetProperty("metrics");
        Assert.Equal(91, metrics.GetProperty("frameCount").GetInt32());
        Assert.True(metrics.GetProperty("passes").GetBoolean());

        var output = root.GetProperty("output");
        Assert.Equal(91, output.GetProperty("frames").GetInt32());
        Assert.True(output.GetProperty("readBack").GetProperty("valid").GetBoolean());
        Assert.Equal(91, output.GetProperty("readBack").GetProperty("samples").GetInt32());

        var vrma = VrmaReader.ReadFile(outPath);
        Assert.True(vrma.IsValid, string.Join(Environment.NewLine, vrma.Diagnostics));
        Assert.Equal(91, vrma.Samples.Count);
        Assert.Equal(0, QuaternionSignContinuity.CountSignFlips(vrma.Samples));
    }

    [Fact]
    public void ConventionAndRestReferenceFlags_OverrideTheFormatDefaults()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf("flags.vrma");
        var reportPath = temp.PathOf("flags.report.json");
        var (exit, _, stderr) = CliTestHarness.Run(
            CliTestHarness.DemoClip("source-clip-demo.json"),
            "--avatar", CliTestHarness.Vrm("humanis-default.vrm"),
            "--out", outPath,
            "--report", reportPath,
            "--rest-reference", "somax",
            "--convention", "tpose");
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);

        using var report = CliTestHarness.ReadReport(reportPath);
        var root = report.RootElement;
        Assert.Equal("ok", root.GetProperty("status").GetString());
        var options = root.GetProperty("options");
        Assert.Equal("tpose", options.GetProperty("convention").GetString());
        Assert.Equal("flag", options.GetProperty("conventionSource").GetString());
        Assert.Equal("somax", options.GetProperty("restReference").GetString());
        Assert.Equal("flag", options.GetProperty("restReferenceSource").GetString());
        var clip = root.GetProperty("clip");
        Assert.Equal("tpose", clip.GetProperty("rotationConvention").GetString());
        Assert.Equal("somax", clip.GetProperty("restReference").GetString());
        Assert.Equal(91, clip.GetProperty("frames").GetInt32());
        Assert.True(root.GetProperty("output").GetProperty("readBack").GetProperty("valid").GetBoolean());
        Assert.True(VrmaReader.ReadFile(outPath).IsValid);
    }

    [Fact]
    public void MissingOutputDirectories_AreCreated()
    {
        using var temp = new CliTestHarness();
        var outPath = temp.PathOf(Path.Combine("nested", "deeper", "clip.vrma"));
        var reportPath = temp.PathOf(Path.Combine("reports", "clip.report.json"));
        var (exit, _, stderr) = CliTestHarness.Run(
            CliTestHarness.ProducerFixture("kimodo-somaskel77.npz"),
            "--avatar", CliTestHarness.Vrm("humanis-default.vrm"),
            "--out", outPath,
            "--report", reportPath);
        Assert.Equal(0, exit);
        Assert.Equal(string.Empty, stderr);
        Assert.True(File.Exists(outPath));
        Assert.True(File.Exists(reportPath));
    }
}
