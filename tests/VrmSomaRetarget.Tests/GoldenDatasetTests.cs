using System.Runtime.CompilerServices;
using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Long-term regression tests pinning the seven VRM fixtures and every major transformation
/// offered by <c>VrmSomaRetarget</c> against the committed JSON files under
/// <c>tests/VrmSomaRetarget.Tests/GoldenDataset/</c>.
///
/// Any unrecorded drift in fixture identity/hashes, canonical rest poses, SOMA→VRM single-pose
/// and clip transfers (FK, SOMA-77 finger expansion, opt-in foot-contact IK, VRMA export/readback),
/// the 42 ordered cross-rig pairs, or MotionBricks/Kimodo producer decodes fails with a readable
/// per-field diff. To refresh deliberately after an intentional change, run:
///   <c>VRM_SOMA_UPDATE_GOLDEN_DATASET=1 dotnet test -c Release --filter GoldenDatasetTests</c>
/// </summary>
public class GoldenDatasetTests
{
    private const string UpdateEnvVar = "VRM_SOMA_UPDATE_GOLDEN_DATASET";

    [Fact]
    public void GoldenDataset_Manifest_MatchesAllSevenFixtureIdentitiesAndDiagnostics()
    {
        var actual = GoldenDatasetBuilder.BuildManifest();
        AssertMatchesGolden("manifest.json", actual, GoldenDatasetComparer.CompareManifest);
    }

    [Fact]
    public void GoldenDataset_RestPoses_MatchAllSevenFixturesWithinTolerance()
    {
        var actual = GoldenDatasetBuilder.BuildRestPoses();
        AssertMatchesGolden("rest-poses.json", actual, GoldenDatasetComparer.CompareRestPoses);
    }

    [Fact]
    public void GoldenDataset_SomaToVrm_MatchesSinglePoseVrmaExpandedAndContactIk()
    {
        var actual = GoldenDatasetBuilder.BuildSomaToVrm();
        AssertMatchesGolden("soma-to-vrm.json", actual, GoldenDatasetComparer.CompareSomaToVrm);
    }

    [Fact]
    public void GoldenDataset_CrossRig42Pairs_MatchPinnedMetricsAndRootTranslations()
    {
        var actual = GoldenDatasetBuilder.BuildCrossRigPairs();
        Assert.Equal(42, actual.PairCount);
        AssertMatchesGolden("cross-rig-pairs.json", actual, GoldenDatasetComparer.CompareCrossRig);
    }

    [Fact]
    public void GoldenDataset_Producers_MatchMotionBricksAndKimodoDecodesAndRetargets()
    {
        var actual = GoldenDatasetBuilder.BuildProducers();
        AssertMatchesGolden("producers.json", actual, GoldenDatasetComparer.CompareProducers);
    }

    [Fact]
    public void GoldenDataset_Comparator_DetectsUnrecordedDriftInNumbersDiagnosticsAndHashes()
    {
        var manifest = GoldenDatasetBuilder.BuildManifest();
        Assert.Empty(GoldenDatasetComparer.CompareManifest(manifest, manifest));

        // Altered fixture hash or diagnostic count is caught.
        var mutatedFixtures = manifest.Fixtures.ToList();
        mutatedFixtures[0] = mutatedFixtures[0] with
        {
            Sha256 = "0000000000000000000000000000000000000000000000000000000000000000",
            Diagnostics = new Dictionary<string, int>(mutatedFixtures[0].Diagnostics) { ["SYNTHETIC_EXTRA"] = 1 },
        };
        var manifestDiffs = GoldenDatasetComparer.CompareManifest(manifest, manifest with { Fixtures = mutatedFixtures });
        Assert.Contains(manifestDiffs, line => line.Contains(".sha256", StringComparison.Ordinal));
        Assert.Contains(manifestDiffs, line => line.Contains("SYNTHETIC_EXTRA", StringComparison.Ordinal));

        // Altered joint world position (> 1e-5 m) and rotation (> 1e-3 deg) are caught.
        var restPoses = GoldenDatasetBuilder.BuildRestPoses();
        var mutatedRest = restPoses.Fixtures.ToList();
        var joints = mutatedRest[0].Joints.ToList();
        var pos = (double[])joints[0].WorldPosition.Clone();
        pos[1] += 0.002;
        var q = QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 0.5f);
        joints[0] = joints[0] with
        {
            WorldPosition = pos,
            WorldRotation = new[] { (double)q.X, q.Y, q.Z, q.W },
        };
        mutatedRest[0] = mutatedRest[0] with { Joints = joints };

        var restDiffs = GoldenDatasetComparer.CompareRestPoses(restPoses, restPoses with { Fixtures = mutatedRest });
        Assert.Contains(restDiffs, line => line.Contains(".worldPosition", StringComparison.Ordinal));
        Assert.Contains(restDiffs, line => line.Contains(".worldRotation", StringComparison.Ordinal));
    }

    private static void AssertMatchesGolden<T>(
        string fileName,
        T actual,
        Func<T, T, List<string>> compare)
    {
        var outputPath = Path.Combine(AppContext.BaseDirectory, "GoldenDataset", fileName);
        var updateRequested = string.Equals(Environment.GetEnvironmentVariable(UpdateEnvVar), "1", StringComparison.Ordinal);

        if (!File.Exists(outputPath))
        {
            if (updateRequested)
            {
                WriteSourceGoldenFile(fileName, actual);
                Assert.Fail(
                    $"Created golden dataset file 'tests/VrmSomaRetarget.Tests/GoldenDataset/{fileName}'. " +
                    $"Review git diff, commit with explanation, and re-run dotnet test without {UpdateEnvVar}=1.");
            }

            Assert.Fail(
                $"Golden dataset file not found at '{outputPath}'. " +
                $"Generate it deliberately with {UpdateEnvVar}=1 dotnet test -c Release --filter GoldenDatasetTests.");
        }

        var expectedJson = File.ReadAllText(outputPath);
        var expected = JsonSerializer.Deserialize<T>(expectedJson, GoldenDatasetSchema.JsonOptions);
        Assert.NotNull(expected);

        var diffs = compare(expected!, actual);
        if (diffs.Count == 0)
        {
            return;
        }

        if (updateRequested)
        {
            WriteSourceGoldenFile(fileName, actual);
            Assert.Fail(
                $"Updated golden dataset file 'tests/VrmSomaRetarget.Tests/GoldenDataset/{fileName}' ({diffs.Count} difference(s)). " +
                $"Inspect git diff, update CHANGELOG.md if behaviour changed, and re-run dotnet test without {UpdateEnvVar}=1.\n\n" +
                GoldenDatasetComparer.FormatDiffs(fileName, diffs));
        }

        Assert.Fail(GoldenDatasetComparer.FormatDiffs(fileName, diffs));
    }

    private static void WriteSourceGoldenFile<T>(string fileName, T value, [CallerFilePath] string sourceFile = "")
    {
        var dir = Path.Combine(Path.GetDirectoryName(sourceFile)!, "GoldenDataset");
        Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(value, GoldenDatasetSchema.JsonOptions) + "\n";
        File.WriteAllText(Path.Combine(dir, fileName), json);
    }
}
