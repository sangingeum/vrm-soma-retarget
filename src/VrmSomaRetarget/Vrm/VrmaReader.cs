using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// A VRM Animation clip read from a <c>.vrma</c> file: the T-pose skeleton built from the
/// humanoid node hierarchy and the sampled poses.
/// </summary>
public sealed class VrmaClip
{
    internal VrmaClip(
        SkeletonDefinition? definition,
        IReadOnlyList<Pose> samples,
        float[] sampleTimes,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyDictionary<HumanoidJoint, int> humanBoneNodes,
        int rotationChannelCount,
        int translationChannelCount)
    {
        Definition = definition;
        Skeleton = definition is null ? null : new Skeleton(definition);
        Samples = samples;
        SampleTimes = sampleTimes;
        Diagnostics = diagnostics;
        HumanBoneNodes = humanBoneNodes;
        RotationChannelCount = rotationChannelCount;
        TranslationChannelCount = translationChannelCount;
    }

    /// <summary>The canonical skeleton definition of the clip's rest hierarchy, or null on a fatal read error.</summary>
    public SkeletonDefinition? Definition { get; }

    /// <summary>The canonical skeleton of the clip's rest hierarchy, or null on a fatal read error.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>One <see cref="Pose"/> per sample. A file without an animation yields a single rest pose.</summary>
    public IReadOnlyList<Pose> Samples { get; }

    /// <summary>The sample time in seconds for each entry of <see cref="Samples"/>.</summary>
    public float[] SampleTimes { get; }

    /// <summary>Named diagnostics raised while reading the clip.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Humanoid bone semantic to the glTF node index the file binds it to.</summary>
    public IReadOnlyDictionary<HumanoidJoint, int> HumanBoneNodes { get; }

    /// <summary>Number of rotation channels read for humanoid bones.</summary>
    public int RotationChannelCount { get; }

    /// <summary>Number of hips translation channels read.</summary>
    public int TranslationChannelCount { get; }

    /// <summary>True when a skeleton was built and no diagnostic is an error.</summary>
    public bool IsValid => Skeleton is not null && Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);

    /// <summary>The first sample (the static pose of a single-sample clip), or null on a fatal read error.</summary>
    public Pose? Pose => Samples.Count > 0 ? Samples[0] : null;
}

