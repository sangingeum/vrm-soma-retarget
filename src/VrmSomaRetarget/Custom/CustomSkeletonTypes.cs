using System.Numerics;
using System.Text;
using System.Text.Json;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Custom;

/// <summary>
/// Coordinate-system convention of an arbitrary source skeleton passed to
/// <see cref="CustomSkeletonAdapter"/>.
/// </summary>
public enum CustomCoordinateSpace
{
    /// <summary>Right-handed, +Y up, +Z forward (canonical glTF 2.0 / VRM 1.0 / SOMA space).</summary>
    RightHandedYUpZForward = 0,

    /// <summary>Right-handed, +Y up, -Z forward; rotated 180 degrees about +Y at root nodes.</summary>
    RightHandedYUpNegZForward = 1,

    /// <summary>Left-handed, +Y up, +Z forward (Unity space); converted by X-mirror conjugation.</summary>
    LeftHandedYUpZForward = 2,
}

/// <summary>
/// How hips translation on a <see cref="CustomSkeletonPose"/> is interpreted.
/// </summary>
public enum CustomRootMotionMode
{
    /// <summary>Full hips position in the parent bone's frame (or character root frame when hips is root).</summary>
    HipsAbsolute = 0,

    /// <summary>Translation offset added to the hips rest position.</summary>
    HipsDeltaFromRest = 1,

    /// <summary>Locks horizontal X/Z to rest hips while preserving vertical Y motion.</summary>
    InPlace = 2,
}

/// <summary>
/// Rest-pose definition of one bone in a user-supplied custom skeleton hierarchy.
/// </summary>
public sealed class CustomBoneDefinition
{
    /// <summary>Exact bone name in the source skeleton (unique within the skeleton).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Parent bone name, or <c>null</c> / empty for a root node.</summary>
    public string? ParentName { get; init; }

    /// <summary>Rest local position relative to <see cref="ParentName"/>, in the source skeleton's units.</summary>
    public Vector3 LocalRestPosition { get; init; }

    /// <summary>Rest local rotation relative to <see cref="ParentName"/> (unit quaternion).</summary>
    public Quaternion LocalRestRotation { get; init; } = Quaternion.Identity;
}

/// <summary>
/// Rest hierarchy of an arbitrary source skeleton (bone names, parents, and local rest transforms).
/// </summary>
public sealed class CustomSkeletonInput
{
    /// <summary>Human-readable skeleton name.</summary>
    public string Name { get; init; } = "CustomSkeleton";

    /// <summary>All bones in the source skeleton (humanoid and auxiliary/intermediate nodes).</summary>
    public IReadOnlyList<CustomBoneDefinition> Bones { get; init; } = Array.Empty<CustomBoneDefinition>();

