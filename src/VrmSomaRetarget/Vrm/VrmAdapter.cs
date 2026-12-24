using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// The result of reading a VRM 1.0 file: the canonical skeleton built from the humanoid bone
/// map and the rest pose, plus the diagnostics raised while reading it.
/// </summary>
public sealed class VrmModel
{
    internal VrmModel(SkeletonDefinition? definition, IReadOnlyList<Diagnostic> diagnostics, string? metaName, float height)
    {
        Definition = definition;
        Skeleton = definition is null ? null : new Skeleton(definition);
        Diagnostics = diagnostics;
        MetaName = metaName;
        Height = height;
    }

    /// <summary>The canonical skeleton definition, or null when the file could not be read as a VRM.</summary>
    public SkeletonDefinition? Definition { get; }

    /// <summary>The canonical skeleton, or null when the file could not be read as a VRM.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>Named diagnostics raised while reading: missing optional bones, scale, handedness, forward axis.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>The VRM meta name when the file carries one.</summary>
    public string? MetaName { get; }

    /// <summary>Mesh height in metres: the union of the POSITION accessor bounds of every mesh primitive.</summary>
    public float Height { get; }

    /// <summary>True when a skeleton was built and no diagnostic is an error.</summary>
    public bool IsValid => Skeleton is not null && !HasErrors;

    /// <summary>True when any diagnostic has error severity.</summary>
    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Reads a VRM 1.0 file: the GLB container, the <c>VRMC_vrm.humanoid.humanBones</c> map, the
/// node TRS chain and the rest pose.
/// </summary>
/// <remarks>
/// The rest pose of the file is its bind pose (VRM 1.0 requires a T-pose). For each humanoid
/// bone the adapter computes the world rest position and orientation through the node chain —
/// composing through non-humanoid intermediate nodes — and derives the canonical local rest
/// transform from the world rest orientations, <c>t(b) = O(p)^T (P(b) - P(p))</c> and
/// <c>L(b) = O(p)^T O(b)</c>. The parent of a humanoid bone is its nearest humanoid ancestor.
/// Failures are named diagnostics, not exceptions.
/// </remarks>
public static class VrmAdapter
{
    /// <summary>Reads a VRM 1.0 file from disk.</summary>
    public static VrmModel ReadFile(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Read(File.ReadAllBytes(path), Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>Reads a VRM 1.0 file from memory.</summary>
    public static VrmModel Read(byte[] glbBytes, string? name = null)
    {
        ArgumentNullException.ThrowIfNull(glbBytes);
        var diagnostics = new List<Diagnostic>();
        if (!GlbFile.TryRead(glbBytes, out var glb, out var error))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"Not a readable GLB file: {error}."));
            return new VrmModel(null, diagnostics, null, 0f);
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
            return new VrmModel(null, diagnostics, null, 0f);
        }

