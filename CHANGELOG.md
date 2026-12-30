# Changelog

All notable changes to `vrm-soma-retarget` are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html). The single source of truth
for the version number is `<Version>` in [`Directory.Build.props`](Directory.Build.props).

> **Note on pre-1.0 status:** `0.1.0` records the pre-1.0 baseline whose 1.0 public API surface is
> frozen and enforced by contract tests ([`docs/API.md`](docs/API.md)). The full SemVer 1.x
> backwards-compatibility promise takes effect once `1.0.0` is tagged after the remaining Phase 0
> release-hardening steps (NuGet packaging, CI release checks, and release documentation).

## [Unreleased]

### Changed

- **Refined `parkour` vault leg clearance and `moving_chair` look-at-chair authored poses:**
  - `parkour` (`tools/motionbricks-demo/generate.py`, `394` f, `--floor-clamp --soma77`, VRM spring-bone skirt, `-vcDistance 6.2`): kept the duck-stride under the bar (`frames 0..247`) unchanged while refining `vault_plant` (`y = 0.175 m`, wrists at `z = 5.44 m` behind the box centre, `tokens=(8,9,10)`) and `vault_apex` (`y = 0.54 m`, tighter high tuck `122°/154°`, lifting push-off arms, `early = 0`, `tokens=(8,9)`), cutting vault-box centreline collisions to **0 across all three VRM characters** (`21/18/19 -> 0/0/0`, enforced in `DemoClipPropsTests`) and **0 leg hits on SOMA** (`hand on vault: PASS 6`), dropping air ratios `4.48–4.92× -> 2.88–3.29×`, and keeping all three characters inside the `2%` viewport margin (`minViewportMargin >= 0.0350`).
  - `moving_chair` (`tools/motionbricks-demo/generate.py`, `293` f, `--soma77` unclamped, Obi 7.2 cloth): added dedicated pre-sit look-at-chair poses (`look_chair`, `lean_look`, `stand_at_b_look`, `lean_look_b`, keeping `lean`/`sit_b` untouched so `dynamic.json` stays bit-identical) so characters glance back over the right shoulder and downward (`~71–77°` relative yaw, `24–31°` pitch down) at both Chair A and Chair B before sitting; all four subjects pass `centreline` (`0` hits), `air time` (`none`, clearing `Sakurada_Fumiriya` `3.32× -> none`), and `step boundary` (`79.0–94.5%`), `hips early` improved across all four subjects (`10/11/11/13 -> 7/10/9/10`), and Obi chair-seat prop overlaps dropped 83% (`5,228 -> 905`, worst `2.73 -> 1.03 cm`).
  - Refreshed `docs/validation/unity-visual/motionbricks-{parkour,moving-chair}.{gif,sequence-report.json}`, `docs/validation/{parkour,moving-chair,motionbricks-demos,unity-visual,foot-contact,source-metrics}.md`, `docs/REPRODUCIBLE-VALIDATION.md`, `tools/unity-repro.sh`, `tools/unity-visual-check/README.md`, `README.md`, `DemoClipPropsTests.cs`, and `tools/motionbricks-demo/test_generate.py` (`25` Python tests).
- **Re-authored all four demo target-pose sets, regenerated clips, refreshed README media, and added per-demo validation records:**
  - `walk` (`tools/visual-clip-generator/DemoClip.cs`, 91 f, `source-clip-demo.json` + `source-clip-demo-inplace.json` + `VisualCheckDataDemo`): added clavicle protraction/counter-rotation, phase-lagged `25°` arm swing with `3°` skirt clearance, asymmetric elbow flexion (`11°..34°`), relaxed wrists, counter-rotating torso roll/yaw, and stabilized head while preserving `0.80 m/s` stance velocity and all four foot-contact bars on all seven fixtures (`0` Unity failures, Obi `> 1 cm` overlaps `19 -> 7`, body-mesh skin-inside `375 -> 158`, `0` arm/skirt crossings).
  - `pose_puppet` (`tools/motionbricks-demo/generate.py`, 365 f, `--floor-clamp --soma77`): grounded `knees_up`/`sit_floor`/`recline` (`y = -0.840 m`), asymmetric skirt-clear floor sit, engaged propped recline, relaxed supine lie (`y = -0.870 m`), and crane one-leg balance; `Sakurada_Fumiriya` air cleared (`10.71x -> none`), all four step-boundary bars pass (`80.4–87.6%`), and Obi cloth improved across every metric (proxy overlaps `84 -> 22`, `0 > 1 cm`, arm overlaps `25 -> 0`, prop free overlaps `745 -> 37`, max stretch `12.22x -> 3.57x`, `meshMinY` `25–31%` shallower).
  - `moving_chair` (`tools/motionbricks-demo/generate.py`, 276 f, `--soma77` unclamped): distinct asymmetric Chair A (`sit`) vs Chair B (`sit_b`) postures and leg-clearing `stand_at_a` (`z = 0.21 m`) + `side_step` (`(0.48, 0.24) m`, `14°`), cutting prop-centreline hits to **0 across all four subjects**, clearing `humanis-default` air (`3.01x -> none`), and raising all step boundaries (`82.3–92.9%`).
  - `parkour` (`tools/motionbricks-demo/generate.py`, 422 f, `--floor-clamp --soma77`, VRM spring-bone skirt): deep staggered `duck` (`headY = 1.075 m`), `30%` sprint-lean run-up windows, two-phase kong vault (`vault_plant` hands calibrated to `0.80 m` box top + `vault_clear` high-tuck apex at `1.43 m`), crouched landing absorption, and poised finish stand; vault-box centreline hits cut up to `36%` (`28 -> 18` SOMA), air ratio nearly halved (`7.78–8.95x / Infinityx -> 4.48–4.92x`), and `Seed-san` foot dip cleared (`1.7 -> 1.0 cm`).
  - Refreshed all seven README media files (`docs/media/demo-walk.{gif,mp4,poster.png}`, `demo-walk-single.gif`, `docs/validation/unity-visual/motionbricks-{pose-puppet,moving-chair,parkour}.gif`), three sequence reports, golden dataset (`tests/VrmSomaRetarget.Tests/GoldenDataset/soma-to-vrm.json`), `docs/validation/{foot-contact,source-metrics,motionbricks-demos,unity-visual,status}.md`, and `docs/REPRODUCIBLE-VALIDATION.md`.

### Added

- **Dynamic multi-action MotionBricks demo showcase (`dynamic`):** Added a new 10-step, 257-frame
  (8.57 s at 30 fps) continuous MotionBricks showcase clip in `tools/motionbricks-demo/generate.py`
  (`tools/visual-clip-generator/demo-clips/dynamic.json` + `dynamic.props.json`) chaining
  sprint-lean approach, deep pre-jump coil crouch, explosive tuck jump cleanly over a `0.36 m`
  hurdle, diagonal landing lunge balance catch, 180° pivot spin, floor-level hero kneel, curved
  recovery sweep around the hurdle, and angled seated rest on a stage bench — a full 360° heading
  tour with **0 prop-centreline collisions across all four subjects** (enforced in
  `DemoClipPropsTests`), SOMA ballistic air time (`1.18× <= 1.20×`), `--floor-clamp --soma77` sole
  depth `<= 0.08 mm` (`0` knee hyper-extension, `FloorClampTests`), and `0` Unity sequence failures
  on `humanis-default` (`3` total across 3 characters, `0` magenta pixels). Committed 1080p→GIF
  media (`docs/media/motionbricks-dynamic.gif`), sequence report
  (`docs/validation/unity-visual/motionbricks-dynamic.sequence-report.json`), per-demo validation
  record (`docs/validation/dynamic.md`), unit tests (`688` `.NET`, `24` Python), and
  `tools/unity-repro.sh --mode dynamic` / `tools/onnx-repro.sh` support.