    /// <summary>Serializes this skeleton input to deterministic, human-readable JSON.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            WriteJson(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Deserializes a <see cref="CustomSkeletonInput"/> from JSON. Returns <c>null</c> and records
    /// <see cref="DiagnosticCodes.CustomMalformedJson"/> on malformed input without throwing.
    /// </summary>
    public static CustomSkeletonInput? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)
    {
        var diags = new List<Diagnostic>();
        diagnostics = diags;
        if (string.IsNullOrWhiteSpace(json))
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                "Custom skeleton JSON input is null or empty."));
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            return ReadFromJsonElement(doc.RootElement, diags);
        }
        catch (JsonException ex)
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                $"Custom skeleton JSON could not be parsed: {ex.Message}"));
            return null;
        }
    }

    internal void WriteJson(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();
        writer.WriteString("name", string.IsNullOrWhiteSpace(Name) ? "CustomSkeleton" : Name);
        writer.WritePropertyName("bones");
        writer.WriteStartArray();
        for (var i = 0; i < Bones.Count; i++)
        {
            var b = Bones[i];
            writer.WriteStartObject();
            writer.WriteString("name", b.Name);
            if (!string.IsNullOrEmpty(b.ParentName))
            {
                writer.WriteString("parent", b.ParentName);
            }
            else
            {
                writer.WriteNull("parent");
            }

            writer.WritePropertyName("localRestPosition");
            CustomJsonHelpers.WriteVector3(writer, b.LocalRestPosition);
            writer.WritePropertyName("localRestRotation");
            CustomJsonHelpers.WriteQuaternion(writer, b.LocalRestRotation);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    internal static CustomSkeletonInput? ReadFromJsonElement(JsonElement root, List<Diagnostic> diagnostics)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                "Custom skeleton JSON root must be an object."));
            return null;
        }

        var name = root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
            ? nameEl.GetString() ?? "CustomSkeleton"
            : "CustomSkeleton";

        if (!root.TryGetProperty("bones", out var bonesEl) || bonesEl.ValueKind != JsonValueKind.Array)
        {
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                "Custom skeleton JSON must contain a 'bones' array."));
            return null;
        }

        var bones = new List<CustomBoneDefinition>();
        var index = 0;
        foreach (var boneEl in bonesEl.EnumerateArray())
        {
            if (boneEl.ValueKind != JsonValueKind.Object)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone entry at index {index} must be a JSON object."));
                return null;
            }

            if (!boneEl.TryGetProperty("name", out var bNameEl) || bNameEl.ValueKind != JsonValueKind.String)
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone entry at index {index} is missing a string 'name'."));
                return null;
            }

            string? parent = null;
            if (boneEl.TryGetProperty("parent", out var parentEl) && parentEl.ValueKind != JsonValueKind.Null)
            {
                if (parentEl.ValueKind != JsonValueKind.String)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        $"Skeleton bone '{bNameEl.GetString()}' has a non-string 'parent'."));
                    return null;
                }

                parent = parentEl.GetString();
            }

            var pos = Vector3.Zero;
            if (boneEl.TryGetProperty("localRestPosition", out var posEl) &&
                !CustomJsonHelpers.TryReadVector3(posEl, out pos))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone '{bNameEl.GetString()}' has an invalid 'localRestPosition' (expected 3 numbers)."));
                return null;
            }

            var rot = Quaternion.Identity;
            if (boneEl.TryGetProperty("localRestRotation", out var rotEl) &&
                !CustomJsonHelpers.TryReadQuaternion(rotEl, out rot))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    $"Skeleton bone '{bNameEl.GetString()}' has an invalid 'localRestRotation' (expected 4 numbers [x,y,z,w])."));
                return null;
            }

            bones.Add(new CustomBoneDefinition
            {
                Name = bNameEl.GetString() ?? string.Empty,
                ParentName = parent,
                LocalRestPosition = pos,
                LocalRestRotation = rot,
            });
            index++;
        }

        return new CustomSkeletonInput
        {
            Name = name,
            Bones = bones,
        };
    }
}

/// <summary>
/// A single pose frame expressed in the source skeleton's own bone names and coordinate space.
/// </summary>
public sealed class CustomSkeletonPose
{
    /// <summary>Local rotations keyed by source bone name. Omitted bones remain at their rest rotation.</summary>
    public IReadOnlyDictionary<string, Quaternion> LocalRotations { get; init; } =
        new Dictionary<string, Quaternion>();

    /// <summary>Optional hips translation in source units and coordinate space.</summary>
    public Vector3? HipsTranslation { get; init; }

    /// <summary>Root-motion interpretation for <see cref="HipsTranslation"/>. Default: <see cref="CustomRootMotionMode.HipsAbsolute"/>.</summary>
    public CustomRootMotionMode RootMotionMode { get; init; } = CustomRootMotionMode.HipsAbsolute;
}

/// <summary>
/// An animation clip on an arbitrary custom skeleton (skeleton rest hierarchy + sampled frames).
/// </summary>
public sealed class CustomSkeletonClip
{
    /// <summary>Clip name.</summary>
    public string Name { get; init; } = "CustomClip";

    /// <summary>Sample rate in frames per second.</summary>
    public float Fps { get; init; } = 30f;

    /// <summary>Source skeleton rest hierarchy.</summary>
    public CustomSkeletonInput Skeleton { get; init; } = new();

    /// <summary>Sequence of poses in source bone coordinates.</summary>
    public IReadOnlyList<CustomSkeletonPose> Frames { get; init; } = Array.Empty<CustomSkeletonPose>();

