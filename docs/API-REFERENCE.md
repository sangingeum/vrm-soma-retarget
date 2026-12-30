# API Reference

> Generated from [`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`](../tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt)
> and the library's XML documentation (`VrmSomaRetarget.xml`) by
> [`tools/generate-api-reference.py`](../tools/generate-api-reference.py).
> For the SemVer stability promise and snapshot update procedure, see [`docs/API.md`](API.md).
> For architecture and data flow, see [`docs/ARCHITECTURE.md`](ARCHITECTURE.md);
> for diagnostic codes and failure remedies, see [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md).

To regenerate after an intentional public API or XML-doc update:

```bash
dotnet build src/VrmSomaRetarget -c Release
python3 tools/generate-api-reference.py
```

## Namespaces

- [`VrmSomaRetarget.Bvh`](#vrmsomaretargetbvh) (8 types)
- [`VrmSomaRetarget.Canonical`](#vrmsomaretargetcanonical) (13 types)
- [`VrmSomaRetarget.Clips`](#vrmsomaretargetclips) (4 types)
- [`VrmSomaRetarget.Collision`](#vrmsomaretargetcollision) (14 types)
- [`VrmSomaRetarget.Custom`](#vrmsomaretargetcustom) (15 types)
- [`VrmSomaRetarget.Mapping`](#vrmsomaretargetmapping) (4 types)
- [`VrmSomaRetarget.Mixamo`](#vrmsomaretargetmixamo) (9 types)
- [`VrmSomaRetarget.Producers`](#vrmsomaretargetproducers) (9 types)
- [`VrmSomaRetarget.Retarget`](#vrmsomaretargetretarget) (42 types)
- [`VrmSomaRetarget.Soma`](#vrmsomaretargetsoma) (13 types)
- [`VrmSomaRetarget.Validation`](#vrmsomaretargetvalidation) (11 types)
- [`VrmSomaRetarget.Vrm`](#vrmsomaretargetvrm) (6 types)
- [`VrmSomaRetarget.Vrma`](#vrmsomaretargetvrma) (1 type)

## `VrmSomaRetarget.Bvh`

### `BvhCanonicalClip`

Canonical humanoid skeleton and sign-continuous pose sequence converted from a `BvhDocument`, ready to transfer onto any VRM or SOMA target via `BvhReader.RetargetTo(VrmSomaRetarget.Bvh.BvhCanonicalClip,VrmSomaRetarget.Canonical.Skeleton,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.ClipDiagnostic}@)` or `RetargetCore`.

```csharp
public sealed class VrmSomaRetarget.Bvh.BvhCanonicalClip
```

| Member | Summary |
| --- | --- |
| `public BvhNamingConvention NamingConvention { get; }` | Effective naming convention resolved during conversion. |
| `public IReadOnlyDictionary<HumanoidJoint, string> MappedJoints { get; }` | Canonical humanoid joints mapped from the BVH hierarchy, paired with their source BVH joint names. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | All diagnostics from parsing and canonical conversion. |
| `public IReadOnlyList<Pose> Poses { get; }` | Sign-continuous canonical poses (one per BVH motion frame), with cached joint positions. |
| `public IReadOnlyList<string> UnmappedJoints { get; }` | Non-end-site BVH joints that had no canonical mapping (retained as structural intermediates). |
| `public Skeleton? Skeleton { get; }` | Canonical T-pose skeleton derived from the BVH hierarchy, or `null` on fatal error. |
| `public bool IsValid { get; }` | True when conversion produced a valid `BvhCanonicalClip.Skeleton` with no error diagnostics. |
| `public float Fps { get; }` | Frame rate in Hz (`1 / FrameTimeSeconds`). |
| `public float FrameTimeSeconds { get; }` | Seconds per frame from the BVH `Frame Time:` header. |
| `public float UnitScale { get; }` | Effective length unit scale applied (metres per BVH unit). |
| `public string Name { get; }` | Clip or source file name. |

### `BvhChannelType`

Channel type declared on a BVH joint's `CHANNELS` line.

```csharp
public enum VrmSomaRetarget.Bvh.BvhChannelType
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `XPosition` | `0` | Local X translation channel (`Xposition`), in source length units. |
| `YPosition` | `1` | Local Y translation channel (`Yposition`), in source length units. |
| `ZPosition` | `2` | Local Z translation channel (`Zposition`), in source length units. |
| `XRotation` | `3` | Intrinsic rotation about local X (`Xrotation`), in degrees. |
| `YRotation` | `4` | Intrinsic rotation about local Y (`Yrotation`), in degrees. |
| `ZRotation` | `5` | Intrinsic rotation about local Z (`Zrotation`), in degrees. |

### `BvhConvertOptions`

Options controlling conversion of a parsed `BvhDocument` into a canonical `BvhCanonicalClip` (`BvhReader.ToCanonical(VrmSomaRetarget.Bvh.BvhDocument,VrmSomaRetarget.Bvh.BvhConvertOptions)`).

```csharp
public sealed class VrmSomaRetarget.Bvh.BvhConvertOptions
```

| Member | Summary |
| --- | --- |
| `public BvhConvertOptions()` |  |
| `public BoneMappingOverride? MappingOverride { get; init; }` | Optional versioned manual `BoneMappingOverride` applied after built-in BVH recognition (and `BvhConvertOptions.CustomBoneMap`) to replace, add, or mark joints intentionally absent with structured `DiagnosticCodes.MappingOverrideApplied` diagnostics. |
| `public BvhNamingConvention NamingConvention { get; init; }` | Joint-naming convention used for mapping BVH names to `HumanoidJoint`. Defaults to `BvhNamingConvention.Auto`. |
| `public IReadOnlyDictionary<string, HumanoidJoint>? CustomBoneMap { get; init; }` | Optional caller-supplied bone-name overrides (matched case-insensitively before built-in rules) for custom BVH rigs. |
| `public bool LockHorizontalRoot { get; init; }` | When `true`, locks horizontal root X/Z translation to rest hips while preserving vertical Y motion. |
| `public bool MirrorX { get; init; }` | When `true`, mirrors X (`diag(-1, 1, 1)`) to convert a left-handed BVH export into canonical right-handed space. |
| `public bool NormalizeRestPose { get; init; }` | When `true` (default), limb segments resting more than `BvhConvertOptions.RestPoseThresholdDegrees` from canonical T-pose are re-posed into canonical T-pose with a `DiagnosticCodes.BvhRestPoseNormalized` warning. |
| `public bool ReverseZForward { get; init; }` | When `true`, rotates root transforms by `Ry(180°)` to convert a `-Z` forward BVH clip to canonical `+Z` forward. |
| `public float RestPoseThresholdDegrees { get; init; }` | Deviation threshold in degrees for rest-pose limb normalization. Defaults to `10.0°`. |
| `public float? UnitScale { get; init; }` | Optional explicit scale factor converting BVH units to metres (e.g. `0.01` for centimetres, `1.0` for metres). When `null` (default), auto-detects centimetres (`0.01`) when raw rest hip height exceeds `10` units, otherwise metres (`1.0`). |
| `public static BvhConvertOptions Default { get; }` | Default options: auto unit scale (cm vs m), auto naming convention, T-pose limb normalization enabled. |

### `BvhDocument`

Parsed BioVision Hierarchy (`.bvh`) document containing the raw hierarchy, channel layout, timing metadata, numeric motion frames, and any parse diagnostics.

```csharp
public sealed class VrmSomaRetarget.Bvh.BvhDocument
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<BvhJoint> Joints { get; }` | All parsed nodes in preorder (parents before children), including `End Site` leaves. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Diagnostics emitted while parsing the BVH text. |
| `public bool IsValid { get; }` | True when parsing succeeded with no error diagnostics. |
| `public float Fps { get; }` | Frame rate in Hz (`1 / FrameTimeSeconds`, or `0` if invalid). |
| `public float FrameTimeSeconds { get; }` | Seconds per frame (`Frame Time:`). |
| `public int FrameCount { get; }` | Number of motion frames in the `MOTION` block. |
| `public int TotalChannels { get; }` | Total number of scalar channel values per motion frame. |
| `public string Name { get; }` | Optional document or file name. |
| `public ReadOnlySpan<float> GetFrameValues(int frameIndex)` | Returns the raw scalar channel row for `frameIndex`. |
| `public string ToBvhText()` | Formats this valid `BvhDocument` back into standard BVH text (`HIERARCHY` + `MOTION`) for deterministic round-trip testing and export. |

### `BvhJoint`

One node in a parsed BVH `HIERARCHY` tree (a `ROOT`, `JOINT`, or `End Site`).

```csharp
public sealed class VrmSomaRetarget.Bvh.BvhJoint
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<BvhChannelType> Channels { get; }` | Ordered channel declarations for this joint (empty for `End Site` nodes). |
| `public Vector3 Offset { get; }` | Parent-local rest `OFFSET` in the BVH file's native length units. |
| `public bool IsEndSite { get; }` | True when this node was parsed from an `End Site` block. |
| `public int ChannelOffset { get; }` | Starting column index of this joint's channels inside each motion frame row. |
| `public int Index { get; }` | Zero-based preorder index in `BvhDocument.Joints`. |
| `public int ParentIndex { get; }` | Parent index in `BvhDocument.Joints`, or `-1` for the root. |
| `public string Name { get; }` | Joint name (or `"End Site"` for anonymous BVH end-site blocks). |

### `BvhMapping`

Maps BVH joint names from standard humanoid conventions (Mixamo `mixamorig:*`, VRM 1.0, CMU / MotionBuilder aliases, and SOMA / Kimodo `somaskel77`) to canonical `HumanoidJoint` semantics.

```csharp
public static class VrmSomaRetarget.Bvh.BvhMapping
```

| Member | Summary |
| --- | --- |
| `public static BvhNamingConvention DetectConvention(IReadOnlyList<BvhJoint> joints)` | Detects whether `joints` follows SOMA / Kimodo (`LeftShin`/`Neck1`) or standard humanoid BVH naming (Mixamo / VRM / CMU). |
| `public static bool IsIgnoredEndJoint(string name, BvhNamingConvention convention = BvhNamingConvention.Standard)` | Returns `true` for conventional BVH leaf end-marker joints (e.g. `HeadEnd`, `LeftToeEnd`, `*ThumbEnd`, or Mixamo `*4` markers under Standard convention). |
| `public static bool TryParseBoneName(string name, BvhNamingConvention convention, out HumanoidJoint semantic)` | Resolves a BVH joint name to a canonical `HumanoidJoint` under `convention` (`BvhNamingConvention.Auto` falls back to `BvhNamingConvention.Standard`). |

### `BvhNamingConvention`

Joint-naming convention used when mapping BVH joint names to `HumanoidJoint`.

```csharp
public enum VrmSomaRetarget.Bvh.BvhNamingConvention
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Auto` | `0` | Automatically detects SOMA / Kimodo naming (when `LeftShin`/`RightShin` or `Neck1` is present); otherwise uses `BvhNamingConvention.Standard` (Mixamo, VRM 1.0, and standard CMU / MotionBuilder BVH names). |
| `Standard` | `1` | Standard humanoid BVH naming (Mixamo `mixamorig:*`, VRM 1.0, and common CMU/MotionBuilder aliases). |
| `Soma` | `2` | SOMA / Kimodo `somaskel77` BVH naming (`Spine1/Spine2/Chest`, `LeftLeg/LeftShin`, 4-bone fingers). |

### `BvhReader`

Reads BioVision Hierarchy (`.bvh`) motion-capture files and converts them into the canonical humanoid model (`BvhCanonicalClip`) for retargeting onto any VRM or SOMA skeleton via `BvhReader.RetargetTo(VrmSomaRetarget.Bvh.BvhCanonicalClip,VrmSomaRetarget.Canonical.Skeleton,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.ClipDiagnostic}@)` or `RetargetCore`.

```csharp
public static class VrmSomaRetarget.Bvh.BvhReader
```

| Member | Summary |
| --- | --- |
| `public const int MaxFrameCount = 1000000` | Maximum number of motion frames accepted by `BvhReader.Parse(System.String,System.String)` (~9.2 hours at 30 fps). `DiagnosticCodes.BvhFrameCountExceeded` instead of allocating. |
| `public const int MaxHierarchyDepth = 256` | Maximum joint hierarchy nesting depth accepted by `BvhReader.Parse(System.String,System.String)` (`ROOT` = depth 1). Deeper hierarchies return an invalid `BvhDocument` with `DiagnosticCodes.BvhHierarchyDepthExceeded`. |
| `public static BvhCanonicalClip ReadCanonicalFile(string path, BvhConvertOptions? options = null)` | Reads a `.bvh` file from disk and converts it directly into a `BvhCanonicalClip`. |
| `public static BvhCanonicalClip ToCanonical(BvhDocument document, BvhConvertOptions? options = null)` | Converts a parsed `BvhDocument` into a canonical humanoid `BvhCanonicalClip` (canonical `Skeleton` + sign-continuous `Pose` list). |
| `public static BvhDocument Parse(string bvhText, string? name = null)` | Parses BVH text (`HIERARCHY` + `MOTION`) into a `BvhDocument`. Malformed headers, unbalanced braces, unknown channels, non-finite values, or mismatched frame counts return an invalid document (`BvhDocument.IsValid` == `false`) with structured diagnostics instead of throwing. |
| `public static BvhDocument ReadFile(string path)` | Reads and parses a `.bvh` file from disk. |
| `public static IReadOnlyList<Pose> RetargetTo(BvhCanonicalClip clip, Skeleton target, out IReadOnlyList<ClipDiagnostic> diagnostics)` | Transfers every frame of a valid `BvhCanonicalClip` onto `target` via `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)` with cross-frame quaternion sign continuity and clip-deduplicated diagnostics. |
| `public static Quaternion ComposeEulerDegrees(IReadOnlyList<BvhChannelType> channels, ReadOnlySpan<float> values)` | Composes intrinsic BVH Euler rotation channels (in degrees) into a normalized unit quaternion in the exact channel order listed in `channels`. Translation channels in `channels` are skipped. |

## `VrmSomaRetarget.Canonical`

### `ClipDiagnostic`

One diagnostic aggregated over a clip: the same finding raised on several frames of a transfer is reported once, with the first frame it occurred on and how many frames carried it. Entries are keyed by `ClipDiagnostic.Code` and `ClipDiagnostic.Joint`.

```csharp
public readonly struct VrmSomaRetarget.Canonical.ClipDiagnostic : IEquatable<ClipDiagnostic>
```

| Member | Summary |
| --- | --- |
| `public ClipDiagnostic(string Code, DiagnosticSeverity Severity, string Message, HumanoidJoint? Joint, int FirstFrame, int OccurrenceCount)` | One diagnostic aggregated over a clip: the same finding raised on several frames of a transfer is reported once, with the first frame it occurred on and how many frames carried it. Entries are keyed by `ClipDiagnostic.Code` and `ClipDiagnostic.Joint`. |
| `public Diagnostic Diagnostic { get; }` | The single-frame diagnostic this entry stands for. |
| `public DiagnosticSeverity Severity { get; init; }` |  |
| `public HumanoidJoint? Joint { get; init; }` |  |
| `public int FirstFrame { get; init; }` |  |
| `public int OccurrenceCount { get; init; }` |  |
| `public string Code { get; init; }` |  |
| `public string Message { get; init; }` |  |
| `public bool Equals(ClipDiagnostic other)` |  |
| `public override bool Equals(object obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static ClipDiagnostic FromDiagnostic(Diagnostic diagnostic, int frame)` | Creates a clip diagnostic from a single-frame diagnostic first seen on `frame`. |
| `public static bool op_Equality(ClipDiagnostic left, ClipDiagnostic right)` |  |
| `public static bool op_Inequality(ClipDiagnostic left, ClipDiagnostic right)` |  |
| `public void Deconstruct(out string Code, out DiagnosticSeverity Severity, out string Message, out HumanoidJoint? Joint, out int FirstFrame, out int OccurrenceCount)` |  |

### `Diagnostic`

A named, non-fatal diagnostic produced while reading a rig or transferring a pose. Adapters and the retarget core report missing optional joints, folded or interpolated joints and invalid rig data as diagnostics instead of throwing.

```csharp
public readonly struct VrmSomaRetarget.Canonical.Diagnostic : IEquatable<Diagnostic>
```

| Member | Summary |
| --- | --- |
| `public Diagnostic(string Code, DiagnosticSeverity Severity, string Message, HumanoidJoint? Joint = null)` | A named, non-fatal diagnostic produced while reading a rig or transferring a pose. Adapters and the retarget core report missing optional joints, folded or interpolated joints and invalid rig data as diagnostics instead of throwing. |
| `public DiagnosticSeverity Severity { get; init; }` | Severity of the finding. |
| `public HumanoidJoint? Joint { get; init; }` | The joint the diagnostic refers to, when it refers to one. |
| `public string Code { get; init; }` | Stable machine-readable code, see `DiagnosticCodes`. |
| `public string Message { get; init; }` | Human-readable description. |
| `public bool Equals(Diagnostic other)` |  |
| `public override bool Equals(object obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(Diagnostic left, Diagnostic right)` |  |
| `public static bool op_Inequality(Diagnostic left, Diagnostic right)` |  |
| `public void Deconstruct(out string Code, out DiagnosticSeverity Severity, out string Message, out HumanoidJoint? Joint)` |  |

### `DiagnosticCodes`

Stable diagnostic codes used by the adapters, the mapping and the retarget core.

```csharp
public static class VrmSomaRetarget.Canonical.DiagnosticCodes
```

| Member | Summary |
| --- | --- |
| `public const string AutoMapAmbiguousJoint = "AUTO_MAP_AMBIGUOUS_JOINT"` |  |
| `public const string AutoMapLowConfidence = "AUTO_MAP_LOW_CONFIDENCE"` |  |
| `public const string AutoMapMirroredHandedness = "AUTO_MAP_MIRRORED_HANDEDNESS"` |  |
| `public const string AutoMapMissingRequiredJoint = "AUTO_MAP_MISSING_REQUIRED_JOINT"` |  |
| `public const string BoneNotInNodeTree = "VRM_BONE_NOT_IN_NODE_TREE"` |  |
| `public const string BvhFrameCountExceeded = "BVH_FRAME_COUNT_EXCEEDED"` |  |
| `public const string BvhHierarchyDepthExceeded = "BVH_HIERARCHY_DEPTH_EXCEEDED"` |  |
| `public const string BvhMalformed = "BVH_MALFORMED"` |  |
| `public const string BvhMissingOptionalBone = "BVH_MISSING_OPTIONAL_BONE"` |  |
| `public const string BvhMissingRequiredBone = "BVH_MISSING_REQUIRED_BONE"` |  |
| `public const string BvhNonFiniteValue = "BVH_NON_FINITE_VALUE"` |  |
| `public const string BvhRestPoseNormalized = "BVH_REST_POSE_NORMALIZED"` |  |
| `public const string BvhUnmappedJoint = "BVH_UNMAPPED_JOINT"` |  |
| `public const string CollisionPenetrationResidual = "RETARGET_COLLISION_PENETRATION_RESIDUAL"` |  |
| `public const string CustomDuplicateJointMapping = "CUSTOM_DUPLICATE_JOINT_MAPPING"` |  |
| `public const string CustomExplicitlyAbsentBone = "CUSTOM_EXPLICITLY_ABSENT_BONE"` |  |
| `public const string CustomInvalidHierarchy = "CUSTOM_INVALID_HIERARCHY"` |  |
| `public const string CustomMalformedJson = "CUSTOM_MALFORMED_JSON"` |  |
| `public const string CustomMappedBoneNotFound = "CUSTOM_MAPPED_BONE_NOT_FOUND"` |  |
| `public const string CustomMissingOptionalBone = "CUSTOM_MISSING_OPTIONAL_BONE"` |  |
| `public const string CustomMissingRequiredBone = "CUSTOM_MISSING_REQUIRED_BONE"` |  |
| `public const string CustomNonFinitePose = "CUSTOM_NON_FINITE_POSE"` |  |
| `public const string CustomRestPoseNormalized = "CUSTOM_REST_POSE_NORMALIZED"` |  |
| `public const string CustomUnknownJointName = "CUSTOM_UNKNOWN_JOINT_NAME"` |  |
| `public const string CustomUnsupportedSchemaVersion = "CUSTOM_UNSUPPORTED_SCHEMA_VERSION"` |  |
| `public const string Degenerate6D = "SOMA_DEGENERATE_6D"` |  |
| `public const string DroppedJoint = "RETARGET_DROPPED_JOINT"` |  |
| `public const string FeatureFrameSize = "SOMA_FEATURE_FRAME_SIZE"` |  |
| `public const string FoldedJoint = "RETARGET_FOLDED_JOINT"` |  |
| `public const string ForwardAxis = "VRM_FORWARD_AXIS"` |  |
| `public const string HandContactOutOfReach = "RETARGET_HAND_CONTACT_OUT_OF_REACH"` |  |
| `public const string Handedness = "VRM_HANDEDNESS"` |  |
| `public const string InterpolatedJoint = "RETARGET_INTERPOLATED_JOINT"` |  |
| `public const string InvalidGlb = "GLB_INVALID_CONTAINER"` |  |
| `public const string JointLimitClamped = "RETARGET_JOINT_LIMIT_CLAMPED"` |  |
| `public const string KimodoArrayShape = "KIMODO_ARRAY_SHAPE"` |  |
| `public const string KimodoContactsUnsupported = "KIMODO_CONTACTS_UNSUPPORTED"` |  |
| `public const string KimodoJointLayout = "KIMODO_JOINT_LAYOUT"` |  |
| `public const string KimodoMissingArray = "KIMODO_MISSING_ARRAY"` |  |
| `public const string KimodoNonFinite = "KIMODO_NON_FINITE"` |  |
| `public const string KimodoRotationNotOrthonormal = "KIMODO_ROTATION_NOT_ORTHONORMAL"` |  |
| `public const string MalformedGltf = "GLTF_MALFORMED"` |  |
| `public const string MappingOverrideApplied = "MAPPING_OVERRIDE_APPLIED"` |  |
| `public const string MappingOverrideBoneNotFound = "MAPPING_OVERRIDE_BONE_NOT_FOUND"` |  |
| `public const string MappingOverrideConflict = "MAPPING_OVERRIDE_CONFLICT"` |  |
| `public const string MappingOverrideMalformedJson = "MAPPING_OVERRIDE_MALFORMED_JSON"` |  |
| `public const string MappingOverrideUnknownJoint = "MAPPING_OVERRIDE_UNKNOWN_JOINT"` |  |
| `public const string MappingOverrideUnsupportedSchemaVersion = "MAPPING_OVERRIDE_UNSUPPORTED_SCHEMA_VERSION"` |  |
| `public const string MatrixNode = "VRM_MATRIX_NODE"` |  |
| `public const string MissingOptionalBone = "VRM_MISSING_OPTIONAL_BONE"` |  |
| `public const string MissingRequiredBone = "VRM_MISSING_REQUIRED_BONE"` |  |
| `public const string MissingVrmExtension = "VRM_MISSING_EXTENSION"` |  |
| `public const string MissingVrmaExtension = "VRMA_MISSING_EXTENSION"` |  |
| `public const string MixamoInvalidHierarchy = "MIXAMO_INVALID_HIERARCHY"` |  |
| `public const string MixamoMissingOptionalBone = "MIXAMO_MISSING_OPTIONAL_BONE"` |  |
| `public const string MixamoMissingRequiredBone = "MIXAMO_MISSING_REQUIRED_BONE"` |  |
| `public const string MixamoNonFinitePose = "MIXAMO_NON_FINITE_POSE"` |  |
| `public const string MixamoRestPoseNormalized = "MIXAMO_REST_POSE_NORMALIZED"` |  |
| `public const string MixamoUnknownBone = "MIXAMO_UNKNOWN_BONE"` |  |
| `public const string NonFinitePose = "RETARGET_NON_FINITE_POSE"` |  |
| `public const string NonPositiveHipHeight = "RETARGET_NON_POSITIVE_HIP_HEIGHT"` |  |
| `public const string NonPositiveScale = "VRM_NON_POSITIVE_SCALE"` |  |
| `public const string NonUniformScale = "VRM_NON_UNIFORM_SCALE"` |  |
| `public const string NpzInvalidArchive = "NPZ_INVALID_ARCHIVE"` |  |
| `public const string NpzUnreadableArray = "NPZ_UNREADABLE_ARRAY"` |  |
| `public const string RestPoseNormalized = "VRM_REST_POSE_NORMALIZED"` |  |
| `public const string RuntimeContactFailure = "RUNTIME_CONTACT_FAILURE"` |  |
| `public const string RuntimeInvalidPose = "RUNTIME_INVALID_POSE"` |  |
| `public const string RuntimeMissingBone = "RUNTIME_MISSING_BONE"` |  |
| `public const string SomaContactClamped = "SOMA_CONTACT_CLAMPED"` |  |
| `public const string SomaMotionNonFinite = "SOMA_MOTION_NON_FINITE"` |  |
| `public const string SomaMotionTrimEmpty = "SOMA_MOTION_TRIM_EMPTY"` |  |
| `public const string SomaNonFinitePose = "SOMA_NON_FINITE_POSE"` |  |
| `public const string TargetOnlyJointAtRest = "RETARGET_TARGET_ONLY_JOINT_AT_REST"` |  |
| `public const string TposeConventionSuspected = "SOMA_TPOSE_CONVENTION_SUSPECTED"` |  |
| `public const string TwoHandSpanUnreachable = "RETARGET_TWO_HAND_SPAN_UNREACHABLE"` |  |
| `public const string UnknownBoneName = "VRM_UNKNOWN_BONE_NAME"` |  |
| `public const string Vrm0LocalRotation = "VRM0_LOCAL_ROTATION"` |  |
| `public const string Vrm0LocalScale = "VRM0_LOCAL_SCALE"` |  |
| `public const string VrmaChannelIgnored = "VRMA_CHANNEL_IGNORED"` |  |
| `public const string VrmaExport = "VRMA_EXPORT"` |  |
| `public const string VrmaEyeBone = "VRMA_EYE_BONE"` |  |
| `public const string VrmaUnsupportedInterpolation = "VRMA_UNSUPPORTED_INTERPOLATION"` |  |

### `DiagnosticSeverity`

Severity of a `Diagnostic`.

```csharp
public enum VrmSomaRetarget.Canonical.DiagnosticSeverity
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Info` | `0` |  |
| `Warning` | `1` |  |
| `Error` | `2` |  |

### `HumanoidJoint`

The union of the VRM 1.0 humanoid bone vocabulary and the SOMA 30-joint semantics.

```csharp
public enum VrmSomaRetarget.Canonical.HumanoidJoint
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Hips` | `0` |  |
| `Spine` | `1` |  |
| `Chest` | `2` |  |
| `UpperChest` | `3` |  |
| `Neck` | `4` |  |
| `Head` | `5` |  |
| `Jaw` | `6` |  |
| `LeftEye` | `7` |  |
| `RightEye` | `8` |  |
| `LeftShoulder` | `9` |  |
| `LeftUpperArm` | `10` |  |
| `LeftLowerArm` | `11` |  |
| `LeftHand` | `12` |  |
| `RightShoulder` | `13` |  |
| `RightUpperArm` | `14` |  |
| `RightLowerArm` | `15` |  |
| `RightHand` | `16` |  |
| `LeftUpperLeg` | `17` |  |
| `LeftLowerLeg` | `18` |  |
| `LeftFoot` | `19` |  |
| `LeftToes` | `20` |  |
| `RightUpperLeg` | `21` |  |
| `RightLowerLeg` | `22` |  |
| `RightFoot` | `23` |  |
| `RightToes` | `24` |  |
| `LeftThumbMetacarpal` | `25` |  |
| `LeftThumbProximal` | `26` |  |
| `LeftThumbDistal` | `27` |  |
| `LeftIndexProximal` | `28` |  |
| `LeftIndexIntermediate` | `29` |  |
| `LeftIndexDistal` | `30` |  |
| `LeftMiddleProximal` | `31` |  |
| `LeftMiddleIntermediate` | `32` |  |
| `LeftMiddleDistal` | `33` |  |
| `LeftRingProximal` | `34` |  |
| `LeftRingIntermediate` | `35` |  |
| `LeftRingDistal` | `36` |  |
| `LeftLittleProximal` | `37` |  |
| `LeftLittleIntermediate` | `38` |  |
| `LeftLittleDistal` | `39` |  |
| `RightThumbMetacarpal` | `40` |  |
| `RightThumbProximal` | `41` |  |
| `RightThumbDistal` | `42` |  |
| `RightIndexProximal` | `43` |  |
| `RightIndexIntermediate` | `44` |  |
| `RightIndexDistal` | `45` |  |
| `RightMiddleProximal` | `46` |  |
| `RightMiddleIntermediate` | `47` |  |
| `RightMiddleDistal` | `48` |  |
| `RightRingProximal` | `49` |  |
| `RightRingIntermediate` | `50` |  |
| `RightRingDistal` | `51` |  |
| `RightLittleProximal` | `52` |  |
| `RightLittleIntermediate` | `53` |  |
| `RightLittleDistal` | `54` |  |
| `Neck1` | `55` |  |
| `Neck2` | `56` |  |
| `LeftHandThumbEnd` | `57` |  |
| `LeftHandMiddleEnd` | `58` |  |
| `RightHandThumbEnd` | `59` |  |
| `RightHandMiddleEnd` | `60` |  |

### `JointDefinition`

One joint of a canonical skeleton: its semantic, its parent, and its rest transform relative to the parent's rest frame.

```csharp
public readonly struct VrmSomaRetarget.Canonical.JointDefinition : IEquatable<JointDefinition>
```

| Member | Summary |
| --- | --- |
| `public JointDefinition(HumanoidJoint Semantic, int ParentIndex, Vector3 RestPosition, Quaternion RestRotation)` | One joint of a canonical skeleton: its semantic, its parent, and its rest transform relative to the parent's rest frame. |
| `public HumanoidJoint Semantic { get; init; }` | The canonical semantics of the joint. |
| `public Quaternion RestRotation { get; init; }` | Rest rotation local to the parent, unit quaternion (x, y, z, w). |
| `public Vector3 RestPosition { get; init; }` | Rest translation local to the parent, metres. |
| `public int ParentIndex { get; init; }` | Index of the parent joint, or -1 for the root (Hips). |
| `public bool Equals(JointDefinition other)` |  |
| `public override bool Equals(object obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(JointDefinition left, JointDefinition right)` |  |
| `public static bool op_Inequality(JointDefinition left, JointDefinition right)` |  |
| `public void Deconstruct(out HumanoidJoint Semantic, out int ParentIndex, out Vector3 RestPosition, out Quaternion RestRotation)` |  |

### `Mat3`

A 3x3 rotation matrix in column-vector convention (`v' = R v`), stored row-major: `Mij` is row `i`, column `j`.

```csharp
public readonly struct VrmSomaRetarget.Canonical.Mat3 : IEquatable<Mat3>
```

| Member | Summary |
| --- | --- |
| `public readonly float M00` |  |
| `public readonly float M01` |  |
| `public readonly float M02` |  |
| `public readonly float M10` |  |
| `public readonly float M11` |  |
| `public readonly float M12` |  |
| `public readonly float M20` |  |
| `public readonly float M21` |  |
| `public readonly float M22` |  |
| `public Mat3(float m00, float m01, float m02, float m10, float m11, float m12, float m20, float m21, float m22)` |  |
| `public Vector3 Column0 { get; }` | Column 0 of the matrix (the image of the x axis). |
| `public Vector3 Column1 { get; }` | Column 1 of the matrix (the image of the y axis). |
| `public Vector3 Column2 { get; }` | Column 2 of the matrix (the image of the z axis). |
| `public float Determinant { get; }` |  |
| `public static Mat3 Identity { get; }` |  |
| `public Mat3 Transpose()` |  |
| `public Quaternion ToQuaternion()` | The quaternion of this rotation matrix, using the largest-diagonal (Shepperd) branch. The result is normalized with `w >= 0`. |
| `public Vector3 Multiply(Vector3 v)` |  |
| `public bool Equals(Mat3 other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public static Mat3 FromQuaternion(Quaternion q)` | The rotation matrix `R(q)` of a unit quaternion. |
| `public static Mat3 op_Multiply(Mat3 a, Mat3 b)` |  |
| `public static bool op_Equality(Mat3 left, Mat3 right)` |  |
| `public static bool op_Inequality(Mat3 left, Mat3 right)` |  |

### `Pose`

The per-frame data of a skeleton: a local rotation per joint, the root translation and optionally the joint positions.

```csharp
public sealed class VrmSomaRetarget.Canonical.Pose
```

| Member | Summary |
| --- | --- |
| `public Pose(Quaternion[] localRotations, Vector3 rootTranslation, Vector3[]? jointPositions = null)` |  |
| `public Quaternion[] LocalRotations { get; }` |  |
| `public Vector3 RootTranslation { get; }` | Root position in model space, metres (the hips position, `P(hips)`). |
| `public Vector3[]? JointPositions { get; }` |  |
| `public int JointCount { get; }` | Number of joints in the pose. |
| `public Pose Clone()` | Returns a deep copy of the pose. |
| `public Pose WithJointPositions(Vector3[]? jointPositions)` | Returns a copy with the given joint positions attached. The returned pose owns its own arrays: editing them, or editing `jointPositions` afterwards, does not change this pose or the array the caller passed in. |

### `QuaternionMath`

Quaternion helpers used across the library: the Hamilton product in the `R(a * b) = R(a) R(b)` convention, normalization, shortest-arc interpolation, the half-angle split and the sign-invariant angle metric.

```csharp
public static class VrmSomaRetarget.Canonical.QuaternionMath
```

| Member | Summary |
| --- | --- |
| `public static Quaternion Identity { get; }` | Wraps `Quaternion.Identity`. |
| `public static Quaternion AlignSign(Quaternion q, Quaternion reference)` | Returns `q` or its negation, whichever has a non-negative dot product with `reference`: the same rotation with the reference's sign convention. |
| `public static Quaternion Conjugate(Quaternion q)` | The conjugate of a unit quaternion, i.e. its inverse rotation. |
| `public static Quaternion Delta(Quaternion world, Quaternion restWorld)` | The rotation whose matrix is `R(source) * R(rest)^T`: the world-space orientation delta. |
| `public static Quaternion FromAxisAngleDegrees(Vector3 axis, float degrees)` | Builds a rotation from an axis and an angle in degrees. |
| `public static Quaternion Multiply(Quaternion a, Quaternion b)` | The Hamilton product `a b`, normalized: the rotation `R(a) R(b)`, i.e. apply `b` first, then `a`. |
| `public static Quaternion Normalize(Quaternion q)` | Normalizes a quaternion; a zero-length quaternion becomes the identity. |
| `public static Quaternion Slerp(Quaternion a, Quaternion b, float t)` | Shortest-arc spherical linear interpolation between two unit quaternions. |
| `public static Quaternion SlerpHalf(Quaternion q)` | The half-angle rotation `slerp(I, q, 0.5)` in closed form: `normalize(1 + q)` with the sign of `q` chosen so that `w >= 0`. Exact and branch-free; a 180 degree rotation gives `(q.xyz, 1) / sqrt(2)`, whose square is `q` either way. |
| `public static Vector3 Rotate(Vector3 v, Quaternion q)` | Rotates a vector by a unit quaternion. |
| `public static double AngleBetweenDegrees(Quaternion a, Quaternion b)` | The rotation angle between two orientations in degrees, sign-invariant. Computed from the relative quaternion as `2 atan2(\|v\|, \|w\|)` in double precision, which is well conditioned near zero (unlike `acos` of the dot product). |
| `public static double AngleBetweenRadians(Quaternion a, Quaternion b)` | The sign-invariant angle between two orientations in radians. |

### `QuaternionSignContinuity`

Makes the local rotations of a pose sequence sign-continuous: for every joint, consecutive frames are compared and the later quaternion is negated when its dot product with the predecessor is negative. The first frame's sign is kept. `q` and `-q` are the same rotation, but consecutive frames must take the shorter arc for per-component interpolation and naive players (MATH sections 2.3 and 8.2).

```csharp
public static class VrmSomaRetarget.Canonical.QuaternionSignContinuity
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> Apply(IReadOnlyList<Pose> poses)` | Returns a copy of `poses` in which, for every joint and frame `t > 0`, `dot(q_t, q_{t-1}) >= 0`; the first frame keeps its sign. Rotations are normalized. The input poses are not modified. |
| `public static int CountSignFlips(IReadOnlyList<Pose> poses)` | Counts adjacent frame pairs whose quaternion dot product is negative, over all joints. |

### `SimdQuaternionMath`

Portable SIMD-accelerated batch quaternion and vector operations built on `Vector`1`, `Quaternion`, and `Vector3`/`Vector4` (`netstandard2.1` and `net10.0`, zero extra dependencies, zero heap allocations).

**Usage**

```csharp
using VrmSomaRetarget.Canonical;

Span<Quaternion> blended = stackalloc Quaternion[poseA.JointCount];
SimdQuaternionMath.SlerpBatch(poseA.LocalRotations, poseB.LocalRotations, 0.37f, blended);

// Inspect portable SIMD capabilities on the current CPU/runtime:
Console.WriteLine($"SIMD accelerated={SimdQuaternionMath.IsHardwareAccelerated}, width={SimdQuaternionMath.SimdWidth}");
```

```csharp
public static class VrmSomaRetarget.Canonical.SimdQuaternionMath
```

| Member | Summary |
| --- | --- |
| `public static bool IsHardwareAccelerated { get; }` | Whether `Vector`1` operations are hardware-accelerated on the current CPU/runtime. |
| `public static int SimdWidth { get; }` | Number of single-precision floats processed per portable `Vector`1` lane. |
| `public static void AlignSignBatch(ReadOnlySpan<Quaternion> source, ReadOnlySpan<Quaternion> reference, Span<Quaternion> destination)` | Aligns each quaternion in `source` to the hemisphere of `reference` (`dot < 0 ? -q : q`) into `destination` using 128-bit AoS `Quaternion.Dot(System.Numerics.Quaternion,System.Numerics.Quaternion)` SIMD intrinsics. Bit-identical to `QuaternionMath.AlignSign(System.Numerics.Quaternion,System.Numerics.Quaternion)`. |
| `public static void DeltaBatch(ReadOnlySpan<Quaternion> world, ReadOnlySpan<Quaternion> restWorld, Span<Quaternion> destination)` | Computes the normalized world-space orientation delta `world[i] * conj(restWorld[i])` for each element into `destination` using 128-bit AoS SIMD intrinsics (within 5e-7 component tolerance of double-precision `QuaternionMath.Delta(System.Numerics.Quaternion,System.Numerics.Quaternion)`). |
| `public static void MultiplyBatch(ReadOnlySpan<Quaternion> a, ReadOnlySpan<Quaternion> b, Span<Quaternion> destination)` | Computes the normalized Hamilton product `a[i] * b[i]` for each element into `destination` using 128-bit AoS `Quaternion.Multiply(System.Numerics.Quaternion,System.Numerics.Quaternion)` SIMD intrinsics (within 5e-7 component tolerance of double-precision `QuaternionMath.Multiply(System.Numerics.Quaternion,System.Numerics.Quaternion)`). |
| `public static void NormalizeBatch(ReadOnlySpan<Quaternion> source, Span<Quaternion> destination)` | Normalizes every quaternion in `source` into `destination`; any quaternion with squared length below `1e-12` becomes `Quaternion.Identity`. Bit-identical to `QuaternionMath.Normalize(System.Numerics.Quaternion)`. |
| `public static void RelativeBatch(ReadOnlySpan<Quaternion> parentWorld, ReadOnlySpan<Quaternion> childWorld, Span<Quaternion> destination)` | Computes the normalized relative rotation `conj(parentWorld[i]) * childWorld[i]` for each element into `destination` using 128-bit AoS SIMD intrinsics (within 5e-7 component tolerance of double-precision `QuaternionMath.Multiply(Conjugate(parent), child)`). |
| `public static void RotateBatch(ReadOnlySpan<Vector3> vectors, ReadOnlySpan<Quaternion> rotations, Span<Vector3> destination)` | Rotates every vector in `vectors` by the matching unit quaternion in `rotations` into `destination` using 128-bit AoS `Vector3.Transform(System.Numerics.Vector3,System.Numerics.Quaternion)` SIMD intrinsics. |
| `public static void SlerpBatch(ReadOnlySpan<Quaternion> a, ReadOnlySpan<Quaternion> b, float t, Span<Quaternion> destination)` | Computes shortest-arc spherical linear interpolation between `a` and `b` at fraction `t` into `destination`. Uses a cancellation-free `2 * asin(\|a - b\| / 2)` Chebyshev minimax formulation in portable `Vector`1` SIMD (max error < 2e-5 degrees vs double-precision scalar slerp across `[0, 180]` degrees). |

### `Skeleton`

A canonical skeleton: a `SkeletonDefinition` plus the forward-kinematics helpers that turn a `Pose` into world joint transforms and joint positions.

```csharp
public sealed class VrmSomaRetarget.Canonical.Skeleton
```

| Member | Summary |
| --- | --- |
| `public Skeleton(SkeletonDefinition definition)` |  |
| `public IReadOnlyList<Quaternion> RestWorldRotations { get; }` | Rest world orientation `O` of every joint, in model space. |
| `public IReadOnlyList<Vector3> RestPositions { get; }` | Rest world position `P_rest` of every joint, in model space, metres. |
| `public SkeletonDefinition Definition { get; }` | The immutable definition this skeleton was built from. |
| `public float HipHeight { get; }` | Rest height of the hips above the ground plane, metres (the root's rest Y). |
| `public int Count { get; }` | Number of joints. |
| `public int RootIndex { get; }` | Index of the root joint (Hips). |
| `public HumanoidJoint SemanticOf(int joint)` | The semantic of a joint by index. |
| `public IReadOnlyList<int> AncestorsOf(int joint)` | The ancestor chain of a joint, nearest ancestor first, excluding the joint itself. |
| `public Matrix4x4[] WorldTransforms(Pose pose)` | World transforms (rotation + translation, no scale) of every joint for a pose. |
| `public Pose LocalFromWorld(Quaternion[] worldRotations, Vector3 rootTranslation)` | The local rotations of a pose from its world orientations: `A(b) = W_m(p)^T W_m(b)` (root: `A(root) = W_m(root)`, equation E25). |
| `public Pose PoseFromNormalizedRotations(IReadOnlyDictionary<HumanoidJoint, Quaternion> normalizedRotations, Vector3? rootTranslation = null)` | Builds a pose from rest-normalized local rotations `N` (equation E8): each joint's rotation relative to its own rest orientation is `normalizedRotations`, and the local rotation is `A(b) = O(p)^T N(b) O(b)`. Joints absent from the map are held at rest (`N = I`). A convenient way to author a test pose without touching each rig's rest orientations. |
| `public Pose RestPose()` | The rest pose: rest local rotations and the rest root position. |
| `public Quaternion RestLocalRotation(int joint)` | Rest rotation of a joint local to its parent's rest frame. |
| `public Quaternion RestWorldRotation(int joint)` | Rest world orientation of a joint. |
| `public Quaternion[] ForwardKinematics(Pose pose, out Vector3[] positions)` | Evaluates the pose: world orientations `W_m` (E16) and joint positions `P` (E17) in model space. |
| `public Quaternion[] WorldDeltas(Pose pose)` | World-space orientation deltas `Delta(b) = W_m(b) O(b)^T` of every joint (E18). |
| `public Quaternion[] WorldRotations(Pose pose)` | World orientations `W_m` of every joint for a pose (E16). |
| `public Vector3 RestLocalPosition(int joint)` | Rest translation of a joint local to its parent's rest frame, metres. |
| `public Vector3 RestPosition(int joint)` | Rest world position of a joint, metres. |
| `public Vector3[] JointPositions(Pose pose)` | Joint positions in model space, metres, for a pose (E17). |
| `public bool Has(HumanoidJoint joint)` | Whether the skeleton has a joint with the given semantics. |
| `public float BoneLength(int joint)` | Rest distance in metres between a parent joint and a child joint. |
| `public float BoneLength(int parent, int child)` | Rest distance in metres between a joint and its parent (0 for the root). |
| `public float LimbLengthRatio(Skeleton other, HumanoidJoint joint)` | The ratio of this rig's parent-to-joint rest bone length to the same joint's rest bone length on `other` (target length / other length). Exposed for per-limb proportion compensation; the v0.1 retarget core uses only the hip-height ratio. |
| `public float LimbLengthRatio(Skeleton other, int joint)` | Limb length ratio by joint semantics. |
| `public int IndexOf(HumanoidJoint joint)` | The index of a joint by semantics, or -1 when the skeleton has no such joint. |
| `public int ParentOf(HumanoidJoint joint)` | The parent index of a joint, or -1 for the root. |
| `public int ParentOf(int joint)` | The index of a joint's parent by semantic, or -1 for the root or an absent parent. |

### `SkeletonDefinition`

The immutable description of a canonical skeleton: joint semantics, parent indices and rest transforms. It is a description of a rig, not the rig's runtime state (see `Pose`).

```csharp
public sealed class VrmSomaRetarget.Canonical.SkeletonDefinition
```

| Member | Summary |
| --- | --- |
| `public SkeletonDefinition(string name, IReadOnlyList<JointDefinition> joints, int rootIndex, float height)` |  |
| `public IReadOnlyList<JointDefinition> Joints { get; }` | The joints, ordered parents-before-children. |
| `public float Height { get; }` | Rest-pose height in metres (informative). |
| `public int RootIndex { get; }` | Index of the root joint (Hips). |
| `public string Name { get; }` | Informative name of the rig, e.g. `humanis-default` or `SOMA-30`. |

## `VrmSomaRetarget.Clips`

### `ClipCapture`

A frame to render and inspect.

```csharp
public sealed class VrmSomaRetarget.Clips.ClipCapture : IEquatable<ClipCapture>
```

| Member | Summary |
| --- | --- |
| `public ClipCapture(string Name, int Frame)` | A frame to render and inspect. |
| `public int Frame { get; init; }` |  |
| `public string Name { get; init; }` |  |
| `public bool Equals(ClipCapture? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(ClipCapture? left, ClipCapture? right)` |  |
| `public static bool op_Inequality(ClipCapture? left, ClipCapture? right)` |  |
| `public void Deconstruct(out string Name, out int Frame)` |  |

### `ClipKeyframe`

One keyframe of the source clip: a full rest-normalised rotation set plus a root offset.

```csharp
public sealed class VrmSomaRetarget.Clips.ClipKeyframe : IEquatable<ClipKeyframe>
```

| Member | Summary |
| --- | --- |
| `public ClipKeyframe(int Frame, IReadOnlyDictionary<HumanoidJoint, Quaternion> Rotations, Vector3 RootOffset)` | One keyframe of the source clip: a full rest-normalised rotation set plus a root offset. |
| `public IReadOnlyDictionary<HumanoidJoint, Quaternion> Rotations { get; init; }` |  |
| `public Vector3 RootOffset { get; init; }` |  |
| `public int Frame { get; init; }` |  |
| `public bool Equals(ClipKeyframe? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(ClipKeyframe? left, ClipKeyframe? right)` |  |
| `public static bool op_Inequality(ClipKeyframe? left, ClipKeyframe? right)` |  |
| `public void Deconstruct(out int Frame, out IReadOnlyDictionary<HumanoidJoint, Quaternion> Rotations, out Vector3 RootOffset)` |  |

### `ClipPhase`

A named frame range of the clip and the contact joints the source intends to keep planted in it.

```csharp
public sealed class VrmSomaRetarget.Clips.ClipPhase : IEquatable<ClipPhase>
```

| Member | Summary |
| --- | --- |
| `public ClipPhase(string Name, int FirstFrame, int LastFrame, IReadOnlyList<string> Planted)` | A named frame range of the clip and the contact joints the source intends to keep planted in it. |
| `public IReadOnlyList<string> Planted { get; init; }` |  |
| `public int FirstFrame { get; init; }` |  |
| `public int LastFrame { get; init; }` |  |
| `public string Name { get; init; }` |  |
| `public bool Equals(ClipPhase? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(ClipPhase? left, ClipPhase? right)` |  |
| `public static bool op_Inequality(ClipPhase? left, ClipPhase? right)` |  |
| `public void Deconstruct(out string Name, out int FirstFrame, out int LastFrame, out IReadOnlyList<string> Planted)` |  |

### `SourceClip`

The synthetic source clip, read from a JSON description: keyframes of rest-normalised rotations on SOMA joints plus a root offset, linearly interpolated in time (slerp for rotations).

**Usage**

```csharp
using VrmSomaRetarget.Clips;

SourceClip source = SourceClip.Load("source-clip-demo.json");
SomaClip clip = source.ToSomaClip();
```

```csharp
public sealed class VrmSomaRetarget.Clips.SourceClip
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<ClipCapture> Captures { get; }` |  |
| `public IReadOnlyList<ClipKeyframe> Keyframes { get; }` |  |
| `public IReadOnlyList<ClipPhase> Phases { get; }` |  |
| `public double DurationSeconds { get; }` |  |
| `public float Fps { get; }` |  |
| `public int FrameCount { get; }` |  |
| `public string Name { get; }` |  |
| `public Pose Sample(int frame, Skeleton soma, Vector3 somaRootRest)` | The SOMA-space pose of `frame`: interpolated rotations plus the root offset. |
| `public SomaClip ToSomaClip()` | Builds the library clip for this source clip: every frame is sampled onto the SOMA skeleton and encoded as a `SomaPose`; the phases and captures become the clip's `SomaClipPhase` and `SomaClipCapture` lists, and the phases' planted joints become per-frame contact labels. |
| `public static SourceClip Load(string path)` |  |

## `VrmSomaRetarget.Collision`

### `CollisionFitOptions`

Fitting parameters of one profile generation run.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionFitOptions
```

| Member | Summary |
| --- | --- |
| `public CollisionFitOptions()` |  |
| `public double BoxPercentile { get; set; }` | Quantile of the projected extent bounded by an oriented box on each principal axis. |
| `public double CapsulePercentile { get; set; }` | Quantile of the radial extent used for a capsule's effective radius (1 = rest-pose maximum). |
| `public float CapsuleMarginM { get; set; }` | Margin added to a capsule's effective (radius + thickness) surface, metres. |
| `public float MinimumHalfExtentM { get; set; }` | Minimum half extent of a fitted box, metres (guards degenerately thin regions). |
| `public float ThicknessM { get; set; }` | Contact offset / thickness recorded on fitted primitives, metres. |
| `public int HullPointCount { get; set; }` | Extreme-point count of an optional convex hull primitive. |

### `CollisionPrimitiveDerivation`

The fit evidence of one primitive: the numbers that make its size auditable.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionPrimitiveDerivation
```

| Member | Summary |
| --- | --- |
| `public CollisionPrimitiveDerivation()` |  |
| `public float CoverEffective { get; set; }` |  |
| `public float CoverRadius { get; set; }` |  |
| `public float FalseCollisionShare { get; set; }` |  |
| `public float FitErrorM { get; set; }` |  |
| `public float MarginM { get; set; }` |  |
| `public float OverCoverMax { get; set; }` |  |
| `public float OverCoverMedian { get; set; }` |  |
| `public float Percentile { get; set; }` |  |
| `public float RadialMax { get; set; }` |  |
| `public float RadialP50 { get; set; }` |  |
| `public float RadialP95 { get; set; }` |  |
| `public float ThicknessM { get; set; }` |  |
| `public float UnderCoverMaxM { get; set; }` |  |
| `public float[] TBinsWorst { get; set; }` |  |
| `public int DominantVertices { get; set; }` |  |
| `public int FalseCollisionVertices { get; set; }` |  |
| `public string? Note { get; set; }` |  |

### `CollisionPrimitiveGeometry`

Distance and containment math for the collision primitives. Every primitive is closed: a point is inside or outside, so the signed distance is negative inside and positive outside.

```csharp
public static class VrmSomaRetarget.Collision.CollisionPrimitiveGeometry
```

| Member | Summary |
| --- | --- |
| `public static Quaternion ToQuaternion(float[]? values)` | Converts a 4-number array (x, y, z, w) to a quaternion. |
| `public static Vector3 InverseRotate(Quaternion rotation, Vector3 point)` | Rotates a point by the inverse of a unit quaternion. |
| `public static Vector3 ToVector3(IReadOnlyList<float> values, int index)` | Converts a 3-number array to a vector. |
| `public static Vector3 ToVector3(float[]? values)` | Converts one index row of a 3-number array to a vector. |
| `public static float BoxSignedDistance(Vector3 point, Vector3 halfExtents)` | Signed distance to a box centred at the origin with the given half extents (negative inside). |
| `public static float CapsuleSignedDistance(Vector3 point, Vector3 head, Vector3 tail, float radius, out float t)` | Signed distance to a capsule in its own space: distance to the axis minus the radius (negative inside). |
| `public static float ConvexHullSignedDistance(IReadOnlyList<float[]> vertices, Vector3 point)` | Signed distance to the convex hull of a point set: outside distance is the smallest distance to a supporting plane, negative when the point is inside every supporting plane. Only the supporting planes (every triple with all points on one side) are needed to test containment of a convex hull. |
| `public static float PointSegmentDistance(Vector3 point, Vector3 a, Vector3 b, out float t)` | Distance from a point to the segment a-b, plus the clamped parameter t along it. |
| `public static float Quantile(IReadOnlyList<float> sorted, double quantile)` | Returns the sorted value at `quantile` (0..1) of a list, linear interpolation. |
| `public static float SignedDistance(CollisionProfilePrimitive primitive, Vector3 point, bool effective)` | Signed distance to a primitive, evaluated in the bone-local frame the primitive is expressed in. `effective` adds the collider thickness to the surface (the surface the cloth solver collides against). |
| `public static void CapsuleEndpoints(CollisionProfilePrimitive primitive, out Vector3 head, out Vector3 tail)` | Applies the capsule head fraction: the effective head is lerp(head, tail, headFraction). |

### `CollisionProfileCharacter`

Identity of the character the profile belongs to.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionProfileCharacter
```

| Member | Summary |
| --- | --- |
| `public CollisionProfileCharacter()` |  |
| `public CollisionProfileMesh Mesh { get; set; }` |  |
| `public string Fixture { get; set; }` |  |
| `public string Source { get; set; }` |  |

### `CollisionProfileCoordinates`

The glTF (VRM model space, right-handed) to Unity (left-handed, x -> -x) coordinate convention for a bone-local collision primitive: a position converts with (-x, y, z) and a rotation quaternion (x, y, z, w) with (x, -y, -z, w) - conjugation by the mirror diag(-1, 1, 1). The Unity editor loader mirrors these two formulas without referencing this library, and the tests check that a converted rotation maps a converted vector to the converted result (the reflection cancels in a bone-local frame).

```csharp
public static class VrmSomaRetarget.Collision.CollisionProfileCoordinates
```

| Member | Summary |
| --- | --- |
| `public static Quaternion ToUnityRotation(Quaternion gltf)` | Converts a glTF quaternion to the Unity quaternion of the same rotation. |
| `public static Vector3 ToUnityPosition(Vector3 gltf)` | Converts a glTF model-space or bone-local position to Unity space. |

### `CollisionProfileCoverage`

Summary of rest-pose vertex coverage by the profile.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionProfileCoverage
```

| Member | Summary |
| --- | --- |
| `public CollisionProfileCoverage()` |  |
| `public List<CollisionRegionCoverage> ByRegion { get; set; }` |  |
| `public int InsideEffective { get; set; }` |  |
| `public int InsideRadius { get; set; }` |  |
| `public int ProxiedVertices { get; set; }` |  |

### `CollisionProfileDocument`

One character collision profile document (schema `CollisionProfileSchema.Version`).

**Usage**

```csharp
using VrmSomaRetarget.Collision;

CollisionProfileDocument profile = CollisionProfileDocument.Load("humanis-default.profile.json");
CollisionProfilePrimitive? thigh = profile.FindPrimitive("leftUpperLeg");
```

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionProfileDocument
```

| Member | Summary |
| --- | --- |
| `public CollisionProfileDocument()` |  |
| `public CollisionProfileCharacter Character { get; set; }` |  |
| `public CollisionProfileCoverage Coverage { get; set; }` |  |
| `public List<CollisionProfilePrimitive> Primitives { get; set; }` |  |
| `public string Frame { get; set; }` |  |
| `public string Humanoid { get; set; }` |  |
| `public string Schema { get; set; }` |  |
| `public string Units { get; set; }` |  |
| `public CollisionProfilePrimitive? FindPrimitive(string id)` | Returns the first primitive whose id or region matches the token, or null. |
| `public bool IsSelected(CollisionProfilePrimitive primitive, string selection)` | True when the primitive id is selected by a comma-separated selection (id, region or "all"). |
| `public static CollisionProfileDocument FromJson(string json)` | Reads and validates a profile JSON string. |
| `public static CollisionProfileDocument Load(string path)` | Reads and validates a profile file. |
| `public string ToJson()` | Serialises the profile to indented JSON. |
| `public void Save(string path)` | Writes the profile JSON to a file with a trailing newline. |
| `public void Validate()` | Throws `InvalidOperationException` when the document breaks the schema. |

### `CollisionProfileFitter`

Rest-pose vertex-cloud fitting: capsules, oriented boxes and optional convex hulls.

```csharp
public static class VrmSomaRetarget.Collision.CollisionProfileFitter
```

| Member | Summary |
| --- | --- |
| `public static CollisionProfilePrimitive FitBox(string id, string region, string bone, IReadOnlyList<Vector3> verticesLocal, CollisionFitOptions options, string? note = null)` | Fits an oriented box to a vertex cloud in the bone's local rest frame: the orientation is the principal-axis frame of the cloud, the centre is the midpoint of each axis' bounded projection, and the half extents bound `CollisionFitOptions.BoxPercentile` of the cloud per axis. The box is symmetric about its centre; thickness expands the collision surface without changing the geometric half extents. |
| `public static CollisionProfilePrimitive FitCapsule(string id, string region, string bone, string? tailBone, IReadOnlyList<Vector3> verticesLocal, Vector3 headLocal, Vector3 tailLocal, float headFraction, CollisionFitOptions options)` | Fits a capsule on the bone segment `headLocal` -> `tailLocal` (both in the bone's local rest frame) from the dominant-weight vertices of that bone. The effective surface (radius + thickness) covers `CollisionFitOptions.CapsulePercentile` of the vertices' radial extent plus the margin; radial statistics are recorded against the full bone segment so they compare with the rig's limb mesh extents. |
| `public static CollisionProfilePrimitive FitConvexHull(string id, string region, string bone, IReadOnlyList<Vector3> verticesLocal, CollisionFitOptions options, string? note = null)` | Optional convex hull primitive: the farthest-point sample of the cloud (extreme points), stored as hull vertices. Containment uses the supporting planes of the hull. |
| `public static void EvaluateCoverage(CollisionProfilePrimitive primitive, IReadOnlyList<Vector3> verticesLocal, out float coverRadius, out float coverEffective, out float overCoverMedian, out float overCoverMax, out float fitError)` | Coverage and fitting error of one primitive over a bone-local vertex cloud. |

### `CollisionProfileMesh`

The mesh the profile was fitted to, recorded so a change to the mesh is visible.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionProfileMesh
```

| Member | Summary |
| --- | --- |
| `public CollisionProfileMesh()` |  |
| `public float WeldCellM { get; set; }` |  |
| `public int SkirtTrianglesRemoved { get; set; }` |  |
| `public int Triangles { get; set; }` |  |
| `public int Vertices { get; set; }` |  |
| `public string Sha256 { get; set; }` |  |

### `CollisionProfilePrimitive`

One closed collision primitive expressed in the local rest frame of its humanoid bone.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionProfilePrimitive
```

| Member | Summary |
| --- | --- |
| `public CollisionProfilePrimitive()` |  |
| `public CollisionPrimitiveDerivation Derivation { get; set; }` |  |
| `public List<float[]>? ConvexHullVertices { get; set; }` |  |
| `public float HeadFraction { get; set; }` |  |
| `public float Radius { get; set; }` |  |
| `public float Thickness { get; set; }` |  |
| `public float[]? Head { get; set; }` |  |
| `public float[]? LocalCenter { get; set; }` |  |
| `public float[]? LocalHalfExtents { get; set; }` |  |
| `public float[]? LocalRotation { get; set; }` |  |
| `public float[]? Tail { get; set; }` |  |
| `public string Bone { get; set; }` |  |
| `public string Id { get; set; }` |  |
| `public string Kind { get; set; }` |  |
| `public string Region { get; set; }` |  |
| `public string? TailBone { get; set; }` |  |

### `CollisionProfileSchema`

Constants of the character collision profile format (schema version 1).

```csharp
public static class VrmSomaRetarget.Collision.CollisionProfileSchema
```

| Member | Summary |
| --- | --- |
| `public const string BoxKind = "box"` |  |
| `public const string CapsuleKind = "capsule"` |  |
| `public const string ConvexHullKind = "convexHull"` |  |
| `public const string Frame = "bone-local rest; glTF right-handed, +Y up, +Z forward"` |  |
| `public const string HumanoidConvention = "VRMC_vrm humanBones keys (hips, spine, chest, upperChest, leftUpperArm, leftLowerArm, leftUpperLeg, leftLowerLeg, ...)"` |  |
| `public const string Units = "m"` |  |
| `public const string Version = "character-collision-profile/1"` |  |

### `CollisionRegionCoverage`

Coverage of one body region by the profile primitives.

```csharp
public sealed class VrmSomaRetarget.Collision.CollisionRegionCoverage
```

| Member | Summary |
| --- | --- |
| `public CollisionRegionCoverage()` |  |
| `public float FitErrorM { get; set; }` |  |
| `public int InsideEffective { get; set; }` |  |
| `public int InsideRadius { get; set; }` |  |
| `public int Vertices { get; set; }` |  |
| `public string Region { get; set; }` |  |

### `EnvironmentObstacle`

Minimal host-supplied description of an environment obstacle (floor plane, table/wall box, or rail/column capsule) expressed in canonical right-handed glTF world space (`+Y` up, `+Z` forward, metres).

```csharp
public sealed class VrmSomaRetarget.Collision.EnvironmentObstacle
```

| Member | Summary |
| --- | --- |
| `public EnvironmentObstacle()` |  |
| `public EnvironmentObstacleKind Kind { get; init; }` | Primitive shape kind. |
| `public Quaternion Rotation { get; init; }` | World-space orientation quaternion (used by `EnvironmentObstacleKind.Box`). |
| `public Vector3 Center { get; init; }` | Primary spatial anchor in world metres: plane origin for `EnvironmentObstacleKind.Plane`, box center for `EnvironmentObstacleKind.Box`, or segment start point A for `EnvironmentObstacleKind.Capsule`. |
| `public Vector3 SecondaryPoint { get; init; }` | Secondary vector in world metres: outward unit normal for `EnvironmentObstacleKind.Plane`, positive half extents for `EnvironmentObstacleKind.Box`, or segment end point B for `EnvironmentObstacleKind.Capsule`. |
| `public bool Enabled { get; init; }` | When `false`, the obstacle is ignored by collision awareness. Defaults to `true`. |
| `public bool IsFloor { get; init; }` | Marks this obstacle as a ground/floor surface so collision awareness can defer leg/foot contact handling to `FootContactSolver` when floor-contact cooperation is enabled. |
| `public float MarginMetres { get; init; }` | Extra clearance buffer added outside the obstacle surface, in metres (`>= 0`). Defaults to `0`. |
| `public float Radius { get; init; }` | Capsule radius in metres (used by `EnvironmentObstacleKind.Capsule`). |
| `public string Id { get; init; }` | Optional identifier used in diagnostics (e.g. `"table_top"`, `"wall_north"`). |
| `public float EvaluateCapsule(Vector3 pointA, Vector3 pointB, float capsuleRadius, out Vector3 deepestPoint, out Vector3 outwardNormal)` | Evaluates the minimum signed distance from a world-space capsule segment (`pointA`, `pointB`, `capsuleRadius`) to this obstacle, returning the deepest point on the segment and the unit outward push normal. Negative values indicate penetration. Allocates zero memory. |
| `public float EvaluatePoint(Vector3 worldPoint, out Vector3 outwardNormal)` | Evaluates the signed distance from `worldPoint` to the obstacle's effective surface (expanded by `EnvironmentObstacle.MarginMetres`) and returns the unit outward push normal. A negative value indicates penetration by `-distance` metres. Allocates zero memory. |
| `public float EvaluateSphere(Vector3 worldCenter, float sphereRadius, out Vector3 outwardNormal)` | Evaluates the signed distance from a sphere (`worldCenter`, `sphereRadius`) to this obstacle and returns the unit outward push normal. Negative values indicate penetration. Allocates zero memory. |
| `public static EnvironmentObstacle Box(Vector3 center, Vector3 halfExtents, Quaternion? rotation = null, string? id = null, float marginMetres = 0f)` | Creates an oriented bounding box (OBB) obstacle (e.g. a table, chair, desk, or wall). |
| `public static EnvironmentObstacle Capsule(Vector3 pointA, Vector3 pointB, float radius, string? id = null, float marginMetres = 0f)` | Creates a world-space capsule obstacle (e.g. a railing, pillar, or armrest bar). |
| `public static EnvironmentObstacle Floor(float heightY = 0f, string? id = null, float marginMetres = 0f)` | Creates an upward-facing ground plane at `y = heightY` with `EnvironmentObstacle.IsFloor` set to `true`. |
| `public static EnvironmentObstacle FromJson(string json)` | Deserializes and validates an `EnvironmentObstacle` from JSON created by `EnvironmentObstacle.ToJson`. |
| `public static EnvironmentObstacle Plane(Vector3 point, Vector3 normal, string? id = null, float marginMetres = 0f, bool isFloor = false)` | Creates a half-space plane obstacle whose interior lies on the negative side of `normal`. |
| `public string ToJson()` | Serializes this obstacle to indented JSON so environment layouts can be persisted or shared. |
| `public void Validate()` | Validates all geometry parameters and throws `ArgumentOutOfRangeException` on invalid values. |

### `EnvironmentObstacleKind`

Geometric primitive shape of a world-space `EnvironmentObstacle`.

```csharp
public enum VrmSomaRetarget.Collision.EnvironmentObstacleKind
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Plane` | `0` | Infinite solid half-space bounded by a plane (`EnvironmentObstacle.Center` + outward unit `EnvironmentObstacle.SecondaryPoint`). |
| `Box` | `1` | Oriented bounding box (OBB) defined by `EnvironmentObstacle.Center`, half extents (`EnvironmentObstacle.SecondaryPoint`), and world `EnvironmentObstacle.Rotation`. |
| `Capsule` | `2` | World-space capsule defined by segment endpoints `EnvironmentObstacle.Center` and `EnvironmentObstacle.SecondaryPoint` and `EnvironmentObstacle.Radius`. |

## `VrmSomaRetarget.Custom`

### `AutoBoneMapper`

Infers a `CustomSkeletonMapping` automatically from an arbitrary skeleton's bone names, parent hierarchy, and rest-pose geometry, reporting per-joint confidences and leaving ambiguous or low-confidence joints unmapped rather than guessing silently.

**Usage**

```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Mapping;

var inferred = AutoBoneMapper.Infer(customSkeleton);
foreach (var match in inferred.Matches.Values)
    Console.WriteLine($"{match.Joint} <- {match.BoneName} ({match.Confidence:F2}, {match.Source})");

// Recover any ambiguous or missing joint with a manual BoneMappingOverride:
var mapping = inferred.WithManualOverride(manualFix, out var ovDiags, customSkeleton);
var rig = CustomSkeletonAdapter.BuildRig(customSkeleton, mapping);
```

```csharp
public static class VrmSomaRetarget.Custom.AutoBoneMapper
```

| Member | Summary |
| --- | --- |
| `public static AutoBoneMappingResult Infer(CustomSkeletonInput skeleton, AutoBoneMappingOptions? options = null)` | Infers a canonical humanoid mapping for `skeleton` using name normalization and synonym heuristics combined with hierarchy and rest-pose geometric cues. |
| `public static AutoBoneMappingResult InferFromBvh(BvhDocument document, AutoBoneMappingOptions? options = null)` | Converts a parsed `BvhDocument` hierarchy into a `CustomSkeletonInput` and runs `AutoBoneMapper.Infer(VrmSomaRetarget.Custom.CustomSkeletonInput,VrmSomaRetarget.Custom.AutoBoneMappingOptions)` on it. |
| `public static AutoBoneMappingResult InferFromMixamo(MixamoSkeletonInput skeleton, AutoBoneMappingOptions? options = null)` | Converts a `MixamoSkeletonInput` into a `CustomSkeletonInput` and runs `AutoBoneMapper.Infer(VrmSomaRetarget.Custom.CustomSkeletonInput,VrmSomaRetarget.Custom.AutoBoneMappingOptions)` on it. |

### `AutoBoneMappingOptions`

Configuration options for `AutoBoneMapper.Infer(VrmSomaRetarget.Custom.CustomSkeletonInput,VrmSomaRetarget.Custom.AutoBoneMappingOptions)`.

```csharp
public sealed class VrmSomaRetarget.Custom.AutoBoneMappingOptions
```

| Member | Summary |
| --- | --- |
| `public AutoBoneMappingOptions()` |  |
| `public CustomCoordinateSpace? CoordinateSpace { get; init; }` | Optional explicit coordinate-space convention. When `null` (default), detects mirrored left/right X handedness (`CustomCoordinateSpace.LeftHandedYUpZForward`) when side-named bones consistently place Left on `-X` and Right on `+X`, otherwise defaults to `CustomCoordinateSpace.RightHandedYUpZForward`. |
| `public bool NormalizeRestPose { get; init; }` | Propagated to the resulting `CustomSkeletonMapping.NormalizeRestPose`. Default: `true`. |
| `public bool UseHierarchyAndRestPoseCues { get; init; }` | When `true` (default), uses hierarchy and rest-pose geometric cues (hips branching node, symmetric limb chains, limb lengths, and X-sign side disambiguation) alongside name heuristics. |
| `public float AmbiguityMargin { get; init; }` | Minimum score separation required between the top two distinct candidate bones for a joint. When two candidates both pass `AutoBoneMappingOptions.MinimumConfidence` within this margin, the joint is left unmapped and emits `DiagnosticCodes.AutoMapAmbiguousJoint`. Default: `0.08`. |
| `public float MinimumConfidence { get; init; }` | Minimum confidence in `[0, 1]` required to accept an inferred joint binding. Candidates below this threshold are left unmapped and emit `DiagnosticCodes.AutoMapLowConfidence`. Default: `0.50`. |
| `public float RestPoseThresholdDegrees { get; init; }` | Propagated to `CustomSkeletonMapping.RestPoseThresholdDegrees`. Default: `10.0`. |
| `public float? UnitScale { get; init; }` | Optional explicit unit scale converting source positions to metres. When `null` (default), auto-detects centimetres (`0.01`) when raw rest hip height exceeds `10` units and metres (`1.0`) otherwise. |
| `public static AutoBoneMappingOptions Default { get; }` | Default automatic bone-mapping options. |

### `AutoBoneMappingResult`

Inspectable, serialisable outcome of `AutoBoneMapper.Infer(VrmSomaRetarget.Custom.CustomSkeletonInput,VrmSomaRetarget.Custom.AutoBoneMappingOptions)`: holds the generated `CustomSkeletonMapping`, per-joint confidences and explanations, ambiguous or missing required joints, and diagnostics. Feed into `CustomSkeletonAdapter.BuildRig(VrmSomaRetarget.Custom.CustomSkeletonInput,VrmSomaRetarget.Custom.CustomSkeletonMapping,VrmSomaRetarget.Mapping.BoneMappingOverride)` or apply a manual `BoneMappingOverride` via `AutoBoneMappingResult.WithManualOverride(VrmSomaRetarget.Mapping.BoneMappingOverride,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.Diagnostic}@,VrmSomaRetarget.Custom.CustomSkeletonInput)` to recover from any ambiguous or incorrect inference.

```csharp
public sealed class VrmSomaRetarget.Custom.AutoBoneMappingResult
```

| Member | Summary |
| --- | --- |
| `public CustomCoordinateSpace DetectedCoordinateSpace { get; }` | Detected or configured coordinate space of the source skeleton. |
| `public CustomSkeletonMapping Mapping { get; }` | Generated `CustomSkeletonMapping` ready to inspect, serialize, override, or pass to `CustomSkeletonAdapter`. |
| `public IReadOnlyDictionary<HumanoidJoint, InferredBoneMatch> Matches { get; }` | Per-joint inferred matches with confidence scores, sources, and reasons. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Diagnostics recorded during inference (ambiguities, low confidence, missing required joints, mirrored handedness). |
| `public IReadOnlyList<HumanoidJoint> AmbiguousJoints { get; }` | Canonical joints left unmapped because multiple candidate bones tied within `AutoBoneMappingOptions.AmbiguityMargin`. |
| `public IReadOnlyList<HumanoidJoint> MissingRequiredJoints { get; }` | Required humanoid joints that could not be inferred automatically. |
| `public IReadOnlyList<string> UnmappedBones { get; }` | Source skeleton bones not assigned to any canonical joint. |
| `public bool IsComplete { get; }` | True when all 15 required humanoid joints were inferred with zero error diagnostics. |
| `public float DetectedUnitScale { get; }` | Detected or configured scale converting source coordinates to metres. |
| `public BoneMappingOverride ToOverride()` | Exports the inferred bone bindings as a versioned `BoneMappingOverride` (`bone-mapping-override/1`). |
| `public CustomSkeletonMapping WithManualOverride(BoneMappingOverride manualOverride, out IReadOnlyList<Diagnostic> diagnostics, CustomSkeletonInput? skeleton = null)` | Applies a manual `BoneMappingOverride` on top of `AutoBoneMappingResult.Mapping` to fix any ambiguous, missing, or misinferred joint. |
| `public string ToJson()` | Serializes the inferred `AutoBoneMappingResult.Mapping` using the versioned `custom-skeleton-mapping/1` JSON schema. |

### `AutoBoneMappingSource`

Evidence source used by `AutoBoneMapper` to infer a bone-to-joint binding.

```csharp
public enum VrmSomaRetarget.Custom.AutoBoneMappingSource
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `NameExact` | `0` | Exact match against canonical VRM, Mixamo, BVH, or SOMA bone names. |
| `NameHeuristic` | `1` | Normalized prefix/separator and synonym token match (e.g. Bip01, DEF-, thigh/calf/forearm). |
| `HierarchyAndRestPose` | `2` | Inferred purely from skeleton topology and rest-pose geometry (hips root, limb chains, X side). |
| `Combined` | `3` | Supported by both name matching and hierarchy/rest-pose verification. |

### `CustomBoneDefinition`

Rest-pose definition of one bone in a user-supplied custom skeleton hierarchy.

```csharp
public sealed class VrmSomaRetarget.Custom.CustomBoneDefinition
```

| Member | Summary |
| --- | --- |
| `public CustomBoneDefinition()` |  |
| `public Quaternion LocalRestRotation { get; init; }` | Rest local rotation relative to `CustomBoneDefinition.ParentName` (unit quaternion). |
| `public Vector3 LocalRestPosition { get; init; }` | Rest local position relative to `CustomBoneDefinition.ParentName`, in the source skeleton's units. |
| `public string Name { get; init; }` | Exact bone name in the source skeleton (unique within the skeleton). |
| `public string? ParentName { get; init; }` | Parent bone name, or `null` / empty for a root node. |

### `CustomCoordinateSpace`

Coordinate-system convention of an arbitrary source skeleton passed to `CustomSkeletonAdapter`.

```csharp
public enum VrmSomaRetarget.Custom.CustomCoordinateSpace
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `RightHandedYUpZForward` | `0` | Right-handed, +Y up, +Z forward (canonical glTF 2.0 / VRM 1.0 / SOMA space). |
| `RightHandedYUpNegZForward` | `1` | Right-handed, +Y up, -Z forward; rotated 180 degrees about +Y at root nodes. |
| `LeftHandedYUpZForward` | `2` | Left-handed, +Y up, +Z forward (Unity space); converted by X-mirror conjugation. |

### `CustomRootMotionMode`

How hips translation on a `CustomSkeletonPose` is interpreted.

```csharp
public enum VrmSomaRetarget.Custom.CustomRootMotionMode
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `HipsAbsolute` | `0` | Full hips position in the parent bone's frame (or character root frame when hips is root). |
| `HipsDeltaFromRest` | `1` | Translation offset added to the hips rest position. |
| `InPlace` | `2` | Locks horizontal X/Z to rest hips while preserving vertical Y motion. |

### `CustomSkeletonAdapter`

Validates user-supplied `CustomSkeletonMapping`s against arbitrary `CustomSkeletonInput` hierarchies, builds canonical `Skeleton`s (with coordinate/unit conversion, intermediate node folding, and T-pose limb normalization), and decodes / retargets poses and clips through `RetargetCore`.

**Usage**

```csharp
using VrmSomaRetarget.Custom;
using VrmSomaRetarget.Vrm;

var mapping = CustomSkeletonMapping.ReadFile("fixtures/custom/synthetic-stylized-biped.mapping.json", out var mapDiags)!;
var clip = CustomSkeletonClip.FromJson(File.ReadAllText("fixtures/custom/synthetic-stylized-biped.clip.json"), out var clipDiags)!;
var rig = CustomSkeletonAdapter.BuildRig(clip.Skeleton, mapping);
var vrm = VrmAdapter.ReadFile("avatar.vrm").Skeleton!;

var poses = CustomSkeletonAdapter.RetargetClip(rig, clip, vrm, out var diagnostics);
```

```csharp
public static class VrmSomaRetarget.Custom.CustomSkeletonAdapter
```

| Member | Summary |
| --- | --- |
| `public static CustomSkeletonInput CreateSyntheticStylizedBiped(out CustomSkeletonMapping mapping, bool omitLeftHand = false)` | Builds a synthetic non-VRM stylized biped skeleton (arbitrary custom bone names, an unmapped intermediate torso node, no toes/fingers/eyes/jaw, and optionally omitting `LeftHand` as an explicitly absent joint) together with its matching `CustomSkeletonMapping` for testing and documentation. |
| `public static CustomSkeletonRig BuildRig(CustomSkeletonInput skeleton, CustomSkeletonMapping mapping)` | Validates `mapping` against `skeleton`, converts the rest hierarchy into canonical glTF space and metres, folds intervening unmapped bones, optionally normalizes non-T-pose limbs, and returns a `CustomSkeletonRig`. |
| `public static CustomSkeletonRig BuildRig(CustomSkeletonInput skeleton, CustomSkeletonMapping mapping, BoneMappingOverride? mappingOverride)` | Applies an optional manual `BoneMappingOverride` on top of `mapping`, validates against `skeleton`, builds the canonical `Skeleton`, and returns a `CustomSkeletonRig` carrying all override and validation diagnostics. |
| `public static CustomSkeletonValidationResult ValidateMapping(CustomSkeletonMapping mapping, CustomSkeletonInput? skeleton = null)` | Validates `mapping` on its own and, when `skeleton` is provided, checks that every mapped source bone exists in the skeleton, no duplicate bone or canonical target exists, and every required canonical joint is either mapped or explicitly declared absent (with `HumanoidJoint.Hips` always required). |
| `public static IReadOnlyList<Pose> DecodeClip(CustomSkeletonRig rig, CustomSkeletonClip clip, out IReadOnlyList<ClipDiagnostic> diagnostics)` | Decodes every frame of a `CustomSkeletonClip` into sign-continuous canonical poses on `CustomSkeletonRig.Skeleton` with clip-deduplicated diagnostics. |
| `public static IReadOnlyList<Pose> RetargetClip(CustomSkeletonRig rig, CustomSkeletonClip clip, Skeleton target, out IReadOnlyList<ClipDiagnostic> diagnostics)` | Decodes every frame of a `CustomSkeletonClip` and transfers it onto `target` with cross-frame quaternion sign continuity and clip-deduplicated diagnostics. |
| `public static Pose DecodePose(CustomSkeletonRig rig, CustomSkeletonPose pose, out IReadOnlyList<Diagnostic> diagnostics)` | Decodes a single `CustomSkeletonPose` into a canonical `Pose` on `CustomSkeletonRig.Skeleton`. Non-finite or zero-length inputs emit `DiagnosticCodes.CustomNonFinitePose` and return the rig's rest pose instead of crashing. |
| `public static RetargetResult RetargetPose(CustomSkeletonRig rig, CustomSkeletonPose pose, Skeleton target)` | Decodes a `CustomSkeletonPose` into canonical space and transfers it onto `target` via `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)`. |

### `CustomSkeletonClip`

An animation clip on an arbitrary custom skeleton (skeleton rest hierarchy + sampled frames).

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonClip
```

| Member | Summary |
| --- | --- |
| `public CustomSkeletonClip()` |  |
| `public CustomSkeletonInput Skeleton { get; init; }` | Source skeleton rest hierarchy. |
| `public IReadOnlyList<CustomSkeletonPose> Frames { get; init; }` | Sequence of poses in source bone coordinates. |
| `public float Fps { get; init; }` | Sample rate in frames per second. |
| `public string Name { get; init; }` | Clip name. |
| `public static CustomSkeletonClip? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)` | Deserializes a `CustomSkeletonClip` from JSON. Returns `null` with `DiagnosticCodes.CustomMalformedJson` diagnostics on malformed input. |
| `public string ToJson()` | Serializes this clip (skeleton + frames) to deterministic JSON. |

### `CustomSkeletonInput`

Rest hierarchy of an arbitrary source skeleton (bone names, parents, and local rest transforms).

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonInput
```

| Member | Summary |
| --- | --- |
| `public CustomSkeletonInput()` |  |
| `public IReadOnlyList<CustomBoneDefinition> Bones { get; init; }` | All bones in the source skeleton (humanoid and auxiliary/intermediate nodes). |
| `public string Name { get; init; }` | Human-readable skeleton name. |
| `public static CustomSkeletonInput? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)` | Deserializes a `CustomSkeletonInput` from JSON. Returns `null` and records `DiagnosticCodes.CustomMalformedJson` on malformed input without throwing. |
| `public string ToJson()` | Serializes this skeleton input to deterministic, human-readable JSON. |

### `CustomSkeletonMapping`

User-authored mapping from an arbitrary skeleton's bone names to the canonical `HumanoidJoint` vocabulary, with versioned AOT-safe JSON serialization and validation against a `CustomSkeletonInput`.

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonMapping
```

| Member | Summary |
| --- | --- |
| `public const string CurrentSchemaVersion = "custom-skeleton-mapping/1"` | Current JSON schema version string (`"custom-skeleton-mapping/1"`). |
| `public const float DefaultRestPoseThresholdDegrees = 10f` | Default limb rest-pose deviation threshold in degrees above which T-pose normalization triggers. |
| `public CustomSkeletonMapping()` |  |
| `public CustomCoordinateSpace CoordinateSpace { get; init; }` | Coordinate-system convention of the source skeleton. Default: `CustomCoordinateSpace.RightHandedYUpZForward`. |
| `public IReadOnlyCollection<HumanoidJoint> ExplicitlyAbsentJoints { get; init; }` | Canonical joints the author explicitly declares absent on this rig (allowing partial skeletons without failing required-joint validation, except `HumanoidJoint.Hips`). |
| `public IReadOnlyDictionary<string, HumanoidJoint> BoneToJoint { get; init; }` | User-supplied map from source skeleton bone names to canonical `HumanoidJoint` semantics. |
| `public bool CaseSensitive { get; init; }` | Whether source bone name lookup is case-sensitive. Default: `false` (ordinal case-insensitive). |
| `public bool NormalizeRestPose { get; init; }` | When `true` (default), limbs resting more than `CustomSkeletonMapping.RestPoseThresholdDegrees` from T-pose are normalized. |
| `public float RestPoseThresholdDegrees { get; init; }` | Deviation threshold in degrees above which limb T-pose normalization triggers. Default: `10.0`. |
| `public float UnitScale { get; init; }` | Scale factor converting source skeleton positions to metres (e.g. `1.0` for metres, `0.01` for cm). |
| `public static IReadOnlyList<HumanoidJoint> OptionalBodyJoints { get; }` | The 10 optional non-finger body joints (Chest, UpperChest, Neck, face, shoulders, toes). |
| `public static IReadOnlyList<HumanoidJoint> RequiredJoints { get; }` | The 15 standard required humanoid joints (Hips, Spine, Head, 6 arm joints, 6 leg joints). |
| `public string Name { get; init; }` | Human-readable name for this custom mapping profile. |
| `public string SchemaVersion { get; init; }` | Schema version string. Must equal `CustomSkeletonMapping.CurrentSchemaVersion`. |
| `public CustomSkeletonMapping WithOverride(BoneMappingOverride mappingOverride, out IReadOnlyList<Diagnostic> diagnostics, CustomSkeletonInput? skeleton = null)` | Applies a manual `BoneMappingOverride` on top of this mapping (replacing, adding, or marking joints intentionally absent) and returns a new `CustomSkeletonMapping` together with override diagnostics. When `skeleton` is provided, every overridden bone name is verified against `CustomSkeletonInput.Bones`. |
| `public CustomSkeletonValidationResult Validate(CustomSkeletonInput? skeleton = null)` | Validates this mapping's settings, duplicate targets, required/absent joint coverage, and (when `skeleton` is supplied) verifies that every mapped source bone exists in the skeleton. |
| `public static CustomSkeletonMapping? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)` | Parses a versioned `CustomSkeletonMapping` from JSON using AOT-safe `Text.Json.JsonDocument`. Returns `null` and populates `diagnostics` on malformed JSON, unsupported schema version, unknown canonical joint names, or duplicate bone/joint bindings. |
| `public static CustomSkeletonMapping? ReadFile(string path, out IReadOnlyList<Diagnostic> diagnostics)` | Reads and parses a versioned `CustomSkeletonMapping` JSON file from disk. |
| `public static bool TryParseCanonicalJointName(string name, out HumanoidJoint joint)` | Parses a canonical joint name in either VRM 1.0 camelCase (`"leftUpperArm"`, via `HumanoidMapping.TryParseVrmBoneName(System.String,VrmSomaRetarget.Canonical.HumanoidJoint@)`) or `HumanoidJoint` enum spelling (`"LeftUpperArm"`, case-insensitive). |
| `public static string FormatCanonicalJointName(HumanoidJoint joint)` | Formats a `HumanoidJoint` using its canonical VRM 1.0 name via `HumanoidMapping.VrmBoneName(VrmSomaRetarget.Canonical.HumanoidJoint)` when in the VRM 1.0 vocabulary, or its enum name otherwise. |
| `public string ToJson()` | Serializes this mapping to deterministic, human-readable versioned JSON (AOT/IL2CPP-safe). |
| `public void WriteFile(string path)` | Writes this mapping as JSON to `path`. |

### `CustomSkeletonPose`

A single pose frame expressed in the source skeleton's own bone names and coordinate space.

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonPose
```

| Member | Summary |
| --- | --- |
| `public CustomSkeletonPose()` |  |
| `public CustomRootMotionMode RootMotionMode { get; init; }` | Root-motion interpretation for `CustomSkeletonPose.HipsTranslation`. Default: `CustomRootMotionMode.HipsAbsolute`. |
| `public IReadOnlyDictionary<string, Quaternion> LocalRotations { get; init; }` | Local rotations keyed by source bone name. Omitted bones remain at their rest rotation. |
| `public Vector3? HipsTranslation { get; init; }` | Optional hips translation in source units and coordinate space. |

### `CustomSkeletonRig`

A validated custom skeleton bound to a `CustomSkeletonMapping` and its canonical `Skeleton` ready for pose decoding and `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)`.

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonRig
```

| Member | Summary |
| --- | --- |
| `public CustomSkeletonMapping Mapping { get; }` | The mapping used to build this rig. |
| `public CustomSkeletonValidationResult Validation { get; }` | Validation report for the mapping against the source skeleton. |
| `public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }` | Canonical joints mapped to source bone names. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | All diagnostics produced during validation and canonical skeleton construction. |
| `public IReadOnlyList<HumanoidJoint> ExplicitlyAbsentJoints { get; }` | Canonical joints explicitly declared absent on this rig. |
| `public IReadOnlyList<string> UnmappedBones { get; }` | Source skeleton bones not mapped to canonical joints (composed as structural intermediates). |
| `public Skeleton? Skeleton { get; }` | Canonical right-handed glTF humanoid skeleton, or `null` when invalid. |
| `public bool IsValid { get; }` | True when validation and hierarchy construction succeeded and `CustomSkeletonRig.Skeleton` is non-null. |
| `public string Name { get; }` | Rig name. |

### `CustomSkeletonValidationResult`

Structured outcome of validating a `CustomSkeletonMapping` on its own or against a `CustomSkeletonInput`.

```csharp
public sealed class VrmSomaRetarget.Custom.CustomSkeletonValidationResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }` | Canonical joints successfully bound to source bone names. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | All diagnostics produced during validation. |
| `public IReadOnlyList<HumanoidJoint> DuplicateJointTargets { get; }` | Canonical joints targeted by more than one bone (or both mapped and marked absent). |
| `public IReadOnlyList<HumanoidJoint> ExplicitlyAbsentJoints { get; }` | Canonical joints explicitly declared absent on this custom rig. |
| `public IReadOnlyList<HumanoidJoint> MissingRequiredJoints { get; }` | Required humanoid joints that were neither mapped nor explicitly declared absent. |
| `public IReadOnlyList<string> MissingSourceBones { get; }` | Source bone names listed in the mapping that were not present in the input skeleton. |
| `public IReadOnlyList<string> UnmappedSourceBones { get; }` | Source skeleton bones not listed in the mapping (retained as structural intermediates). |
| `public bool IsValid { get; }` | True when zero `DiagnosticSeverity.Error` diagnostics were produced. |

### `InferredBoneMatch`

One inferred canonical joint match produced by `AutoBoneMapper`, carrying its confidence score, evidence source, and human-readable explanation.

```csharp
public sealed class VrmSomaRetarget.Custom.InferredBoneMatch
```

| Member | Summary |
| --- | --- |
| `public AutoBoneMappingSource Source { get; }` | Which evidence source produced this match. |
| `public HumanoidJoint Joint { get; }` | The canonical humanoid joint inferred. |
| `public float Confidence { get; }` | Confidence score in `[0, 1]`. |
| `public string BoneName { get; }` | The source skeleton bone name matched to `InferredBoneMatch.Joint`. |
| `public string Reason { get; }` | Human-readable summary of why this bone was matched. |

## `VrmSomaRetarget.Mapping`

### `BoneMappingOverride`

User-supplied manual bone-mapping override layer applied on top of built-in or automatic mappings across VRM 1.0 / 0.x, Mixamo, BVH, and custom skeletons.

**Usage**

```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Mapping;
using VrmSomaRetarget.Mixamo;

var ov = new BoneMappingOverride
{
    Name = "FixRenamedArm",
    Overrides = new Dictionary<string, HumanoidJoint> { ["Custom_Arm_L"] = HumanoidJoint.LeftUpperArm },
    AbsentJoints = new[] { HumanoidJoint.LeftHand },
};

// Apply over Mixamo, BVH (BvhConvertOptions.MappingOverride), VRM (VrmAdapter.ReadFile(path, ov)), or Custom:
var rig = MixamoAdapter.BuildRig(mixamoSkeleton, ov);
string json = ov.ToJson(); // schemaVersion: "bone-mapping-override/1"
```

```csharp
public sealed class VrmSomaRetarget.Mapping.BoneMappingOverride
```

| Member | Summary |
| --- | --- |
| `public const string CurrentSchemaVersion = "bone-mapping-override/1"` | Current JSON schema version string (`"bone-mapping-override/1"`). |
| `public BoneMappingOverride()` |  |
| `public IReadOnlyCollection<HumanoidJoint> AbsentJoints { get; init; }` | Canonical joints explicitly marked intentionally absent on the target skeleton (removes any automatic mapping for those joints). `HumanoidJoint.Hips` cannot be marked absent. |
| `public IReadOnlyDictionary<string, HumanoidJoint> Overrides { get; init; }` | Map of source skeleton bone names to canonical `HumanoidJoint` targets. Replaces any existing automatic mapping for the target joint, or adds one when previously unmapped. |
| `public bool CaseSensitive { get; init; }` | Whether source bone names are matched case-sensitively. Default: `false` (case-insensitive). |
| `public bool IsEmpty { get; }` | True when neither `BoneMappingOverride.Overrides` nor `BoneMappingOverride.AbsentJoints` contains any entries. |
| `public static BoneMappingOverride Empty { get; }` | Reusable empty override that performs no modifications. |
| `public string Name { get; init; }` | Optional human-readable label for this override set. |
| `public string SchemaVersion { get; init; }` | Schema version string. Must equal `BoneMappingOverride.CurrentSchemaVersion`. |
| `public IReadOnlyDictionary<HumanoidJoint, string> Apply(IReadOnlyDictionary<HumanoidJoint, string> baseMapping, IReadOnlyCollection<string> availableBoneNames, out IReadOnlyList<BoneMappingOverrideApplication> appliedOverrides, out IReadOnlyList<Diagnostic> diagnostics)` | Applies this override set on top of `baseMapping` against a skeleton's `availableBoneNames`, returning the resolved canonical-joint-to-bone-name map, the deterministic list of `appliedOverrides`, and structured `diagnostics` (including `DiagnosticCodes.MappingOverrideApplied` for every applied override and error diagnostics for any conflict, unknown joint, or missing bone). |
| `public static BoneMappingOverride? FromJson(string json, out IReadOnlyList<Diagnostic> diagnostics)` | Parses a versioned `BoneMappingOverride` from JSON using AOT-safe `Text.Json.JsonDocument`. Returns `null` and populates `diagnostics` on malformed JSON, unsupported schemaVersion, unknown canonical joint names, or conflicts. |
| `public static BoneMappingOverride? ReadFile(string path, out IReadOnlyList<Diagnostic> diagnostics)` | Reads and parses a versioned `BoneMappingOverride` JSON file from disk. |
| `public static bool TryParseJointName(string name, out HumanoidJoint joint)` | Parses a canonical joint name in either VRM 1.0 camelCase (`"leftUpperArm"`, via `HumanoidMapping.TryParseVrmBoneName(System.String,VrmSomaRetarget.Canonical.HumanoidJoint@)`) or `HumanoidJoint` enum spelling (`"LeftUpperArm"`, case-insensitive). |
| `public static string FormatJointName(HumanoidJoint joint)` | Formats a `HumanoidJoint` using its VRM 1.0 canonical bone name via `HumanoidMapping.VrmBoneName(VrmSomaRetarget.Canonical.HumanoidJoint)` when in the VRM 1.0 vocabulary, or its enum name otherwise. |
| `public string ToJson()` | Serializes this override set to deterministic, human-readable versioned JSON (AOT/IL2CPP-safe). |
| `public void WriteFile(string path)` | Writes this override set as versioned JSON to `path`. |

### `BoneMappingOverrideAction`

Kind of manual correction applied by a `BoneMappingOverride` on top of a skeleton's built-in or automatic bone mapping.

```csharp
public enum VrmSomaRetarget.Mapping.BoneMappingOverrideAction
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Replace` | `0` | Replaced an existing automatic bone mapping for a canonical joint with a different bone. |
| `Add` | `1` | Added a bone mapping for a canonical joint that had no automatic mapping. |
| `MarkAbsent` | `2` | Marked a canonical joint as intentionally absent (removing any automatic mapping for it). |

### `BoneMappingOverrideApplication`

Record of one applied manual override returned by `BoneMappingOverride.Apply(System.Collections.Generic.IReadOnlyDictionary{VrmSomaRetarget.Canonical.HumanoidJoint,System.String},System.Collections.Generic.IReadOnlyCollection{System.String},System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Mapping.BoneMappingOverrideApplication}@,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.Diagnostic}@)`.

```csharp
public sealed class VrmSomaRetarget.Mapping.BoneMappingOverrideApplication
```

| Member | Summary |
| --- | --- |
| `public BoneMappingOverrideAction Action { get; }` | Whether the override replaced, added, or marked the joint absent. |
| `public HumanoidJoint Joint { get; }` | The canonical humanoid joint affected by this override. |
| `public string? BoneName { get; }` | The bone name assigned to `BoneMappingOverrideApplication.Joint`, or `null` for `BoneMappingOverrideAction.MarkAbsent`. |
| `public string? PreviousBoneName { get; }` | The bone name previously assigned to `BoneMappingOverrideApplication.Joint` before the override, or `null` if previously unmapped. |

### `HumanoidMapping`

The VRM 1.0 humanoid bone vocabulary, the SOMA 30-joint layout and the mapping table between them, as data.

```csharp
public static class VrmSomaRetarget.Mapping.HumanoidMapping
```

| Member | Summary |
| --- | --- |
| `public const int SomaJointCount = 30` | Number of joints in the SOMA motion layout. |
| `public const int VrmVocabularyCount = 55` | Number of bones in the VRM 1.0 humanoid vocabulary. |
| `public static HumanoidJoint InterpolatedSomaJoint { get; }` | The SOMA joint interpolated on the VRM side: `Neck2`. |
| `public static IReadOnlyDictionary<HumanoidJoint, HumanoidJoint> SomaToVrm { get; }` | SOMA joint semantic to its VRM humanoid bone counterpart (29 pairs; excludes `Neck2`). |
| `public static IReadOnlyDictionary<HumanoidJoint, HumanoidJoint> VrmToSoma { get; }` | VRM humanoid bone semantic to its SOMA counterpart (29 pairs; `Neck2` is interpolated). |
| `public static IReadOnlyList<HumanoidJoint> SomaJointSemantics { get; }` | The canonical semantics of the 30 SOMA joints, in model order. |
| `public static IReadOnlyList<HumanoidJoint> SomaOnlyJoints { get; }` | SOMA joints with no VRM bone of their own. |
| `public static IReadOnlyList<HumanoidJoint> VrmOnlyBones { get; }` | VRM humanoid bones with no SOMA counterpart (the 26 finger bones that are not the mapped distals). |
| `public static IReadOnlyList<HumanoidJoint> VrmVocabulary { get; }` | The 55 VRM 1.0 humanoid bones in canonical vocabulary order. |
| `public static IReadOnlyList<string> SomaJointNames { get; }` | The SOMA 30-joint names in model order (the order is part of the SOMA format). |
| `public static bool IsSomaJoint(HumanoidJoint semantic)` | Whether the semantic is one of the 30 SOMA joint semantics. |
| `public static bool IsVrmVocabulary(HumanoidJoint semantic)` | Whether the semantic is one of the 55 VRM 1.0 humanoid bones. |
| `public static bool TryGetSomaCounterpart(HumanoidJoint vrmSemantic, out HumanoidJoint somaSemantic)` | VRM semantic to SOMA semantic; false for VRM-only bones. |
| `public static bool TryGetVrmCounterpart(HumanoidJoint somaJointSemantic, out HumanoidJoint vrmSemantic)` | SOMA semantic to VRM semantic; false for `Neck2`. |
| `public static bool TryParseVrm0BoneName(string name, out HumanoidJoint semantic)` | Parses a VRM 0.x humanoid bone name (`extensions.VRM.humanoid.humanBones[].bone`) into its canonical VRM 1.0 semantic. |
| `public static bool TryParseVrmBoneName(string name, out HumanoidJoint semantic)` | Parses a VRM 1.0 humanoid bone name (e.g. `leftUpperArm`) into its semantic. |
| `public static string SomaJointName(HumanoidJoint somaJointSemantic)` | The SOMA layout name of a SOMA joint semantic, e.g. `Chest` for `HumanoidJoint.UpperChest`. |
| `public static string VrmBoneName(HumanoidJoint semantic)` | The VRM 1.0 humanoid bone name of a semantic, e.g. `leftUpperArm`. |

## `VrmSomaRetarget.Mixamo`

### `MixamoAdapter`

Converts Mixamo humanoid skeletons, poses, and clips into the canonical humanoid model (`Skeleton` and `Pose`) so they transfer onto any VRM or SOMA target through `RetargetCore`.

```csharp
public static class VrmSomaRetarget.Mixamo.MixamoAdapter
```

| Member | Summary |
| --- | --- |
| `public const float CentimetresToMetres = 0.01f` | Scale factor converting standard Mixamo FBX centimetre coordinates to metres (`0.01`). |
| `public const float DefaultRestPoseThresholdDegrees = 10f` | Default limb rest-pose deviation threshold in degrees above which T-pose normalization triggers (`10.0°`). |
| `public static IReadOnlyList<Pose> DecodeClip(MixamoRig rig, MixamoClip clip, out IReadOnlyList<ClipDiagnostic> diagnostics)` | Decodes every frame of a `MixamoClip` into sign-continuous canonical poses on `MixamoRig.Skeleton` with clip-deduplicated diagnostics. |
| `public static IReadOnlyList<Pose> RetargetClip(MixamoRig rig, MixamoClip clip, Skeleton target, out IReadOnlyList<ClipDiagnostic> diagnostics)` | Decodes every frame of a `MixamoClip` and transfers it onto `target` with cross-frame quaternion sign continuity and clip-deduplicated diagnostics. |
| `public static MixamoRig BuildRig(MixamoSkeletonInput input)` | Validates a `MixamoSkeletonInput`, converts it to canonical glTF space and metres, composes any intervening non-humanoid nodes, optionally normalizes non-T-pose limbs, and returns a `MixamoRig` ready for `MixamoAdapter.DecodePose(VrmSomaRetarget.Mixamo.MixamoRig,VrmSomaRetarget.Mixamo.MixamoPose,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.Diagnostic}@)` and `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)`. |
| `public static MixamoRig BuildRig(MixamoSkeletonInput input, BoneMappingOverride? mappingOverride)` | Validates a `MixamoSkeletonInput`, applies an optional manual `BoneMappingOverride` on top of built-in Mixamo name recognition, converts the hierarchy to canonical glTF space and metres, and returns a `MixamoRig`. |
| `public static MixamoSkeletonInput CreateDefaultSyntheticSkeleton(bool includeFingers = true, float unitScale = 1f, MixamoCoordinateSpace coordinateSpace = MixamoCoordinateSpace.RightHandedYUpZForward)` | Creates a synthetic Mixamo-convention T-pose skeleton (no third-party Mixamo asset data; constructed purely from public bone naming and Mixamo `+Y`-along-bone local-frame conventions) for testing, prototyping, and synthetic fixtures. |
| `public static Pose DecodePose(MixamoRig rig, MixamoPose pose, out IReadOnlyList<Diagnostic> diagnostics)` | Decodes a single `MixamoPose` into a canonical `Pose` matching `MixamoRig.Skeleton`. Non-finite inputs emit `DiagnosticCodes.MixamoNonFinitePose` and return the rig's rest pose. |
| `public static RetargetResult RetargetPose(MixamoRig rig, MixamoPose pose, Skeleton target)` | Decodes a `MixamoPose` into canonical space and transfers it onto `target` via `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)`. |

### `MixamoBoneDefinition`

One bone in a Mixamo hierarchy input: name, optional parent name, and rest local transform in the source's coordinate space and length units.

```csharp
public sealed class VrmSomaRetarget.Mixamo.MixamoBoneDefinition
```

| Member | Summary |
| --- | --- |
| `public MixamoBoneDefinition()` |  |
| `public Quaternion LocalRestRotation { get; init; }` | Rest rotation local to the parent bone, in the source coordinate space. |
| `public Vector3 LocalRestPosition { get; init; }` | Rest translation local to the parent bone, in source units. |
| `public string Name { get; init; }` | Bone name in the Mixamo hierarchy (e.g. `"mixamorig:Hips"`). |
| `public string? ParentName { get; init; }` | Parent bone name, or `null` / empty for a root node. |

### `MixamoClip`

A sequence of `MixamoPose` frames sampled at a fixed frame rate alongside its `MixamoSkeletonInput`, with JSON round-trip helpers for fixtures and tooling.

```csharp
public sealed class VrmSomaRetarget.Mixamo.MixamoClip
```

| Member | Summary |
| --- | --- |
| `public MixamoClip()` |  |
| `public IReadOnlyList<MixamoPose> Frames { get; init; }` | Ordered animation frames. |
| `public MixamoSkeletonInput Skeleton { get; init; }` | The source Mixamo skeleton definition that the clip's frames animate. |
| `public float Fps { get; init; }` | Frame rate in Hz (must be strictly positive and finite). Defaults to `30` Hz. |
| `public string Name { get; init; }` | Optional clip name. |
| `public static MixamoClip FromJson(string json)` | Deserializes a `MixamoClip` from JSON written by `MixamoClip.ToJson`. |
| `public string ToJson()` | Serializes this clip to indented JSON. |

### `MixamoCoordinateSpace`

Coordinate-system convention of an incoming Mixamo skeleton or clip before conversion into canonical right-handed glTF space (`+Y` up, `+Z` forward, metres).

```csharp
public enum VrmSomaRetarget.Mixamo.MixamoCoordinateSpace
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `RightHandedYUpZForward` | `0` | Standard Mixamo FBX / glTF convention: right-handed, `+Y` up, `+Z` forward. |
| `RightHandedYUpNegZForward` | `1` | Right-handed, `+Y` up, `-Z` forward (converted to `+Z` forward via `Ry(180°)`). |
| `LeftHandedYUpZForward` | `2` | Left-handed Unity convention: `+Y` up, `+Z` forward (converted via X-mirror conjugation `diag(-1, 1, 1)`). |

### `MixamoMapping`

Authoritative mapping between standard Mixamo rig bone names (`mixamorig:*` and common prefix variants) and the canonical `HumanoidJoint` vocabulary.

```csharp
public static class VrmSomaRetarget.Mixamo.MixamoMapping
```

| Member | Summary |
| --- | --- |
| `public const int MappedJointCount = 52` | Total number of canonical humanoid joints mapped by the standard Mixamo rig (22 body + 30 fingers). |
| `public const string StandardPrefix = "mixamorig:"` | Standard Mixamo bone name prefix (`"mixamorig:"`). |
| `public static IReadOnlyList<HumanoidJoint> OptionalBodyJoints { get; }` | Optional body joints expected on a standard Mixamo rig (absent joints emit `DiagnosticCodes.MixamoMissingOptionalBone`). |
| `public static IReadOnlyList<HumanoidJoint> RequiredJoints { get; }` | The 15 required humanoid joints that every valid Mixamo skeleton must supply. |
| `public static bool IsEndMarkerBone(string name)` | Returns `true` when `name` is a standard Mixamo leaf end-site marker (`HeadTop_End`, `LeftToe_End`, `RightToe_End`, or `*Hand*4` finger tip) that has no canonical `HumanoidJoint` counterpart and is safely ignored. |
| `public static bool TryGetMixamoBoneName(HumanoidJoint semantic, out string name, bool includePrefix = true)` | Returns the standard Mixamo bone name for `semantic` (for example `"mixamorig:LeftUpLeg"` when `includePrefix` is `true`, or `"LeftUpLeg"` otherwise). Returns `false` for joints absent from standard Mixamo rigs (such as `HumanoidJoint.Jaw`, eyes, or SOMA-only semantics). |
| `public static bool TryParseBoneName(string name, out HumanoidJoint semantic)` | Resolves a Mixamo bone name (with or without `mixamorig:` / numbered / underscore prefix) to its canonical `HumanoidJoint` semantic. |
| `public static string NormalizeBoneName(string name)` | Strips common Mixamo prefixes (`mixamorig:`, `mixamorig<digits>:`, `mixamorig_`, or `mixamorig`) and surrounding whitespace from a bone name. |

### `MixamoPose`

One Mixamo animation frame: bone-local rotations keyed by bone name (missing bones keep their rest local rotation) and optional root (`Hips`) translation.

```csharp
public sealed class VrmSomaRetarget.Mixamo.MixamoPose
```

| Member | Summary |
| --- | --- |
| `public MixamoPose()` |  |
| `public IReadOnlyDictionary<string, Quaternion> LocalRotations { get; init; }` | Per-bone local rotations in the source skeleton's coordinate space. Bones omitted keep their rest local rotation. |
| `public MixamoRootMotionMode RootMotionMode { get; init; }` | Root-motion interpretation mode. Defaults to `MixamoRootMotionMode.HipsAbsolute`. |
| `public Vector3? HipsTranslation { get; init; }` | Optional `Hips` translation in the source skeleton's units and coordinate space, interpreted according to `MixamoPose.RootMotionMode`. When `null`, rest hips position is used. |

### `MixamoRig`

Validated Mixamo rig produced by `MixamoAdapter.BuildRig(VrmSomaRetarget.Mixamo.MixamoSkeletonInput)`: holds the canonical `MixamoRig.Skeleton`, source metadata, mapped bone table, ignored end markers, and diagnostics.

```csharp
public sealed class VrmSomaRetarget.Mixamo.MixamoRig
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyDictionary<HumanoidJoint, string> MappedBones { get; }` | Canonical joints mapped from the source Mixamo hierarchy, paired with their original bone names. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | All diagnostics produced while validating and normalizing the Mixamo rig. |
| `public IReadOnlyList<string> IgnoredEndMarkers { get; }` | Recognized Mixamo leaf end-site markers (e.g. `HeadTop_End`, `*4`) ignored during mapping. |
| `public MixamoCoordinateSpace CoordinateSpace { get; }` | Source coordinate-space convention converted into canonical glTF space. |
| `public Skeleton? Skeleton { get; }` | The canonical T-pose skeleton ready for `RetargetCore`, or `null` on fatal error. |
| `public bool IsValid { get; }` | True when `MixamoRig.Skeleton` was built with no error diagnostics. |
| `public float UnitScale { get; }` | Unit scale applied to source translations (metres per source unit). |
| `public string Name { get; }` | Name of the rig. |

### `MixamoRootMotionMode`

How a `MixamoPose` supplies root (`Hips`) translation.

```csharp
public enum VrmSomaRetarget.Mixamo.MixamoRootMotionMode
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `HipsAbsolute` | `0` | `MixamoPose.HipsTranslation` is the full hips position in source units (default). |
| `HipsDeltaFromRest` | `1` | `MixamoPose.HipsTranslation` is an offset added to the hips rest position in source units. |
| `InPlace` | `2` | Locks horizontal X/Z translation to rest hips while preserving vertical Y motion (in-place Mixamo clips). |

### `MixamoSkeletonInput`

Engine-independent description of a Mixamo humanoid skeleton hierarchy, its unit scale, coordinate space, and rest-pose normalization settings.

```csharp
public sealed class VrmSomaRetarget.Mixamo.MixamoSkeletonInput
```

| Member | Summary |
| --- | --- |
| `public MixamoSkeletonInput()` |  |
| `public IReadOnlyList<MixamoBoneDefinition> Bones { get; init; }` | All bones in the hierarchy (need not be pre-sorted; `MixamoAdapter.BuildRig(VrmSomaRetarget.Mixamo.MixamoSkeletonInput)` validates and orders topologically). |
| `public MixamoCoordinateSpace CoordinateSpace { get; init; }` | Coordinate convention of the input transforms. Defaults to `MixamoCoordinateSpace.RightHandedYUpZForward`. |
| `public bool NormalizeRestPose { get; init; }` | When `true` (default), limb segments resting more than `MixamoSkeletonInput.RestPoseThresholdDegrees` away from canonical T-pose are re-posed into canonical T-pose with a `DiagnosticCodes.MixamoRestPoseNormalized` warning (matching `VrmAdapter`). |
| `public float RestPoseThresholdDegrees { get; init; }` | Threshold in degrees above which a limb segment is normalized to T-pose. Defaults to `10.0°`. |
| `public float UnitScale { get; init; }` | Multiplier converting source length units to metres (`1.0` for metres, `MixamoAdapter.CentimetresToMetres` = `0.01` for Mixamo FBX centimetres). Defaults to `1.0`. |
| `public string Name { get; init; }` | Optional rig name (used in the resulting canonical `SkeletonDefinition.Name`). |
| `public static MixamoSkeletonInput FromJson(string json)` | Deserializes a `MixamoSkeletonInput` from JSON written by `MixamoSkeletonInput.ToJson`. |
| `public string ToJson()` | Serializes this skeleton input to indented JSON. |

## `VrmSomaRetarget.Producers`

### `KimodoNpzReader`

Reads a Kimodo SOMA motion NPZ file into a `SomaClip`: the 30-joint SOMA subset of the 77-joint `somaskel77` export layout taken by joint name (or, for an older 30-joint file, the model order), the root position from `posed_joints`, the joint positions from forward kinematics, and the `foot_contacts` labels.

**Usage**

```csharp
using VrmSomaRetarget.Producers;
using VrmSomaRetarget.Retarget;

KimodoNpzResult kimodo = KimodoNpzReader.ReadFile("kimodo-somaskel77.npz");
// 30-joint transfer:
TransferClipResult r30 = TransferClip.Transfer(kimodo.Clip!, vrmSkeleton);
// Native 77-joint transfer (drives all 30 VRM finger bones directly):
TransferClipResult r77 = TransferClip.Transfer(kimodo.Clip77!, vrmSkeleton);
```

```csharp
public static class VrmSomaRetarget.Producers.KimodoNpzReader
```

| Member | Summary |
| --- | --- |
| `public const float DefaultFrameRate = 30f` | The SOMA frame rate, Hz: Kimodo SOMA motions are sampled at 30 Hz. |
| `public const string FootContactsArray = "foot_contacts"` | The foot-contact label array read. |
| `public const string GlobalRotationsArray = "global_rot_mats"` | The rotation array read: T-pose-relative global rotation matrices. |
| `public const string LocalRotationsArray = "local_rot_mats"` | The local rotation array of the format (present in a Kimodo file; not read). |
| `public const string PosedJointsArray = "posed_joints"` | The posed joint positions array read: `[t, 0]` is the root position. |
| `public const string RootPositionsArray = "root_positions"` | The root trajectory array read when `KimodoNpzReader.PosedJointsArray` is absent. |
| `public static KimodoNpzResult Read(byte[] npzBytes, string? name = null, float fps = 30f)` | Reads a Kimodo NPZ from its bytes. Never throws on file content. |
| `public static KimodoNpzResult ReadFile(string path, float fps = 30f)` | Reads a Kimodo NPZ file from disk; the clip name is the file name without extension. |

### `KimodoNpzResult`

The outcome of reading a Kimodo NPZ file: the `SomaClip` (null when an error diagnostic was raised), the diagnostics and the layout facts of the file.

```csharp
public sealed class VrmSomaRetarget.Producers.KimodoNpzResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Diagnostics raised while reading the file. |
| `public Soma77Clip? Clip77 { get; }` | The full 77-joint SOMA clip when the file carried a 77-joint `somaskel77` layout and no error diagnostic was raised, or null for an older 30-joint file or an invalid read. |
| `public SomaClip? Clip { get; }` | The clip at the requested frame rate with the T-pose-relative rotation convention and the producer T-pose rest reference, or null when an error diagnostic was raised. |
| `public bool HasContacts { get; }` | Whether the file carried foot-contact labels that became `ContactLabelsPerFrame`. |
| `public bool IsValid { get; }` | True when a clip was produced and no error diagnostic was raised. |
| `public int FrameCount { get; }` | Frames in the file (0 when invalid). |
| `public int MappedJointCount { get; }` | SOMA model joints the file provided: 30 when valid. |
| `public int SourceJointCount { get; }` | Joints in the file's skeleton layout: 77 (`somaskel77`) or 30 (the older model order). |

### `KimodoSkeleton`

The Kimodo SOMA skeleton layouts: the full 77-joint `somaskel77` bone order — the layout of a Kimodo SOMA NPZ export — and the 30-joint SOMA subset of `SomaAdapter` mapped into it by joint name.

```csharp
public static class VrmSomaRetarget.Producers.KimodoSkeleton
```

| Member | Summary |
| --- | --- |
| `public const int Soma30JointCount = 30` | Number of joints in the SOMA motion layout (the model order of `SomaAdapter`). |
| `public const int Somaskel77JointCount = 77` | Number of joints in the Kimodo SOMA export skeleton. |
| `public static IReadOnlyList<int> Somaskel30Indices { get; }` | For each SOMA model joint `j` (`SomaAdapter.JointNames` order) the index of the same-named joint in `KimodoSkeleton.Somaskel77JointNames`. |
| `public static IReadOnlyList<int> Somaskel77ParentIndices { get; }` | Parent index of every joint in `KimodoSkeleton.Somaskel77JointNames` (-1 for Hips), from the same Kimodo skeleton definition. The 77-joint tree puts the finger joints between the hand and the two hand end markers and the toe ends after the toe bases. |
| `public static IReadOnlyList<string> MissingFromSomaskel77 { get; }` | SOMA model joints that the `somaskel77` layout does not contain (empty for the 30-joint subset). |
| `public static IReadOnlyList<string> Somaskel77JointNames { get; }` | The 77 `somaskel77` joint names in bone order (Kimodo's NPZ layout). |

### `NpyArray`

One array read from a NumPy `.npy` entry of an `.npz` archive: its name, dtype string, shape and little-endian data. Converters return copies as `Single`, `Int32` or `Boolean` arrays.

```csharp
public sealed class VrmSomaRetarget.Producers.NpyArray
```

| Member | Summary |
| --- | --- |
| `public const int MaxElements = 16777216` | Largest number of elements one entry may hold (a guard against a zip bomb). |
| `public bool IsBool { get; }` | Whether the array is a NumPy bool (`\|b1`). |
| `public bool IsFloat32 { get; }` | Whether the array is little-endian 32-bit float. |
| `public bool IsInt32 { get; }` | Whether the array is little-endian 32-bit signed integer. |
| `public int Length { get; }` | Number of elements (the product of `NpyArray.Shape`). |
| `public int[] Shape { get; }` |  |
| `public string Dtype { get; }` | The NumPy dtype string, e.g. `<f4` (little-endian float32) or `\|b1` (bool). |
| `public string Name { get; }` | Entry name without the `.npy` suffix. |
| `public bool[] AsBool()` | Returns the elements as `Boolean` values (bool input; numeric input is true when non-zero). |
| `public float[] AsFloat32()` | Returns the elements as `Single` values (float32, float64, int32, int64, bool or uint8 input). |
| `public int[] AsInt32()` | Returns the elements as `Int32` values (int32, int64, float or bool input, truncated toward zero). |

### `NpzArchive`

A read-only view of a NumPy `.npz` archive (a zip of `.npy` entries). Reading is total: a malformed archive or entry is reported as an error `Diagnostic` and never throws. Only little-endian, C-ordered numeric arrays and booleans are supported.

```csharp
public sealed class VrmSomaRetarget.Producers.NpzArchive
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Diagnostics raised while reading the archive. |
| `public IReadOnlyList<string> Names { get; }` | The array names in archive order (without the `.npy` suffix). |
| `public bool IsValid { get; }` | True when the zip container and every `.npy` entry parsed without an error. |
| `public string? Name { get; }` | Optional name of the archive (a file name or a label), used in diagnostic messages. |
| `public bool TryGet(string name, out NpyArray array)` | Looks up one array by name (without the `.npy` suffix). |
| `public static NpzArchive Read(byte[] npzBytes, string? name = null)` | Reads the archive from its bytes. A malformed archive yields an invalid result with an error diagnostic. |
| `public static NpzArchive ReadFile(string path)` | Reads the archive from a file on disk. |

### `SomaMotionBricksDecodeOptions`

Options for `SomaMotionBricksDecoder.Decode(VrmSomaRetarget.Producers.SomaMotionBricksTensor,VrmSomaRetarget.Producers.SomaMotionBricksDecodeOptions)`.

```csharp
public sealed class VrmSomaRetarget.Producers.SomaMotionBricksDecodeOptions
```

| Member | Summary |
| --- | --- |
| `public const float DefaultContactThreshold = 0.5f` | Default contact confidence at or above which a foot joint counts as planted. |
| `public SomaMotionBricksDecodeOptions()` |  |
| `public SomaPose? EndGuide { get; init; }` | The first target pose the generation aimed at; see `SomaMotionBricksDecodeOptions.StartGuide`. |
| `public SomaPose? StartGuide { get; init; }` | Optional endpoint correction (MotionBricks' `apply_endpoint_deltas`): the last context pose the generation started from, in the same aligned SOMA model space as the tensor and with absolute rotations. When both `SomaMotionBricksDecodeOptions.StartGuide` and `SomaMotionBricksDecodeOptions.EndGuide` are given the corrected motion starts exactly at the start guide and ends exactly at the end guide. |
| `public SomaRestReference RestReference { get; init; }` | The SOMA rest reference the decoded poses are expressed against. |
| `public float ContactThreshold { get; init; }` | Clamped contact confidence at or above which the contact joint is a planted label in the clip's `SomaClip.ContactLabelsPerFrame`. |
| `public int BoundaryFrames { get; init; }` | Frames to drop at each end of the generated motion: 3 by default, the MotionBricks engine boundary trim. 0 decodes the raw rows. |
| `public string? Name { get; init; }` | Optional clip name. |

### `SomaMotionBricksDecodeResult`

The outcome of decoding a `SomaMotionBricksTensor`: the clip (null when an error diagnostic was raised), the diagnostics, the frame counts and the clamped contact confidences.

```csharp
public sealed class VrmSomaRetarget.Producers.SomaMotionBricksDecodeResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Diagnostics raised while decoding. |
| `public IReadOnlyList<float> ContactConfidences { get; }` | The foot-contact confidences of the decoded frames, clamped to `[0, 1]` as the MotionBricks engine does, `ValidFrameCount * 4` values: frame `k`, column `c` at `k * 4 + c`, columns `LeftFoot, LeftToeBase, RightFoot, RightToeBase`. Empty when invalid. |
| `public SomaClip? Clip { get; }` | The decoded clip at 30 Hz with absolute rotations, or null when decoding failed. |
| `public bool IsValid { get; }` | True when a clip was produced and no error diagnostic was raised. |
| `public int RawFrameCount { get; }` | Generated rows in the tensor: `4 * pred_num_tokens`. |
| `public int TrimmedEnd { get; }` | Boundary rows dropped from the end. |
| `public int TrimmedStart { get; }` | Boundary rows dropped from the start. |
| `public int ValidFrameCount { get; }` | Frames in `SomaMotionBricksDecodeResult.Clip` (0 when invalid). |
| `public float ContactConfidence(int frame, int contact)` | One clamped contact confidence by decoded frame and contact column (0..3). |

### `SomaMotionBricksDecoder`

Decodes a MotionBricks SOMA `pred_global_motions` tensor into a `SomaClip`: the engine's boundary trim, the 30 absolute global rotations of each frame, the root position, and the four foot-contact confidences clamped to `[0, 1]` and thresholded into contact labels.

**Usage**

```csharp
using VrmSomaRetarget.Producers;

NpzArchive npz = NpzArchive.ReadFile("motionbricks-pred-global-motions.npz");
npz.TryGet("pred_global_motions", out var motions);
npz.TryGet("pred_num_tokens", out var tokens);

var tensor = new SomaMotionBricksTensor(motions.AsFloat32(), motions.Shape[^2], tokens.AsInt32()[0]);
SomaMotionBricksDecodeResult decoded = SomaMotionBricksDecoder.Decode(tensor);
SomaClip clip = decoded.Clip!;
```

```csharp
public static class VrmSomaRetarget.Producers.SomaMotionBricksDecoder
```

| Member | Summary |
| --- | --- |
| `public const int ContactLength = 4` | Length of the contact block: `LeftFoot, LeftToeBase, RightFoot, RightToeBase`. |
| `public const int ContactOffset = 362` | Offset of the four foot-contact confidences. |
| `public const int FrameLength = 366` | Values per `pred_global_motions` row. |
| `public const int PositionLength = 87` | Length of the position block (29 joints times 3). |
| `public const int PositionOffset = 5` | Offset of the 29 joint positions (joint `j = 1..29` at `5 + 3 (j - 1)`). |
| `public const int RootLength = 5` | Length of the root feature. |
| `public const int RootOffset = 0` | Offset of the root feature `[x, y, z, cos θ, sin θ]`. |
| `public const int RotationLength = 180` | Length of the rotation block (30 joints times 6). |
| `public const int RotationOffset = 92` | Offset of the 30 6D rotations (joint `j` at `92 + 6 j`). |
| `public const int VelocityLength = 90` | Length of the velocity block (30 joints times 3). |
| `public const int VelocityOffset = 272` | Offset of the 30 joint velocities (not used by the decoder). |
| `public static IReadOnlyList<HumanoidJoint> ContactJoints { get; }` | The four foot-contact joints in column order. |
| `public static SomaMotionBricksDecodeResult Decode(SomaMotionBricksTensor tensor, SomaMotionBricksDecodeOptions? options = null)` | Decodes `tensor` into a `SomaClip` at 30 Hz with the absolute rotation convention and the configured rest reference. Never throws on tensor content: an unusable tensor yields an invalid result with an error diagnostic. |

### `SomaMotionBricksTensor`

A MotionBricks SOMA output tensor: `pred_global_motions` as `rowCount` rows of 366 values plus the predicted token count `pred_num_tokens`. The model emits one padded tensor per request (`[N, 64, 366]`); the leading `4 * pred_num_tokens` rows are the generated motion and the rest of the buffer is unused. The constructor accepts the used rows (or the full buffer) as long as `4 * pred_num_tokens` rows are present.

```csharp
public sealed class VrmSomaRetarget.Producers.SomaMotionBricksTensor
```

| Member | Summary |
| --- | --- |
| `public const int BoundaryFrames = 3` | Boundary frames the engine removes at each end of the generated motion. |
| `public const int FrameLength = 366` | Number of values in one `pred_global_motions` row. |
| `public const int MaxTokenCount = 16` | Most tokens the model generates. |
| `public const int MinTokenCount = 6` | Fewest tokens the model generates. |
| `public const int PaddedRowCount = 64` | Rows in the engine's padded output tensor (`[N, 64, 366]`). |
| `public const int PosesPerToken = 4` | Poses per token (30 Hz frames): the model generates four frames per token. |
| `public SomaMotionBricksTensor(ReadOnlySpan<float> values, int rowCount, int predNumTokens)` | Wraps `values` (`rowCount * 366` values, row-major) and the predicted token count. `rowCount` is the number of rows the tensor carries — the padded 64-row buffer or just the `4 * pred_num_tokens` used rows. |
| `public int PredNumTokens { get; }` | The predicted token count, `pred_num_tokens`. |
| `public int RawFrameCount { get; }` | Number of generated rows: `4 * pred_num_tokens`. |
| `public int RowCount { get; }` | Number of rows the tensor carries. |
| `public ReadOnlySpan<float> Row(int rawFrame)` | One raw row (366 values) by raw frame index. |
| `public float[] ToArray()` | Returns a copy of the tensor values. |

## `VrmSomaRetarget.Retarget`

### `AnimationCompressor`

Opt-in, deterministic, error-bounded animation compressor and decompressor using smallest-three quaternion quantization, bounding-box root-translation quantization, constant-track collapsing, and iterative Douglas–Peucker keyframe reduction.

```csharp
public static class VrmSomaRetarget.Retarget.AnimationCompressor
```

| Member | Summary |
| --- | --- |
| `public static CompressedClip Compress(IReadOnlyList<Pose> poses, Skeleton target, float fps, string? name = null, CompressionOptions? options = null)` | Compresses a transferred clip (`TransferClipResult`) with optional `options`. |
| `public static CompressedClip Compress(RuntimeClipPlayer player, CompressionOptions? options = null)` | Compresses a sequence of canonical `Pose` frames for `target`. |
| `public static CompressedClip Compress(TransferClipResult transfer, CompressionOptions? options = null)` | Compresses a `RuntimeClipPlayer` into a `CompressedClip`. |
| `public static IReadOnlyList<Pose> Decompress(CompressedClip compressed)` | Decompresses all frames of `compressed` back into sign-continuous canonical `Pose` instances. |
| `public static Quaternion QuantizeQuaternion(Quaternion rotation, int componentBits)` | Applies deterministic smallest-three quaternion quantization and reconstruction at `componentBits` bits per kept component (`8..16`, or `32` for exact normalized pass-through). |
| `public static double TheoreticalMaxQuaternionErrorDegrees(int componentBits)` | Returns the analytical worst-case 3D rotation angular error (in degrees) for smallest-three quaternion quantization at `componentBits` bits per kept component (`8..16`, or `32` for exact IEEE-754 float32 storage returning `0`). |

### `BatchCharacterResult`

Per-character output entry produced by `BatchRetargeter`, preserving input character ordering and exposing rest-cache reuse observability.

```csharp
public sealed class VrmSomaRetarget.Retarget.BatchCharacterResult
```

| Member | Summary |
| --- | --- |
| `public CharacterRetargetProfile? Profile { get; }` | The `CharacterRetargetProfile` whose cached rest pose was reused, or `null` for raw `Skeleton` calls. |
| `public TransferClipResult Transfer { get; }` | The retargeted clip result for this character (bit-identical to single-character transfer). |
| `public bool RestCacheReused { get; }` | Whether the character's precomputed rest pose cache was reused without rebuilding rest kinematics. |
| `public int CharacterIndex { get; }` | Zero-based index matching the character's position in the input collection. |
| `public string CharacterId { get; }` | Identifier of the character (`CharacterRetargetProfile.CharacterId` or `SkeletonDefinition.Name`). |
| `public RuntimeClipPlayer CreatePlayer()` | Wraps `BatchCharacterResult.Transfer` in a zero-allocation `RuntimeClipPlayer`. |

### `BatchRetargetOptions`

Configuration options for `BatchRetargeter` multi-character clip transfer.

```csharp
public sealed class VrmSomaRetarget.Retarget.BatchRetargetOptions
```

| Member | Summary |
| --- | --- |
| `public BatchRetargetOptions()` |  |
| `public CharacterRetargetConfig? SharedConfig { get; init; }` | Optional `CharacterRetargetConfig` applied to every character when transferring onto raw `Skeleton` targets, or overriding individual profile configs when supplied to profile-based overloads. When `null`, raw skeletons use `CharacterRetargetConfig.Default` and profiles use their own `CharacterRetargetProfile.Config`. |
| `public bool EnableParallelism { get; init; }` | When `true` (default) and more than one character is supplied (with `BatchRetargetOptions.MaxDegreeOfParallelism` not equal to `1`), transfers characters concurrently via `Threading.Tasks.Parallel.For(System.Int32,System.Int32,System.Threading.Tasks.ParallelOptions,System.Action{System.Int32})` into pre-allocated output slots. Output order and values are strictly deterministic and bit-identical between sequential and parallel execution. |
| `public int MaxDegreeOfParallelism { get; init; }` | Maximum worker concurrency when `BatchRetargetOptions.EnableParallelism` is `true`. Use `-1` (default) for the runtime's default parallelism, or any positive integer (`1` forces sequential execution). |
| `public static BatchRetargetOptions Default { get; }` | Default batch options: parallel execution enabled (ThreadPool default), per-character rest caches reused. |

### `BatchRetargetResult`

Aggregate outcome of a multi-character `BatchRetargeter` run: carries all N character results in deterministic input order plus shared-decode, rest-cache reuse, and timing telemetry.

```csharp
public sealed class VrmSomaRetarget.Retarget.BatchRetargetResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<BatchCharacterResult> Results { get; }` | Per-character results in deterministic input order (`0..CharacterCount - 1`). |
| `public bool UsedParallelism { get; }` | Whether `Threading.Tasks.Parallel.For(System.Int32,System.Int32,System.Threading.Tasks.ParallelOptions,System.Action{System.Int32})` was used for this batch. |
| `public double ElapsedMilliseconds { get; }` | Wall-clock duration of the batch call in milliseconds. |
| `public int CharacterCount { get; }` | Number of characters transferred in this batch. |
| `public int FrameCount { get; }` | Number of frames in the source clip. |
| `public int RestCacheHits { get; }` | Number of characters whose existing `CharacterRetargetProfile` / `Skeleton` rest cache was reused. |
| `public int Soma77ExpansionsPerformed { get; }` | Total SOMA-30 to SOMA-77 relaxed-hands clip expansions performed across the batch (at most 1 per distinct `SomaRestReference` rather than once per character). |
| `public int SourceFramesDecoded { get; }` | Total source frames decoded across the entire batch. When all characters share the same source rest reference and expansion mode, this equals `BatchRetargetResult.FrameCount` (decoded once for all N characters rather than `N * FrameCount`). |
| `public string? ClipName { get; }` | Name of the source clip. |
| `public IReadOnlyList<RuntimeClipPlayer> CreatePlayers()` | Builds a `RuntimeClipPlayer` per character in deterministic input order. |

### `BatchRetargeter`

Retargets a single `SomaClip` or `Soma77Clip` onto N characters in one call: decodes (and optionally SOMA-77-expands) the source clip once across all characters that share a source reference, reuses every character's cached rest pose, and optionally runs per-character transfer passes in parallel with strictly deterministic output ordering.

**Usage**

```csharp
using VrmSomaRetarget.Retarget;

var profiles = skeletons
    .Select((s, i) => new CharacterRetargetProfile($"agent-{i}", s))
    .ToArray();

BatchRetargetResult batch = BatchRetargeter.Transfer(
    somaClip,
    profiles,
    new BatchRetargetOptions { EnableParallelism = true });

// Deterministic order: batch.Results[i] is bit-identical to TransferClip.Transfer(somaClip, profiles[i].Skeleton).
RuntimeClipPlayer[] players = batch.CreatePlayers();
```

```csharp
public static class VrmSomaRetarget.Retarget.BatchRetargeter
```

| Member | Summary |
| --- | --- |
| `public static BatchRetargetResult RegisterClipOnProfiles(string clipId, SomaClip clip, IReadOnlyList<CharacterRetargetProfile> profiles, BatchRetargetOptions? options = null)` | Batch-transfers `clip` onto all `profiles` in one call (decoding the source clip once) and registers the resulting `RuntimeClipPlayer` under `clipId` on each profile's clip registry. |
| `public static BatchRetargetResult Transfer(Soma77Clip clip, IReadOnlyList<CharacterRetargetProfile> profiles, BatchRetargetOptions? options = null)` | Retargets a 30-joint `SomaClip` onto every skeleton in `targets`, decoding the source clip once and reusing each target `Skeleton`'s cached rest pose. |
| `public static BatchRetargetResult Transfer(Soma77Clip clip, IReadOnlyList<Skeleton> targets, BatchRetargetOptions? options = null)` | Retargets a 30-joint `SomaClip` onto every character in `profiles`, reusing each character's cached rest pose and per-character `CharacterRetargetConfig` (unless overridden by `BatchRetargetOptions.SharedConfig`) while decoding each distinct source rest-reference / expansion combination only once. |
| `public static BatchRetargetResult Transfer(SomaClip clip, IReadOnlyList<CharacterRetargetProfile> profiles, BatchRetargetOptions? options = null)` | Retargets a native 77-joint `Soma77Clip` onto every skeleton in `targets`, decoding the 77-joint source clip once across all characters. |
| `public static BatchRetargetResult Transfer(SomaClip clip, IReadOnlyList<Skeleton> targets, BatchRetargetOptions? options = null)` | Retargets a native 77-joint `Soma77Clip` onto every character in `profiles`, decoding the 77-joint source clip once and reusing every profile's cached rest pose and configuration. |

### `BodyOrientationCoordinator`

Deterministic, opt-in upper-body and pelvis orientation coordinator operating in canonical rest-normalised space (`Δ(b) = W_m(b) · O(b)^-1`). Smoothly distributes axial spine twist across `Spine` / `Chest` / `UpperChest`, aligns or bounds pelvis-to-upper-body yaw while preserving chest and head facing, and optionally caps head-to-chest yaw — with zero heap allocations on the `BodyOrientationCoordinator.ApplyBuffer(VrmSomaRetarget.Retarget.RuntimePoseBuffer,VrmSomaRetarget.Retarget.BodyOrientationOptions)` live path.

```csharp
public static class VrmSomaRetarget.Retarget.BodyOrientationCoordinator
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> ApplyClip(Skeleton target, IReadOnlyList<Pose> poses, BodyOrientationOptions? options = null)` | Coordinates pelvis and upper-body orientation across every frame of `poses`. When `options` is `null` or disabled, returns `poses` unchanged. |
| `public static Pose ApplyPose(Skeleton target, Pose pose, BodyOrientationOptions? options = null)` | Coordinates pelvis and upper-body orientation on a single `pose`. When `options` is `null` or disabled, returns `pose` unchanged. |
| `public static bool ApplyBuffer(RuntimePoseBuffer buffer, BodyOrientationOptions? options = null)` | Coordinates pelvis and upper-body orientation directly in place on a live `RuntimePoseBuffer` with zero heap allocations. Refreshes cached FK kinematics only when at least one joint was modified. Returns `true` if the buffer changed. |
| `public static float ExtractYawDegrees(Quaternion worldDelta)` | Extracts the canonical horizontal facing yaw (in degrees, `(-180, 180]`) from a rest-normalised world delta `worldDelta` (`Δ = W_m · O^-1`). Canonical `+Z` forward is `0°`, `+X` left is `+90°`, and `-X` right is `-90°`. |

### `BodyOrientationOptions`

Opt-in options for upper-body and pelvis orientation coordination (`BodyOrientationCoordinator`). Coordinates axial twist across the spine chain (`Spine`, `Chest`, `UpperChest`), optionally aligns or caps pelvis-to-chest yaw disagreement while preserving upper-body facing, and optionally bounds head-to-chest yaw.

```csharp
public sealed class VrmSomaRetarget.Retarget.BodyOrientationOptions
```

| Member | Summary |
| --- | --- |
| `public BodyOrientationOptions()` |  |
| `public bool DistributeSpineTwist { get; init; }` | When `true` (default), redistributes the total pelvis-to-top-spine axial yaw twist across the present spine joints (`Spine`, `Chest`, `UpperChest`) using `BodyOrientationOptions.SpineWeight`, `BodyOrientationOptions.ChestWeight`, and `BodyOrientationOptions.UpperChestWeight` (normalized over whichever joints exist on the skeleton) while preserving exact world orientation of the top spine joint and head. |
| `public bool Enable { get; init; }` | Master switch for body-orientation coordination. When `BodyOrientationOptions` is `null` or `Enable` is `false`, poses are returned bit-identical. Defaults to `true` on constructed instances. |
| `public bool PreserveLegWorldOrientation { get; init; }` | When `true`, counter-rotates `LeftUpperLeg` and `RightUpperLeg` whenever pelvis yaw changes so the legs keep their original world orientation (useful when feet are planted on the ground). When `false` (default), the legs turn naturally with the pelvis. |
| `public bool PreserveUpperBodyFacing { get; init; }` | When `true` (default), any pelvis yaw adjustment preserves the upper body's (top spine joint, neck, head, shoulders) original world facing by absorbing the yaw counter-rotation smoothly through the spine chain. When `false`, the upper body turns together with the pelvis. |
| `public float ChestWeight { get; init; }` | Relative share of axial torso twist assigned to `Chest` (lower thoracic region, `>= 0`). Defaults to `0.40`. |
| `public float FacingBlendWeight { get; init; }` | Blend weight in `[0, 1]` applied when turning the pelvis toward `BodyOrientationOptions.DesiredPelvisYawDegrees`. Defaults to `1.0`. |
| `public float PelvisFollowUpperBodyWeight { get; init; }` | Fraction in `[0, 1]` of the pelvis-to-upper-body yaw difference that the pelvis turns to follow the upper body (`0` = keep original pelvis yaw, `1` = align pelvis yaw with upper-body yaw). When `BodyOrientationOptions.PreserveUpperBodyFacing` is `true`, the chest and head keep their original world facing. Defaults to `0`. |
| `public float SpineWeight { get; init; }` | Relative share of axial torso twist assigned to `Spine` (lumbar region, `>= 0`). Normalized with `BodyOrientationOptions.ChestWeight` and `BodyOrientationOptions.UpperChestWeight` over the spine joints present on the target skeleton. Defaults to `0.25`. |
| `public float UpperChestWeight { get; init; }` | Relative share of axial torso twist assigned to `UpperChest` (upper thoracic region, `>= 0`). Ignored on rigs without `UpperChest` (remaining weights re-normalize). Defaults to `0.35`. |
| `public float? DesiredPelvisYawDegrees { get; init; }` | Optional target pelvis facing yaw in degrees about canonical `+Y` (`0` = `+Z` forward, `+90` = `+X` left). Blended by `BodyOrientationOptions.FacingBlendWeight`. `null` (default) keeps the clip's own pelvis facing. |
| `public float? MaxHeadYawFromChestDegrees { get; init; }` | Optional maximum allowed axial yaw angle (in degrees, `[0, 180]`) of the head relative to the top spine joint. When exceeded, the excess yaw is clamped across the neck/head chain. `null` (default) leaves neck and head untouched. |
| `public float? MaxTorsoTwistDegrees { get; init; }` | Optional maximum allowed axial yaw angle (in degrees, `[0, 180]`) between pelvis and top spine joint. When exceeded, the pelvis turns by the excess yaw toward the upper body so the spine never twists beyond this cap while preserving upper-body world facing. `null` (default) disables the cap. |
| `public static BodyOrientationOptions Default { get; }` | Default enabled options: distributes axial spine twist smoothly across the present spine joints (`0.25 / 0.40 / 0.35` lumbar-to-thoracic weights) while preserving exact hips, upper-chest, and head world orientations. |

### `CacheStatistics`

Point-in-time telemetry snapshot for `SkeletonCache`, `RestPoseCache`, and `PoseCache`.

```csharp
public readonly struct VrmSomaRetarget.Retarget.CacheStatistics : IEquatable<CacheStatistics>
```

| Member | Summary |
| --- | --- |
| `public CacheStatistics(int Count, long Hits, long Misses, long Evictions, long EstimatedBytes)` | Point-in-time telemetry snapshot for `SkeletonCache`, `RestPoseCache`, and `PoseCache`. |
| `public double HitRate { get; }` | Cache hit fraction in `[0, 1]`, or `0` when no lookups have been recorded. |
| `public int Count { get; init; }` |  |
| `public long EstimatedBytes { get; init; }` |  |
| `public long Evictions { get; init; }` |  |
| `public long Hits { get; init; }` |  |
| `public long Misses { get; init; }` |  |
| `public long TotalLookups { get; }` | Total lookup attempts (`CacheStatistics.Hits` + `CacheStatistics.Misses`). |
| `public bool Equals(CacheStatistics other)` |  |
| `public override bool Equals(object obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(CacheStatistics left, CacheStatistics right)` |  |
| `public static bool op_Inequality(CacheStatistics left, CacheStatistics right)` |  |
| `public void Deconstruct(out int Count, out long Hits, out long Misses, out long Evictions, out long EstimatedBytes)` |  |

### `CachedRestPoseData`

Immutable, precomputed rest-pose bundle for a canonical `Skeleton`, avoiding repeated allocations of `Skeleton.RestPose`, forward-kinematic joint positions, and per-joint rest bone lengths.

```csharp
public sealed class VrmSomaRetarget.Retarget.CachedRestPoseData
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Quaternion> RestWorldRotations { get; }` | Rest world orientations `O` of every joint in model space. |
| `public IReadOnlyList<Vector3> RestPositions { get; }` | Rest world positions `P_rest` of every joint in model space, metres. |
| `public IReadOnlyList<float> BoneLengths { get; }` | Rest distance in metres from each joint to its parent (`0` for the root). |
| `public Pose RestPose { get; }` | Cached rest `Pose` with precomputed model-space joint positions. |
| `public Skeleton Skeleton { get; }` | The skeleton this rest-pose bundle was computed from. |
| `public Vector3 RootPosition { get; }` | Rest world position of the root joint (`Hips`), in metres. |
| `public float Height { get; }` | Character height from `SkeletonDefinition.Height`, in metres. |
| `public float HipHeight { get; }` | Rest height of the root joint (`Hips`) above the ground plane, in metres. |

### `CharacterRetargetConfig`

Per-character retarget configuration reused across all clips played through a `CharacterRetargetProfile`.

```csharp
public sealed class VrmSomaRetarget.Retarget.CharacterRetargetConfig
```

| Member | Summary |
| --- | --- |
| `public CharacterRetargetConfig()` |  |
| `public BodyOrientationOptions? BodyOrientation { get; init; }` | Optional upper-body and pelvis orientation coordination pass (`BodyOrientationCoordinator`) that distributes spine twist and aligns or caps pelvis-to-chest yaw while preserving upper-body facing. `null` (default) leaves pelvis and spine rotations unchanged. |
| `public CollisionAwarenessOptions? CollisionAwareness { get; init; }` | Optional body–environment collision-awareness pass (`CollisionAwarenessSolver`) that pushes penetrating torso, arm, or leg proxies out of host-supplied `EnvironmentObstacle` shapes. `null` (default) leaves poses unchanged. |
| `public ContactBlendOptions? ContactBlend { get; init; }` | Optional contact-aware constraint blending pass (`ContactBlender`) that blends foot-contact IK, hand-contact IK, and two-hand constraint solves over the raw retargeted pose using onset/release ramps and weights. `null` (default) keeps unblended solves. |
| `public ContactIkOptions? ContactIk { get; init; }` | Optional foot-contact IK / in-place / sole-plane floor-clamp options. `null` keeps pure forward-kinematics retargeting. |
| `public HandContactOptions? HandContactIk { get; init; }` | Optional hand-contact IK options (analytic two-bone arm IK for table rests, armrests, props, or two-handed holds). `null` (default) leaves arms on pure FK retargeting. |
| `public JointLimitOptions? JointLimits { get; init; }` | Optional anatomical joint-limit pass (`JointLimitSolver`) applied after retargeting and additive IK passes. `null` (default) leaves poses unclamped. |
| `public MotionSmoothingOptions? MotionSmoothing { get; init; }` | Optional contact-safe temporal motion smoothing pass (`MotionSmoother`) applied after IK solves and before joint limits. `null` (default) leaves poses unsmoothed. |
| `public SomaRestReference? RestReferenceOverride { get; init; }` | Optional override for the SOMA rest reference used when interpreting 30-joint `SomaClip` frames. `null` honours each clip's own `SomaClip.RestReference`. |
| `public bool ApplyRootMotion { get; init; }` | When `true` (default), root horizontal translation from the clip is preserved (scaled by hip-height ratio). When `false`, horizontal root X/Z is locked to the character's rest hips X/Z while preserving vertical root height (Y) and all joint rotations. |
| `public bool UseSoma77Expansion { get; init; }` | When `true`, 30-joint `SomaClip` inputs are expanded onto the 77-joint SOMA skeleton using the relaxed-hands template so all 30 VRM finger bones articulate. Defaults to `false`. |
| `public static CharacterRetargetConfig Default { get; }` | Default configuration: pure FK retargeting, root motion enabled, 30-joint SOMA path. |

### `CharacterRetargetProfile`

Per-character retargeting profile that binds a character's canonical `CharacterRetargetProfile.Skeleton`, caches its rest pose once, stores its `CharacterRetargetConfig`, and provides a lightweight named clip registry (the seam for an external Animation Library).

```csharp
public sealed class VrmSomaRetarget.Retarget.CharacterRetargetProfile
```

| Member | Summary |
| --- | --- |
| `public CharacterRetargetProfile(string characterId, Skeleton skeleton, CharacterRetargetConfig? config = null)` | Creates a character profile for `skeleton`, caching its rest pose and proportion metrics once for reuse across all clips and frames. |
| `public CharacterRetargetConfig Config { get; }` | Default per-character retarget configuration applied to clips played on this profile. |
| `public IReadOnlyCollection<string> RegisteredClipIds { get; }` | Identifiers of all clips currently registered on this profile's clip registry. |
| `public IReadOnlyList<Quaternion> RestLocalRotations { get; }` | Cached per-joint rest local rotations. |
| `public IReadOnlyList<Quaternion> RestWorldRotations { get; }` | Cached per-joint rest world rotations. |
| `public IReadOnlyList<Vector3> RestLocalPositions { get; }` | Cached per-joint rest local positions in metres. |
| `public IReadOnlyList<Vector3> RestWorldPositions { get; }` | Cached per-joint rest world positions in metres. |
| `public Pose CachedRestPose { get; }` | Cached canonical rest pose computed once at profile creation. |
| `public RuntimeDiagnosticsCollector? Diagnostics { get; set; }` | Optional runtime diagnostics collector. When set, clip transfer diagnostics from `CharacterRetargetProfile.CreatePlayer(VrmSomaRetarget.Soma.SomaClip,VrmSomaRetarget.Retarget.CharacterRetargetConfig)` / `CharacterRetargetProfile.RegisterClip(System.String,VrmSomaRetarget.Soma.SomaClip,VrmSomaRetarget.Retarget.CharacterRetargetConfig)` are forwarded automatically, and `CharacterRetargetProfile.CreateCrossfader` inherits the collector. |
| `public Skeleton Skeleton { get; }` | Canonical target skeleton bound to this character. |
| `public float HeightMetres { get; }` | Character height in metres from the canonical skeleton definition. |
| `public float HipHeightMetres { get; }` | Character rest hips height above ground in metres. |
| `public float SomaRootScale { get; }` | Target-to-SOMA hip height ratio (`HipHeightMetres / SomaAdapter.Skeleton.HipHeight`). |
| `public string CharacterId { get; }` | Stable identifier for this character profile. |
| `public RuntimeClipCrossfader CreateCrossfader()` | Allocates a `RuntimeClipCrossfader` bound to this character's skeleton and collector. |
| `public RuntimeClipPlayer CreatePlayer(Soma77Clip clip, CharacterRetargetConfig? configOverride = null)` | Retargets a 30-joint `SomaClip` onto this character using `CharacterRetargetProfile.Config` (or `configOverride`) and returns a ready-to-sample `RuntimeClipPlayer`. |
| `public RuntimeClipPlayer CreatePlayer(SomaClip clip, CharacterRetargetConfig? configOverride = null)` | Retargets a native 77-joint `Soma77Clip` onto this character using `CharacterRetargetProfile.Config` (or `configOverride`) and returns a ready-to-sample `RuntimeClipPlayer`. |
| `public RuntimeClipPlayer RegisterClip(string clipId, Soma77Clip clip, CharacterRetargetConfig? configOverride = null)` | Retargets and registers a 30-joint `SomaClip` in this profile's clip registry. |
| `public RuntimeClipPlayer RegisterClip(string clipId, SomaClip clip, CharacterRetargetConfig? configOverride = null)` | Retargets and registers a native 77-joint `Soma77Clip` in this profile's clip registry. |
| `public RuntimeClipPlayer RegisterClip(string clipId, VrmaClip vrmaClip)` | Registers an imported `VrmaClip` in this profile's clip registry. |
| `public RuntimePoseBuffer CreatePoseBuffer()` | Allocates a reusable `RuntimePoseBuffer` sized for this character's skeleton. |
| `public bool RemoveClip(string clipId)` | Removes a clip from this profile's registry. Returns true if it was present. |
| `public bool TryGetClip(string clipId, out RuntimeClipPlayer? player)` | Looks up a previously registered clip player by `clipId`. |
| `public int ValidateSkeleton(RuntimeDiagnosticsCollector diagnostics)` | Checks this profile's canonical `CharacterRetargetProfile.Skeleton` for missing required humanoid bones and reports each missing bone once under `DiagnosticCodes.RuntimeMissingBone` to `diagnostics`. Returns the number of missing-bone diagnostics reported. |
| `public static CharacterRetargetProfile FromVrmModel(VrmModel model, string? characterId = null, CharacterRetargetConfig? config = null)` | Creates a `CharacterRetargetProfile` directly from a valid `VrmModel` loaded by `VrmAdapter`. |
| `public void ClearClips()` | Clears all clips registered on this profile. |

### `CollisionAwarenessOptions`

Options for the opt-in body–environment collision-awareness pass (`CollisionAwarenessSolver`).

```csharp
public sealed class VrmSomaRetarget.Retarget.CollisionAwarenessOptions
```

| Member | Summary |
| --- | --- |
| `public CollisionAwarenessOptions()` |  |
| `public CollisionProfileDocument? Profile { get; init; }` | Optional fitted character collision profile (`CollisionProfileDocument`). When `null`, deterministic default body proxies are derived directly from the target `Skeleton` segment lengths and hip height. |
| `public IReadOnlyList<EnvironmentObstacle>? Obstacles { get; init; }` | Environment obstacles to evaluate against the character's collision proxies. |
| `public bool Enable { get; init; }` | Master opt-in switch. When `false`, `CollisionAwarenessSolver` returns poses unchanged. Defaults to `true` when an options object is explicitly supplied. |
| `public bool HasActiveObstacles { get; }` | True when `CollisionAwarenessOptions.Enable` is set and at least one enabled obstacle is present. |
| `public bool ResolveArms { get; init; }` | Priority 2: adjust arms via analytic two-bone IK when upper-arm, forearm, or hand proxies penetrate an obstacle. Defaults to `true`. |
| `public bool ResolveLegs { get; init; }` | Priority 3: adjust legs via analytic two-bone IK when thigh, shin, or foot proxies penetrate a non-floor obstacle. Defaults to `true`. |
| `public bool ResolveRoot { get; init; }` | Priority 1: push root translation minimally along the obstacle outward normal when pelvis, torso, or head proxies penetrate an obstacle. Defaults to `true`. |
| `public bool RespectFloorContacts { get; init; }` | When `true` (default), obstacles marked `EnvironmentObstacle.IsFloor` do not trigger leg IK pushes and root pushes will not push the hips downward past the current root height when a floor obstacle is present, keeping floor contact under the ownership of `FootContactSolver`. |
| `public float DiagnosticToleranceMetres { get; init; }` | Residual penetrations exceeding this threshold (in metres) after bounded resolution emit `DiagnosticCodes.CollisionPenetrationResidual`. Defaults to `0.003` m (3 mm). |
| `public float MaxLimbCorrectionMetres { get; init; }` | Maximum cumulative limb endpoint displacement allowed per arm or leg to clear limb penetrations via analytic two-bone IK, in metres. Defaults to `0.20` m. |
| `public float MaxRootCorrectionMetres { get; init; }` | Maximum cumulative root translation displacement allowed per pose to clear torso, pelvis, or head penetrations, in metres. Defaults to `0.15` m. |
| `public float PenetrationToleranceMetres { get; init; }` | Penetration depths at or below this threshold (in metres) are treated as resolved and do not trigger corrective motion. Defaults to `0.002` m (2 mm). |
| `public int MaxIterations { get; init; }` | Maximum solver refinement passes per frame (`1..8`). Defaults to `3`. |
| `public static CollisionAwarenessOptions Default { get; }` | Default options (`CollisionAwarenessOptions.Enable` = `true` with empty obstacle list, so no adjustments occur until obstacles are supplied). |

### `CollisionAwarenessSolver`

Deterministic, opt-in body–environment collision-awareness solver. Evaluates the character's collision proxies (either a fitted `CollisionProfileDocument` or default canonical skeleton proxies) against host-supplied `EnvironmentObstacle` shapes in the posed frame and applies minimal bounded resolution in priority order: (1) root/torso push, (2) arm two-bone IK push, (3) non-floor leg two-bone IK push.

```csharp
public static class VrmSomaRetarget.Retarget.CollisionAwarenessSolver
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> ResolveClip(Skeleton target, IReadOnlyList<Pose> poses, CollisionAwarenessOptions? options = null, IList<ClipDiagnostic>? diagnostics = null)` | Resolves body–environment penetrations across every frame of a pose sequence. When disabled or no obstacles are active, returns `poses` unchanged. |
| `public static Pose ResolvePose(Skeleton target, Pose pose, CollisionAwarenessOptions? options = null, IList<Diagnostic>? diagnostics = null)` | Resolves body–environment penetrations on a single canonical `pose`. When `options` is `null`, disabled, has no active obstacles, or no proxy penetrates beyond `CollisionAwarenessOptions.PenetrationToleranceMetres`, returns `pose` unchanged. |
| `public static bool ResolveBuffer(RuntimePoseBuffer buffer, CollisionAwarenessOptions? options = null, RuntimeDiagnosticsCollector? diagnostics = null)` | Resolves body–environment penetrations directly inside a live `RuntimePoseBuffer`. Allocates zero heap memory on collision-free frames and during steady-state resolution when no residual diagnostic is emitted. Returns `true` if the pose was modified. |
| `public static float MeasureMaxPenetration(RuntimePoseBuffer buffer, CollisionAwarenessOptions? options)` | Measures the maximum body–environment penetration depth (in metres, `>= 0`) for `pose` against `options`. Returns `0` when disabled or when no proxy penetrates an obstacle. |
| `public static float MeasureMaxPenetration(Skeleton target, Pose pose, CollisionAwarenessOptions? options)` | Measures the maximum body–environment penetration depth (in metres, `>= 0`) on a live `RuntimePoseBuffer` with zero heap allocations. |

### `CompressedClip`

Compact, error-bounded representation of a retargeted animation clip storing bit-packed smallest-three quantized joint rotations, bounding-box quantized root translations, and per-track reduced keyframes. Supports full decompression, direct zero-allocation runtime sampling into a `RuntimePoseBuffer`, and deterministic binary serialization.

```csharp
public sealed class VrmSomaRetarget.Retarget.CompressedClip
```

| Member | Summary |
| --- | --- |
| `public CompressionOptions Options { get; }` | Options used to compress this clip. |
| `public CompressionStatistics Statistics { get; }` | Measured size reduction and reconstruction error statistics. |
| `public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }` | Clip-level diagnostics carried from the source transfer. |
| `public Skeleton Target { get; }` | The target skeleton whose joint hierarchy this compressed clip encodes. |
| `public bool BodyOrientationApplied { get; }` | Whether upper-body / pelvis orientation coordination had been applied to the compressed clip. |
| `public bool CollisionAwarenessApplied { get; }` | Whether body–environment collision awareness had been applied to the compressed clip. |
| `public bool ContactBlendApplied { get; }` | Whether contact-aware constraint blending had been applied to the compressed clip. |
| `public bool ContactIkApplied { get; }` | Whether foot-contact IK or floor clamp had been applied to the compressed clip. |
| `public bool HandContactIkApplied { get; }` | Whether hand-contact IK had been applied to the compressed clip. |
| `public bool JointLimitsApplied { get; }` | Whether anatomical joint limits had been applied to the compressed clip. |
| `public bool MotionSmoothingApplied { get; }` | Whether temporal motion smoothing had been applied to the compressed clip. |
| `public bool Soma77Applied { get; }` | Whether the SOMA-77 finger path had been used for the compressed clip. |
| `public float DurationSeconds { get; }` | Clip duration in seconds (`(FrameCount - 1) / Fps`, or 0 for a single-frame clip). |
| `public float Fps { get; }` | Frame rate of the clip in frames per second. |
| `public float RootScale { get; }` | Target-to-source hip height ratio carried from the source transfer. |
| `public int FrameCount { get; }` | Total frame count of the uncompressed clip. |
| `public string? Name { get; }` | Optional clip name. |
| `public IReadOnlyList<Pose> Decompress()` | Decompresses every frame of this clip into sign-continuous canonical `Pose` instances. |
| `public Pose DecompressFrame(int frameIndex)` | Decompresses a single frame `frameIndex` into a canonical `Pose` with forward-kinematics positions. |
| `public RuntimeClipPlayer CreatePlayer()` | Creates a `RuntimeClipPlayer` backed directly by this compressed clip (no full-clip decompression). |
| `public byte[] ToBytes()` | Serializes this compressed clip into a deterministic, self-contained little-endian binary payload (`VSMC` v1). The returned byte length matches `CompressionStatistics.CompressedBytes`. |
| `public int GetJointKeyframeCount(int jointIndex)` | Returns the number of kept keyframes stored for joint `jointIndex`. |
| `public static CompressedClip FromBytes(ReadOnlySpan<byte> data, Skeleton target)` | Restores a `CompressedClip` from a binary payload previously produced by `CompressedClip.ToBytes` for the matching `target` skeleton. |
| `public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop = false, float playbackSpeed = 1f)` | Samples this compressed clip directly at `timeSeconds` into `destination` without decompressing the full clip and with zero heap allocations. |

### `CompressionOptions`

Configuration for opt-in animation compression (`AnimationCompressor`). Controls smallest-three quaternion quantization, bounding-box root-translation quantization, constant-track collapsing, and error-bounded keyframe reduction.

```csharp
public sealed class VrmSomaRetarget.Retarget.CompressionOptions
```

| Member | Summary |
| --- | --- |
| `public CompressionOptions()` |  |
| `public IReadOnlyDictionary<HumanoidJoint, float>? PerJointMaxAngularErrorDegrees { get; init; }` | Optional per-joint angular error bound overrides in degrees (`>= 0`). Joints absent from this dictionary use `CompressionOptions.MaxAngularErrorDegrees`. |
| `public bool CollapseConstantTracks { get; init; }` | When `true` (default), collapses any track whose frames all remain within the error bound of a single quantized sample to one keyframe. |
| `public bool EnableKeyframeReduction { get; init; }` | When `true` (default), drops intermediate keyframes per joint track and on the root track using iterative Douglas–Peucker simplification whenever slerp/lerp reconstruction between quantized endpoints remains within the error bounds. |
| `public float MaxAngularErrorDegrees { get; init; }` | Maximum allowed rotation reconstruction error in degrees across every joint and every frame (`>= 0`, default `0.1°`). Set to `0` for lossless exact-float storage. |
| `public float MaxRootPositionErrorMetres { get; init; }` | Maximum allowed Euclidean root-translation reconstruction error in metres across every frame (`>= 0`, default `0.001 m` = 1 mm). Set to `0` for lossless exact-float root storage. |
| `public int QuaternionBits { get; init; }` | Target bits per component for smallest-three quaternion quantization (range `[8, 16]`, default `12`, corresponding to `2 + 3 * QuaternionBits` bits per stored keyframe). Automatically promoted if required to satisfy `CompressionOptions.MaxAngularErrorDegrees`. |
| `public int RootPositionBits { get; init; }` | Target bits per axis for root-translation bounding-box quantization (range `[8, 24]`, default `16`). Automatically promoted if required to satisfy `CompressionOptions.MaxRootPositionErrorMetres`. |
| `public static CompressionOptions Compact { get; }` | Compact preset: 10-bit smallest-three quaternions (32 bits/keyframe), 14-bit root, 0.35° / 2 mm error bounds. |
| `public static CompressionOptions Default { get; }` | Balanced default preset: 12-bit smallest-three quaternions, 16-bit root, 0.1° / 1 mm error bounds. |
| `public static CompressionOptions HighPrecision { get; }` | High-precision preset: 16-bit smallest-three quaternions, 16-bit root, 0.01° / 0.2 mm error bounds. |

### `CompressionStatistics`

Measured size and reconstruction-error statistics produced by `AnimationCompressor`.

```csharp
public sealed class VrmSomaRetarget.Retarget.CompressionStatistics
```

| Member | Summary |
| --- | --- |
| `public HumanoidJoint? WorstErrorJoint { get; }` | Joint semantic that incurred `CompressionStatistics.MaxAngularErrorDegrees`, or `null` when empty. |
| `public double CompressedBitsPerJointFrame { get; }` | Total compressed payload bits (header + tables + root + rotations) divided by `FrameCount * JointCount`. |
| `public double CompressedRotationBitsPerJointFrame { get; }` | Rotation-only compressed payload bits (rotation bitstream + keyframe index tables) divided by `FrameCount * JointCount`. |
| `public double CompressionRatio { get; }` | Size reduction ratio (`UncompressedBytes / CompressedBytes`). |
| `public double MaxAngularErrorDegrees { get; }` | Exact measured maximum angular reconstruction error across all frames and joints, in degrees. |
| `public double MaxRootPositionErrorMetres { get; }` | Exact measured maximum Euclidean root-translation error across all frames, in metres. |
| `public double MeanAngularErrorDegrees { get; }` | Mean angular reconstruction error across all frames and joints, in degrees. |
| `public double UncompressedBitsPerJointFrame { get; }` | Uncompressed payload bits divided by `FrameCount * JointCount`. |
| `public int CompressedBytes { get; }` | Exact self-contained compressed payload size in bytes (matches `CompressedClip.ToBytes` length). |
| `public int ConstantJointTracks { get; }` | Number of joint tracks collapsed to a single constant keyframe. |
| `public int EffectiveQuaternionBits { get; }` | Actual bits per smallest-three quaternion component used (`8..16`), or `32` when exact IEEE-754 float32 storage was selected to meet a very tight angular bound. |
| `public int EffectiveRootPositionBits { get; }` | Actual bits per axis used for root translation (`0` when static, `8..24` when bounding-box quantized, or `32` for exact float32 storage). |
| `public int FrameCount { get; }` | Number of frames in the clip. |
| `public int JointCount { get; }` | Number of joints in the target skeleton. |
| `public int RootKeyframes { get; }` | Number of keyframes stored for the root-translation track. |
| `public int TotalRotationKeyframes { get; }` | Total rotation keyframes stored across all joint tracks. |
| `public int TotalUncompressedRotationSamples { get; }` | Total uncompressed rotation samples (`FrameCount * JointCount`). |
| `public int UncompressedBytes { get; }` | Raw uncompressed pose payload size in bytes: `FrameCount * (JointCount * 16 + 12)`. |
| `public int WorstErrorFrame { get; }` | Zero-based frame index that incurred `CompressionStatistics.MaxAngularErrorDegrees`. |

### `ContactBlendCurve`

Shaping curve used by `ContactBlender` to ease contact-solver corrections in and out over onset and release ramps.

```csharp
public enum VrmSomaRetarget.Retarget.ContactBlendCurve
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Linear` | `0` | Linear ramp `f(u) = u`. |
| `SmoothStep` | `1` | Cubic Hermite smooth-step `f(u) = 3u^2 - 2u^3` with zero slope at both ends. |
| `Cosine` | `2` | Cosine ease `f(u) = (1 - cos(pi * u)) / 2` with zero slope at both ends. |

### `ContactBlendOptions`

Opt-in options for contact-aware constraint blending (`ContactBlender`). Controls how contact-resolved poses (foot-contact IK, hand-contact IK, two-hand constraints, and body/root adjustments) are blended over the raw retargeted pose using time-varying weights and onset/release ramps so contacts do not snap.

```csharp
public sealed class VrmSomaRetarget.Retarget.ContactBlendOptions
```

| Member | Summary |
| --- | --- |
| `public ContactBlendOptions()` |  |
| `public ContactBlendCurve Curve { get; init; }` | Shaping curve evaluated across the onset and release ramps. Defaults to `ContactBlendCurve.SmoothStep`. |
| `public IReadOnlyDictionary<HumanoidJoint, float>? JointWeights { get; init; }` | Optional per-joint multiplier overrides in `[0, 1]`. When a joint is present in this dictionary, its effective contact blend weight is multiplied by the entry. |
| `public IReadOnlyList<float>? FrameWeights { get; init; }` | Optional clip-aligned per-frame scalar weight or contact-confidence signal in `[0, 1]`. When provided, its length must equal the clip frame count and it modulates the contact blend weight on each frame. |
| `public bool Enable { get; init; }` | Master switch for contact-aware blending. When `ContactBlendOptions` is `null` or `Enable` is `false`, no blending runs and output is bit-identical to the unblended solve. Defaults to `true` on constructed instances. |
| `public float FootWeight { get; init; }` | Weight multiplier in `[0, 1]` applied to left and right leg/foot contact chains. Defaults to `1.0`. |
| `public float HandWeight { get; init; }` | Weight multiplier in `[0, 1]` applied to left and right arm/hand contact chains (including two-hand coordination constraints). Defaults to `1.0`. |
| `public float RootWeight { get; init; }` | Weight multiplier in `[0, 1]` applied to root translation and torso/hips body adjustments driven by active contacts. Defaults to `1.0`. |
| `public float Weight { get; init; }` | Global blend weight multiplier in `[0, 1]`: `0` keeps the raw retargeted pose, `1` applies the full contact-resolved pose on active plateaus. Defaults to `1.0`. |
| `public int EaseInFrames { get; init; }` | Number of frames used to ramp a contact weight from `0` to plateau at each contact onset (`>= 0`). Defaults to `4` frames (~133 ms at 30 fps). |
| `public int EaseOutFrames { get; init; }` | Number of frames used to ramp a contact weight from plateau back to `0` at each contact release (`>= 0`). Defaults to `4` frames (~133 ms at 30 fps). |
| `public static ContactBlendOptions Default { get; }` | Default enabled contact-blend options: full plateau weight (`1.0`), 4-frame smooth-step ease-in and ease-out ramps on every contact onset and release. |

### `ContactBlender`

Deterministic contact-aware constraint blender that blends a contact-resolved pose or clip (from `FootContactSolver`, `HandContactSolver`, two-hand constraints, or any external contact solver) over the raw retargeted pose using time-varying per-chain weights and smooth onset/release ramps.

```csharp
public static class VrmSomaRetarget.Retarget.ContactBlender
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> BlendClip(Skeleton target, IReadOnlyList<Pose> rawPoses, IReadOnlyList<Pose> solvedPoses, ContactBlendOptions? options = null, IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? activeContactsPerFrame = null)` | Blends a contact-resolved clip `solvedPoses` over the raw retargeted clip `rawPoses` per limb contact chain (left leg, right leg, left arm, right arm) and body/root using onset/release ramps and optional per-frame or per-joint weights. When `options` is `null` or `ContactBlendOptions.Enable` is `false`, returns `solvedPoses` unchanged. |
| `public static Pose BlendPose(Skeleton target, Pose rawPose, Pose solvedPose, IReadOnlyDictionary<HumanoidJoint, float> jointWeights, float rootWeight)` | Blends a contact-resolved pose `solvedPose` over `rawPose` at uniform rotation weight `weight` (`0` = raw, `1` = solved) using shortest-arc quaternion slerp and linear root translation interpolation. |
| `public static Pose BlendPose(Skeleton target, Pose rawPose, Pose solvedPose, float weight, float? rootWeight = null)` | Blends a contact-resolved pose `solvedPose` over `rawPose` using per-joint weights from `jointWeights` (joints absent from the dictionary use weight `0`, preserving the raw pose) and `rootWeight` for root translation. |
| `public static float EvaluateCurve(float t, ContactBlendCurve curve = ContactBlendCurve.SmoothStep)` | Evaluates the shaping curve `curve` at normalized progress `t` (clamped to `[0, 1]`). |
| `public static float StepWeight(float currentWeight, float targetWeight, float deltaTimeSeconds, float easeInSeconds, float easeOutSeconds)` | Advances a live scalar contact blend weight monotonically toward `targetWeight` over `deltaTimeSeconds` using separate rise (`easeInSeconds`) and fall (`easeOutSeconds`) durations. Suitable for zero-allocation real-time playback loops paired with `ContactBlender.EvaluateCurve(System.Single,VrmSomaRetarget.Retarget.ContactBlendCurve)` and `ContactBlender.BlendBuffer(VrmSomaRetarget.Retarget.RuntimePoseBuffer,VrmSomaRetarget.Retarget.RuntimePoseBuffer,VrmSomaRetarget.Retarget.RuntimePoseBuffer,System.Single,System.Nullable{System.Single})`. |
| `public static float[] ComputeRampWeights(IReadOnlyList<bool> activeMask, int easeInFrames, int easeOutFrames, ContactBlendCurve curve = ContactBlendCurve.SmoothStep)` | Computes deterministic per-frame ramp weights in `[0, 1]` from a boolean contact activity mask. Inactive frames stay at `0`; each contiguous active interval ramps in over `easeInFrames` on onset (when starting after frame 0), holds at `1` through its interior, and ramps out over `easeOutFrames` on release (when ending before the final frame). |
| `public static void BlendBuffer(RuntimePoseBuffer rawBuffer, RuntimePoseBuffer solvedBuffer, RuntimePoseBuffer destination, ReadOnlySpan<float> jointWeights, float rootWeight)` | Blends `solvedBuffer` over `rawBuffer` into `destination` in place with zero heap allocations. `destination` may safely alias `rawBuffer` or `solvedBuffer`. |
| `public static void BlendBuffer(RuntimePoseBuffer rawBuffer, RuntimePoseBuffer solvedBuffer, RuntimePoseBuffer destination, float weight, float? rootWeight = null)` | Blends `solvedBuffer` over `rawBuffer` into `destination` in place with zero heap allocations using per-joint weights indexed in `Skeleton` joint order (`jointWeights.Length == Skeleton.JointCount`). `destination` may safely alias `rawBuffer` or `solvedBuffer`. |

### `ContactIkOptions`

Options for the optional foot-contact solve: the two-bone leg IK (hip-knee-ankle), the planted-foot anchor, the E32 root-height correction (low-pass filtered) and the blend in and out.

```csharp
public sealed class VrmSomaRetarget.Retarget.ContactIkOptions
```

| Member | Summary |
| --- | --- |
| `public ContactIkOptions()` |  |
| `public ContactTolerances Tolerances { get; init; }` | Contact tolerances of the E31 fallback (defaults: 0.02 m / 0.03 m / 0.15 m/s). |
| `public IReadOnlyDictionary<HumanoidJoint, float>? Weights { get; init; }` | Per-foot IK weights for `HumanoidJoint.LeftFoot` and `HumanoidJoint.RightFoot`, each in `[0, 1]`. A missing entry is 1; 0 plants no foot on that side. Any other key is rejected. |
| `public Vector3? GroundVelocity { get; init; }` | The horizontal velocity of the ground relative to the model's fixed horizontal frame, metres per second, used when `ContactIkOptions.InPlace` is `true`: for a walk advancing along +Z the ground moves along −Z, so the value is `(0, 0, −speed)`. It must be finite and horizontal (Y = 0). `null` (the default) derives it from the clip as the stance-foot consensus of the height-band contact joint-frames (`FootContactSolver.ResolveGroundVelocity(VrmSomaRetarget.Soma.SomaClip,VrmSomaRetarget.Canonical.Skeleton,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.Pose},VrmSomaRetarget.Retarget.ContactIkOptions)`). A value set while `ContactIkOptions.InPlace` is `false` is rejected. |
| `public bool AllowFootRoll { get; init; }` | When `true`, distinguishes heel-strike (foot-only), flat-foot (foot + toes), and toe-off (toes-only) sub-phases inside each planted interval: flat-foot locks to the mean stance orientation, heel-strike lets the foot pitch into the flat anchor around the pinned ankle, and toe-off lets the heel roll up around the pinned ball/toes pivot. Default `false` (constant mean foot orientation over the interval). |
| `public bool Enable { get; init; }` | Master switch of the planted-contact solve; `false` leaves the poses on the IK-off transfer path unless `ContactIkOptions.FloorClamp` is also `true`. |
| `public bool FloorClamp { get; init; }` | The floor-clamp pass: after the planted-foot solve, each foot whose sole points (the rest floor points under the foot and toe joints, carried by the foot's current world orientation) lie below the floor is lifted until the lowest sole point reaches `y = 0` (the leg is solved at full weight with the foot world orientation kept, the knee kept on the FK knee's side of the hip-to-target line and the thigh's front used when the FK knee is near-straight). The pass is independent of the planted-contact classification, so it also lifts feet that are below the floor while swinging or while the source motion itself is below the floor; it can be combined with the planted solve or used alone (`Enable = false, FloorClamp = true`). Default `false`: the poses are unchanged. |
| `public bool FollowSourceBlendHeight { get; init; }` | When `true`, blend-in and blend-out frames follow the source foot's ankle height (plus decaying toe offset) instead of holding the flat planted interval's edge height, avoiding resistance against heel lift during toe-off or foot descent before landing. Default `false` (`ContactIkOptions.InPlace` always follows source height on blend frames). |
| `public bool InPlace { get; init; }` | Whether the clip is in place (the root is fixed horizontally and the ground moves backwards under the character) instead of a root-motion clip. When `true` the planted-contact rule is evaluated in the ground frame — the contact-joint speed subtracts `ContactIkOptions.GroundVelocity` — and the planted-foot anchors are held in that frame, moving with the ground. When `false` (the default) the solve keeps its root-motion behaviour: speeds and anchors are measured in the fixed model-space frame. In this mode the blend frames follow the source foot's ankle height rather than holding the planted interval's height (the root-motion path still holds it), so a blend-out does not pull a nearly straight leg toward a held low ankle while the source heel lifts. |
| `public bool SmoothBlendRamp { get; init; }` | When `true`, shapes the `ContactIkOptions.BlendFrames` onset and release ramps with a cubic Hermite smooth-step curve (`3u^2 - 2u^3`) instead of a piecewise-linear ramp, removing slope discontinuities at stance entry and exit. Default `false` (linear ramp). |
| `public float HysteresisHeight { get; init; }` | Height hysteresis margin for the E31 fallback, metres: a joint that is already planted stays planted this far outside the E31 band. |
| `public float HysteresisVelocity { get; init; }` | Speed hysteresis margin for the E31 fallback, metres per second: a joint that is already planted stays planted up to this much faster than the E31 velocity tolerance. |
| `public float MaxRootReachDropMetres { get; init; }` | Maximum vertical pelvis/root drop (in metres, `>= 0`) allowed to keep planted feet within leg reach (`ContactIkOptions.MinKneeBendDegrees`) during wide running strides, deep landings, or straight-leg stand-ups. The required drop is shaped with a smooth-step ramp envelope over `ContactIkOptions.BlendFrames` so the pelvis never pops. Default `0` (disabled; uses only the E32 root-height shift). |
| `public float MinKneeBendDegrees { get; init; }` | Smallest knee bend kept by the extension clamp, in degrees: the reach is clamped so the knee never straightens past this bend and does not pop. Default 4; 0 disables the clamp and allows a fully straight leg. |
| `public float RootHeightSmoothing { get; init; }` | First-order low-pass coefficient for the E32 root-height correction, in `(0, 1]`: `shift[f] = shift[f-1] + alpha * (raw[f] - shift[f-1])`, run forward then backward so the filter is zero-phase. 1 applies the correction unfiltered; the default 0.6 smooths it. |
| `public int BlendFrames { get; init; }` | Frames over which the IK weight ramps from 0 to 1 before a planted interval and back to 0 after it. 3 to 5 frames are the recommended values; the default is 5. |
| `public int MaxGapMergeFrames { get; init; }` | Maximum unplanted gap length (in frames) bridged between two consecutive planted intervals of the same foot (`>= 0`). Bridging 1–2 frame dropout flickers during heel-to-toe roll or landing bounce keeps one continuous anchor instead of fracturing into conflicting anchors. Applied before `ContactIkOptions.MinContactFrames`. Default `0` (no bridging). |
| `public int MinContactFrames { get; init; }` | Minimum contiguous planted-interval length (in frames) required before a foot interval is anchored (`>= 1`). Values above 1 filter out spurious 1–2 frame running or landing contact chatter blips that would otherwise cause sudden knee snaps. Default `1` (preserves every interval). |
| `public static ContactIkOptions Default { get; }` | The default options (planted solve on, floor clamp off, 5 blend frames, 0.6 root smoothing, 4 degree minimum knee bend, 1 mm / 0.005 m/s hysteresis). |
| `public static ContactIkOptions Stabilized { get; }` | Locomotion-stabilized preset tuned for walking, running, and landing: enables smooth reach-preserving pelvis drop (up to 60 mm) and source-following blend-in/out height while preserving all planted contact intervals. Combine with `ContactIkOptions.MinContactFrames`, `ContactIkOptions.MaxGapMergeFrames`, `ContactIkOptions.SmoothBlendRamp`, or `ContactIkOptions.AllowFootRoll` for noisy high-speed running or articulated toe-off clips. |
| `public float WeightFor(HumanoidJoint foot)` | The IK weight of one foot; 1 when no entry is given, 0 when the entry is 0. |

### `FootContactSolver`

The foot-contact solve: contact classification with the E31 hysteresis fallback, per-foot planted intervals with the planted-foot anchor, the E32 root-height correction (low-pass filtered) and an analytic two-bone hip-knee-ankle IK with the knee direction taken from the FK pose, a near-full- extension clamp, the landed foot orientation kept and a linear blend in and out.

```csharp
public static class VrmSomaRetarget.Retarget.FootContactSolver
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<HumanoidJoint> ContactJoints { get; }` | The four SOMA contact joints, in the order the E31 rule and the metrics use. |
| `public static IReadOnlyList<IReadOnlyCollection<HumanoidJoint>> ResolvePlantedContacts(SomaClip clip, Skeleton source, IReadOnlyList<Pose> sourcePoses, ContactIkOptions? options = null)` | Resolves the planted contact set of every frame of `clip`: the producer's label when the frame carries one (its `SomaClip.ContactLabelsPerFrame` entry, or the planted set of the phase that covers it), otherwise the E31 classification of the source pose with hysteresis. A joint that is already planted stays planted while its gap lies within the E31 height band widened by `ContactIkOptions.HysteresisHeight` and its speed is at most the E31 velocity tolerance plus `ContactIkOptions.HysteresisVelocity`. |
| `public static IReadOnlyList<Pose> Solve(SomaClip clip, Skeleton source, IReadOnlyList<Pose> sourcePoses, Skeleton target, IReadOnlyList<Pose> targetPoses, ContactIkOptions? options = null)` | Solves the foot contacts on `targetPoses`: every planted leg is driven by a two-bone IK to its anchored foot target, the root height carries the filtered E32 shift and the IK is blended in and out over the blend frames. Returns new poses; the inputs are not changed. |
| `public static Vector3 ResolveGroundVelocity(SomaClip clip, Skeleton source, IReadOnlyList<Pose> sourcePoses, ContactIkOptions? options = null)` | Returns the horizontal ground velocity the solve uses, in metres per second: zero when `ContactIkOptions.InPlace` is `false`; the explicit `ContactIkOptions.GroundVelocity` when one is given; otherwise derived from the clip. |

### `HandContactOptions`

Options for opt-in analytic two-bone arm IK (`HandContactSolver`): places `LeftHand` and/or `RightHand` onto static, frame-span, or per-frame `HandContactTarget`s and optional `TwoHandConstraint`s while preserving natural elbow direction, inter-hand grasp span, and bone lengths.

```csharp
public sealed class VrmSomaRetarget.Retarget.HandContactOptions
```

| Member | Summary |
| --- | --- |
| `public HandContactOptions()` |  |
| `public IReadOnlyList<HandContactTarget>? Targets { get; init; }` | Static or frame-span hand contact targets applied across the clip (bounded by each target's optional `HandContactTarget.StartFrame` and `HandContactTarget.EndFrame`). |
| `public IReadOnlyList<IReadOnlyList<HandContactTarget>?>? TargetsPerFrame { get; init; }` | Optional per-frame hand contact targets aligned with clip frames. When non-null, its length must match the clip frame count; any hand present on frame `f` overrides static `HandContactOptions.Targets` for that hand on frame `f`. |
| `public IReadOnlyList<TwoHandConstraint>? TwoHandConstraints { get; init; }` | Static or frame-span two-hand coordination constraints enforcing a fixed inter-hand grasp span (`TwoHandConstraint.SpanMetres`) across the clip. |
| `public IReadOnlyList<TwoHandConstraint?>? TwoHandConstraintsPerFrame { get; init; }` | Optional per-frame two-hand coordination constraints aligned with clip frames. When non-null, its length must match the clip frame count; a non-null entry on frame `f` takes precedence over static `HandContactOptions.TwoHandConstraints` and single-hand targets on frame `f`. |
| `public bool Enable { get; init; }` | Master switch for hand contact IK. When `false`, poses are left untouched. |
| `public float MinElbowBendDegrees { get; init; }` | Minimum elbow bend angle in degrees kept by the extension clamp so the arm does not lock straight or pop. Must lie in `[0, 45]`; defaults to `4`. |
| `public float ReachToleranceMetres { get; init; }` | Reach shortfall tolerance in metres before `DiagnosticCodes.HandContactOutOfReach` is emitted when clamping an unreachable target. Defaults to `0.005` (5 mm). |
| `public float ShoulderAllowanceDegrees { get; init; }` | Optional clavicle/shoulder (`LeftShoulder` / `RightShoulder`) reach-assist rotation allowance in degrees (`[0, 25]`). Defaults to `0` (torso and shoulders kept fixed). |
| `public int BlendFrames { get; init; }` | Number of frames over which static/span targets and two-hand constraints ramp smoothly from 0 to their weight before `StartFrame` and back to 0 after `EndFrame`. Must lie in `[0, 30]`; defaults to `4`. |
| `public static HandContactOptions Default { get; }` | Default solver parameters with no targets or constraints attached. |

### `HandContactSolver`

Deterministic analytic two-bone arm IK solver (`UpperArm -> LowerArm -> Hand`, with optional subtle clavicle reach allowance) for maintaining hand-to-object, hand-to-surface, and two-hand grasp span contacts while preserving bone lengths, finger curls, and natural elbow bend direction.

```csharp
public static class VrmSomaRetarget.Retarget.HandContactSolver
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> SolveClip(Skeleton target, IReadOnlyList<Pose> poses, HandContactOptions? options, IList<ClipDiagnostic>? diagnostics = null)` | Applies opt-in hand contact IK and two-hand coordination constraints across every frame of `poses` according to `options` (static/span targets and constraints with smooth `HandContactOptions.BlendFrames` ramps and/or per-frame overrides). When `options` is `null`, disabled, or has no targets or constraints, returns `poses` unchanged. |
| `public static Pose SolvePose(Skeleton target, Pose pose, IReadOnlyList<HandContactTarget>? targets, HandContactOptions? options = null, IList<Diagnostic>? diagnostics = null)` | Solves hand contact targets on a single canonical `pose` and returns the adjusted `Pose`. When `targets` is empty or `HandContactOptions.Enable` is `false`, returns `pose` unchanged. Out-of-reach targets are clamped to reach and emit `DiagnosticCodes.HandContactOutOfReach` to `diagnostics`. |
| `public static Pose SolveTwoHandPose(Skeleton target, Pose pose, TwoHandConstraint constraint, HandContactOptions? options = null, IList<Diagnostic>? diagnostics = null)` | Solves a `TwoHandConstraint` on a single canonical `pose`: resolves any geometric span conflict between left and right hand targets, solves both arms with analytic two-bone IK, and emits `DiagnosticCodes.TwoHandSpanUnreachable` if the achieved post-IK span deviates beyond `TwoHandConstraint.SpanToleranceMetres`. |
| `public static bool SolveBuffer(RuntimePoseBuffer buffer, IReadOnlyList<HandContactTarget>? targets, HandContactOptions? options = null, RuntimeDiagnosticsCollector? diagnostics = null)` | Solves hand contact targets directly in place on a live `RuntimePoseBuffer` (recomputing cached world rotations, positions, and deltas) for real-time Unity or engine playback without allocating pose arrays on healthy reachable frames. Returns `true` if at least one arm was modified. |
| `public static bool SolveTwoHandBuffer(RuntimePoseBuffer buffer, TwoHandConstraint constraint, HandContactOptions? options = null, RuntimeDiagnosticsCollector? diagnostics = null)` | Solves a `TwoHandConstraint` directly in place on a live `RuntimePoseBuffer` with zero heap allocations on healthy reachable frames. Returns `true` if at least one arm was modified. |
| `public static void ResolveTwoHandTargets(Vector3 rawLeft, Vector3 rawRight, float spanMetres, float leftDistributionBias, out Vector3 resolvedLeft, out Vector3 resolvedRight)` | Resolves a geometric span conflict between `rawLeft` and `rawRight` by distributing the distance residual `spanMetres - \|\|rawLeft - rawRight\|\|` along the line connecting the two points according to `leftDistributionBias` (`0.5` = symmetric distribution preserving the midpoint; `0` anchors left; `1` anchors right). |

### `HandContactTarget`

A hand contact target in the canonical retarget frame (right-handed, `+Y` up, `+Z` forward, metres) used by `HandContactSolver` to place `HumanoidJoint.LeftHand` or `HumanoidJoint.RightHand` on a surface, prop, armrest, or two-handed hold while maintaining a natural elbow direction.

```csharp
public sealed class VrmSomaRetarget.Retarget.HandContactTarget
```

| Member | Summary |
| --- | --- |
| `public HandContactTarget()` |  |
| `public HumanoidJoint Hand { get; init; }` | Which hand to solve: `HumanoidJoint.LeftHand` or `HumanoidJoint.RightHand`. |
| `public Quaternion? Rotation { get; init; }` | Optional desired model-space world orientation of the hand. When `null`, the solver aligns the palm against `HandContactTarget.SurfaceNormal` (if provided) or preserves the FK hand world orientation. |
| `public Vector3 Position { get; init; }` | Desired model-space position of the hand/wrist joint, in metres. |
| `public Vector3? ElbowPoleHint { get; init; }` | Optional model-space elbow pole direction hint (points in the direction the elbow should bend away from the shoulder-to-hand line). When `null`, preserves the FK elbow bend plane and falls back to an anatomically natural outward-down-back pole if the FK arm is near-straight. |
| `public Vector3? SurfaceNormal { get; init; }` | Optional outward contact surface normal in model space (for example `(0, 1, 0)` for a horizontal table top). Ignored when `HandContactTarget.Rotation` is explicitly specified; when `HandContactTarget.Rotation` is `null`, rotates the FK hand minimally so its palm faces opposite to `HandContactTarget.SurfaceNormal`. |
| `public float Weight { get; init; }` | Blend weight in `[0, 1]` (`1` = full contact, `0` = pure FK). Defaults to `1`. |
| `public int? EndFrame { get; init; }` | Optional inclusive end frame index when used inside `HandContactOptions.Targets` over a clip (`null` means the last frame of the clip). |
| `public int? StartFrame { get; init; }` | Optional inclusive start frame index when used inside `HandContactOptions.Targets` over a clip (`null` means frame 0). |

### `JointLimit`

Anatomical rotation bounds for a single humanoid joint expressed in canonical T-pose model axes (`+X` left, `+Y` up, `+Z` forward) relative to the joint's rest orientation.

```csharp
public sealed class VrmSomaRetarget.Retarget.JointLimit
```

| Member | Summary |
| --- | --- |
| `public JointLimit()` |  |
| `public JointLimitKind Kind { get; init; }` | Whether the swing component is bounded by an isotropic cone or a directional hinge. |
| `public Vector3 HingeAxis { get; init; }` | Canonical T-pose primary flexion hinge axis (used when `JointLimit.Kind` is `JointLimitKind.HingeTwist`; must not be collinear with `JointLimit.TwistAxis`). |
| `public Vector3 TwistAxis { get; init; }` | Canonical T-pose longitudinal twist axis of the bone segment (must be non-zero). |
| `public float MaxHingeDegrees { get; init; }` | Maximum allowed hinge angle around `JointLimit.HingeAxis` in degrees (`[-180, 180]`, used for `JointLimitKind.HingeTwist`). |
| `public float MaxOffAxisDegrees { get; init; }` | Maximum allowed off-axis bend perpendicular to both `JointLimit.TwistAxis` and `JointLimit.HingeAxis` in degrees (`[0, 90]`, used for `JointLimitKind.HingeTwist`). |
| `public float MaxSwingDegrees { get; init; }` | Maximum allowed swing cone half-angle in degrees (`[0, 180]`, used for `JointLimitKind.ConeTwist`). |
| `public float MaxTwistDegrees { get; init; }` | Maximum allowed axial twist angle around `JointLimit.TwistAxis` in degrees (`[0, 180]`). |
| `public float MinHingeDegrees { get; init; }` | Minimum allowed hinge angle around `JointLimit.HingeAxis` in degrees (`[-180, 180]`, used for `JointLimitKind.HingeTwist`). |
| `public float MinTwistDegrees { get; init; }` | Minimum allowed axial twist angle around `JointLimit.TwistAxis` in degrees (`[-180, 0]`). |
| `public static JointLimit Cone(Vector3 twistAxis, float maxSwingDegrees, float minTwistDegrees, float maxTwistDegrees)` | Creates a cone-plus-twist limit for ball-and-socket or multi-axis joints (shoulders, hips, spine, neck, head, wrists, ankles). |
| `public static JointLimit Hinge(Vector3 twistAxis, Vector3 hingeAxis, float minHingeDegrees, float maxHingeDegrees, float maxOffAxisDegrees, float minTwistDegrees, float maxTwistDegrees)` | Creates a hinge-plus-twist limit for flexion joints (knees, elbows, toes). |

### `JointLimitKind`

Parameterization of an anatomical joint-rotation limit in canonical T-pose axes (`+X` left, `+Y` up, `+Z` forward).

```csharp
public enum VrmSomaRetarget.Retarget.JointLimitKind
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `ConeTwist` | `0` | Isotropic swing cone around `JointLimit.TwistAxis` plus axial twist bounds (ball-and-socket / multi-axis joints). |
| `HingeTwist` | `1` | Primary flexion hinge around `JointLimit.HingeAxis` plus tight off-axis and axial twist bounds (knees, elbows, toes). |

### `JointLimitOptions`

Options for the opt-in anatomical joint-limit pass (`JointLimitSolver`).

```csharp
public sealed class VrmSomaRetarget.Retarget.JointLimitOptions
```

| Member | Summary |
| --- | --- |
| `public JointLimitOptions()` |  |
| `public IReadOnlyDictionary<HumanoidJoint, JointLimit>? Overrides { get; init; }` | Optional per-joint limit overrides (replaces or adds to the default anatomical table). |
| `public bool Enable { get; init; }` | Master switch for joint-limit clamping. When `false`, poses are left untouched. |
| `public bool UseDefaultTable { get; init; }` | When `true` (default), starts from `JointLimitSolver.DefaultLimits` and applies any entries in `JointLimitOptions.Overrides` on top. When `false`, only joints present in `JointLimitOptions.Overrides` are clamped. |
| `public float DiagnosticToleranceDegrees { get; init; }` | Minimum angular excess in degrees before `DiagnosticCodes.JointLimitClamped` is emitted (avoids noisy warnings on sub-degree numerical boundary jitter). Defaults to `0.5`°. |
| `public static JointLimitOptions Default { get; }` | Default joint-limit options using `JointLimitSolver.DefaultLimits`. |

### `JointLimitSolver`

Deterministic opt-in anatomical joint-limit solver using canonical rest-relative swing-twist clamping (`q_rel(b) = O(p) * A(b) * O(b)^-1`). Works identically across VRM 1.0, VRM 0.x, and SOMA skeletons regardless of per-rig authoring bone orientations.

```csharp
public static class VrmSomaRetarget.Retarget.JointLimitSolver
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyDictionary<HumanoidJoint, JointLimit> DefaultLimits { get; }` | Auditable default anatomical joint-limit table (21 core humanoid joints: spine/chest/upperChest, neck/head, shoulders, upper/lower arms, hands, upper/lower legs, feet, and toes). |
| `public static IReadOnlyList<Pose> ClampClip(Skeleton target, IReadOnlyList<Pose> poses, JointLimitOptions? options, IList<ClipDiagnostic>? diagnostics = null)` | Applies opt-in anatomical joint-limit clamping across every frame of `poses`. When `options` is `null` or disabled, returns `poses` unchanged. Aggregates per-joint `DiagnosticCodes.JointLimitClamped` entries into `diagnostics` (recording the first clamped frame and total occurrence count). |
| `public static Pose ClampPose(Skeleton target, Pose pose, JointLimitOptions? options = null, IList<Diagnostic>? diagnostics = null)` | Clamps any joint in `pose` whose canonical rest-relative rotation exceeds its configured `JointLimit`, returning the clamped `Pose`. When `options` is disabled or every joint is already within limits, returns `pose` unchanged. Emits `DiagnosticCodes.JointLimitClamped` (`DiagnosticSeverity.Warning`) to `diagnostics` for each joint exceeding its limit by more than `JointLimitOptions.DiagnosticToleranceDegrees`. |
| `public static bool ClampBuffer(RuntimePoseBuffer buffer, JointLimitOptions? options = null, RuntimeDiagnosticsCollector? diagnostics = null)` | Clamps joint rotations directly in place on a live `RuntimePoseBuffer` (refreshing cached FK kinematics only when at least one joint was clamped) with zero heap allocations on legal frames. Returns `true` if any joint was clamped. |

### `MotionSmoother`

Deterministic, contact-safe temporal low-pass smoother for retargeted pose sequences (`MotionSmoother.SmoothClip(VrmSomaRetarget.Canonical.Skeleton,System.Collections.Generic.IReadOnlyList{VrmSomaRetarget.Canonical.Pose},System.Single,VrmSomaRetarget.Retarget.MotionSmoothingOptions,System.Collections.Generic.IReadOnlyList{System.Collections.Generic.IReadOnlyCollection{VrmSomaRetarget.Canonical.HumanoidJoint}})`) and live `RuntimePoseBuffer` streams (`MotionSmoother.StepBuffer(VrmSomaRetarget.Retarget.RuntimePoseBuffer,VrmSomaRetarget.Retarget.RuntimePoseBuffer,System.Single,VrmSomaRetarget.Retarget.MotionSmoothingOptions)`).

```csharp
public static class VrmSomaRetarget.Retarget.MotionSmoother
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<Pose> SmoothClip(Skeleton target, IReadOnlyList<Pose> poses, float fps, MotionSmoothingOptions? options = null, IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? protectedJointsPerFrame = null)` | Applies opt-in temporal low-pass smoothing over `poses` at sample rate `fps`. When `options` is `null`, disabled, or the clip has fewer than 3 frames, returns `poses` unchanged. |
| `public static float ComputeAlpha(float cutoffHz, float deltaTimeSeconds)` | Computes the discrete exponential smoothing factor `alpha = 1 - exp(-2 * pi * cutoffHz * dt)` in `(0, 1]` from `cutoffHz` (Hz) and `deltaTimeSeconds` (s). |
| `public static void StepBuffer(RuntimePoseBuffer state, RuntimePoseBuffer targetSample, float deltaTimeSeconds, MotionSmoothingOptions? options = null)` | Advances a live `RuntimePoseBuffer` `state` smoothly toward `targetSample` over `deltaTimeSeconds` using causal exponential slerp/lerp with zero heap allocations. When `options` is disabled, copies `targetSample` into `state` verbatim. |

### `MotionSmoothingOptions`

Options for the opt-in temporal motion smoothing pass (`MotionSmoother`).

```csharp
public sealed class VrmSomaRetarget.Retarget.MotionSmoothingOptions
```

| Member | Summary |
| --- | --- |
| `public MotionSmoothingOptions()` |  |
| `public bool Enable { get; init; }` | Master switch for temporal motion smoothing. When `false`, poses are left untouched. |
| `public bool ProtectContacts { get; init; }` | When `true` (default), frames carrying planted foot contacts or active hand-contact targets/constraints lock their supporting kinematic chains (and root translation) to their exact solved contact poses so contacts are never smeared or lifted. |
| `public bool SmoothRootTranslation { get; init; }` | Whether to apply temporal smoothing to `Pose.RootTranslation` on frames where root translation is not contact-protected. Defaults to `true`. |
| `public bool ZeroPhase { get; init; }` | When `true` (default), runs the exponential low-pass forward then backward over a clip for zero temporal phase lag. When `false`, runs a single causal forward pass. |
| `public float RootCutoffHz { get; init; }` | Low-pass cutoff frequency for `Pose.RootTranslation`, in Hz (`> 0`), used when `MotionSmoothingOptions.SmoothRootTranslation` is `true`. Defaults to `6.0` Hz. |
| `public float RotationCutoffHz { get; init; }` | Low-pass cutoff frequency for joint rotations, in Hz (`> 0`). Lower values remove sharper spikes and jitter; higher values follow raw motion more closely. Defaults to `6.0` Hz (half-life ~18.4 ms; ~44% peak reduction on a 1-frame 30 fps spike under zero-phase filtering). |
| `public static MotionSmoothingOptions Default { get; }` | Default smoothing options (enabled, 6 Hz cutoff for rotations and root, zero-phase, contact-safe). |

### `PoseCache`

Thread-safe, bounded-LRU memoization cache for repeated single-pose retargeting (`RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)`) and quantized clip-frame sampling (`RuntimeClipPlayer.Sample(System.Single,VrmSomaRetarget.Retarget.RuntimePoseBuffer,System.Boolean)`).

**Usage**

```csharp
using VrmSomaRetarget.Retarget;

var poseCache = new PoseCache(maxEntries: 1024, maxEstimatedBytes: 16 * 1024 * 1024);
RetargetResult result = poseCache.GetOrTransfer(sourcePose, somaSkeleton, vrmSkeleton);

// Quantized crowd sampling straight into a reusable RuntimePoseBuffer:
bool hit = poseCache.SampleInto("walk", player, timeSeconds, buffer, loop: true, quantizationHz: 60);
```

```csharp
public sealed class VrmSomaRetarget.Retarget.PoseCache
```

| Member | Summary |
| --- | --- |
| `public const int DefaultMaxEntries = 1024` | Default maximum entry count (`1024`). |
| `public const long DefaultMaxEstimatedBytes = 16777216L` | Default maximum estimated memory footprint (`16 MiB`). |
| `public PoseCache(int maxEntries = 1024, long maxEstimatedBytes = 16777216L)` | Creates a new `PoseCache` with explicit entry-count and estimated-byte bounds. |
| `public int Count { get; }` | Current number of cached entries. |
| `public int MaxEntries { get; }` | Maximum number of cached pose entries retained before LRU eviction. |
| `public long EstimatedBytes { get; }` | Current estimated memory footprint of cached entries in bytes. |
| `public long MaxEstimatedBytes { get; }` | Maximum estimated memory footprint in bytes retained before LRU eviction. |
| `public CacheStatistics GetStatistics()` | Returns a point-in-time snapshot of cache counts, hits, misses, evictions, and estimated bytes. |
| `public Pose GetOrSample(string clipKey, RuntimeClipPlayer player, float timeSeconds, bool loop = true, int quantizationHz = 60)` | Returns a memoized sampled `Pose` for `player` at `timeSeconds` quantized to `quantizationHz` Hz, keyed by `clipKey`, target skeleton identity, quantized tick, and `loop`. |
| `public RetargetResult GetOrTransfer(Pose sourcePose, Skeleton source, Skeleton target)` | Returns the memoized `RetargetResult` for transferring `sourcePose` from `source` to `target`, or computes and caches it via `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)` on a miss. |
| `public bool SampleInto(string clipKey, RuntimeClipPlayer player, float timeSeconds, RuntimePoseBuffer destination, bool loop = true, int quantizationHz = 60)` | Samples `player` at `timeSeconds` (quantized to `quantizationHz` Hz) and writes the result into `destination`, reusing the cached `Pose` on hits without repeating slerp or allocating a new `Pose`. |
| `public int InvalidateClip(string clipKey)` | Removes all cached clip-sample entries registered under `clipKey`. Returns the number of entries removed. |
| `public void Clear()` | Clears all entries and resets telemetry counters. |

### `RestPoseCache`

Thread-safe, leak-free engine-agnostic cache for per-character `CachedRestPoseData`.

**Usage**

```csharp
using VrmSomaRetarget.Retarget;

var restCache = new RestPoseCache();
CachedRestPoseData rest = restCache.GetOrCompute(vrmSkeleton); // weak-referenced: GC collects when skeleton is dropped
```

```csharp
public sealed class VrmSomaRetarget.Retarget.RestPoseCache
```

| Member | Summary |
| --- | --- |
| `public RestPoseCache(int maxNamedEntries = 256)` | Creates a new `RestPoseCache`. |
| `public int MaxNamedEntries { get; }` | Maximum number of explicit string-keyed entries retained before LRU eviction. |
| `public int NamedCount { get; }` | Number of explicit string-keyed entries currently stored. |
| `public CacheStatistics GetStatistics()` | Returns a point-in-time telemetry snapshot across both skeleton-keyed and named lookups. |
| `public CachedRestPoseData GetOrAdd(string key, Func<Skeleton> skeletonFactory)` | Returns the cached `CachedRestPoseData` stored under explicit `key`, or computes it from `skeletonFactory` on a miss. |
| `public CachedRestPoseData GetOrCompute(Skeleton skeleton)` | Returns the cached `CachedRestPoseData` for `skeleton`, or computes and caches it once (held weakly so `skeleton` can be garbage-collected). |
| `public bool Invalidate(Skeleton skeleton)` | Removes a single explicit string-keyed entry. Returns `true` if found. |
| `public bool Invalidate(string key)` | Removes a single `Skeleton`-keyed entry. Returns `true` if found. |
| `public void Clear()` | Clears all skeleton-keyed and named entries and resets telemetry counters. |

### `RetargetCore`

Transfers a pose between two canonical skeletons: VRM 1.0 to SOMA, SOMA to VRM, or any two humanoid rigs described in the canonical model.

**Usage**

```csharp
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;

RetargetResult result = RetargetCore.Transfer(somaPose, SomaAdapter.Skeleton, vrmSkeleton);
Pose targetPose = result.Pose;
// Inspect result.Diagnostics for folded/interpolated/dropped joints.
```

```csharp
public static class VrmSomaRetarget.Retarget.RetargetCore
```

| Member | Summary |
| --- | --- |
| `public static RetargetResult Transfer(Pose sourcePose, Skeleton source, Skeleton target)` | Transfers `sourcePose` from `source` to `target`. |

### `RetargetResult`

The outcome of a pose transfer: the target pose, the diagnostics and the root scale used.

```csharp
public sealed class VrmSomaRetarget.Retarget.RetargetResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Named diagnostics: dropped joints, folded chain joints, interpolated joints and bones at rest. |
| `public Pose Pose { get; }` | The transferred pose on the target skeleton, with joint positions from forward kinematics. |
| `public Skeleton Target { get; }` | The target skeleton. |
| `public float RootScale { get; }` | The scale applied to the root displacement: the target hips rest height divided by the source hips rest height (the VRM Animation guidance, a documented policy choice). |

### `RuntimeClipCrossfader`

Manages smooth, allocation-free crossfade transitions between two playing `RuntimeClipPlayer` instances on a shared target `Skeleton`.

```csharp
public sealed class VrmSomaRetarget.Retarget.RuntimeClipCrossfader
```

| Member | Summary |
| --- | --- |
| `public RuntimeClipCrossfader(Skeleton target)` | Creates a crossfader with pre-allocated scratch buffers for `target`. |
| `public ContactTolerances? ContactTolerances { get; set; }` | Optional foot-contact tolerances used when `RuntimeClipCrossfader.Diagnostics` is attached. Defaults to `ContactTolerances.Default` when `null`. |
| `public RuntimeClipPlayer? CurrentClip { get; }` | The primary playing clip (source clip while crossfading), or `null` before `RuntimeClipCrossfader.Play(VrmSomaRetarget.Retarget.RuntimeClipPlayer,System.Boolean,System.Single,System.Single)`. |
| `public RuntimeClipPlayer? NextClip { get; }` | The incoming clip while a crossfade is active, or `null` when idle. |
| `public RuntimeDiagnosticsCollector? Diagnostics { get; set; }` | Optional runtime diagnostics collector. When attached, clip transfer diagnostics are forwarded on `RuntimeClipCrossfader.Play(VrmSomaRetarget.Retarget.RuntimeClipPlayer,System.Boolean,System.Single,System.Single)`/`RuntimeClipCrossfader.CrossfadeTo(VrmSomaRetarget.Retarget.RuntimeClipPlayer,System.Single,System.Boolean,System.Single,System.Single)`, invalid sampled poses are rejected without mutating the destination buffer, and runtime contact failures are reported with zero heap allocations on healthy frames. |
| `public Skeleton Target { get; }` | The target skeleton shared by all clips played through this crossfader. |
| `public bool IsCrossfading { get; }` | True while a timed transition from `RuntimeClipCrossfader.CurrentClip` to `RuntimeClipCrossfader.NextClip` is in progress. |
| `public float BlendWeight { get; }` | Current blend weight toward `RuntimeClipCrossfader.NextClip` in `[0, 1]` (`0` when not crossfading or at crossfade start). |
| `public float CrossfadeDuration { get; }` | Total duration of the active crossfade in seconds (0 when not crossfading). |
| `public float CrossfadeElapsed { get; }` | Elapsed time in seconds of the active crossfade (0 when not crossfading). |
| `public float CurrentTime { get; }` | Current playback cursor of `RuntimeClipCrossfader.CurrentClip` in seconds. |
| `public float NextTime { get; }` | Current playback cursor of `RuntimeClipCrossfader.NextClip` in seconds (0 when not crossfading). |
| `public static RuntimeClipCrossfader FromProfile(CharacterRetargetProfile profile)` | Creates a crossfader bound to `profile`'s cached target skeleton. |
| `public void Advance(float deltaTimeSeconds, RuntimePoseBuffer destination)` | Advances playback clocks by `deltaTimeSeconds` (must be finite and >= 0), completes the crossfade cleanly when `CrossfadeElapsed >= CrossfadeDuration`, and writes the resulting pose into `destination` with zero heap allocations. |
| `public void CrossfadeTo(RuntimeClipPlayer nextClip, float durationSeconds, bool loop = true, float playbackSpeed = 1f, float nextStartTime = 0f)` | Starts a crossfade from `RuntimeClipCrossfader.CurrentClip` to `nextClip` over `durationSeconds`. If `durationSeconds` is <= 0 or no clip is currently playing, switches immediately to `nextClip`. |
| `public void CrossfadeToClip(CharacterRetargetProfile profile, string clipId, float durationSeconds, bool loop = true, float playbackSpeed = 1f, float nextStartTime = 0f)` | Crossfades to a clip registered on `profile` by its `clipId`. |
| `public void Play(RuntimeClipPlayer clip, bool loop = true, float playbackSpeed = 1f, float startTime = 0f)` | Immediately switches playback to `clip`, cancelling any active crossfade. |
| `public void PlayClip(CharacterRetargetProfile profile, string clipId, bool loop = true, float playbackSpeed = 1f, float startTime = 0f)` | Plays a clip registered on `profile` by its `clipId`. |
| `public void Sample(RuntimePoseBuffer destination)` | Samples the current clip or active crossfade blend into `destination` without advancing playback clocks and without allocating. |

### `RuntimeClipPlayer`

Plays a retargeted `SomaClip`, `Soma77Clip`, `TransferClipResult`, or imported `VrmaClip` directly in memory into a reusable `RuntimePoseBuffer` at any sample time without writing `.vrma` files during playback.

```csharp
public sealed class VrmSomaRetarget.Retarget.RuntimeClipPlayer
```

| Member | Summary |
| --- | --- |
| `public CompressedClip? CompressedClip { get; }` | The underlying compressed clip when created via `RuntimeClipPlayer.FromCompressedClip(VrmSomaRetarget.Retarget.CompressedClip)`, or `null` for uncompressed players. |
| `public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }` | Clip-level deduplicated diagnostics reported during retargeting. |
| `public Skeleton Target { get; }` | The target skeleton this player produces poses for. |
| `public TransferClipResult? TransferResult { get; }` | The underlying clip transfer result produced once at bind time, or `null` when created from an imported `VrmaClip` via `RuntimeClipPlayer.FromVrmaClip(VrmSomaRetarget.Vrm.VrmaClip)` or a `CompressedClip` via `RuntimeClipPlayer.FromCompressedClip(VrmSomaRetarget.Retarget.CompressedClip)`. |
| `public bool BodyOrientationApplied { get; }` | Whether opt-in upper-body and pelvis orientation coordination was applied during retargeting. |
| `public bool CollisionAwarenessApplied { get; }` | Whether opt-in body–environment collision awareness was applied during retargeting. |
| `public bool ContactBlendApplied { get; }` | Whether opt-in contact-aware constraint blending was applied during retargeting. |
| `public bool ContactIkApplied { get; }` | Whether opt-in foot-contact IK or floor clamping was applied during retargeting. |
| `public bool HandContactIkApplied { get; }` | Whether opt-in hand-contact IK was applied during retargeting. |
| `public bool JointLimitsApplied { get; }` | Whether opt-in anatomical joint limits were applied during retargeting. |
| `public bool MotionSmoothingApplied { get; }` | Whether opt-in temporal motion smoothing was applied during retargeting. |
| `public bool Soma77Applied { get; }` | Whether the 77-joint SOMA finger path was used during retargeting. |
| `public float DurationSeconds { get; }` | Clip duration in seconds (`(FrameCount - 1) / Fps`, or 0 for a single-frame clip). |
| `public float Fps { get; }` | Source frame rate in frames per second (average sample rate for non-uniform VRMA clips). |
| `public float RootScale { get; }` | Target-to-source hip height ratio applied to root displacement (1 for imported VRMA clips). |
| `public int FrameCount { get; }` | Number of keyframes in the clip. |
| `public string? ClipName { get; }` | Optional name of the source clip. |
| `public bool Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop, float playbackSpeed, RuntimeDiagnosticsCollector? diagnostics, ContactTolerances? contactTolerances = null)` | Samples the clip at `timeSeconds` (frame-rate independent) and writes the interpolated pose into `destination` without allocating. |
| `public int ReportTransferDiagnostics(RuntimeDiagnosticsCollector diagnostics, bool deduplicate = true)` | Forwards this clip's transfer/import diagnostics into `diagnostics` respecting its severity threshold. Returns the number of diagnostics accepted. |
| `public static RuntimeClipPlayer FromCompressedClip(CompressedClip compressedClip)` | Wraps a `CompressedClip` so it can be sampled, blended, and crossfaded directly from its compact bit-packed tracks without decompressing the full clip in memory. |
| `public static RuntimeClipPlayer FromPoses(IReadOnlyList<Pose> poses, Skeleton target, float fps, string? name = null)` | Wraps a sequence of canonical `Pose` frames (for example from `AnimationCompressor.Decompress(VrmSomaRetarget.Retarget.CompressedClip)`) for direct runtime sampling. |
| `public static RuntimeClipPlayer FromProfile(CharacterRetargetProfile profile, Soma77Clip clip, CharacterRetargetConfig? configOverride = null)` | Creates a `RuntimeClipPlayer` for a 30-joint `SomaClip` using `profile`'s cached skeleton and `CharacterRetargetConfig`. |
| `public static RuntimeClipPlayer FromProfile(CharacterRetargetProfile profile, SomaClip clip, CharacterRetargetConfig? configOverride = null)` | Creates a `RuntimeClipPlayer` for a native 77-joint `Soma77Clip` using `profile`'s cached skeleton and `CharacterRetargetConfig`. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk = null)` | Retargets a native 77-joint `Soma77Clip` onto `target` once and returns a player that samples directly into a `RuntimePoseBuffer`. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional foot-contact IK and opt-in hand-contact IK, returning a direct runtime player. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional foot-contact IK, hand-contact IK, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional foot-contact IK, hand-contact IK, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSoma77Clip(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation, CollisionAwarenessOptions? collisionAwareness)` | Retargets a native 77-joint `Soma77Clip` onto `target` once with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware blending, body–environment collision awareness, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk = null, bool useSoma77Expansion = false)` | Retargets a 30-joint `SomaClip` onto `target` once and returns a player that samples directly into a `RuntimePoseBuffer`. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact)` | Retargets a 30-joint `SomaClip` onto `target` once with optional foot-contact IK and opt-in hand-contact IK, returning a direct runtime player. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact, JointLimitOptions? jointLimits)` | Retargets a 30-joint `SomaClip` onto `target` once with optional foot-contact IK, hand-contact IK, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing)` | Retargets a 30-joint `SomaClip` onto `target` once with optional foot-contact IK, hand-contact IK, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend)` | Retargets a 30-joint `SomaClip` onto `target` once with optional foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation)` | Retargets a 30-joint `SomaClip` onto `target` once with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromSomaClip(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, bool useSoma77Expansion, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation, CollisionAwarenessOptions? collisionAwareness)` | Retargets a 30-joint `SomaClip` onto `target` once with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware blending, body–environment collision awareness, contact-safe motion smoothing, and anatomical joint limits. |
| `public static RuntimeClipPlayer FromTransferResult(TransferClipResult transferResult)` | Wraps an existing `TransferClipResult` for direct runtime sampling. |
| `public static RuntimeClipPlayer FromVrmaClip(VrmaClip vrmaClip)` | Wraps an imported `VrmaClip` (from `VrmaReader`) so it can be sampled, blended, and crossfaded through the same `RuntimePoseBuffer` pipeline. |
| `public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop = false)` | Samples the clip at `timeSeconds` scaled by `playbackSpeed` (supports slow motion, fast forward, or reverse playback when negative) and writes the interpolated pose into `destination` without allocating. |
| `public void Sample(float timeSeconds, RuntimePoseBuffer destination, bool loop, float playbackSpeed)` | Diagnostic-aware sampling: validates inputs and sampled poses (rejecting invalid poses without mutating `destination` and reporting `DiagnosticCodes.RuntimeInvalidPose`), then checks planted foot contacts and sole floor penetration (reporting `DiagnosticCodes.RuntimeContactFailure`). Allocates zero heap memory on healthy frames. Returns `true` if a valid pose was written to `destination`; `false` if rejected. |
| `public void SampleNormalized(float normalizedTime, RuntimePoseBuffer destination, bool loop = false)` | Samples the clip by normalized progress `normalizedTime` in `[0, 1]` (wrapped modulo 1 when `loop` is true) without allocating. |

### `RuntimeDiagnosticsCollector`

Lightweight diagnostics collector for real-time playback (`RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`, and `CharacterRetargetProfile`). Reuses `Diagnostic`, `DiagnosticSeverity`, and `DiagnosticCodes` without introducing a separate diagnostics vocabulary.

```csharp
public sealed class VrmSomaRetarget.Retarget.RuntimeDiagnosticsCollector
```

| Member | Summary |
| --- | --- |
| `public RuntimeDiagnosticsCollector(DiagnosticSeverity minimumSeverity = DiagnosticSeverity.Warning, Action<Diagnostic>? sink = null, bool recordEntries = true)` | Creates a collector with the given severity threshold, optional real-time callback `sink`, and optional in-memory entry recording. |
| `public Action<Diagnostic>? Sink { get; set; }` | Optional callback invoked synchronously for every accepted diagnostic (for example, a Unity log sink). |
| `public DiagnosticSeverity MinimumSeverity { get; set; }` | Minimum severity required for a diagnostic to be recorded or forwarded to `RuntimeDiagnosticsCollector.Sink`. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Recorded diagnostics accepted since construction or the last `RuntimeDiagnosticsCollector.Clear`/`RuntimeDiagnosticsCollector.Reset`. |
| `public bool HasErrors { get; }` | True if at least one `DiagnosticSeverity.Error` diagnostic was accepted since the last clear. |
| `public bool HasWarnings { get; }` | True if at least one `DiagnosticSeverity.Warning` diagnostic was accepted since the last clear. |
| `public bool RecordEntries { get; set; }` | When `true` (default), accepted diagnostics are appended to `RuntimeDiagnosticsCollector.Diagnostics`. |
| `public int Count { get; }` | Number of recorded diagnostics currently held in `RuntimeDiagnosticsCollector.Diagnostics`. |
| `public bool Report(Diagnostic diagnostic)` | Reports a `Diagnostic` if its severity meets `RuntimeDiagnosticsCollector.MinimumSeverity`. Returns `true` when accepted, or `false` when filtered out. |
| `public bool Report(string code, DiagnosticSeverity severity, string message, HumanoidJoint? joint = null)` | Reports a diagnostic constructed from its components if `severity` meets `RuntimeDiagnosticsCollector.MinimumSeverity`. |
| `public bool ReportMissingBone(HumanoidJoint joint, string? context = null)` | Reports a missing humanoid bone on a runtime rig once under `DiagnosticCodes.RuntimeMissingBone`: `DiagnosticSeverity.Error` for the 15 required VRM humanoid bones and `DiagnosticSeverity.Warning` for optional bones. |
| `public bool ReportOnce(Diagnostic diagnostic)` | Reports `diagnostic` at most once per distinct `(Code, Joint)` pair until `RuntimeDiagnosticsCollector.Reset` is called. Ideal for bind-time missing bones and clip-level warnings. |
| `public int ReportClipDiagnostics(IReadOnlyList<ClipDiagnostic> clipDiagnostics, bool deduplicate = true)` | Forwards clip-level deduplicated diagnostics (from `TransferClipResult.Diagnostics` or `RuntimeClipPlayer.Diagnostics`) respecting `RuntimeDiagnosticsCollector.MinimumSeverity`. Returns the number of diagnostics accepted. |
| `public int ReportRange(IReadOnlyList<Diagnostic> diagnostics, bool deduplicate = true)` | Forwards every entry in `diagnostics` respecting `RuntimeDiagnosticsCollector.MinimumSeverity` (deduplicated per `(Code, Joint)` when `deduplicate` is `true`). Returns the number of diagnostics accepted. |
| `public static bool IsRequiredHumanoidBone(HumanoidJoint joint)` | Returns `true` if `joint` is one of the 15 required VRM humanoid bones (`Hips`, `Spine`, `Head`, upper/lower arms, hands, upper/lower legs, feet). |
| `public void Clear()` | Clears recorded `RuntimeDiagnosticsCollector.Diagnostics` and resets `RuntimeDiagnosticsCollector.HasErrors`/`RuntimeDiagnosticsCollector.HasWarnings` without releasing backing storage or forgetting once-only deduplication keys. |
| `public void Reset()` | Clears recorded `RuntimeDiagnosticsCollector.Diagnostics`, resets severity flags, and forgets all `RuntimeDiagnosticsCollector.ReportOnce(VrmSomaRetarget.Canonical.Diagnostic)` deduplication keys so subsequent bind/clip warnings are emitted again. |

### `RuntimePoseBuffer`

A flat, reusable, allocation-free per-joint pose store for real-time playback on a target `Skeleton`. Holds local rotations, root translation, and cached forward kinematics (world rotations, world positions, and rest-normalised world deltas) evaluated in place at a given `RuntimePoseBuffer.SampleTime`.

```csharp
public sealed class VrmSomaRetarget.Retarget.RuntimePoseBuffer
```

| Member | Summary |
| --- | --- |
| `public RuntimePoseBuffer(Skeleton skeleton)` | Allocates the backing joint arrays once for `skeleton` and initializes the buffer to its rest pose at `SampleTime = 0`. |
| `public ReadOnlySpan<Quaternion> LocalRotations { get; }` | Per-joint local rotations in `RuntimePoseBuffer.Skeleton` joint order. |
| `public ReadOnlySpan<Quaternion> WorldDeltas { get; }` | Per-joint rest-normalised world deltas `W_m(b) * O(b)^-1` in `RuntimePoseBuffer.Skeleton` joint order. |
| `public ReadOnlySpan<Quaternion> WorldRotations { get; }` | Per-joint model-space world rotations evaluated from `RuntimePoseBuffer.LocalRotations`. |
| `public ReadOnlySpan<Vector3> WorldPositions { get; }` | Per-joint model-space world positions in metres. |
| `public Skeleton Skeleton { get; }` | The target skeleton whose joint ordering this buffer matches. |
| `public Vector3 RootTranslation { get; }` | Model-space translation of the root joint (`Hips`), in metres. |
| `public float SampleTime { get; }` | The clip time in seconds represented by the current buffer contents. |
| `public int JointCount { get; }` | Number of humanoid joints stored in the buffer. |
| `public Pose ToPose()` | Creates an immutable `Pose` snapshot copying the current buffer state. |
| `public Quaternion GetLocalRotation(int jointIndex)` | Returns the local rotation of joint `jointIndex`. |
| `public Quaternion GetWorldDelta(int jointIndex)` | Returns the rest-normalised world delta of joint `jointIndex`. |
| `public Quaternion GetWorldRotation(int jointIndex)` | Returns the model-space world rotation of joint `jointIndex`. |
| `public Vector3 GetWorldPosition(int jointIndex)` | Returns the model-space world position of joint `jointIndex`, in metres. |
| `public bool CheckPlantedContacts(IReadOnlyList<HumanoidJoint>? plantedJoints, RuntimeDiagnosticsCollector? diagnostics, ContactTolerances? tolerances = null)` | Checks whether every joint in `plantedJoints` satisfies the vertical contact tolerance band (`[-PenetrationTolerance, +HeightTolerance]` relative to its rest height). Allocates zero memory when all planted contacts pass; reports `DiagnosticCodes.RuntimeContactFailure` (`DiagnosticSeverity.Warning`) to `diagnostics` for each unsatisfied planted joint. |
| `public bool CheckSoleFloorPenetration(RuntimeDiagnosticsCollector? diagnostics, ContactTolerances? tolerances = null)` | Checks the target skeleton's foot and toe joints (`LeftFoot`, `RightFoot`, `LeftToes`, `RightToes`) for floor penetration exceeding `ContactTolerances.PenetrationTolerance`. Allocates zero memory when no foot penetrates; reports `DiagnosticCodes.RuntimeContactFailure` (`DiagnosticSeverity.Warning`) to `diagnostics` otherwise. |
| `public bool TryValidate(RuntimeDiagnosticsCollector? diagnostics = null)` | Validates the current contents of this buffer (finite sample time, finite root translation, and finite non-degenerate local rotations). Allocates zero memory when valid; emits `DiagnosticCodes.RuntimeInvalidPose` (`DiagnosticSeverity.Error`) to `diagnostics` when invalid. |
| `public bool TryWriteFrom(Pose pose, float sampleTime = 0f, RuntimeDiagnosticsCollector? diagnostics = null)` | Validates `pose` and `sampleTime`, and writes into this buffer in place if valid (zero heap allocations). If invalid (null, mismatched length, non-finite root, non-finite sample time, or non-finite/degenerate rotation), leaves this buffer completely unchanged, emits `DiagnosticCodes.RuntimeInvalidPose` to `diagnostics`, and returns `false`. |
| `public bool TryWriteInterpolated(Pose poseA, Pose poseB, float t, float sampleTime, RuntimeDiagnosticsCollector? diagnostics = null)` | Validates `poseA`, `poseB`, `t`, and `sampleTime`, and writes the interpolated pose in place if valid (zero heap allocations). On any invalid input, leaves this buffer completely unchanged, emits `DiagnosticCodes.RuntimeInvalidPose` to `diagnostics`, and returns `false`. |
| `public static bool IsValidPose(Pose pose)` | Returns `true` if `pose` has a finite root translation and every local rotation is finite and non-degenerate (`LengthSquared >= 1e-12`). Allocates zero memory. |
| `public void Blend(RuntimePoseBuffer poseA, RuntimePoseBuffer poseB, float weight)` | Blends `poseA` and `poseB` at `weight` (clamped to `[0, 1]`, where `0` = `poseA` and `1` = `poseB`) using shortest-arc quaternion slerp on local rotations and linear interpolation on root translation, updating this buffer in place without allocating. Safe when this buffer aliases `poseA` or `poseB`. |
| `public void Blend(RuntimePoseBuffer poseA, RuntimePoseBuffer poseB, float weight, float sampleTime)` | Blends `poseA` and `poseB` at `weight` (clamped to `[0, 1]`) and records `sampleTime` in place without allocating. Safe when this buffer aliases `poseA` or `poseB`. |
| `public void CopyFrom(RuntimePoseBuffer source)` | Copies all joint rotations, cached kinematics, root translation, and sample time from `source` into this buffer in place without allocating. |
| `public void ResetToRest(float sampleTime = 0f)` | Resets all joints to `RuntimePoseBuffer.Skeleton`'s rest pose in place without allocating. |
| `public void WriteFrom(Pose pose, float sampleTime = 0f)` | Copies `pose` into this buffer and recomputes world rotations, positions, and rest-normalised world deltas in place without allocating. |
| `public void WriteInterpolated(Pose poseA, Pose poseB, float t, float sampleTime)` | Interpolates between `poseA` and `poseB` at fraction `t` (clamped to `[0, 1]`) using shortest-arc quaternion slerp on local rotations and linear interpolation on root translation, updating this buffer in place without allocating. |

### `SkeletonCache`

Thread-safe, bounded-LRU cache for parsed `VrmModel` and canonical `Skeleton` instances, eliminating repeated GLB parsing, node-graph construction, and rest-pose normalization when the same character asset is loaded multiple times.

**Usage**

```csharp
using VrmSomaRetarget.Retarget;

var cache = new SkeletonCache(maxEntries: 64);
var model = cache.GetOrLoadVrmFile("avatar.vrm");   // miss: parses GLB + builds Skeleton
var again = cache.GetOrLoadVrmFile("avatar.vrm");   // hit: returns cached VrmModel (auto-invalidates if file SHA-256 changes)
Console.WriteLine($"HitRate={cache.GetStatistics().HitRate:P1}");
```

```csharp
public sealed class VrmSomaRetarget.Retarget.SkeletonCache
```

| Member | Summary |
| --- | --- |
| `public SkeletonCache(int maxEntries = 128)` | Creates a new `SkeletonCache` with the given maximum entry capacity. |
| `public int Count { get; }` | Current number of cached entries. |
| `public int MaxEntries { get; }` | Maximum number of cached entries retained before LRU eviction. |
| `public CacheStatistics GetStatistics()` | Returns a point-in-time snapshot of cache counts, hits, misses, evictions, and estimated bytes. |
| `public Skeleton GetOrAdd(string key, Func<Skeleton> factory)` | Returns the cached canonical `Skeleton` for `key`, or invokes `factory` on a miss and caches the resulting skeleton. |
| `public VrmModel GetOrLoadVrmBytes(byte[] glbBytes, BoneMappingOverride? mappingOverride = null, string? name = null)` | Parses VRM 1.0 / 0.x bytes via `VrmAdapter.Read(System.Byte[],VrmSomaRetarget.Mapping.BoneMappingOverride,System.String)` or returns the cached `VrmModel` when the byte SHA-256 content hash, `mappingOverride`, and `name` match a prior load. |
| `public VrmModel GetOrLoadVrmFile(string path, BoneMappingOverride? mappingOverride = null)` | Loads a VRM 1.0 / 0.x file via `VrmAdapter.ReadFile(System.String,VrmSomaRetarget.Mapping.BoneMappingOverride)` or returns the cached `VrmModel` when the canonical path, file SHA-256 content hash, and `mappingOverride` match a prior load. |
| `public bool Invalidate(string key)` | Removes a single entry by explicit `key`. Returns `true` if present. |
| `public bool TryGet(string key, out Skeleton? skeleton)` | Attempts to retrieve a cached `Skeleton` by its explicit `key`. |
| `public int InvalidateVrmFile(string path)` | Removes all cached VRM file entries associated with `path` (regardless of file hash or override). Returns the number of entries removed. |
| `public void Clear()` | Clears all entries from the cache and resets telemetry counters. |

### `TransferClip`

Transfers a whole `SomaClip` or `Soma77Clip` onto a target skeleton: each frame goes through the single-pose `RetargetCore.Transfer(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Skeleton)` (kept unchanged), the resulting target poses are made sign-continuous, and the diagnostics are reported once per clip instead of once per frame.

**Usage**

```csharp
using VrmSomaRetarget.Retarget;

// Default (FK transfer, IK off):
TransferClipResult fkResult = TransferClip.Transfer(somaClip, vrmSkeleton);

// Opt-in foot-contact IK (planted-foot anchors, E32 root height, two-bone leg IK):
TransferClipResult ikResult = TransferClip.Transfer(somaClip, vrmSkeleton, new ContactIkOptions());

// Sole-plane floor clamp alone (without planted-foot anchors):
TransferClipResult clamped = TransferClip.Transfer(
    somaClip, vrmSkeleton, new ContactIkOptions { Enable = false, FloorClamp = true });

// SOMA-30 -> SOMA-77 relaxed-hands expansion (drives all 30 VRM finger bones):
TransferClipResult withFingers = TransferClip.TransferExpanded(somaClip, vrmSkeleton);
```

```csharp
public static class VrmSomaRetarget.Retarget.TransferClip
```

| Member | Summary |
| --- | --- |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk = null)` | Transfers every frame of `clip` onto `target` without the foot-contact solve; the result is identical to the transfer without a contact step. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact)` | Transfers every frame of `clip` onto `target` and, when `contactIk` is given with `ContactIkOptions.Enable` or `ContactIkOptions.FloorClamp` set, applies the opt-in foot-contact solve of `FootContactSolver` to the transferred poses before the sign continuity pass. Without options (or with `Enable = false` and `FloorClamp = false`) the poses are unchanged. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits)` | Transfers every frame of `clip` onto `target` with optional foot-contact IK (`contactIk`) and opt-in hand-contact IK (`handContact`). When `handContact` is `null`, disabled, or carries no targets, the output is bit-identical to the non-hand-IK overload. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing)` | Transfers every frame of `clip` onto `target` with optional foot-contact IK (`contactIk`), opt-in hand-contact IK (`handContact`), and opt-in anatomical joint limits (`jointLimits`). Disabled passes leave poses bit-identical. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend)` | Transfers every frame of `clip` onto `target` with opt-in foot-contact IK, hand-contact IK, contact-safe temporal motion smoothing (`motionSmoothing`), and anatomical joint limits (run last so clamped limits hold after all solves and smoothing). Disabled passes leave poses bit-identical. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation)` | Transfers every frame of `clip` onto `target` with opt-in foot-contact IK, hand-contact IK, contact-aware constraint blending (`contactBlend`), contact-safe temporal motion smoothing (`motionSmoothing`), and anatomical joint limits (run last so clamped limits hold after all solves, blending, and smoothing). Disabled passes leave poses bit-identical. |
| `public static TransferClipResult Transfer(Soma77Clip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation, CollisionAwarenessOptions? collisionAwareness)` | Transfers every frame of `clip` onto `target` with opt-in body-orientation coordination (`bodyOrientation`), foot-contact IK, hand-contact IK, contact-aware constraint blending (`contactBlend`), contact-safe temporal motion smoothing (`motionSmoothing`), and anatomical joint limits (run last). Disabled passes leave poses bit-identical. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target)` | Transfers every frame of `clip` onto `target` with opt-in body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware constraint blending, body–environment collision awareness (`collisionAwareness`), contact-safe temporal motion smoothing, and anatomical joint limits (run last). Disabled passes leave poses bit-identical. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` using the canonical 77-tree T-pose rest skeleton (`Soma77Adapter.Skeleton`), driving the 30 VRM finger bones directly from the 77-joint finger chains, with optional foot-contact IK or floor clamping. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional foot-contact IK and opt-in hand-contact IK (preserving all 30 finger bone curls attached to the solved hand orientation). |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional foot-contact IK, opt-in hand-contact IK, and opt-in anatomical joint limits. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional foot-contact IK, opt-in hand-contact IK, contact-safe motion smoothing, and opt-in anatomical joint limits. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional foot-contact IK, opt-in hand-contact IK, contact-aware constraint blending (`contactBlend`), contact-safe motion smoothing, and opt-in anatomical joint limits. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional body-orientation coordination (`bodyOrientation`), foot-contact IK, opt-in hand-contact IK, contact-aware constraint blending (`contactBlend`), contact-safe motion smoothing, and opt-in anatomical joint limits. |
| `public static TransferClipResult Transfer(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation, CollisionAwarenessOptions? collisionAwareness)` | Transfers every frame of a 77-joint `Soma77Clip` onto `target` with optional body-orientation coordination, foot-contact IK, opt-in hand-contact IK, contact-aware constraint blending, body–environment collision awareness (`collisionAwareness`), contact-safe motion smoothing, and opt-in anatomical joint limits. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk = null)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton via `Soma77Adapter.ExpandClip(VrmSomaRetarget.Soma.SomaClip)` (relaxed-hands template + 30-joint overwrite + 77-tree FK) and transfers every frame onto `target`, driving all 30 canonical finger bones directly. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional foot-contact IK and opt-in hand-contact IK. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional foot-contact IK, hand-contact IK, and anatomical joint limits. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional foot-contact IK, hand-contact IK, contact-safe motion smoothing, and anatomical joint limits. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional foot-contact IK, hand-contact IK, contact-aware constraint blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware constraint blending, contact-safe motion smoothing, and anatomical joint limits. |
| `public static TransferClipResult TransferExpanded(SomaClip clip, Skeleton target, ContactIkOptions? contactIk, HandContactOptions? handContact, JointLimitOptions? jointLimits, MotionSmoothingOptions? motionSmoothing, ContactBlendOptions? contactBlend, BodyOrientationOptions? bodyOrientation, CollisionAwarenessOptions? collisionAwareness)` | Expands a 30-joint `SomaClip` onto the 77-joint SOMA skeleton and transfers every frame onto `target` with optional body-orientation coordination, foot-contact IK, hand-contact IK, contact-aware constraint blending, body–environment collision awareness, contact-safe motion smoothing, and anatomical joint limits. |

### `TransferClipResult`

The outcome of a clip transfer: the sign-continuous target poses, the diagnostics aggregated over the clip, the target skeleton and the root scale used.

```csharp
public sealed class VrmSomaRetarget.Retarget.TransferClipResult
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<ClipDiagnostic> Diagnostics { get; }` | The per-clip diagnostics: one entry per distinct (code, joint) raised while decoding and transferring the frames, with the first frame it occurred on and how many frames carried it. |
| `public IReadOnlyList<Pose> Poses { get; }` | Per-frame target poses in frame order, with joint positions from forward kinematics and local rotations whose sign is continuous across frames (see `QuaternionSignContinuity`). |
| `public Skeleton Target { get; }` | The target skeleton. |
| `public Soma77Clip? ExpandedClip { get; }` | The 77-joint SOMA clip when transferred on the SOMA-77 path, or null on the 30-joint path. |
| `public SomaClip Clip { get; }` | The source clip that was transferred. |
| `public bool BodyOrientationApplied { get; }` | Whether the optional upper-body and pelvis orientation coordination pass was applied to `TransferClipResult.Poses`. |
| `public bool CollisionAwarenessApplied { get; }` | Whether the optional body–environment collision-awareness pass was applied to `TransferClipResult.Poses`. |
| `public bool ContactBlendApplied { get; }` | Whether the optional contact-aware constraint blending pass was applied to `TransferClipResult.Poses`. |
| `public bool ContactIkApplied { get; }` | Whether the optional foot-contact solve was applied to `TransferClipResult.Poses`. |
| `public bool HandContactIkApplied { get; }` | Whether the optional hand-contact IK solve was applied to `TransferClipResult.Poses`. |
| `public bool JointLimitsApplied { get; }` | Whether the optional anatomical joint-limit pass was applied to `TransferClipResult.Poses`. |
| `public bool MotionSmoothingApplied { get; }` | Whether the optional temporal motion smoothing pass was applied to `TransferClipResult.Poses`. |
| `public bool Soma77Applied { get; }` | Whether the transfer ran through the 77-joint SOMA skeleton (driving the articulated finger chains). |
| `public float Fps { get; }` | Frame rate of the source clip, Hz. |
| `public float RootScale { get; }` | The target-to-source hip height ratio used to scale the root displacement. |
| `public int FrameCount { get; }` | Number of frames in the clip. |
| `public string? Name { get; }` | Optional name of the source clip. |

### `TwoHandConstraint`

Two-hand coordination constraint enforcing a required separation `TwoHandConstraint.SpanMetres` between `HumanoidJoint.LeftHand` and `HumanoidJoint.RightHand` while grasping or carrying an object.

```csharp
public sealed class VrmSomaRetarget.Retarget.TwoHandConstraint
```

| Member | Summary |
| --- | --- |
| `public TwoHandConstraint()` |  |
| `public HandContactTarget? LeftTarget { get; init; }` | Optional desired left-hand target (`HandContactTarget.Hand` must be `HumanoidJoint.LeftHand`). When `null`, uses the frame's FK left-hand position and orientation as the raw anchor before enforcing `TwoHandConstraint.SpanMetres`. |
| `public HandContactTarget? RightTarget { get; init; }` | Optional desired right-hand target (`HandContactTarget.Hand` must be `HumanoidJoint.RightHand`). When `null`, uses the frame's FK right-hand position and orientation as the raw anchor before enforcing `TwoHandConstraint.SpanMetres`. |
| `public float LeftDistributionBias { get; init; }` | Fraction of the span residual applied to `LeftHand` in `[0, 1]`. `0.5` (default) distributes the correction symmetrically preserving the midpoint; `0` anchors `LeftHand` and moves only `RightHand`; `1` anchors `RightHand` and moves only `LeftHand`. |
| `public float SpanMetres { get; init; }` | Required distance between `LeftHand` and `RightHand` contact points in metres (must be > 0). |
| `public float SpanToleranceMetres { get; init; }` | Maximum allowed deviation between the achieved post-IK inter-hand distance and the required span before `DiagnosticCodes.TwoHandSpanUnreachable` is emitted. Defaults to `0.005` m (5 mm). |
| `public float Weight { get; init; }` | Overall blend weight of this constraint in `[0, 1]`. Defaults to `1`. |
| `public int? EndFrame { get; init; }` | Optional inclusive end frame index when used inside `HandContactOptions.TwoHandConstraints` (`null` means the last frame). |
| `public int? StartFrame { get; init; }` | Optional inclusive start frame index when used inside `HandContactOptions.TwoHandConstraints` (`null` means frame 0). |

## `VrmSomaRetarget.Soma`

### `Rotation6D`

The SOMA 6D rotation convention: six values are the first two columns of the joint's rotation matrix in SOMA model space, `(R00, R10, R20, R01, R11, R21)` (column 0 then column 1). The inverse is Gram-Schmidt orthonormalization of the two columns followed by a matrix-to-quaternion conversion.

```csharp
public static class VrmSomaRetarget.Soma.Rotation6D
```

| Member | Summary |
| --- | --- |
| `public const float DegenerateThreshold = 1E-08f` | Below this length of `x x y_raw` the 6D input is degenerate. |
| `public const int Size = 6` | Number of values per joint. |
| `public static Mat3 ToMatrix(ReadOnlySpan<float> d)` | Reconstructs the rotation matrix from six values (E24). `degenerate` is set when any value is not finite (NaN or infinity; the result is then `Mat3.Identity`), when the first column `x_raw` has zero length, or when the cross-product guard trips (parallel columns or a zero second column); the last two cases choose the third column from a deterministic perpendicular. The result is always a proper rotation (determinant +1) and never contains NaN. |
| `public static Mat3 ToMatrix(ReadOnlySpan<float> d, out bool degenerate)` | Reconstructs the rotation matrix from six values. |
| `public static Quaternion ToQuaternion(ReadOnlySpan<float> d)` | Reconstructs the rotation quaternion from six values. |
| `public static Quaternion ToQuaternion(ReadOnlySpan<float> d, out bool degenerate)` | Reconstructs the rotation quaternion from six values. |
| `public static float[] FromMatrix(Mat3 r)` | Writes the first two columns of a rotation matrix as six values. |
| `public static float[] FromQuaternion(Quaternion q)` | Writes the 6D values of a rotation quaternion. |
| `public static void FromMatrix(Mat3 r, Span<float> destination)` | Returns the 6D values of a rotation matrix. |
| `public static void FromQuaternion(Quaternion q, Span<float> destination)` | Returns the 6D values of a rotation quaternion. |

### `Soma77Adapter`

The SOMA 77-joint (`somaskel77`) adapter and SOMA-30 to SOMA-77 expansion layer: expands a SOMA-30 pose into a full 77-joint pose by Kimodo's template-fill rule (`SOMASkeleton30.to_SOMASkeleton77`), collapses a 77-joint pose back to SOMA-30 by Kimodo's `from_SOMASkeleton77` rule, and exposes the canonical 56-joint SOMA-77 skeleton (26 body joints plus the 30 canonical finger joints) for direct retargeting onto VRM avatars.

**Usage**

```csharp
using VrmSomaRetarget.Soma;

Soma77Clip expanded = Soma77Adapter.ExpandClip(soma30Clip);
// Or pass soma30Clip directly to TransferClip.TransferExpanded(soma30Clip, vrm).
```

```csharp
public static class VrmSomaRetarget.Soma.Soma77Adapter
```

| Member | Summary |
| --- | --- |
| `public const int JointCount = 77` | Number of joints in the full SOMA 77-joint skeleton. |
| `public const string RelaxedHandsTemplateSha256 = "64a3828e0d1ef1f1de8228c74eba8040c0810d898169f1892d8997a213b2b64c"` | SHA-256 of the upstream Kimodo `relaxed_hands_rest_pose.npy` asset (commit `e1c219c`, Apache-2.0). |
| `public const string SkeletonName = "SOMA-77"` | Informative name of the SOMA 77-joint canonical skeleton. |
| `public const string StandardTposeBvhSha256 = "3e8cdaf72d2b12a25450ff1af7da261175a830e186c1e07ff094f99ef604d85b"` | SHA-256 of the upstream Kimodo `somaskel77_standard_tpose.bvh` asset (commit `e1c219c`, Apache-2.0). |
| `public const string UpstreamCommit = "e1c219c"` | Upstream Kimodo commit pinning both skeleton assets. |
| `public static IReadOnlyList<Quaternion> RelaxedHandsTemplate { get; }` | The 77 T-pose-relative local rotations of Kimodo's `relaxed_hands_rest_pose.npy` template (38 finger curls, 39 identity joints). |
| `public static IReadOnlyList<ValueTuple<int, HumanoidJoint>> CanonicalJointMapping { get; }` | All 56 canonical SOMA-77 joint mappings (26 body joints + 30 finger joints). |
| `public static IReadOnlyList<ValueTuple<int, HumanoidJoint>> FingerJointMapping { get; }` | The 30 articulated SOMA-77 finger joint indices mapped to canonical `HumanoidJoint` values. |
| `public static IReadOnlyList<Vector3> RestLocalOffsets { get; }` | The 77 rest local offsets in metres from the Kimodo standard T-pose BVH. |
| `public static IReadOnlyList<Vector3> RestPositions { get; }` | The 77 rest world positions in metres from the Kimodo standard T-pose BVH. |
| `public static IReadOnlyList<int> ParentIndices { get; }` | Parent index of each joint in `Soma77Adapter.JointNames` (-1 for Hips). |
| `public static IReadOnlyList<string> JointNames { get; }` | The 77 `somaskel77` joint names in Kimodo bone order. |
| `public static Skeleton Skeleton { get; }` | The canonical 56-joint SOMA-77 skeleton (standard 77-tree T-pose rest). |
| `public static SkeletonDefinition Definition { get; }` | The canonical 56-joint SOMA-77 skeleton definition (standard 77-tree T-pose rest). |
| `public static Pose Decode(Soma77Pose pose77)` | Decodes a `Soma77Pose` into a canonical `Pose` on `Soma77Adapter.Skeleton` (56 joints: 26 body joints + 30 canonical finger joints). |
| `public static Pose Decode(Soma77Pose pose77, out IReadOnlyList<Diagnostic> diagnostics)` | Decodes a `Soma77Pose` into a canonical `Pose` on `Soma77Adapter.Skeleton` (56 joints: 26 body joints + 30 canonical finger joints). A non-finite input reports `DiagnosticCodes.SomaNonFinitePose` and returns the canonical rest pose. |
| `public static Soma77Clip ExpandClip(SomaClip clip)` | Expands a whole 30-joint `SomaClip` into a `Soma77Clip` by expanding every frame with `Soma77Adapter.Expand(VrmSomaRetarget.Soma.SomaPose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)` and expanding any 4-joint contact labels into 6-column SOMA-77 foot contacts (toe-end copies toe-base). |
| `public static Soma77Pose Expand(Pose canonicalSoma30Pose, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Expands a SOMA-30 pose into a full 77-joint pose by Kimodo's `SOMASkeleton30.to_SOMASkeleton77` rule: starts from `Soma77Adapter.RelaxedHandsTemplate`, overwrites the 30 named joint slots with the pose's T-pose-relative local rotations on the 30-joint tree, and runs forward kinematics on the 77-joint tree. |
| `public static Soma77Pose Expand(SomaPose somaPose, IReadOnlyList<Quaternion> templateLocalRotations, SomaRotationConvention convention = SomaRotationConvention.Absolute, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Expands a SOMA-30 pose using an explicit 77-joint template of T-pose-relative local rotations (defaults to `Soma77Adapter.RelaxedHandsTemplate` in the single-template overload). |
| `public static Soma77Pose Expand(SomaPose somaPose, SomaRotationConvention convention = SomaRotationConvention.Absolute, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Expands a canonical SOMA-30 `Pose` (on `SomaAdapter.GetSkeleton(VrmSomaRetarget.Soma.SomaRestReference)`) into a full 77-joint pose using `Soma77Adapter.RelaxedHandsTemplate`. |
| `public static Soma77Pose ForwardKinematics(Quaternion[] localRotations, Vector3 rootPosition)` | Computes 77-tree forward kinematics (global T-pose-relative rotations and model-space positions) from 77 T-pose-relative local rotations and a root position. |
| `public static SomaPose CollapseToSoma30(Soma77Pose pose77, SomaRotationConvention convention = SomaRotationConvention.TposeRelative, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Collapses a 77-joint pose back to a 30-joint `SomaPose` by Kimodo's `from_SOMASkeleton77` rule: takes each of the 30 named joints' local rotations from the 77-joint tree, composes them on the 30-joint tree, and computes 30-tree forward kinematics. This is the exact inverse of `Soma77Adapter.Expand(VrmSomaRetarget.Soma.SomaPose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)`. |
| `public static bool[] ExpandFootContacts(IReadOnlyCollection<HumanoidJoint> planted)` | Expands 4-column SOMA-30 foot contacts (`[LeftFoot, LeftToeBase, RightFoot, RightToeBase]`) into 6-column SOMA-77 foot contacts (`[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot, RightToeBase, RightToeEnd]`) by Kimodo's `output_to_SOMASkeleton77` rule: each toe end copies its toe base. |
| `public static bool[] ExpandFootContacts(ReadOnlySpan<bool> fourContacts)` | Expands a frame's planted canonical contact joints into 6-column SOMA-77 foot contacts (toe-end copies toe-base). |

### `Soma77Clip`

A SOMA 77-joint animation clip: an ordered list of `Soma77Pose` frames at a frame rate, together with optional 4-joint canonical contact labels, 6-column SOMA-77 foot contacts (`[LeftFoot, LeftToeBase, LeftToeEnd, RightFoot, RightToeBase, RightToeEnd]`), named phases and captures.

```csharp
public sealed class VrmSomaRetarget.Soma.Soma77Clip
```

| Member | Summary |
| --- | --- |
| `public const int FootContactColumns = 6` | Number of foot-contact columns in the 77-joint export layout. |
| `public Soma77Clip(string? name, float fps, IReadOnlyList<Soma77Pose> frames, IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? contactLabelsPerFrame = null, IReadOnlyList<bool[]?>? footContacts6PerFrame = null, IReadOnlyList<SomaClipPhase>? phases = null, IReadOnlyList<SomaClipCapture>? captures = null, SomaRestReference restReference = SomaRestReference.ProducerTpose, SomaClip? sourceClip = null)` |  |
| `public IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? ContactLabelsPerFrame { get; }` | Optional 4-joint canonical contact labels aligned with `Soma77Clip.Frames`. |
| `public IReadOnlyList<Soma77Pose> Frames { get; }` | The 77-joint frames in playback order. |
| `public IReadOnlyList<SomaClipCapture> Captures { get; }` | Named frames captured for inspection or rendering. |
| `public IReadOnlyList<SomaClipPhase> Phases { get; }` | Named phases of the clip and the contact joints each phase keeps planted. |
| `public IReadOnlyList<bool[]?>? FootContacts6PerFrame { get; }` |  |
| `public SomaClip? SourceClip { get; }` | The originating 30-joint clip when expanded from one, or null. |
| `public SomaRestReference RestReference { get; }` | The SOMA rest reference associated with the source clip. |
| `public double DurationSeconds { get; }` | Duration of the clip at `Soma77Clip.Fps`: `(frames - 1) / fps`. |
| `public float Fps { get; }` | Frame rate of the clip, Hz. |
| `public int FrameCount { get; }` | Number of frames in the clip. |
| `public string? Name { get; }` | Optional display name of the clip. |
| `public Soma77Clip Clone()` | Returns a deep copy of the clip. |
| `public SomaClip ToSoma30Clip()` | Returns the 30-joint `SomaClip` view of this clip: `Soma77Clip.SourceClip` when present, otherwise collapsed frame by frame with `Soma77Adapter.CollapseToSoma30(VrmSomaRetarget.Soma.Soma77Pose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)`. |

### `Soma77Pose`

A SOMA 77-joint pose (`somaskel77`): model-space joint positions, T-pose-relative local rotations and T-pose-relative global rotations on the 77-joint skeleton tree (26 body joints, 38 finger joints, 10 finger end markers, `HeadEnd`, `LeftToeEnd` and `RightToeEnd`), in Kimodo's `somaskel77` bone order.

```csharp
public sealed class VrmSomaRetarget.Soma.Soma77Pose
```

| Member | Summary |
| --- | --- |
| `public const int JointCount = 77` | Number of joints in the SOMA 77-joint layout. |
| `public Soma77Pose(Vector3[] positions, Quaternion[] localRotations, Quaternion[] globalRotations)` |  |
| `public Quaternion[] GlobalRotations { get; }` |  |
| `public Quaternion[] LocalRotations { get; }` |  |
| `public Vector3[] Positions { get; }` |  |
| `public Soma77Pose Clone()` | Returns a deep copy of the pose. |

### `SomaAdapter`

The SOMA 30-joint adapter: the canonical SOMA skeleton, the pose representation (joint positions plus 6D rotations in SOMA model space), and the SOMA motion feature frame.

**Usage**

```csharp
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Soma;

SomaPose somaPose = SomaAdapter.FromRotation6D(rot6d, positions, out var diagnostics);
Pose canonical = SomaAdapter.Decode(
    somaPose,
    SomaRotationConvention.Absolute,
    SomaRestReference.ProducerTpose);
```

```csharp
public static class VrmSomaRetarget.Soma.SomaAdapter
```

| Member | Summary |
| --- | --- |
| `public const SomaRestReference DefaultRestReference = SomaRestReference.ProducerTpose` | The default rest reference: the producer's own (Kimodo standard) T-pose. |
| `public const SomaRotationConvention DefaultRotationConvention = SomaRotationConvention.Absolute` | The default rotation convention: absolute model-space joint orientations (today's behaviour). Kimodo NPZ input is T-pose-relative and must select `SomaRotationConvention.TposeRelative`. |
| `public const float ReferenceHeight = 1.75894f` | Height of the default rest reference (the producer's standard T-pose) to `HeadEnd`, metres. Informative only: the 30-joint layout has no head-end joint and no math uses this value (root motion uses the hips rest height, `Skeleton.HipHeight`). |
| `public const float SampleRateHz = 30f` | The SOMA motion sampling rate, Hz. |
| `public const string SkeletonName = "SOMA-30"` | Informative name of the SOMA canonical skeleton. |
| `public const float SomaXv020ReferenceHeight = 1.7717f` | Height of the SOMA-X v0.2.0 rest reference to `HeadEnd`, metres (informative). |
| `public static IReadOnlyList<int> ContactJointIndices { get; }` | The four SOMA foot-contact joints (output columns 0..3): LeftFoot, LeftToeBase, RightFoot, RightToeBase. |
| `public static IReadOnlyList<string> JointNames { get; }` | The SOMA joint names in model order. |
| `public static Skeleton Skeleton { get; }` | The default SOMA 30-joint skeleton (producer T-pose). |
| `public static SkeletonDefinition Definition { get; }` | The default SOMA 30-joint skeleton definition (producer T-pose). |
| `public static Pose Decode(SomaPose somaPose)` | Decodes a `SomaPose` into a canonical pose on the default SOMA skeleton (producer T-pose) using the default rotation convention (absolute global rotations). |
| `public static Pose Decode(SomaPose somaPose, SomaRotationConvention convention, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Decodes a `SomaPose` into a canonical pose on the SOMA skeleton of `restReference`. |
| `public static Pose Decode(SomaPose somaPose, SomaRotationConvention convention, SomaRestReference restReference, out IReadOnlyList<Diagnostic> diagnostics)` | Decodes a `SomaPose` into a canonical pose on the SOMA skeleton of `restReference`: local rotations from the global orientations and the hips position as the root translation; joint positions are recomputed by forward kinematics on the rest offsets. `convention` interprets the input global rotations as absolute `W_m` or as T-pose-relative `Delta = W_m O^T`; under `SomaRotationConvention.TposeRelative` all-identity input returns the rest / T-pose. A non-finite input is reported as an error diagnostic and returns the rest pose. |
| `public static Skeleton GetSkeleton(SomaRestReference restReference)` | The SOMA 30-joint skeleton for `restReference`. |
| `public static SkeletonDefinition GetDefinition(SomaRestReference restReference)` | The SOMA 30-joint skeleton definition for `restReference`. |
| `public static SomaFeatureFrame EncodeFrame(Pose somaPose, Pose? nextPose = null)` | Encodes one SOMA feature frame (E26-E30): the 29 positions relative to the root ground position, the 30 6D rotations, the global root feature and the local root feature. When `nextPose` is given its root displacement and heading change give the local root velocities; otherwise the velocities are zero (the last-frame rule). This is the model-space encoding; use `SomaAdapter.EncodeFrame(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Soma.SomaAlignment,VrmSomaRetarget.Canonical.Pose)` to encode a sequence in the aligned frame the MotionBricks model expects. |
| `public static SomaFeatureFrame EncodeFrame(Pose somaPose, SomaAlignment alignment, Pose? nextPose = null)` | Encodes one SOMA feature frame after applying `alignment` to both poses: the aligned frame has the reference pose's ground position removed and its heading turned to +X (MATH sections 3.3 and 9.2). This is the frame the MotionBricks model expects — the last context pose at the origin, facing +X — and its predicted frames are mapped back with `SomaAlignment.Undo(VrmSomaRetarget.Canonical.Pose)`. |
| `public static SomaPose DecodeLocalPoses(ReadOnlySpan<float> localPoses, Vector3 hipsPosition, out IReadOnlyList<Diagnostic> diagnostics)` | Decodes the rotation block of a SOMA feature frame, as the SOMA engine does: the global rotations come from the 30 6D values and the joint positions from forward kinematics on the SOMA rest offsets rooted at `hipsPosition`. The 87 stored position values are features and are not used to reconstruct the pose. |
| `public static SomaPose DecodeLocalPoses(ReadOnlySpan<float> localPoses, Vector3 hipsPosition, out IReadOnlyList<Diagnostic> diagnostics, SomaRestReference restReference)` | Decodes the rotation block of a SOMA feature frame on the SOMA skeleton of `restReference` (the 30 6D values are absolute model-space rotations). |
| `public static SomaPose Encode(Pose somaPose)` | Encodes a canonical pose on the default SOMA skeleton as a `SomaPose` using the default rotation convention (absolute global rotations). |
| `public static SomaPose Encode(Pose somaPose, SomaRestReference restReference)` | Encodes a canonical pose on the SOMA skeleton of `restReference` as a `SomaPose` using the default rotation convention (absolute global rotations). |
| `public static SomaPose Encode(Pose somaPose, SomaRotationConvention convention, SomaRestReference restReference = SomaRestReference.ProducerTpose)` | Encodes a canonical pose on the SOMA skeleton of `restReference` as a `SomaPose`: model-space joint positions from forward kinematics, and the 30 global rotations written as absolute orientations `W_m` (`SomaRotationConvention.Absolute`) or as T-pose-relative deltas `Delta = W_m O^T` (`SomaRotationConvention.TposeRelative`). |
| `public static SomaPose FromRotation6D(ReadOnlySpan<float> rotation6D, Vector3[] positions, out IReadOnlyList<Diagnostic> diagnostics)` | Builds a `SomaPose` from the 180 rotation values and 30 joint positions, orthonormalizing each 6D rotation. The rotations are stored as given; `SomaAdapter.Decode(VrmSomaRetarget.Soma.SomaPose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)` interprets them through the chosen rotation convention. A degenerate 6D input (zero-length first column, parallel columns or a non-finite value) is reported as a diagnostic and reconstructed deterministically: non-finite values return the identity rotation, the other cases use a deterministic perpendicular. |
| `public static float HeadingFromLegs(Vector3 leftLegPosition, Vector3 rightLegPosition)` | The heading of a SOMA pose in radians from the leg joints (E3): the ground-plane direction perpendicular to the vector from the left leg to the right leg. Facing +Z gives 0. |
| `public static float[] ToRotation6D(SomaPose pose)` | The 180 rotation values (30 joints times 6) of a `SomaPose`. |

### `SomaAlignment`

The placement alignment MotionBricks applies to a SOMA sequence before encoding (MATH sections 3.3 and 9.2): the ground position of the last context pose is removed, its heading is turned to the configured ground direction (default +X) and the root height is kept.

```csharp
public sealed class VrmSomaRetarget.Soma.SomaAlignment
```

| Member | Summary |
| --- | --- |
| `public const float FacingPositiveX = 1.5707964f` | The heading of a pose facing +X under E3, radians (π/2); the default desired heading. |
| `public Quaternion Rotation { get; }` | The rotation about +Y that `SomaAlignment.Apply(VrmSomaRetarget.Canonical.Pose)` multiplies onto the world orientations. |
| `public Vector3 GroundPosition { get; }` | The removed ground position of the reference pose, `(x, 0, z)` in model space, metres. |
| `public float Angle { get; }` | The rotation about +Y that `SomaAlignment.Apply(VrmSomaRetarget.Canonical.Pose)` multiplies onto the world orientations, radians. |
| `public float DesiredHeading { get; }` | The heading the aligned reference pose faces, radians. |
| `public float Heading { get; }` | The heading of the reference pose, radians (E3). |
| `public float RootHeight { get; }` | The root height of the reference pose, metres (kept by the alignment). |
| `public Pose Apply(Pose pose)` | Maps a pose of the sequence into the model's frame: `W' = R W` and `P' = R (P − g)` for every joint, with `R` the rotation about +Y by `SomaAlignment.Angle` and `g` the `SomaAlignment.GroundPosition`. The reference pose lands at the origin, at `SomaAlignment.RootHeight`, facing `SomaAlignment.DesiredHeading`. |
| `public Pose Undo(Pose pose)` | The inverse of `SomaAlignment.Apply(VrmSomaRetarget.Canonical.Pose)`: restores the placement of a pose in the aligned frame (for example a decoded model frame): `W = R⁻¹ W'` and `P = R⁻¹ P' + g`. |
| `public static SomaAlignment FromPose(Pose referencePose, float desiredHeading = 1.5707964f)` | The alignment whose reference pose is `referencePose` — the last context pose of the sequence: its ground position is removed, its heading is turned to `desiredHeading` (default `SomaAlignment.FacingPositiveX`), and its root height is kept. |

### `SomaClip`

A first-class SOMA clip: an ordered list of SOMA poses, the frame rate, the rotation convention and rest reference its frames are interpreted with, and the optional source contact labels, named phases and captures.

```csharp
public sealed class VrmSomaRetarget.Soma.SomaClip
```

| Member | Summary |
| --- | --- |
| `public SomaClip(string? name, float fps, IReadOnlyList<SomaPose> frames, IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? contactLabelsPerFrame = null, IReadOnlyList<SomaClipPhase>? phases = null, IReadOnlyList<SomaClipCapture>? captures = null, SomaRotationConvention rotationConvention = SomaRotationConvention.Absolute, SomaRestReference restReference = SomaRestReference.ProducerTpose)` |  |
| `public IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? ContactLabelsPerFrame { get; }` | Optional source contact labels aligned with `SomaClip.Frames`: per frame, the joints the source marks as planted, or null when the frame carries no label. The property is null when the source has no contact labels at all. |
| `public IReadOnlyList<SomaClipCapture> Captures { get; }` | Named frames captured for inspection or rendering. |
| `public IReadOnlyList<SomaClipPhase> Phases { get; }` | Named phases of the clip and the contact joints each phase keeps planted. |
| `public IReadOnlyList<SomaPose> Frames { get; }` | The frames of the clip, in playback order. |
| `public SomaRestReference RestReference { get; }` | The SOMA rest reference `SomaClip.Frames` are expressed against. |
| `public SomaRotationConvention RotationConvention { get; }` | The convention `SomaClip.Frames`' global rotations are interpreted with. |
| `public double DurationSeconds { get; }` | Duration of the clip at `SomaClip.Fps`: `(frames - 1) / fps`. |
| `public float Fps { get; }` | Frame rate of the clip, Hz. |
| `public int FrameCount { get; }` | Number of frames in the clip. |
| `public string? Name { get; }` | Optional display name of the clip. |
| `public SomaClip Clone()` | Returns a deep copy of the clip. |

### `SomaClipCapture`

A named frame of a SOMA clip captured for inspection or rendering.

```csharp
public sealed class VrmSomaRetarget.Soma.SomaClipCapture : IEquatable<SomaClipCapture>
```

| Member | Summary |
| --- | --- |
| `public SomaClipCapture(string Name, int Frame)` | A named frame of a SOMA clip captured for inspection or rendering. |
| `public int Frame { get; init; }` |  |
| `public string Name { get; init; }` |  |
| `public bool Equals(SomaClipCapture? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(SomaClipCapture? left, SomaClipCapture? right)` |  |
| `public static bool op_Inequality(SomaClipCapture? left, SomaClipCapture? right)` |  |
| `public void Deconstruct(out string Name, out int Frame)` |  |

### `SomaClipPhase`

A named frame range of a SOMA clip and the contact joints its source marks as planted in it.

```csharp
public sealed class VrmSomaRetarget.Soma.SomaClipPhase : IEquatable<SomaClipPhase>
```

| Member | Summary |
| --- | --- |
| `public SomaClipPhase(string Name, int FirstFrame, int LastFrame, IReadOnlyList<HumanoidJoint> Planted)` | A named frame range of a SOMA clip and the contact joints its source marks as planted in it. |
| `public IReadOnlyList<HumanoidJoint> Planted { get; init; }` |  |
| `public int FirstFrame { get; init; }` |  |
| `public int LastFrame { get; init; }` |  |
| `public string Name { get; init; }` |  |
| `public bool Equals(SomaClipPhase? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(SomaClipPhase? left, SomaClipPhase? right)` |  |
| `public static bool op_Inequality(SomaClipPhase? left, SomaClipPhase? right)` |  |
| `public void Deconstruct(out string Name, out int FirstFrame, out int LastFrame, out IReadOnlyList<HumanoidJoint> Planted)` |  |

### `SomaFeatureFrame`

One frame of the SOMA motion feature tensor: the 87 joint positions relative to the root's ground position and the 180 rotation values packed as `local_poses`, plus the global root feature (position + heading) and the local root feature (velocities + root height).

```csharp
public sealed class VrmSomaRetarget.Soma.SomaFeatureFrame
```

| Member | Summary |
| --- | --- |
| `public const int GlobalRootLength = 5` | Length of the global root feature. |
| `public const int LocalPosesLength = 267` | Length of `local_poses` (87 + 180). |
| `public const int LocalRootLength = 4` | Length of the local root feature. |
| `public const int PositionLength = 87` | Number of values in the position block (29 joints times 3). |
| `public const int Rotation6DLength = 180` | Number of values in the rotation block (30 joints times 6). |
| `public SomaFeatureFrame(float[] localPoses, float[] globalRootValues, float[] localRootValues)` |  |
| `public float[] GlobalRootValues { get; }` |  |
| `public float[] LocalPoses { get; }` |  |
| `public float[] LocalRootValues { get; }` |  |

### `SomaPose`

A SOMA 30-joint pose in the motion representation: model-space joint positions and model-space global joint rotations, in SOMA model order.

```csharp
public sealed class VrmSomaRetarget.Soma.SomaPose
```

| Member | Summary |
| --- | --- |
| `public const int JointCount = 30` | Number of joints in the SOMA motion layout. |
| `public SomaPose(Vector3[] positions, Quaternion[] globalRotations)` |  |
| `public Quaternion[] GlobalRotations { get; }` |  |
| `public Vector3[] Positions { get; }` |  |
| `public SomaPose Clone()` | Returns a deep copy of the pose. |

### `SomaRestReference`

The SOMA rest reference: the rest pose of the 30-joint canonical SOMA skeleton (its rest offsets and rest world orientations `O`) used to separate a pose's orientation delta `Delta = W_m O^T` from its absolute global rotations `W_m`.

```csharp
public enum VrmSomaRetarget.Soma.SomaRestReference
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `ProducerTpose` | `0` | The producer's own T-pose: Kimodo's standard T-pose (the skeleton MotionBricks and Kimodo use). Rest offsets and rest world orientations come from the Apache-2.0 Kimodo assets `kimodo/assets/skeletons/somaskel77/somaskel77_standard_tpose.bvh` and `standard_t_pose_global_offsets_rots.p`: hips at y = 1.0 m, shin tilted 4.72 degrees back (ankle 43.7 mm behind the SOMA-X v0.2.0 position), thigh tilted 1.06 degrees back. This is the default. |
| `SomaXv020` | `1` | SOMA-X v0.2.0: the `t_pose_world__v0.2.0` world orientations with the SOMA-X 30-joint rest offsets. Vertical shins (0 degrees), hips at y = 1.01282 m. Kept for data authored against the older reference. |

### `SomaRotationConvention`

How the 30 global rotation matrices of a SOMA pose are interpreted by `SomaAdapter.Decode(VrmSomaRetarget.Soma.SomaPose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)` (and written by the matching `SomaAdapter.Encode(VrmSomaRetarget.Canonical.Pose,VrmSomaRetarget.Soma.SomaRotationConvention,VrmSomaRetarget.Soma.SomaRestReference)`).

```csharp
public enum VrmSomaRetarget.Soma.SomaRotationConvention
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Absolute` | `0` | Absolute model-space joint orientations `W_m` (the SOMA-X and MotionBricks convention): the pose's orientation delta is `Delta(b) = W_m(b) O(b)^T`. This is today's behaviour and the default. |
| `TposeRelative` | `1` | T-pose-relative global rotations `Delta` (the Kimodo NPZ `global_rot_mats` convention: rest = identity matrices): the pose's absolute orientation is `W_m(b) = Delta(b) O(b)`. All identity rotations therefore decode to the canonical rest / T-pose. |

## `VrmSomaRetarget.Validation`

### `BodyMeshLayerAccounting`

Accounting for the two-layer body-mesh penetration metric (the body skin layer and the clothing layer). The two layers are NOT a partition of the inside test: a skirt surface sample's algebraic ray-crossing vote is counted over each layer separately and the whole-mesh vote is the sum of the two. A sample can therefore be inside both layer votes, inside neither layer vote while the summed whole-mesh vote is above the threshold, or inside exactly one layer vote while the summed whole-mesh vote is not (the other layer's vote is negative, as with the open blouse bowl seen from outside). The exact identity is `whole = skin + clothing - both + neither - layerOnly`, where `layerOnly` is the count of samples inside exactly one layer vote whose summed whole-mesh vote is not above the threshold. The helper also exposes the residual form `skin + clothing - both + neither - whole`, which must equal the explicit `layerOnly` count.

```csharp
public static class VrmSomaRetarget.Validation.BodyMeshLayerAccounting
```

| Member | Summary |
| --- | --- |
| `public static bool IsConsistent(long whole, long skin, long clothing, long both, long neither, long layerOnly)` | True when the counts satisfy the two-layer accounting identity exactly. |
| `public static long ExpectedWhole(long skin, long clothing, long both, long neither, long layerOnly)` | The whole-mesh count implied by the layer counts and the explicit layer-only count. |
| `public static long LayerOnlyResidual(long whole, long skin, long clothing, long both, long neither)` | The residual layer-only count implied by the reported clip or frame counts. |

### `Contact`

The geometric contact rule of MATH section 11.2 and the ground alignment policies of section 11.3. These are validation and Phase 3 helpers: the v0.1 retarget core measures contact but does not enforce it and does not shift the ground.

```csharp
public static class VrmSomaRetarget.Validation.Contact
```

| Member | Summary |
| --- | --- |
| `public static ContactState Classify(float gap, float speed, ContactTolerances? tolerances = null)` | Classifies a contact joint from its signed gap and its speed (metres, metres per second). Precedence: penetration, elevation, motion, planted; the band edges are inclusive. |
| `public static float Gap(float jointHeight, float restHeight)` | The signed gap of a joint: its height above the rig's own contact reference, metres. |
| `public static float MinGapShift(IReadOnlyList<float> gaps)` | The min-gap ground shift of E32: `delta = -min(gaps)` over the planted joints, 0 when the set is empty. After the shift no joint of the set is below its reference and at least one touches it; it is the smallest shift with that property. |
| `public static float WeightedLeastSquaresShift(IReadOnlyList<float> gaps, IReadOnlyList<float>? weights = null)` | The equal-weight or weighted least-squares shift of E32b: `delta = -sum(w g) / sum(w)`. Minimises the weighted squared gaps; individual residuals may be positive or negative. |

### `ContactState`

The four-state contact classification of E31a-E31d.

```csharp
public enum VrmSomaRetarget.Validation.ContactState
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Planted` | `0` | Inside the tolerance band and slow: the joint is on the ground. |
| `Penetrated` | `1` | Below the band: the joint has sunk below its contact reference by more than the penetration allowance. |
| `Elevated` | `2` | Above the band: the joint is off the ground. |
| `Moving` | `3` | Inside the band but moving faster than the velocity tolerance. |

### `ContactTolerances`

The contact tolerances of E31: `h_tol`, `p_tol` and `v_tol`. Proposed defaults.

```csharp
public sealed class VrmSomaRetarget.Validation.ContactTolerances
```

| Member | Summary |
| --- | --- |
| `public ContactTolerances()` |  |
| `public float HeightTolerance { get; init; }` | Allowed height above the contact reference, metres (`h_tol`). |
| `public float PenetrationTolerance { get; init; }` | Allowed compression below the contact reference, metres (`p_tol`). |
| `public float VelocityTolerance { get; init; }` | Maximum speed of a planted joint, metres per second (`v_tol`). |
| `public static ContactTolerances Default { get; }` | The proposed defaults: 0.02 m, 0.03 m, 0.15 m/s. |

### `LimbSegment`

One limb segment: the world-space vector from a parent joint to its child (upper arm to lower arm, lower arm to hand, upper leg to lower leg, lower leg to foot).

```csharp
public readonly struct VrmSomaRetarget.Validation.LimbSegment : IEquatable<LimbSegment>
```

| Member | Summary |
| --- | --- |
| `public LimbSegment(HumanoidJoint Parent, HumanoidJoint Child)` | One limb segment: the world-space vector from a parent joint to its child (upper arm to lower arm, lower arm to hand, upper leg to lower leg, lower leg to foot). |
| `public HumanoidJoint Child { get; init; }` |  |
| `public HumanoidJoint Parent { get; init; }` |  |
| `public bool Equals(LimbSegment other)` |  |
| `public override bool Equals(object obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(LimbSegment left, LimbSegment right)` |  |
| `public static bool op_Inequality(LimbSegment left, LimbSegment right)` |  |
| `public void Deconstruct(out HumanoidJoint Parent, out HumanoidJoint Child)` |  |

### `SourceRelativeBars`

Pass bars for the source-relative metrics of MATH section 11.7. A null bar is measured and reported but not enforced; the default enforces only the 6 degree segment-direction bar.

```csharp
public sealed class VrmSomaRetarget.Validation.SourceRelativeBars
```

| Member | Summary |
| --- | --- |
| `public SourceRelativeBars()` |  |
| `public double? HandPositionArmLengths { get; init; }` | Maximum hand-position error relative to the body, in arm lengths. Null = reported only. |
| `public double? LowestSoleGapMetres { get; init; }` | Maximum allowed magnitude of the lowest sole gap (penetration or float), metres. Null = reported only. |
| `public double? PlantedFootDriftMetres { get; init; }` | Maximum planted-foot horizontal drift over a planted interval, metres. Null = reported only. |
| `public double? PlantedFootHeightMetres { get; init; }` | Maximum planted-foot height error (contact-gap change), metres. Null = reported only. |
| `public double? SegmentDirectionDegrees { get; init; }` | Maximum angle between the source and target direction of every arm and leg segment, degrees. |
| `public static SourceRelativeBars Default { get; }` | The default bars: 6 degrees segment-direction error, everything else reported. |

### `SourceRelativeMetrics`

Source-relative validation metrics (MATH section 11.7): the target pose is compared with the source pose across rigs, not with its own round trip. Every metric is scale-free or rest-normalised so rigs of different proportions are comparable.

**Usage**

```csharp
using VrmSomaRetarget.Validation;

SourceRelativeReport report = SourceRelativeMetrics.Evaluate(
    SomaAdapter.GetSkeleton(clip.RestReference),
    vrmSkeleton,
    sourcePoses,
    transferResult.Poses,
    clip.ContactLabelsPerFrame,
    clip.Fps);
Console.WriteLine(report.Describe());
```

```csharp
public static class VrmSomaRetarget.Validation.SourceRelativeMetrics
```

| Member | Summary |
| --- | --- |
| `public const double DefaultSegmentDirectionBarDegrees = 6d` | The default segment-direction bar, degrees. |
| `public static IReadOnlyList<HumanoidJoint> ContactJoints { get; }` | The four SOMA contact joints measured by the planted-foot and sole metrics. |
| `public static IReadOnlyList<LimbSegment> LimbSegments { get; }` | The eight arm and leg segments measured by segment-direction error. |
| `public static IReadOnlyList<ValueTuple<HumanoidJoint, HumanoidJoint>> HandAnchors { get; }` | The hand anchor pairs: each hand relative to its shoulder. |
| `public static IReadOnlyDictionary<HumanoidJoint, Vector3> HandPositionRelativeToBody(Skeleton rig, Pose pose)` | The hand position relative to the body: for each hand, the world vector from its shoulder joint to the hand joint divided by the rig's rest shoulder-to-hand distance (its arm length). At rest the vector is the arm's unit direction; it is therefore comparable across rigs of different proportions (for example a hand-on-hip pose). |
| `public static IReadOnlyDictionary<LimbSegment, double> SegmentDirectionErrors(Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)` | The angle in degrees between the source and target world direction of every limb segment present on both rigs. The direction of a segment is `normalize(P(child) - P(parent))` from forward kinematics of each rig's own pose. |
| `public static SourceRelativeReport Evaluate(Skeleton sourceRig, Skeleton targetRig, IReadOnlyList<Pose> sourcePoses, IReadOnlyList<Pose> targetPoses, IReadOnlyList<IReadOnlyCollection<HumanoidJoint>?>? plantedJointsPerFrame = null, float fps = 30f, Vector3 groundVelocity = default)` | Evaluates a pose sequence: every source pose is paired with the target pose the retarget produced. Segment directions, the lowest sole gap and the hand position are measured per frame; planted-foot height error and drift are measured on the source's contact labels (`plantedJointsPerFrame`), falling back to the E31 classification of the source pose on frames without a label. |
| `public static double HandPositionErrorArmLengths(Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)` | The largest distance between the source and target body-relative hand vectors, in arm lengths: `max_h \|\| q_source(h) - q_target(h) \|\|` where `q` is `SourceRelativeMetrics.HandPositionRelativeToBody(VrmSomaRetarget.Canonical.Skeleton,VrmSomaRetarget.Canonical.Pose)`. |
| `public static double LowestSoleGap(Skeleton rig, Pose pose)` | The lowest sole gap of a pose: the minimum over the four contact joints of `y - rest_y`, i.e. the height of the lowest contact joint above its own rest contact height. Zero at the rest pose; negative is below the ground reference. NaN when the rig has none of the contact joints. |
| `public static double MaxSegmentDirectionErrorDegrees(Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)` | The largest segment-direction error over every segment present on both rigs, degrees. |

### `SourceRelativeReport`

The source-relative validation report: every metric compares the target pose with the source pose across rigs, so a uniformly wrong retarget (for example an A-pose rig whose arms are 45 degrees off) fails even though a within-rig round trip would pass.

```csharp
public sealed class VrmSomaRetarget.Validation.SourceRelativeReport
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyDictionary<LimbSegment, double> MaxSegmentDirectionErrorPerSegmentDegrees { get; }` | Largest segment-direction error of each measured limb segment over all frames, degrees. |
| `public LimbSegment? WorstSegment { get; }` | The segment with the largest error, or null when no segment could be measured. |
| `public double HandPositionErrorArmLengths { get; }` | Largest distance between the source and target body-relative hand positions, in arm lengths. |
| `public double LowestSoleGapMaxMetres { get; }` | Largest over frames of the target's lowest contact-joint gap, metres (positive = the whole sole floats). |
| `public double LowestSoleGapMinMetres { get; }` | Smallest over frames of the target's lowest contact-joint gap, metres (negative = below rest height). |
| `public double MaxSegmentDirectionErrorDegrees { get; }` | Largest segment-direction error over every limb segment and frame, degrees. |
| `public double PlantedFootDriftMetres { get; }` | Largest horizontal drift of a planted target joint from its interval's first frame, metres (in the ground frame when a ground velocity is given). |
| `public double PlantedFootHeightErrorMetres { get; }` | Largest \|target contact gap - source contact gap\| over the planted joint-frames, metres. |
| `public double SourceLowestSoleGapMaxMetres { get; }` | Largest over frames of the source's lowest contact-joint gap, metres. |
| `public double SourceLowestSoleGapMinMetres { get; }` | Smallest over frames of the source's lowest contact-joint gap, metres. |
| `public double SourcePlantedFootDriftMetres { get; }` | The same drift measured on the source joint, metres (reference for comparison). |
| `public int FrameCount { get; }` | Number of frames evaluated. |
| `public int LowestSoleFrame { get; }` | The frame of `SourceRelativeReport.LowestSoleGapMinMetres`, or -1. |
| `public int PlantedIntervalCount { get; }` | Number of planted intervals over all contact joints. |
| `public int PlantedJointFrameCount { get; }` | Number of (frame, joint) pairs classified as planted (from the labels, or E31 when absent). |
| `public int WorstHandFrame { get; }` | The frame of `SourceRelativeReport.HandPositionErrorArmLengths`, or -1. |
| `public int WorstSegmentFrame { get; }` | The frame of `SourceRelativeReport.WorstSegment`, or -1. |
| `public bool Passes(SourceRelativeBars? bars = null)` | Whether the report meets every non-null bar. Comparison is written so a non-finite metric fails instead of being skipped. |
| `public string Describe()` | A one-line summary that names the worst segment and the headline metrics. |

### `ValidationBars`

The v0.1 pass bars of DESIGN section 4.5 / MATH section 11.4, in metres, degrees and ratios.

```csharp
public sealed class VrmSomaRetarget.Validation.ValidationBars
```

| Member | Summary |
| --- | --- |
| `public ValidationBars()` |  |
| `public double BoneLengthRatio { get; init; }` | Bone length preservation bar, relative change. |
| `public double ContactMetres { get; init; }` | Contact height change bar, metres (measured and reported in v0.1, enforced in Phase 3). |
| `public double PositionMetres { get; init; }` | Joint position error bar within a rig, metres. |
| `public double RestIdentityDegrees { get; init; }` | Rest-pose identity bar, degrees. |
| `public double RotationDegrees { get; init; }` | Pose reconstruction error bar, degrees. |
| `public static ValidationBars Default { get; }` | The default v0.1 bars. |

### `ValidationMetrics`

The within-rig validation metrics of DESIGN section 4.5 / MATH section 11.4: pose reconstruction error, joint position error, bone length preservation, contact preservation and round-trip consistency. They are regression tests for invertibility and consistency, not retarget accuracy: see `SourceRelativeMetrics` and MATH section 11.7 for the metrics that compare the target against the source across rigs. Every metric is a number in metres or degrees, reported per joint and as a maximum; tests assert the bars of `ValidationBars`.

**Usage**

```csharp
using VrmSomaRetarget.Validation;

ValidationReport report = ValidationMetrics.Compare(vrmSkeleton, referencePose, roundTripPose);
if (!report.Passes())
{
    Console.WriteLine(report.Describe());
}
```

```csharp
public static class VrmSomaRetarget.Validation.ValidationMetrics
```

| Member | Summary |
| --- | --- |
| `public static IReadOnlyList<HumanoidJoint> ContactJoints { get; }` | The four SOMA contact joints: left foot, left toes, right foot, right toes. |
| `public static IReadOnlyDictionary<HumanoidJoint, double> ContactHeightChanges(Skeleton sourceRig, Pose sourcePose, Skeleton targetRig, Pose targetPose)` | Contact preservation: for each SOMA contact joint (foot, toe) present on both rigs, the change of the joint's height relative to its own rest height between the source and the target pose — target gap minus source gap, where `gap = y - rest_y` is the signed height above the rig's own contact reference (MATH section 11.1). Measured and reported in v0.1; the bar is enforced in Phase 3. |
| `public static ValidationReport Compare(Skeleton rig, Pose reference, Pose actual, IReadOnlyCollection<HumanoidJoint>? joints = null)` | Compares a reference pose and an actual pose on the same rig: world orientation error and joint position error per joint, and the bone length preservation of the actual pose. `joints` restricts the comparison (default: every joint of the rig). Cross-rig positions are not comparable (MATH section 7.5); compare within one rig. |
| `public static double MaxBoneLengthDeviation(Skeleton rig, Pose actual)` | The largest relative change of any parent-to-child bone length of `actual`, compared with the rig's rest bone lengths: `\| \|P(child) - P(parent)\| / L_rest - 1 \|`. |

### `ValidationReport`

The result of validating a pose or a round trip: per-joint rotation and position errors, bone length preservation, contact height changes and their maxima.

```csharp
public sealed class VrmSomaRetarget.Validation.ValidationReport
```

| Member | Summary |
| --- | --- |
| `public HumanoidJoint? WorstBoneLengthJoint { get; }` | The joint whose parent-to-child bone length changed most. |
| `public HumanoidJoint? WorstPositionJoint { get; }` | The joint with the largest position error. |
| `public HumanoidJoint? WorstRotationJoint { get; }` | The joint with the largest rotation error. |
| `public IReadOnlyDictionary<HumanoidJoint, double> ContactHeightChangeMetres { get; }` | Contact height change per SOMA contact joint, metres (target gap minus source gap). Empty unless attached. |
| `public IReadOnlyDictionary<HumanoidJoint, double> PositionErrorMetres { get; }` | Joint position error per compared joint, metres, within one rig. |
| `public IReadOnlyDictionary<HumanoidJoint, double> RotationErrorDegrees { get; }` | World orientation error per compared joint, degrees (sign-invariant). |
| `public double MaxBoneLengthDeviation { get; }` | Largest relative change of any parent-to-child bone length between rest and the validated pose. |
| `public double MaxContactHeightChangeMetres { get; }` | Largest contact height change over the contact joints, metres (0 when none were measured). |
| `public double MaxPositionErrorMetres { get; }` | Largest joint position error over the compared joints, metres. |
| `public double MaxRotationErrorDegrees { get; }` | Largest rotation error over the compared joints, degrees. |
| `public ValidationReport WithContact(IReadOnlyDictionary<HumanoidJoint, double> contactChanges)` | Attaches measured contact height changes to this report. |
| `public bool Passes(ValidationBars? bars = null)` | Whether the report meets the rotation, position and bone length bars. Contact is measured and reported but not enforced in v0.1 (DESIGN section 4.5). |
| `public string Describe()` | A one-line summary that names the worst joint of each metric. |

## `VrmSomaRetarget.Vrm`

### `VrmAdapter`

Reads a VRM file — VRM 0.x (`extensions.VRM`) or VRM 1.0 (`extensions.VRMC_vrm`) — into the canonical skeleton: the GLB container, the humanoid bone map, the node TRS chain and the rest pose.

**Usage**

```csharp
using VrmSomaRetarget.Vrm;

VrmModel model = VrmAdapter.ReadFile("avatar.vrm");
if (!model.IsValid)
{
    foreach (var d in model.Diagnostics)
        Console.Error.WriteLine(d);
    return;
}

Skeleton vrm = model.Skeleton!;
// model.Version is VrmVersion.Vrm0 or VrmVersion.Vrm1; VRM 0.x is migrated to +Z forward automatically.
```

```csharp
public static class VrmSomaRetarget.Vrm.VrmAdapter
```

| Member | Summary |
| --- | --- |
| `public const float RestPoseThresholdDegrees = 10f` | Rest-pose normalisation threshold in degrees: a limb segment (upper arm, forearm, thigh or shin) whose rest direction deviates from the T-pose direction by more than this angle is re-posed by the skeleton builder and reported with a `DiagnosticCodes.RestPoseNormalized` warning (docs/MATH.md section 5.4). |
| `public static VrmModel Read(byte[] glbBytes, BoneMappingOverride? mappingOverride, string? name = null)` | Reads a VRM 0.x or VRM 1.0 file from memory. |
| `public static VrmModel Read(byte[] glbBytes, string? name = null)` | Reads a VRM 0.x or VRM 1.0 file from memory and applies an optional manual `BoneMappingOverride` on top of the file's humanoid bone map. |
| `public static VrmModel ReadFile(string path)` | Reads a VRM 0.x or VRM 1.0 file from disk. |
| `public static VrmModel ReadFile(string path, BoneMappingOverride? mappingOverride)` | Reads a VRM 0.x or VRM 1.0 file from disk and applies an optional manual `BoneMappingOverride` on top of the file's humanoid bone map. |

### `VrmMetadata`

The model metadata the adapter exposes, in one shape for VRM 0.x and VRM 1.0. VRM 0.x reads `meta.title`, `meta.author`, `meta.licenseName` and `meta.otherLicenseUrl`; VRM 1.0 reads `meta.name`, `meta.authors` (joined with ", ") and `meta.licenseUrl` (it has no license-name field, so `VrmMetadata.LicenseName` is null there).

```csharp
public sealed class VrmSomaRetarget.Vrm.VrmMetadata : IEquatable<VrmMetadata>
```

| Member | Summary |
| --- | --- |
| `public VrmMetadata(string? Name, string? Author, string? LicenseName, string? LicenseUrl)` | The model metadata the adapter exposes, in one shape for VRM 0.x and VRM 1.0. VRM 0.x reads `meta.title`, `meta.author`, `meta.licenseName` and `meta.otherLicenseUrl`; VRM 1.0 reads `meta.name`, `meta.authors` (joined with ", ") and `meta.licenseUrl` (it has no license-name field, so `VrmMetadata.LicenseName` is null there). |
| `public static VrmMetadata Empty { get; }` | Metadata of a file with no meta block. |
| `public string? Author { get; init; }` |  |
| `public string? LicenseName { get; init; }` |  |
| `public string? LicenseUrl { get; init; }` |  |
| `public string? Name { get; init; }` |  |
| `public bool Equals(VrmMetadata? other)` |  |
| `public override bool Equals(object? obj)` |  |
| `public override int GetHashCode()` |  |
| `public override string ToString()` |  |
| `public static bool op_Equality(VrmMetadata? left, VrmMetadata? right)` |  |
| `public static bool op_Inequality(VrmMetadata? left, VrmMetadata? right)` |  |
| `public void Deconstruct(out string? Name, out string? Author, out string? LicenseName, out string? LicenseUrl)` |  |

### `VrmModel`

The result of reading a VRM file (0.x or 1.0): the canonical skeleton built from the humanoid bone map and the rest pose, plus the diagnostics raised while reading it.

```csharp
public sealed class VrmSomaRetarget.Vrm.VrmModel
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Named diagnostics raised while reading: missing optional bones, scale, handedness, forward axis. |
| `public Skeleton? Skeleton { get; }` | The canonical skeleton, or null when the file could not be read as a VRM. |
| `public SkeletonDefinition? Definition { get; }` | The canonical skeleton definition, or null when the file could not be read as a VRM. |
| `public VrmMetadata Metadata { get; }` | The canonical metadata read from the file's VRM meta block. |
| `public VrmVersion? Version { get; }` | The VRM specification the file follows, or null when the file is not a readable VRM. |
| `public bool HasErrors { get; }` | True when any diagnostic has error severity. |
| `public bool IsValid { get; }` | True when a skeleton was built and no diagnostic is an error. |
| `public float Height { get; }` | Mesh height in metres: the union of the POSITION accessor bounds of every mesh primitive. |
| `public string? MetaName { get; }` | The VRM meta name (VRM 0.x `title`, VRM 1.0 `name`) when the file carries one. |

### `VrmVersion`

Which VRM specification a file follows.

```csharp
public enum VrmSomaRetarget.Vrm.VrmVersion
```

| Value | Numeric | Notes |
| --- | ---: | --- |
| `Vrm0` | `0` | VRM 0.x (`extensions.VRM`): faces -Z, humanoid bones in an array. |
| `Vrm1` | `1` | VRM 1.0 (`extensions.VRMC_vrm`): faces +Z, humanoid bones in an object map. |

### `VrmaClip`

A VRM Animation clip read from a `.vrma` file: the T-pose skeleton built from the humanoid node hierarchy and the sampled poses.

```csharp
public sealed class VrmSomaRetarget.Vrm.VrmaClip
```

| Member | Summary |
| --- | --- |
| `public IReadOnlyDictionary<HumanoidJoint, int> HumanBoneNodes { get; }` | Humanoid bone semantic to the glTF node index the file binds it to. |
| `public IReadOnlyList<Diagnostic> Diagnostics { get; }` | Named diagnostics raised while reading the clip. |
| `public IReadOnlyList<Pose> Samples { get; }` | One `VrmaClip.Pose` per sample. A file without an animation yields a single rest pose. |
| `public Pose? Pose { get; }` | The first sample (the static pose of a single-sample clip), or null on a fatal read error. |
| `public Skeleton? Skeleton { get; }` | The canonical skeleton of the clip's rest hierarchy, or null on a fatal read error. |
| `public SkeletonDefinition? Definition { get; }` | The canonical skeleton definition of the clip's rest hierarchy, or null on a fatal read error. |
| `public bool IsValid { get; }` | True when a skeleton was built and no diagnostic is an error. |
| `public float[] SampleTimes { get; }` |  |
| `public int RotationChannelCount { get; }` | Number of rotation channels read for humanoid bones. |
| `public int TranslationChannelCount { get; }` | Number of hips translation channels read. |

### `VrmaReader`

Reads a VRM Animation 1.0 file (`.vrma`) into poses on a canonical skeleton. It is the inverse of `VrmaExporter`: the humanoid node TRS is the clip's rest pose (the VRM T-pose), `VRMC_vrm_animation.humanoid.humanBones` binds bones to node indices and `animations[0]` carries the rotation channels and the single hips translation channel.

**Usage**

```csharp
using VrmSomaRetarget.Vrm;

VrmaClip clip = VrmaReader.Read(vrmaBytes);
if (clip.IsValid)
{
    Console.WriteLine($"Read {clip.Samples.Count} frames, {clip.RotationChannelCount} rotation channels.");
}
```

```csharp
public static class VrmSomaRetarget.Vrm.VrmaReader
```

| Member | Summary |
| --- | --- |
| `public static VrmaClip Read(byte[] glbBytes, string? name = null)` | Reads a `.vrma` file from memory. |
| `public static VrmaClip ReadFile(string path)` | Reads a `.vrma` file from disk. |

## `VrmSomaRetarget.Vrma`

### `VrmaExporter`

Writes a canonical pose (or a clip of poses) on a VRM skeleton as a VRM Animation 1.0 (`.vrma`) file: a glTF 2.0 binary with no mesh, one node per humanoid bone in the VRM T-pose hierarchy, `animations[0]` with rotation channels for every humanoid bone and a single translation channel for `hips`, and the root-level `VRMC_vrm_animation` extension with `specVersion "1.0"` and the `humanBones` node map.

**Usage**

```csharp
using VrmSomaRetarget.Vrma;

byte[] vrmaBytes = VrmaExporter.Export(vrmSkeleton, transferResult);
VrmaExporter.WriteFile("output.vrma", vrmSkeleton, transferResult);
```

```csharp
public static class VrmSomaRetarget.Vrma.VrmaExporter
```

| Member | Summary |
| --- | --- |
| `public const float DefaultSampleRateHz = 30f` | Recommended sampling rate of a VRMA clip, Hz. |
| `public const string Generator = "vrm-soma-retarget"` | Value of `asset.generator`. |
| `public const string SpecVersion = "1.0"` | The `VRMC_vrm_animation` spec version written to the file. |
| `public static byte[] Export(Skeleton vrmSkeleton, IReadOnlyList<Pose> samples, float sampleRateHz = 30f)` | Exports a single static pose as a one-sample clip. |
| `public static byte[] Export(Skeleton vrmSkeleton, Pose pose)` | Exports a transferred clip at its own frame rate: each frame is a target pose already made sign-continuous by `TransferClip`; the exporter re-applies the same sign continuity to the normalized values it writes. |
| `public static byte[] Export(Skeleton vrmSkeleton, TransferClipResult clip)` | Exports a clip of poses sampled at `sampleRateHz`. |
| `public static void WriteFile(string path, Skeleton vrmSkeleton, Pose pose)` | Exports a single pose and writes it to `path`. |
| `public static void WriteFile(string path, Skeleton vrmSkeleton, TransferClipResult clip)` | Exports a transferred clip and writes it to `path`. |