- **Per-demo validation records:** Created `docs/validation/walk.md`, `docs/validation/pose-puppet.md`, `docs/validation/moving-chair.md`, and `docs/validation/parkour.md` documenting authored pose intent, generation/render parameters, before/after geometric/foot-contact/Unity metrics, honest pass/fail analysis, and media links.

- **NVIDIA humanoid & SOMA ecosystem technical survey (`docs/research/nvidia-humanoid-works.md`):**
  Completed the evidence-backed survey covering `NVlabs/SOMA-X`, `nv-tlabs/kimodo`,
  `NVlabs/motionbricks`, `nv-tlabs/ardy`, `NVlabs/GEM-X`, `bones-studio/seed` (BONES-SEED),
  `NVlabs/ProtoMotions`, `NVIDIA/soma-retargeter`, `NVlabs/GR00T-WholeBodyControl` (GEAR-SONIC),
  and `IsaacLab`/`HOVER` — documenting per-project architectures, skeletons (`somaskel77`), data
  formats, code/weights/data commercial-use licences, VRM/SOMA compatibility, replace-vs-complement
  analysis (confirming the Canonical Humanoid, Retarget Core, quality passes, compression, and
  Unity Runtime stay untouched), adoption decisions, and a prioritized 6–12 month watchlist.
  Linked from `README.md`, `docs/ARCHITECTURE.md`, and `docs/validation/status.md`.
