# Public API Contract and Stability Policy

> **Status:** Frozen for the 1.0 release surface (Phase 0 release hardening, 2026-12-30 direction).
> The machine-verified signature snapshot lives at
> [`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`](../tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt)
> and is enforced on every CI run across both `net10.0` and `netstandard2.1`.

This document defines the frozen public API and data contracts of the `VrmSomaRetarget` library,
the Semantic Versioning (SemVer) stability promise, how the surface is tested against accidental
breaks, and the required procedure for making an intentional API change. For consumer usage
snippets and member-by-member XML documentation, see [`docs/API-REFERENCE.md`](API-REFERENCE.md);
for architecture and data flow, see [`docs/ARCHITECTURE.md`](ARCHITECTURE.md); for diagnostic code
remedies, see [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md).

## 1. Target Frameworks and Parity

`VrmSomaRetarget` targets two frameworks:

- **`netstandard2.1`** — for Unity (Mono / IL2CPP) and broad .NET compatibility (depends only on
  `System.Text.Json`).
- **`net10.0`** — uses the framework's built-in `System.Text.Json` with no third-party package
  dependencies.

**Parity rule:** Both target frameworks expose the **exact same** public surface: **149 public types
across 13 namespaces** with identical signatures, nullability annotations, default parameter values,
constants, and enum numeric values. Compiler polyfills required only on `netstandard2.1`
(`System.Runtime.CompilerServices.IsExternalInit`, `CallerArgumentExpressionAttribute`) stay
`internal` and are never exported.

`VrmSomaRetarget` declares **no** `[assembly: InternalsVisibleTo(...)]`. Both the test suite and
the repository's CLI/generator tools compile and run strictly against the public contract.

## 2. Stability Promise (SemVer)

Once 1.0.0 is tagged, `VrmSomaRetarget` follows Semantic Versioning (`MAJOR.MINOR.PATCH`):

| Bump | Allowed changes | Consumer impact |
| --- | --- | --- |
| **Patch (`x.y.Z`)** | Bug fixes, internal refactoring, performance improvements, numerical hardening, and documentation fixes that preserve the public surface and documented semantics. | Drop-in replacement; external consumers do not need code changes or recompilation. |
| **Minor (`x.Y.0`)** | Backwards-compatible additions: new public types, new non-ambiguous methods or overloads, new properties on sealed/record types with defaults, new diagnostic code constants in `DiagnosticCodes`, or new enum values where exhaustive switching is not guaranteed. | Existing compiled consumers continue to work unchanged; new capabilities are opt-in. |
| **Major (`X.0.0`)** | Any breaking change: removing or renaming a public type, member, parameter name, or namespace; changing a parameter type, return type, nullability contract, accessibility, `struct`/`class`/`sealed` kind, or enum numeric value; changing existing default values or modifying a compiled method's parameter list (prefer adding a new overload instead of adding optional parameters to an existing method, because adding an optional parameter breaks binary compatibility in .NET). | Requires consumer review and possible migration. |

### Frozen Data Contracts

In addition to C# type and member signatures, the following data contracts are part of the frozen
surface:

- **Enum numeric values:** `HumanoidJoint` (`0..60`), `DiagnosticSeverity` (`Info = 0`,
  `Warning = 1`, `Error = 2`), `SomaRestReference` (`ProducerTpose = 0`, `SomaXv020 = 1`),
  `SomaRotationConvention` (`Absolute = 0`, `TposeRelative = 1`), `ContactState` (`0..3`),
  `JointLimitKind` (`ConeTwist = 0`, `HingeTwist = 1`), `ContactBlendCurve` (`Linear = 0`,
  `SmoothStep = 1`, `Cosine = 2`), `EnvironmentObstacleKind` (`Plane = 0`, `Box = 1`,
  `Capsule = 2`), `MixamoCoordinateSpace` (`RightHandedYUpZForward = 0`,
  `RightHandedYUpNegZForward = 1`, `LeftHandedYUpZForward = 2`), `MixamoRootMotionMode`
  (`HipsAbsolute = 0`, `HipsDeltaFromRest = 1`, `InPlace = 2`), `BvhChannelType` (`0..5`),
  `BvhNamingConvention` (`Auto = 0`, `Standard = 1`, `Soma = 2`), `CustomCoordinateSpace`
  (`RightHandedYUpZForward = 0`, `RightHandedYUpNegZForward = 1`, `LeftHandedYUpZForward = 2`),
  `CustomRootMotionMode` (`HipsAbsolute = 0`, `HipsDeltaFromRest = 1`, `InPlace = 2`),
  `BoneMappingOverrideAction` (`Replace = 0`, `Add = 1`, `MarkAbsent = 2`),
  `AutoBoneMappingSource` (`NameExact = 0`, `NameHeuristic = 1`, `HierarchyAndRestPose = 2`,
  `Combined = 3`), and `VrmVersion` (`Vrm0 = 0`, `Vrm1 = 1`).
- **Diagnostic code strings:** Every constant in `DiagnosticCodes` (`VRM_*`, `VRM0_*`, `VRMA_*`,
  `GLB_*`, `GLTF_*`, `SOMA_*`, `RETARGET_*`, `KIMODO_*`, `NPZ_*`, `RUNTIME_*`, `MIXAMO_*`, `BVH_*`,
  `CUSTOM_*`, `MAPPING_OVERRIDE_*`, `AUTO_MAP_*`).
