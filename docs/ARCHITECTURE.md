# Architecture

`VrmSomaRetarget` is an engine-independent C# library (`netstandard2.1` + `net10.0`, `System.Numerics`,
zero Unity dependency) that converts humanoid skeletons, poses, and animation clips bidirectionally
between **VRM** (1.0 and 0.x) avatars and **NVIDIA SOMA** (30-joint and 77-joint) motion
representations, and exports VRM Animation 1.0 (`.vrma`) files.

This document describes the runtime architecture, module dependency graph, end-to-end data flow,
coordinate and rest-pose invariants, and extension points. For the mathematical derivations and
measured evidence, see [`docs/MATH.md`](MATH.md) and [`docs/MATH-EVIDENCE.md`](MATH-EVIDENCE.md);
for the frozen 1.0 surface and SemVer contract, see [`docs/API.md`](API.md) and
[`docs/API-REFERENCE.md`](API-REFERENCE.md).

## 1. System Layers & Module Architecture

At the repository level, the project is organized into five clean layers with strict one-way
engine isolation:

```mermaid
flowchart TB
    subgraph Tools["Tools & Validation (tools/, tests/, fixtures/)"]
        T1["retarget-cli · visual-clip-generator · demo-clip-checks · benchmarks"]
        T2["unity-visual-check · gltf-validate · three-vrm-check · 688 xUnit + 25 pytest"]
    end

    subgraph Unity["Unity Runtime UPM Package (unity/com.sangingeum.vrm-soma-retarget)"]
        U1["VrmSomaRetarget.Unity.Runtime (HumanoidBoneBinding, UnityHumanoidAdapter, UnityCharacterProfile, SomaClipPlayerBehaviour, UnityJobPoseSampler)"]
        U2["VrmSomaRetarget.Unity.UniVrm (optional versionDefines bridge) · VrmSomaRetarget.Unity.Editor"]
    end

    subgraph Producers["Producers & Source Adapters (src/VrmSomaRetarget)"]
        P1["Producers (MotionBricks, Kimodo NPZ) · Clips (SourceClip JSON)"]
        P2["Vrm (1.0/0.x, VrmaReader) · Soma (30/77) · Mixamo · Bvh · Custom (AutoBoneMapper, Mapping)"]
    end

    subgraph Core["Retarget Core, Quality Passes & Export (src/VrmSomaRetarget)"]
        R1["RetargetCore · TransferClip · BatchRetargeter · SkeletonCache / RestPoseCache / PoseCache · AnimationCompressor"]
        R2["RuntimePoseBuffer · RuntimeClipPlayer · RuntimeClipCrossfader · CharacterRetargetProfile · RuntimeDiagnosticsCollector"]
        R3["Opt-in Quality Passes: FootContact · HandContact · TwoHand · ContactBlender · BodyOrientation · CollisionAwareness · MotionSmoother · JointLimits"]
        R4["VrmaExporter (.vrma GLB) · Validation (ValidationMetrics, SourceRelativeMetrics, Contact) · Collision"]
    end

    subgraph Canonical["Canonical Humanoid Layer (src/VrmSomaRetarget/Canonical & Mapping)"]
        C1["HumanoidJoint (61) · SkeletonDefinition · Skeleton · Pose · Mat3 · QuaternionMath · SimdQuaternionMath · DiagnosticCodes (81) · BoneMappingOverride"]
    end

    Tools --> Unity
    Tools --> Producers
    Tools --> Core
    Unity --> Core
    Unity --> Producers
    Producers --> Core
    Producers --> Canonical
    Core --> Canonical
```

