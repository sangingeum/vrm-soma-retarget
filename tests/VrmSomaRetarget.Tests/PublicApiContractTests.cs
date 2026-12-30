using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Runtime.Versioning;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Pins the frozen public API surface of <c>VrmSomaRetarget</c> across both target frameworks
/// (<c>net10.0</c> and <c>netstandard2.1</c>) against the committed snapshot in
/// <c>PublicApi.snapshot.txt</c>. Any unannounced addition, removal, rename, signature change,
/// nullability change, default-value change, or enum-value change fails these tests and prints
/// the exact declarations that diverged.
/// </summary>
public class PublicApiContractTests
{
    private static readonly string SnapshotPath = Path.Combine(AppContext.BaseDirectory, "PublicApi.snapshot.txt");
    private static readonly string NetStandardAssemblyPath = Path.Combine(AppContext.BaseDirectory, "netstandard2.1", "VrmSomaRetarget.dll");

    [Fact]
    public void PublicApi_Net10_MatchesFrozenSnapshot()
    {
        var assembly = typeof(RetargetCore).Assembly;
        var targetFramework = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
        Assert.Equal(".NETCoreApp,Version=v10.0", targetFramework);

        AssertMatchesSnapshot(assembly, "net10.0");
    }

    [Fact]
    public void PublicApi_NetStandard21_MatchesFrozenSnapshot()
    {
        Assert.True(
            File.Exists(NetStandardAssemblyPath),
            $"Expected netstandard2.1 library assembly at '{NetStandardAssemblyPath}'. Build the solution before running tests.");

        var alc = new AssemblyLoadContext("PublicApiInspect-netstandard2.1", isCollectible: true);
        try
        {
            var assembly = alc.LoadFromAssemblyPath(NetStandardAssemblyPath);
            var targetFramework = assembly.GetCustomAttribute<TargetFrameworkAttribute>()?.FrameworkName;
            Assert.Equal(".NETStandard,Version=v2.1", targetFramework);

            AssertMatchesSnapshot(assembly, "netstandard2.1");
        }
        finally
        {
            alc.Unload();
        }
    }

    [Fact]
    public void PublicApi_ExposesNoInternalImplementationDetails_AndNoInternalsVisibleTo()
    {
        var assembly = typeof(RetargetCore).Assembly;

        // No InternalsVisibleTo: tests and external callers exercise strictly the public surface.
        Assert.Empty(assembly.GetCustomAttributes<InternalsVisibleToAttribute>());

        var exportedNames = assembly.GetExportedTypes().Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
        string[] mustStayInternal =
        {
            "GlbFile",
            "GltfAccessors",
            "GltfNodeGraph",
            "RestPoseNormalizer",
            "VrmHumanoidSkeletonBuilder",
            "Guard",
            "IsExternalInit",
            "CallerArgumentExpressionAttribute",
        };

        foreach (var internalType in mustStayInternal)
        {
            Assert.DoesNotContain(internalType, exportedNames);
        }
    }

    [Fact]
    public void PublicApi_SnapshotDiff_DetectsUnannouncedSurfaceChanges()
    {
        const string baseline =
            "public enum VrmSomaRetarget.Example.Mode\n" +
            "  A = 0\n" +
            "  B = 1\n\n" +
            "public static class VrmSomaRetarget.Example.Api\n" +
            "  public static void Run(int count = 1)\n";

        Assert.Equal(string.Empty, PublicApiFormatter.DescribeDiff(baseline, baseline));

        // Removing a member is caught.
        const string removedMember =
            "public enum VrmSomaRetarget.Example.Mode\n" +
            "  A = 0\n" +
            "  B = 1\n\n" +
            "public static class VrmSomaRetarget.Example.Api\n";
        var removedDiff = PublicApiFormatter.DescribeDiff(baseline, removedMember);
        Assert.Contains("- public static class VrmSomaRetarget.Example.Api :: public static void Run(int count = 1)", removedDiff, StringComparison.Ordinal);

        // Adding a member is caught.
        var addedMember = baseline + "  public static void Extra()\n";
        var addedDiff = PublicApiFormatter.DescribeDiff(baseline, addedMember);
        Assert.Contains("+ public static class VrmSomaRetarget.Example.Api :: public static void Extra()", addedDiff, StringComparison.Ordinal);

        // Changing a parameter default or enum value is caught.
        var changedEnum = baseline.Replace("B = 1", "B = 2", StringComparison.Ordinal);
        var enumDiff = PublicApiFormatter.DescribeDiff(baseline, changedEnum);
        Assert.Contains("- public enum VrmSomaRetarget.Example.Mode :: B = 1", enumDiff, StringComparison.Ordinal);
        Assert.Contains("+ public enum VrmSomaRetarget.Example.Mode :: B = 2", enumDiff, StringComparison.Ordinal);
    }

    private static void AssertMatchesSnapshot(Assembly assembly, string targetFrameworkLabel)
    {
        Assert.True(
            File.Exists(SnapshotPath),
            $"Public API snapshot file not found at '{SnapshotPath}'.");

        var expected = PublicApiFormatter.NormalizeLineEndings(File.ReadAllText(SnapshotPath));
        var actual = PublicApiFormatter.FormatAssembly(assembly);
        var diff = PublicApiFormatter.DescribeDiff(expected, actual);

        if (diff.Length != 0 &&
            string.Equals(targetFrameworkLabel, "net10.0", StringComparison.Ordinal) &&
            string.Equals(Environment.GetEnvironmentVariable("VRM_SOMA_UPDATE_API_SNAPSHOT"), "1", StringComparison.Ordinal))
        {
            var sourcePath = GetSourceSnapshotPath();
            File.WriteAllText(sourcePath, actual);
            Assert.Fail(
                $"Updated '{sourcePath}'. Review the git diff, update docs/API.md in the same commit, " +
                "and re-run dotnet test without VRM_SOMA_UPDATE_API_SNAPSHOT=1.");
        }

        Assert.True(
            diff.Length == 0,
            $"Public API surface for {targetFrameworkLabel} diverged from tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt.\n" +
            "If this change is intentional, update PublicApi.snapshot.txt (run with VRM_SOMA_UPDATE_API_SNAPSHOT=1) and docs/API.md in the same commit (see docs/API.md).\n\n" +
            diff);
    }

    private static string GetSourceSnapshotPath([CallerFilePath] string sourceFile = "")
        => Path.Combine(Path.GetDirectoryName(sourceFile)!, "PublicApi.snapshot.txt");
}