    /// <summary>Serializes this clip (skeleton + frames) to deterministic JSON.</summary>
    public string ToJson()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("name", string.IsNullOrWhiteSpace(Name) ? "CustomClip" : Name);
            writer.WriteNumber("fps", Fps);
            writer.WritePropertyName("skeleton");
            Skeleton.WriteJson(writer);
            writer.WritePropertyName("frames");
            writer.WriteStartArray();
            for (var i = 0; i < Frames.Count; i++)
            {
                var frame = Frames[i];
                writer.WriteStartObject();
                writer.WriteString("rootMotionMode", frame.RootMotionMode.ToString());
                if (frame.HipsTranslation is { } hipsT)
                {
                    writer.WritePropertyName("hipsTranslation");
                    CustomJsonHelpers.WriteVector3(writer, hipsT);
                }

                writer.WritePropertyName("localRotations");
                writer.WriteStartObject();
                foreach (var kv in frame.LocalRotations.OrderBy(k => k.Key, StringComparer.Ordinal))
                {
                    writer.WritePropertyName(kv.Key);
                    CustomJsonHelpers.WriteQuaternion(writer, kv.Value);
                }

                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Deserializes a <see cref="CustomSkeletonClip"/> from JSON. Returns <c>null</c> with
    /// <see cref="DiagnosticCodes.CustomMalformedJson"/> diagnostics on malformed input.
    /// </summary>
    public static CustomSkeletonClip? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)
    {
        var diags = new List<Diagnostic>();
        diagnostics = diags;
        if (string.IsNullOrWhiteSpace(json))
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                "Custom skeleton clip JSON is null or empty."));
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    "Custom skeleton clip JSON root must be an object."));
                return null;
            }

            var name = root.TryGetProperty("name", out var nameEl) && nameEl.ValueKind == JsonValueKind.String
                ? nameEl.GetString() ?? "CustomClip"
                : "CustomClip";

            var fps = 30f;
            if (root.TryGetProperty("fps", out var fpsEl))
            {
                if (fpsEl.ValueKind != JsonValueKind.Number || !fpsEl.TryGetSingle(out fps) || !float.IsFinite(fps) || fps <= 0f)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton clip 'fps' must be a finite positive number."));
                    return null;
                }
            }

            if (!root.TryGetProperty("skeleton", out var skelEl))
            {
                diags.Add(new Diagnostic(
                    DiagnosticCodes.CustomMalformedJson,
                    DiagnosticSeverity.Error,
                    "Custom skeleton clip JSON must contain a 'skeleton' object."));
                return null;
            }

            var skeleton = CustomSkeletonInput.ReadFromJsonElement(skelEl, diags);
            if (skeleton is null)
            {
                return null;
            }

            var frames = new List<CustomSkeletonPose>();
            if (root.TryGetProperty("frames", out var framesEl))
            {
                if (framesEl.ValueKind != JsonValueKind.Array)
                {
                    diags.Add(new Diagnostic(
                        DiagnosticCodes.CustomMalformedJson,
                        DiagnosticSeverity.Error,
                        "Custom skeleton clip 'frames' must be a JSON array."));
                    return null;
                }

                var frameIdx = 0;
                foreach (var frameEl in framesEl.EnumerateArray())
                {
                    if (frameEl.ValueKind != JsonValueKind.Object)
                    {
                        diags.Add(new Diagnostic(
                            DiagnosticCodes.CustomMalformedJson,
                            DiagnosticSeverity.Error,
                            $"Clip frame at index {frameIdx} must be a JSON object."));
                        return null;
                    }

                    var mode = CustomRootMotionMode.HipsAbsolute;
                    if (frameEl.TryGetProperty("rootMotionMode", out var modeEl) && modeEl.ValueKind == JsonValueKind.String)
                    {
                        if (!Enum.TryParse<CustomRootMotionMode>(modeEl.GetString(), ignoreCase: true, out mode))
                        {
                            diags.Add(new Diagnostic(
                                DiagnosticCodes.CustomMalformedJson,
                                DiagnosticSeverity.Error,
                                $"Clip frame {frameIdx} has unknown rootMotionMode '{modeEl.GetString()}'."));
                            return null;
                        }
                    }

                    Vector3? hipsT = null;
                    if (frameEl.TryGetProperty("hipsTranslation", out var hipsEl) && hipsEl.ValueKind != JsonValueKind.Null)
                    {
                        if (!CustomJsonHelpers.TryReadVector3(hipsEl, out var parsedT))
                        {
                            diags.Add(new Diagnostic(
                                DiagnosticCodes.CustomMalformedJson,
                                DiagnosticSeverity.Error,
                                $"Clip frame {frameIdx} has invalid 'hipsTranslation'."));
                            return null;
                        }

                        hipsT = parsedT;
                    }

                    var rots = new Dictionary<string, Quaternion>(StringComparer.Ordinal);
                    if (frameEl.TryGetProperty("localRotations", out var rotsEl) && rotsEl.ValueKind != JsonValueKind.Null)
                    {
                        if (rotsEl.ValueKind != JsonValueKind.Object)
                        {
                            diags.Add(new Diagnostic(
                                DiagnosticCodes.CustomMalformedJson,
                                DiagnosticSeverity.Error,
                                $"Clip frame {frameIdx} 'localRotations' must be a JSON object."));
                            return null;
                        }

                        foreach (var prop in rotsEl.EnumerateObject())
                        {
                            if (!CustomJsonHelpers.TryReadQuaternion(prop.Value, out var q))
                            {
                                diags.Add(new Diagnostic(
                                    DiagnosticCodes.CustomMalformedJson,
                                    DiagnosticSeverity.Error,
                                    $"Clip frame {frameIdx} has invalid rotation on bone '{prop.Name}'."));
                                return null;
                            }

                            rots[prop.Name] = q;
                        }
                    }

                    frames.Add(new CustomSkeletonPose
                    {
                        RootMotionMode = mode,
                        HipsTranslation = hipsT,
                        LocalRotations = rots,
                    });
                    frameIdx++;
                }
            }

            return new CustomSkeletonClip
            {
                Name = name,
                Fps = fps,
                Skeleton = skeleton,
                Frames = frames,
            };
        }
        catch (JsonException ex)
        {
            diags.Add(new Diagnostic(
                DiagnosticCodes.CustomMalformedJson,
                DiagnosticSeverity.Error,
                $"Custom skeleton clip JSON could not be parsed: {ex.Message}"));
            return null;
        }
    }
}