- **SOMA tensor and skeleton layouts:** `SomaPose.JointCount = 30`, `Soma77Pose.JointCount = 77`,
  `Soma77Clip.FootContactColumns = 6`, `SomaFeatureFrame` lengths (`267` / `87` / `180` / `5` / `4`),
  `SomaMotionBricksDecoder` frame layout (`FrameLength = 366` and all field offsets/lengths), and
  `KimodoSkeleton` joint ordering (`Somaskel77JointCount = 77`, `Soma30JointCount = 30`).
- **JSON schemas:** `CollisionProfileSchema.Version = "character-collision-profile/1"` (serialized
  by `CollisionProfileDocument`), `CustomSkeletonMapping.CurrentSchemaVersion = "custom-skeleton-mapping/1"`
  (serialized by `CustomSkeletonMapping`), and `BoneMappingOverride.CurrentSchemaVersion = "bone-mapping-override/1"`
  (serialized by `BoneMappingOverride`).

### Internal Implementation Boundary

Internal helpers are explicitly outside the public contract and may change in any patch release
without affecting external callers:

- `VrmSomaRetarget.Vrm.GlbFile`
- `VrmSomaRetarget.Vrm.GltfAccessors`
- `VrmSomaRetarget.Vrm.GltfNodeGraph`
- `VrmSomaRetarget.Vrm.RestPoseNormalizer`
- `VrmSomaRetarget.Vrm.VrmHumanoidSkeletonBuilder`
- `VrmSomaRetarget.Compat.Guard`
- `System.Runtime.CompilerServices.IsExternalInit` (`netstandard2.1` polyfill)
- `System.Runtime.CompilerServices.CallerArgumentExpressionAttribute` (`netstandard2.1` polyfill)

Result types (`VrmModel`, `VrmaClip`, `RetargetResult`, `TransferClipResult`, `ValidationReport`,
`SourceRelativeReport`, `KimodoNpzResult`, `NpyArray`, `SomaMotionBricksDecodeResult`) keep
`internal` constructors so the library can evolve internal construction without breaking callers.

## 3. Frozen Public Surface Inventory

During the Phase 0 API freeze audit, all 75 public types across the 10 namespaces were reviewed and
retained as public (0 types moved `public -> internal`), because the GLB/glTF parsing internals,
rest-pose normalizer, skeleton builder, guards, and `netstandard2.1` polyfills were already
`internal`, and every remaining public type is part of a documented consumer workflow, schema, or
validation/tool contract.

| Namespace | Types | Role |
| --- | ---: | --- |
| `VrmSomaRetarget.Bvh` | 8 | BioVision Hierarchy (`.bvh`) parser, round-trip formatter, intrinsic Euler composer, auto-detecting bone mapping, and canonical clip converter |
| `VrmSomaRetarget.Canonical` | 13 | Engine-independent humanoid joint vocabulary, skeleton, FK, pose, scalar & portable SIMD math, diagnostics |
| `VrmSomaRetarget.Clips` | 4 | Keyframe JSON source clip format reader |
| `VrmSomaRetarget.Collision` | 14 | Character collision profile schema (`character-collision-profile/1`), fitter, primitive SDF geometry, and world-space environment obstacles |
| `VrmSomaRetarget.Custom` | 15 | User-authored custom skeleton mapping (`custom-skeleton-mapping/1` JSON), mapping validation, automatic bone-mapping inference with per-joint confidences (`AutoBoneMapper`), canonical skeleton builder, and pose/clip retarget adapter |
| `VrmSomaRetarget.Mapping` | 4 | VRM 1.0 / 0.x ↔ SOMA-30 bone mapping table and versioned manual bone-mapping override layer (`bone-mapping-override/1`) |
| `VrmSomaRetarget.Mixamo` | 9 | Mixamo humanoid source adapter (52-bone map, unit/coordinate-space conversion, T-pose normalization, intermediate node folding, root-motion modes, clip JSON round-trip) |
| `VrmSomaRetarget.Producers` | 9 | MotionBricks tensor decoder, Kimodo NPZ reader, `somaskel77` layout, NumPy `.npz`/`.npy` reader |
| `VrmSomaRetarget.Retarget` | 42 | Pose retargeting core, clip transfer, multi-character batch retargeting, opt-in skeleton / rest-pose / pose caches, opt-in error-bounded animation compression (`AnimationCompressor`, `CompressedClip`), real-time pose buffer / sampling / blending / crossfading, character profile / config, runtime diagnostics collector, opt-in body orientation coordination, opt-in foot-contact IK / floor clamp / locomotion stabilization, opt-in hand-contact IK / two-hand constraints, opt-in contact-aware constraint blending, opt-in body–environment collision awareness, opt-in contact-safe motion smoothing, and opt-in anatomical joint limits |
| `VrmSomaRetarget.Soma` | 13 | SOMA-30 and SOMA-77 adapters, poses, clips, 6D rotations, feature frames, alignment |
| `VrmSomaRetarget.Validation` | 11 | Round-trip and source-relative metrics, pass bars, contact classification, layer accounting |
| `VrmSomaRetarget.Vrm` | 6 | VRM 1.0 / 0.x reader and `.vrma` reader |
| `VrmSomaRetarget.Vrma` | 1 | `.vrma` (VRM Animation 1.0) exporter |
| **Total** | **149** | **Identical on `net10.0` and `netstandard2.1`** |