- **Opt-in animation compression (`VrmSomaRetarget.Retarget.AnimationCompressor`, `CompressedClip`, `CompressionOptions`, `CompressionStatistics`):** Added deterministic, error-bounded animation compression using smallest-three quaternion quantization (`8..16` bits/component, auto-promoted up to exact float32 when required to meet tight clip or per-joint bounds), bounding-box root-translation quantization, constant-track collapsing, iterative Douglas–Peucker keyframe reduction evaluated directly against quantized endpoints, deterministic `VSMC` v1 binary serialization (`ToBytes` / `FromBytes`), and zero-allocation direct compressed playback via `RuntimeClipPlayer.FromCompressedClip` (plus `RuntimeClipPlayer.FromPoses`; `149` public types across `13` namespaces; updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.16, `docs/ARCHITECTURE.md`, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/UNITY-COMPATIBILITY.md`, `unity/README.md`, `README.md`, and synced UPM plugin). Verified in `.NET` xUnit (`AnimationCompressionTests`, `684` tests total; measurements, not ratio bars): on `soma_walk_demo` → `humanis-default` (`91 × 54`, `79,716 B` uncompressed, `129.78 bits/joint/frame`): `Compact` `2,963 B` (`26.90×`, `4.82 bits/joint/frame`, `maxAng=0.3489° <= 0.35°`, `maxRoot=1.781 mm`), `Default` `5,327 B` (`14.96×`, `8.67 bits/joint/frame`, `maxAng=0.0995° <= 0.10°`, `maxRoot=0.985 mm`), `HighPrecision` `10,954 B` (`7.28×`, `17.83 bits/joint/frame`, `maxAng=0.0099° <= 0.01°`, `maxRoot=0.198 mm`); on `soma_walk_demo` → `Seed-san` (`91 × 51`, `75,348 B`): `Default` `5,190 B` (`14.52×`, `129.88 -> 8.95 bits/joint/frame`, `maxAng=0.0995°`); on MotionBricks producer slice → `humanis-default` (`50 × 54`, `43,800 B`, `0` constant tracks): `Default` `13,819 B` (`3.17×`, `40.95 bits/joint/frame`, `maxAng=0.0999°`), `Compact` `5,700 B` (`7.68×`, `16.89 bits/joint/frame`, `maxAng=0.3500°`); direct `RuntimeClipPlayer.FromCompressedClip` matches decompressed playback within `9.53e-6°` / `4.92e-7 m` with `0 B` steady-state heap allocations.
- **Opt-in Unity Job System integration (`VrmSomaRetarget.Unity` UPM Runtime):** Added pure-C#
  Unity Job System multi-character pose sampling and FK evaluation (`UnityJobPoseSampler`,
  `SamplePoseParallelJob : IJobParallelFor`, `SampleSinglePoseJob : IJob`,
  `RetargetJobCharacterInput`, `RetargetJobClipDescriptor`, and zero-alloc
  `HumanoidBoneBinding.ApplyCanonicalWorldDeltas`) inside `unity/com.sangingeum.vrm-soma-retarget/Runtime/`
  while keeping `src/VrmSomaRetarget` engine-agnostic (`145` public types / `13` namespaces
  unchanged). Uses only `Unity.Jobs` and `Unity.Collections.NativeArray<T>` built into
  `UnityEngine.CoreModule` (no `com.unity.collections`, no `com.unity.burst`, no UniVRM
  dependency; `UnityJobPoseSampler.IsBurstCompiled == false`; managed `RuntimeClipPlayer` /
  `SomaClipPlayerBehaviour` remains the default). Verified headlessly in Unity `6000.7.0f1` via
  `VrmSomaRetargetMenu.VerifyJobSystem` (32 characters × 19 joints, 10 timed ticks, 0 CS errors,
  0 `NativeArray` leaks): `maxLocalDeg=1.58e-15`, `maxDeltaDeg=7.95e-16`, `maxPosErrM=6.66e-8 m`,
  `maxRootErrM=0.00 m`, `singleIJobMaxDeg=1.13e-15`, `transformDiffDeg=0.00 deg`,
  `appliedBones=19`, `burst=False`, `jobTickMs=0.190` / `seqTickMs=0.216` (`uniVrmAdapter=absent`,
  minimal manifest without `com.unity.collections`/`com.unity.burst`/`com.vrmc.vrm`) and
  `jobTickMs=0.387` / `seqTickMs=0.218` (`uniVrmAdapter=loaded`, UniVRM `v0.131.4`). Updated
  `unity/README.md`, `docs/UNITY-COMPATIBILITY.md`, `docs/ARCHITECTURE.md`, and `README.md`.
- **Skeleton, rest-pose, and pose caches (`VrmSomaRetarget.Retarget`):** Added caller-owned,
  opt-in, thread-safe caching (`SkeletonCache`, `RestPoseCache`, `CachedRestPoseData`, `PoseCache`,
  `CacheStatistics`; 145 public types across 13 namespaces; updated `PublicApi.snapshot.txt`,
  `docs/API.md`, `docs/API-REFERENCE.md`, `docs/ARCHITECTURE.md`, `docs/UNITY-COMPATIBILITY.md`,
  `unity/README.md`, `README.md`, and synced UPM plugin):
  - `SkeletonCache`: bounded-LRU (`MaxEntries`) cache for VRM file/byte loads (keyed by canonical
    path + streaming SHA-256 content hash + `BoneMappingOverride`, auto-invalidating when file
    bytes or overrides change) and explicit-key `Skeleton` factories (`Invalidate`, `InvalidateVrmFile`, `Clear`).
  - `RestPoseCache`: leak-free `ConditionalWeakTable<Skeleton, CachedRestPoseData>` engine-agnostic
    cache for precomputed rest poses (with `JointPositions`), `BoneLengths`, `HipHeight`, and
    `Height`, plus optional bounded-LRU named entries.
  - `PoseCache`: bounded-LRU (`MaxEntries` + `MaxEstimatedBytes`, default `1024` / `16 MiB`)
    memoization for exact-bit `GetOrTransfer` and quantized `GetOrSample` / `SampleInto`.
  Verified in `.NET` xUnit (`RetargetCacheTests`, 669 tests total; cold vs cached measurements on
  12-vCPU VM, not timing bars): `SkeletonCache` (15 VRM loads) `213.83 ms -> 106.80 ms` (`2.00x`,
  `93.3%` hit rate), `RestPoseCache` (10,000 queries) `98.53 ms -> 0.64 ms` (`153.95x`, `99.93%`
  hit rate), `PoseCache` (5,000 transfers / 70 unique) `262.84 ms -> 8.65 ms` (`30.39x`, `98.60%`
  hit rate, `172.0 KB` est.).
- **1–500 character benchmark & profiling suite (`tools/benchmarks/`):** Added a standalone,
  reproducible .NET 10 profiling tool (`tools/benchmarks/Benchmarks.csproj`, `Program.cs`,
  `README.md`; compiled by `dotnet build` in CI, never run as a CI timing gate) measuring
  `1 / 10 / 50 / 100 / 500` simultaneous VRM characters (cycling all 7 committed fixtures, mean
  `48.86` joints/character, 91-frame `soma_walk_demo` clip) for batch retargeting time/frame,
  allocations/frame, peak managed heap & OS RSS memory, rest-pose cache hit rate & source-decode
  reuse, CPU utilization, and real-time animation update latency (`RuntimeClipPlayer.Sample` →
  `RuntimePoseBuffer`). Committed the measured baseline record in
  [`docs/validation/benchmarks.md`](docs/validation/benchmarks.md) and
  [`docs/validation/benchmarks-results.json`](docs/validation/benchmarks-results.json) (12-vCPU
  Ubuntu 24.04 VM, `.NET 10.0.16` Release, AVX2 `Vector<float>.Count=8`, measurement-only):
  at `N=500`, parallel `BatchRetargeter.Transfer` completes 45,500 character-frames in `65.50 ms`
  (`0.720 ms/clip-frame`, `1.44 µs/char-frame`, `100.0%` rest cache hit, `99.80%` decode reuse,
  `44.7%` CPU util); live animation updates average `1.258 ms/tick` sequentially (`0` B/frame)
  and `0.824 ms/tick` in parallel (`0.989 ms` P95) at `72.92 MB` managed heap peak (`174.0 MB`
  OS peak RSS). Updated `README.md`, `docs/REPRODUCIBLE-VALIDATION.md`, `docs/ARCHITECTURE.md`,
  and `docs/research/performance-evaluation.md`. No public library API changes (140 types / 13
  namespaces unchanged).
- **Portable SIMD quaternion & vector operations (`VrmSomaRetarget.Canonical.SimdQuaternionMath`):**
  Added portable, zero-allocation SIMD batch quaternion and vector kernels (`SimdQuaternionMath`:
  `IsHardwareAccelerated`, `SimdWidth`, `NormalizeBatch`, `MultiplyBatch`, `DeltaBatch`,
  `RelativeBatch`, `SlerpBatch`, `RotateBatch`, `AlignSignBatch`; 140 public types across 13
  namespaces; updated `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`,
  `docs/ARCHITECTURE.md`, `docs/UNITY-COMPATIBILITY.md`, `unity/README.md`, `README.md`, and
  synced UPM plugin). Works identically on `netstandard2.1` and `net10.0` with zero new
  dependencies and automatic scalar fallback: `SlerpBatch` uses wide `Vector<float>` SoA SIMD
  (8-wide AVX2 / 4-wide SSE2-NEON) with a cancellation-free `2 * asin(|a - b| / 2)` Chebyshev
  minimax formulation (max angular error `1.231e-5 deg` across `0°..180°` vs double-precision
  scalar `QuaternionMath.Slerp`), while lightweight 4-float operations use 128-bit AoS
  `Quaternion`/`Vector3` intrinsics. Also eliminated measured CPU hot spots in `RetargetCore`
  (thread-safe `ConditionalWeakTable` per-rig-pair structural plan cache, `stackalloc` scratch
  spans, rotation-only `Skeleton.WorldRotationsInto`, in-place `Skeleton.ForwardKinematicsInto`)
  and wired `SimdQuaternionMath.SlerpBatch` / `NormalizeBatch` into `RuntimePoseBuffer` while
  preserving 0-ULP bit-exact parity across the entire 7-fixture golden dataset. Verified in `.NET`
  xUnit (`SimdQuaternionMathTests`, 663 tests total; measured on 12-vCPU VM, AVX2
  `Vector<float>.Count=8`, `humanis-default` 54 joints, `soma_walk_demo` 91 frames):
  `TransferClip` (9,100 frames) `173.39 ms -> 83.82 ms` (`2.07x`), `RetargetCore` `137.83 ms ->
  65.73 ms` (`2.10x`), `RuntimePoseBuffer.WriteInterpolated` (20,000 samples) `100.32 ms ->
  58.45 ms` (`1.72x`, `2.92 us/sample`), `RuntimePoseBuffer.Blend` `95.23 ms -> 53.85 ms`
  (`1.77x`, `2.69 us/sample`), `Slerp` (1.08M ops) `53.17 ms -> 16.73 ms` (`3.18x`), `Multiply`
  `9.10 ms -> 4.50 ms` (`2.02x`), `Delta` `11.78 ms -> 3.86 ms` (`3.05x`), `Normalize`
  `3.62 ms -> 2.72 ms` (`1.33x`).
- **Multi-character batch retargeting (`VrmSomaRetarget.Retarget.BatchRetargeter`):** Added
  multi-character batch retargeting (`BatchRetargeter`, `BatchRetargetOptions`,
  `BatchRetargetResult`, `BatchCharacterResult`; 139 public types across 13 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/ARCHITECTURE.md`,
  `docs/UNITY-COMPATIBILITY.md`, `unity/README.md`, `README.md`, and synced UPM plugin).
  Accepts one `SomaClip` or `Soma77Clip` and N `Skeleton` or `CharacterRetargetProfile` targets
  (`Transfer` and `RegisterClipOnProfiles`), shares source frame decoding and SOMA-77 expansion
  across characters sharing `(SomaRestReference, UseSoma77Expansion)`, reuses each character's
  cached rest pose, and supports configurable `Parallel.For` execution with deterministic output
  order bit-identical to single-character `TransferClip`. Verified in `.NET` xUnit
  (`BatchRetargeterTests`, 647 tests total), including a measurement-only 1/10/50-character
  scaling benchmark on the 91-frame `soma_walk_demo` clip (12-vCPU VM: N=1 singleLoop `3.89 ms`
  vs batchSeq `2.97 ms` vs batchPar `2.97 ms`; N=10 singleLoop `30.90 ms` [`3.09 ms/char`] vs
  batchSeq `33.25 ms` [`3.32 ms/char`] vs batchPar `6.69 ms` [`0.67 ms/char`, ~4.6x]; N=50
  singleLoop `121.48 ms` [`2.43 ms/char`] vs batchSeq `99.12 ms` [`1.98 ms/char`] vs batchPar
  `27.42 ms` [`0.55 ms/char`, ~4.4x], `91` decoded source frames across all N).
