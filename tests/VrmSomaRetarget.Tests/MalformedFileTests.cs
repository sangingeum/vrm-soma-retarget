using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// A malformed VRM or VRMA file must come back with IsValid == false and an error diagnostic:
/// no exception and no crash (cycles in the node tree, wrong JSON types, non-object roots,
/// malformed accessors and animation channel fields).
/// </summary>
public class MalformedFileTests
{
    public static IEnumerable<object[]> MalformedVrmCaseNames => new[]
    {
        new object[] { "fractional node index" },
        new object[] { "node index above int32" },
        new object[] { "humanoid is an array" },
        new object[] { "node is null" },
        new object[] { "translation is a string" },
        new object[] { "translation has a string element" },
        new object[] { "accessor min is a number" },
        new object[] { "node has two parents" },
        new object[] { "child index out of range" },
        new object[] { "child index is fractional" },
        new object[] { "child index above int32" },
        new object[] { "matrix is a string" },
        new object[] { "non-object root" },
    };

    public static IEnumerable<object[]> MalformedVrmaCaseNames => new[]
    {
        new object[] { "channel is null" },
        new object[] { "sampler is a string" },
        new object[] { "sampler is fractional" },
        new object[] { "target is absent" },
        new object[] { "target path is a number" },
        new object[] { "target node is a string" },
        new object[] { "sampler entry is null" },
        new object[] { "output is absent" },
        new object[] { "output is a string" },
        new object[] { "input is a string" },
        new object[] { "humanBone node is fractional" },
        new object[] { "animation is a string" },
        new object[] { "channels is a string" },
        new object[] { "samplers is a string" },
        new object[] { "non-object root" },
    };