| System Layer | Location | Responsibility | Engine Dependency |
| --- | --- | --- | --- |
| **Canonical** | `src/VrmSomaRetarget/Canonical/`, `Mapping/` | Engine-independent 61-joint humanoid model, FK, SIMD quaternion math, diagnostics (`81` codes), and bone-mapping overrides. | None (`System.Numerics`) |
| **Producers & Source Adapters** | `src/VrmSomaRetarget/{Producers,Clips,Vrm,Soma,Mixamo,Bvh,Custom}/` | Ingests VRM 1.0/0.x, SOMA-30/77, MotionBricks tensors, Kimodo NPZ, keyframe JSON, Mixamo, BVH, and custom/auto-mapped skeletons into canonical skeletons and clips. | None (`System.Text.Json` on `netstandard2.1`) |
| **Retarget Core & Export** | `src/VrmSomaRetarget/{Retarget,Validation,Collision,Vrma}/` | Rest-normalized rotation transfer, root scaling, opt-in contact/quality passes, batching, caching, animation compression, zero-alloc runtime playback, validation metrics, and `.vrma` export. | None |
| **Unity Runtime** | `unity/com.sangingeum.vrm-soma-retarget/` | Precompiled `netstandard2.1` plugins, Unity coordinate/transform binding, `UnityHumanoidAdapter`, `UnityCharacterProfile`, `SomaClipPlayerBehaviour`, opt-in `UnityJobPoseSampler`, optional UniVRM 1.0 adapter, and Editor tools. | Unity `6000.0+` (UniVRM optional) |
| **Tools & Validation** | `tools/`, `tests/`, `fixtures/` | CLI converter, 1–500 character benchmark harness, demo clip generator & geometric checks, glTF/three-vrm validators, headless Unity visual harness, 7 VRM fixtures, golden dataset, and 688 `.NET` + 25 Python tests. | Host-side tooling (Node 22 / Python / Unity optional) |

### Namespace Dependency Graph (`VrmSomaRetarget` Assembly)

Inside the core assembly (`VrmSomaRetarget`, **149 public types** across **13 public namespaces**),
dependencies flow strictly downward toward `Canonical`:

```mermaid
flowchart TD
    Producers["Producers<br/>SomaMotionBricksDecoder, KimodoNpzReader, NpzArchive"]
    Clips["Clips<br/>SourceClip (keyframe JSON)"]
    Vrma["Vrma<br/>VrmaExporter (.vrma GLB writer)"]
    Retarget["Retarget<br/>RetargetCore, TransferClip, BatchRetargeter, SkeletonCache, RestPoseCache, PoseCache, AnimationCompressor, CompressedClip, RuntimePoseBuffer, RuntimeClipPlayer, RuntimeClipCrossfader, RuntimeDiagnosticsCollector, CharacterRetargetProfile, BodyOrientationCoordinator, FootContactSolver, HandContactSolver, ContactBlender, CollisionAwarenessSolver, MotionSmoother, JointLimitSolver"]
    Validation["Validation<br/>ValidationMetrics, SourceRelativeMetrics, Contact"]
    Vrm["Vrm<br/>VrmAdapter (1.0 / 0.x), VrmaReader"]
    Soma["Soma<br/>SomaAdapter (30), Soma77Adapter (77), Rotation6D, SomaAlignment"]
    Mixamo["Mixamo<br/>MixamoAdapter, MixamoMapping, MixamoRig, MixamoClip"]
    Bvh["Bvh<br/>BvhReader, BvhDocument, BvhMapping, BvhCanonicalClip"]
    Mapping["Mapping<br/>HumanoidMapping (VRM 1.0 / 0.x &lt;-&gt; SOMA-30)"]
    Collision["Collision<br/>CollisionProfileDocument, Fitter, Geometry, EnvironmentObstacle"]
    Canonical["Canonical<br/>HumanoidJoint, SkeletonDefinition, Skeleton, Pose, Mat3, QuaternionMath, SimdQuaternionMath, Diagnostics"]

    Producers --> Soma
    Producers --> Canonical
    Clips --> Soma
    Clips --> Mapping
    Clips --> Canonical
    Vrma --> Retarget
    Vrma --> Vrm
    Vrma --> Mapping
    Vrma --> Canonical
    Retarget --> Soma
    Retarget --> Validation
    Retarget --> Collision
    Retarget --> Mapping
    Retarget --> Canonical
    Validation --> Canonical
    Vrm --> Mapping
    Vrm --> Canonical
    Soma --> Mapping
    Soma --> Canonical
    Mixamo --> Retarget
    Mixamo --> Canonical
    Bvh --> Retarget
    Bvh --> Mixamo
    Bvh --> Mapping
    Bvh --> Canonical
    Custom["Custom (CustomSkeletonMapping, CustomSkeletonAdapter)"]
    Custom --> Retarget
    Custom --> Mapping
    Custom --> Canonical
    Mapping --> Canonical
```