- **Automatic bone mapping (`VrmSomaRetarget.Custom.AutoBoneMapper`):** Added deterministic
  automatic bone-mapping inference (`AutoBoneMapper`, `AutoBoneMappingOptions`,
  `AutoBoneMappingResult`, `InferredBoneMatch`, `AutoBoneMappingSource`; 4 `AUTO_MAP_*` diagnostic
  codes → 81 codes total; 135 public types across 13 namespaces; updated `PublicApi.snapshot.txt`,
  `docs/API.md`, `docs/API-REFERENCE.md`, `docs/ARCHITECTURE.md`, `docs/TROUBLESHOOTING.md`,
  `docs/CUSTOM-SKELETON-MAPPING.md` §6, and synced UPM plugin). Combines prefix/separator
  normalization (`mixamorig:`, `Bip01`, `DEF-`, `J_Bip_`, etc.) and synonym heuristics (VRM,
  Mixamo, SOMA/Kimodo, Bip01, 30 finger bones) with hierarchy and rest-pose geometric cues
  (pelvis branching root, downward leg vs lateral arm chains, centimetre/metre unit detection,
  mirrored X handedness via `AUTO_MAP_MIRRORED_HANDEDNESS`). Reports per-joint confidences and
  honestly leaves ambiguous (`AUTO_MAP_AMBIGUOUS_JOINT`), low-confidence (`AUTO_MAP_LOW_CONFIDENCE`),
  or missing required (`AUTO_MAP_MISSING_REQUIRED_JOINT`) joints unmapped for recovery via
  `BoneMappingOverride`. Verified in `.NET` xUnit (`AutoBoneMapperTests`, 643 tests total).
- **Manual bone-mapping override (`VrmSomaRetarget.Mapping.BoneMappingOverride`):** Added a
  versioned, AOT-safe JSON manual bone-mapping override layer (`"schemaVersion": "bone-mapping-override/1"`,
  `BoneMappingOverride`, `BoneMappingOverrideAction`, `BoneMappingOverrideApplication`; 6
  `MAPPING_OVERRIDE_*` diagnostic codes → 77 codes total; 130 public types across 13 namespaces;
  updated `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/ARCHITECTURE.md`,
  `docs/TROUBLESHOOTING.md`, `docs/CUSTOM-SKELETON-MAPPING.md` §5, and synced UPM plugin). Wired
  additively into `VrmAdapter.ReadFile` / `Read`, `MixamoAdapter.BuildRig`,
  `BvhConvertOptions.MappingOverride`, and `CustomSkeletonMapping.WithOverride` /
  `CustomSkeletonAdapter.BuildRig` so users can replace wrong automatic mappings, add missing
  required/optional joints, or mark joints intentionally absent (except `Hips`) with
  `MAPPING_OVERRIDE_APPLIED` diagnostics. Verified in `.NET` xUnit (`BoneMappingOverrideTests`,
  638 tests total).
