using VisualClipGenerator;
using VrmSomaRetarget.Clips;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// The visual-clip-generator <c>--contact-ik</c> switch: default off, and the default output is
/// byte-identical to the transfer without options (the pre-switch path). With the switch on the
/// exported .vrma and .expected.json differ.
/// </summary>
public class VisualClipGeneratorContactIkTests
{
    [Fact]
    public void ContactIkSwitch_IsOffUnlessTheFlagIsPresent()
    {
        Assert.False(VisualClipGenerator.Program.ContactIkRequested(Array.Empty<string>()));
        Assert.False(VisualClipGenerator.Program.ContactIkRequested(new[] { "--clip", "source-clip-demo.json", "--characters", "humanis-default" }));
        Assert.False(VisualClipGenerator.Program.ContactIkRequested(new[] { "--contact-ik=off" }));
        Assert.True(VisualClipGenerator.Program.ContactIkRequested(new[] { "--contact-ik" }));
        Assert.True(VisualClipGenerator.Program.ContactIkRequested(new[] { "--clip", "source-clip-demo.json", "--contact-ik", "--out", "x" }));
    }

    [Fact]
    public void DefaultOff_IsByteIdenticalToTheTransferWithoutOptions_AndContactIkChangesTheOutput()
    {
        var repoRoot = RepositoryRoot();
        var clipPath = Path.Combine(repoRoot, "tools", "visual-clip-generator", "source-clip-demo.json");
        var fixturesDir = Path.Combine(repoRoot, "fixtures");
        var root = Path.Combine(Path.GetTempPath(), "vrm-contact-ik-" + Guid.NewGuid().ToString("N"));
        var offDir = Path.Combine(root, "off");
        var onDir = Path.Combine(root, "on");
        var baselineDir = Path.Combine(root, "baseline");
        try
        {
            Assert.Equal(0, VisualClipGenerator.Program.Main(new[]
            {
                "--clip", clipPath,
                "--characters", "humanis-default",
                "--fixtures", fixturesDir,
                "--out", offDir,
            }));
            Assert.Equal(0, VisualClipGenerator.Program.Main(new[]
            {
                "--clip", clipPath,
                "--characters", "humanis-default",
                "--fixtures", fixturesDir,
                "--out", onDir,
                "--contact-ik",
            }));

            WriteBaseline(clipPath, Path.Combine(fixturesDir, "humanis-default", "humanis-default.vrm"), baselineDir);

            foreach (var file in new[] { "humanis-default.vrma", "humanis-default.expected.json" })
            {
                Assert.Equal(
                    File.ReadAllBytes(Path.Combine(baselineDir, file)),
                    File.ReadAllBytes(Path.Combine(offDir, file)));
            }

            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.expected.json")),
                File.ReadAllBytes(Path.Combine(onDir, "humanis-default.expected.json")));
            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.vrma")),
                File.ReadAllBytes(Path.Combine(onDir, "humanis-default.vrma")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void InPlaceSwitch_SelectsTheGroundFrameOptions()
    {
        Assert.Null(VisualClipGenerator.Program.ContactIkOptionsFrom(Array.Empty<string>()));
        var standard = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--contact-ik" });
        Assert.NotNull(standard);
        Assert.False(standard!.InPlace);
        var inPlace = VisualClipGenerator.Program.ContactIkOptionsFrom(new[] { "--contact-ik-inplace" });
        Assert.NotNull(inPlace);
        Assert.True(inPlace!.InPlace);
        Assert.False(VisualClipGenerator.Program.InPlaceContactIkRequested(new[] { "--contact-ik" }));
        Assert.True(VisualClipGenerator.Program.InPlaceContactIkRequested(new[] { "--contact-ik-inplace" }));
        Assert.True(VisualClipGenerator.Program.ContactIkRequested(new[] { "--contact-ik-inplace" }));
    }

    [Fact]
    public void InPlaceSwitch_OnTheInPlaceFixture_ChangesTheOutput()
    {
        var repoRoot = RepositoryRoot();
        var clipPath = Path.Combine(repoRoot, "tools", "visual-clip-generator", "source-clip-demo-inplace.json");
        var fixturesDir = Path.Combine(repoRoot, "fixtures");
        var root = Path.Combine(Path.GetTempPath(), "vrm-contact-ik-inplace-" + Guid.NewGuid().ToString("N"));
        var offDir = Path.Combine(root, "off");
        var onDir = Path.Combine(root, "on");
        try
        {
            Assert.Equal(0, VisualClipGenerator.Program.Main(new[]
            {
                "--clip", clipPath,
                "--characters", "humanis-default",
                "--fixtures", fixturesDir,
                "--out", offDir,
            }));
            Assert.Equal(0, VisualClipGenerator.Program.Main(new[]
            {
                "--clip", clipPath,
                "--characters", "humanis-default",
                "--fixtures", fixturesDir,
                "--out", onDir,
                "--contact-ik-inplace",
            }));

            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.vrma")),
                File.ReadAllBytes(Path.Combine(onDir, "humanis-default.vrma")));
            Assert.NotEqual(
                File.ReadAllBytes(Path.Combine(offDir, "humanis-default.expected.json")),
                File.ReadAllBytes(Path.Combine(onDir, "humanis-default.expected.json")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static void WriteBaseline(string clipPath, string vrmPath, string directory)
    {
        Directory.CreateDirectory(directory);
        var clip = SourceClip.Load(clipPath);
        var somaClip = clip.ToSomaClip();
        var model = VrmAdapter.ReadFile(vrmPath);
        var skeleton = model.Skeleton ?? throw new InvalidOperationException("the fixture has no skeleton");
        var transfer = TransferClip.Transfer(somaClip, skeleton);
        Assert.False(transfer.ContactIkApplied);

        var positions = new List<Vector3[]>(transfer.Poses.Count);
        foreach (var pose in transfer.Poses)
        {
            positions.Add(skeleton.JointPositions(pose));
        }

        File.WriteAllBytes(Path.Combine(directory, "humanis-default.vrma"), VrmaExporter.Export(skeleton, transfer));
        ExpectedClip.Write(
            Path.Combine(directory, "humanis-default.expected.json"),
            "humanis-default",
            "fixtures/humanis-default/humanis-default.vrm",
            model,
            skeleton,
            somaClip,
            transfer.Poses,
            positions,
            transfer.RootScale);
    }

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "VrmSomaRetarget.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("cannot find the repository root above " + AppContext.BaseDirectory);
    }
}
