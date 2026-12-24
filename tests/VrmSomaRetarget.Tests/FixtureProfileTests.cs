using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VrmSomaRetarget.Tests;

internal sealed record FixtureProfile(
    string Model,
    string VrmVersion,
    FixtureProfileSkeleton Skeleton,
    FixtureProfileProportions Proportions,
    FixtureProfileFeatures Features);

internal sealed record FixtureProfileSkeleton(int BoneCount, bool HasUpperChest, bool HasToes, bool HasFingerBones);

internal sealed record FixtureProfileProportions(double Height, double ArmSpan, double LegLength, double HeadToBodyRatio);

internal sealed record FixtureProfileFeatures(bool SpringBone, bool BlendShapes);

/// <summary>
/// Measures the committed fixture profiles (fixtures/&lt;name&gt;/&lt;name&gt;.profile.json) from the actual VRM files.
/// The numbers are measured, not authored: run with VRM_WRITE_PROFILES=1 to regenerate the
/// committed files (see fixtures/README.md for the definitions).
/// </summary>
public class FixtureProfileTests
{
    private static readonly string[] FixtureFiles =
    {
        "humanis-default.vrm",
        "humanis-wick.vrm",
        "VRM1_Constraint_Twist_Sample.vrm",
        "Seed-san.vrm",
        "Sendagaya_Shibu.vrm",
        "Sakurada_Fumiriya.vrm",
        "Sendagaya_Shino.vrm",
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    [Fact]
    public void Profiles_Match_TheCommittedFiles()
    {
        foreach (var file in FixtureFiles)
        {
            var profilePath = TestPaths.Fixture(ProfileFileName(file));
            Assert.True(File.Exists(profilePath), $"missing {profilePath}; run VRM_WRITE_PROFILES=1 dotnet test --filter GenerateFixtureProfiles_WhenRequested");
            var committed = JsonSerializer.Deserialize<FixtureProfile>(File.ReadAllText(profilePath), JsonOptions);
            Assert.NotNull(committed);
            var measured = Measure(file);
            Assert.Equal(measured.Model, committed!.Model);
            Assert.Equal(measured.VrmVersion, committed.VrmVersion);
            Assert.Equal(measured.Skeleton, committed.Skeleton);
            Assert.Equal(measured.Features, committed.Features);
            AssertMath.ValueNear(measured.Proportions.Height, committed.Proportions.Height, 1e-5, "height of " + file);
            AssertMath.ValueNear(measured.Proportions.ArmSpan, committed.Proportions.ArmSpan, 1e-5, "armSpan of " + file);
            AssertMath.ValueNear(measured.Proportions.LegLength, committed.Proportions.LegLength, 1e-5, "legLength of " + file);
            AssertMath.ValueNear(measured.Proportions.HeadToBodyRatio, committed.Proportions.HeadToBodyRatio, 1e-5, "headToBodyRatio of " + file);
        }
    }

    [Fact]
    public void GenerateFixtureProfiles_WhenRequested()
    {
        if (Environment.GetEnvironmentVariable("VRM_WRITE_PROFILES") != "1")
        {
            return;
        }

        var fixturesDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "fixtures"));
        foreach (var file in FixtureFiles)
        {
            var profile = Measure(file);
            var json = JsonSerializer.Serialize(profile, JsonOptions).Replace("\r\n", "\n") + "\n";
            var modelDir = Path.Combine(fixturesDir, Path.GetFileNameWithoutExtension(file));
            Directory.CreateDirectory(modelDir);
            File.WriteAllText(Path.Combine(modelDir, ProfileFileName(file)), json);
        }
    }

    private static string ProfileFileName(string file) => Path.GetFileNameWithoutExtension(file) + ".profile.json";

    private static FixtureProfile Measure(string file)
    {
        var path = TestPaths.Fixture(file);
        var model = VrmAdapter.ReadFile(path);
        var skeleton = model.Skeleton!;
        var mesh = ReadMeshInfo(path);
        var version = model.Version == VrmVersion.Vrm0 ? "0.x" : "1.0";

        var height = model.Height;
        var leftHand = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftHand));
        var rightHand = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.RightHand));
        var leftUpperLeg = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftUpperLeg));
        var leftFoot = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.LeftFoot));
        var headY = skeleton.RestPosition(skeleton.IndexOf(HumanoidJoint.Head)).Y;

        return new FixtureProfile(
            file,
            version,
            new FixtureProfileSkeleton(
                skeleton.Count,
                skeleton.Has(HumanoidJoint.UpperChest),
                skeleton.Has(HumanoidJoint.LeftToes) && skeleton.Has(HumanoidJoint.RightToes),
                skeleton.Has(HumanoidJoint.LeftIndexProximal)),
            new FixtureProfileProportions(
                Math.Round((double)height, 5),
                Math.Round((double)Vector3.Distance(leftHand, rightHand), 5),
                Math.Round((double)Vector3.Distance(leftUpperLeg, leftFoot), 5),
                Math.Round((mesh.MaxY - headY) / height, 5)),
            new FixtureProfileFeatures(mesh.SpringBone, mesh.BlendShapes));
    }

    private static (float MaxY, bool SpringBone, bool BlendShapes) ReadMeshInfo(string path)
    {
        using var document = ParseGlbJson(path);
        var root = document.RootElement;
        var maxY = float.NegativeInfinity;
        foreach (var mesh in root.GetProperty("meshes").EnumerateArray())
        {
            foreach (var primitive in mesh.GetProperty("primitives").EnumerateArray())
            {
                var accessorIndex = primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32();
                var accessor = root.GetProperty("accessors")[accessorIndex];
                maxY = MathF.Max(maxY, accessor.GetProperty("max")[1].GetSingle());
            }
        }

        var extensions = root.GetProperty("extensions");
        bool springBone;
        bool blendShapes;
        if (extensions.TryGetProperty("VRM", out var vrm0))
        {
            springBone = vrm0.TryGetProperty("secondaryAnimation", out var secondary)
                && secondary.TryGetProperty("boneGroups", out var boneGroups)
                && boneGroups.GetArrayLength() > 0;
            blendShapes = vrm0.TryGetProperty("blendShapeMaster", out var blendShapeMaster)
                && blendShapeMaster.TryGetProperty("blendShapeGroups", out var groups)
                && groups.GetArrayLength() > 0;
        }
        else
        {
            springBone = extensions.TryGetProperty("VRMC_springBone", out var spring)
                && spring.TryGetProperty("springs", out var springs)
                && springs.GetArrayLength() > 0;
            var vrm1 = extensions.GetProperty("VRMC_vrm");
            blendShapes = vrm1.TryGetProperty("expressions", out var expressions)
                && expressions.ValueKind == JsonValueKind.Object
                && expressions.EnumerateObject().Any(p => p.Value.ValueKind == JsonValueKind.Object && p.Value.EnumerateObject().Any());
        }

        return (maxY, springBone, blendShapes);
    }

    private static JsonDocument ParseGlbJson(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
        var offset = 12;
        while (offset + 8 <= length)
        {
            var chunkLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
            var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
            offset += 8;
            if (chunkType == 0x4E4F534A)
            {
                return JsonDocument.Parse(bytes.AsSpan(offset, (int)chunkLength).ToArray());
            }

            offset = (offset + (int)chunkLength + 3) & ~3;
        }

        throw new InvalidOperationException("no JSON chunk in " + path);
    }
}
