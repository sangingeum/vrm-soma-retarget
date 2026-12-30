using System.Numerics;
using System.Text.Json;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;

namespace VrmSomaRetarget.Vrm;

/// <summary>Which VRM specification a file follows.</summary>
public enum VrmVersion
{
    /// <summary>VRM 0.x (<c>extensions.VRM</c>): faces -Z, humanoid bones in an array.</summary>
    Vrm0,

    /// <summary>VRM 1.0 (<c>extensions.VRMC_vrm</c>): faces +Z, humanoid bones in an object map.</summary>
    Vrm1,
}

/// <summary>
/// The model metadata the adapter exposes, in one shape for VRM 0.x and VRM 1.0. VRM 0.x reads
/// <c>meta.title</c>, <c>meta.author</c>, <c>meta.licenseName</c> and <c>meta.otherLicenseUrl</c>;
/// VRM 1.0 reads <c>meta.name</c>, <c>meta.authors</c> (joined with ", ") and <c>meta.licenseUrl</c>
/// (it has no license-name field, so <see cref="LicenseName"/> is null there).
/// </summary>
public sealed record VrmMetadata(string? Name, string? Author, string? LicenseName, string? LicenseUrl)
{
    /// <summary>Metadata of a file with no meta block.</summary>
    public static VrmMetadata Empty { get; } = new(null, null, null, null);
}

/// <summary>
/// The result of reading a VRM file (0.x or 1.0): the canonical skeleton built from the humanoid
/// bone map and the rest pose, plus the diagnostics raised while reading it.
/// </summary>
public sealed class VrmModel
{
    internal VrmModel(
        SkeletonDefinition? definition,
        IReadOnlyList<Diagnostic> diagnostics,
        VrmVersion? version,
        VrmMetadata metadata,
        float height)
    {
        Definition = definition;
        Skeleton = definition is null ? null : new Skeleton(definition);
        Diagnostics = diagnostics;
        Version = version;
        Metadata = metadata;
        Height = height;
    }

    /// <summary>The canonical skeleton definition, or null when the file could not be read as a VRM.</summary>
    public SkeletonDefinition? Definition { get; }

    /// <summary>The canonical skeleton, or null when the file could not be read as a VRM.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>Named diagnostics raised while reading: missing optional bones, scale, handedness, forward axis.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>The VRM specification the file follows, or null when the file is not a readable VRM.</summary>
    public VrmVersion? Version { get; }

    /// <summary>The canonical metadata read from the file's VRM meta block.</summary>
    public VrmMetadata Metadata { get; }

    /// <summary>The VRM meta name (VRM 0.x <c>title</c>, VRM 1.0 <c>name</c>) when the file carries one.</summary>
    public string? MetaName => Metadata.Name;

    /// <summary>Mesh height in metres: the union of the POSITION accessor bounds of every mesh primitive.</summary>
    public float Height { get; }

    /// <summary>True when a skeleton was built and no diagnostic is an error.</summary>
    public bool IsValid => Skeleton is not null && !HasErrors;

    /// <summary>True when any diagnostic has error severity.</summary>
    public bool HasErrors => Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);
}