    [Theory]
    [MemberData(nameof(MalformedVrmCaseNames))]
    public void MalformedVrm_IsRefused_WithoutThrowing(string caseName)
    {
        var bytes = BuildMalformedVrm(caseName);
        VrmModel? model = null;
        var thrown = Record.Exception(() => model = VrmAdapter.Read(bytes));
        Assert.True(thrown is null, $"{caseName}: threw {thrown?.GetType().Name}: {thrown?.Message}");
        Assert.NotNull(model);
        Assert.False(model!.IsValid, caseName);
        Assert.Contains(model.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Theory]
    [MemberData(nameof(MalformedVrmaCaseNames))]
    public void MalformedVrma_IsRefused_WithoutThrowing(string caseName)
    {
        var bytes = BuildMalformedVrma(caseName);
        VrmaClip? clip = null;
        var thrown = Record.Exception(() => clip = VrmaReader.Read(bytes));
        Assert.True(thrown is null, $"{caseName}: threw {thrown?.GetType().Name}: {thrown?.Message}");
        Assert.NotNull(clip);
        Assert.False(clip!.IsValid, caseName);
        Assert.Contains(clip.Diagnostics, d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void NodeCycle_Load_DoesNotCrash()
    {
        var root = SyntheticGlb.MinimalVrm();
        root["nodes"]!.AsArray()[2]!["children"] = new JsonArray(0);
        var model = VrmAdapter.Read(SyntheticGlb.Build(root));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MalformedGltf && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void SelfListedChild_Load_DoesNotCrash()
    {
        var root = SyntheticGlb.MinimalVrm();
        root["nodes"]!.AsArray()[0]!["children"]!.AsArray().Add(0);
        var model = VrmAdapter.Read(SyntheticGlb.Build(root));
        Assert.False(model.IsValid);
        Assert.Contains(model.Diagnostics, d => d.Code == DiagnosticCodes.MalformedGltf && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void VrmaNodeCycle_Load_DoesNotCrash()
    {
        var (json, bin) = VrmaTemplate();
        var humanBones = json["extensions"]!["VRMC_vrm_animation"]!["humanoid"]!["humanBones"]!.AsObject();
        var hipsNode = humanBones["hips"]!["node"]!.GetValue<int>();
        var headNode = humanBones["head"]!["node"]!.GetValue<int>();
        var head = json["nodes"]!.AsArray()[headNode]!.AsObject();
        if (head["children"] is JsonArray children)
        {
            children.Add(hipsNode);
        }
        else
        {
            head["children"] = new JsonArray(hipsNode);
        }

        var clip = VrmaReader.Read(SyntheticGlb.Build(json, bin));
        Assert.False(clip.IsValid);
        Assert.Contains(clip.Diagnostics, d => d.Code == DiagnosticCodes.MalformedGltf && d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void InvalidUtf8InGlbJsonChunk_ReturnsInvalidGlbDiagnostic_WithoutThrowing()
    {
        static byte[] BuildGlbWithInvalidUtf8Json(string jsonTemplate)
        {
            var rawJson = System.Text.Encoding.ASCII.GetBytes(jsonTemplate);
            var markerIndex = Array.IndexOf(rawJson, (byte)'?');
            Assert.True(markerIndex >= 0, "Template must contain '?' placeholder.");
            rawJson[markerIndex] = 0xFF; // Invalid UTF-8 byte inside JSON string

            var paddedLen = (rawJson.Length + 3) & ~3;
            var jsonChunk = new byte[paddedLen];
            Array.Copy(rawJson, jsonChunk, rawJson.Length);
            for (var i = rawJson.Length; i < paddedLen; i++)
            {
                jsonChunk[i] = (byte)' ';
            }

            var totalLen = 12 + 8 + paddedLen;
            var glb = new byte[totalLen];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(0), 0x46546C67u);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(4), 2u);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(8), (uint)totalLen);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(12), (uint)paddedLen);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(glb.AsSpan(16), 0x4E4F534Au);
            Array.Copy(jsonChunk, 0, glb, 20, paddedLen);
            return glb;
        }

        // Invalid UTF-8 inside a property name / value of a VRMA GLB JSON chunk
        var badVrma = BuildGlbWithInvalidUtf8Json(
            "{\"asset\":{\"version\":\"2.0\",\"generator\":\"bad?\"},\"nodes\":[{\"name\":\"hips\"}],\"extensions\":{\"VRMC_vrm_animation\":{\"specVersion\":\"1.0\",\"humanoid\":{\"humanBones\":{\"hips\":{\"node\":0}}}}}}");
        VrmaClip? vrmaClip = null;
        var vrmaEx = Record.Exception(() => vrmaClip = VrmaReader.Read(badVrma));
        Assert.Null(vrmaEx);
        Assert.NotNull(vrmaClip);
        Assert.False(vrmaClip!.IsValid);
        Assert.Contains(vrmaClip.Diagnostics, d => d.Code == DiagnosticCodes.InvalidGlb && d.Severity == DiagnosticSeverity.Error);

        // Invalid UTF-8 inside a VRM GLB JSON chunk
        var badVrm = BuildGlbWithInvalidUtf8Json(
            "{\"asset\":{\"version\":\"2.0\",\"generator\":\"bad?\"},\"nodes\":[{\"name\":\"hips\"}],\"extensions\":{\"VRMC_vrm\":{\"specVersion\":\"1.0\",\"meta\":{\"name\":\"bad?\"},\"humanoid\":{\"humanBones\":{\"hips\":{\"node\":0}}}}}}");
        VrmModel? vrmModel = null;
        var vrmEx = Record.Exception(() => vrmModel = VrmAdapter.Read(badVrm));
        Assert.Null(vrmEx);
        Assert.NotNull(vrmModel);
        Assert.False(vrmModel!.IsValid);
        Assert.Contains(vrmModel.Diagnostics, d => d.Code == DiagnosticCodes.InvalidGlb && d.Severity == DiagnosticSeverity.Error);
    }

    private static byte[] BuildMalformedVrm(string caseName)
    {
        if (caseName == "non-object root")
        {
            return SyntheticGlb.Build(JsonNode.Parse("[]")!);
        }

        var root = SyntheticGlb.MinimalVrm();
        var nodes = root["nodes"]!.AsArray();
        var humanBones = root["extensions"]!["VRMC_vrm"]!["humanoid"]!["humanBones"]!.AsObject();
        switch (caseName)
        {
            case "fractional node index":
                humanBones["head"] = new JsonObject { ["node"] = 1.5 };
                break;
            case "node index above int32":
                humanBones["head"] = new JsonObject { ["node"] = JsonValue.Create(3000000000L) };
                break;
            case "humanoid is an array":
                root["extensions"]!["VRMC_vrm"]!["humanoid"] = new JsonArray();
                break;
            case "node is null":
                nodes[0] = null;
                break;
            case "translation is a string":
                nodes[0]!["translation"] = "not a vector";
                break;
            case "translation has a string element":
                nodes[0]!["translation"] = new JsonArray(0, "not a number", 0);
                break;
            case "accessor min is a number":
                root["meshes"] = new JsonArray(new JsonObject
                {
                    ["primitives"] = new JsonArray(new JsonObject
                    {
                        ["attributes"] = new JsonObject { ["POSITION"] = 0 },
                    }),
                });
                root["accessors"] = new JsonArray(new JsonObject
                {
                    ["min"] = 0,
                    ["max"] = new JsonArray(0, 1, 0),
                });
                break;
            case "node has two parents":
                nodes[0]!["children"]!.AsArray().Add(2);
                break;
            case "child index out of range":
                nodes[0]!["children"]!.AsArray().Add(999);
                break;
            case "child index is fractional":
                nodes[0]!["children"]!.AsArray().Add(1.5);
                break;
            case "child index above int32":
                nodes[0]!["children"]!.AsArray().Add(JsonValue.Create(3000000000L));
                break;
            case "matrix is a string":
                nodes[0]!["matrix"] = "not a matrix";
                break;
            default:
                throw new ArgumentException($"unknown VRM case {caseName}", nameof(caseName));
        }

        return SyntheticGlb.Build(root);
    }

    private static byte[] BuildMalformedVrma(string caseName)
    {
        if (caseName == "non-object root")
        {
            return SyntheticGlb.Build(JsonNode.Parse("[]")!);
        }

        var (json, bin) = VrmaTemplate();
        var animation = json["animations"]!.AsArray()[0]!.AsObject();
        var channels = animation["channels"]!.AsArray();
        var samplers = animation["samplers"]!.AsArray();
        switch (caseName)
        {
            case "channel is null":
                channels[0] = null;
                break;
            case "sampler is a string":
                channels[0]!["sampler"] = "zero";
                break;
            case "sampler is fractional":
                channels[0]!["sampler"] = 0.5;
                break;
            case "target is absent":
                channels[0]!.AsObject().Remove("target");
                break;
            case "target path is a number":
                channels[0]!["target"]!["path"] = 7;
                break;
            case "target node is a string":
                channels[0]!["target"]!["node"] = "zero";
                break;
            case "sampler entry is null":
                samplers[0] = null;
                break;
            case "output is absent":
                samplers[0]!.AsObject().Remove("output");
                break;
            case "output is a string":
                samplers[0]!["output"] = "zero";
                break;
            case "input is a string":
                samplers[0]!["input"] = "zero";
                break;
            case "humanBone node is fractional":
                json["extensions"]!["VRMC_vrm_animation"]!["humanoid"]!["humanBones"]!["hips"]!["node"] = 1.5;
                break;
            case "animation is a string":
                json["animations"]!.AsArray()[0] = "not an animation";
                break;
            case "channels is a string":
                animation["channels"] = "not an array";
                break;
            case "samplers is a string":
                animation["samplers"] = "not an array";
                break;
            default:
                throw new ArgumentException($"unknown VRMA case {caseName}", nameof(caseName));
        }

        return SyntheticGlb.Build(json, bin);
    }

    private static (JsonObject Json, byte[] Bin) VrmaTemplate()
    {
        var bytes = VrmaExporter.Export(TestRigs.DefaultSkeleton, TestRigs.DefaultSkeleton.RestPose());
        var json = SyntheticGlb.ReadGlbJson(bytes, out var bin);
        return (json, bin);
    }
}