The authoritative, complete member-by-member signature list (including every constructor, property,
method, constant, nullability annotation, default value, and enum numeric value) is pinned in
[`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`](../tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt).

### `VrmSomaRetarget.Bvh` (8 types)

- `enum BvhChannelType` — BVH channel types (`XPosition = 0` .. `ZRotation = 5`).
- `enum BvhNamingConvention` — joint naming convention (`Auto = 0`, `Standard = 1`, `Soma = 2`).
- `sealed class BvhJoint` — parsed hierarchy node (`Index`, `Name`, `ParentIndex`, `Offset`, `Channels`, `ChannelOffset`, `IsEndSite`).
- `sealed class BvhDocument` — parsed BVH hierarchy, motion frames, `Fps`, `FrameTimeSeconds`, `GetFrameValues`, and lossless `ToBvhText` round-trip formatter (internal constructor).
- `static class BvhMapping` — `DetectConvention`, `TryParseBoneName` (Standard Mixamo/VRM/CMU + SOMA/Kimodo), and `IsIgnoredEndJoint`.
- `sealed class BvhConvertOptions` — conversion options (`UnitScale`, `NamingConvention`, `CustomBoneMap`, `NormalizeRestPose`, `RestPoseThresholdDegrees`, `ReverseZForward`, `MirrorX`, `LockHorizontalRoot`, `Default`).
- `sealed class BvhCanonicalClip` — canonical `Skeleton`, sign-continuous `Poses`, mapped/unmapped joint tables, effective unit scale/convention, and diagnostics (internal constructor).
- `static class BvhReader` — `ReadFile`, `Parse`, `ComposeEulerDegrees`, `ToCanonical`, `ReadCanonicalFile`, and `RetargetTo` (see [`docs/BVH.md`](BVH.md)).

### `VrmSomaRetarget.Canonical` (13 types)

- `enum HumanoidJoint` — 61 canonical joint semantics (`0..60`: VRM 1.0 vocabulary plus SOMA-only joints).
- `readonly struct JointDefinition` — per-joint semantic, parent index, local rest position and rotation.
- `sealed class SkeletonDefinition` — immutable static skeleton description (name, joints, root index, height).
- `sealed class Skeleton` — forward kinematics (`ForwardKinematics`, `WorldRotations`, `JointPositions`, `WorldTransforms`, `WorldDeltas`, `LocalFromWorld`), rest pose, bone lengths, limb length ratios.
- `sealed class Pose` — per-frame local rotations, root translation, and optional cached joint positions.
- `readonly struct Mat3` — 3×3 rotation matrix with quaternion conversion and multiplication.
- `static class QuaternionMath` — quaternion normalization, slerp/half-slerp, angular distance, world delta, sign alignment.
- `static class SimdQuaternionMath` — portable zero-allocation SIMD batch quaternion and vector kernels (`IsHardwareAccelerated`, `SimdWidth`, `NormalizeBatch`, `MultiplyBatch`, `DeltaBatch`, `RelativeBatch`, `SlerpBatch` via cancellation-free Chebyshev minimax `Vector<float>`, `RotateBatch`, `AlignSignBatch`) with automatic scalar fallback.
- `static class QuaternionSignContinuity` — cross-frame sign-continuity pass (`Apply`) and counter (`CountSignFlips`).
- `enum DiagnosticSeverity` — `Info = 0`, `Warning = 1`, `Error = 2`.
- `readonly struct Diagnostic` — single structured diagnostic (`Code`, `Severity`, `Message`, `Joint`).
- `readonly struct ClipDiagnostic` — clip-aggregated diagnostic with `FirstFrame` and `OccurrenceCount`.
- `static class DiagnosticCodes` — all 81 named diagnostic code string constants.

### `VrmSomaRetarget.Clips` (4 types)

- `sealed class SourceClip` — loader (`Load`), keyframe sampler (`Sample`), and `ToSomaClip()` converter.
- `sealed class ClipKeyframe` — keyframe rotations and root offset record.
- `sealed class ClipPhase` — named frame range and planted contact joint names record.
- `sealed class ClipCapture` — named capture frame record.

### `VrmSomaRetarget.Collision` (14 types)

- `static class CollisionProfileSchema` — schema version (`character-collision-profile/1`), units, frame, and primitive kind constants.
- `sealed class CollisionProfileDocument` — JSON load/save/validate/query root document.
- `sealed class CollisionProfileCharacter`, `CollisionProfileMesh`, `CollisionProfilePrimitive`, `CollisionPrimitiveDerivation`, `CollisionProfileCoverage`, `CollisionRegionCoverage` — schema DTOs.
- `sealed class CollisionFitOptions` — fitting quantiles, margins, thickness, and hull point count.
- `static class CollisionProfileFitter` — `FitCapsule`, `FitBox`, `FitConvexHull`, `EvaluateCoverage`.
- `static class CollisionPrimitiveGeometry` — closed primitive SDF and distance helpers.
- `static class CollisionProfileCoordinates` — glTF right-handed to Unity left-handed bone-local conversions.
- `enum EnvironmentObstacleKind` — world-space environment obstacle shapes (`Plane = 0`, `Box = 1`, `Capsule = 2`).
- `sealed class EnvironmentObstacle` — host-supplied environment obstacle (`Plane`, `Floor`, `Box`, `Capsule` factories, `MarginMetres`, `IsFloor`, `Enabled`, `Validate`, `ToJson`/`FromJson`, zero-allocation `EvaluatePoint` / `EvaluateSphere` / `EvaluateCapsule`).