        using (document)
        {
            var root = document.RootElement;
            if (!TryGetHumanBones(root, out var humanBones))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MissingVrmExtension,
                    DiagnosticSeverity.Error,
                    "The file has no extensions.VRMC_vrm.humanoid.humanBones map."));
                return new VrmModel(null, diagnostics, null, 0f);
            }

            var graph = GltfNodeGraph.Read(root);
            var height = ReadMeshHeight(root);
            var metaName = ReadMetaName(root);
            var definition = VrmHumanoidSkeletonBuilder.Build(
                graph, humanBones, name ?? metaName ?? "VRM", height, diagnostics, validateRequiredBones: true);
            return new VrmModel(definition, diagnostics, metaName, height);
        }
    }

    internal static bool TryGetHumanBones(JsonElement root, out JsonElement humanBones)
    {
        humanBones = default;
        return root.TryGetProperty("extensions", out var extensions)
            && extensions.TryGetProperty("VRMC_vrm", out var vrm)
            && vrm.TryGetProperty("humanoid", out var humanoid)
            && humanoid.TryGetProperty("humanBones", out humanBones)
            && humanBones.ValueKind == JsonValueKind.Object;
    }

    private static string? ReadMetaName(JsonElement root)
    {
        if (root.TryGetProperty("extensions", out var extensions)
            && extensions.TryGetProperty("VRMC_vrm", out var vrm)
            && vrm.TryGetProperty("meta", out var meta)
            && meta.TryGetProperty("name", out var name)
            && name.ValueKind == JsonValueKind.String)
        {
            return name.GetString();
        }

        return null;
    }

    private static float ReadMeshHeight(JsonElement root)
    {
        if (!root.TryGetProperty("meshes", out var meshes) || meshes.ValueKind != JsonValueKind.Array
            || !root.TryGetProperty("accessors", out var accessors) || accessors.ValueKind != JsonValueKind.Array)
        {
            return 0f;
        }

        var min = float.PositiveInfinity;
        var max = float.NegativeInfinity;
        foreach (var mesh in meshes.EnumerateArray())
        {
            if (!mesh.TryGetProperty("primitives", out var primitives) || primitives.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var primitive in primitives.EnumerateArray())
            {
                if (!primitive.TryGetProperty("attributes", out var attributes)
                    || !attributes.TryGetProperty("POSITION", out var positionElement)
                    || positionElement.ValueKind != JsonValueKind.Number)
                {
                    continue;
                }

                var accessorIndex = positionElement.GetInt32();
                if (accessorIndex < 0 || accessorIndex >= accessors.GetArrayLength())
                {
                    continue;
                }

                var accessor = accessors[accessorIndex];
                if (accessor.TryGetProperty("min", out var minElement) && minElement.GetArrayLength() >= 2
                    && accessor.TryGetProperty("max", out var maxElement) && maxElement.GetArrayLength() >= 2)
                {
                    min = MathF.Min(min, minElement[1].GetSingle());
                    max = MathF.Max(max, maxElement[1].GetSingle());
                }
            }
        }

        return float.IsInfinity(min) || float.IsInfinity(max) ? 0f : max - min;
    }
}

/// <summary>
/// Builds the canonical skeleton of a VRM humanoid from a glTF node graph and a humanoid bone
/// map. Shared by <see cref="VrmAdapter"/> (a <c>.vrm</c> file) and <see cref="VrmaReader"/> (a
/// <c>.vrma</c> clip, whose nodes are the T-pose hierarchy).
/// </summary>
internal static class VrmHumanoidSkeletonBuilder
{
    private static readonly HumanoidJoint[] RequiredBones =
    {
        HumanoidJoint.Hips, HumanoidJoint.Spine, HumanoidJoint.Head,
        HumanoidJoint.LeftUpperArm, HumanoidJoint.LeftLowerArm, HumanoidJoint.LeftHand,
        HumanoidJoint.RightUpperArm, HumanoidJoint.RightLowerArm, HumanoidJoint.RightHand,
        HumanoidJoint.LeftUpperLeg, HumanoidJoint.LeftLowerLeg, HumanoidJoint.LeftFoot,
        HumanoidJoint.RightUpperLeg, HumanoidJoint.RightLowerLeg, HumanoidJoint.RightFoot,
    };

    private static readonly HumanoidJoint[] OptionalBodyBones =
    {
        HumanoidJoint.UpperChest, HumanoidJoint.Neck, HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye, HumanoidJoint.RightEye,
        HumanoidJoint.LeftShoulder, HumanoidJoint.RightShoulder,
        HumanoidJoint.LeftToes, HumanoidJoint.RightToes,
    };

