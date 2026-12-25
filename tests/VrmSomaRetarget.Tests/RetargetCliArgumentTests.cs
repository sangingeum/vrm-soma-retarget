namespace VrmSomaRetarget.Tests;

/// <summary>
/// The <c>retarget</c> command-line parser and its error paths: bad arguments, missing files,
/// unknown motion formats and malformed inputs give a clear message on stderr and exit code 1,
/// and the runtime failures still write a machine-readable error report.
/// </summary>
public class RetargetCliArgumentTests
{
    private static string KimodoNpz => CliTestHarness.ProducerFixture("kimodo-somaskel77.npz");

    private static string SeedSan => CliTestHarness.Vrm("Seed-san.vrm");

    [Fact]
    public void Help_PrintsUsage_AndExitsZero()
    {
        var (exit, stdout, stderr) = CliTestHarness.Run("--help");
        Assert.Equal(0, exit);
        Assert.Contains("Usage:", stdout);
        Assert.Contains("retarget <motion> --avatar <avatar.vrm> --out <clip.vrma> --report <report.json>", stdout);
        Assert.Contains("--rest-reference", stdout);
        Assert.Contains("--convention", stdout);
        Assert.Equal(string.Empty, stderr);
    }

    [Fact]
    public void NoArguments_ReportsEveryMissingRequirement_AndExitsOne()
    {
        var (exit, _, stderr) = CliTestHarness.Run();
        Assert.Equal(1, exit);
        Assert.Contains("missing <motion> path", stderr);
        Assert.Contains("missing required option --avatar", stderr);
        Assert.Contains("missing required option --out", stderr);
        Assert.Contains("missing required option --report", stderr);
        Assert.Contains("Usage:", stderr);
    }

    [Fact]
    public void MissingMotionPath_IsReported_AndNothingIsWritten()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("missing <motion> path", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        Assert.False(File.Exists(temp.PathOf("r.json")));
    }