/// <summary>
/// Structured outcome of validating a <see cref="CustomSkeletonMapping"/> on its own or against a
/// <see cref="CustomSkeletonInput"/>.
/// </summary>
public sealed class CustomSkeletonValidationResult
{
    internal CustomSkeletonValidationResult(
        bool isValid,
        IReadOnlyList<Diagnostic> diagnostics,
        IReadOnlyDictionary<HumanoidJoint, string> mappedBones,
        IReadOnlyList<HumanoidJoint> missingRequiredJoints,
        IReadOnlyList<HumanoidJoint> explicitlyAbsentJoints,
        IReadOnlyList<string> missingSourceBones,
        IReadOnlyList<HumanoidJoint> duplicateJointTargets,
        IReadOnlyList<string> unmappedSourceBones)
    {
        IsValid = isValid;
        Diagnostics = diagnostics;
        MappedBones = mappedBones;
        MissingRequiredJoints = missingRequiredJoints;
        ExplicitlyAbsentJoints = explicitlyAbsentJoints;
        MissingSourceBones = missingSourceBones;
        DuplicateJointTargets = duplicateJointTargets;
        UnmappedSourceBones = unmappedSourceBones;
    }

    /// <summary>True when zero <see cref="DiagnosticSeverity.Error"/> diagnostics were produced.</summary>
    public bool IsValid { get; }

    /// <summary>All diagnostics produced during validation.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    /// <summary>Canonical joints successfully bound to source bone names.</summary>
    public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }

    /// <summary>Required humanoid joints that were neither mapped nor explicitly declared absent.</summary>
    public IReadOnlyList<HumanoidJoint> MissingRequiredJoints { get; }

    /// <summary>Canonical joints explicitly declared absent on this custom rig.</summary>
    public IReadOnlyList<HumanoidJoint> ExplicitlyAbsentJoints { get; }

    /// <summary>Source bone names listed in the mapping that were not present in the input skeleton.</summary>
    public IReadOnlyList<string> MissingSourceBones { get; }

    /// <summary>Canonical joints targeted by more than one bone (or both mapped and marked absent).</summary>
    public IReadOnlyList<HumanoidJoint> DuplicateJointTargets { get; }

    /// <summary>Source skeleton bones not listed in the mapping (retained as structural intermediates).</summary>
    public IReadOnlyList<string> UnmappedSourceBones { get; }
}

