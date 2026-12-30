using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Mixamo;

/// <summary>
/// Coordinate-system convention of an incoming Mixamo skeleton or clip before conversion into
/// canonical right-handed glTF space (<c>+Y</c> up, <c>+Z</c> forward, metres).
/// </summary>
public enum MixamoCoordinateSpace
{
    /// <summary>Standard Mixamo FBX / glTF convention: right-handed, <c>+Y</c> up, <c>+Z</c> forward.</summary>
    RightHandedYUpZForward = 0,

    /// <summary>Right-handed, <c>+Y</c> up, <c>-Z</c> forward (converted to <c>+Z</c> forward via <c>Ry(180°)</c>).</summary>
    RightHandedYUpNegZForward = 1,

    /// <summary>Left-handed Unity convention: <c>+Y</c> up, <c>+Z</c> forward (converted via X-mirror conjugation <c>diag(-1, 1, 1)</c>).</summary>
    LeftHandedYUpZForward = 2,
}

/// <summary>
/// How a <see cref="MixamoPose"/> supplies root (<c>Hips</c>) translation.
/// </summary>
public enum MixamoRootMotionMode
{
    /// <summary><see cref="MixamoPose.HipsTranslation"/> is the full hips position in source units (default).</summary>
    HipsAbsolute = 0,

    /// <summary><see cref="MixamoPose.HipsTranslation"/> is an offset added to the hips rest position in source units.</summary>
    HipsDeltaFromRest = 1,

    /// <summary>Locks horizontal X/Z translation to rest hips while preserving vertical Y motion (in-place Mixamo clips).</summary>
    InPlace = 2,
}

/// <summary>
/// One bone in a Mixamo hierarchy input: name, optional parent name, and rest local transform in
/// the source's coordinate space and length units.
/// </summary>
public sealed class MixamoBoneDefinition
{
    /// <summary>Bone name in the Mixamo hierarchy (e.g. <c>"mixamorig:Hips"</c>).</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Parent bone name, or <c>null</c> / empty for a root node.</summary>
    public string? ParentName { get; init; }

    /// <summary>Rest translation local to the parent bone, in source units.</summary>
    public Vector3 LocalRestPosition { get; init; }

    /// <summary>Rest rotation local to the parent bone, in the source coordinate space.</summary>
    public Quaternion LocalRestRotation { get; init; } = Quaternion.Identity;
}