    public static SkeletonDefinition? Build(
        GltfNodeGraph graph,
        JsonElement humanBones,
        string name,
        float height,
        List<Diagnostic> diagnostics,
        bool validateRequiredBones)
    {
        var boneNodes = new Dictionary<HumanoidJoint, int>();
        foreach (var property in humanBones.EnumerateObject())
        {
            if (!HumanoidMapping.TryParseVrmBoneName(property.Name, out var semantic))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.UnknownBoneName,
                    DiagnosticSeverity.Warning,
                    $"Unknown VRM humanoid bone name '{property.Name}' is ignored."));
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Object
                || !property.Value.TryGetProperty("node", out var nodeElement)
                || nodeElement.ValueKind != JsonValueKind.Number)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BoneNotInNodeTree,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{property.Name}' has no node index and is ignored.",
                    semantic));
                continue;
            }

            var nodeIndex = nodeElement.GetInt32();
            if (nodeIndex < 0 || nodeIndex >= graph.Count)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BoneNotInNodeTree,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{property.Name}' references node {nodeIndex}, which does not exist.",
                    semantic));
                continue;
            }

            boneNodes[semantic] = nodeIndex;
        }

        if (validateRequiredBones)
        {
            foreach (var required in RequiredBones)
            {
                if (!boneNodes.ContainsKey(required))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MissingRequiredBone,
                        DiagnosticSeverity.Error,
                        $"Required VRM humanoid bone '{HumanoidMapping.VrmBoneName(required)}' is missing.",
                        required));
                }
            }
        }

        foreach (var optional in OptionalBodyBones)
        {
            if (!boneNodes.ContainsKey(optional))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MissingOptionalBone,
                    DiagnosticSeverity.Info,
                    $"The VRM humanoid has no '{HumanoidMapping.VrmBoneName(optional)}' bone.",
                    optional));
            }
        }

        var missingFingers = 0;
        foreach (var finger in HumanoidMapping.VrmOnlyBones)
        {
            if (!boneNodes.ContainsKey(finger))
            {
                missingFingers++;
            }
        }

        foreach (var distal in DistalFingerBones)
        {
            if (!boneNodes.ContainsKey(distal))
            {
                missingFingers++;
            }
        }

        if (missingFingers > 0)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MissingOptionalBone,
                DiagnosticSeverity.Info,
                $"The VRM humanoid has no finger bones: {missingFingers} of 30 absent."));
        }

        if (!boneNodes.ContainsKey(HumanoidJoint.Hips))
        {
            return null;
        }

        var nodeToSemantic = new Dictionary<int, HumanoidJoint>(boneNodes.Count);
        foreach (var (semantic, node) in boneNodes)
        {
            nodeToSemantic[node] = semantic;
        }

        // Validate scale and handedness of the humanoid nodes, and report matrix-encoded nodes.
        foreach (var (semantic, node) in boneNodes)
        {
            var scale = graph.LocalScale[node];
            if (scale.X <= 0f || scale.Y <= 0f || scale.Z <= 0f)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.NonPositiveScale,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a non-positive scale ({scale.X}, {scale.Y}, {scale.Z}).",
                    semantic));
            }
            else
            {
                var min = MathF.Min(scale.X, MathF.Min(scale.Y, scale.Z));
                var max = MathF.Max(scale.X, MathF.Max(scale.Y, scale.Z));
                if (max - min > 1e-3f * max)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.NonUniformScale,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a non-uniform scale ({scale.X}, {scale.Y}, {scale.Z}); VRM 1.0 requires uniform positive scale.",
                        semantic));
                }
            }

            if (graph.HasMatrix[node])
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MatrixNode,
                    DiagnosticSeverity.Info,
                    $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' is stored as a matrix; it was decomposed to TRS.",
                    semantic));
            }

            var determinant = Mat3.FromQuaternion(graph.WorldRotation[node]).Determinant;
            if (MathF.Abs(determinant - 1f) > 1e-3f)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.Handedness,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a rest rotation with determinant {determinant:0.######} (expected +1); the rig may be mirrored.",
                    semantic));
            }
        }

        // Nearest humanoid ancestor for every bone.
        var parentSemantic = new Dictionary<HumanoidJoint, HumanoidJoint>();
        foreach (var (semantic, node) in boneNodes)
        {
            if (semantic == HumanoidJoint.Hips)
            {
                continue;
            }

            var p = graph.Parent[node];
            HumanoidJoint? ancestor = null;
            while (p >= 0)
            {
                if (nodeToSemantic.TryGetValue(p, out var candidate) && candidate != semantic)
                {
                    ancestor = candidate;
                    break;
                }

                p = graph.Parent[p];
            }

            if (ancestor is { } found)
            {
                parentSemantic[semantic] = found;
            }
            else
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.BoneNotInNodeTree,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has no humanoid ancestor in the node tree and is ignored.",
                    semantic));
            }
        }

        // Depth of every bone in the humanoid tree; parents-before-children ordering.
        var depth = new Dictionary<HumanoidJoint, int>(boneNodes.Count);
        int DepthOf(HumanoidJoint semantic)
        {
            if (depth.TryGetValue(semantic, out var d))
            {
                return d;
            }

            var walk = 0;
            var current = semantic;
            while (parentSemantic.TryGetValue(current, out var parent))
            {
                walk++;
                current = parent;
                if (walk > boneNodes.Count)
                {
                    break;
                }
            }

            depth[semantic] = walk;
            return walk;
        }

        var ordered = new List<HumanoidJoint> { HumanoidJoint.Hips };
        var rest = new List<HumanoidJoint>();
        foreach (var semantic in boneNodes.Keys)
        {
            if (semantic == HumanoidJoint.Hips)
            {
                continue;
            }

            if (parentSemantic.ContainsKey(semantic))
            {
                rest.Add(semantic);
            }
        }

        rest.Sort((a, b) =>
        {
            var byDepth = DepthOf(a).CompareTo(DepthOf(b));
            return byDepth != 0 ? byDepth : boneNodes[a].CompareTo(boneNodes[b]);
        });
        ordered.AddRange(rest);

        var indexOf = new Dictionary<HumanoidJoint, int>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            indexOf[ordered[i]] = i;
        }

        var joints = new JointDefinition[ordered.Count];
        for (var i = 0; i < ordered.Count; i++)
        {
            var semantic = ordered[i];
            var node = boneNodes[semantic];
            var worldRotation = graph.WorldRotation[node];
            var worldPosition = graph.WorldPosition[node];
            if (semantic == HumanoidJoint.Hips)
            {
                joints[i] = new JointDefinition(semantic, -1, worldPosition, worldRotation);
            }
            else
            {
                var parent = parentSemantic[semantic];
                var parentIndex = indexOf[parent];
                var parentNode = boneNodes[parent];
                var parentRotation = graph.WorldRotation[parentNode];
                var parentPosition = graph.WorldPosition[parentNode];
                var localPosition = QuaternionMath.Rotate(worldPosition - parentPosition, QuaternionMath.Conjugate(parentRotation));
                var localRotation = QuaternionMath.Multiply(QuaternionMath.Conjugate(parentRotation), worldRotation);
                joints[i] = new JointDefinition(semantic, parentIndex, localPosition, localRotation);
            }
        }

        // Forward-axis check: the toe joint must sit forward (+Z) of the ankle on both feet.
        CheckForwardAxis(boneNodes, graph, HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, diagnostics);
        CheckForwardAxis(boneNodes, graph, HumanoidJoint.RightFoot, HumanoidJoint.RightToes, diagnostics);

        return new SkeletonDefinition(name, joints, 0, height);
    }

    private static readonly HumanoidJoint[] DistalFingerBones =
    {
        HumanoidJoint.LeftThumbDistal, HumanoidJoint.LeftMiddleDistal,
        HumanoidJoint.RightThumbDistal, HumanoidJoint.RightMiddleDistal,
    };

    private static void CheckForwardAxis(
        Dictionary<HumanoidJoint, int> boneNodes,
        GltfNodeGraph graph,
        HumanoidJoint foot,
        HumanoidJoint toes,
        List<Diagnostic> diagnostics)
    {
        if (!boneNodes.TryGetValue(foot, out var footNode) || !boneNodes.TryGetValue(toes, out var toesNode))
        {
            return;
        }

        if (graph.WorldPosition[toesNode].Z <= graph.WorldPosition[footNode].Z)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.ForwardAxis,
                DiagnosticSeverity.Error,
                $"{HumanoidMapping.VrmBoneName(toes)} is not forward (+Z) of {HumanoidMapping.VrmBoneName(foot)} in the rest pose; the rig does not face +Z.",
                toes));
        }
    }
}