| Layer / Namespace | Responsibility | Depends on |
| --- | --- | --- |
| **`Canonical`** | Engine-independent humanoid vocabulary (`HumanoidJoint`, 61 semantics), immutable `SkeletonDefinition`, forward kinematics (`Skeleton`), per-frame `Pose`, `Mat3`, `QuaternionMath`, `SimdQuaternionMath` (portable `Vector<float>` + 128-bit AoS SIMD batch kernels with scalar fallback), `QuaternionSignContinuity`, structured `Diagnostic` / `ClipDiagnostic` / `DiagnosticCodes`. Knows nothing about VRM or SOMA. | `System.Numerics` only |
| **`Mapping`** | Authoritative VRM 1.0 (`humanBones`) ↔ VRM 0.x (thumb-chain rename) ↔ SOMA-30 mapping table (`HumanoidMapping`) and the versioned manual bone-mapping override layer (`BoneMappingOverride`, `bone-mapping-override/1`) applied across VRM, Mixamo, BVH, and custom adapters. | `Canonical` |
| **`Vrm`** | Parses `.vrm`/`.glb` directly from glTF 2.0 JSON (`VrmAdapter`) and `.vrma` back into canonical clips (`VrmaReader`). Internal helpers (`GlbFile`, `GltfNodeGraph`, `GltfAccessors`, `RestPoseNormalizer`, `VrmHumanoidSkeletonBuilder`) stay non-public. | `Canonical`, `Mapping` |
| **`Soma`** | 30-joint SOMA skeleton (`SomaAdapter`, selectable `ProducerTpose` or `SomaXv020` rest reference, `Absolute` or `TposeRelative` convention), 6D rotation conversion (`Rotation6D`), MotionBricks feature frames (`SomaFeatureFrame`), heading alignment (`SomaAlignment`), and 77-joint SOMA expansion (`Soma77Adapter`, `Soma77Pose`, `Soma77Clip`). | `Canonical`, `Mapping` (`Soma77Adapter` also uses `KimodoSkeleton` names/parents) |
| **`Mixamo`** | Mixamo humanoid source adapter (`MixamoMapping`, `MixamoAdapter`, `MixamoRig`, `MixamoClip`): maps all 52 Mixamo bones (`mixamorig:*` and prefix variants) plus 13 ignored end markers, converts units (cm/m) and coordinate spaces (`+Z`/`-Z`/left-handed), preserves non-identity `+Y`-along-bone rest frames, folds intermediate non-humanoid nodes, normalizes A-pose limbs to T-pose, and supports `HipsAbsolute` / `HipsDeltaFromRest` / `InPlace` root motion ([`docs/MIXAMO.md`](MIXAMO.md)). | `Canonical`, `Retarget` |
| **`Bvh`** | BioVision Hierarchy (`.bvh`) reader and canonical converter (`BvhReader`, `BvhDocument`, `BvhJoint`, `BvhMapping`, `BvhConvertOptions`, `BvhCanonicalClip`): parses `HIERARCHY` + `MOTION`, composes arbitrary intrinsic Euler channel orders in degrees, auto-detects Standard (Mixamo/VRM/CMU) vs SOMA/Kimodo naming and cm/m unit scales, normalizes A-pose limbs, and transfers onto VRM/SOMA targets ([`docs/BVH.md`](BVH.md)). | `Canonical`, `Mapping`, `Mixamo`, `Retarget` |
| **`Custom`** | User-authored custom skeleton mapping (`CustomSkeletonMapping`, `"custom-skeleton-mapping/1"` AOT-safe JSON), validation (`CustomSkeletonValidationResult`), automatic bone-mapping inference with per-joint confidences and ambiguity guards (`AutoBoneMapper`, `AutoBoneMappingResult`, `InferredBoneMatch`), and source adapter (`CustomSkeletonAdapter`, `CustomSkeletonRig`, `CustomSkeletonInput`, `CustomSkeletonPose`, `CustomSkeletonClip`): maps arbitrary bone names to `HumanoidJoint` (with explicit absent-joint support and manual `BoneMappingOverride` recovery), converts units/coordinate spaces, folds unmapped structural nodes, normalizes A-pose limbs, and transfers onto VRM/SOMA targets ([`docs/CUSTOM-SKELETON-MAPPING.md`](CUSTOM-SKELETON-MAPPING.md)). | `Canonical`, `Mapping`, `Mixamo`, `Bvh`, `Retarget` |
| **`Producers`** | Zero-dependency `.npz`/`.npy` reader (`NpzArchive`, `NpyArray`), MotionBricks 366-float tensor decoder (`SomaMotionBricksDecoder`), and Kimodo `somaskel77` / 30-joint NPZ reader (`KimodoNpzReader`, `KimodoSkeleton`). | `Canonical`, `Soma`, `Mapping` |
| **`Clips`** | Keyframe JSON clip loader (`SourceClip`) producing `SomaClip` with phases, planted contact labels, and captures. | `Canonical`, `Mapping`, `Soma` |
| **`Validation`** | Within-rig round-trip regression metrics (`ValidationMetrics`, `ValidationReport`), cross-rig source-relative metrics (`SourceRelativeMetrics`, `SourceRelativeReport`), E31/E32 contact classification (`Contact`), and two-layer mesh penetration accounting (`BodyMeshLayerAccounting`). | `Canonical` |
| **`Retarget`** | Single-pose rest-normalized rotation transfer + hip-height-scaled root motion (`RetargetCore`), clip-level sign-continuous transfer with deduplicated diagnostics (`TransferClip`), multi-character batch retargeting with shared source decoding, rest-cache reuse, and optional `Parallel.For` (`BatchRetargeter`, `BatchRetargetOptions`, `BatchRetargetResult`, `BatchCharacterResult`), opt-in thread-safe caching with explicit invalidation and bounded LRU eviction (`SkeletonCache` content-addressed by SHA-256 + override, leak-free weak-referenced `RestPoseCache` / `CachedRestPoseData`, memory-bounded `PoseCache`, `CacheStatistics`), opt-in error-bounded animation compression with smallest-three quaternion quantization, keyframe reduction, binary `VSMC` serialization, and zero-allocation compressed playback (`AnimationCompressor`, `CompressedClip`, `CompressionOptions`, `CompressionStatistics`), reusable zero-allocation real-time playback, pose blending, and crossfading (`RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`), severity-filtered runtime diagnostics (`RuntimeDiagnosticsCollector`), per-character rest-pose caching and configuration (`CharacterRetargetProfile`, `CharacterRetargetConfig`), opt-in upper-body and pelvis twist coordination (`BodyOrientationCoordinator`, `BodyOrientationOptions`), opt-in analytic two-bone leg IK / floor-clamp / locomotion stabilization post-pass (`FootContactSolver`, `ContactIkOptions` incl. `Stabilized` preset), opt-in analytic two-bone arm IK & two-hand coordination (`HandContactSolver`, `HandContactOptions`, `HandContactTarget`, `TwoHandConstraint`), opt-in contact-aware constraint blending (`ContactBlender`, `ContactBlendOptions`, `ContactBlendCurve`), opt-in body–environment collision awareness (`CollisionAwarenessSolver`, `CollisionAwarenessOptions`), opt-in contact-safe temporal motion smoothing (`MotionSmoother`, `MotionSmoothingOptions`), and opt-in canonical swing-twist joint limits (`JointLimitSolver`, `JointLimitOptions`, `JointLimit`, `JointLimitKind`). | `Canonical`, `Mapping`, `Soma`, `Vrm`, `Validation`, `Collision` |
| **`Vrma`** | Minimal VRM Animation 1.0 GLB exporter (`VrmaExporter`) writing node hierarchy, rotation channels, hips translation channel, and `VRMC_vrm_animation` extension with sign-continuity repair on export. | `Canonical`, `Mapping`, `Retarget`, `Vrm` |
| **`Collision`** | Standalone bone-local character collision profile schema (`character-collision-profile/1`), vertex-cloud fitter (capsules, oriented boxes, convex hulls), closed-primitive SDF geometry, world-space environment obstacles (`EnvironmentObstacle`, `EnvironmentObstacleKind`), and glTF-to-Unity coordinate conversion. | `System.Numerics`, `System.Text.Json` |