### `VrmSomaRetarget.Custom` (15 types)

- `enum CustomCoordinateSpace` — source skeleton coordinate conventions (`RightHandedYUpZForward = 0`, `RightHandedYUpNegZForward = 1`, `LeftHandedYUpZForward = 2`).
- `enum CustomRootMotionMode` — root translation interpretation (`HipsAbsolute = 0`, `HipsDeltaFromRest = 1`, `InPlace = 2`).
- `sealed class CustomSkeletonMapping` — versioned (`custom-skeleton-mapping/1`) user-authored source-bone → `HumanoidJoint` map with `ExplicitlyAbsentJoints`, `Validate`, `WithOverride`, `TryParseCanonicalJointName`, `FormatCanonicalJointName`, and AOT-safe `ToJson`/`FromJson`/`WriteFile`/`ReadFile`.
- `sealed class CustomSkeletonValidationResult` — validation report (`IsValid`, `Diagnostics`, `MappedBones`, `MissingRequiredJoints`, `ExplicitlyAbsentJoints`, `MissingSourceBones`, `DuplicateJointTargets`, `UnmappedSourceBones`; internal constructor).
- `sealed class CustomBoneDefinition`, `sealed class CustomSkeletonInput` — arbitrary source skeleton hierarchy with AOT-safe JSON `ToJson`/`FromJson`.
- `sealed class CustomSkeletonPose`, `sealed class CustomSkeletonClip` — custom-named pose frames and JSON clip container (`ToJson`/`FromJson`).
- `sealed class CustomSkeletonRig` — validated canonical `Skeleton` bound to its `CustomSkeletonMapping` and validation report (internal constructor).
- `static class CustomSkeletonAdapter` — `ValidateMapping`, `BuildRig`, `DecodePose`, `RetargetPose`, `DecodeClip`, `RetargetClip`, and `CreateSyntheticStylizedBiped` (see [`docs/CUSTOM-SKELETON-MAPPING.md`](CUSTOM-SKELETON-MAPPING.md)).
- `enum AutoBoneMappingSource` — automatic inference evidence source (`NameExact = 0`, `NameHeuristic = 1`, `HierarchyAndRestPose = 2`, `Combined = 3`).
- `sealed class AutoBoneMappingOptions` — options controlling unit/handedness detection, `MinimumConfidence`, `AmbiguityMargin`, and `UseHierarchyAndRestPoseCues`.
- `sealed class InferredBoneMatch` — per-joint inferred bone name, confidence in `[0, 1]`, source, and human-readable reason (internal constructor).
- `sealed class AutoBoneMappingResult` — inspectable, serialisable inference result (`Mapping`, `Matches`, `AmbiguousJoints`, `MissingRequiredJoints`, `UnmappedBones`, `DetectedUnitScale`, `DetectedCoordinateSpace`, `Diagnostics`, `IsComplete`, `ToJson`, `ToOverride`, `WithManualOverride`; internal constructor).
- `static class AutoBoneMapper` — `Infer`, `InferFromBvh`, and `InferFromMixamo`.

### `VrmSomaRetarget.Mapping` (4 types)

- `static class HumanoidMapping` — VRM 1.0 (`TryParseVrmBoneName`, `VrmBoneName`) and VRM 0.x (`TryParseVrm0BoneName`) bone maps, SOMA-30 joint list, and bidirectional counterpart lookup.
- `enum BoneMappingOverrideAction` — manual override action kind (`Replace = 0`, `Add = 1`, `MarkAbsent = 2`).
- `sealed class BoneMappingOverrideApplication` — record of one applied manual override (`Joint`, `Action`, `BoneName`, `PreviousBoneName`; internal constructor).
- `sealed class BoneMappingOverride` — versioned (`bone-mapping-override/1`) manual bone-mapping override layer (`Overrides`, `AbsentJoints`, `CaseSensitive`, `Apply`, `TryParseJointName`, `FormatJointName`, and AOT-safe `ToJson`/`FromJson`/`WriteFile`/`ReadFile`) wired into `VrmAdapter`, `MixamoAdapter`, `BvhReader`, and `CustomSkeletonAdapter`.

### `VrmSomaRetarget.Mixamo` (9 types)