/// <summary>
/// Reads a VRM file — VRM 0.x (<c>extensions.VRM</c>) or VRM 1.0 (<c>extensions.VRMC_vrm</c>) —
/// into the canonical skeleton: the GLB container, the humanoid bone map, the node TRS chain and
/// the rest pose.
/// </summary>
/// <remarks>
/// <para>
/// The rest pose of the file is its bind pose (both VRM versions require a T-pose). For each
/// humanoid bone the adapter computes the world rest position and orientation through the node
/// chain — composing through non-humanoid intermediate nodes — and derives the canonical local
/// rest transform from the world rest orientations, <c>t(b) = O(p)^T (P(b) - P(p))</c> and
/// <c>L(b) = O(p)^T O(b)</c>. The parent of a humanoid bone is its nearest humanoid ancestor.
/// Failures are named diagnostics, not exceptions.
/// </para>
/// <para>
/// VRM 0.x differs from VRM 1.0 in three places the adapter handles (VRM 0.x specification,
/// <c>specification/0.0/README.md</c>, "VRM rules" and "humanoid"; VRM 1.0 changes,
/// <c>vrm.dev/en/vrm1/changed</c>):
/// </para>
/// <list type="number">
/// <item>Bone map shape: <c>VRM.humanoid.humanBones</c> is an array of <c>{ bone, node }</c>,
/// not a map from bone name to <c>{ node }</c>.</item>
/// <item>Bone names: the thumb chain is <c>ThumbProximal / ThumbIntermediate / ThumbDistal</c>;
/// VRM 1.0 renamed these <c>ThumbMetacarpal / ThumbProximal / ThumbDistal</c> (UniVRM
/// <c>MigrationVrmHumanoid.cs</c>). <see cref="HumanoidMapping.TryParseVrm0BoneName"/> maps
/// them onto the VRM 1.0 semantics.</item>
/// <item>The model faces -Z in VRM 0.x and +Z in VRM 1.0 (the VRM 1.0 migration is a 180-degree
/// rotation about Y). The rest world transforms are rotated by <c>R = Ry(180)</c> in the
/// skeleton builder, <c>P'(b) = R P(b)</c> and <c>O'(b) = R O(b)</c>, before the canonical local
/// transforms are derived. Because R is a rotation, every non-root local transform
/// <c>t(b) = O'(p)^T (P'(b) - P'(p))</c> and <c>L(b) = O'(p)^T O'(b)</c> is unchanged; only the
/// root (Hips) rest transform carries <c>R</c> (<c>P_hips' = R P_hips</c>,
/// <c>O_hips' = R O_hips</c>), and the forward-axis check sees the +Z-facing frame. No joint
/// position is nudged: the 180-degree yaw is the only change.</item>
/// </list>
/// <para>
/// The VRM 0.x rules "no local rotation for bone" and "no scale for bone" are verified and
/// reported as warnings, not errors; "model is placed at the origin", "Y-UP" and "head bone
/// faces front" are properties of the rest pose the adapter reads as-is. A rest pose that is not
/// a T-pose is normalised: when one of the four limb segments on either side (upper arm, forearm,
/// thigh, shin) rests more than <see cref="RestPoseThresholdDegrees"/> away from the canonical
/// T-pose direction, the rest local rotation of the limb joint is turned so the segment rests in
/// the T-pose (the offsets do not change) and a <see cref="DiagnosticCodes.RestPoseNormalized"/>
/// warning reports the joint and the measured angle (docs/MATH.md section 5.4).
/// </para>
/// </remarks>
public static class VrmAdapter
{
    /// <summary>
    /// Rest-pose normalisation threshold in degrees: a limb segment (upper arm, forearm, thigh or
    /// shin) whose rest direction deviates from the T-pose direction by more than this angle is
    /// re-posed by the skeleton builder and reported with a
    /// <see cref="DiagnosticCodes.RestPoseNormalized"/> warning (docs/MATH.md section 5.4).
    /// </summary>
    public const float RestPoseThresholdDegrees = 10f;

    /// <summary>Reads a VRM 0.x or VRM 1.0 file from disk.</summary>
    public static VrmModel ReadFile(string path)
        => ReadFile(path, mappingOverride: null);

