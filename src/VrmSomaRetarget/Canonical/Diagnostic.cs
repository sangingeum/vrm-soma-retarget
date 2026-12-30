namespace VrmSomaRetarget.Canonical;

/// <summary>Severity of a <see cref="Diagnostic"/>.</summary>
public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error,
}

/// <summary>
/// A named, non-fatal diagnostic produced while reading a rig or transferring a pose.
/// Adapters and the retarget core report missing optional joints, folded or interpolated
/// joints and invalid rig data as diagnostics instead of throwing.
/// </summary>
/// <param name="Code">Stable machine-readable code, see <see cref="DiagnosticCodes"/>.</param>
/// <param name="Severity">Severity of the finding.</param>
/// <param name="Message">Human-readable description.</param>
/// <param name="Joint">The joint the diagnostic refers to, when it refers to one.</param>
public readonly record struct Diagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    HumanoidJoint? Joint = null)
{
    public override string ToString()
        => Joint is { } joint ? $"{Severity} {Code} [{joint}]: {Message}" : $"{Severity} {Code}: {Message}";
}

/// <summary>Stable diagnostic codes used by the adapters, the mapping and the retarget core.</summary>
public static class DiagnosticCodes
{
    // GLB container and VRM adapter.
    public const string InvalidGlb = "GLB_INVALID_CONTAINER";
    public const string MissingVrmExtension = "VRM_MISSING_EXTENSION";
    public const string MissingRequiredBone = "VRM_MISSING_REQUIRED_BONE";
    public const string MissingOptionalBone = "VRM_MISSING_OPTIONAL_BONE";
    public const string UnknownBoneName = "VRM_UNKNOWN_BONE_NAME";
    public const string NonPositiveScale = "VRM_NON_POSITIVE_SCALE";
    public const string NonUniformScale = "VRM_NON_UNIFORM_SCALE";
    public const string Handedness = "VRM_HANDEDNESS";
    public const string ForwardAxis = "VRM_FORWARD_AXIS";
    public const string MatrixNode = "VRM_MATRIX_NODE";
    public const string MalformedGltf = "GLTF_MALFORMED";
    public const string BoneNotInNodeTree = "VRM_BONE_NOT_IN_NODE_TREE";
    public const string Vrm0LocalRotation = "VRM0_LOCAL_ROTATION";
    public const string Vrm0LocalScale = "VRM0_LOCAL_SCALE";
    public const string RestPoseNormalized = "VRM_REST_POSE_NORMALIZED";
    public const string MissingVrmaExtension = "VRMA_MISSING_EXTENSION";
    public const string VrmaEyeBone = "VRMA_EYE_BONE";
    public const string VrmaChannelIgnored = "VRMA_CHANNEL_IGNORED";
    public const string VrmaUnsupportedInterpolation = "VRMA_UNSUPPORTED_INTERPOLATION";

    // SOMA adapter.
    public const string Degenerate6D = "SOMA_DEGENERATE_6D";
    public const string FeatureFrameSize = "SOMA_FEATURE_FRAME_SIZE";
    public const string SomaNonFinitePose = "SOMA_NON_FINITE_POSE";
    public const string TposeConventionSuspected = "SOMA_TPOSE_CONVENTION_SUSPECTED";

    // NumPy archives and SOMA motion producers (MotionBricks tensor, Kimodo NPZ).
    public const string NpzInvalidArchive = "NPZ_INVALID_ARCHIVE";
    public const string NpzUnreadableArray = "NPZ_UNREADABLE_ARRAY";
    public const string SomaMotionNonFinite = "SOMA_MOTION_NON_FINITE";
    public const string SomaMotionTrimEmpty = "SOMA_MOTION_TRIM_EMPTY";
    public const string SomaContactClamped = "SOMA_CONTACT_CLAMPED";
    public const string KimodoMissingArray = "KIMODO_MISSING_ARRAY";
    public const string KimodoArrayShape = "KIMODO_ARRAY_SHAPE";
    public const string KimodoJointLayout = "KIMODO_JOINT_LAYOUT";
    public const string KimodoContactsUnsupported = "KIMODO_CONTACTS_UNSUPPORTED";
    public const string KimodoNonFinite = "KIMODO_NON_FINITE";
    public const string KimodoRotationNotOrthonormal = "KIMODO_ROTATION_NOT_ORTHONORMAL";