## 2. End-to-End Data Flow

A typical SOMA-to-VRM animation pipeline flows through five stages:

```mermaid
flowchart LR
    Src["Producer / Clip<br/>MotionBricks NPZ | Kimodo NPZ | SourceClip JSON | Raw 6D"]
    SomaClip["SomaClip / Soma77Clip<br/>(30 or 77 joints, fps, contacts, convention, rest ref)"]
    VrmFile["VRM 1.0 / 0.x File<br/>VrmAdapter.ReadFile"]
    Canonical["Canonical Skeletons + Poses<br/>Source (SOMA) & Target (VRM)"]
    Transfer["TransferClip / RetargetCore<br/>world-delta rotation transfer + root scale<br/>+ sign continuity + optional ContactIkOptions"]
    Export["VrmaExporter.Export<br/>VRM Animation 1.0 (.vrma)<br/>(storage / exchange)"]
    Buffer["RuntimeClipPlayer + RuntimePoseBuffer<br/>(in-memory real-time playback, zero .vrma)"]
    Check["VrmaReader + ValidationMetrics<br/>/ SourceRelativeMetrics"]

    Src --> SomaClip --> Canonical
    VrmFile --> Canonical
    Canonical --> Transfer --> Export --> Check
    Transfer --> Buffer
```

