# Changelog

All notable changes to `vrm-soma-retarget` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). The single source of truth
for the version number is `<Version>` in [`Directory.Build.props`](Directory.Build.props).

> **Note on `0.1.0` milestone status (ACCEPTED & FROZEN, `2026-12-31`):** `0.1.0` is the
> accepted pre-1.0 milestone release whose **1.0 API candidate** surface (`149` public types across
> `13` namespaces, `83` diagnostic codes) is locked and verified by contract tests
> ([`docs/API.md`](docs/API.md), [`docs/validation/FINAL-REPORT.md`](docs/validation/FINAL-REPORT.md)),
> pending external downstream feedback. Following acceptance, this milestone is **frozen**: no new
> features or architectural changes; maintenance is restricted to critical bug fixes, documentation
> corrections, and dependency or security updates. Full SemVer `1.x` backwards-compatibility
> guarantees take effect once `1.0.0` is tagged after downstream host integration validation.

## [Unreleased]

- Recorded final acceptance evidence and milestone freeze policy in
  [`docs/validation/FINAL-REPORT.md`](docs/validation/FINAL-REPORT.md),
  [`docs/ROADMAP.md`](docs/ROADMAP.md), and [`CHANGELOG.md`](CHANGELOG.md).
- Updated [`tools/release-check.sh`](tools/release-check.sh) so post-release maintenance commits on
  `main` where an existing release tag is an ancestor of `HEAD` pass unless `--require-tag` is
  specified.

## [0.1.0] - 2026-12-31

Complete `0.1.0` milestone release covering core retargeting, release hardening, Unity runtime
integration, advanced retargeting quality passes, universal skeleton adapters, multi-character
scalability, five rendered demos, and full validation documentation.

### Added

#### Release Hardening & Packaging
- **1.0 API Candidate & Contract Tests:** Machine-verified signature snapshot
  (`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`, `149` public types across `13` namespaces,
  `83` `DiagnosticCodes`), dual-TFM parity tests (`netstandard2.1` + `net10.0`), README Quick Start
  consumer tests, and [`docs/API.md`](docs/API.md) / [`docs/API-REFERENCE.md`](docs/API-REFERENCE.md)
  (XML-backed generated reference).
- **Semantic Versioning & Release Tooling:** Single-source `<Version>` in
  [`Directory.Build.props`](Directory.Build.props), dual-TFM assembly metadata tests
  (`AssemblyVersionTests`), [`docs/RELEASING.md`](docs/RELEASING.md), and
  [`tools/release-check.sh`](tools/release-check.sh).
- **Dual-TFM NuGet Packaging & External Consumer Smoke:** Complete package metadata in
  `src/VrmSomaRetarget/VrmSomaRetarget.csproj` packing both `netstandard2.1` and `net10.0` with
  deterministic portable PDB paths (`ContinuousIntegrationBuild` + `PathMap`), XML docs, README,
  and licence; verified by [`tools/nuget-smoke.sh`](tools/nuget-smoke.sh) in an isolated external
  console project.
- **5-Job CI Pipeline & Reproducible Local Validation:** `.github/workflows/ci.yml` runs
  `build-and-test` (`693` `.NET` tests), `validate-exports` (Khronos `gltf-validate` `6/6` +
  `three-vrm-check` `6/6`), `pack-and-nuget-smoke`, `python-tool-tests` (`25` unit tests), and
  `docs-and-release-hygiene` (`tools/check-markdown-links.py`, `release-check.sh`,
  `unity-repro.sh --check-only`). Canonical local runbook in
  [`docs/REPRODUCIBLE-VALIDATION.md`](docs/REPRODUCIBLE-VALIDATION.md) with
  `tools/unity-repro.sh` and `tools/onnx-repro.sh`.