    // Retarget core.
    public const string DroppedJoint = "RETARGET_DROPPED_JOINT";
    public const string FoldedJoint = "RETARGET_FOLDED_JOINT";
    public const string InterpolatedJoint = "RETARGET_INTERPOLATED_JOINT";
    public const string TargetOnlyJointAtRest = "RETARGET_TARGET_ONLY_JOINT_AT_REST";
    public const string NonFinitePose = "RETARGET_NON_FINITE_POSE";
    public const string NonPositiveHipHeight = "RETARGET_NON_POSITIVE_HIP_HEIGHT";
    public const string HandContactOutOfReach = "RETARGET_HAND_CONTACT_OUT_OF_REACH";
    public const string TwoHandSpanUnreachable = "RETARGET_TWO_HAND_SPAN_UNREACHABLE";
    public const string JointLimitClamped = "RETARGET_JOINT_LIMIT_CLAMPED";
    public const string CollisionPenetrationResidual = "RETARGET_COLLISION_PENETRATION_RESIDUAL";

    // VRMA export.
    public const string VrmaExport = "VRMA_EXPORT";

    // Runtime playback diagnostics.
    public const string RuntimeMissingBone = "RUNTIME_MISSING_BONE";
    public const string RuntimeInvalidPose = "RUNTIME_INVALID_POSE";
    public const string RuntimeContactFailure = "RUNTIME_CONTACT_FAILURE";

    // Mixamo adapter.
    public const string MixamoMissingRequiredBone = "MIXAMO_MISSING_REQUIRED_BONE";
    public const string MixamoMissingOptionalBone = "MIXAMO_MISSING_OPTIONAL_BONE";
    public const string MixamoUnknownBone = "MIXAMO_UNKNOWN_BONE";
    public const string MixamoInvalidHierarchy = "MIXAMO_INVALID_HIERARCHY";
    public const string MixamoNonFinitePose = "MIXAMO_NON_FINITE_POSE";
    public const string MixamoRestPoseNormalized = "MIXAMO_REST_POSE_NORMALIZED";

    // BVH reader.
    public const string BvhMalformed = "BVH_MALFORMED";
    public const string BvhNonFiniteValue = "BVH_NON_FINITE_VALUE";
    public const string BvhFrameCountExceeded = "BVH_FRAME_COUNT_EXCEEDED";
    public const string BvhHierarchyDepthExceeded = "BVH_HIERARCHY_DEPTH_EXCEEDED";
    public const string BvhMissingRequiredBone = "BVH_MISSING_REQUIRED_BONE";
    public const string BvhMissingOptionalBone = "BVH_MISSING_OPTIONAL_BONE";
    public const string BvhUnmappedJoint = "BVH_UNMAPPED_JOINT";
    public const string BvhRestPoseNormalized = "BVH_REST_POSE_NORMALIZED";

    // Custom skeleton mapping and adapter.
    public const string CustomMalformedJson = "CUSTOM_MALFORMED_JSON";
    public const string CustomUnsupportedSchemaVersion = "CUSTOM_UNSUPPORTED_SCHEMA_VERSION";
    public const string CustomUnknownJointName = "CUSTOM_UNKNOWN_JOINT_NAME";
    public const string CustomDuplicateJointMapping = "CUSTOM_DUPLICATE_JOINT_MAPPING";
    public const string CustomMappedBoneNotFound = "CUSTOM_MAPPED_BONE_NOT_FOUND";
    public const string CustomMissingRequiredBone = "CUSTOM_MISSING_REQUIRED_BONE";
    public const string CustomMissingOptionalBone = "CUSTOM_MISSING_OPTIONAL_BONE";
    public const string CustomExplicitlyAbsentBone = "CUSTOM_EXPLICITLY_ABSENT_BONE";
    public const string CustomInvalidHierarchy = "CUSTOM_INVALID_HIERARCHY";
    public const string CustomNonFinitePose = "CUSTOM_NON_FINITE_POSE";
    public const string CustomRestPoseNormalized = "CUSTOM_REST_POSE_NORMALIZED";

    // Manual bone-mapping overrides.
    public const string MappingOverrideApplied = "MAPPING_OVERRIDE_APPLIED";
    public const string MappingOverrideBoneNotFound = "MAPPING_OVERRIDE_BONE_NOT_FOUND";
    public const string MappingOverrideConflict = "MAPPING_OVERRIDE_CONFLICT";
    public const string MappingOverrideUnknownJoint = "MAPPING_OVERRIDE_UNKNOWN_JOINT";
    public const string MappingOverrideMalformedJson = "MAPPING_OVERRIDE_MALFORMED_JSON";
    public const string MappingOverrideUnsupportedSchemaVersion = "MAPPING_OVERRIDE_UNSUPPORTED_SCHEMA_VERSION";

    // Automatic bone-mapping inference.
    public const string AutoMapAmbiguousJoint = "AUTO_MAP_AMBIGUOUS_JOINT";
    public const string AutoMapLowConfidence = "AUTO_MAP_LOW_CONFIDENCE";
    public const string AutoMapMissingRequiredJoint = "AUTO_MAP_MISSING_REQUIRED_JOINT";
    public const string AutoMapMirroredHandedness = "AUTO_MAP_MIRRORED_HANDEDNESS";
}