/// <summary>
/// Engine-independent description of a Mixamo humanoid skeleton hierarchy, its unit scale,
/// coordinate space, and rest-pose normalization settings.
/// </summary>
public sealed class MixamoSkeletonInput
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Optional rig name (used in the resulting canonical <see cref="SkeletonDefinition.Name"/>).</summary>
    public string Name { get; init; } = "Mixamo";

    /// <summary>All bones in the hierarchy (need not be pre-sorted; <see cref="MixamoAdapter.BuildRig(MixamoSkeletonInput)"/> validates and orders topologically).</summary>
    public IReadOnlyList<MixamoBoneDefinition> Bones { get; init; } = Array.Empty<MixamoBoneDefinition>();

    /// <summary>
    /// Multiplier converting source length units to metres (<c>1.0</c> for metres,
    /// <see cref="MixamoAdapter.CentimetresToMetres"/> = <c>0.01</c> for Mixamo FBX centimetres).
    /// Defaults to <c>1.0</c>.
    /// </summary>
    public float UnitScale { get; init; } = 1f;

    /// <summary>Coordinate convention of the input transforms. Defaults to <see cref="MixamoCoordinateSpace.RightHandedYUpZForward"/>.</summary>
    public MixamoCoordinateSpace CoordinateSpace { get; init; } = MixamoCoordinateSpace.RightHandedYUpZForward;

    /// <summary>
    /// When <c>true</c> (default), limb segments resting more than <see cref="RestPoseThresholdDegrees"/>
    /// away from canonical T-pose are re-posed into canonical T-pose with a
    /// <see cref="DiagnosticCodes.MixamoRestPoseNormalized"/> warning (matching <c>VrmAdapter</c>).
    /// </summary>
    public bool NormalizeRestPose { get; init; } = true;

    /// <summary>Threshold in degrees above which a limb segment is normalized to T-pose. Defaults to <c>10.0°</c>.</summary>
    public float RestPoseThresholdDegrees { get; init; } = MixamoAdapter.DefaultRestPoseThresholdDegrees;

    /// <summary>Serializes this skeleton input to indented JSON.</summary>
    public string ToJson()
    {
        var dto = ToDto();
        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    /// <summary>Deserializes a <see cref="MixamoSkeletonInput"/> from JSON written by <see cref="ToJson"/>.</summary>
    public static MixamoSkeletonInput FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Mixamo skeleton JSON cannot be null or empty.", nameof(json));
        }

        var dto = JsonSerializer.Deserialize<MixamoSkeletonDto>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Mixamo skeleton JSON is empty.");
        return FromDto(dto);
    }

    internal MixamoSkeletonDto ToDto()
    {
        var bones = new List<MixamoBoneDto>(Bones.Count);
        for (var i = 0; i < Bones.Count; i++)
        {
            var b = Bones[i];
            bones.Add(new MixamoBoneDto
            {
                Name = b.Name,
                Parent = string.IsNullOrEmpty(b.ParentName) ? null : b.ParentName,
                LocalRestPosition = new[] { b.LocalRestPosition.X, b.LocalRestPosition.Y, b.LocalRestPosition.Z },
                LocalRestRotation = new[] { b.LocalRestRotation.X, b.LocalRestRotation.Y, b.LocalRestRotation.Z, b.LocalRestRotation.W },
            });
        }

        return new MixamoSkeletonDto
        {
            Name = Name,
            UnitScale = UnitScale,
            CoordinateSpace = CoordinateSpace.ToString(),
            NormalizeRestPose = NormalizeRestPose,
            RestPoseThresholdDegrees = RestPoseThresholdDegrees,
            Bones = bones,
        };
    }

    internal static MixamoSkeletonInput FromDto(MixamoSkeletonDto dto)
    {
        var space = MixamoCoordinateSpace.RightHandedYUpZForward;
        if (!string.IsNullOrWhiteSpace(dto.CoordinateSpace)
            && !Enum.TryParse(dto.CoordinateSpace, ignoreCase: true, out space))
        {
            throw new InvalidOperationException($"Unknown Mixamo coordinateSpace '{dto.CoordinateSpace}'.");
        }

        var bones = new List<MixamoBoneDefinition>(dto.Bones?.Count ?? 0);
        if (dto.Bones is not null)
        {
            for (var i = 0; i < dto.Bones.Count; i++)
            {
                var b = dto.Bones[i];
                if (b.LocalRestPosition is null || b.LocalRestPosition.Length != 3)
                {
                    throw new InvalidOperationException($"Mixamo bone '{b.Name}' requires a 3-element localRestPosition.");
                }

                if (b.LocalRestRotation is null || b.LocalRestRotation.Length != 4)
                {
                    throw new InvalidOperationException($"Mixamo bone '{b.Name}' requires a 4-element localRestRotation.");
                }

                bones.Add(new MixamoBoneDefinition
                {
                    Name = b.Name ?? string.Empty,
                    ParentName = b.Parent,
                    LocalRestPosition = new Vector3(b.LocalRestPosition[0], b.LocalRestPosition[1], b.LocalRestPosition[2]),
                    LocalRestRotation = new Quaternion(b.LocalRestRotation[0], b.LocalRestRotation[1], b.LocalRestRotation[2], b.LocalRestRotation[3]),
                });
            }
        }

        return new MixamoSkeletonInput
        {
            Name = string.IsNullOrWhiteSpace(dto.Name) ? "Mixamo" : dto.Name,
            UnitScale = dto.UnitScale ?? 1f,
            CoordinateSpace = space,
            NormalizeRestPose = dto.NormalizeRestPose ?? true,
            RestPoseThresholdDegrees = dto.RestPoseThresholdDegrees ?? MixamoAdapter.DefaultRestPoseThresholdDegrees,
            Bones = bones,
        };
    }
}

/// <summary>
/// One Mixamo animation frame: bone-local rotations keyed by bone name (missing bones keep their
/// rest local rotation) and optional root (<c>Hips</c>) translation.
/// </summary>
public sealed class MixamoPose
{
    /// <summary>Per-bone local rotations in the source skeleton's coordinate space. Bones omitted keep their rest local rotation.</summary>
    public IReadOnlyDictionary<string, Quaternion> LocalRotations { get; init; }
        = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Optional <c>Hips</c> translation in the source skeleton's units and coordinate space,
    /// interpreted according to <see cref="RootMotionMode"/>. When <c>null</c>, rest hips position
    /// is used.
    /// </summary>
    public Vector3? HipsTranslation { get; init; }

    /// <summary>Root-motion interpretation mode. Defaults to <see cref="MixamoRootMotionMode.HipsAbsolute"/>.</summary>
    public MixamoRootMotionMode RootMotionMode { get; init; } = MixamoRootMotionMode.HipsAbsolute;
}