- **Custom skeleton mapping (`VrmSomaRetarget.Custom`):** Added user-authored custom skeleton
  mapping, validation, versioned AOT-safe JSON serialization (`"schemaVersion": "custom-skeleton-mapping/1"`),
  and source adapter (`CustomSkeletonMapping`, `CustomSkeletonValidationResult`,
  `CustomSkeletonAdapter`, `CustomSkeletonRig`, `CustomSkeletonInput`, `CustomBoneDefinition`,
  `CustomSkeletonPose`, `CustomSkeletonClip`, `CustomCoordinateSpace`, `CustomRootMotionMode`;
  11 `CUSTOM_*` diagnostic codes → 71 codes total; 127 public types across 13 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/ARCHITECTURE.md`,
  `docs/TROUBLESHOOTING.md`, added `docs/CUSTOM-SKELETON-MAPPING.md`, and synced UPM plugin).
  Validates source bone existence, duplicate target joints, and required or explicitly-absent
  humanoid joints (allowing partial skeletons while requiring `Hips`), composes unmapped
  intermediate nodes, normalizes A-pose limbs, and transfers poses/clips onto any VRM or SOMA
  target. Added synthetic non-VRM partial-biped fixture (`fixtures/custom/synthetic-stylized-biped.*`)
  and xUnit coverage (`CustomSkeletonMappingTests`, 633 tests total; verified in .NET xUnit).
- **Unity Humanoid adapter (`VrmSomaRetarget.Unity` UPM Runtime):** Added `UnityHumanoidAdapter`,
  `UnityHumanoidRig`, and `UnityHumanoidOptions` in `unity/com.sangingeum.vrm-soma-retarget/Runtime/`
  (keeping `src/VrmSomaRetarget` 100% engine-agnostic at 117 public types), reusing and extending
  `HumanoidBoneMap` (all 55 `HumanBodyBones` ↔ `HumanoidJoint` ↔ VRM 1.0 bone names via
  `TryToVrmBoneName` / `TryFromVrmBoneName`, plus `RequiredUnityBones` / `OptionalBodyUnityBones`),
  `UnityCoordinateBridge`, and `HumanoidBoneBinding`. Extracts and caches per-character canonical
  `Skeleton` + `CachedRestPose` directly from a Unity `Animator` (`FromAnimator`) or
  `HumanBodyBones` transform map (`FromBones` / `FromResolver`) while folding intermediate
  non-humanoid transforms and normalizing A-pose limbs; reads live Unity poses (`ReadPose` /
  `ReadPoseInto`), applies canonical poses/buffers (`ApplyPose` / `ApplyBuffer` with rotated-root
  support), retargets live poses (`RetargetPose` / `RetargetToRig`), and adds
  `UnityCharacterProfile.FromUnityHumanoid` / `FromUnityAnimator` for direct
  `SomaClipPlayerBehaviour` playback without `.vrm` or `.vrma` files. Verified in Unity `6000.7.0f1`
  headless (`VerifyUnityHumanoidAdapter`, both `uniVrmAdapter=absent` and `uniVrmAdapter=loaded`,
  0 CS errors): 55-bone reflection bijection, `0.00 deg` / `0.00 m` rest and posed round-trip with
  rotated root and intermediate wrapper, `9.08e-6 deg` cross-rig arm delta / `0.00 m` hips-Y scale,
  direct profile playback (`19` bones), and `RUNTIME_MISSING_BONE` diagnostics on non-human
  `Animator` and incomplete rigs.
- **NuGet packaging & external consumer smoke test:** Complete NuGet package metadata in
  [`src/VrmSomaRetarget/VrmSomaRetarget.csproj`](src/VrmSomaRetarget/VrmSomaRetarget.csproj)
  (dual-TFM `netstandard2.1` + `net10.0`, `README.md`, `LICENSE`, SPDX `Apache-2.0`, repository
  and release-notes metadata) and isolated external-project verification script
  ([`tools/nuget-smoke.sh`](tools/nuget-smoke.sh)).
- **Reproducible Unity & ONNX validation runbook:** Consolidated canonical validation procedure
  in [`docs/REPRODUCIBLE-VALIDATION.md`](docs/REPRODUCIBLE-VALIDATION.md) (pinned versions,
  MotionBricks ONNX SHA-256, exact commands, expected report metrics, fail bars, and CI boundary)
  with prerequisite-checking wrappers [`tools/onnx-repro.sh`](tools/onnx-repro.sh) and
  [`tools/unity-repro.sh`](tools/unity-repro.sh).
- **Extended CI validation pipeline:** Added three CI-safe jobs to `.github/workflows/ci.yml`
  (`pack-and-nuget-smoke`, `python-tool-tests`, and `docs-and-release-hygiene`) plus the
  zero-dependency Markdown link/anchor checker [`tools/check-markdown-links.py`](tools/check-markdown-links.py)
  while keeping the ONNX model, Unity, and paid Obi layers local-only.
- **Release documentation & XML docs:** Enabled XML documentation generation
  (`GenerateDocumentationFile=true`, packing `VrmSomaRetarget.xml` for both TFMs in the `.nupkg`),
  added [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md),
  [`docs/TROUBLESHOOTING.md`](docs/TROUBLESHOOTING.md) (all 41 `DiagnosticCodes`),
  [`docs/API-REFERENCE.md`](docs/API-REFERENCE.md), and the reproducible generator
  [`tools/generate-api-reference.py`](tools/generate-api-reference.py).
- **Licence & provenance audit:** Added consolidated third-party asset audit
  [`docs/LICENSES.md`](docs/LICENSES.md) and root [`NOTICE`](NOTICE) (including Apache-2.0
  upstream attributions and the required `Seed-san` VRM Public License 1.0 credit), fixed
  `fixtures/README.md` producer fixture count (3 → 4), and recorded open NOMA/VRM-PL1 questions.
- **Unity compatibility matrix:** Added tested-vs-expected compatibility record
  [`docs/UNITY-COMPATIBILITY.md`](docs/UNITY-COMPATIBILITY.md) covering Unity 6000.x, UniVRM
  versions, Mono / IL2CPP (including the `CollisionProfileDocument` reflection-serializer stripping
  caveat and `netstandard2.1` `System.Text.Json` dependency closure), project requirements, and
  row-verification steps.
- **Golden regression dataset:** Pinned the seven VRM fixtures and every major transformation
  (`manifest.json`, `rest-poses.json`, `soma-to-vrm.json`, `cross-rig-pairs.json`, `producers.json`)
  under `tests/VrmSomaRetarget.Tests/GoldenDataset/` with tolerance-checked xUnit regression tests
  (`GoldenDatasetTests`) and deliberate refresh support (`VRM_SOMA_UPDATE_GOLDEN_DATASET=1`).
- **Unity Package Manager (UPM) package (`com.sangingeum.vrm-soma-retarget`):** Added installable
  UPM package under `unity/com.sangingeum.vrm-soma-retarget/` ([`unity/README.md`](unity/README.md))
  with strict isolation across four layers — precompiled engine-agnostic `VrmSomaRetarget.dll`
  (`netstandard2.1`) + `System.Text.Json` BCL plugins + IL2CPP `link.xml`,
  `VrmSomaRetarget.Unity.Runtime` (`UnityCoordinateBridge`, `HumanoidBoneMap`,
  `VrmSomaRetargetRuntimeInfo`, zero UniVRM / `UnityEditor` dependency), optional
  `VrmSomaRetarget.Unity.UniVrm` (`UniVrmRetargetBridge` guarded by `versionDefines` on
  `com.vrmc.vrm`), and Editor-only `VrmSomaRetarget.Unity.Editor` — plus
  `tools/sync-unity-plugins.sh` and UPM version-sync enforcement in `tools/release-check.sh`.
  Verified headless compile and end-to-end execution in Unity `6000.7.0f1` both without UniVRM
  and with UniVRM `v0.131.4` (0 compiler errors).
- **Runtime pose buffer & direct `SomaClip` playback (no `.vrma` files):** Added additive core
  types `RuntimePoseBuffer` (flat, reusable, zero-allocation per-joint pose store with cached FK
  world rotations/positions/deltas) and `RuntimeClipPlayer` (direct in-memory `SomaClip` /
  `Soma77Clip` / `TransferClipResult` frame-rate-independent sampler with optional SOMA-77
  expansion and `ContactIkOptions`), updated `PublicApi.snapshot.txt` / `docs/API.md` /
  `docs/API-REFERENCE.md` (77 public types across 10 namespaces), and added Unity Runtime
  `HumanoidBoneBinding`, `SomaClipPlayerBehaviour`, `UnityCoordinateBridge.ApplyPoseBuffer`,
  and optional `UniVrmRetargetBridge.CreateBoneBinding` / `ApplyPoseBuffer`. Verified 0 bytes
  allocated per frame and exact VRMA export/readback parity in both xUnit (`RuntimePoseBufferTests`,
  all 7 fixtures) and headless Unity `6000.7.0f1` (`VerifyRuntimePlayback`: `vrmaFilesCreated=0`,
  `vrmaParityMaxRotDeg=7.95e-16`, `vrmaParityMaxPosM=5.96e-8`).
- **Animation sampling, pose blending, and timed crossfade:** Extended `RuntimeClipPlayer` with
  playback-speed scaling, normalized `0..1` sampling (`SampleNormalized`), and imported VRMA clip
  playback (`FromVrmaClip`); added allocation-free `RuntimePoseBuffer.Blend` and `CopyFrom`; added
  `RuntimeClipCrossfader` (78 public types across 10 namespaces, updated `PublicApi.snapshot.txt`,
  `docs/API.md`, `docs/API-REFERENCE.md`, and synced UPM plugin) and wired `CrossfadeTo` /
  `AdvanceBy` into `SomaClipPlayerBehaviour`. Verified zero per-frame allocations across 200
  crossfade steps (`RuntimeAnimationBlendingTests`) and exact start/midpoint/end transitions in
  headless Unity `6000.7.0f1` (`VerifyCrossfade`: `diffADeg=7.67e-16`, `diffBlendDeg=1.28e-15`,
  `diffBDeg=1.95e-15`, `completed=True`, `vrmaFilesCreated=0`).
- **Character profile integration (rest-pose cache & per-character retarget configuration):** Added
  `CharacterRetargetConfig` (`ContactIk`, `UseSoma77Expansion`, `ApplyRootMotion`,
  `RestReferenceOverride`) and `CharacterRetargetProfile` (cached canonical rest pose, proportion
  metrics, named clip registry seam) plus `RuntimeClipPlayer.FromProfile` and
  `RuntimeClipCrossfader.FromProfile` / `PlayClip` / `CrossfadeToClip` (80 public types across 10
  namespaces; updated `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`, and synced
  UPM plugin). Added `UnityCharacterProfile`, `SomaClipPlayerBehaviour.BindProfile` /
  `PlayRegisteredClip` / `CrossfadeToRegisteredClip`, and optional
  `UniVrmRetargetBridge.CreateCharacterProfile`. Verified exact `TransferClip` parity across all
  7 fixtures (`CharacterProfileTests`) and in headless Unity `6000.7.0f1` (`VerifyCharacterProfile`:
  `restCached=True`, `transferParityMaxRotDeg=2.92e-15`, `transferParityMaxPosM=0.00`,
  `switchedByClipId=True`, `vrmaFilesCreated=0`).
- **Runtime diagnostics (missing bone, invalid pose, retargeting warning, contact failure):** Added
  `RuntimeDiagnosticsCollector` (severity-filtered collector with callback sink, entry recording,
  and once-only deduplication reusing `Diagnostic` / `DiagnosticSeverity` / `DiagnosticCodes`) and
  three additive `DiagnosticCodes` constants (`RUNTIME_MISSING_BONE`, `RUNTIME_INVALID_POSE`,
  `RUNTIME_CONTACT_FAILURE`, 44 codes total; 81 public types across 10 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/TROUBLESHOOTING.md`,
  and synced UPM plugin). Wired invalid-pose rejection (`TryWriteFrom`, `TryWriteInterpolated`,
  `TryValidate`) and contact-failure detection (`CheckPlantedContacts`, `CheckSoleFloorPenetration`)
  into `RuntimePoseBuffer`, `RuntimeClipPlayer`, `RuntimeClipCrossfader`, and
  `CharacterRetargetProfile`, plus Unity `UnityDiagnosticsSink`, `HumanoidBoneBinding.MissingBones`,
  `UnityCharacterProfile.Diagnostics`, and `SomaClipPlayerBehaviour.Diagnostics`. Verified zero
  heap allocations on healthy frames (`RuntimeDiagnosticsTests`) and all four cases in headless
  Unity `6000.7.0f1` (`VerifyRuntimeDiagnostics`) both without UniVRM and with UniVRM `v0.131.4`.