/// <summary>
/// Reads a VRM Animation 1.0 file (<c>.vrma</c>) into poses on a canonical skeleton. It is the
/// inverse of <see cref="Vrm.VrmaExporter"/>: the humanoid node TRS is the clip's rest pose
/// (the VRM T-pose), <c>VRMC_vrm_animation.humanoid.humanBones</c> binds bones to node indices
/// and <c>animations[0]</c> carries the rotation channels and the single hips translation
/// channel.
/// </summary>
public static class VrmaReader
{
    /// <summary>Reads a <c>.vrma</c> file from disk.</summary>
    public static VrmaClip ReadFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>Reads a <c>.vrma</c> file from memory.</summary>
    public static VrmaClip Read(byte[] glbBytes, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(glbBytes);
        var diagnostics = new List<Diagnostic>();
        var emptyNodes = new Dictionary<HumanoidJoint, int>();
        var emptySamples = Array.Empty<Pose>();
        var emptyTimes = Array.Empty<float>();

        if (!GlbFile.TryRead(glbBytes, out var glb, out var error))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"Not a readable GLB file: {error}."));
            return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, emptyNodes, 0, 0);
        }

        JsonDocument document;
        try
        {
            document = glb!.ParseJson();
        }
        catch (JsonException ex)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"The JSON chunk is not valid JSON: {ex.Message}"));
            return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, emptyNodes, 0, 0);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error, "The glTF JSON root is not an object."));
                return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, emptyNodes, 0, 0);
            }

            if (!TryGetAnimationHumanBones(root, out var humanBones))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MissingVrmaExtension,
                    DiagnosticSeverity.Error,
                    "The file has no extensions.VRMC_vrm_animation.humanoid.humanBones map."));
                return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, emptyNodes, 0, 0);
            }

            var nodeMap = new Dictionary<HumanoidJoint, int>();
            foreach (var property in humanBones.EnumerateObject())
            {
                if (!HumanoidMapping.TryParseVrmBoneName(property.Name, out var semantic))
                {
                    continue;
                }

                if (property.Value.ValueKind != JsonValueKind.Object
                    || !property.Value.TryGetProperty("node", out var nodeElement)
                    || nodeElement.ValueKind != JsonValueKind.Number
                    || !nodeElement.TryGetInt32(out var mappedNode))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MalformedGltf,
                        DiagnosticSeverity.Error,
                        $"VRMA humanoid bone '{property.Name}' has no integer node index; it is ignored.",
                        semantic));
                    continue;
                }

                nodeMap[semantic] = mappedNode;
            }

            if (nodeMap.ContainsKey(HumanoidJoint.LeftEye) || nodeMap.ContainsKey(HumanoidJoint.RightEye))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.VrmaEyeBone,
                    DiagnosticSeverity.Warning,
                    "The VRM Animation 1.0 specification does not allow eye bones in humanBones; they are read but gaze should be carried by lookAt."));
            }

            var graph = GltfNodeGraph.Read(root, diagnostics);
            var definition = VrmHumanoidSkeletonBuilder.Build(
                graph, humanBones, VrmVersion.Vrm1, name ?? "VRMA", 0f, diagnostics, validateRequiredBones: true);
            if (definition is null)
            {
                return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, nodeMap, 0, 0);
            }

            var skeleton = new Skeleton(definition);
            var rest = skeleton.RestPose();

            var rotations = new Dictionary<HumanoidJoint, List<Quaternion>>();
            List<Vector3>? hipsTranslations = null;
            float[]? times = null;
            var rotationChannels = 0;
            var translationChannels = 0;

            if (root.TryGetProperty("animations", out var animations))
            {
                if (animations.ValueKind != JsonValueKind.Array)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                        "The glTF 'animations' property is not an array; it is ignored."));
                }
                else if (animations.GetArrayLength() > 0)
                {
                    var animation = animations[0];
                    if (animation.ValueKind != JsonValueKind.Object)
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                            "The first glTF animation is not an object; it is ignored."));
                    }
                    else
                    {
                        var samplers = ReadArray(animation, "samplers", diagnostics);
                        var channels = ReadArray(animation, "channels", diagnostics);
                        var channelIndex = 0;
                        foreach (var channel in channels)
                        {
                            if (channel.ValueKind != JsonValueKind.Object)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel {channelIndex} is not an object; it is ignored."));
                                channelIndex++;
                                continue;
                            }

                            if (!channel.TryGetProperty("sampler", out var samplerElement)
                                || samplerElement.ValueKind != JsonValueKind.Number
                                || !samplerElement.TryGetInt32(out var samplerIndex))
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel {channelIndex} has no integer sampler index; it is ignored."));
                                channelIndex++;
                                continue;
                            }

                            if (samplerIndex < 0 || samplerIndex >= samplers.Length)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.VrmaChannelIgnored,
                                    DiagnosticSeverity.Warning,
                                    $"Animation channel references sampler {samplerIndex}, which does not exist; the channel is ignored."));
                                channelIndex++;
                                continue;
                            }

                            var sampler = samplers[samplerIndex];
                            if (sampler.ValueKind != JsonValueKind.Object)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation sampler {samplerIndex} is not an object; the channel is ignored."));
                                channelIndex++;
                                continue;
                            }

                            if (!channel.TryGetProperty("target", out var target) || target.ValueKind != JsonValueKind.Object)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel {channelIndex} has no object target; it is ignored."));
                                channelIndex++;
                                continue;
                            }

                            string? path = null;
                            if (target.TryGetProperty("path", out var pathElement))
                            {
                                if (pathElement.ValueKind != JsonValueKind.String)
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                        $"Animation channel {channelIndex} has a non-string target path; it is ignored."));
                                    channelIndex++;
                                    continue;
                                }

                                path = pathElement.GetString();
                            }

                            var nodeIndex = -1;
                            if (target.TryGetProperty("node", out var nodeElement))
                            {
                                if (nodeElement.ValueKind != JsonValueKind.Number || !nodeElement.TryGetInt32(out nodeIndex))
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                        $"Animation channel {channelIndex} has a non-integer target node; it is ignored."));
                                    channelIndex++;
                                    continue;
                                }
                            }

                            HumanoidJoint? semantic = null;
                            foreach (var (bone, mappedNode) in nodeMap)
                            {
                                if (mappedNode == nodeIndex)
                                {
                                    semantic = bone;
                                    break;
                                }
                            }

                            if (semantic is not { } joint || skeleton.IndexOf(joint) < 0)
                            {
                                channelIndex++;
                                continue;
                            }

                            if (!sampler.TryGetProperty("output", out var outputElement)
                                || outputElement.ValueKind != JsonValueKind.Number
                                || !outputElement.TryGetInt32(out var outputIndex))
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel for {joint} has no integer output accessor index; it is ignored.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            var components = path == "translation" ? 3 : 4;
                            var values = GltfAccessors.ReadFloats(root, glb!.Bin, outputIndex, components, out var accessorError);
                            if (values is null)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.InvalidGlb,
                                    DiagnosticSeverity.Error,
                                    $"Animation channel for {joint} has an unreadable output accessor: {accessorError}.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            if (sampler.TryGetProperty("input", out var inputElement))
                            {
                                if (inputElement.ValueKind != JsonValueKind.Number
                                    || !inputElement.TryGetInt32(out var inputIndex))
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                        $"Animation sampler {samplerIndex} has a non-integer input accessor index; sample times are ignored.",
                                        joint));
                                }
                                else
                                {
                                    var inputTimes = GltfAccessors.ReadFloats(root, glb!.Bin, inputIndex, 1, out _);
                                    if (inputTimes is not null && inputTimes.Length > 0 && (times is null || inputTimes.Length > times.Length))
                                    {
                                        times = inputTimes;
                                    }
                                }
                            }

                            if (path == "rotation")
                            {
                                var list = new List<Quaternion>(values.Length / 4);
                                for (var i = 0; i + 3 < values.Length; i += 4)
                                {
                                    list.Add(QuaternionMath.Normalize(new Quaternion(values[i], values[i + 1], values[i + 2], values[i + 3])));
                                }

                                rotations[joint] = list;
                                rotationChannels++;
                            }
                            else if (path == "translation")
                            {
                                if (joint != HumanoidJoint.Hips)
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.VrmaChannelIgnored,
                                        DiagnosticSeverity.Warning,
                                        $"Translation channel on non-hips humanoid bone {joint} is ignored (only hips may carry a translation).",
                                        joint));
                                }
                                else
                                {
                                    var list = new List<Vector3>(values.Length / 3);
                                    for (var i = 0; i + 2 < values.Length; i += 3)
                                    {
                                        list.Add(new Vector3(values[i], values[i + 1], values[i + 2]));
                                    }

                                    hipsTranslations = list;
                                    translationChannels++;
                                }
                            }

                            channelIndex++;
                        }
                    }
                }
            }

            var sampleCount = 1;
            foreach (var list in rotations.Values)
            {
                sampleCount = Math.Max(sampleCount, list.Count);
            }

            if (hipsTranslations is not null)
            {
                sampleCount = Math.Max(sampleCount, hipsTranslations.Count);
            }

            if (times is not null)
            {
                sampleCount = Math.Max(sampleCount, times.Length);
            }

            var samples = new List<Pose>(sampleCount);
            var sampleTimes = new float[sampleCount];
            for (var k = 0; k < sampleCount; k++)
            {
                var local = (Quaternion[])rest.LocalRotations.Clone();
                foreach (var (joint, list) in rotations)
                {
                    local[skeleton.IndexOf(joint)] = list[Math.Min(k, list.Count - 1)];
                }

                var rootTranslation = rest.RootTranslation;
                if (hipsTranslations is not null)
                {
                    rootTranslation = hipsTranslations[Math.Min(k, hipsTranslations.Count - 1)];
                }

                samples.Add(new Pose(local, rootTranslation));
                sampleTimes[k] = times is not null && k < times.Length ? times[k] : k / 30f;
            }

            return new VrmaClip(definition, samples, sampleTimes, diagnostics, nodeMap, rotationChannels, translationChannels);
        }
    }

    private static JsonElement[] ReadArray(JsonElement parent, string property, List<Diagnostic> diagnostics)
    {
        if (!parent.TryGetProperty(property, out var array))
        {
            return Array.Empty<JsonElement>();
        }

        if (array.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                $"The glTF animation '{property}' property is not an array; it is ignored."));
            return Array.Empty<JsonElement>();
        }

        return array.EnumerateArray().ToArray();
    }

    private static bool TryGetAnimationHumanBones(JsonElement root, out JsonElement humanBones)
    {
        humanBones = default;
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("extensions", out var extensions)
            && extensions.ValueKind == JsonValueKind.Object
            && extensions.TryGetProperty("VRMC_vrm_animation", out var vrmAnimation)
            && vrmAnimation.ValueKind == JsonValueKind.Object
            && vrmAnimation.TryGetProperty("humanoid", out var humanoid)
            && humanoid.ValueKind == JsonValueKind.Object
            && humanoid.TryGetProperty("humanBones", out humanBones)
            && humanBones.ValueKind == JsonValueKind.Object;
    }
}