/// <summary>
/// A sequence of <see cref="MixamoPose"/> frames sampled at a fixed frame rate alongside its
/// <see cref="MixamoSkeletonInput"/>, with JSON round-trip helpers for fixtures and tooling.
/// </summary>
public sealed class MixamoClip
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Optional clip name.</summary>
    public string Name { get; init; } = "MixamoClip";

    /// <summary>Frame rate in Hz (must be strictly positive and finite). Defaults to <c>30</c> Hz.</summary>
    public float Fps { get; init; } = 30f;

    /// <summary>The source Mixamo skeleton definition that the clip's frames animate.</summary>
    public MixamoSkeletonInput Skeleton { get; init; } = new();

    /// <summary>Ordered animation frames.</summary>
    public IReadOnlyList<MixamoPose> Frames { get; init; } = Array.Empty<MixamoPose>();

    /// <summary>Serializes this clip to indented JSON.</summary>
    public string ToJson()
    {
        var frameDtos = new List<MixamoPoseDto>(Frames.Count);
        for (var i = 0; i < Frames.Count; i++)
        {
            var frame = Frames[i];
            var rots = new Dictionary<string, float[]>(frame.LocalRotations.Count, StringComparer.Ordinal);
            foreach (var kv in frame.LocalRotations)
            {
                rots[kv.Key] = new[] { kv.Value.X, kv.Value.Y, kv.Value.Z, kv.Value.W };
            }

            frameDtos.Add(new MixamoPoseDto
            {
                RootMotionMode = frame.RootMotionMode.ToString(),
                HipsTranslation = frame.HipsTranslation is { } t ? new[] { t.X, t.Y, t.Z } : null,
                LocalRotations = rots,
            });
        }

        var dto = new MixamoClipDto
        {
            Name = Name,
            Fps = Fps,
            Skeleton = Skeleton.ToDto(),
            Frames = frameDtos,
        };
        return JsonSerializer.Serialize(dto, SerializerOptions);
    }

    /// <summary>Deserializes a <see cref="MixamoClip"/> from JSON written by <see cref="ToJson"/>.</summary>
    public static MixamoClip FromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("Mixamo clip JSON cannot be null or empty.", nameof(json));
        }

        var dto = JsonSerializer.Deserialize<MixamoClipDto>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidOperationException("Mixamo clip JSON is empty.");

        if (dto.Skeleton is null)
        {
            throw new InvalidOperationException("Mixamo clip JSON is missing 'skeleton'.");
        }

        var skeleton = MixamoSkeletonInput.FromDto(dto.Skeleton);
        var frames = new List<MixamoPose>(dto.Frames?.Count ?? 0);
        if (dto.Frames is not null)
        {
            for (var i = 0; i < dto.Frames.Count; i++)
            {
                var f = dto.Frames[i];
                var mode = MixamoRootMotionMode.HipsAbsolute;
                if (!string.IsNullOrWhiteSpace(f.RootMotionMode)
                    && !Enum.TryParse(f.RootMotionMode, ignoreCase: true, out mode))
                {
                    throw new InvalidOperationException($"Unknown Mixamo rootMotionMode '{f.RootMotionMode}'.");
                }

                Vector3? hipsT = null;
                if (f.HipsTranslation is not null)
                {
                    if (f.HipsTranslation.Length != 3)
                    {
                        throw new InvalidOperationException($"Frame {i} hipsTranslation must have 3 elements.");
                    }

                    hipsT = new Vector3(f.HipsTranslation[0], f.HipsTranslation[1], f.HipsTranslation[2]);
                }

                var rots = new Dictionary<string, Quaternion>(StringComparer.OrdinalIgnoreCase);
                if (f.LocalRotations is not null)
                {
                    foreach (var kv in f.LocalRotations)
                    {
                        if (kv.Value is null || kv.Value.Length != 4)
                        {
                            throw new InvalidOperationException($"Frame {i} rotation for '{kv.Key}' must have 4 elements.");
                        }

                        rots[kv.Key] = new Quaternion(kv.Value[0], kv.Value[1], kv.Value[2], kv.Value[3]);
                    }
                }

                frames.Add(new MixamoPose
                {
                    RootMotionMode = mode,
                    HipsTranslation = hipsT,
                    LocalRotations = rots,
                });
            }
        }

        return new MixamoClip
        {
            Name = string.IsNullOrWhiteSpace(dto.Name) ? "MixamoClip" : dto.Name,
            Fps = dto.Fps ?? 30f,
            Skeleton = skeleton,
            Frames = frames,
        };
    }
}

