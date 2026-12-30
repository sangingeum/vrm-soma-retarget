using System.Reflection;
using System.Runtime.Loader;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Verifies that the single source of truth in <c>Directory.Build.props</c> (<c>&lt;Version&gt;</c>)
/// is valid SemVer 2.0.0 and flows coherently into <see cref="AssemblyName.Version"/>,
/// <see cref="AssemblyFileVersionAttribute"/>, and <see cref="AssemblyInformationalVersionAttribute"/>
/// on both target frameworks (<c>net10.0</c> and <c>netstandard2.1</c>).
/// </summary>
public class AssemblyVersionTests
{
    private static readonly Regex SemVerPattern = new(
        @"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?$",
        RegexOptions.CultureInvariant);

    private static readonly string PropsPath = Path.Combine(AppContext.BaseDirectory, "Directory.Build.props");
    private static readonly string NetStandardAssemblyPath = Path.Combine(AppContext.BaseDirectory, "netstandard2.1", "VrmSomaRetarget.dll");

    [Fact]
    public void DirectoryBuildProps_DefinesValidSemVerVersion()
    {
        var version = ReadConfiguredVersion();
        Assert.Matches(SemVerPattern, version);
    }

    [Fact]
    public void Net10Assembly_VersionMetadata_MatchesSingleSourceOfTruth()
    {
        var configured = ReadConfiguredVersion();
        AssertAssemblyVersionMatches(typeof(RetargetCore).Assembly, configured, "net10.0");
    }

    [Fact]
    public void NetStandard21Assembly_VersionMetadata_MatchesSingleSourceOfTruth()
    {
        Assert.True(
            File.Exists(NetStandardAssemblyPath),
            $"Expected netstandard2.1 library assembly at '{NetStandardAssemblyPath}'. Build the solution before running tests.");

        var configured = ReadConfiguredVersion();
        var alc = new AssemblyLoadContext("VersionInspect-netstandard2.1", isCollectible: true);
        try
        {
            var assembly = alc.LoadFromAssemblyPath(NetStandardAssemblyPath);
            AssertAssemblyVersionMatches(assembly, configured, "netstandard2.1");
        }
        finally
        {
            alc.Unload();
        }
    }

    private static string ReadConfiguredVersion()
    {
        Assert.True(File.Exists(PropsPath), $"Directory.Build.props not found at '{PropsPath}'.");
        var doc = XDocument.Load(PropsPath);
        var versions = doc.Descendants("Version").Select(e => e.Value.Trim()).ToList();
        Assert.Single(versions);
        Assert.False(string.IsNullOrWhiteSpace(versions[0]));
        return versions[0];
    }

    private static void AssertAssemblyVersionMatches(Assembly assembly, string configuredVersion, string targetFrameworkLabel)
    {
        var corePrefix = configuredVersion.Split('-', '+')[0];
        var expectedFourPart = Version.Parse(corePrefix + ".0");

        var asmVersion = assembly.GetName().Version;
        Assert.Equal(expectedFourPart, asmVersion);

        var fileVersion = assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
        Assert.Equal(expectedFourPart.ToString(), fileVersion);

        var infoVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        Assert.NotNull(infoVersion);
        Assert.Matches(SemVerPattern, infoVersion);

        // SDK appends "+<git-sha>" build metadata by default; the version before "+" must equal configuredVersion.
        var infoWithoutBuildMetadata = infoVersion.Split('+')[0];
        Assert.True(
            string.Equals(configuredVersion, infoWithoutBuildMetadata, StringComparison.Ordinal),
            $"{targetFrameworkLabel} AssemblyInformationalVersion '{infoVersion}' does not match Directory.Build.props <Version> '{configuredVersion}'.");
    }
}
