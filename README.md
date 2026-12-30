# vrm-soma-retarget

Bidirectional skeleton, pose and animation retargeting between **VRM** (1.0 and 0.x) humanoid avatars and the **NVIDIA SOMA** 30-joint motion representation — a reusable, engine-independent humanoid retargeting library.

> **Status:** early development. The Phase 1-2 slice — canonical humanoid model, VRM 0.x/1.0 and SOMA
> adapters, retarget core, validation metrics and VRMA export — is implemented and tested against
> seven fixtures — the home-made humanis pair and five public VRM files (VRM 1.0 and VRM 0.x). Every
> ordered pair of the seven fixtures (42 cross-rig pairs) transfers a deterministic pose set through
> the SOMA tensor and meets the measured bars; the matrix is in
> [docs/validation/cross-rig.md](docs/validation/cross-rig.md). One real inference request of the
> public MotionBricks SOMA ONNX model was compared field by field with the SOMA feature layout and
> conventions in [docs/validation/motionbricks.md](docs/validation/motionbricks.md) (the check
> script needs onnxruntime and the model download; it is not part of CI). One synthetic 30 fps SOMA
> clip was retargeted onto three characters (Seed-san, humanis-default, Sakurada_Fumiriya), applied
> and rendered in Unity 6000.7.0f1 with UniVRM 0.131.4, and measured — joint positions, foot
> contact, skinned-mesh penetration, pose, frames and the demo renders — in
> [docs/validation/unity-visual.md](docs/validation/unity-visual.md) (the first measurement at
> Level 3 of the mathematics document §11.0; tools `tools/visual-clip-generator` and
> `tools/unity-visual-check`). The validation record as a whole — the demo clips, the four
> scenarios, penetration diagnostics, the collision profile and the opt-in foot-contact solve — is
> summarised in [docs/validation/status.md](docs/validation/status.md). The design lives in
> [docs/DESIGN.md](docs/DESIGN.md); the frozen public API contract and stability policy are in
> [docs/API.md](docs/API.md); the formulas and constants are in [docs/MATH.md](docs/MATH.md) and
> the measurements, worked numbers and rest-pose tables in
> [docs/MATH-EVIDENCE.md](docs/MATH-EVIDENCE.md).

## Demo

<img src="docs/media/demo-walk.gif" width="100%" alt="The same SOMA walk clip retargeted onto three VRM characters of different heights (Seed-san 1.58 m, humanis-default 1.70 m, Sakurada_Fumiriya 1.92 m), walking for two strides">

*The same SOMA-space walk clip (`soma_walk_demo`: 3.0 s, 30 fps, two 1.20 m strides) retargeted
through the library with the opt-in foot-contact solve on (`--contact-ik`, the walk demo's
per-clip default) — VRM fixtures → `RetargetCore` → `.vrma` → UniVRM in Unity 6000.7.0f1 — onto
three characters of different proportions, left to right: Seed-san (1.580 m), humanis-default
(1.703 m) and Sakurada_Fumiriya (1.921 m). Rendered at 1920 × 1080 with the camera 4.2 m from the
character and encoded to a 960 × 480 GIF; the camera follows the root, so the forward travel shows
as the walk cycle rather than as motion across the frame. The solve passes all four foot-contact
bars on all three characters (planted-foot drift 0.00 mm, planted-foot height error 0.50–0.53 mm,
leg segment direction change 2.164–3.894°, added frame-to-frame jump 2.836–4.522°;
[docs/validation/foot-contact.md](docs/validation/foot-contact.md)). Higher resolution:
[1080p MP4](docs/media/demo-walk.mp4) · [single-character GIF](docs/media/demo-walk-single.gif) ·
[poster](docs/media/demo-walk-poster.png) · [walk validation](docs/validation/walk.md).*