/// <summary>
/// Validated Mixamo rig produced by <see cref="MixamoAdapter.BuildRig(MixamoSkeletonInput)"/>: holds the canonical
/// <see cref="Skeleton"/>, source metadata, mapped bone table, ignored end markers, and diagnostics.
/// </summary>
public sealed class MixamoRig
{
    internal MixamoRig(
        string name,
        Skeleton? skeleton,
        float unitScale,
        MixamoCoordinateSpace coordinateSpace,
        IReadOnlyDictionary<HumanoidJoint, string> mappedBones,
        IReadOnlyList<string> ignoredEndMarkers,
        IReadOnlyList<Diagnostic> diagnostics,
        MixamoRigHierarchy? hierarchy)
    {
        Name = name;
        Skeleton = skeleton;
        UnitScale = unitScale;
        CoordinateSpace = coordinateSpace;
        MappedBones = mappedBones;
        IgnoredEndMarkers = ignoredEndMarkers;
        Diagnostics = diagnostics;
        Hierarchy = hierarchy;
    }

    /// <summary>Name of the rig.</summary>
    public string Name { get; }

    /// <summary>True when <see cref="Skeleton"/> was built with no error diagnostics.</summary>
    public bool IsValid => Skeleton is not null && !Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error);

    /// <summary>The canonical T-pose skeleton ready for <see cref="Retarget.RetargetCore"/>, or <c>null</c> on fatal error.</summary>
    public Skeleton? Skeleton { get; }

    /// <summary>Unit scale applied to source translations (metres per source unit).</summary>
    public float UnitScale { get; }

    /// <summary>Source coordinate-space convention converted into canonical glTF space.</summary>
    public MixamoCoordinateSpace CoordinateSpace { get; }

    /// <summary>Canonical joints mapped from the source Mixamo hierarchy, paired with their original bone names.</summary>
    public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }

    /// <summary>Recognized Mixamo leaf end-site markers (e.g. <c>HeadTop_End</c>, <c>*4</c>) ignored during mapping.</summary>
    public IReadOnlyList<string> IgnoredEndMarkers { get; }

    /// <summary>All diagnostics produced while validating and normalizing the Mixamo rig.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; }

    internal MixamoRigHierarchy? Hierarchy { get; }
}

internal sealed class MixamoRigHierarchy
{
    public MixamoRigHierarchy(
        string[] names,
        string[] normalizedNames,
        int[] parentIndices,
        Vector3[] canonicalLocalRestPositions,
        Quaternion[] canonicalLocalRestRotations,
        int hipsNodeIndex,
        int[] canonicalJointToNodeIndex,
        Vector3 rawHipsRestWorldPosition)
    {
        Names = names;
        NormalizedNames = normalizedNames;
        ParentIndices = parentIndices;
        CanonicalLocalRestPositions = canonicalLocalRestPositions;
        CanonicalLocalRestRotations = canonicalLocalRestRotations;
        HipsNodeIndex = hipsNodeIndex;
        CanonicalJointToNodeIndex = canonicalJointToNodeIndex;
        RawHipsRestWorldPosition = rawHipsRestWorldPosition;
    }

    public string[] Names { get; }
    public string[] NormalizedNames { get; }
    public int[] ParentIndices { get; }
    public Vector3[] CanonicalLocalRestPositions { get; }
    public Quaternion[] CanonicalLocalRestRotations { get; }
    public int HipsNodeIndex { get; }
    public int[] CanonicalJointToNodeIndex { get; }
    public Vector3 RawHipsRestWorldPosition { get; }
}

internal sealed class MixamoBoneDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("parent")] public string? Parent { get; set; }
    [JsonPropertyName("localRestPosition")] public float[]? LocalRestPosition { get; set; }
    [JsonPropertyName("localRestRotation")] public float[]? LocalRestRotation { get; set; }
}

internal sealed class MixamoSkeletonDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("unitScale")] public float? UnitScale { get; set; }
    [JsonPropertyName("coordinateSpace")] public string? CoordinateSpace { get; set; }
    [JsonPropertyName("normalizeRestPose")] public bool? NormalizeRestPose { get; set; }
    [JsonPropertyName("restPoseThresholdDegrees")] public float? RestPoseThresholdDegrees { get; set; }
    [JsonPropertyName("bones")] public List<MixamoBoneDto>? Bones { get; set; }
}

internal sealed class MixamoPoseDto
{
    [JsonPropertyName("rootMotionMode")] public string? RootMotionMode { get; set; }
    [JsonPropertyName("hipsTranslation")] public float[]? HipsTranslation { get; set; }
    [JsonPropertyName("localRotations")] public Dictionary<string, float[]>? LocalRotations { get; set; }
}

internal sealed class MixamoClipDto
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("fps")] public float? Fps { get; set; }
    [JsonPropertyName("skeleton")] public MixamoSkeletonDto? Skeleton { get; set; }
    [JsonPropertyName("frames")] public List<MixamoPoseDto>? Frames { get; set; }
}