- **7-Fixture Golden Regression Dataset & Audits:** Pinned human-readable golden regression dataset
  covering all 7 VRM fixtures, canonical rest poses, retargets, `.vrma` readbacks, 42 cross-rig
  pairs, and producer decodes (`tests/VrmSomaRetarget.Tests/GoldenDataset/soma-to-vrm.json`,
  `GoldenDatasetTests`); full licence/provenance audit ([`docs/LICENSES.md`](docs/LICENSES.md),
  archived `fixtures/VRM-Public-License-1.0.txt`); Unity compatibility matrix
  ([`docs/UNITY-COMPATIBILITY.md`](docs/UNITY-COMPATIBILITY.md)); troubleshooting catalogue of all
  83 diagnostic codes ([`docs/TROUBLESHOOTING.md`](docs/TROUBLESHOOTING.md)).

#### Core Retargeting, Canonical Model & Export
- **Canonical Humanoid & Adapters:** 61-joint `HumanoidJoint` vocabulary, `SkeletonDefinition`,
  `Skeleton`, `Pose`, `Mat3`, `QuaternionMath`, `QuaternionSignContinuity`, `Diagnostic` /
  `ClipDiagnostic` / `DiagnosticCodes`; `VrmAdapter` (VRM 1.0 and 0.x GLB reader with 0.x migration
  and > 10° rest-pose normalization), `VrmaReader` (`LINEAR`/`STEP`/`CUBICSPLINE`), `VrmaExporter`,
  `SomaAdapter` (SOMA-30, `ProducerTpose` & `SomaXv020` rest refs, `Absolute` & `TposeRelative`),
  and `Soma77Adapter` (SOMA-30 → SOMA-77 relaxed-hand template expansion and native 30-bone VRM
  finger retargeting).
- **Motion Producer Readers:** Zero-dependency `NpzArchive`/`NpyArray`, `SomaMotionBricksDecoder`
  (366-float `pred_global_motions` with 3-frame boundary trim, contact clamping, endpoint guide
  correction), `KimodoNpzReader` (`somaskel77` `Clip77` and 30-joint `Clip`), and keyframe JSON
  `SourceClip`.
- **Validation & CLI:** `ValidationMetrics`, `SourceRelativeMetrics`, `Contact`,
  `BodyMeshLayerAccounting`, `CollisionProfileDocument`/`CollisionProfileFitter`, and
  `tools/retarget-cli`.

#### Unity Runtime Integration (UPM Package)
- **UPM Package (`unity/com.sangingeum.vrm-soma-retarget`):** Precompiled `netstandard2.1` plugins
  with clean `VrmSomaRetarget.Unity.Runtime`, optional `VrmSomaRetarget.Unity.UniVrm`
  (`versionDefines`), and `VrmSomaRetarget.Unity.Editor` assembly isolation
  ([`unity/README.md`](unity/README.md)), verified headless in Unity `6000.7.0f1`.
- **Direct Runtime Animation API:** Zero-allocation `RuntimePoseBuffer`, `RuntimeClipPlayer`
  (direct `SomaClip` / `Soma77Clip` / `CompressedClip` playback without `.vrma` files, looping,
  clamping, speed scaling), weighted pose blending, `RuntimeClipCrossfader`,
  `CharacterRetargetProfile` / `CharacterRetargetConfig` (per-character cached rest poses and
  settings), `RuntimeDiagnosticsCollector` (missing bone, invalid pose, retarget warning, contact
  failure), `UnityCharacterProfile`, and `SomaClipPlayerBehaviour`.
- **Unity Humanoid Adapter & Opt-In Unity Job System:** Bidirectional `UnityHumanoidAdapter` /
  `UnityHumanoidRig` (`HumanBodyBones` ↔ `HumanoidJoint` with left/right-handed coordinate bridge)
  and opt-in pure-C# `IJobParallelFor` / `IJob` multi-character sampling (`UnityJobPoseSampler`,
  zero `com.unity.collections` / `com.unity.burst` dependency).

#### Advanced Retargeting Quality Passes (All Opt-In)
- **Foot-Contact Solve, Floor Clamp & Locomotion Stabilization (`FootContactSolver`, `ContactIkOptions`):**
  Planted-foot two-bone leg IK, in-place ground-frame mode (`InPlace`), sole-plane floor clamp
  (`FloorClamp`), and walk/run/landing stabilization (`ContactIkOptions.Stabilized` preset, foot
  roll, reach guard, gap merging, smooth ramps).