    /// <summary>
    /// Reads a VRM 0.x or VRM 1.0 file from disk and applies an optional manual
    /// <see cref="BoneMappingOverride"/> on top of the file's humanoid bone map.
    /// </summary>
    public static VrmModel ReadFile(string path, BoneMappingOverride? mappingOverride)
    {
        Guard.NotNullOrEmpty(path);
        return Read(File.ReadAllBytes(path), mappingOverride, Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>Reads a VRM 0.x or VRM 1.0 file from memory.</summary>
    public static VrmModel Read(byte[] glbBytes, string? name = null)
        => Read(glbBytes, mappingOverride: null, name);

    /// <summary>
    /// Reads a VRM 0.x or VRM 1.0 file from memory and applies an optional manual
    /// <see cref="BoneMappingOverride"/> on top of the file's humanoid bone map.
    /// </summary>
    public static VrmModel Read(byte[] glbBytes, BoneMappingOverride? mappingOverride, string? name = null)
    {
        Guard.NotNull(glbBytes);
        var diagnostics = new List<Diagnostic>();
        if (!GlbFile.TryRead(glbBytes, out var glb, out var error))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"Not a readable GLB file: {error}."));
            return new VrmModel(null, diagnostics, null, VrmMetadata.Empty, 0f);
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
            return new VrmModel(null, diagnostics, null, VrmMetadata.Empty, 0f);
        }
        catch (JsonException ex)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.InvalidGlb, DiagnosticSeverity.Error, $"The JSON chunk is not valid JSON: {ex.Message}"));
            return new VrmModel(null, diagnostics, null, VrmMetadata.Empty, 0f);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error, "The glTF JSON root is not an object."));
                return new VrmModel(null, diagnostics, null, VrmMetadata.Empty, 0f);
            }

            if (!TryGetHumanBones(root, out var humanBones, out var version))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MissingVrmExtension,
                    DiagnosticSeverity.Error,
                    "The file has neither extensions.VRMC_vrm.humanoid.humanBones (VRM 1.0) nor extensions.VRM.humanoid.humanBones (VRM 0.x)."));
                return new VrmModel(null, diagnostics, null, VrmMetadata.Empty, 0f);
            }

            var graph = GltfNodeGraph.Read(root, diagnostics);
            var height = ReadMeshHeight(root, diagnostics);
            var metadata = ReadMetadata(root, version);
            var definition = VrmHumanoidSkeletonBuilder.Build(
                graph, humanBones, version, name ?? metadata.Name ?? "VRM", height, diagnostics, validateRequiredBones: true, mappingOverride);
            return new VrmModel(definition, diagnostics, version, metadata, height);
        }
    }

    /// <summary>
    /// Locates the humanoid bone map and the VRM version: VRM 1.0's
    /// <c>extensions.VRMC_vrm.humanoid.humanBones</c> object takes precedence, then VRM 0.x's
    /// <c>extensions.VRM.humanoid.humanBones</c> array.
    /// </summary>
    internal static bool TryGetHumanBones(JsonElement root, out JsonElement humanBones, out VrmVersion version)
    {
        humanBones = default;
        version = VrmVersion.Vrm1;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("extensions", out var extensions)
            || extensions.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (extensions.TryGetProperty("VRMC_vrm", out var vrm1) && vrm1.ValueKind == JsonValueKind.Object
            && vrm1.TryGetProperty("humanoid", out var humanoid1) && humanoid1.ValueKind == JsonValueKind.Object
            && humanoid1.TryGetProperty("humanBones", out var bones1)
            && bones1.ValueKind == JsonValueKind.Object)
        {
            humanBones = bones1;
            version = VrmVersion.Vrm1;
            return true;
        }

        if (extensions.TryGetProperty("VRM", out var vrm0) && vrm0.ValueKind == JsonValueKind.Object
            && vrm0.TryGetProperty("humanoid", out var humanoid0) && humanoid0.ValueKind == JsonValueKind.Object
            && humanoid0.TryGetProperty("humanBones", out var bones0)
            && bones0.ValueKind == JsonValueKind.Array)
        {
            humanBones = bones0;
            version = VrmVersion.Vrm0;
            return true;
        }

        return false;
    }

    /// <summary>Reads the canonical metadata from the VRM 1.0 or VRM 0.x meta block.</summary>
    private static VrmMetadata ReadMetadata(JsonElement root, VrmVersion version)
    {
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("extensions", out var extensions)
            || extensions.ValueKind != JsonValueKind.Object)
        {
            return VrmMetadata.Empty;
        }

        if (version == VrmVersion.Vrm1
            && extensions.TryGetProperty("VRMC_vrm", out var vrm1)
            && vrm1.ValueKind == JsonValueKind.Object
            && vrm1.TryGetProperty("meta", out var meta1)
            && meta1.ValueKind == JsonValueKind.Object)
        {
            string? author = null;
            if (meta1.TryGetProperty("authors", out var authors) && authors.ValueKind == JsonValueKind.Array)
            {
                var names = new List<string>();
                foreach (var item in authors.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } value)
                    {
                        names.Add(value);
                    }
                }

                author = names.Count > 0 ? string.Join(", ", names) : null;
            }

            return new VrmMetadata(
                ReadString(meta1, "name"),
                author,
                null,
                ReadString(meta1, "licenseUrl"));
        }

        if (version == VrmVersion.Vrm0
            && extensions.TryGetProperty("VRM", out var vrm0)
            && vrm0.ValueKind == JsonValueKind.Object
            && vrm0.TryGetProperty("meta", out var meta0)
            && meta0.ValueKind == JsonValueKind.Object)
        {
            return new VrmMetadata(
                ReadString(meta0, "title"),
                ReadString(meta0, "author"),
                ReadString(meta0, "licenseName"),
                ReadString(meta0, "otherLicenseUrl"));
        }

        return VrmMetadata.Empty;
    }

    private static string? ReadString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() is { Length: > 0 } text ? text : null)
            : null;

    private static float ReadMeshHeight(JsonElement root, List<Diagnostic> diagnostics)
    {
        if (!root.TryGetProperty("meshes", out var meshes))
        {
            return 0f;
        }

        if (meshes.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                "The glTF 'meshes' property is not an array; the mesh height is 0."));
            return 0f;
        }

        if (!root.TryGetProperty("accessors", out var accessors) || accessors.ValueKind != JsonValueKind.Array)
        {
            if (root.TryGetProperty("accessors", out _))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                    "The glTF 'accessors' property is not an array; the mesh height is 0."));
            }

            return 0f;
        }

        var min = float.PositiveInfinity;
        var max = float.NegativeInfinity;
        var meshIndex = 0;
        foreach (var mesh in meshes.EnumerateArray())
        {
            if (mesh.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                    $"glTF mesh {meshIndex} is not an object; it is ignored."));
                meshIndex++;
                continue;
            }

            if (mesh.TryGetProperty("primitives", out var primitives) && primitives.ValueKind == JsonValueKind.Array)
            {
                var primitiveIndex = 0;
                foreach (var primitive in primitives.EnumerateArray())
                {
                    if (primitive.ValueKind != JsonValueKind.Object)
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                            $"glTF mesh {meshIndex} primitive {primitiveIndex} is not an object; it is ignored."));
                        primitiveIndex++;
                        continue;
                    }

                    if (primitive.TryGetProperty("attributes", out var attributes)
                        && attributes.ValueKind == JsonValueKind.Object
                        && attributes.TryGetProperty("POSITION", out var positionElement))
                    {
                        if (positionElement.ValueKind != JsonValueKind.Number || !positionElement.TryGetInt32(out var accessorIndex))
                        {
                            diagnostics.Add(new Diagnostic(
                                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                $"glTF mesh {meshIndex} primitive {primitiveIndex} has a POSITION accessor index that is not an integer."));
                        }
                        else if (accessorIndex < 0 || accessorIndex >= accessors.GetArrayLength())
                        {
                            diagnostics.Add(new Diagnostic(
                                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                $"glTF mesh {meshIndex} primitive {primitiveIndex} references accessor {accessorIndex}, which does not exist."));
                        }
                        else
                        {
                            var accessor = accessors[accessorIndex];
                            if (accessor.ValueKind != JsonValueKind.Object)
                            {
                                diagnostics.Add(new Diagnostic(
                                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                                    $"glTF accessor {accessorIndex} is not an object."));
                            }
                            else if (TryReadY(accessor, accessorIndex, "min", diagnostics, out var accessorMin)
                                && TryReadY(accessor, accessorIndex, "max", diagnostics, out var accessorMax))
                            {
                                min = MathF.Min(min, accessorMin);
                                max = MathF.Max(max, accessorMax);
                            }
                        }
                    }
                    else if (primitive.TryGetProperty("attributes", out var wrongAttributes)
                        && wrongAttributes.ValueKind != JsonValueKind.Object)
                    {
                        diagnostics.Add(new Diagnostic(
                            DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                            $"glTF mesh {meshIndex} primitive {primitiveIndex} has non-object attributes; it is ignored."));
                    }

                    primitiveIndex++;
                }
            }
            else if (mesh.TryGetProperty("primitives", out var wrongPrimitives)
                && wrongPrimitives.ValueKind != JsonValueKind.Array)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                    $"glTF mesh {meshIndex} has non-array primitives; it is ignored."));
            }

            meshIndex++;
        }

        return float.IsInfinity(min) || float.IsInfinity(max) ? 0f : max - min;
    }

    private static bool TryReadY(
        JsonElement accessor, int accessorIndex, string property, List<Diagnostic> diagnostics, out float y)
    {
        y = 0f;
        if (!accessor.TryGetProperty(property, out var element))
        {
            return false;
        }

        if (element.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                $"glTF accessor {accessorIndex} property '{property}' is not an array; the mesh height ignores it."));
            return false;
        }

        if (element.GetArrayLength() < 2)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                $"glTF accessor {accessorIndex} property '{property}' has fewer than 2 numbers; the mesh height ignores it."));
            return false;
        }

        var item = element[1];
        if (item.ValueKind != JsonValueKind.Number || !item.TryGetSingle(out y) || !float.IsFinite(y))
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.MalformedGltf, DiagnosticSeverity.Error,
                $"glTF accessor {accessorIndex} property '{property}'[1] is not a finite number; the mesh height ignores it."));
            return false;
        }

        return true;
    }
}