1. **Avatar ingest (`VrmAdapter.ReadFile` / `Read`):**
   - Reads the GLB container (`GlbFile`), detects `VRMC_vrm` (VRM 1.0) or `VRM` (VRM 0.x), and
     builds the node graph iteratively (guarding against self-links, multi-parents, and cycles).
   - Migrates VRM 0.x thumb-chain names and rotates world rest transforms by `Ry(180°)` so both
     VRM versions share the canonical `+Z` forward frame.
   - Normalizes non-T-pose limbs (`RestPoseNormalizer`) whenever upper arm, forearm, thigh, or shin
     rests more than `10°` (`VrmAdapter.RestPoseThresholdDegrees`) from canonical T-pose, emitting
     a `VRM_REST_POSE_NORMALIZED` warning.
   - Validates required bones, positive scale, right-handedness (determinant `+1`), and `+Z`
     forward axis (toes ahead of ankles).
2. **Motion ingest (`SomaMotionBricksDecoder`, `KimodoNpzReader`, `SourceClip`, or `SomaAdapter`):**
   - MotionBricks tensors drop 3 boundary rows per end, clamp contact confidences to `[0, 1]`,
     reconstruct frames from root XYZ + 30 absolute 6D rotations via FK on the chosen rest
     reference, and emit `SomaClip` (`SomaRotationConvention.Absolute`).
   - Kimodo NPZ files select the 30 SOMA joints by name from `somaskel77` (composing local
     rotations on the collapsed 30-joint tree) into `Clip` (`SomaRotationConvention.TposeRelative`)
     and preserve all 77 joints natively in `Clip77`.
   - Optionally, `Soma77Adapter.ExpandClip` (or `TransferClip.TransferExpanded`) expands a
     SOMA-30 clip onto the 77-joint skeleton using Kimodo's Apache-2.0
     `relaxed_hands_rest_pose.npy` template so all 30 VRM finger bones articulate cleanly.
3. **Retargeting (`RetargetCore.Transfer` / `TransferClip.Transfer`):**
   - Computes world orientation deltas on the source: `Δ_s(b) = W_m,s(b) · O_s(b)ᵀ` (or reads
     `Δ_s` directly for `TposeRelative`), copies `Δ_t(b) = Δ_s(b)`, and recovers target locals
     `A_t(b) = O_t(p)ᵀ · Δ_s(p)⁻¹ · Δ_s(b) · O_t(b)`.
   - Handles structural mismatches cleanly:
     - **Missing `upperChest`:** VRM `chest` carries SOMA `Chest` and folds SOMA `Spine2` into its
       local rotation (`RETARGET_FOLDED_JOINT`).
     - **SOMA `Neck2`:** SOMA → VRM composes `Neck2 · Head` into `head`; VRM → SOMA splits head
       rotation via `QuaternionMath.SlerpHalf` (`RETARGET_INTERPOLATED_JOINT`).
     - **Fingers:** SOMA-30 distributes thumb/middle end-marker curl evenly across the VRM finger
       chains; SOMA-77 sources drive all 30 VRM finger bones directly and skip end-marker
       distribution.
     - **Root motion:** `Hips` translation scales by `target.HipHeight / source.HipHeight`; limb
       positions are always recomputed via target FK (target bone lengths are never altered).
   - `TransferClip` enforces per-joint cross-frame quaternion sign continuity
     (`dot(q_t, q_{t-1}) >= 0`), deduplicates per-frame diagnostics into `ClipDiagnostic` records
     with `FirstFrame` and `OccurrenceCount`, and runs `FootContactSolver.Solve` when
     `ContactIkOptions` is supplied (`Enable` and/or `FloorClamp`).