- **Hand-Contact IK & Two-Hand Coordination (`HandContactSolver`, `HandContactOptions`, `HandContactTarget`, `TwoHandConstraint`):**
  Analytic two-bone arm IK with elbow pole control, hand rotation/surface-normal alignment,
  rigid-span two-hand carry distribution, optional clavicle allowance, and reach clamping
  diagnostics.
- **Anatomical Joint Limits (`JointLimitSolver`, `JointLimitOptions`):** Rest-relative swing-twist
  clamping across 21 core humanoid joints (hinge flexion + cone/twist bounds).
- **Contact-Safe Temporal Motion Smoothing (`MotionSmoother`, `MotionSmoothingOptions`):**
  Zero-phase clip and causal zero-allocation live low-pass quaternion/root filtering that protects
  planted feet and solved hands on contact frames.
- **Contact-Aware Constraint Blending (`ContactBlender`, `ContactBlendOptions`):** Per-chain
  slerp/lerp blending with `Linear` / `SmoothStep` / `Cosine` onset/release ramps and optional
  confidence signals.
- **Body Orientation Coordination (`BodyOrientationCoordinator`, `BodyOrientationOptions`):**
  Axial spine twist distribution and pelvis-to-chest yaw alignment preserving upper-body facing.
- **Body–Environment Collision Awareness (`CollisionAwarenessSolver`, `CollisionAwarenessOptions`, `EnvironmentObstacle`):**
  Closed-primitive plane/box/capsule obstacle avoidance with floor-contact cooperation and residual
  diagnostics.

#### Universal Skeleton Support
- **Mixamo Source Adapter (`VrmSomaRetarget.Mixamo`):** 52-bone `mixamorig:*` mapping, unit and
  coordinate-space conversion, non-identity rest frames, A-pose normalization, root-motion modes,
  and synthetic Apache-2.0 fixture ([`docs/MIXAMO.md`](docs/MIXAMO.md)).
- **BVH Reader (`VrmSomaRetarget.Bvh`):** Full `HIERARCHY`/`MOTION` parser, intrinsic Euler degree
  composition, Standard & SOMA/Kimodo auto-detection, and synthetic/Kimodo BVH tests
  ([`docs/BVH.md`](docs/BVH.md)).
- **Custom Skeleton Mapping, Manual Override & Automatic Bone Mapping (`VrmSomaRetarget.Custom`, `Mapping`):**
  Versioned JSON `CustomSkeletonMapping` (`custom-skeleton-mapping/1`), `BoneMappingOverride`
  (`bone-mapping-override/1`) wired across all adapters, and confidence-scored `AutoBoneMapper`
  with ambiguity/missing diagnostics
  ([`docs/CUSTOM-SKELETON-MAPPING.md`](docs/CUSTOM-SKELETON-MAPPING.md)).

#### Scalability, Performance & Research
- **Batch Retargeting (`BatchRetargeter`):** Multi-character batch transfer with shared source
  decoding, rest-cache reuse, and optional `Parallel.For` determinism.
- **Portable SIMD Kernels (`SimdQuaternionMath`):** Zero-allocation wide `Vector<float>` Chebyshev
  minimax `SlerpBatch` (`<= 1.23e-5°`) and 128-bit AoS SIMD quaternion/vector kernels with scalar
  fallback across `netstandard2.1` + `net10.0`.
- **1–500 Character Benchmark Suite (`tools/benchmarks/`, [`docs/validation/benchmarks.md`](docs/validation/benchmarks.md)):**
  Reproducible profiling harness measuring batch throughput (`1.44 µs/char-frame` at `N=500`),
  zero-allocation live update latency (`1.26 ms` seq / `0.82 ms` par at `N=500`), cache hit rates,
  and memory (`72.92 MB` managed heap at `N=500`).