/// <summary>
/// A validated custom skeleton bound to a <see cref="CustomSkeletonMapping"/> and its canonical
/// <see cref="Canonical.Skeleton"/> ready for pose decoding and <see cref="Retarget.RetargetCore.Transfer"/>.
/// </summary>
public sealed class CustomSkeletonRig
{
    internal CustomSkeletonRig(
        string name,
        Skeleton? skeleton,
        CustomSkeletonMapping mapping,
        CustomSkeletonValidationResult validation,
        IReadOnlyDictionary<HumanoidJoint, string> mappedBones,
        IReadOnlyList<string> unmappedBones,
        IReadOnlyList<HumanoidJoint> explicitlyAbsentJoints,
        IReadOnlyList<Diagnostic> diagnostics,
        CustomRigHierarchy? hierarchy)
    {
        Name = name;
        Skeleton = skeleton;
        Mapping = mapping;
        Validation = validation;
        MappedBones = mappedBones;
        UnmappedBones = unmappedBones;
        ExplicitlyAbsentJoints = explicitlyAbsentJoints;
        Diagnostics = diagnostics;
        Hierarchy = hierarchy;
    }

    /// <summary>Rig name.</summary>
    public string Name { get; }

    /// <summary>True when validation and hierarchy construction succeeded and <see cref="Skeleton"/> is non-null.</summary>
    public bool IsValid => Skeleton is not null;

    /// <summary>Canonical right-handed glTF humanoid skeleton, or <c>null</c> when invalid.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>The mapping used to build this rig.</summary>
    public CustomSkeletonMapping Mapping { get; }

    /// <summary>Validation report for the mapping against the source skeleton.</summary>
    public CustomSkeletonValidationResult Validation { get; }

    /// <summary>Canonical joints mapped to source bone names.</summary>
    public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }

    /// <summary>Source skeleton bones not mapped to canonical joints (composed as structural intermediates).</summary>
    public IReadOnlyList<string> UnmappedBones { get; }

    /// <summary>Canonical joints explicitly declared absent on this rig.</summary>
    public IReadOnlyList<HumanoidJoint> ExplicitlyAbsentJoints { get; }

    /// <summary>All diagnostics produced during validation and canonical skeleton construction.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    internal CustomRigHierarchy? Hierarchy { get; }
}

internal sealed class CustomRigHierarchy
{
    public CustomRigHierarchy(
        string[] names,
        int[] parentIndices,
        Vector3[] canonicalLocalRestPositions,
        Quaternion[] canonicalLocalRestRotations,
        int hipsNodeIndex,
        int[] canonicalJointToNodeIndex,
        Vector3 rawHipsRestWorldPosition)
    {
        Names = names;
        ParentIndices = parentIndices;
        CanonicalLocalRestPositions = canonicalLocalRestPositions;
        CanonicalLocalRestRotations = canonicalLocalRestRotations;
        HipsNodeIndex = hipsNodeIndex;
        CanonicalJointToNodeIndex = canonicalJointToNodeIndex;
        RawHipsRestWorldPosition = rawHipsRestWorldPosition;
    }

    public string[] Names { get; }
    public int[] ParentIndices { get; }
    public Vector3[] CanonicalLocalRestPositions { get; }
    public Quaternion[] CanonicalLocalRestRotations { get; }
    public int HipsNodeIndex { get; }
    public int[] CanonicalJointToNodeIndex { get; }
    public Vector3 RawHipsRestWorldPosition { get; }
}

internal static class CustomJsonHelpers
{
    public static void WriteVector3(Utf8JsonWriter writer, Vector3 v)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(v.X);
        writer.WriteNumberValue(v.Y);
        writer.WriteNumberValue(v.Z);
        writer.WriteEndArray();
    }

    public static void WriteQuaternion(Utf8JsonWriter writer, Quaternion q)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(q.X);
        writer.WriteNumberValue(q.Y);
        writer.WriteNumberValue(q.Z);
        writer.WriteNumberValue(q.W);
        writer.WriteEndArray();
    }

    public static bool TryReadVector3(JsonElement element, out Vector3 value)
    {
        value = Vector3.Zero;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 3)
        {
            return false;
        }

        if (!element[0].TryGetSingle(out var x) ||
            !element[1].TryGetSingle(out var y) ||
            !element[2].TryGetSingle(out var z))
        {
            return false;
        }

        value = new Vector3(x, y, z);
        return true;
    }

    public static bool TryReadQuaternion(JsonElement element, out Quaternion value)
    {
        value = Quaternion.Identity;
        if (element.ValueKind != JsonValueKind.Array || element.GetArrayLength() != 4)
        {
            return false;
        }

        if (!element[0].TryGetSingle(out var x) ||
            !element[1].TryGetSingle(out var y) ||
            !element[2].TryGetSingle(out var z) ||
            !element[3].TryGetSingle(out var w))
        {
            return false;
        }

        value = new Quaternion(x, y, z, w);
        return true;
    }
}