    [Fact]
    public void UnknownOption_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, "--bogus",
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("unknown option '--bogus'", stderr);
        Assert.False(File.Exists(temp.PathOf("r.json")));
    }

    [Fact]
    public void OptionWithoutAValue_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, "--avatar",
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("option '--avatar' requires a value", stderr);
    }

    [Fact]
    public void TrailingOptionWithoutAValue_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report");
        Assert.Equal(1, exit);
        Assert.Contains("option '--report' requires a value", stderr);
    }

    [Fact]
    public void DuplicateOption_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz,
            "--avatar", SeedSan,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("option '--avatar' is given more than once", stderr);
    }

    [Fact]
    public void InvalidRestReferenceValue_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"),
            "--rest-reference", "foo");
        Assert.Equal(1, exit);
        Assert.Contains("invalid value 'foo' for --rest-reference (expected producer or somax)", stderr);
        Assert.False(File.Exists(temp.PathOf("r.json")));
    }

    [Fact]
    public void InvalidConventionValue_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"),
            "--convention", "foo");
        Assert.Equal(1, exit);
        Assert.Contains("invalid value 'foo' for --convention (expected absolute or tpose)", stderr);
    }

    [Fact]
    public void SecondPositionalArgument_IsReported()
    {
        using var temp = new CliTestHarness();
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz, KimodoNpz,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("unexpected argument", stderr);
    }

    [Fact]
    public void MissingMotionFile_IsReported_AndNothingIsWritten()
    {
        using var temp = new CliTestHarness();
        var missing = temp.PathOf("missing.npz");
        var (exit, _, stderr) = CliTestHarness.Run(
            missing,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("motion file not found: " + missing, stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        Assert.False(File.Exists(temp.PathOf("r.json")));
    }

    [Fact]
    public void MissingAvatarFile_IsReported_AndNothingIsWritten()
    {
        using var temp = new CliTestHarness();
        var missing = temp.PathOf("missing.vrm");
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz,
            "--avatar", missing,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("avatar file not found: " + missing, stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        Assert.False(File.Exists(temp.PathOf("r.json")));
    }

    [Fact]
    public void UnsupportedMotionExtension_IsReported_AndWritesAnErrorReport()
    {
        using var temp = new CliTestHarness();
        var motion = temp.PathOf("motion.txt");
        File.WriteAllText(motion, "not a motion");
        var (exit, _, stderr) = CliTestHarness.Run(
            motion,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("unsupported motion format '.txt'", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        using var report = CliTestHarness.ReadReport(temp.PathOf("r.json"));
        Assert.Equal("error", report.RootElement.GetProperty("status").GetString());
        Assert.Equal(1, report.RootElement.GetProperty("exitCode").GetInt32());
        var diagnostics = report.RootElement.GetProperty("source").GetProperty("diagnostics");
        Assert.Equal(1, diagnostics.GetArrayLength());
        Assert.Equal("CLI_UNSUPPORTED_FORMAT", diagnostics[0].GetProperty("code").GetString());
        Assert.Equal("error", diagnostics[0].GetProperty("severity").GetString());
    }

    [Fact]
    public void UnrecognisedNpz_IsReported_WithTheArraysItCarries()
    {
        using var temp = new CliTestHarness();
        var motion = temp.PathOf("other.npz");
        File.WriteAllBytes(motion, new NpzBuilder().AddFloat32("unrelated", new[] { 1f }, 1).Build());
        var (exit, _, stderr) = CliTestHarness.Run(
            motion,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("neither pred_global_motions", stderr);
        Assert.Contains("global_rot_mats", stderr);
        Assert.Contains("unrelated", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        using var report = CliTestHarness.ReadReport(temp.PathOf("r.json"));
        Assert.Equal("CLI_UNSUPPORTED_FORMAT", report.RootElement.GetProperty("source").GetProperty("diagnostics")[0].GetProperty("code").GetString());
    }

    [Fact]
    public void MalformedKeyframeJson_IsReported_AndWritesAnErrorReport()
    {
        using var temp = new CliTestHarness();
        var motion = temp.PathOf("broken.json");
        File.WriteAllText(motion, "{ not json");
        var (exit, _, stderr) = CliTestHarness.Run(
            motion,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("cannot read the keyframe clip", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        using var report = CliTestHarness.ReadReport(temp.PathOf("r.json"));
        Assert.Equal("error", report.RootElement.GetProperty("status").GetString());
        Assert.Equal("keyframe-json", report.RootElement.GetProperty("source").GetProperty("format").GetString());
        Assert.Equal("CLI_SOURCE_READ", report.RootElement.GetProperty("source").GetProperty("diagnostics")[0].GetProperty("code").GetString());
    }

    [Fact]
    public void InvalidAvatar_IsReported_AndWritesAnErrorReport()
    {
        using var temp = new CliTestHarness();
        var avatar = temp.PathOf("bad.vrm");
        File.WriteAllBytes(avatar, new byte[] { 0, 1, 2, 3 });
        var (exit, _, stderr) = CliTestHarness.Run(
            KimodoNpz,
            "--avatar", avatar,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("avatar", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        using var report = CliTestHarness.ReadReport(temp.PathOf("r.json"));
        var root = report.RootElement;
        Assert.Equal("error", root.GetProperty("status").GetString());
        Assert.Equal(1, root.GetProperty("exitCode").GetInt32());
        var diagnostics = root.GetProperty("avatar").GetProperty("diagnostics");
        Assert.True(diagnostics.GetArrayLength() > 0, "the avatar diagnostics should not be empty");
        Assert.Contains(
            diagnostics.EnumerateArray(),
            d => d.GetProperty("severity").GetString() == "error");
        Assert.False(root.TryGetProperty("output", out _), "no output section is written when the run fails");
    }

    [Fact]
    public void MalformedKimodoNpz_IsReported_AndWritesAnErrorReport()
    {
        using var temp = new CliTestHarness();
        var motion = temp.PathOf("bad-kimodo.npz");
        File.WriteAllBytes(motion, new NpzBuilder().AddFloat32("global_rot_mats", new float[9], 1, 3, 3).Build());
        var (exit, _, stderr) = CliTestHarness.Run(
            motion,
            "--avatar", SeedSan,
            "--out", temp.PathOf("a.vrma"),
            "--report", temp.PathOf("r.json"));
        Assert.Equal(1, exit);
        Assert.Contains("KIMODO_ARRAY_SHAPE", stderr);
        Assert.False(File.Exists(temp.PathOf("a.vrma")));
        using var report = CliTestHarness.ReadReport(temp.PathOf("r.json"));
        var root = report.RootElement;
        Assert.Equal("error", root.GetProperty("status").GetString());
        Assert.Equal("kimodo-npz", root.GetProperty("source").GetProperty("format").GetString());
        Assert.Contains(
            root.GetProperty("source").GetProperty("diagnostics").EnumerateArray(),
            d => d.GetProperty("code").GetString() == "KIMODO_ARRAY_SHAPE" && d.GetProperty("severity").GetString() == "error");
        Assert.False(root.TryGetProperty("output", out _));
    }
}