*What it is: an authored procedural walk cycle (keyframes of rest-normalised SOMA rotations and
root offsets — not motion capture and not model-generated), retargeted onto the three fixtures and
rendered with each avatar's own toon materials, the model's own VRM spring-bone simulation
(sleeves, bust and hair stepped at a fixed 1/30 s per frame), a soft-shadow key light and — in
this round's media — the **local Obi 7.2 skirt cloth** on humanis-default: the skirt is a real
cloth simulation there (a uniformly barycentric-subdivided skinned-cloth mesh — 1869 vertices, 3520 triangles, rest edges at most 0.026 m — whose 212 waistband particles are held by soft pin constraints
that yield to collisions, 11 capsule colliders on the hips, legs, arms and hands — the thigh
capsule 0.092 m and the hand capsule 0.039 m from the measured limb meshes, contact offsets
covering the visible limbs (the report proves every frame that the collider transforms were set
from that frame's animated bones, not the previous frame's: `syncMaxColliderToBoneM` 3.0e-8 m,
`syncStaleReads` 0) — plus
the floor and every demo prop box, gravity −9.81 m/s² confirmed by a free-fall probe, 12 substeps
per frame; the skirt collapses onto the lap and floor when the character lies down, and the
skirt's own VRM spring chains are held at rest so the two do not fight). Obi is a paid
package and is **not** distributed with this repository:
a clean checkout renders the model's VRM spring-bone skirt (the repo default, `-vcSkirtCloth off`),
and the cloth option needs a local Obi install (`-vcSkirtCloth obi`, see
[tools/unity-visual-check](tools/unity-visual-check/README.md#obi-cloth-local-not-distributed)).
What it is not: a quality benchmark or a naturalness score — the lighting is deliberately plain,
and the committed media follow the recorded per-clip default: the walk demo is rendered from the
retarget with the library's opt-in foot-contact solve on (`--contact-ik`), which holds the planted
feet and passes all four foot-contact bars on all three characters; the three MotionBricks clips
stay IK off (their stance foot holds its ground only roughly and slides slightly), with the
`pose_puppet` and `parkour` media re-rendered from clip data regenerated with the opt-in
floor-clamp pass (`--floor-clamp`, clamp alone: every foot lifted until its sole points reach the
floor, the knee kept on the FK side of the hip-to-target line; `moving_chair` stays unclamped
because lifting its seated feet raises the thighs into the Obi skirt cloth), and `pose_puppet`'s
transitions split by the knees-up and recline intermediate keyframes (the largest frame-to-frame
joint rotation fell from 154.5° to 10.1°). The solve
itself (two-bone leg IK and planted-foot contact, `TransferClip.Transfer(clip, target, new
ContactIkOptions())`) is measured in
[docs/validation/foot-contact.md](docs/validation/foot-contact.md); the measurements of these
renders stay in [docs/validation/unity-visual.md](docs/validation/unity-visual.md).*

<img src="docs/validation/unity-visual/motionbricks-pose-puppet.gif" width="100%" alt="Pose puppet: the same character stands, sits on the floor, lies on its back, sits up again and rises to a one-leg stand, retargeted onto the three VRM characters">

*Pose puppet (365 frames) — relaxed stand, knees-up gather into an asymmetric grounded floor sit,
propped half-recline into a supine lie, recovery through floor sit, and an expressive crane
one-leg balance ([docs/validation/pose-puppet.md](docs/validation/pose-puppet.md)).*

<img src="docs/validation/unity-visual/motionbricks-moving-chair.gif" width="100%" alt="Moving chair: the same character stands, sits on chair A, stands up, side-steps to chair B and sits again, seen from a three-quarter front-right view">

*Moving chair (293 frames) — stand, glance back-down at chair A before sitting, attentive sit on
chair A, stand and side-step cleanly past chair A's legs to chair B, glance back-down at chair B,
and settle into a distinct upright sit on chair B; three-quarter front-right view with both chairs
visible throughout ([docs/validation/moving-chair.md](docs/validation/moving-chair.md)).*

<img src="docs/validation/unity-visual/motionbricks-parkour.gif" width="100%" alt="Parkour: the same character walks in, ducks under a bar, runs up and vaults a box, lands and stops">

*Parkour (394 frames) — walk in, deep staggered duck under the bar, sprint-lean run-up, kong-vault
hand plant on the box top and high-tuck leg-clearing pass cleanly above the box, crouched landing
absorption, and poised finish stand ([docs/validation/parkour.md](docs/validation/parkour.md)).*

<img src="docs/media/motionbricks-dynamic.gif" width="100%" alt="Dynamic multi-action showcase: the same character sprints in, coils, jumps cleanly over a hurdle, catches balance in a lunge, spins 180 degrees, drops into a low hero kneel, sweeps around the hurdle, and finishes seated on a stage bench">

*Dynamic showcase (257 frames, 10 chained MotionBricks generations) — sprint-lean approach, deep
pre-jump coil crouch, explosive tuck jump cleanly over a low hurdle, diagonal lunge balance catch,
180° pivot spin, floor-level hero kneel, curved recovery sweep around the hurdle, and seated rest
on the stage bench, completing a full 360° heading tour with zero prop-centreline collisions across
all three characters ([docs/validation/dynamic.md](docs/validation/dynamic.md)).*

*What these three are: clips generated by the public MotionBricks SOMA ONNX model (NVIDIA Open
Model Agreement; our authored target poses are the only inputs), retargeted onto the same three
characters (left to right: Seed-san, humanis-default, Sakurada_Fumiriya) and rendered at 1080p with
the tuned MToon look, the VRM spring-bone simulation (sleeves, bust and hair; on parkour the skirt
too), the local Obi 7.2 skirt cloth on humanis-default for pose_puppet and moving_chair (local, not
distributed: a clean checkout renders the model's VRM spring-bone skirt; parkour uses the
spring-bone skirt, `-vcSkirtCloth off`, because the Obi cloth's hem folds and stretches at the
vault tuck) and simple primitive props (two
chairs, a duck bar on two posts, a vault box). The props are placed for orientation only — the
characters do not grip or push them and no contact assertion is made — but they are solid to the
local Obi skirt cloth (each prop box and the floor is an Obi collider, so the skirt drapes over
the chair seats and hits the vault box). They replace the key-frame stills in
`docs/validation/unity-visual/`; generation, verdicts and props in
[docs/validation/motionbricks-demos.md](docs/validation/motionbricks-demos.md).*

## Why

Two ecosystems are both built on humanoid skeletons and cannot talk to each other:

- **VRM** (VRM 1.0 / VRM 0.x / glTF) ships humanoid avatars with a standard humanoid bone map and VRMA animation clips.
- **NVIDIA SOMA** is the 30-joint skeleton used by NVIDIA's motion models (e.g. MotionBricks), whose generated motion is expressed as SOMA joint positions and rotations.

VRM has no adapter to SOMA, and NVIDIA's SOMA Retargeter goes the other way (SOMA → robots). This project fills that gap: a small, well-tested library that maps a VRM humanoid onto a canonical humanoid representation, retargets poses and animation to and from SOMA, and exports VRM Animation (`.vrma`) clips.

## Scope (first release)

- A **canonical humanoid representation**: joint semantics, hierarchy, rest pose, local/global transform conventions (not one fixed skeleton).
- **VRM adapter (1.0 and 0.x)** — humanoid bone mapping, metadata and rest pose read straight from the glTF JSON (no Unity dependency in the core); VRM 0.x bone names, the thumb-chain rename and the 180-degree Y frame conversion are handled.
- **SOMA adapter** — the 30-joint SOMA skeleton and its pose representation.
- **Motion producer readers** — a MotionBricks `pred_global_motions` decoder (366-value frames, the engine's boundary trim, clamped contacts, optional endpoint correction) and a Kimodo NPZ reader (`somaskel77` → SOMA-30 subset by joint name, the T-pose-relative convention). Each turns one producer output into a `SomaClip` and a valid `.vrma` ([docs/validation/producers.md](docs/validation/producers.md)).
- **Retargeting core** — rest-pose-normalized quaternion rotation transfer, proportion compensation, root motion; missing-joint handling (SOMA has no finger chains; VRM-only bones are kept out of the way).
- **Foot-contact solve (opt-in)** — a second pass over a transferred clip (`TransferClip.Transfer(clip, target, new ContactIkOptions())`): planted-foot anchors, E32 root-height correction, analytic two-bone leg IK and a 5-frame blend (MATH §11.8; [docs/validation/foot-contact.md](docs/validation/foot-contact.md)). Includes the in-place ground-frame mode (`ContactIkOptions.InPlace`), the sole-plane floor clamp (`ContactIkOptions.FloorClamp`), and locomotion stabilization for walking, running, and landing (`ContactIkOptions.Stabilized` preset plus `MaxRootReachDropMetres`, `FollowSourceBlendHeight`, `SmoothBlendRamp`, `MinContactFrames`, `MaxGapMergeFrames`, and `AllowFootRoll`).
- **Hand-contact IK & two-hand coordination (opt-in)** — deterministic analytic two-bone arm IK (`HandContactSolver`, `HandContactOptions`, `HandContactTarget`, `TwoHandConstraint`, MATH §11.9–11.10) for preserving hand-to-surface contacts, seated armrests, and rigid-span two-handed carries in clip transfer (`TransferClip.Transfer(..., handContact)`) and allocation-free live playback (`HandContactSolver.SolveBuffer` / `SolveTwoHandBuffer`), with elbow pole control, optional hand rotation or surface-normal palm alignment, symmetric or biased span conflict distribution, optional clavicle allowance, and reach clamping with `RETARGET_HAND_CONTACT_OUT_OF_REACH` / `RETARGET_TWO_HAND_SPAN_UNREACHABLE` diagnostics.
- **Anatomical joint limits (opt-in)** — deterministic canonical rest-relative swing-twist joint clamping (`JointLimitSolver`, `JointLimitOptions`, `JointLimit`, `JointLimitKind`, MATH §11.11) covering 21 core humanoid joints (hinge flexion limits on knees/elbows/toes preventing hyperextension, cone+twist bounds on shoulders/hips/spine/neck/head/wrists/ankles), applied last after additive IK passes in `TransferClip` or live without allocations via `JointLimitSolver.ClampBuffer`, emitting `RETARGET_JOINT_LIMIT_CLAMPED` warnings when exceeded.
- **Temporal motion smoothing (opt-in)** — deterministic contact-safe low-pass quaternion and root-translation smoothing (`MotionSmoother`, `MotionSmoothingOptions`, MATH §11.12) using cutoff-frequency (`Hz`) exponential slerp/lerp with zero-phase forward-backward clip filtering (`SmoothClip`, integrated into `TransferClip`, `CharacterRetargetConfig`, and `RuntimeClipPlayer`) and zero-allocation causal live stepping (`StepBuffer`), automatically locking planted foot chains and solved hand chains on contact frames so contacts never smear.
- **Contact-aware constraint blending (opt-in)** — deterministic per-chain shortest-arc slerp and root-lerp blending (`ContactBlender`, `ContactBlendOptions`, `ContactBlendCurve`, MATH §11.13) between the raw retargeted pose and contact-resolved poses (Foot IK, Hand IK, two-hand constraints, or external solvers) using onset/release ramps (`Linear`, `SmoothStep`, `Cosine`), region/per-joint weights, optional per-frame confidence signals, and zero-allocation live `BlendBuffer` / `StepWeight` helpers.
- **Body orientation coordination (opt-in)** — deterministic canonical upper-body and pelvis twist coordination (`BodyOrientationCoordinator`, `BodyOrientationOptions`, MATH §11.14) that distributes axial spine twist across `Spine` / `Chest` / `UpperChest` (auto-normalized on 2-bone rigs), aligns or caps pelvis-to-chest yaw (`DesiredPelvisYawDegrees`, `PelvisFollowUpperBodyWeight`, `MaxTorsoTwistDegrees`) while preserving exact upper-body world facing, optionally caps head-to-chest yaw, and runs with zero allocations on live `RuntimePoseBuffer` streams (`ApplyBuffer`).
- **Body–environment collision awareness (opt-in)** — deterministic collision evaluation and minimal bounded resolution (`EnvironmentObstacle`, `EnvironmentObstacleKind`, `CollisionAwarenessOptions`, `CollisionAwarenessSolver`, MATH §11.15) supporting world-space planes/floors, oriented boxes, and capsules against either fitted `CollisionProfileDocument` primitives or skeleton-derived body proxies in priority order (root/torso push, arm two-bone IK, non-floor leg two-bone IK) with floor-contact cooperation (`RespectFloorContacts`), residual warnings (`RETARGET_COLLISION_PENETRATION_RESIDUAL`), and zero-allocation live `RuntimePoseBuffer` resolution (`ResolveBuffer`).
- **Mixamo source adapter (`VrmSomaRetarget.Mixamo`)** — maps standard 52-bone Mixamo hierarchies (`mixamorig:*` and prefix variants, ignoring 13 leaf end markers) into the canonical humanoid model (`MixamoMapping`, `MixamoAdapter`, `MixamoRig`, `MixamoClip`), handling centimetre/metre unit conversion, coordinate spaces (`+Z` / `-Z` / left-handed Unity), non-identity `+Y`-along-bone rest orientations, intermediate node folding, automatic A-pose-to-T-pose limb normalization, and `HipsAbsolute` / `HipsDeltaFromRest` / `InPlace` root motion ([`docs/MIXAMO.md`](docs/MIXAMO.md)).
- **BVH reader (`VrmSomaRetarget.Bvh`)** — parses BioVision Hierarchy (`.bvh`) `HIERARCHY` + `MOTION` files (`BvhReader`, `BvhDocument`, `BvhMapping`, `BvhCanonicalClip`), composes arbitrary intrinsic Euler rotation channel orders in degrees (`ComposeEulerDegrees`), auto-detects Standard (Mixamo/VRM/CMU) vs SOMA/Kimodo naming and cm/m unit scales, normalizes A-pose limbs, reports unmapped joints honestly, and transfers directly onto VRM/SOMA targets ([`docs/BVH.md`](docs/BVH.md)).
- **Unity Humanoid adapter & opt-in Unity Job System (`VrmSomaRetarget.Unity` UPM Runtime)** — bidirectional `Animator` / `HumanBodyBones` ↔ canonical humanoid adapter (`UnityHumanoidAdapter`, `UnityHumanoidRig`, `UnityHumanoidOptions`) reusing `HumanoidBoneMap` (all 55 `HumanBodyBones` ↔ `HumanoidJoint` ↔ VRM 1.0 bone names), `UnityCoordinateBridge` (left-handed Unity ↔ right-handed glTF), and `HumanoidBoneBinding`, caching per-character rest poses, folding intermediate non-humanoid transforms, retargeting live poses to VRM / SOMA / Unity Humanoid targets, plugging directly into `UnityCharacterProfile` and `SomaClipPlayerBehaviour` without needing `.vrm` or `.vrma` files, and providing opt-in pure-C# `IJobParallelFor` / `IJob` multi-character pose sampling (`UnityJobPoseSampler`, `SamplePoseParallelJob`, `SampleSinglePoseJob`, `IsBurstCompiled = false`, zero `com.unity.collections` / `com.unity.burst` dependency) ([`unity/README.md`](unity/README.md)).
- **Custom skeleton mapping, manual override & automatic bone mapping (`VrmSomaRetarget.Custom`, `VrmSomaRetarget.Mapping`)** — user-authored, versioned JSON mapping (`custom-skeleton-mapping/1`) from arbitrary non-VRM bone names to canonical `HumanoidJoint` semantics (`CustomSkeletonMapping`, `CustomSkeletonValidationResult`, `CustomSkeletonAdapter`, `CustomSkeletonRig`, `CustomSkeletonClip`), a versioned manual override layer (`BoneMappingOverride`, `bone-mapping-override/1`) wired across VRM 1.0/0.x, Mixamo, BVH, and custom rigs to replace, add, or mark joints intentionally absent, and confidence-scored automatic bone-mapping inference (`AutoBoneMapper`, `AutoBoneMappingResult`, `InferredBoneMatch`) combining name heuristics with hierarchy/rest-pose cues and honest ambiguity/missing diagnostics ([`docs/CUSTOM-SKELETON-MAPPING.md`](docs/CUSTOM-SKELETON-MAPPING.md)).
- **Batch retargeting (`VrmSomaRetarget.Retarget.BatchRetargeter`)** — retargets one `SomaClip` or `Soma77Clip` onto N `Skeleton` or `CharacterRetargetProfile` targets in a single call (`BatchRetargeter.Transfer`, `BatchRetargeter.RegisterClipOnProfiles`), decoding each source `(restRef, SOMA-77)` configuration once across the batch, reusing each character's cached rest pose, and supporting optional `Parallel.For` execution with deterministic output ordering bit-identical to single-character `TransferClip`.
- **Portable SIMD quaternion & vector kernels (`VrmSomaRetarget.Canonical.SimdQuaternionMath`)** — zero-allocation batch operations (`SlerpBatch` via wide `Vector<float>` cancellation-free Chebyshev minimax with max error `1.23e-5 deg` across `0°..180°`, plus 128-bit AoS `Quaternion`/`Vector3` SIMD `NormalizeBatch`, `MultiplyBatch`, `DeltaBatch`, `RelativeBatch`, `RotateBatch`, and `AlignSignBatch` with automatic scalar fallback), wired into `RuntimePoseBuffer` alongside cached `RetargetCore` structural plans and rotation-only FK (`netstandard2.1` + `net10.0`, zero extra dependencies, bit-identical golden regression dataset).
- **Opt-in skeleton, rest-pose, and pose caches (`SkeletonCache`, `RestPoseCache`, `PoseCache`)** — caller-owned, thread-safe caches with explicit invalidation and observable `CacheStatistics`: `SkeletonCache` (bounded LRU, content-addressed by file/byte SHA-256 + `BoneMappingOverride`), `RestPoseCache` (`ConditionalWeakTable<Skeleton, CachedRestPoseData>` leak-free rest-pose & bone-length reuse), and `PoseCache` (bounded LRU by `MaxEntries` and `MaxEstimatedBytes` for exact-bit `GetOrTransfer` and quantized `GetOrSample` / `SampleInto`).
- **Opt-in animation compression (`AnimationCompressor`, `CompressedClip`, `CompressionOptions`, MATH §11.16)** — deterministic smallest-three quaternion quantization (`8..16` bits/component, auto-promoted up to exact float32 when required), bounding-box root-translation quantization, constant-track collapsing, and iterative Douglas–Peucker keyframe reduction with per-clip or per-joint angular error guarantees (`max angular error <= bound`), deterministic `VSMC` v1 binary serialization (`ToBytes` / `FromBytes`), and zero-allocation direct runtime playback without full decompression (`RuntimeClipPlayer.FromCompressedClip`; `14.96×` at `0.0995°` / `8.67 bits/joint/frame` on `soma_walk_demo` → `humanis-default`).
- **Validation framework** — round-trip regression metrics (pose reconstruction error, joint position error, bone length preservation, contact checks, round-trip consistency) and source-relative metrics that compare the target against the source (segment direction error with a 6° bar, planted-foot height and drift, lowest sole gap, body-relative hand position; [docs/validation/source-metrics.md](docs/validation/source-metrics.md)).
- **VRMA export** — retargeted motion as a `.vrma` clip that a VRM runtime can play.

## Non-goals

- Perfect conversion for *every* VRM character. A round-trip is quantified, not exact: SOMA has no finger chains and VRM rigs carry extra bones, so some information is intentionally lost.
- A generative motion model. This library moves motion between representations; it does not generate it.
- Bundling third-party model weights or datasets. No model checkpoints (e.g. MotionBricks weights) are shipped here.

## Repository layout

```
src/VrmSomaRetarget/         the library (netstandard2.1 and net10.0, System.Numerics, no Unity dependency)
  Canonical/                 HumanoidJoint, JointDefinition, SkeletonDefinition, Pose, Skeleton, Mat3, QuaternionMath, SimdQuaternionMath
  Clips/                     SourceClip (the keyframe JSON clip format reader)
  Mapping/                   the VRM 1.0 <-> SOMA mapping table
  Vrm/                       VrmAdapter (VRM 1.0 and 0.x from the glTF JSON), VrmaReader (a .vrma read back)
  Soma/                      SomaAdapter (the 30-joint layout, 6D rotations, the feature frame), SomaClip, Soma77Adapter / Soma77Pose / Soma77Clip (SOMA-30 to SOMA-77 template-fill expansion and direct 30-finger retargeting)
  Producers/                 SomaMotionBricksDecoder (the 366-value pred_global_motions frame), KimodoNpzReader (somaskel77 -> SOMA-30), KimodoSkeleton, NpzArchive
  Retarget/                  RetargetCore (rotation transfer, proportion compensation, root motion), TransferClip, BatchRetargeter, SkeletonCache / RestPoseCache / PoseCache, AnimationCompressor / CompressedClip
  Validation/                metrics, pass bars, contact rules, ground alignment
  Vrma/                      VrmaExporter (a .vrma written)
tests/VrmSomaRetarget.Tests/ xUnit tests: worked numbers, round trips, VRMA export, public-API snapshot, and GoldenDataset/ (7-fixture regression dataset)
fixtures/                    the home-made and public VRM 1.0 and 0.x characters with provenance records, licences and measured profiles
docs/                        ARCHITECTURE.md (layers, data flow, invariants and extension points), API.md (frozen 1.0 public API contract and SemVer stability policy), API-REFERENCE.md (generated XML-backed API reference with consumer snippets), TROUBLESHOOTING.md (all 81 diagnostic codes, common failure modes and known limits), RELEASING.md (SemVer versioning and release procedure), REPRODUCIBLE-VALIDATION.md (standard Unity and ONNX validation runbook), DESIGN.md, MATH.md (the specification), MATH-EVIDENCE.md (measurements, worked numbers and rest-pose tables), validation/ (cross-rig matrix, source-relative metrics, foot-contact solve and in-place mode, MotionBricks producer check and demo clips, penetration diagnostics, collision profile, Unity visual check, status audit), research/ (NVIDIA humanoid & SOMA ecosystem technical survey, Obi 7.2 collision architecture, skinned-mesh collision detection, collision proxy calibration, performance evaluation, character physics validation framework, profile contract, reuse audits, acceptance guard tiers, dynamic garment behaviour) and media/ (the README demo GIF, MP4 and poster)
tools/                       retarget-cli (the command-line tool), benchmarks (1–500 character CPU scaling & profiling suite; see tools/benchmarks/README.md), visual-clip-generator (the synthetic check clip, the authored walk demo clip, the MotionBricks demo clips and their prop specs), demo-clip-checks (the six geometric checks of the demo clips), unity-visual-check (the headless Unity project), gltf-validate (the Khronos glTF Validator over the committed .vrma files) and three-vrm-check (plays the .vrma files in three-vrm against the expected clip data)
unity/                       com.sangingeum.vrm-soma-retarget UPM package (precompiled netstandard2.1 plugins, Unity Runtime bridge, optional UniVRM 1.0 adapter, and Editor-only tooling; see unity/README.md)
```

## Documentation

| Document | Audience & contents |
| --- | --- |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Library layers, namespace dependencies, end-to-end data flow, coordinate/rest-pose invariants, and extension points |
| [docs/API.md](docs/API.md) | Frozen 1.0 public API inventory (149 types / 13 namespaces), SemVer stability promise, and snapshot update procedure |
| [docs/API-REFERENCE.md](docs/API-REFERENCE.md) | Generated type-by-type API reference with consumer usage snippets and XML documentation (`tools/generate-api-reference.py`) |
| [docs/TROUBLESHOOTING.md](docs/TROUBLESHOOTING.md) | Complete catalogue of all 81 `DiagnosticCodes`, common failure remedies, and known 1.0 limits |
| [docs/MIXAMO.md](docs/MIXAMO.md) | Mixamo source adapter conventions, 52-bone mapping, coordinate/unit/root-motion handling, and synthetic fixture note |
| [docs/BVH.md](docs/BVH.md) | BVH reader specification, intrinsic Euler degree convention, auto-detected naming/units, and fixture notes |
| [docs/CUSTOM-SKELETON-MAPPING.md](docs/CUSTOM-SKELETON-MAPPING.md) | Custom skeleton mapping (`custom-skeleton-mapping/1` JSON schema), validation rules, partial-rig absent joints, and adapter usage |
| [docs/RELEASING.md](docs/RELEASING.md) | Single-source SemVer versioning, release checklist, and NuGet packaging / publishing steps |
| [docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md) | Canonical local runbook for Unity 6000.7.0f1 + UniVRM and MotionBricks ONNX reproduction |
| [docs/validation/benchmarks.md](docs/validation/benchmarks.md) | Reproducible 1–500 character CPU retargeting, real-time update latency, allocation, and memory scaling record (`tools/benchmarks/`) |
| [docs/UNITY-COMPATIBILITY.md](docs/UNITY-COMPATIBILITY.md) | Tested-vs-expected compatibility matrix across Unity 6000.x, UniVRM versions, and Mono / IL2CPP |
| [unity/README.md](unity/README.md) | Unity Package Manager (UPM) installation, Runtime / Editor / optional UniVRM assembly isolation, and plugin sync |
| [docs/LICENSES.md](docs/LICENSES.md) | Complete licence and provenance audit of all fixtures, producer slices, demo media, and third-party dependencies |
| [docs/research/nvidia-humanoid-works.md](docs/research/nvidia-humanoid-works.md) | Technical survey of NVIDIA humanoid & SOMA works (SOMA-X, Kimodo, ARDY, MotionBricks, GEM-X, BONES-SEED, ProtoMotions, SOMA Retargeter, GR00T-WholeBodyControl), licence matrix, adoption decisions, and 6–12 month watchlist |
| [docs/DESIGN.md](docs/DESIGN.md) | Original v0.1 design document, ecosystem licence notes, and VRM ↔ SOMA mapping table |
| [docs/MATH.md](docs/MATH.md) / [docs/MATH-EVIDENCE.md](docs/MATH-EVIDENCE.md) | Normative mathematical specification, rest-pose tables, and worked measurements |

## Building

Requirements: .NET 10 SDK. No Unity. The library targets `netstandard2.1` (so it loads in
Unity's default Mono backend) and `net10.0`. On `netstandard2.1` it takes one third-party
dependency, `System.Text.Json`, because that API is not part of the .NET Standard 2.1 surface;
the `net10.0` build uses the framework's copy. No other runtime dependency is used.

```bash
dotnet build
dotnet test
```

## Validating the exported clips

The committed `.vrma` files are checked two ways, both run in CI with Node 22:

```bash
(cd tools/gltf-validate && npm ci && node validate.mjs)      # Khronos glTF Validator
(cd tools/three-vrm-check && npm ci && node check.mjs)       # three-vrm playback against the expected joint positions
```

The validator fails on any error or warning. The playback check plays every clip through
`@pixiv/three-vrm-animation`'s own VRM Animation importer and fails when the worst joint error
exceeds 1e-5 m. Both scripts find the files from their own location, so they run from any
directory.

## Validation coverage

CI (`.github/workflows/ci.yml`) runs five jobs on every push to `main` and every pull request:

- `build-and-test` — .NET 10.0.x: restore, Release build (`netstandard2.1` + `net10.0`), and the
  684-test suite (including the dual-TFM public-API contract, assembly-version coherence, README
  smoke, 7-fixture golden regression dataset, SIMD quaternion math, batch retargeting, caches, animation compression, and runtime playback / blending / crossfade / character profile tests).
- `validate-exports` — Node 22: the Khronos glTF Validator over every committed `.vrma` file, then
  three-vrm playback of every `.vrma`.
- `pack-and-nuget-smoke` — .NET 10.0.x: dual-TFM `dotnet pack` and `./tools/nuget-smoke.sh`
  (external console project referencing only the packed `.nupkg`), uploading the `.nupkg` artifact.
- `python-tool-tests` — Python 3.12 + `uv`: the 21 model-free unit tests in
  `tools/motionbricks-demo/test_generate.py`.
- `docs-and-release-hygiene` — Python 3.12: tracked relative Markdown link and anchor check
  (`tools/check-markdown-links.py`), SemVer / `CHANGELOG.md` consistency (`tools/release-check.sh --allow-branch`),
  and Unity project pin check (`tools/unity-repro.sh --check-only`).

Local-only (not in CI):

- the Unity 6000.7.0f1 + UniVRM 0.131.4 visual check (`tools/unity-visual-check/`), including the
  four scenarios and the scenario and demo renders;
- the Obi 7.2 skirt-cloth option — a paid package, not distributed with this repository (see
  [tools/unity-visual-check](tools/unity-visual-check/README.md#obi-cloth-local-not-distributed));
- the MotionBricks demo generator (`tools/motionbricks-demo/generate.py`) and the ONNX inference
  check (`docs/validation/motionbricks_check.py`, which needs `onnxruntime` and the model);
- the 1–500 character CPU scaling benchmark suite (`tools/benchmarks/`, local measurement record —
  CI compiles the tool but does not gate on timings).

## Performance

A standalone profiling harness ([`tools/benchmarks/`](tools/benchmarks/README.md)) measures
`BatchRetargeter.Transfer` (91-frame `soma_walk_demo` clip) and live `RuntimeClipPlayer.Sample`
→ `RuntimePoseBuffer` updates across `1 / 10 / 50 / 100 / 500` simultaneous VRM characters
(cycling all 7 committed fixtures, mean `48.86` joints/character).

Measured on a 12-vCPU Ubuntu 24.04 VM (`.NET 10.0.16` `Release`, AVX2 `Vector<float>.Count=8`;
**measurement record, not a CI pass/fail timing bar** — full tables and JSON in
[`docs/validation/benchmarks.md`](docs/validation/benchmarks.md)):

| Characters (`N`) | Batch par total (91 frames) | Batch par / char-frame | Rest cache / decode reuse | Live update seq mean (0 B/frame) | Live update par mean | Managed heap peak |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | `1.10 ms` | `12.09 µs` | `100%` / `0.00%` | `0.005 ms` | `0.004 ms` | `4.03 MB` |
| 10 | `2.38 ms` | `2.62 µs` | `100%` / `90.00%` | `0.042 ms` | `0.025 ms` | `11.28 MB` |
| 50 | `11.51 ms` | `2.53 µs` | `100%` / `98.00%` | `0.142 ms` | `0.044 ms` | `18.23 MB` |
| 100 | `18.33 ms` | `2.02 µs` | `100%` / `99.00%` | `0.281 ms` | `0.059 ms` | `32.39 MB` |
| 500 | `65.50 ms` | `1.44 µs` | `100%` / `99.80%` | `1.258 ms` | `0.824 ms` | `72.92 MB` |

```bash
dotnet run -c Release --project tools/benchmarks/Benchmarks.csproj
```

Reproducibility: a clean checkout with the .NET 10 SDK reproduces `dotnet test` and all five CI jobs
without Git LFS, without the ONNX model, without Unity and without Obi. Git LFS appears only in the
external provenance sources quoted for the MotionBricks ONNX model (NVlabs/motionbricks) and the
Kimodo sample (NVlabs/ProtoMotions), documented in
[docs/validation/motionbricks.md](docs/validation/motionbricks.md) and
[docs/validation/producers.md](docs/validation/producers.md). The committed producer slice
`fixtures/producers/motionbricks-pred-global-motions.npz` lets the decoder tests run without the
model. For reproducing the local-only Unity and ONNX validation layers (pinned versions, model
SHA-256, exact commands, expected outputs and runnable wrappers `tools/onnx-repro.sh` /
`tools/unity-repro.sh`), follow
[docs/REPRODUCIBLE-VALIDATION.md](docs/REPRODUCIBLE-VALIDATION.md). The full validation record is
in [docs/validation/status.md](docs/validation/status.md); [CONTRIBUTING.md](CONTRIBUTING.md)
lists the CI commands.

The library's foot-contact solve stays opt-in (`TransferClip.Transfer(clip, target)` passes no
options) and the generator applies it only with `--contact-ik` or `--contact-ik-inplace`. The
recorded per-clip default is `--contact-ik` for the walk demo (`source-clip-demo.json`) and the
`sit_on_floor` scenario clip, `--contact-ik-inplace` for the in-place walk fixture
(`source-clip-demo-inplace.json`), and IK off for the other demo and scenario clips
(`pose_puppet`, `moving_chair`, `parkour`, `parkour-repaired`, `stand_up`); the four bars and the
measured basis are in [docs/validation/foot-contact.md](docs/validation/foot-contact.md).
Since the 2026-12-29 media refresh the committed walk demo data and media
(`tools/unity-visual-check/Assets/VisualCheckDataDemo/` and `docs/media/demo-walk.*`) are the
`--contact-ik` render; the three MotionBricks demo clips stay IK off (`pose_puppet` and `parkour`
are rendered from `--floor-clamp` clip data; `moving_chair` stays unclamped). All four README demo
renders now also apply `--soma77` (SOMA-30 → SOMA-77 relaxed-hand expansion via Kimodo's
`relaxed_hands_rest_pose.npy` template, driving all 30 VRM finger bones by 6.34°–34.22°, mean
16.33°; see [docs/validation/unity-visual.md](docs/validation/unity-visual.md)).

The Unity sequence report (`sequence-report.json`) records per-character working-set and
allocation fields from T-001297 on — `workingSetStartBytes`, `workingSetEndBytes`,
`workingSetRiseBytes`, `peakWorkingSetBytes`, `unityAllocatedBytes`, `unityReservedBytes`,
`gcTotalMemoryBytes`; reports committed before that change lack them (definitions in
[tools/unity-visual-check](tools/unity-visual-check/README.md#memory-instrumentation-t-001297)).
Under the tiered acceptance guard, a solve-time outlier is repeated on a quiet host (no
concurrent disk scan, build or render) before it counts: only the repeated value is scored and
both numbers are recorded ([docs/research/acceptance-guard-tiers.md](docs/research/acceptance-guard-tiers.md)
section 2.5).

## Quick start

### Installation

The frozen public API surface and SemVer stability policy are documented in
[docs/API.md](docs/API.md). The library packs as a single dual-target NuGet package
(`netstandard2.1` + `net10.0`):

- **Once published to NuGet.org:**
  ```bash
  dotnet add package VrmSomaRetarget
  ```
- **From a local NuGet feed (available now):**
  ```bash
  dotnet pack src/VrmSomaRetarget -c Release -o artifacts/nupkg
  dotnet add package VrmSomaRetarget --source path/to/artifacts/nupkg
  ```
  Run `./tools/nuget-smoke.sh` to verify an isolated external console project referencing only the
  packed `.nupkg` end to end.
- **Direct project reference (source checkout):**
  ```xml
  <ProjectReference Include="path/to/src/VrmSomaRetarget/VrmSomaRetarget.csproj" />
  ```
- **Unity Package Manager (UPM, Unity 6000.0+):**
  Add `https://github.com/sangingeum/vrm-soma-retarget.git?path=/unity/com.sangingeum.vrm-soma-retarget`
  in Package Manager (or via local `file:` path). See [unity/README.md](unity/README.md) for the
  Runtime / Editor / optional UniVRM assembly layout.
### A SOMA pose on a VRM avatar, written as a VRMA clip

```csharp
using System.Numerics;
using VrmSomaRetarget.Canonical;
using VrmSomaRetarget.Retarget;
using VrmSomaRetarget.Soma;
using VrmSomaRetarget.Vrm;
using VrmSomaRetarget.Vrma;
```

For a sequence, wrap the frames in a `SomaClip` (poses at a frame rate, with optional contact
labels, phases and captures), transfer every frame with `TransferClip.Transfer(clip, vrm)` and
export the result with `VrmaExporter.Export(vrm, clipResult)`. The clip result keeps every
joint's quaternion sign continuous across frames and reports diagnostics once per clip, with
the first frame and occurrence count.

```csharp
// 1. Read a VRM avatar (1.0 or 0.x): the humanoid bone map and the rest pose become a canonical skeleton.
var avatar = VrmAdapter.ReadFile("fixtures/Seed-san/Seed-san.vrm");
Skeleton vrm = avatar.Skeleton!;                      // avatar.Diagnostics names what was missing

// 2. Take a SOMA 30-joint pose: 30 model-space positions and 30 model-space rotations
//    (6D in the motion format; SomaAdapter.FromRotation6D rebuilds one from 6D values).
var somaPose = new SomaPose(positions, globalRotations);
Pose soma = SomaAdapter.Decode(somaPose);

// 3. Retarget onto the avatar. Diagnostics name every joint that was interpolated (SOMA Neck2),
//    folded (SOMA Spine2 when the avatar has no upperChest) or dropped (a missing jaw, eyes or
//    finger bones).
RetargetResult retargeted = RetargetCore.Transfer(soma, SomaAdapter.Skeleton, vrm);

// 4. Write a VRM Animation 1.0 file that a VRM runtime can play.
byte[] vrma = VrmaExporter.Export(vrm, retargeted.Pose);
```

Read a `.vrma` back with `VrmaReader.Read(bytes)`. The reader converts every channel through
the full node chain from the file's node-local values to canonical locals, samples all channels
on one common time base (the sorted union of their key times), and supports `LINEAR`, `STEP` and
`CUBICSPLINE` interpolation; anything else is rejected with the error diagnostic
`VRMA_UNSUPPORTED_INTERPOLATION`. Quantify any conversion with
`ValidationMetrics.Compare(...)` — a round trip is reported as numbers in degrees and metres
against the pass bars of [docs/DESIGN.md](docs/DESIGN.md) section 4.5, never asserted identical.
`SourceRelativeMetrics` measures the target against the source across rigs instead (segment
direction error, planted-foot height and drift, lowest sole gap, body-relative hand position) —
the metrics that can see a uniformly wrong retarget; the measured report is
[docs/validation/source-metrics.md](docs/validation/source-metrics.md).

### From a MotionBricks tensor or a Kimodo NPZ file

Both motion producers become the same `SomaClip`, so the transfer and export path is identical:

```csharp
using VrmSomaRetarget.Producers;

// MotionBricks: pred_global_motions rows (4 * pred_num_tokens rows of 366 values) + pred_num_tokens.
var tensor = new SomaMotionBricksTensor(predGlobalMotions, rowCount, predNumTokens);
SomaMotionBricksDecodeResult decoded = SomaMotionBricksDecoder.Decode(tensor);
// 3 boundary rows are dropped at each end (14 tokens: 56 -> 50 frames), contacts are clamped
// to [0, 1] and thresholded into ContactLabelsPerFrame; decoded.ContactConfidences keeps them.
SomaClip clip = decoded.Clip!;

// Kimodo NPZ: global_rot_mats, posed_joints and foot_contacts; the 30 SOMA joints are taken
// by name from the 77-joint somaskel77 layout and decoded T-pose-relative.
KimodoNpzResult kimodo = KimodoNpzReader.ReadFile("motion.npz");
SomaClip kimodoClip = kimodo.Clip!;

// Either clip goes straight onto the avatar and into a .vrma.
var transfer = TransferClip.Transfer(kimodoClip, vrm);
byte[] vrmaBytes = VrmaExporter.Export(vrm, transfer);
```

An NPZ file is any NumPy archive of `.npy` arrays; `NpzArchive.ReadFile(path)` reads the arrays
(`pred_global_motions`, `pred_num_tokens`, ...) when you load a tensor from disk. Measured
results and the producer sources and licences are in
[docs/validation/producers.md](docs/validation/producers.md).

## Command line

The `retarget` tool runs the whole path from a producer output to a `.vrma` file and a JSON
report. From a clean checkout, with a fixture avatar and one of the producer fixtures:

```bash
dotnet run --project tools/retarget-cli -c Release -- fixtures/producers/kimodo-somaskel77.npz --avatar fixtures/humanis-default/humanis-default.vrm --out artifacts/kimodo.vrma --report artifacts/kimodo.report.json
```

Or build once and run the binary:

```bash
dotnet build -c Release
./tools/retarget-cli/bin/Release/net10.0/retarget fixtures/producers/kimodo-somaskel77.npz --avatar fixtures/humanis-default/humanis-default.vrm --out artifacts/kimodo.vrma --report artifacts/kimodo.report.json
```

The command shape is:

```
retarget <motion> --avatar a.vrm --out a.vrma --report r.json
         [--rest-reference producer|somax] [--convention absolute|tpose] [--soma77]
```

`<motion>` is detected from the file (and, inside an `.npz` archive, from the arrays it carries):

| File | Format | Frames in the fixture |
| --- | --- | --- |
| `.npz` with `pred_global_motions` and `pred_num_tokens` | MotionBricks `pred_global_motions` tensor (absolute rotations, 3-frame boundary trim) | 50 from 56 rows, 14 tokens |
| `.npz` with `global_rot_mats` | Kimodo `somaskel77` NPZ export (T-pose-relative rotations, `foot_contacts` labels) | 32 |
| `.json` | keyframe JSON clip (the `tools/visual-clip-generator` format) | 91 (`source-clip-demo.json`) |

The other two committed formats run the same way:

```bash
dotnet run --project tools/retarget-cli -c Release -- fixtures/producers/motionbricks-pred-global-motions.npz --avatar fixtures/Seed-san/Seed-san.vrm --out artifacts/motionbricks.vrma --report artifacts/motionbricks.report.json
dotnet run --project tools/retarget-cli -c Release -- tools/visual-clip-generator/source-clip-demo.json --avatar fixtures/Sendagaya_Shibu/Sendagaya_Shibu.vrm --out artifacts/walk.vrma --report artifacts/walk.report.json
```

Options:

- `--avatar <path>` — a VRM 1.0 or VRM 0.x avatar, read through `VrmAdapter`.
- `--out <path>` — the VRM Animation 1.0 file, written through `TransferClip` (sign-continuous quaternions) and `VrmaExporter`, and read back with `VrmaReader` before it is written.
- `--report <path>` — the JSON report: the source format and its details, the clip name, frames, frame rate, rotation convention and rest reference, the target skeleton name, joint count and height, the avatar diagnostics, the per-clip deduplicated transfer diagnostics (code, severity, message, joint, first frame, occurrence count), the source-relative metrics (segment direction error on every limb segment against the 6 degree bar, planted-foot height and drift, lowest sole gap, body-relative hand position), the options used and the exit code.
- `--rest-reference producer|somax` — the SOMA rest reference the source rotations are interpreted against: `producer` (default, the producer standard T-pose) or `somax` (SOMA-X v0.2.0).
- `--convention absolute|tpose` — how the source rotations are interpreted: `absolute` (the default for a MotionBricks tensor and a keyframe clip) or `tpose` (T-pose-relative deltas, the default for a Kimodo NPZ). Without the flag the source format's own convention and rest reference apply and the report records `format-default` as their source.
- `--soma77` — transfer through the 77-joint SOMA skeleton (`Soma77Adapter`): expands SOMA-30 clips with Kimodo's Apache-2.0 `relaxed_hands_rest_pose.npy` template (commit `e1c219c`) or reads a 77-joint Kimodo NPZ natively (`KimodoNpzResult.Clip77`), driving all 30 VRM finger bones directly instead of leaving hands flat at T-pose rest. Off by default, keeping the 30-joint path unchanged.

Exit code 0 on success; 1 on an argument error, a missing or unreadable file, or any error
diagnostic (a failed run still writes the report and writes no `.vrma`). `retarget --help` prints
the usage; [tools/retarget-cli/README.md](tools/retarget-cli/README.md) has the details.

## License

Apache-2.0 — see [LICENSE](LICENSE) and [NOTICE](NOTICE). Third-party fixture, producer-slice,
and demo-media licences (including the required VRM Public License 1.0 credit for the `Seed-san`
character depicted in the demo renders: *Seed-san by VirtualCast, Inc. —
https://vrm.dev/licenses/1.0/*) are audited in [docs/LICENSES.md](docs/LICENSES.md).

## Contributing

Contributions are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md). Bug reports, design feedback, new adapters, better contact handling and extra test characters are all useful.

New here? Read [docs/DESIGN.md](docs/DESIGN.md) first — it is the reference for the canonical humanoid model, the VRM ↔ SOMA mapping table and the phase plan — then look for a `good first issue`. Release history is tracked in [CHANGELOG.md](CHANGELOG.md), and the SemVer release procedure lives in [docs/RELEASING.md](docs/RELEASING.md).