/// <summary>
/// Builds the canonical skeleton of a VRM humanoid from a glTF node graph and a humanoid bone
/// map. Shared by <see cref="VrmAdapter"/> (a <c>.vrm</c> file, VRM 1.0 or VRM 0.x) and
/// <see cref="VrmaReader"/> (a <c>.vrma</c> clip, whose nodes are the T-pose hierarchy in the
/// VRM 1.0 frame).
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
        HumanoidJoint.Chest, HumanoidJoint.UpperChest, HumanoidJoint.Neck, HumanoidJoint.Jaw,
        HumanoidJoint.LeftEye, HumanoidJoint.RightEye,
        HumanoidJoint.LeftShoulder, HumanoidJoint.RightShoulder,
        HumanoidJoint.LeftToes, HumanoidJoint.RightToes,
    };

    public static SkeletonDefinition? Build(
        GltfNodeGraph graph,
        JsonElement humanBones,
        VrmVersion version,
        string name,
        float height,
        List<Diagnostic> diagnostics,
        bool validateRequiredBones,
        BoneMappingOverride? mappingOverride = null)
    {
        var isVrm0 = version == VrmVersion.Vrm0;

        // VRM 0.x faces -Z; VRM 1.0 faces +Z. The VRM 1.0 migration is a 180-degree rotation about
        // Y (vrm.dev "VRM-1.0 Changes": "glTF: z- forward => z+ forward", implementation: Y-axis
        // 180-degree rotation; specification/0.0/README.md "VRM rules": "Model faces towards -Z
        // direction"). Rotate the rest world transforms by R = Ry(180): P'(b) = R P(b),
        // O'(b) = R O(b). R is a rotation, so in the canonical derivation
        // t(b) = O'(p)^T (P'(b) - P'(p)) and L(b) = O'(p)^T O'(b) every non-root bone cancels R;
        // only the root (Hips) keeps P'(hips) = R P(hips) and O'(hips) = R O(hips).
        var frameRotation = isVrm0
            ? QuaternionMath.FromAxisAngleDegrees(Vector3.UnitY, 180f)
            : Quaternion.Identity;
        Vector3 WorldPositionOf(int node) => QuaternionMath.Rotate(graph.WorldPosition[node], frameRotation);
        Quaternion WorldRotationOf(int node) => QuaternionMath.Multiply(frameRotation, graph.WorldRotation[node]);

        var boneNodes = new Dictionary<HumanoidJoint, int>();
        var nodeOwners = new Dictionary<int, HumanoidJoint>();
        if (isVrm0)
        {
            // VRM 0.x: extensions.VRM.humanoid.humanBones is an array of { bone, node }.
            foreach (var entry in humanBones.EnumerateArray())
            {
                if (entry.ValueKind != JsonValueKind.Object
                    || !entry.TryGetProperty("bone", out var boneElement)
                    || boneElement.ValueKind != JsonValueKind.String)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        "A VRM 0.x humanBones entry has no bone name and is ignored."));
                    continue;
                }

                var boneName = boneElement.GetString()!;
                if (!HumanoidMapping.TryParseVrm0BoneName(boneName, out var semantic))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.UnknownBoneName,
                        DiagnosticSeverity.Warning,
                        $"Unknown VRM 0.x humanoid bone name '{boneName}' is ignored."));
                    continue;
                }

                if (!entry.TryGetProperty("node", out var nodeElement)
                    || nodeElement.ValueKind != JsonValueKind.Number)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{boneName}' has no node index and is ignored.",
                        semantic));
                    continue;
                }

                if (!nodeElement.TryGetInt32(out var nodeIndex))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{boneName}' has a node index that is not an integer.",
                        semantic));
                    continue;
                }

                if (nodeIndex < 0 || nodeIndex >= graph.Count)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{boneName}' references node {nodeIndex}, which does not exist.",
                        semantic));
                    continue;
                }

                if (nodeOwners.TryGetValue(nodeIndex, out var existingOwner) && existingOwner != semantic)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MalformedGltf,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{boneName}' shares node {nodeIndex} with '{HumanoidMapping.VrmBoneName(existingOwner)}'; each humanoid bone must reference a distinct node.",
                        semantic));
                    continue;
                }

                if (boneNodes.TryGetValue(semantic, out var previousNode))
                {
                    nodeOwners.Remove(previousNode);
                }

                boneNodes[semantic] = nodeIndex;
                nodeOwners[nodeIndex] = semantic;
            }
        }
        else
        {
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

                if (!nodeElement.TryGetInt32(out var nodeIndex))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{property.Name}' has a node index that is not an integer.",
                        semantic));
                    continue;
                }

                if (nodeIndex < 0 || nodeIndex >= graph.Count)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.BoneNotInNodeTree,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{property.Name}' references node {nodeIndex}, which does not exist.",
                        semantic));
                    continue;
                }

                if (nodeOwners.TryGetValue(nodeIndex, out var existingOwner) && existingOwner != semantic)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.MalformedGltf,
                        DiagnosticSeverity.Error,
                        $"VRM humanoid bone '{property.Name}' shares node {nodeIndex} with '{HumanoidMapping.VrmBoneName(existingOwner)}'; each humanoid bone must reference a distinct node.",
                        semantic));
                    continue;
                }

                if (boneNodes.TryGetValue(semantic, out var previousNode))
                {
                    nodeOwners.Remove(previousNode);
                }

                boneNodes[semantic] = nodeIndex;
                nodeOwners[nodeIndex] = semantic;
            }
        }

        HashSet<HumanoidJoint>? markedAbsent = null;
        if (mappingOverride is not null && !mappingOverride.IsEmpty)
        {
            var comparer = mappingOverride.CaseSensitive ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
            var nameToNode = new Dictionary<string, int>(comparer);

            // Prefer existing humanoid bone nodes first if glTF node names collide.
            foreach (var kv in boneNodes)
            {
                var nodeName = graph.Names[kv.Value];
                if (!string.IsNullOrWhiteSpace(nodeName))
                {
                    nameToNode.TryAdd(nodeName.Trim(), kv.Value);
                }
            }

            for (var n = 0; n < graph.Count; n++)
            {
                var nodeName = graph.Names[n];
                if (!string.IsNullOrWhiteSpace(nodeName))
                {
                    nameToNode.TryAdd(nodeName.Trim(), n);
                }
            }

            var baseMapping = new Dictionary<HumanoidJoint, string>(boneNodes.Count);
            foreach (var kv in boneNodes)
            {
                var nodeName = graph.Names[kv.Value];
                baseMapping[kv.Key] = !string.IsNullOrWhiteSpace(nodeName)
                    ? nodeName.Trim()
                    : $"node:{kv.Value}";
            }

            mappingOverride.Apply(baseMapping, nameToNode.Keys, out var applied, out var overrideDiags);
            diagnostics.AddRange(overrideDiags);
            if (overrideDiags.Any(d => d.Severity == DiagnosticSeverity.Error))
            {
                return null;
            }

            markedAbsent = new HashSet<HumanoidJoint>();
            for (var i = 0; i < applied.Count; i++)
            {
                var app = applied[i];
                if (app.Action == BoneMappingOverrideAction.MarkAbsent)
                {
                    markedAbsent.Add(app.Joint);
                    if (boneNodes.TryGetValue(app.Joint, out var prevNode))
                    {
                        boneNodes.Remove(app.Joint);
                        nodeOwners.Remove(prevNode);
                    }
                }
                else if (app.BoneName is not null && nameToNode.TryGetValue(app.BoneName, out var targetNode))
                {
                    if (boneNodes.TryGetValue(app.Joint, out var prevNode))
                    {
                        nodeOwners.Remove(prevNode);
                    }

                    if (nodeOwners.TryGetValue(targetNode, out var priorOwner) && priorOwner != app.Joint)
                    {
                        boneNodes.Remove(priorOwner);
                    }

                    boneNodes[app.Joint] = targetNode;
                    nodeOwners[targetNode] = app.Joint;
                }
            }
        }

        if (validateRequiredBones)
        {
            foreach (var required in RequiredBones)
            {
                if (markedAbsent is not null && markedAbsent.Contains(required))
                {
                    continue;
                }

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
            if (isVrm0)
            {
                // VRM 0.x specification/0.0/README.md, "VRM rules": "No local rotation for bone"
                // and "No scale for bone".
                var localRotation = graph.LocalRotation[node];
                if (QuaternionMath.AngleBetweenDegrees(localRotation, Quaternion.Identity) > 1e-3)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.Vrm0LocalRotation,
                        DiagnosticSeverity.Warning,
                        $"VRM 0.x rule: humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a non-identity local rotation; the VRM 0.x specification requires no local rotation for bones.",
                        semantic));
                }

                var localScale = graph.LocalScale[node];
                if (MathF.Abs(localScale.X - 1f) > 1e-3f || MathF.Abs(localScale.Y - 1f) > 1e-3f || MathF.Abs(localScale.Z - 1f) > 1e-3f)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.Vrm0LocalScale,
                        DiagnosticSeverity.Warning,
                        $"VRM 0.x rule: humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a non-unit scale ({localScale.X}, {localScale.Y}, {localScale.Z}); the VRM 0.x specification requires no scale for bones.",
                        semantic));
                }
            }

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
                        $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(semantic)}' has a non-uniform scale ({scale.X}, {scale.Y}, {scale.Z}); VRM requires uniform positive scale.",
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

        }

        // Handedness: with +Y up and the model facing +Z, every left-side limb joint sits at
        // greater X than its right-side counterpart in the model frame (the VRM 0.x 180-degree
        // yaw is applied through frameRotation). A swapped or mirrored rig fails here. The
        // determinant of a rotation built from a normalised quaternion is always +1, so the
        // placement check is the one that can actually fire.
        CheckHandedness(boneNodes, frameRotation, graph, diagnostics);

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

        // Only bones reachable from the hips form the skeleton; a bone below a disconnected
        // non-hips root has already been reported and is ignored consistently with its descendants.
        var reachable = new HashSet<HumanoidJoint> { HumanoidJoint.Hips };
        var expanded = true;
        while (expanded)
        {
            expanded = false;
            foreach (var (semantic, parent) in parentSemantic)
            {
                if (!reachable.Contains(semantic) && reachable.Contains(parent))
                {
                    reachable.Add(semantic);
                    expanded = true;
                }
            }
        }

        var ordered = new List<HumanoidJoint> { HumanoidJoint.Hips };
        var rest = new List<HumanoidJoint>();
        foreach (var semantic in boneNodes.Keys)
        {
            if (semantic == HumanoidJoint.Hips)
            {
                continue;
            }

            if (parentSemantic.TryGetValue(semantic, out var parent)
                && reachable.Contains(semantic)
                && reachable.Contains(parent))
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
            var worldRotation = WorldRotationOf(node);
            var worldPosition = WorldPositionOf(node);
            if (semantic == HumanoidJoint.Hips)
            {
                joints[i] = new JointDefinition(semantic, -1, worldPosition, worldRotation);
            }
            else
            {
                var parent = parentSemantic[semantic];
                var parentIndex = indexOf[parent];
                var parentNode = boneNodes[parent];
                var parentRotation = WorldRotationOf(parentNode);
                var parentPosition = WorldPositionOf(parentNode);
                var localPosition = QuaternionMath.Rotate(worldPosition - parentPosition, QuaternionMath.Conjugate(parentRotation));
                var localRotation = QuaternionMath.Multiply(QuaternionMath.Conjugate(parentRotation), worldRotation);
                joints[i] = new JointDefinition(semantic, parentIndex, localPosition, localRotation);
            }
        }

        // Forward-axis check: the toe joint must sit forward (+Z) of the ankle on both feet; a
        // rig without toes falls back to the left/right foot placement as the facing indicator.
        CheckForwardAxis(boneNodes, frameRotation, graph, HumanoidJoint.LeftFoot, HumanoidJoint.LeftToes, HumanoidJoint.RightFoot, diagnostics);
        CheckForwardAxis(boneNodes, frameRotation, graph, HumanoidJoint.RightFoot, HumanoidJoint.RightToes, HumanoidJoint.LeftFoot, diagnostics);

        // A rest pose that is not a T-pose is re-posed before the definition is handed out:
        // only the rest local rotations of the offending limb joints change, the offsets stay.
        RestPoseNormalizer.Normalize(joints, diagnostics);

        return new SkeletonDefinition(name, joints, 0, height);
    }

    private static readonly HumanoidJoint[] DistalFingerBones =
    {
        HumanoidJoint.LeftThumbDistal, HumanoidJoint.LeftMiddleDistal,
        HumanoidJoint.RightThumbDistal, HumanoidJoint.RightMiddleDistal,
    };

    private static readonly (HumanoidJoint Left, HumanoidJoint Right)[] HandednessPairs =
    {
        (HumanoidJoint.LeftUpperArm, HumanoidJoint.RightUpperArm),
        (HumanoidJoint.LeftLowerArm, HumanoidJoint.RightLowerArm),
        (HumanoidJoint.LeftHand, HumanoidJoint.RightHand),
        (HumanoidJoint.LeftUpperLeg, HumanoidJoint.RightUpperLeg),
        (HumanoidJoint.LeftLowerLeg, HumanoidJoint.RightLowerLeg),
        (HumanoidJoint.LeftFoot, HumanoidJoint.RightFoot),
    };

    private static void CheckHandedness(
        Dictionary<HumanoidJoint, int> boneNodes,
        Quaternion frameRotation,
        GltfNodeGraph graph,
        List<Diagnostic> diagnostics)
    {
        foreach (var (left, right) in HandednessPairs)
        {
            if (!boneNodes.TryGetValue(left, out var leftNode) || !boneNodes.TryGetValue(right, out var rightNode))
            {
                continue;
            }

            var leftPosition = QuaternionMath.Rotate(graph.WorldPosition[leftNode], frameRotation);
            var rightPosition = QuaternionMath.Rotate(graph.WorldPosition[rightNode], frameRotation);
            if (leftPosition.X <= rightPosition.X)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.Handedness,
                    DiagnosticSeverity.Error,
                    $"VRM humanoid bone '{HumanoidMapping.VrmBoneName(left)}' is not to the left (+X) of '{HumanoidMapping.VrmBoneName(right)}' in the rest pose; the rig may be mirrored or face the wrong way.",
                    left));
            }
        }
    }

    private static void CheckForwardAxis(
        Dictionary<HumanoidJoint, int> boneNodes,
        Quaternion frameRotation,
        GltfNodeGraph graph,
        HumanoidJoint foot,
        HumanoidJoint toes,
        HumanoidJoint oppositeFoot,
        List<Diagnostic> diagnostics)
    {
        if (!boneNodes.TryGetValue(foot, out var footNode))
        {
            return;
        }

        var footPosition = QuaternionMath.Rotate(graph.WorldPosition[footNode], frameRotation);
        if (boneNodes.TryGetValue(toes, out var toesNode))
        {
            var toesPosition = QuaternionMath.Rotate(graph.WorldPosition[toesNode], frameRotation);
            if (toesPosition.Z <= footPosition.Z)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.ForwardAxis,
                    DiagnosticSeverity.Error,
                    $"{HumanoidMapping.VrmBoneName(toes)} is not forward (+Z) of {HumanoidMapping.VrmBoneName(foot)} in the rest pose; the rig does not face +Z.",
                    toes));
            }

            return;
        }

        // Without a toes joint, the left/right foot placement decides the facing: with +Y up
        // and the model facing +Z the left foot sits at greater X than the right foot.
        if (!boneNodes.TryGetValue(oppositeFoot, out var oppositeNode))
        {
            return;
        }

        var oppositePosition = QuaternionMath.Rotate(graph.WorldPosition[oppositeNode], frameRotation);
        var isLeft = foot == HumanoidJoint.LeftFoot;
        var correctSide = isLeft ? footPosition.X > oppositePosition.X : footPosition.X < oppositePosition.X;
        if (!correctSide)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.ForwardAxis,
                DiagnosticSeverity.Error,
                $"{HumanoidMapping.VrmBoneName(foot)} is not on the correct side (+X for the left foot, -X for the right) of {HumanoidMapping.VrmBoneName(oppositeFoot)} in the rest pose; the rig does not face +Z.",
                foot));
        }
    }
}