4. **Output paths — two separate responsibilities:**
   - **Storage / exchange (`VrmaExporter.Export` / `WriteFile`):** Writes a minimal mesh-free glTF
     2.0 binary carrying the VRM humanoid T-pose hierarchy (omitting eye bones per the
     `VRMC_vrm_animation` 1.0 specification), rotation channels for every mapped bone, a single
     translation channel on `hips`, and sign-continuous normalized quaternions.
   - **Real-time in-memory playback (`RuntimeClipPlayer` + `RuntimePoseBuffer`):** Keeps the
     retargeted `TransferClipResult` in memory and performs frame-rate-independent shortest-arc
     slerp / root lerp into a reusable flat `RuntimePoseBuffer` with zero per-frame allocations
     and zero `.vrma` file I/O. In Unity (`unity/com.sangingeum.vrm-soma-retarget`),
     `HumanoidBoneBinding` and `SomaClipPlayerBehaviour` apply `RuntimePoseBuffer.WorldDeltas`
     directly to Unity transforms (matching `.vrma` readback to `< 1e-3 deg` / `< 1e-5 m`).
5. **Verification (`VrmaReader`, `ValidationMetrics`, `SourceRelativeMetrics`):**
   - `VrmaReader.Read` parses `.vrma` files through full node chains (supporting `LINEAR`, `STEP`,
     and `CUBICSPLINE` on a unified sorted time base) so exports can be round-tripped and
     quantified against `ValidationBars` and `SourceRelativeBars`.

## 3. Coordinate and Rest-Pose Conventions

| Aspect | Canonical invariant |
| --- | --- |
| Coordinate system | Right-handed, `+Y` up, `+Z` forward, metres (glTF 2.0 / VRM 1.0 / SOMA motion convention). |
| Quaternion order | `System.Numerics.Quaternion` `(x, y, z, w)`, unit length. |
| Rotation transfer | World-space rest-normalized delta `Δ = W_m Oᵀ` (MATH §5.2 E10–E12). A rest pose always transfers to the target's rest pose. |
| VRM 0.x migration | Handled inside `VrmAdapter`: thumb chain renamed (`Proximal/Intermediate/Distal` → `Metacarpal/Proximal/Distal`) and world rest transforms rotated `180°` about `+Y`. |
| SOMA rest reference | Selectable via `SomaRestReference`: default `ProducerTpose` (Kimodo standard T-pose, hips `1.00000 m`), or `SomaXv020` (`1.01282 m`). |
| SOMA rotation convention | Selectable via `SomaRotationConvention`: default `Absolute` (`W_m`, MotionBricks / SOMA-X), or `TposeRelative` (`Δ`, Kimodo NPZ `global_rot_mats`). |

## 4. Design Guarantees and Invariants

- **Engine-independent & deterministic:** Zero Unity dependency; `Deterministic=true`; on
  `net10.0` the library has zero third-party runtime dependencies (`netstandard2.1` references only
  `System.Text.Json`).
- **Dual-TFM parity:** `netstandard2.1` and `net10.0` expose the exact same 149 public types and
  signatures, verified in CI by `PublicApiContractTests` and `AssemblyVersionTests`.
- **Diagnostics over exceptions for untrusted inputs:** Malformed GLB/glTF files, missing bones,
  non-finite poses, bad NPZ shapes, and unsupported VRMA interpolation modes return structured
  `Diagnostic` entries (`IsValid == false`) rather than crashing with unhandled exceptions
  (programming errors such as `null` arguments or non-finite samples passed to `VrmaExporter`
  still throw `ArgumentNullException` / `ArgumentException`).
- **No silent mirroring or infinite scaling:** Handedness (`det = +1`), forward-axis (`toes.z > ankle.z`),
  and positive finite hip height are explicitly validated; invalid hip heights yield `RootScale = 0`
  and `RETARGET_NON_POSITIVE_HIP_HEIGHT`.
- **Opt-in body orientation, foot/hand contact IK, constraint blending, collision awareness, motion smoothing, and joint limits:**
  `TransferClip.Transfer(clip, target)` without `BodyOrientationOptions`, `ContactIkOptions`,
  `HandContactOptions`, `ContactBlendOptions`, `CollisionAwarenessOptions`,
  `MotionSmoothingOptions`, or `JointLimitOptions` performs pure FK retargeting; body-orientation
  coordination (run before IK), foot-contact IK (`Enable` / `FloorClamp`), hand-contact IK /
  two-hand constraints, contact-aware constraint blending, body–environment collision awareness,
  contact-safe motion smoothing, and anatomical joint limits (run last) are strictly opt-in and
  bit-identical when disabled.