- **Hand contact IK (analytic two-bone arm IK):** Added opt-in `HandContactTarget`,
  `HandContactOptions`, and `HandContactSolver` (`SolvePose`, zero-allocation `SolveBuffer`, and
  `SolveClip` with smooth-step `BlendFrames`, elbow pole hints, explicit hand orientation /
  `SurfaceNormal` palm alignment, optional `ShoulderAllowanceDegrees`, and reach clamping emitting
  `DiagnosticCodes.HandContactOutOfReach` / `RETARGET_HAND_CONTACT_OUT_OF_REACH`; 45 codes total,
  84 public types across 10 namespaces; updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.9,
  `docs/API.md`, `docs/API-REFERENCE.md`, `docs/TROUBLESHOOTING.md`, and synced UPM plugin).
  Wired into `TransferClip`, `CharacterRetargetConfig.HandContactIk`, `RuntimeClipPlayer`, and
  `UnityCoordinateBridge.ToCanonicalHandTarget`. Verified across all 7 fixtures
  (`HandContactIkTests`, 0 bytes allocated in `SolveBuffer`, bit-identical when disabled) and in
  headless Unity `6000.7.0f1` (`VerifyHandContactIk`: `leftErrM=2.98E-008`, `rightErrM=9.42E-008`,
  `carrySpanErrM=1.19E-007`, `clampedReachM=0.4997`).
- **Two-hand coordination constraints (`TwoHandConstraint`):** Added opt-in `TwoHandConstraint`
  (`LeftTarget`, `RightTarget`, `SpanMetres`, `SpanToleranceMetres`, `LeftDistributionBias`,
  `Weight`, optional `[StartFrame, EndFrame]` span), `HandContactOptions.TwoHandConstraints` /
  `TwoHandConstraintsPerFrame`, `HandContactSolver.ResolveTwoHandTargets` / `SolveTwoHandPose` /
  zero-allocation `SolveTwoHandBuffer`, and `DiagnosticCodes.TwoHandSpanUnreachable`
  (`RETARGET_TWO_HAND_SPAN_UNREACHABLE`; 46 codes total, 85 public types across 10 namespaces;
  updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.10, `docs/API.md`, `docs/API-REFERENCE.md`,
  `docs/TROUBLESHOOTING.md`, and synced UPM plugin), plus Unity
  `UnityCoordinateBridge.ToCanonicalTwoHandConstraint`. Verified across all 7 VRM fixtures
  (`TwoHandCoordinationTests`, 0 bytes allocated in `SolveTwoHandBuffer`, bit-identical when
  disabled) and in headless Unity `6000.7.0f1` (`VerifyTwoHandConstraint`:
  `requiredSpanM=0.34`, `achievedSpanM=0.340000`, `spanErrM=5.96E-008`, `midErrM=4.47E-008`,
  `RETARGET_TWO_HAND_SPAN_UNREACHABLE`) both without UniVRM and with UniVRM `v0.131.4`.
