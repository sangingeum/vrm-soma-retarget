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

    /// <summary>
    /// The sample time in seconds for each entry of <see cref="Samples"/>: the sorted union of
    /// every channel's key times, so channels keyed at different times are sampled on one
    /// common time base.
    /// </summary>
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
/// inverse of <see cref="Vrma.VrmaExporter"/>: the humanoid node TRS is the clip's rest pose
/// (the VRM T-pose), <c>VRMC_vrm_animation.humanoid.humanBones</c> binds bones to node indices
/// and <c>animations[0]</c> carries the rotation channels and the single hips translation
/// channel.
/// </summary>
/// <remarks>
/// A channel value is the animated node-local transform relative to the node's parent in the
/// file, and that parent need not be a humanoid bone. Each sample is therefore evaluated
/// through the full node chain to world transforms (the rest TRS for nodes without a channel,
/// the sampled values for nodes with one), and the world transforms become the canonical locals
/// <c>A(b) = W(parent)^T W(b)</c> (root: <c>A(root) = W(root)</c>) plus the model-space hips
/// translation. All channels are sampled on one common time base, the sorted union of their
/// key times; <c>LINEAR</c> (slerp for rotations), <c>STEP</c> and <c>CUBICSPLINE</c> (value and
/// tangent triplets) are supported, and any other interpolation is reported as an error
/// diagnostic <see cref="DiagnosticCodes.VrmaUnsupportedInterpolation"/>.
/// </remarks>
public static class VrmaReader
{
    private enum VrmaInterpolation
    {
        Linear,
        Step,
        CubicSpline,
    }

    private sealed class RotationChannel
    {
        public RotationChannel(
            HumanoidJoint joint,
            int node,
            VrmaInterpolation interpolation,
            float[] times,
            Vector4[] values,
            Vector4[]? inTangents,
            Vector4[]? outTangents)
        {
            Joint = joint;
            Node = node;
            Interpolation = interpolation;
            Times = times;
            Values = values;
            InTangents = inTangents;
            OutTangents = outTangents;
        }

        public HumanoidJoint Joint { get; }

        public int Node { get; }

        public VrmaInterpolation Interpolation { get; }

        /// <summary>Key times in seconds, strictly increasing.</summary>
        public float[] Times { get; }

        /// <summary>One rotation value per key, raw glTF quaternion components.</summary>
        public Vector4[] Values { get; }

        /// <summary>In-tangents per key (<c>CUBICSPLINE</c> only), raw components.</summary>
        public Vector4[]? InTangents { get; }

        /// <summary>Out-tangents per key (<c>CUBICSPLINE</c> only), raw components.</summary>
        public Vector4[]? OutTangents { get; }
    }

    private sealed class TranslationChannel
    {
        public TranslationChannel(
            int node,
            VrmaInterpolation interpolation,
            float[] times,
            Vector3[] values,
            Vector3[]? inTangents,
            Vector3[]? outTangents)
        {
            Node = node;
            Interpolation = interpolation;
            Times = times;
            Values = values;
            InTangents = inTangents;
            OutTangents = outTangents;
        }

        public int Node { get; }

        public VrmaInterpolation Interpolation { get; }

        /// <summary>Key times in seconds, strictly increasing.</summary>
        public float[] Times { get; }

        /// <summary>One translation value per key, metres.</summary>
        public Vector3[] Values { get; }

        /// <summary>In-tangents per key (<c>CUBICSPLINE</c> only).</summary>
        public Vector3[]? InTangents { get; }

        /// <summary>Out-tangents per key (<c>CUBICSPLINE</c> only).</summary>
        public Vector3[]? OutTangents { get; }
    }

    /// <summary>Reads a <c>.vrma</c> file from disk.</summary>
    public static VrmaClip ReadFile(string path)
    {
        Guard.NotNullOrEmpty(path);
        return Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>Reads a <c>.vrma</c> file from memory.</summary>
    public static VrmaClip Read(byte[] glbBytes, string? name = null)
    {
        Guard.NotNull(glbBytes);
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
        catch (System.Text.DecoderFallbackException ex)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"The JSON chunk is not valid UTF-8: {ex.Message}"));
            return new VrmaClip(null, emptySamples, emptyTimes, diagnostics, emptyNodes, 0, 0);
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