- `enum MixamoCoordinateSpace` — incoming Mixamo coordinate conventions (`RightHandedYUpZForward = 0`, `RightHandedYUpNegZForward = 1`, `LeftHandedYUpZForward = 2`).
- `enum MixamoRootMotionMode` — root translation interpretation (`HipsAbsolute = 0`, `HipsDeltaFromRest = 1`, `InPlace = 2`).
- `static class MixamoMapping` — 52-joint Mixamo ↔ `HumanoidJoint` table (`NormalizeBoneName`, `TryParseBoneName`, `IsEndMarkerBone`, `TryGetMixamoBoneName`, `RequiredJoints`, `OptionalBodyJoints`).
- `sealed class MixamoBoneDefinition`, `sealed class MixamoSkeletonInput` — Mixamo bone hierarchy, unit scale, coordinate space, and T-pose rest-normalization input with JSON round-trip (`ToJson`, `FromJson`).
- `sealed class MixamoPose`, `sealed class MixamoClip` — Mixamo frame rotations, root translation / root-motion mode, and JSON clip container (`ToJson`, `FromJson`).
- `sealed class MixamoRig` — validated Mixamo rig carrying the canonical `Skeleton`, mapped bone table, ignored end markers, and diagnostics (internal constructor).
- `static class MixamoAdapter` — `BuildRig`, `DecodePose`, `RetargetPose`, `DecodeClip`, `RetargetClip`, and `CreateDefaultSyntheticSkeleton` (see [`docs/MIXAMO.md`](MIXAMO.md)).

### `VrmSomaRetarget.Producers` (9 types)

- `static class SomaMotionBricksDecoder`, `sealed class SomaMotionBricksTensor`, `sealed class SomaMotionBricksDecodeOptions`, `sealed class SomaMotionBricksDecodeResult` — MotionBricks `pred_global_motions` (366-float row) decoder with boundary trim, contact clamping, and endpoint correction.
- `static class KimodoNpzReader`, `sealed class KimodoNpzResult`, `static class KimodoSkeleton` — Kimodo `somaskel77` and 30-joint NPZ reader producing both `SomaClip` (`Clip`) and native 77-joint `Soma77Clip` (`Clip77`).
- `sealed class NpzArchive`, `sealed class NpyArray` — zero-dependency NumPy `.npz`/`.npy` archive reader.

### `VrmSomaRetarget.Retarget` (42 types)