- **Anatomical joint limits (`JointLimitSolver`):** Added opt-in `JointLimitKind`, `JointLimit`,
  `JointLimitOptions`, and `JointLimitSolver` (`DefaultLimits` 21-joint anatomical ROM table
  adapted from AAOS / Norkin & White, canonical rest-relative swing-twist clamping via `ClampPose`,
  zero-allocation `ClampBuffer`, and `ClampClip`) plus `DiagnosticCodes.JointLimitClamped`
  (`RETARGET_JOINT_LIMIT_CLAMPED`; 47 codes total, 89 public types across 10 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/MATH.md` §11.11, `docs/API.md`, `docs/API-REFERENCE.md`,
  `docs/TROUBLESHOOTING.md`, and synced UPM plugin). Wired last (after foot/hand IK) into
  `TransferClip`, `CharacterRetargetConfig.JointLimits`, and `RuntimeClipPlayer`. Verified across
  all 7 VRM fixtures (`JointLimitTests`, 592 xUnit tests passing, 0 bytes allocated on legal
  `ClampBuffer`, bit-identical when disabled).
- **Motion smoothing (`MotionSmoother`):** Added opt-in, deterministic, contact-safe temporal
  low-pass smoothing (`MotionSmoothingOptions`, `MotionSmoother`: `ComputeAlpha`, zero-phase or
  causal `SmoothClip`, and zero-allocation causal `StepBuffer`; 91 public types across 10
  namespaces; updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.12, `docs/API.md`,
  `docs/API-REFERENCE.md`, and synced UPM plugin). Wired into `TransferClip` (running after
  foot/hand IK and before joint limits), `TransferClipResult.MotionSmoothingApplied`,
  `CharacterRetargetConfig.MotionSmoothing`, `CharacterRetargetProfile`, and `RuntimeClipPlayer`.
  Contact protection locks planted foot chains and solved hand chains (plus root translation) on
  contact frames so contacts never smear. Verified in xUnit (`MotionSmoothingTests`, 597 tests
  passing): injected `60.0°` one-frame spike reduced symmetrically to `33.41°` at `6 Hz` (`-44.3%`)
  and `23.76°` at `4 Hz` (`-60.4%`), `0.150 m` root spike reduced to `0.0835 m` (`-44.3%`), smooth
  `0.5 Hz` wave `maxErr = 0.212°` (`rms = 0.156°`), `pose_puppet.json` max frame-to-frame rotation
  step reduced from `8.78°` to `8.06°` (`6 Hz`, `-8.2%`) and `7.33°` (`4 Hz`, `-16.5%`), 0 bytes
  allocated in `StepBuffer`, and bit-identical when disabled.
- **Contact-aware constraint blending (`ContactBlender`):** Added opt-in, deterministic
  contact-aware blending (`ContactBlendCurve`, `ContactBlendOptions`, `ContactBlender`:
  `EvaluateCurve`, `ComputeRampWeights`, `StepWeight`, uniform & per-joint `BlendPose`,
  zero-allocation uniform & per-joint `BlendBuffer`, and per-chain `BlendClip`; 94 public types
  across 10 namespaces; updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.13, `docs/API.md`,
  `docs/API-REFERENCE.md`, and synced UPM plugin). Wired into `TransferClip` (between contact
  solvers and smoothing/joint limits), `TransferClipResult.ContactBlendApplied`,
  `CharacterRetargetConfig.ContactBlend`, `CharacterRetargetProfile`, and `RuntimeClipPlayer`.
  Verified in xUnit (`ContactBlendingTests`, 602 tests passing): hard-switched two-hand grasp
  onset/release max step dropped from `119.72°` to `35.44°` (`-70.4%`, `SmoothStep` 4-frame ramps)
  while holding the `0.30 m` plateau span (`< 1e-4 m`), weight `0 / 0.5 / 1` matches raw / exact
  slerp / solved (`< 1e-5°`), `0` bytes allocated across 1,000 live `BlendBuffer` iterations, and
  bit-identical when disabled.
- **Foot-contact locomotion stabilization (`ContactIkOptions.Stabilized`):** Added six opt-in
  stabilization knobs to `ContactIkOptions` (`MaxRootReachDropMetres`, `FollowSourceBlendHeight`,
  `SmoothBlendRamp`, `MinContactFrames`, `MaxGapMergeFrames`, `AllowFootRoll`) and the
  `ContactIkOptions.Stabilized` preset while keeping `ContactIkOptions.Default` bit-identical
  (updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.8, `docs/validation/foot-contact.md`,
  `docs/API.md`, `docs/API-REFERENCE.md`, and synced UPM plugin). Verified in .NET xUnit
  (`FootContactStabilizationTests`, 607 tests passing): `stand_up` flips from 0/3 FAIL
  (`5.61 / 10.60 / 11.60 mm` drift) to **3/3 PASS all four bars** (`0.70 / 3.48 / 4.24 mm` drift,
  `0.06 / 0.33 / 0.47 mm` height); `soma_walk_demo` worst added jump drops `4.52° -> 1.10°`
  (`-75.7%`, `Sakurada_Fumiriya`) and `3.45° -> 1.22°` (`-64.6%`, `humanis-default`) with
  `0.00 mm` drift; `sit_on_floor` drift drops `1.18 -> 0.00 mm`; and `parkour` (running + vault
  landing) drops height error `27.12 -> 6.91 mm` (`-74.5%`) and added jump `21.31° -> 12.15°`
  (`-43.0%`) with chatter filtering and foot roll enabled.
- **Body orientation coordination (`BodyOrientationCoordinator`):** Added opt-in, deterministic
  upper-body and pelvis twist coordination (`BodyOrientationOptions`, `BodyOrientationCoordinator`:
  `ExtractYawDegrees`, `ApplyPose`, zero-allocation `ApplyBuffer`, and `ApplyClip`; 96 public
  types across 10 namespaces; updated `PublicApi.snapshot.txt`, `docs/MATH.md` §11.14,
  `docs/API.md`, `docs/API-REFERENCE.md`, and synced UPM plugin). Wired into `TransferClip`
  (before Foot/Hand IK so contacts solve against the coordinated torso),
  `TransferClipResult.BodyOrientationApplied`, `CharacterRetargetConfig.BodyOrientation`,
  `CharacterRetargetProfile`, and `RuntimeClipPlayer`. Verified in .NET xUnit
  (`BodyOrientationTests`, 612 tests passing): `60°` collapsed twist redistributes to exact
  `15.00° / 24.00° / 21.00°` on 3-bone spines (`-60.0%` peak) and `23.08° / 36.92°` on 2-bone
  spines (`-38.5%` peak) with `< 1e-4°` upper-body/head drift; `pose_puppet.json` peak
  single-spine-joint twist drops `4.88° -> 1.66°` (`-66.0%`) with max world drift `<= 1.92e-5°`;
  `0` bytes allocated across 1,000 live `ApplyBuffer` calls; bit-identical when disabled.
- **Body–environment collision awareness (`CollisionAwarenessSolver`, `EnvironmentObstacle`):** Added
  opt-in, deterministic body–environment collision evaluation and bounded priority-ordered
  resolution (`EnvironmentObstacleKind`, `EnvironmentObstacle` with `Plane`/`Floor`/`Box`/`Capsule`
  factories, SDF/outward-normal evaluation, and JSON round-trip; `CollisionAwarenessOptions`;
  `CollisionAwarenessSolver`: `MeasureMaxPenetration`, `ResolvePose`, zero-allocation
  `ResolveBuffer`, and `ResolveClip`; new diagnostic code
  `DiagnosticCodes.CollisionPenetrationResidual` = `RETARGET_COLLISION_PENETRATION_RESIDUAL`, 48
  codes total, 100 public types across 10 namespaces; updated `PublicApi.snapshot.txt`,
  `docs/MATH.md` §11.15, `docs/API.md`, `docs/API-REFERENCE.md`, `docs/TROUBLESHOOTING.md`, and
  synced UPM plugin). Evaluates either a fitted `CollisionProfileDocument` or default
  skeleton-derived body proxies in priority order (root/torso push, arm two-bone IK, non-floor leg
  two-bone IK), cooperates with `FootContactSolver` via `RespectFloorContacts`, and wires into
  `TransferClip` (after Foot/Hand IK & Contact Blending, before Motion Smoothing & Joint Limits),
  `TransferClipResult.CollisionAwarenessApplied`, `CharacterRetargetConfig.CollisionAwareness`,
  `CharacterRetargetProfile`, and `RuntimeClipPlayer`. Verified in .NET xUnit
  (`CollisionAwarenessTests`, 619 tests passing): torso vs `front_wall` box `69.69 mm -> 0.00 mm`,
  right arm vs `side_table` box `50.00 mm -> 1.16 mm` (root unchanged), fitted
  `CollisionProfileDocument` vs box + capsule rail `61.41 mm -> 0.34 mm`, capped push emits
  `RETARGET_COLLISION_PENETRATION_RESIDUAL`, `TransferClip` with Foot IK + floor + wall reaches
  `0.00 mm` residual without fighting Foot IK, and `ResolveBuffer` allocates `0` bytes across 1,000
  clear and active-resolution iterations; bit-identical when disabled.
- **Collision-geometry candidates decision (2026-12-30):** Re-assessed all six Obi skirt-cloth
  collision-geometry candidate families from
  [`docs/validation/penetration-diagnostics.md`](docs/validation/penetration-diagnostics.md)
  (`pelvis/hip`, `torso`, `hand`, `lower-leg`, `solver-limited`, `other`) under the ratified tiered
  guard and closed all six as rejected for the 1.0 production cloth configuration (eleven
  production capsules, `-vcCollisionProfile off`; no skinned-mesh collider or runtime mesh SDF
  added to the core library). Recorded in
  [`docs/validation/penetration-diagnostics.md`](docs/validation/penetration-diagnostics.md#final-disposition-under-the-ratified-tiered-guard-2026-12-30),
  [`docs/validation/collision-profile.md`](docs/validation/collision-profile.md#closed-disposition-2026-12-30),
  and [`docs/validation/status.md`](docs/validation/status.md).
- **Mixamo source adapter (`VrmSomaRetarget.Mixamo`):** Added Mixamo humanoid adapter
  (`MixamoMapping`, `MixamoAdapter`, `MixamoRig`, `MixamoSkeletonInput`, `MixamoBoneDefinition`,
  `MixamoPose`, `MixamoClip`, `MixamoCoordinateSpace`, `MixamoRootMotionMode`; 6 new diagnostic
  codes `MIXAMO_*`, 54 codes total, 109 public types across 11 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/MIXAMO.md`, `docs/API.md`, `docs/API-REFERENCE.md`,
  `docs/ARCHITECTURE.md`, `docs/TROUBLESHOOTING.md`, `docs/LICENSES.md`, and synced UPM plugin).
  Maps all 52 Mixamo bones (`mixamorig:*` and prefix variants, ignoring 13 leaf end markers),
  converts centimetre/metre units and coordinate spaces (`+Z`/`-Z`/left-handed), preserves
  non-identity `+Y`-along-bone rest frames, composes intermediate non-humanoid nodes, normalizes
  A-pose limbs to canonical T-pose, and handles `HipsAbsolute` / `HipsDeltaFromRest` / `InPlace`
  root motion. Added 100% synthetic Apache-2.0 fixture `fixtures/mixamo/synthetic-mixamo-clip.json`
  and `MixamoAdapterTests` (624 tests passing).