            var rotations = new Dictionary<HumanoidJoint, RotationChannel>();
            TranslationChannel? hipsTranslation = null;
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
                        var nodeToSemantic = new Dictionary<int, HumanoidJoint>(nodeMap.Count);
                        foreach (var (bone, mappedNode) in nodeMap)
                        {
                            if (!nodeToSemantic.ContainsKey(mappedNode))
                            {
                                nodeToSemantic[mappedNode] = bone;
                            }
                        }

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

                            if (!nodeToSemantic.TryGetValue(nodeIndex, out var joint) || skeleton.IndexOf(joint) < 0)
                            {
                                channelIndex++;
                                continue;
                            }

                            if (path != "rotation" && path != "translation")
                            {
                                channelIndex++;
                                continue;
                            }

                            if (path == "translation" && joint != HumanoidJoint.Hips)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.VrmaChannelIgnored,
                                    DiagnosticSeverity.Warning,
                                    $"Translation channel on non-hips humanoid bone {joint} is ignored (only hips may carry a translation).",
                                    joint));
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

                            var interpolation = VrmaInterpolation.Linear;
                            if (sampler.TryGetProperty("interpolation", out var interpolationElement))
                            {
                                if (interpolationElement.ValueKind != JsonValueKind.String)
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                        $"Animation sampler {samplerIndex} has a non-string interpolation; the channel is ignored.",
                                        joint));
                                    channelIndex++;
                                    continue;
                                }

                                var interpolationName = interpolationElement.GetString();
                                if (interpolationName == "LINEAR")
                                {
                                    interpolation = VrmaInterpolation.Linear;
                                }
                                else if (interpolationName == "STEP")
                                {
                                    interpolation = VrmaInterpolation.Step;
                                }
                                else if (interpolationName == "CUBICSPLINE")
                                {
                                    interpolation = VrmaInterpolation.CubicSpline;
                                }
                                else
                                {
                                    diagnostics.Add(new Diagnostic(
                                        DiagnosticCodes.VrmaUnsupportedInterpolation,
                                        DiagnosticSeverity.Error,
                                        $"Animation sampler {samplerIndex} uses interpolation '{interpolationName}', which is not supported; the channel is ignored.",
                                        joint));
                                    channelIndex++;
                                    continue;
                                }
                            }

                            if (!sampler.TryGetProperty("input", out var inputElement)
                                || inputElement.ValueKind != JsonValueKind.Number
                                || !inputElement.TryGetInt32(out var inputIndex))
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation sampler {samplerIndex} has no integer input accessor index; sample times are ignored.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            var inputTimes = GltfAccessors.ReadFloats(root, glb!.Bin, inputIndex, 1, out var inputError);
                            if (inputTimes is null || inputTimes.Length == 0)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation sampler {samplerIndex} has an unreadable input accessor: {(inputTimes is null ? inputError : "no key times")}; the channel is ignored.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            if (!IsStrictlyIncreasing(inputTimes))
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation sampler {samplerIndex} has key times that are not strictly increasing; the channel is ignored.",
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

                            var keyCount = inputTimes.Length;
                            var valuesPerKey = interpolation == VrmaInterpolation.CubicSpline ? 3 : 1;
                            if (values.Length != keyCount * valuesPerKey * components)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel for {joint} has {values.Length / components} output values for {keyCount} key times with {interpolation} interpolation; it is ignored.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            if (!AreAllFinite(values))
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"Animation channel for {joint} contains non-finite output values; the channel is ignored.",
                                    joint));
                                channelIndex++;
                                continue;
                            }

                            var hasTangents = interpolation == VrmaInterpolation.CubicSpline;
                            if (path == "rotation")
                            {
                                rotations[joint] = BuildRotationChannel(joint, nodeIndex, interpolation, inputTimes, values, hasTangents);
                                rotationChannels++;
                            }
                            else
                            {
                                hipsTranslation = BuildTranslationChannel(nodeIndex, interpolation, inputTimes, values, hasTangents);
                                translationChannels++;
                            }

                            channelIndex++;
                        }
                    }
                }
            }

            // Common time base: every channel is sampled at the sorted union of all key times, so
            // channels keyed at different times stay aligned instead of being index-clamped.
            var sampleTimes = BuildCommonTimeBase(rotations.Values, hipsTranslation);
            var jointNode = new int[skeleton.Count];
            for (var j = 0; j < skeleton.Count; j++)
            {
                jointNode[j] = nodeMap[skeleton.SemanticOf(j)];
            }

            var nodeCount = graph.Count;
            var localRotation = new Quaternion[nodeCount];
            var localTranslation = new Vector3[nodeCount];
            var worldPosition = new Vector3[nodeCount];
            var worldRotation = new Quaternion[nodeCount];
            var sampledRotation = new Quaternion[nodeCount];
            var hasSampledRotation = new bool[nodeCount];
            var hipsNode = hipsTranslation?.Node ?? jointNode[skeleton.RootIndex];
            var samples = new List<Pose>(sampleTimes.Length);
            foreach (var time in sampleTimes)
            {
                Array.Copy(graph.LocalRotation, localRotation, nodeCount);
                Array.Copy(graph.LocalTranslation, localTranslation, nodeCount);
                Array.Clear(hasSampledRotation, 0, nodeCount);
                foreach (var channel in rotations.Values)
                {
                    var sampled = SampleRotation(channel, time);
                    localRotation[channel.Node] = sampled;
                    sampledRotation[channel.Node] = sampled;
                    hasSampledRotation[channel.Node] = true;
                }

                if (hipsTranslation is not null)
                {
                    localTranslation[hipsTranslation.Node] = SampleTranslation(hipsTranslation, time);
                }

                ComputeWorldTransforms(graph, localTranslation, localRotation, worldPosition, worldRotation);

                var local = new Quaternion[skeleton.Count];
                for (var j = 0; j < skeleton.Count; j++)
                {
                    var node = jointNode[j];
                    var parent = skeleton.ParentOf(j);
                    if (graph.Parent[node] < 0 ? parent < 0 : parent >= 0 && graph.Parent[node] == jointNode[parent])
                    {
                        // The node sits directly under its humanoid parent (or is the graph root):
                        // the canonical local is the node's own local rotation, kept exactly as
                        // sampled instead of going through a world round trip.
                        local[j] = localRotation[node];
                        continue;
                    }

                    var world = worldRotation[node];
                    var canonical = parent < 0
                        ? world
                        : QuaternionMath.Multiply(QuaternionMath.Conjugate(worldRotation[jointNode[parent]]), world);
                    if (hasSampledRotation[node])
                    {
                        canonical = QuaternionMath.AlignSign(canonical, sampledRotation[node]);
                    }

                    local[j] = canonical;
                }

                var rootTranslation = graph.Parent[hipsNode] < 0
                    ? localTranslation[hipsNode]
                    : worldPosition[hipsNode];
                samples.Add(new Pose(local, rootTranslation));
            }

            return new VrmaClip(definition, samples, sampleTimes, diagnostics, nodeMap, rotationChannels, translationChannels);
        }
    }

    private static RotationChannel BuildRotationChannel(
        HumanoidJoint joint,
        int node,
        VrmaInterpolation interpolation,
        float[] times,
        float[] values,
        bool hasTangents)
    {
        var keyCount = times.Length;
        var keys = new Vector4[keyCount];
        var inTangents = hasTangents ? new Vector4[keyCount] : null;
        var outTangents = hasTangents ? new Vector4[keyCount] : null;
        for (var k = 0; k < keyCount; k++)
        {
            var first = hasTangents ? k * 3 : k;
            if (hasTangents)
            {
                inTangents![k] = ReadVector4(values, first * 4);
                outTangents![k] = ReadVector4(values, (first + 2) * 4);
            }

            keys[k] = ReadVector4(values, (first + (hasTangents ? 1 : 0)) * 4);
        }

        return new RotationChannel(joint, node, interpolation, times, keys, inTangents, outTangents);
    }

    private static TranslationChannel BuildTranslationChannel(
        int node,
        VrmaInterpolation interpolation,
        float[] times,
        float[] values,
        bool hasTangents)
    {
        var keyCount = times.Length;
        var keys = new Vector3[keyCount];
        var inTangents = hasTangents ? new Vector3[keyCount] : null;
        var outTangents = hasTangents ? new Vector3[keyCount] : null;
        for (var k = 0; k < keyCount; k++)
        {
            var first = hasTangents ? k * 3 : k;
            if (hasTangents)
            {
                inTangents![k] = ReadVector3(values, first * 3);
                outTangents![k] = ReadVector3(values, (first + 2) * 3);
            }

            keys[k] = ReadVector3(values, (first + (hasTangents ? 1 : 0)) * 3);
        }

        return new TranslationChannel(node, interpolation, times, keys, inTangents, outTangents);
    }

    private static Vector3 ReadVector3(float[] values, int offset)
        => new(values[offset], values[offset + 1], values[offset + 2]);

    private static Vector4 ReadVector4(float[] values, int offset)
        => new(values[offset], values[offset + 1], values[offset + 2], values[offset + 3]);

    private static bool IsStrictlyIncreasing(float[] times)
    {
        for (var i = 0; i < times.Length; i++)
        {
            if (!float.IsFinite(times[i]) || (i > 0 && !(times[i] > times[i - 1])))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreAllFinite(float[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            if (!float.IsFinite(values[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static float[] BuildCommonTimeBase(
        IEnumerable<RotationChannel> rotationChannels,
        TranslationChannel? translationChannel)
    {
        var all = new List<float>();
        foreach (var channel in rotationChannels)
        {
            all.AddRange(channel.Times);
        }

        if (translationChannel is not null)
        {
            all.AddRange(translationChannel.Times);
        }

        if (all.Count == 0)
        {
            return new[] { 0f };
        }

        all.Sort();
        var times = new List<float>(all.Count);
        foreach (var time in all)
        {
            if (times.Count == 0 || time - times[times.Count - 1] > 1e-6f)
            {
                times.Add(time);
            }
        }

        return times.ToArray();
    }

    private static int KeyAt(float[] times, float time)
    {
        var key = 0;
        while (key + 1 < times.Length && times[key + 1] <= time)
        {
            key++;
        }

        return key;
    }

    private static Quaternion SampleRotation(RotationChannel channel, float time)
    {
        var times = channel.Times;
        var last = times.Length - 1;
        if (last == 0 || time <= times[0])
        {
            return ToQuaternion(channel.Values[0]);
        }

        if (time >= times[last])
        {
            return ToQuaternion(channel.Values[last]);
        }

        var key = KeyAt(times, time);
        switch (channel.Interpolation)
        {
            case VrmaInterpolation.Step:
                return ToQuaternion(channel.Values[key]);
            case VrmaInterpolation.Linear:
            {
                var fraction = (time - times[key]) / (times[key + 1] - times[key]);
                return QuaternionMath.Slerp(ToQuaternion(channel.Values[key]), ToQuaternion(channel.Values[key + 1]), fraction);
            }

            default:
            {
                var span = times[key + 1] - times[key];
                var value = Hermite(
                    channel.Values[key], channel.OutTangents![key],
                    channel.Values[key + 1], channel.InTangents![key + 1],
                    (time - times[key]) / span, span);
                return QuaternionMath.Normalize(new Quaternion(value.X, value.Y, value.Z, value.W));
            }
        }
    }

    private static Vector3 SampleTranslation(TranslationChannel channel, float time)
    {
        var times = channel.Times;
        var last = times.Length - 1;
        if (last == 0 || time <= times[0])
        {
            return channel.Values[0];
        }

        if (time >= times[last])
        {
            return channel.Values[last];
        }

        var key = KeyAt(times, time);
        switch (channel.Interpolation)
        {
            case VrmaInterpolation.Step:
                return channel.Values[key];
            case VrmaInterpolation.Linear:
            {
                var fraction = (time - times[key]) / (times[key + 1] - times[key]);
                return Vector3.Lerp(channel.Values[key], channel.Values[key + 1], fraction);
            }

            default:
            {
                var span = times[key + 1] - times[key];
                return Hermite(
                    channel.Values[key], channel.OutTangents![key],
                    channel.Values[key + 1], channel.InTangents![key + 1],
                    (time - times[key]) / span, span);
            }
        }
    }

    /// <summary>
    /// The glTF cubic spline segment between two keys (glTF 2.0 Appendix C): a cubic Hermite
    /// polynomial with the out-tangent of the first key and the in-tangent of the second,
    /// scaled by the key interval <paramref name="span"/>.
    /// </summary>
    private static Vector4 Hermite(Vector4 start, Vector4 startTangent, Vector4 end, Vector4 endTangent, float t, float span)
    {
        var t2 = t * t;
        var t3 = t2 * t;
        return start * (2f * t3 - 3f * t2 + 1f)
            + startTangent * ((t3 - 2f * t2 + t) * span)
            + end * (-2f * t3 + 3f * t2)
            + endTangent * ((t3 - t2) * span);
    }

    private static Vector3 Hermite(Vector3 start, Vector3 startTangent, Vector3 end, Vector3 endTangent, float t, float span)
    {
        var t2 = t * t;
        var t3 = t2 * t;
        return start * (2f * t3 - 3f * t2 + 1f)
            + startTangent * ((t3 - 2f * t2 + t) * span)
            + end * (-2f * t3 + 3f * t2)
            + endTangent * ((t3 - t2) * span);
    }

    private static Quaternion ToQuaternion(Vector4 value)
        => QuaternionMath.Normalize(new Quaternion(value.X, value.Y, value.Z, value.W));

    /// <summary>
    /// Evaluates the world rotation and position of every node for one sample: each node uses
    /// its rest TRS except where a sampled value replaces the local rotation (or the hips
    /// translation), composed down the parent chain exactly like <see cref="GltfNodeGraph"/>.
    /// </summary>
    private static void ComputeWorldTransforms(
        GltfNodeGraph graph,
        Vector3[] localTranslation,
        Quaternion[] localRotation,
        Vector3[] worldPosition,
        Quaternion[] worldRotation)
    {
        var count = graph.Count;
        var worldMatrices = new Matrix4x4[count];
        var computed = new bool[count];
        var chain = new List<int>();
        for (var i = 0; i < count; i++)
        {
            if (computed[i])
            {
                continue;
            }

            chain.Clear();
            var current = i;
            while (current >= 0 && !computed[current])
            {
                chain.Add(current);
                current = graph.Parent[current];
            }

            for (var k = chain.Count - 1; k >= 0; k--)
            {
                var node = chain[k];
                var local = Matrix4x4.CreateScale(graph.LocalScale[node])
                    * Matrix4x4.CreateFromQuaternion(localRotation[node])
                    * Matrix4x4.CreateTranslation(localTranslation[node]);
                var parent = graph.Parent[node];
                var world = parent < 0 ? local : local * worldMatrices[parent];
                worldMatrices[node] = world;
                if (Matrix4x4.Decompose(world, out _, out var rotation, out var position))
                {
                    worldRotation[node] = QuaternionMath.Normalize(rotation);
                    worldPosition[node] = position;
                }
                else
                {
                    worldRotation[node] = parent < 0
                        ? localRotation[node]
                        : QuaternionMath.Normalize(QuaternionMath.Multiply(worldRotation[parent], localRotation[node]));
                    worldPosition[node] = new Vector3(world.M41, world.M42, world.M43);
                }

                computed[node] = true;
            }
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