## 5. Extension Points

- **New motion producers:** Implement a reader/decoder that emits a `SomaClip` (30-joint) or
  `Soma77Clip` (77-joint) with explicit `SomaRotationConvention` and `SomaRestReference`. All
  downstream transfer (`TransferClip`), IK (`FootContactSolver`), validation
  (`SourceRelativeMetrics`), and export (`VrmaExporter`) paths work unchanged.
- **New skeleton adapters (e.g., BVH, Mixamo, Unity Humanoid):** Construct a `SkeletonDefinition`
  using `HumanoidJoint` semantics in parent-before-child order (right-handed, `+Y` up, `+Z`
  forward, metres, T-pose rest) and wrap it in `new Skeleton(definition)`. Because `RetargetCore`
  depends only on `Skeleton` and `HumanoidMapping`, any canonical rig can retarget to or from VRM
  and SOMA. `MixamoAdapter` and `BvhReader` live in the engine-agnostic library;
  `UnityHumanoidAdapter` / `UnityHumanoidRig` live in `VrmSomaRetarget.Unity.Runtime` inside the
  UPM package so `src/VrmSomaRetarget` keeps zero `UnityEngine` dependency.
- **Custom validation bars or contact options:** Construct `ValidationBars`, `SourceRelativeBars`,
  `ContactTolerances`, or `ContactIkOptions` with `init`-only overrides without modifying library
  defaults.

## 6. Where to Go Next

- **Final validation report:** [`docs/validation/REPORT.md`](validation/REPORT.md)
- **Project roadmap & deferred scope:** [`docs/ROADMAP.md`](ROADMAP.md)
- **Presentation & acceptance outline:** [`docs/ACCEPTANCE.md`](ACCEPTANCE.md)
- **Frozen 1.0 API surface & SemVer policy:** [`docs/API.md`](API.md)
- **Full type-by-type API reference with snippets:** [`docs/API-REFERENCE.md`](API-REFERENCE.md)
- **Diagnostic codes & failure remedies:** [`docs/TROUBLESHOOTING.md`](TROUBLESHOOTING.md)
- **Mixamo source adapter & conventions:** [`docs/MIXAMO.md`](MIXAMO.md)
- **BVH reader & conventions:** [`docs/BVH.md`](BVH.md)
- **Custom skeleton mapping & JSON schema:** [`docs/CUSTOM-SKELETON-MAPPING.md`](CUSTOM-SKELETON-MAPPING.md)
- **Design rationale & VRM ↔ SOMA mapping table:** [`docs/DESIGN.md`](DESIGN.md)
- **Normative equations & pass bars:** [`docs/MATH.md`](MATH.md) and [`docs/MATH-EVIDENCE.md`](MATH-EVIDENCE.md)
- **Local Unity / ONNX reproduction runbook:** [`docs/REPRODUCIBLE-VALIDATION.md`](REPRODUCIBLE-VALIDATION.md)
- **1–500 character CPU scaling & profiling record:** [`docs/validation/benchmarks.md`](validation/benchmarks.md) ([`tools/benchmarks/README.md`](../tools/benchmarks/README.md))
- **NVIDIA humanoid & SOMA ecosystem technical survey:** [`docs/research/nvidia-humanoid-works.md`](research/nvidia-humanoid-works.md)
- **Unity 6000.x / UniVRM / Mono & IL2CPP compatibility matrix:** [`docs/UNITY-COMPATIBILITY.md`](UNITY-COMPATIBILITY.md)
- **Unity UPM package (`com.sangingeum.vrm-soma-retarget`):** [`unity/README.md`](../unity/README.md) — keeps `VrmSomaRetarget.dll` engine-agnostic and separates `VrmSomaRetarget.Unity.Runtime` (including `UnityHumanoidAdapter`, `UnityCharacterProfile`, `SomaClipPlayerBehaviour`, and opt-in pure-C# Unity Job System sampling via `UnityJobPoseSampler`), optional `VrmSomaRetarget.Unity.UniVrm` (`versionDefines`), and `VrmSomaRetarget.Unity.Editor`.