- `static class RetargetCore` — single-pose rest-normalized rotation transfer and proportion-scaled root motion (`Transfer`).
- `sealed class RetargetResult` — retargeted pose, target skeleton, root scale, and diagnostics.
- `static class TransferClip` — clip-level transfer (`Transfer` for `SomaClip` and `Soma77Clip`, `TransferExpanded` for SOMA-30 → SOMA-77 finger expansion) with sign continuity, deduplicated clip diagnostics, optional body-orientation coordination, foot-contact IK, hand-contact IK / two-hand constraints, contact-aware constraint blending, body–environment collision awareness, contact-safe motion smoothing, and anatomical joint limits.
- `sealed class TransferClipResult` — transferred frame poses, clip diagnostics, root scale, body-orientation / foot-IK / hand-IK / contact-blend / collision-awareness / motion-smoothing / joint-limits / SOMA-77 flags.
- `sealed class BatchRetargetOptions` — multi-character batch execution options (`Default`, `EnableParallelism`, `MaxDegreeOfParallelism`, optional `SharedConfig`).
- `sealed class BatchCharacterResult` — per-character batch entry (`CharacterIndex`, `CharacterId`, `Transfer`, `Profile`, `RestCacheReused`, `CreatePlayer`; internal constructor).
- `sealed class BatchRetargetResult` — ordered multi-character batch result (`ClipName`, `FrameCount`, `CharacterCount`, `Results`, `SourceFramesDecoded`, `Soma77ExpansionsPerformed`, `RestCacheHits`, `UsedParallelism`, `ElapsedMilliseconds`, `CreatePlayers`; internal constructor).
- `static class BatchRetargeter` — multi-character batch retargeting (`Transfer` for `SomaClip` / `Soma77Clip` over `Skeleton` or `CharacterRetargetProfile` collections, plus `RegisterClipOnProfiles`) sharing source decode and SOMA-77 expansion across characters, reusing per-character rest caches, and producing deterministic output identical to single-character transfer in both sequential and `Parallel.For` modes.
- `readonly struct CacheStatistics` — point-in-time cache telemetry (`Count`, `Hits`, `Misses`, `Evictions`, `EstimatedBytes`, `TotalLookups`, `HitRate`).
- `sealed class SkeletonCache` — thread-safe, bounded-LRU cache (`MaxEntries`) for `VrmAdapter.ReadFile` (path + SHA-256 content hash + `BoneMappingOverride` auto-invalidation), `VrmAdapter.Read`, and explicit-key `Skeleton` factories (`GetOrLoadVrmFile`, `GetOrLoadVrmBytes`, `GetOrAdd`, `TryGet`, `Invalidate`, `InvalidateVrmFile`, `Clear`, `GetStatistics`).
- `sealed class CachedRestPoseData` — immutable precomputed rest-pose bundle (`Skeleton`, `RestPose` with `JointPositions`, `BoneLengths`, `HipHeight`, `Height`, `RootPosition`, `RestWorldRotations`, `RestPositions`; internal constructor).
- `sealed class RestPoseCache` — thread-safe, leak-free (`ConditionalWeakTable<Skeleton, CachedRestPoseData>`) engine-agnostic rest-pose cache with optional bounded-LRU named entries (`GetOrCompute`, `GetOrAdd`, `Invalidate`, `Clear`, `GetStatistics`).
- `sealed class PoseCache` — thread-safe, bounded-LRU (`MaxEntries`, `MaxEstimatedBytes`) memoization cache for exact-bit `GetOrTransfer` and quantized `GetOrSample` / `SampleInto` (`InvalidateClip`, `Clear`, `GetStatistics`).
- `sealed class CompressionOptions` — opt-in animation compression configuration (`Default`, `HighPrecision`, `Compact`, `QuaternionBits`, `RootPositionBits`, `MaxAngularErrorDegrees`, `MaxRootPositionErrorMetres`, `EnableKeyframeReduction`, `CollapseConstantTracks`, optional `PerJointMaxAngularErrorDegrees`).
- `sealed class CompressionStatistics` — measured compression size, ratio, `bits/joint/frame` before/after, keyframe counts, effective bit widths, and exact worst/mean angular & root reconstruction errors.
- `sealed class CompressedClip` — compact bit-packed animation clip supporting `Decompress`, `DecompressFrame`, zero-allocation direct `Sample`, `CreatePlayer`, `GetJointKeyframeCount`, and deterministic little-endian binary `ToBytes` / `FromBytes` (`VSMC` v1).
- `static class AnimationCompressor` — deterministic smallest-three quaternion + bounding-box root compressor/decompressor (`Compress` from `TransferClipResult` / `IReadOnlyList<Pose>` / `RuntimeClipPlayer`, `Decompress`, `QuantizeQuaternion`, `TheoreticalMaxQuaternionErrorDegrees`).
- `sealed class RuntimePoseBuffer` — flat, reusable, zero-allocation per-joint pose store (local rotations, root translation, cached FK world rotations/positions/deltas) with `Blend`, `CopyFrom`, invalid-pose guarding (`IsValidPose`, `TryValidate`, `TryWriteFrom`, `TryWriteInterpolated`), and contact checks (`CheckPlantedContacts`, `CheckSoleFloorPenetration`).
- `sealed class RuntimeClipPlayer` — direct in-memory `SomaClip` / `Soma77Clip` / `TransferClipResult` / `VrmaClip` / `CompressedClip` / `Pose` sequence sampler (`FromCompressedClip`, `FromPoses`, `CompressedClip`, `Sample` with loop/clamp/playback speed and diagnostic-aware overload, `SampleNormalized`, `FromProfile`, `ReportTransferDiagnostics`, zero per-frame allocations on healthy frames).
- `sealed class RuntimeClipCrossfader` — allocation-free timed crossfade transitions between two `RuntimeClipPlayer` instances (`Play`, `CrossfadeTo`, `PlayClip`, `CrossfadeToClip`, `Sample`, `Advance`, optional `Diagnostics` and `ContactTolerances`).
- `sealed class RuntimeDiagnosticsCollector` — severity-filtered runtime diagnostics collector (`MinimumSeverity`, `Sink`, `Report`, `ReportOnce`, `ReportRange`, `ReportClipDiagnostics`, `ReportMissingBone`, `IsRequiredHumanoidBone`) reusing `Diagnostic` / `DiagnosticCodes` with zero allocations on healthy frames.
- `sealed class CharacterRetargetConfig` — reusable per-character retarget settings (`BodyOrientation`, `ContactIk`, `HandContactIk`, `ContactBlend`, `CollisionAwareness`, `MotionSmoothing`, `JointLimits`, `UseSoma77Expansion`, `ApplyRootMotion`, `RestReferenceOverride`).
- `sealed class CharacterRetargetProfile` — per-character skeleton binding, cached rest pose (`CachedRestPose`, proportion metrics), config, `ValidateSkeleton`, optional `Diagnostics`, and named clip registry seam.
- `sealed class BodyOrientationOptions` — opt-in upper-body and pelvis twist coordination options (`Enable`, `DistributeSpineTwist`, `SpineWeight`, `ChestWeight`, `UpperChestWeight`, `PelvisFollowUpperBodyWeight`, `MaxTorsoTwistDegrees`, `DesiredPelvisYawDegrees`, `FacingBlendWeight`, `PreserveUpperBodyFacing`, `PreserveLegWorldOrientation`, `MaxHeadYawFromChestDegrees`, `Default`).
- `static class BodyOrientationCoordinator` — deterministic canonical upper-body and pelvis orientation coordinator (`ExtractYawDegrees`, `ApplyPose`, zero-allocation `ApplyBuffer`, and `ApplyClip`).
- `sealed class ContactIkOptions` — opt-in foot-contact IK, in-place ground-frame mode, sole-plane floor clamp, and locomotion stabilization (`Stabilized` preset, `MaxRootReachDropMetres`, `FollowSourceBlendHeight`, `SmoothBlendRamp`, `MinContactFrames`, `MaxGapMergeFrames`, `AllowFootRoll`).
- `static class FootContactSolver` — contact resolution (`ResolvePlantedContacts`, `ResolveGroundVelocity`) and analytic two-bone leg IK / floor-clamp solver (`Solve`).
- `sealed class HandContactTarget` — hand contact specification (`LeftHand`/`RightHand`, target position, optional world rotation or `SurfaceNormal`, optional `ElbowPoleHint`, weight, optional `[StartFrame, EndFrame]` span).
- `sealed class TwoHandConstraint` — two-hand grasp span constraint (`LeftTarget`, `RightTarget`, `SpanMetres`, `SpanToleranceMetres`, `LeftDistributionBias`, `Weight`, optional `[StartFrame, EndFrame]` span).
- `sealed class HandContactOptions` — opt-in hand-contact IK options (`Enable`, static/span `Targets`, `TargetsPerFrame`, `TwoHandConstraints`, `TwoHandConstraintsPerFrame`, `BlendFrames`, `MinElbowBendDegrees`, `ReachToleranceMetres`, `ShoulderAllowanceDegrees`).
- `static class HandContactSolver` — deterministic analytic two-bone arm IK solver (`ResolveTwoHandTargets`, `SolvePose`, `SolveTwoHandPose`, allocation-free `SolveBuffer` / `SolveTwoHandBuffer`, and `SolveClip`) with reach clamping and `RETARGET_HAND_CONTACT_OUT_OF_REACH` / `RETARGET_TWO_HAND_SPAN_UNREACHABLE` diagnostics.
- `enum ContactBlendCurve` — onset/release ramp shaping curves (`Linear = 0`, `SmoothStep = 1`, `Cosine = 2`).
- `sealed class ContactBlendOptions` — opt-in contact-aware constraint blending options (`Enable`, `Weight`, `FootWeight`, `HandWeight`, `RootWeight`, `EaseInFrames`, `EaseOutFrames`, `Curve`, `JointWeights`, `FrameWeights`, `Default`).
- `static class ContactBlender` — deterministic contact-aware constraint blender (`EvaluateCurve`, `ComputeRampWeights`, `StepWeight`, uniform & per-joint `BlendPose`, zero-allocation uniform & per-joint `BlendBuffer`, and per-chain `BlendClip`).
- `sealed class CollisionAwarenessOptions` — opt-in body–environment collision-awareness options (`Enable`, `Obstacles`, optional fitted `Profile`, `PenetrationToleranceMetres`, `DiagnosticToleranceMetres`, `MaxRootCorrectionMetres`, `MaxLimbCorrectionMetres`, `MaxIterations`, `ResolveRoot`, `ResolveArms`, `ResolveLegs`, `RespectFloorContacts`, `HasActiveObstacles`, `Default`).
- `static class CollisionAwarenessSolver` — deterministic body–environment penetration measurement and bounded priority-ordered resolution (`MeasureMaxPenetration`, `ResolvePose`, zero-allocation `ResolveBuffer`, and `ResolveClip`) emitting `RETARGET_COLLISION_PENETRATION_RESIDUAL` on unresolved residuals.
- `sealed class MotionSmoothingOptions` — opt-in temporal low-pass smoothing options (`Enable`, `RotationCutoffHz`, `SmoothRootTranslation`, `RootCutoffHz`, `ZeroPhase`, `ProtectContacts`, `Default`).
- `static class MotionSmoother` — deterministic contact-safe quaternion and root-translation low-pass filter (`ComputeAlpha`, zero-phase or causal `SmoothClip`, and zero-allocation causal `StepBuffer`).
- `enum JointLimitKind` — `ConeTwist = 0`, `HingeTwist = 1`.
- `sealed class JointLimit` — per-joint canonical T-pose swing-twist limit specification (`Cone(...)` and `Hinge(...)` factories).
- `sealed class JointLimitOptions` — opt-in joint-limit pass options (`Enable`, `UseDefaultTable`, per-joint `Overrides`, `DiagnosticToleranceDegrees`).
- `static class JointLimitSolver` — deterministic canonical rest-relative swing-twist joint-limit solver (`DefaultLimits`, `ClampPose`, zero-allocation `ClampBuffer`, and `ClampClip`) emitting `RETARGET_JOINT_LIMIT_CLAMPED`.