- **BVH reader (`VrmSomaRetarget.Bvh`):** Added BioVision Hierarchy (`.bvh`) parser, round-trip
  formatter, and canonical humanoid converter (`BvhReader`, `BvhDocument`, `BvhJoint`,
  `BvhChannelType`, `BvhNamingConvention`, `BvhMapping`, `BvhConvertOptions`, `BvhCanonicalClip`;
  6 new diagnostic codes `BVH_*`, 60 codes total, 117 public types across 12 namespaces; updated
  `PublicApi.snapshot.txt`, `docs/BVH.md`, `docs/API.md`, `docs/API-REFERENCE.md`,
  `docs/ARCHITECTURE.md`, `docs/TROUBLESHOOTING.md`, `docs/LICENSES.md`, and synced UPM plugin).
  Parses `HIERARCHY` (`ROOT`/`JOINT`/`End Site`, `OFFSET`, arbitrary `CHANNELS`) and `MOTION`
  (`Frames:`, `Frame Time:`, numeric rows), composes intrinsic Euler rotation channels in degrees
  (`ComposeEulerDegrees`), auto-detects Standard (Mixamo/VRM/CMU) vs SOMA/Kimodo naming and
  cm/m unit scales, normalizes A-pose limbs to T-pose, and reports unmapped joints honestly.
  Verified in `BvhReaderTests` (629 tests passing) on both synthetic
  `fixtures/bvh/synthetic-humanoid-walk.bvh` (72 channels, 3 frames, 30 Hz) and the committed
  78-joint `fixtures/producers/kimodo-somaskel77-standard-tpose.bvh` (240 channels, 56 mapped
  canonical joints).
- **Licence audit decisions (2026-12-30):** the NOMA-derived test/demo outputs are kept with the
  disclosure recorded in [`docs/LICENSES.md`](docs/LICENSES.md) §8 and `NOTICE`; the VRM Public
  License 1.0 English text is archived at
  [`fixtures/VRM-Public-License-1.0.txt`](fixtures/VRM-Public-License-1.0.txt) and linked from
  the two fixture licence files.

## [0.1.0] - 2026-12-30

Pre-1.0 release-hardening baseline establishing the frozen 1.0 public API surface, dual-target
builds (`netstandard2.1` and `net10.0`), and SemVer release workflow.

### Added

- **Public API freeze & contract tests:** Frozen 1.0 surface of 75 public types across 10
  namespaces in [`docs/API.md`](docs/API.md), machine-verified signature snapshot
  (`tests/VrmSomaRetarget.Tests/PublicApi.snapshot.txt`), dual-TFM contract tests
  (`PublicApiContractTests`), and README Quick Start consumer smoke tests
  (`ReadmeQuickStartContractTests`).
- **Semantic Versioning & release procedure:** Single-source `<Version>` in
  [`Directory.Build.props`](Directory.Build.props) with dual-TFM assembly metadata coherence tests
  (`AssemblyVersionTests`), release guide ([`docs/RELEASING.md`](docs/RELEASING.md)), and
  pre-release verification script ([`tools/release-check.sh`](tools/release-check.sh)).
- **SOMA-77 finger retargeting:** `Soma77Adapter`, `Soma77Pose`, `Soma77Clip`, and
  `TransferClip.TransferExpanded` for SOMA-30 → SOMA-77 relaxed-hand template expansion and direct
  30-bone VRM finger retargeting (plus `--soma77` in `tools/retarget-cli`).
- **Canonical humanoid model & adapters:** Engine-independent canonical types
  (`HumanoidJoint`, `SkeletonDefinition`, `Skeleton`, `Pose`, `Mat3`, `QuaternionMath`,
  `QuaternionSignContinuity`, `Diagnostic`, `ClipDiagnostic`, `DiagnosticCodes`), `VrmAdapter`
  (VRM 1.0 and VRM 0.x GLB reader with rest-pose normalization), `SomaAdapter` (30-joint SOMA
  layout, 6D rotations, feature frames, alignment), `VrmaReader`, and `VrmaExporter`.
- **Motion producer readers:** `SomaMotionBricksDecoder` (366-float `pred_global_motions` tensors
  with boundary trim, contact clamping, and endpoint correction), `KimodoNpzReader` (`somaskel77`
  and 30-joint NPZ files producing both `SomaClip` and `Soma77Clip`), and zero-dependency
  `NpzArchive`/`NpyArray`.
- **Retargeting core, foot-contact solve & validation:** `RetargetCore`, `TransferClip`, opt-in
  `FootContactSolver` / `ContactIkOptions` (two-bone leg IK, in-place ground-frame mode, sole-plane
  floor clamp), `ValidationMetrics`, `SourceRelativeMetrics`, `BodyMeshLayerAccounting`, and
  character collision profile schema/fitter (`VrmSomaRetarget.Collision`).
- **CLI & export validation:** `tools/retarget-cli` end-to-end tool plus CI validation via Khronos
  glTF Validator (`tools/gltf-validate`) and `@pixiv/three-vrm-animation` playback
  (`tools/three-vrm-check`).

### Changed

- Regenerated README demo renders with SOMA-77 finger articulation and pruned stale demo imagery.

### Fixed

- Capped floor-clamp thigh rotation with vertical root lift and an anatomy-safe knee pole.
- Hardened input validation and solver boundaries for malformed GLB/glTF inputs, non-finite poses,
  and degenerate rotations.
- Fixed broken documentation links, anchors, `.csproj` metadata, and CLI `--help` text.