- **Opt-In Caches (`SkeletonCache`, `RestPoseCache`, `PoseCache`):** Thread-safe SHA-256 LRU
  skeleton cache, leak-free `ConditionalWeakTable` rest-pose cache, and memory-bounded pose cache.
- **Opt-In Animation Compression (`AnimationCompressor`, `CompressedClip`, `CompressionOptions`):**
  Smallest-three quaternion quantization, root quantization, constant-track collapsing,
  Douglas–Peucker keyframe reduction (`max angular error <= bound`), `VSMC` v1 binary format, and
  zero-allocation direct compressed playback (`14.96×` at `0.0995°` on `soma_walk_demo`).
- **NVIDIA Humanoid Ecosystem Technical Survey ([`docs/research/nvidia-humanoid-works.md`](docs/research/nvidia-humanoid-works.md)):**
  Architecture, licence, and adoption analysis of `SOMA-X`, `Kimodo`, `MotionBricks`, `ARDY`,
  `GEM-X`, `BONES-SEED`, `ProtoMotions`, `soma-retargeter`, and `GR00T-WholeBodyControl` with a
  6–12 month watchlist.
- **Five Rendered Demos & Final Release Docs:**
  - Authored and re-rendered `walk` (`91` f), `pose_puppet` (`365` f), `moving_chair` (`293` f,
    pre-sit look-at-chair A & B), `parkour` (`394` f, 0 vault-box centreline hits on all 3 VRM
    characters), and the new 10-step `dynamic` multi-action showcase (`257` f, 360° heading tour,
    0 prop hits on all 4 subjects), with per-demo validation pages
    (`docs/validation/{walk,pose-puppet,moving-chair,parkour,dynamic}.md`).
  - Added final milestone documentation: [`docs/DEMOS.md`](docs/DEMOS.md),
    [`docs/validation/REPORT.md`](docs/validation/REPORT.md), and
    [`docs/ROADMAP.md`](docs/ROADMAP.md).

### Changed

- Streamlined `README.md` for first-time visitors (summary, walk GIF, install, concise quick start,
  and links to [`docs/DEMOS.md`](docs/DEMOS.md), [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md),
  and [`docs/validation/REPORT.md`](docs/validation/REPORT.md)) with verified counts (`149` types,
  `83` diagnostic codes, `693` `.NET` tests, `25` Python tests).
- Closed all six Obi skirt-cloth collision-geometry candidate families as rejected under the
  ratified tiered acceptance guard (production Unity visual harness keeps the 11 capsules with
  `-vcCollisionProfile off`).

### Fixed

- Configured `ContinuousIntegrationBuild` and `PathMap` in `VrmSomaRetarget.csproj` so shipped
  Unity plugin DLLs and NuGet assemblies emit portable `/_/` PDB paths with no local host paths.
- Hardened `BvhReader.Parse` with an iterative (non-recursive) hierarchy parser and explicit caps
  (`MaxFrameCount = 1,000,000` -> `BVH_FRAME_COUNT_EXCEEDED`, `MaxHierarchyDepth = 256` ->
  `BVH_HIERARCHY_DEPTH_EXCEEDED`) plus `SourceClip` frame-count bounds to prevent OOM and stack
  overflow on malformed inputs.
- Validated GLB JSON chunks as strict UTF-8 in `GlbFile.ParseJson` so invalid UTF-8 bytes in
  `.vrma` or `.vrm` files consistently return `GLB_INVALID_CONTAINER` diagnostics instead of
  throwing `InvalidOperationException`.
- Hardened input validation and solver boundaries across `.vrma` channels, exporter sample rates,
  partial-leg `FootContactSolver`, non-finite contacts/guides, duplicate VRM `humanBones`, and GLB
  chunk/cycle checks.
- Fixed `pose_puppet` stand-up floor-clamp thigh drift (6° thigh-direction guard) and `parkour`
  vault leg-box clipping (refined `vault_plant`/`vault_apex` poses achieving `0` prop-centreline
  hits across all three VRM characters).