### `VrmSomaRetarget.Soma` (13 types)

- `static class SomaAdapter` — 30-joint SOMA skeleton (`Skeleton`, `GetSkeleton`), `Encode` / `Decode`, 6D conversion (`ToRotation6D`, `FromRotation6D`), feature frame encoding (`EncodeFrame`, `DecodeLocalPoses`), and heading calculation (`HeadingFromLegs`).
- `sealed class SomaPose` — 30-joint SOMA pose (positions + global rotations).
- `sealed class SomaClip`, `sealed class SomaClipPhase`, `sealed class SomaClipCapture` — 30-joint SOMA clip container with frame rate, contacts, phases, captures, rotation convention, and rest reference.
- `enum SomaRestReference` — `ProducerTpose = 0`, `SomaXv020 = 1`.
- `enum SomaRotationConvention` — `Absolute = 0`, `TposeRelative = 1`.
- `static class Rotation6D` — 6D rotation matrix/quaternion conversion with degeneracy reporting.
- `sealed class SomaFeatureFrame` — MotionBricks 267-value local pose feature frame plus global/local root features.
- `sealed class SomaAlignment` — canonical heading and ground-origin alignment (`FromPose`, `Apply`, `Undo`).
- `static class Soma77Adapter`, `sealed class Soma77Pose`, `sealed class Soma77Clip` — SOMA-77 skeleton, Kimodo relaxed-hands template expansion (`Expand`, `ExpandClip`), collapse (`CollapseToSoma30`), decode, and forward kinematics.

### `VrmSomaRetarget.Validation` (11 types)

- `static class ValidationMetrics`, `sealed class ValidationBars`, `sealed class ValidationReport` — within-rig round-trip regression metrics (rotation, position, bone length, contact height change).
- `static class SourceRelativeMetrics`, `sealed class SourceRelativeBars`, `sealed class SourceRelativeReport`, `readonly struct LimbSegment` — cross-rig source-relative metrics (segment direction error, planted-foot height and drift, lowest sole gap, body-relative hand position).
- `static class Contact`, `enum ContactState`, `sealed class ContactTolerances` — E31 contact classification and E32 root-height shift calculations.
- `static class BodyMeshLayerAccounting` — exact two-layer body-mesh penetration accounting identity.

### `VrmSomaRetarget.Vrm` (6 types)

- `static class VrmAdapter` — VRM 1.0 and VRM 0.x GLB reader (`ReadFile`, `Read`) with automatic rest-pose normalization (`RestPoseThresholdDegrees = 10f`).
- `sealed class VrmModel` — loaded VRM skeleton, version, height, metadata, and diagnostics.
- `sealed class VrmMetadata` — title/name, author, license name, license URL.
- `enum VrmVersion` — `Vrm0 = 0`, `Vrm1 = 1`.
- `static class VrmaReader`, `sealed class VrmaClip` — `.vrma` reader supporting `LINEAR`, `STEP`, and `CUBICSPLINE` interpolation across arbitrary node hierarchies.

### `VrmSomaRetarget.Vrma` (1 type)

- `static class VrmaExporter` — VRM Animation 1.0 `.vrma` exporter (`Export`, `WriteFile`) for single poses, pose lists, and `TransferClipResult` clips.

## 4. Contract Tests

Two test suites in `tests/VrmSomaRetarget.Tests` enforce this contract in CI:

1. **[`PublicApiContractTests.cs`](../tests/VrmSomaRetarget.Tests/PublicApiContractTests.cs)** —
   - Reflects the compiled `net10.0` assembly and compares every public type and member against
     `PublicApi.snapshot.txt`.
   - Loads the compiled `netstandard2.1` assembly into a collectible `AssemblyLoadContext`,
     verifies its `TargetFrameworkAttribute` is `.NETStandard,Version=v2.1`, and compares it
     against the exact same `PublicApi.snapshot.txt`.
   - Verifies internal implementation types stay non-public and that no `InternalsVisibleTo`
     attribute is present.
   - Verifies that the snapshot diff engine catches added members, removed members, and changed
     enum values or parameter defaults.
2. **[`ReadmeQuickStartContractTests.cs`](../tests/VrmSomaRetarget.Tests/ReadmeQuickStartContractTests.cs)** —
   - Compiles and executes the consumer workflows documented in [`README.md`](../README.md#quick-start)
     (single SOMA pose → VRM → `.vrma` → `VrmaReader` + `ValidationMetrics`, and MotionBricks /
     Kimodo producers → `TransferClip` / `ContactIkOptions` / `TransferExpanded` → `.vrma` +
     `SourceRelativeMetrics`) strictly against the public API.

## 5. How to Change the Public API

Every intentional change to the public surface must follow this procedure:

1. **Classify the change under SemVer** (§2). Prefer backwards-compatible additive overloads over
   modifying existing signatures or adding optional parameters to compiled methods.
2. **Implement the change** in `src/VrmSomaRetarget/` and confirm both `netstandard2.1` and
   `net10.0` build with zero warnings (`TreatWarningsAsErrors` is enabled).
3. **Update the frozen snapshot deliberately** using the opt-in refresh environment variable:
   ```bash
   VRM_SOMA_UPDATE_API_SNAPSHOT=1 dotnet test -c Release --filter PublicApi_Net10_MatchesFrozenSnapshot
   ```
   That command rewrites `tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt` and fails on purpose
   so it cannot silently pass in CI. Inspect `git diff tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`
   line by line to verify that only the intended declarations changed.
4. **Verify both targets pass without the environment variable**:
   ```bash
   dotnet build -c Release
   dotnet test -c Release --no-build
   ```
5. **Update documentation in the same commit**:
   - Update `docs/API.md` (type counts, namespace summaries, and data-contract notes).
   - Update `README.md`, `docs/DESIGN.md`, or `docs/MATH.md` if behavior or examples changed.
   - Record the API change in [`CHANGELOG.md`](../CHANGELOG.md) noting whether it is additive
     (minor) or breaking (major), following [`docs/RELEASING.md`](RELEASING.md).

## 6. Next Steps (Release Hardening Roadmap)

This API freeze, the SemVer release procedure ([`docs/RELEASING.md`](RELEASING.md), `T-001346`),
dual-TFM NuGet packaging with the external-project smoke test (`tools/nuget-smoke.sh`, `T-001347`),
the extended five-job CI pipeline (`.github/workflows/ci.yml`, `T-001349`), the consumer-facing
release documentation ([`docs/ARCHITECTURE.md`](ARCHITECTURE.md),
[`docs/API-REFERENCE.md`](API-REFERENCE.md), [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md),
`T-001350`), the asset licence audit ([`docs/LICENSES.md`](LICENSES.md), `T-001351`), the Unity compatibility
matrix ([`docs/UNITY-COMPATIBILITY.md`](UNITY-COMPATIBILITY.md), `T-001352`), and the seven-fixture
golden regression dataset (`tests/VrmSomaRetarget.Tests/GoldenDataset/`, `T-001353`) are all
landed, completing the Phase 0 release-hardening baseline.
